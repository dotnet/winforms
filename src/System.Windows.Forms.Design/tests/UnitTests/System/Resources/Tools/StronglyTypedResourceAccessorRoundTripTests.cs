// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.CodeDom.Compiler;
using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.VisualBasic;
using Microsoft.CSharp;
using Microsoft.DotNet.RemoteExecutor;
using Microsoft.VisualBasic;

namespace System.Resources.Tools.Tests;

/// <summary>
///  Verifies the shape and behavior of generated resource accessors.
/// </summary>
public class StronglyTypedResourceAccessorRoundTripTests
{
    private const string BaseName = "DialogResources";
    private const string CodeNamespace = "Generated.Accessors";
    private const string ResourceNamespace = "Embedded.Data";
    private const string TitleKey = "DialogTitle";
    private const string CountKey = "ItemCount";
    private const string TitleValue = "Open a file";
    private const int CountValue = 42;
    private const string CultureProperty = "Culture";
    private const string LocalizedCulture = "fr-FR";
    private const string LocalizedTitle = "Ouvrir un fichier";
    private const int LocalizedCount = 84;

    // Both input sources generate typed C# and VB accessors that read the embedded resources by their manifest name.
    [StaTheory]
    [InlineData(false, false, false, CodeNamespace, null, CodeNamespace + "." + BaseName)]
    [InlineData(false, false, true, CodeNamespace, "", BaseName)]
    [InlineData(false, true, false, null, null, BaseName)]
    [InlineData(false, true, true, CodeNamespace, ResourceNamespace, ResourceNamespace + "." + BaseName)]
    [InlineData(true, false, false, CodeNamespace, ResourceNamespace, ResourceNamespace + "." + BaseName)]
    [InlineData(true, false, true, "", null, BaseName)]
    [InlineData(true, true, false, CodeNamespace, "", BaseName)]
    [InlineData(true, true, true, CodeNamespace, null, CodeNamespace + "." + BaseName)]
    public void Create_CompiledAccessorsReadEmbeddedResources(
        bool visualBasic,
        bool fromResx,
        bool internalClass,
        string? generatedNamespace,
        string? resourcesNamespace,
        string expectedBaseName)
    {
        Hashtable values = new()
        {
            { TitleKey, TitleValue },
            { CountKey, CountValue }
        };

        using CodeDomProvider provider = visualBasic ? new VBCodeProvider() : new CSharpCodeProvider();
        using var resourceImage = new MemoryStream();
        using ResourceWriter binaryWriter = new(resourceImage);
        CodeCompileUnit unit;
        string[]? unmatchable;
        if (fromResx)
        {
            using var file = TempFile.Create();
            using (ResXResourceWriter resxWriter = new(file.Path))
            {
                resxWriter.AddResource(TitleKey, TitleValue);
                resxWriter.AddResource(CountKey, CountValue);
            }

            unit = StronglyTypedResourceBuilder.Create(
                file.Path, BaseName, generatedNamespace, resourcesNamespace, provider, internalClass, out unmatchable);

            using ResXResourceReader reader = new(file.Path);
            foreach (DictionaryEntry entry in reader)
            {
                binaryWriter.AddResource(Assert.IsType<string>(entry.Key), entry.Value);
            }
        }
        else
        {
            unit = StronglyTypedResourceBuilder.Create(
                values, BaseName, generatedNamespace, resourcesNamespace, provider, internalClass, out unmatchable);
            binaryWriter.AddResource(TitleKey, TitleValue);
            binaryWriter.AddResource(CountKey, CountValue);
        }

        binaryWriter.Generate();
        Assert.NotNull(unmatchable);
        Assert.Empty(unmatchable);
        var codeNamespace = Assert.Single(unit.Namespaces.Cast<CodeNamespace>());
        Assert.Equal(generatedNamespace ?? string.Empty, codeNamespace.Name);
        var type = Assert.Single(codeNamespace.Types.Cast<CodeTypeDeclaration>());
        Assert.Equal(BaseName, type.Name);
        Assert.Equal(internalClass ? TypeAttributes.NotPublic : TypeAttributes.Public, type.TypeAttributes & TypeAttributes.VisibilityMask);
        AssertProperty(type, nameof(ResourceManager), typeof(ResourceManager), internalClass);
        AssertProperty(type, CultureProperty, typeof(CultureInfo), internalClass, writable: true);
        AssertProperty(type, TitleKey, typeof(string), internalClass);
        AssertProperty(type, CountKey, typeof(int), internalClass);

        using StringWriter source = new(CultureInfo.InvariantCulture);
        provider.GenerateCodeFromCompileUnit(unit, source, new CodeGeneratorOptions());
        string typeName = string.IsNullOrEmpty(generatedNamespace) ? BaseName : $"{generatedNamespace}.{BaseName}";
        RemoteExecutor.Invoke(
            static (options, generatedType, baseName, encodedSource, encodedResources) =>
                CompileAndCheck(options, generatedType, baseName, encodedSource, encodedResources),
            $"{visualBasic} {internalClass}",
            typeName,
            expectedBaseName,
            Convert.ToBase64String(Encoding.UTF8.GetBytes(source.ToString())),
            Convert.ToBase64String(resourceImage.ToArray())).Dispose();
    }

