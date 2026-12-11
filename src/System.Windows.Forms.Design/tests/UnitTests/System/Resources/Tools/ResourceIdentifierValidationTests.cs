// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.CodeDom.Compiler;
using System.Collections.Specialized;
using System.Globalization;
using System.Reflection;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.VisualBasic;
using Microsoft.CSharp;
using Microsoft.DotNet.RemoteExecutor;
using Microsoft.VisualBasic;

namespace System.Resources.Tools.Tests;

/// <summary>
///  Verifies resource identifier repair, collision reporting, and validation.
/// </summary>
public class ResourceIdentifierValidationTests
{
    private const string BaseName = "1.Resource Names";
    private const string ClassName = "_1_Resource_Names";
    private const string ClassNameResourceKey = "1-Resource Names";
    private const string ClassNameResourceValue = "Type-name resource value";
    private const string ResourceKey = "1.Welcome\u00A0Text";
    private const string PropertyName = "_1_Welcome_Text";
    private const string ResourceValue = "Welcome";
    private const string KeywordValue = "Keyword value";

    // Both languages emit valid accessors that use the original resource names and manifest base name.
    [StaTheory]
    [InlineData(false, "class", "_class")]
    [InlineData(true, "Module", "_Module")]
    public void Create_RepairedIdentifiers_ReadOriginalResources(bool visualBasic, string keyword, string keywordProperty)
    {
        using CodeDomProvider provider = visualBasic ? new VBCodeProvider() : new CSharpCodeProvider();
        Assert.False(provider.IsValidIdentifier(keyword));
        Assert.Equal(keywordProperty, StronglyTypedResourceBuilder.VerifyResourceName(keyword, provider));

        OrderedDictionary resources = new()
        {
            [ResourceKey] = ResourceValue,
            [keyword] = KeywordValue
        };
        if (visualBasic)
        {
            resources[ClassNameResourceKey] = ClassNameResourceValue;
        }

        var compileUnit = StronglyTypedResourceBuilder.Create(
            resources, BaseName, generatedCodeNamespace: null, provider, internalClass: false, out string[]? unmatchable);

        Assert.NotNull(unmatchable);
        Assert.Empty(unmatchable);
        CodeTypeDeclaration declaration = GetResourceClass(compileUnit);
        Assert.Equal(ClassName, declaration.Name);
        Assert.True(provider.IsValidIdentifier(declaration.Name));
        AssertResourceLookup(declaration, provider, PropertyName, ResourceKey);
        AssertResourceLookup(declaration, provider, keywordProperty, keyword);

        using StringWriter source = new(CultureInfo.InvariantCulture);
        provider.GenerateCodeFromCompileUnit(compileUnit, source, new CodeGeneratorOptions());
        RemoteExecutor.Invoke(
            static (language, encodedSource, key, property) => CompileAndReadResources(language, encodedSource, key, property),
            visualBasic.ToString(),
            Convert.ToBase64String(Encoding.UTF8.GetBytes(source.ToString())),
            keyword,
            keywordProperty).Dispose();
    }

    // Every colliding key is reported with its original spelling, regardless of which key comes first.
    [StaTheory]
    [InlineData("ITEM_NAME", "Item Name", "Item-Name")]
    [InlineData("Item Name", "ITEM_NAME", "Item-Name")]
    [InlineData("Item Name", "Item-Name", "ITEM_NAME")]
    [InlineData("Item Name", "ITEM NAME", "Item-Name")]
    public void Create_CollidingIdentifiers_ReportsEveryOriginalKey(string first, string second, string third)
    {
        using CSharpCodeProvider provider = new();
        OrderedDictionary resources = new()
        {
            [first] = "First",
            [second] = "Second",
            [third] = "Third",
            ["Other Key"] = "Unaffected"
        };
        var compileUnit = StronglyTypedResourceBuilder.Create(
            resources, "Resources", generatedCodeNamespace: null, provider, internalClass: false, out string[]? unmatchable);

        Assert.NotNull(unmatchable);
        Assert.Equal(new[] { first, second, third }.Order(StringComparer.Ordinal), unmatchable.Order(StringComparer.Ordinal));
        CodeTypeDeclaration declaration = GetResourceClass(compileUnit);
        Assert.Equal(
            ["Culture", "Other_Key", "ResourceManager"],
            declaration.Members.OfType<CodeMemberProperty>().Select(property => property.Name).Order(StringComparer.Ordinal));
        AssertResourceLookup(declaration, provider, "Other_Key", "Other Key");
    }

    // The file overload reports case variants as original keys instead of failing before validation.
    [StaFact]
    public void Create_ResxCaseVariants_ReportsBothOriginalKeys()
    {
        using CSharpCodeProvider provider = new();
        using var file = TempFile.Create();
        using (ResXResourceWriter writer = new(file.Path))
        {
            writer.AddResource("Item Name", "First");
            writer.AddResource("ITEM NAME", "Second");
        }

        var compileUnit = StronglyTypedResourceBuilder.Create(
            file.Path, "Resources", generatedCodeNamespace: null, provider, internalClass: false, out string[]? unmatchable);

        Assert.NotNull(unmatchable);
        Assert.Equal(["ITEM NAME", "Item Name"], unmatchable.Order(StringComparer.Ordinal));
        Assert.Equal(
            ["Culture", "ResourceManager"],
            GetResourceClass(compileUnit).Members.OfType<CodeMemberProperty>().Select(property => property.Name).Order(StringComparer.Ordinal));
    }

    // A differently cased reserved name conflicts in VB but still identifies a distinct accessor in C#.
    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Create_ReservedNameWithDifferentCasing_UsesProviderComparison(bool visualBasic)
    {
        using CodeDomProvider provider = visualBasic ? new VBCodeProvider() : new CSharpCodeProvider();
        OrderedDictionary resources = new() { ["culture"] = "Resource value" };
        var compileUnit = StronglyTypedResourceBuilder.Create(
            resources, "Resources", generatedCodeNamespace: null, provider, internalClass: false, out string[]? unmatchable);

        Assert.NotNull(unmatchable);
        CodeTypeDeclaration declaration = GetResourceClass(compileUnit);
        if (visualBasic)
        {
            Assert.Equal(["culture"], unmatchable);
            Assert.DoesNotContain(declaration.Members.OfType<CodeMemberProperty>(), property => property.Name == "culture");
        }
        else
        {
            Assert.Empty(unmatchable);
            AssertResourceLookup(declaration, provider, "culture", "culture");
        }
    }

    // Both languages reserve the backing fields, but only C# reserves the generated class name.
    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Create_ConflictsWithGeneratedDeclarations_ReportsOriginalKeys(bool visualBasic)
    {
        using CodeDomProvider provider = visualBasic ? new VBCodeProvider() : new CSharpCodeProvider();
        OrderedDictionary resources = new()
        {
            [ClassNameResourceKey] = ClassNameResourceValue,
            ["resourceMan"] = "Conflicts with a field",
            ["resourceCulture"] = "Conflicts with a field"
        };
        var compileUnit = StronglyTypedResourceBuilder.Create(
            resources, BaseName, generatedCodeNamespace: null, provider, internalClass: false, out string[]? unmatchable);

        Assert.NotNull(unmatchable);
        CodeTypeDeclaration declaration = GetResourceClass(compileUnit);
        if (visualBasic)
        {
            Assert.Equal(["resourceCulture", "resourceMan"], unmatchable.Order(StringComparer.Ordinal));
            AssertResourceLookup(declaration, provider, ClassName, ClassNameResourceKey);
        }
        else
        {
            Assert.Equal([ClassNameResourceKey, "resourceCulture", "resourceMan"], unmatchable.Order(StringComparer.Ordinal));
            Assert.DoesNotContain(declaration.Members.OfType<CodeMemberProperty>(), property => property.Name == ClassName);
        }

        Assert.DoesNotContain(
            declaration.Members.OfType<CodeMemberProperty>(),
            property => property.Name is "resourceCulture" or "resourceMan");
    }

    // Escaped source-language spellings must be repaired before being stored as CodeDOM identifiers.
    [StaTheory]
    [InlineData(false, "@Fixture", "_Fixture", "@Culture", "_Culture")]
    [InlineData(true, "[Fixture]", "_Fixture_", "[Culture]", "_Culture_")]
    public void Create_EscapedNames_RepairsClassAndProperty(
        bool visualBasic, string baseName, string className, string key, string propertyName)
    {
        using CodeDomProvider provider = visualBasic ? new VBCodeProvider() : new CSharpCodeProvider();
        Assert.True(provider.IsValidIdentifier(baseName));
        Assert.True(provider.IsValidIdentifier(key));
        OrderedDictionary resources = new() { [key] = "Resource value" };
        var compileUnit = StronglyTypedResourceBuilder.Create(
            resources, baseName, generatedCodeNamespace: null, provider, internalClass: false, out string[]? unmatchable);

        Assert.NotNull(unmatchable);
        Assert.Empty(unmatchable);
        CodeTypeDeclaration declaration = GetResourceClass(compileUnit);
        Assert.Equal(className, declaration.Name);
        AssertResourceLookup(declaration, provider, propertyName, key);
    }

    // Report invalid and reserved keys, ignore designer metadata, and keep the repaired empty key.
    [StaFact]
    public void Create_InvalidReservedAndMetadataNames_ReportsOnlyUnmatchableKeys()
    {
        using CSharpCodeProvider provider = new();
        OrderedDictionary resources = new()
        {
            [""] = "Empty",
            ["Bad=Key"] = "Invalid",
            ["ResourceManager"] = "Reserved",
            ["Culture"] = "Reserved",
            ["$this.Text"] = "Designer metadata",
            [">>button.Parent"] = "Designer hierarchy"
        };
        var compileUnit = StronglyTypedResourceBuilder.Create(
            resources, "Resources", generatedCodeNamespace: null, provider, internalClass: false, out string[]? unmatchable);

        Assert.NotNull(unmatchable);
        Assert.Equal(["Bad=Key", "Culture", "ResourceManager"], unmatchable.Order(StringComparer.Ordinal));
        CodeTypeDeclaration declaration = GetResourceClass(compileUnit);
        AssertResourceLookup(declaration, provider, "_", "");
        Assert.Equal(
            ["Culture", "ResourceManager", "_"],
            declaration.Members.OfType<CodeMemberProperty>().Select(property => property.Name).Order(StringComparer.Ordinal));
    }