    // A non-public resource implementation is exposed through its public base type.
    [StaFact]
    public void Create_NonPublicResourceUsesPublicBaseType()
    {
        const string Key = "Items";
        Hashtable values = new() { { Key, new ResourceList() } };
        using CSharpCodeProvider provider = new();
        CodeCompileUnit unit = StronglyTypedResourceBuilder.Create(
            values, BaseName, CodeNamespace, provider, internalClass: false, out string[]? unmatchable);

        Assert.NotNull(unmatchable);
        Assert.Empty(unmatchable);
        var type = Assert.Single(Assert.Single(unit.Namespaces.Cast<CodeNamespace>()).Types.Cast<CodeTypeDeclaration>());
        CodeMemberProperty property = AssertProperty(type, Key, typeof(ArrayList), internalClass: false);
        var getter = Assert.IsType<CodeMethodReturnStatement>(property.GetStatements[^1]);
        var cast = Assert.IsType<CodeCastExpression>(getter.Expression);
        Assert.Equal(typeof(ArrayList).FullName, cast.TargetType.BaseType);
    }

    private static CodeMemberProperty AssertProperty(
        CodeTypeDeclaration type, string name, Type expectedType, bool internalClass, bool writable = false)
    {
        var property = Assert.Single(type.Members.OfType<CodeMemberProperty>(), property => property.Name == name);
        Assert.Equal(expectedType.FullName, property.Type.BaseType);
        Assert.Equal(internalClass ? MemberAttributes.Assembly : MemberAttributes.Public, property.Attributes & MemberAttributes.AccessMask);
        Assert.Equal(MemberAttributes.Static, property.Attributes & MemberAttributes.ScopeMask);
        Assert.True(property.HasGet);
        Assert.Equal(writable, property.HasSet);

        return property;
    }