    // A class name that cannot be repaired must fail rather than emit a malformed declaration.
    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Create_IrreparableClassName_ThrowsArgumentException(bool visualBasic)
    {
        using CodeDomProvider provider = visualBasic ? new VBCodeProvider() : new CSharpCodeProvider();
        const string InvalidClassName = "Resource=Class";
        Assert.Null(StronglyTypedResourceBuilder.VerifyResourceName(InvalidClassName, provider));
        var exception = Assert.Throws<ArgumentException>(() => StronglyTypedResourceBuilder.Create(
            new OrderedDictionary(), InvalidClassName, generatedCodeNamespace: null, provider, internalClass: false, out _));
        Assert.Contains(InvalidClassName, exception.Message, StringComparison.Ordinal);
    }

    // The public verifier rejects either null input and identifies the offending parameter.
    [StaFact]
    public void VerifyResourceName_NullInputs_ThrowArgumentNullException()
    {
        using CSharpCodeProvider provider = new();
        Assert.Throws<ArgumentNullException>("key", () => StronglyTypedResourceBuilder.VerifyResourceName(null!, provider));
        Assert.Throws<ArgumentNullException>("provider", () => StronglyTypedResourceBuilder.VerifyResourceName("Resource", null!));
    }

    private static CodeTypeDeclaration GetResourceClass(CodeCompileUnit compileUnit)
    {
        var codeNamespace = Assert.Single(compileUnit.Namespaces.Cast<CodeNamespace>());
        return Assert.Single(codeNamespace.Types.Cast<CodeTypeDeclaration>());
    }

    private static void AssertResourceLookup(
        CodeTypeDeclaration declaration, CodeDomProvider provider, string propertyName, string resourceKey)
    {
        var property = Assert.Single(declaration.Members.OfType<CodeMemberProperty>(), property => property.Name == propertyName);
        Assert.True(provider.IsValidIdentifier(property.Name));
        var returnStatement = Assert.IsType<CodeMethodReturnStatement>(Assert.Single(property.GetStatements));
        var lookup = Assert.IsType<CodeMethodInvokeExpression>(returnStatement.Expression);
        Assert.Equal(nameof(ResourceManager.GetString), lookup.Method.MethodName);
        Assert.Equal(resourceKey, Assert.IsType<CodePrimitiveExpression>(lookup.Parameters[0]).Value);
    }

    private static void CompileAndReadResources(string language, string encodedSource, string keyword, string keywordProperty)
    {
        string source = Encoding.UTF8.GetString(Convert.FromBase64String(encodedSource));
        string coreLibrary = typeof(object).Assembly.Location;
        MetadataReference[] references =
        [
            MetadataReference.CreateFromFile(coreLibrary),
            MetadataReference.CreateFromFile(Path.Join(Path.GetDirectoryName(coreLibrary), "System.Runtime.dll")),
            MetadataReference.CreateFromFile(typeof(Strings).Assembly.Location)
        ];
        bool visualBasic = bool.Parse(language);
        Compilation compilation = visualBasic
            ? VisualBasicCompilation.Create(ClassName, [VisualBasicSyntaxTree.ParseText(source)], references,
                new VisualBasicCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            : CSharpCompilation.Create(ClassName, [CSharpSyntaxTree.ParseText(source)], references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        using MemoryStream resources = new();
        using ResourceWriter writer = new(resources);
        writer.AddResource(ResourceKey, ResourceValue);
        writer.AddResource(keyword, KeywordValue);
        if (visualBasic)
        {
            writer.AddResource(ClassNameResourceKey, ClassNameResourceValue);
        }

        writer.Generate();
        byte[] resourceImage = resources.ToArray();

        using MemoryStream assemblyImage = new();
        var result = compilation.Emit(assemblyImage, manifestResources:
            [new ResourceDescription($"{BaseName}.resources", () => new MemoryStream(resourceImage), isPublic: true)]);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));

        Assembly assembly = Assembly.Load(assemblyImage.ToArray());
        Type type = assembly.GetType(ClassName, throwOnError: true)!;
        PropertyInfo? welcome = type.GetProperty(PropertyName, BindingFlags.Public | BindingFlags.Static);
        PropertyInfo? keywordAccessor = type.GetProperty(keywordProperty, BindingFlags.Public | BindingFlags.Static);
        Assert.NotNull(welcome);
        Assert.NotNull(keywordAccessor);
        Assert.Equal(ResourceValue, welcome.GetValue(null));
        Assert.Equal(KeywordValue, keywordAccessor.GetValue(null));
        if (visualBasic)
        {
            PropertyInfo? sameName = type.GetProperty(ClassName, BindingFlags.Public | BindingFlags.Static);
            Assert.NotNull(sameName);
            Assert.Equal(ClassNameResourceValue, sameName.GetValue(null));
        }
    }
}