    private static void CompileAndCheck(string options, string typeName, string baseName, string encodedSource, string encodedResources)
    {
        string[] flags = options.Split(' ');
        bool visualBasic = bool.Parse(flags[0]);
        bool internalClass = bool.Parse(flags[1]);
        string source = Encoding.UTF8.GetString(Convert.FromBase64String(encodedSource));
        byte[] resources = Convert.FromBase64String(encodedResources);
        MetadataReference[] references =
        [
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(Assembly.Load("System.Runtime").Location),
            MetadataReference.CreateFromFile(typeof(Strings).Assembly.Location)
        ];

        Compilation compilation = visualBasic
            ? VisualBasicCompilation.Create(
                BaseName, [VisualBasicSyntaxTree.ParseText(source)], references, new(OutputKind.DynamicallyLinkedLibrary))
            : CSharpCompilation.Create(
                BaseName, [CSharpSyntaxTree.ParseText(source)], references, new(OutputKind.DynamicallyLinkedLibrary));
        string satelliteName = $"{BaseName}.resources";
        CSharpCompilation satellite = CSharpCompilation.Create(
            satelliteName,
            [CSharpSyntaxTree.ParseText($"""[assembly: System.Reflection.AssemblyCulture("{LocalizedCulture}")]""")],
            references,
            new(OutputKind.DynamicallyLinkedLibrary));
        using MemoryStream localizedResources = new();
        using ResourceWriter localizedWriter = new(localizedResources);
        localizedWriter.AddResource(TitleKey, LocalizedTitle);
        localizedWriter.AddResource(CountKey, LocalizedCount);
        localizedWriter.Generate();
        using MemoryStream satelliteImage = Emit(satellite, $"{baseName}.{LocalizedCulture}.resources", localizedResources.ToArray());
        using MemoryStream image = Emit(compilation, $"{baseName}.resources", resources);

        AssemblyLoadContext context = new(name: null, isCollectible: true);
        context.Resolving += (loadContext, name) =>
            name.Name == satelliteName && name.CultureName == LocalizedCulture
                ? loadContext.LoadFromStream(satelliteImage)
                : null;
        var type = context.LoadFromStream(image).GetType(typeName, throwOnError: true)!;
        Assert.Equal(!internalClass, type.IsPublic);
        BindingFlags binding = BindingFlags.Static | (internalClass ? BindingFlags.NonPublic : BindingFlags.Public);
        var managerProperty = type.GetProperty(nameof(ResourceManager), binding);
        var culture = type.GetProperty(CultureProperty, binding);
        var title = type.GetProperty(TitleKey, binding);
        var count = type.GetProperty(CountKey, binding);
        Assert.NotNull(managerProperty);
        Assert.NotNull(culture);
        Assert.NotNull(title);
        Assert.NotNull(count);
        Assert.True(new[] { managerProperty, culture, title, count }.All(property =>
            internalClass ? property.GetMethod!.IsAssembly : property.GetMethod!.IsPublic));
        MethodInfo? setter = culture.SetMethod;
        Assert.NotNull(setter);
        Assert.True(setter.IsStatic);
        Assert.True(internalClass ? setter.IsAssembly : setter.IsPublic);
        Assert.False(managerProperty.CanWrite);
        Assert.False(title.CanWrite);
        Assert.False(count.CanWrite);
        Assert.Equal(typeof(CultureInfo), culture.PropertyType);
        Assert.Equal(typeof(string), title.PropertyType);
        Assert.Equal(typeof(int), count.PropertyType);

        var manager = Assert.IsType<ResourceManager>(managerProperty.GetValue(null));
        Assert.Equal(baseName, manager.BaseName);
        Assert.Same(manager, managerProperty.GetValue(null));
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
        Assert.Null(culture.GetValue(null));
        CultureInfo localizedCulture = CultureInfo.GetCultureInfo(LocalizedCulture);
        culture.SetValue(null, localizedCulture);
        Assert.Same(localizedCulture, culture.GetValue(null));
        Assert.Equal(LocalizedTitle, Assert.IsType<string>(title.GetValue(null)));
        Assert.Equal(LocalizedCount, Assert.IsType<int>(count.GetValue(null)));
        culture.SetValue(null, null);
        Assert.Null(culture.GetValue(null));
        Assert.Equal(TitleValue, Assert.IsType<string>(title.GetValue(null)));
        Assert.Equal(CountValue, Assert.IsType<int>(count.GetValue(null)));
    }

    private static MemoryStream Emit(Compilation compilation, string manifestName, byte[] resources)
    {
        MemoryStream image = new();
        var result = compilation.Emit(
            image,
            manifestResources: [new ResourceDescription(manifestName, () => new MemoryStream(resources), isPublic: true)]);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
        image.Position = 0;

        return image;
    }

    /// <summary>
    ///  Provides a non-public resource type with a publicly nameable base type.
    /// </summary>
    private sealed class ResourceList : ArrayList;
}
