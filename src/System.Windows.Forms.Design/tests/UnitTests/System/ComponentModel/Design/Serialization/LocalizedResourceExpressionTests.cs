// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.CodeDom.Compiler;
using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Resources;
using System.Runtime.Loader;
using System.Runtime.Serialization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.VisualBasic;
using Microsoft.CSharp;
using Microsoft.DotNet.RemoteExecutor;
using Microsoft.VisualBasic;

namespace System.ComponentModel.Design.Serialization.Tests;

/// <summary>
///  Verifies the expressions, resource sets, and lookup behavior produced by designer localization.
/// </summary>
public class LocalizedResourceExpressionTests
{
    private const string FixtureName = "ResourceFixture";
    private const string ItemName = "item";
    private const string LookupName = "lookup";
    private const string CaptionKey = ItemName + "." + nameof(ResourceComponent.Caption);
    private const string CountKey = ItemName + "." + nameof(ResourceComponent.Count);
    private const string OtherCaptionKey = "other." + nameof(ResourceComponent.Caption);
    private const string LookupCaptionKey = LookupName + "." + nameof(ResourceComponent.Caption);
    private const string LookupCountKey = LookupName + "." + nameof(ResourceComponent.Count);
    private const string DefaultCaption = "Default caption";
    private static readonly CultureInfo s_parentCulture = CultureInfo.GetCultureInfo("fr");
    private static readonly CultureInfo s_editCulture = CultureInfo.GetCultureInfo("fr-CA");
    private static readonly CultureInfo s_siblingCulture = CultureInfo.GetCultureInfo("fr-FR");

    // Localized lookups share a declaration and resolve component keys from the nearest available culture.
    [StaFact]
    public void ResourceExpressions_UseQualifiedKeysAndCultureFallback()
    {
        MemoryResourceService resources = new();
        resources.Seed(CultureInfo.InvariantCulture, writer =>
        {
            writer.AddResource(CaptionKey, "Invariant caption");
            writer.AddResource(OtherCaptionKey, "Other invariant caption");
            writer.AddMetadata("ExistingNote", "Keep this metadata");
        });
        resources.Seed(s_parentCulture, writer =>
        {
            writer.AddResource(CaptionKey, "Parent caption");
            writer.AddResource(OtherCaptionKey, "Other parent caption");
        });
        resources.Seed(s_editCulture, writer =>
        {
            writer.AddResource(CaptionKey, "Child caption");
            writer.AddResource(OtherCaptionKey, "Old child caption");
        });
        using ServiceContainer services = new();
        services.AddService(typeof(IResourceService), resources);
        DesignerSerializationManager manager = new(services);
        using ResourceComponent root = new() { LoadLanguage = s_editCulture };
        using ResourceComponent item = new();
        using ResourceComponent other = new();
        ResourceExpressionSerializer serializer = new();
        CodeStatementCollection statements = new();
        CodeExpression caption;
        CodeExpression count;
        CodeExpression otherCaption;
        using (manager.CreateSession())
        {
            SetContext(manager, root, statements);
            ((IDesignerSerializationManager)manager).SetName(item, ItemName);
            ((IDesignerSerializationManager)manager).SetName(other, "other");
            caption = SerializeProperty(manager, item, ItemName, nameof(ResourceComponent.Caption),
                () => serializer.SerializeLookup(manager, "Child caption"));
            count = SerializeProperty(manager, item, ItemName, nameof(ResourceComponent.Count),
                () => serializer.SerializeLookup(manager, 42));
            otherCaption = SerializeProperty(manager, other, "other", nameof(ResourceComponent.Caption),
                () => serializer.SerializeLookup(manager, "Other parent caption"));
            serializer.WriteLocalized(manager, "LocalizedNote", "New caption note");
            serializer.WriteInvariant(manager, "DesignerVersion", 3);
            Assert.Empty(manager.Errors);
        }

        resources.CommitWrites();
        string variable = AssertDeclaration(Assert.Single(statements));
        AssertLookup(caption, variable, nameof(ResourceManager.GetString), CaptionKey);
        var cast = Assert.IsType<CodeCastExpression>(count);
        Assert.Equal(typeof(int).FullName, cast.TargetType.BaseType);
        AssertLookup(cast.Expression, variable, nameof(ResourceManager.GetObject), CountKey);
        AssertLookup(otherCaption, variable, nameof(ResourceManager.GetString), OtherCaptionKey);

        AssertEntries(resources.Read(s_editCulture), (CaptionKey, "Child caption"), (CountKey, 42), ("LocalizedNote", "New caption note"));
        AssertEntries(resources.Read(s_parentCulture), (CaptionKey, "Parent caption"), (OtherCaptionKey, "Other parent caption"));
        AssertEntries(resources.Read(CultureInfo.InvariantCulture),
            (CaptionKey, "Invariant caption"), (OtherCaptionKey, "Other invariant caption"), (CountKey, 42),
            ("LocalizedNote", "New caption note"), ("DesignerVersion", 3));
        AssertEntries(resources.Read(CultureInfo.InvariantCulture, metadata: true), ("ExistingNote", "Keep this metadata"));

        (CultureInfo Culture, string Caption, string OtherCaption)[] expectedValues =
        [
            (s_editCulture, "Child caption", "Other parent caption"),
            (s_siblingCulture, "Parent caption", "Other parent caption"),
            (CultureInfo.InvariantCulture, "Invariant caption", "Other invariant caption")
        ];
        foreach (var (culture, expectedCaption, expectedOtherCaption) in expectedValues)
        {
            using IDisposable session = manager.CreateSession();
            root.LoadLanguage = culture;
            SetContext(manager, root, statements);
            ResourceCodeDomSerializer.Default.Deserialize(manager, statements);
            Assert.Equal(expectedCaption, CodeDomSerializer.Default.Deserialize(manager, caption));
            Assert.Equal(42, CodeDomSerializer.Default.Deserialize(manager, count));
            Assert.Equal(expectedOtherCaption, CodeDomSerializer.Default.Deserialize(manager, otherCaption));
            Assert.Equal("Invariant caption", ResourceCodeDomSerializer.DeserializeInvariant(manager, CaptionKey));
            Assert.Equal(3, ResourceCodeDomSerializer.DeserializeInvariant(manager, "DesignerVersion"));
            Assert.Empty(manager.Errors);
        }
    }

    // Without explicit invariant seeding, property defaults still determine where new values are saved.
    [StaTheory]
    [InlineData(nameof(ResourceComponent.Caption), null, true, false)]
    [InlineData(nameof(ResourceComponent.Caption), DefaultCaption, false, false)]
    [InlineData(nameof(ResourceComponent.Count), 42, true, true)]
    public void ResourceExpression_OptionalInvariantSeedUsesPropertyDefaults(
        string propertyName, object? value, bool writeLocalized, bool writeInvariant)
    {
        MemoryResourceService resources = new();
        using ServiceContainer services = new();
        services.AddService(typeof(IResourceService), resources);
        DesignerSerializationManager manager = new(services);
        using ResourceComponent root = new() { LoadLanguage = s_editCulture };
        using ResourceComponent item = new();
        ResourceExpressionSerializer serializer = new();
        CodeStatementCollection statements = new();
        using (manager.CreateSession())
        {
            SetContext(manager, root, statements);
            ((IDesignerSerializationManager)manager).SetName(item, ItemName);
            TypeDescriptor.GetProperties(item)[propertyName]!.SetValue(item, value);
            CodeExpression expression = SerializeProperty(manager, item, ItemName, propertyName,
                () => serializer.SerializeWithoutInvariant(manager, value));
            string variable = AssertDeclaration(Assert.Single(statements));
            if (value is int)
            {
                var cast = Assert.IsType<CodeCastExpression>(expression);
                Assert.Equal(typeof(int).FullName, cast.TargetType.BaseType);
                AssertLookup(cast.Expression, variable, nameof(ResourceManager.GetObject), CountKey);
            }
            else
            {
                AssertLookup(expression, variable, nameof(ResourceManager.GetString), CaptionKey);
            }

            Assert.Empty(manager.Errors);
        }

        resources.CommitWrites();
        string key = $"{ItemName}.{propertyName}";
        AssertEntriesOrNoResource(resources, s_editCulture, writeLocalized, key, value);
        AssertEntriesOrNoResource(resources, CultureInfo.InvariantCulture, writeInvariant, key, value);
    }

    // A value that cannot be serialized produces neither a resource lookup nor a writer.
    [StaFact]
    public void ResourceExpression_UnsupportedValueDoesNotCreateResources()
    {
        MemoryResourceService resources = new();
        using ServiceContainer services = new();
        services.AddService(typeof(IResourceService), resources);
        DesignerSerializationManager manager = new(services);
        using ResourceComponent root = new() { LoadLanguage = s_editCulture };
        using ResourceComponent item = new();
        ResourceExpressionSerializer serializer = new();
        CodeStatementCollection statements = new();
        using IDisposable session = manager.CreateSession();
        SetContext(manager, root, statements);
        Assert.Null(serializer.SerializeLookup(manager, item));
        Assert.Empty(statements);
        Assert.False(resources.HasPendingWrites);
        Assert.Empty(manager.Errors);
    }

    // Resetting the last child override restores the inherited value or the property's default.
    [StaTheory]
    [InlineData(true, "Parent caption")]
    [InlineData(false, DefaultCaption)]
    public void ResourceExpression_ResetLastOverride(bool seedParent, string expectedCaption)
    {
        MemoryResourceService resources = new();
        if (seedParent)
        {
            resources.Seed(s_parentCulture, writer => writer.AddResource(CaptionKey, expectedCaption));
        }

        resources.Seed(s_editCulture, writer => writer.AddResource(CaptionKey, "Child caption"));
        using ServiceContainer services = new();
        services.AddService(typeof(IResourceService), resources);
        DesignerSerializationManager manager = new(services);
        using ResourceComponent root = new() { LoadLanguage = s_editCulture };
        using ResourceComponent item = new() { Caption = expectedCaption };
        ResourceExpressionSerializer serializer = new();
        CodeStatementCollection statements = new();
        using (manager.CreateSession())
        {
            SetContext(manager, root, statements);
            ((IDesignerSerializationManager)manager).SetName(item, ItemName);
            CodeExpression expression = SerializeProperty(manager, item, ItemName, nameof(ResourceComponent.Caption),
                () => serializer.SerializeWithoutInvariant(manager, item.Caption));
            AssertLookup(expression, AssertDeclaration(Assert.Single(statements)), nameof(ResourceManager.GetString), CaptionKey);
            Assert.Empty(manager.Errors);
        }

        resources.CommitWrites();
        AssertEntries(resources.Read(s_editCulture));
        AssertEntriesOrNoResource(resources, s_parentCulture, seedParent, CaptionKey, expectedCaption);
        AssertEntriesOrNoResource(resources, CultureInfo.InvariantCulture, false, CaptionKey, null);
        using IDisposable session = manager.CreateSession();
        SetContext(manager, root, statements);
        var resourceManager = Assert.IsAssignableFrom<ComponentResourceManager>(ResourceCodeDomSerializer.Default.Deserialize(manager, statements));
        using ResourceComponent reloaded = new();
        resourceManager.ApplyResources(reloaded, ItemName);
        Assert.Equal(expectedCaption, reloaded.Caption);
        Assert.Empty(manager.Errors);
    }

    // Malformed invariant resources are reported without replacing their file on a localized save.
    [StaFact]
    public void ResourceExpression_InvalidInvariantResourcesAreNotReplaced()
    {
        MemoryResourceService resources = new();
        resources.SeedInvalid(CultureInfo.InvariantCulture);
        using ServiceContainer services = new();
        services.AddService(typeof(IResourceService), resources);
        DesignerSerializationManager manager = new(services);
        using ResourceComponent root = new() { LoadLanguage = s_editCulture };
        ResourceExpressionSerializer serializer = new();
        using (manager.CreateSession())
        {
            SetContext(manager, root, new CodeStatementCollection());
            serializer.WriteLocalized(manager, CaptionKey, "Localized caption");
            var error = Assert.IsType<SerializationException>(Assert.Single(manager.Errors));
            Assert.IsType<ArgumentException>(error.InnerException);
        }

        resources.CommitWrites();
        AssertEntries(resources.Read(s_editCulture), (CaptionKey, "Localized caption"));
        Assert.Throws<ArgumentException>(() => resources.Read(CultureInfo.InvariantCulture));
    }

    // Metadata wins over legacy data and is updated or removed without leaving a conflicting resource entry.
    [StaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void LocalizedSerialization_ReplacesOrRemovesLegacyMetadata(bool retain)
    {
        const string MetadataKey = "item.DesignNote";
        MemoryResourceService resources = new();
        resources.Seed(CultureInfo.InvariantCulture, writer =>
        {
            writer.AddResource(CaptionKey, "Invariant caption");
            writer.AddResource(MetadataKey, "Legacy note");
            writer.AddMetadata(MetadataKey, "Previous note");
        });
        using ServiceContainer services = new();
        services.AddService(typeof(IResourceService), resources);
        DesignerSerializationManager manager = new(services);
        using ResourceComponent root = new() { LoadLanguage = s_editCulture };
        using (manager.CreateSession())
        {
            SetContext(manager, root, new CodeStatementCollection());
            AssertEntries(ResourceCodeDomSerializer.GetMetadataEnumerator(manager),
                (CaptionKey, "Invariant caption"), (MetadataKey, "Previous note"));
            ResourceCodeDomSerializer.SerializeMetadata(manager, MetadataKey, "New note", retain);
            Assert.Empty(manager.Errors);
        }

        resources.CommitWrites();
        AssertEntries(resources.Read(CultureInfo.InvariantCulture), (CaptionKey, "Invariant caption"));
        AssertEntries(resources.Read(CultureInfo.InvariantCulture, metadata: true), retain ? [(MetadataKey, "New note")] : []);
        Assert.Null(resources.GetResourceReader(s_editCulture));
    }

    // Both code generators preserve ApplyResources and resource lookup assignments across a culture fallback.
    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResourceExpressions_CompileAndRestoreProperties(bool visualBasic)
    {
        MemoryResourceService resources = new();
        using ServiceContainer services = new();
        services.AddService(typeof(IResourceService), resources);
        DesignerSerializationManager manager = new(services);
        using ResourceComponent root = new();
        using ResourceComponent item = new();
        using ResourceComponent lookup = new();
        ResourceExpressionSerializer expressionSerializer = new();
        LocalizationCodeDomSerializer serializer = new(CodeDomLocalizationModel.PropertyReflection, CodeDomSerializer.Default);
        CodeMemberMethod apply = new()
        {
            Name = "Apply",
            Attributes = MemberAttributes.Public | MemberAttributes.Static
        };
        apply.Parameters.Add(new CodeParameterDeclarationExpression(typeof(ResourceComponent), ItemName));
        apply.Parameters.Add(new CodeParameterDeclarationExpression(typeof(ResourceComponent), LookupName));
        using (manager.CreateSession())
        {
            SetContext(manager, root, apply.Statements);
            ((IDesignerSerializationManager)manager).SetName(item, ItemName);
            expressionSerializer.RegisterComponent(manager, item, ItemName);
            SerializeProperty(manager, item, ItemName, nameof(ResourceComponent.Caption), () => Assert.Null(serializer.Serialize(manager, "Restored")));
            SerializeProperty(manager, item, ItemName, nameof(ResourceComponent.Count), () => Assert.Null(serializer.Serialize(manager, 42)));
            ((IDesignerSerializationManager)manager).SetName(lookup, LookupName);
            AddLookupAssignment(nameof(ResourceComponent.Caption), "Invariant lookup");
            AddLookupAssignment(nameof(ResourceComponent.Count), 7);
            Assert.Empty(manager.Errors);
        }

        resources.CommitWrites();
        Assert.Equal(4, apply.Statements.Count);
        string variable = AssertDeclaration(apply.Statements[0]);
        var statement = Assert.IsType<CodeExpressionStatement>(apply.Statements[1]);
        var invocation = Assert.IsType<CodeMethodInvokeExpression>(statement.Expression);
        Assert.Equal(nameof(ComponentResourceManager.ApplyResources), invocation.Method.MethodName);
        Assert.Equal(variable, Assert.IsType<CodeVariableReferenceExpression>(invocation.Method.TargetObject).VariableName);
        Assert.Equal(2, invocation.Parameters.Count);
        Assert.Equal(ItemName, Assert.IsType<CodeVariableReferenceExpression>(invocation.Parameters[0]).VariableName);
        Assert.Equal(ItemName, Assert.IsType<CodePrimitiveExpression>(invocation.Parameters[1]).Value);

        AssertEntries(resources.Read(CultureInfo.InvariantCulture),
            (CaptionKey, "Restored"), (CountKey, 42), (LookupCaptionKey, "Invariant lookup"), (LookupCountKey, 7));
        resources.Seed(s_parentCulture, writer =>
        {
            writer.AddResource(CaptionKey, "Parent caption");
            writer.AddResource(LookupCaptionKey, "Parent lookup");
        });
        using (manager.CreateSession())
        {
            root.LoadLanguage = s_editCulture;
            SetContext(manager, root, apply.Statements);
            ((IDesignerSerializationManager)manager).SetName(item, ItemName);
            ((IDesignerSerializationManager)manager).SetName(lookup, LookupName);
            ResourceCodeDomSerializer.Default.Deserialize(manager, apply.Statements);
            Assert.Empty(manager.Errors);
            Assert.Equal("Parent caption", item.Caption);
            Assert.Equal(42, item.Count);
            Assert.Equal("Parent lookup", lookup.Caption);
            Assert.Equal(7, lookup.Count);
        }

        CodeNamespace codeNamespace = new();
        CodeTypeDeclaration fixture = new(FixtureName);
        fixture.Members.Add(apply);
        codeNamespace.Types.Add(fixture);
        CodeCompileUnit unit = new();
        unit.Namespaces.Add(codeNamespace);
        unit.UserData["AllowLateBound"] = false;
        using CodeDomProvider provider = visualBasic ? new VBCodeProvider() : new CSharpCodeProvider();
        using StringWriter source = new(CultureInfo.InvariantCulture);
        provider.GenerateCodeFromCompileUnit(unit, source, new CodeGeneratorOptions());
        RemoteExecutor.Invoke(
            static (language, encodedSource, encodedResources) => CompileAndApply(language, encodedSource, encodedResources),
            visualBasic.ToString(),
            Convert.ToBase64String(Encoding.UTF8.GetBytes(source.ToString())),
            $"{GetRuntimeResources(resources, CultureInfo.InvariantCulture)};{GetRuntimeResources(resources, s_parentCulture)}").Dispose();

        void AddLookupAssignment(string propertyName, object value)
        {
            CodeExpression expression = SerializeProperty(manager, lookup, LookupName, propertyName,
                () => expressionSerializer.SerializeLookup(manager, value));
            apply.Statements.Add(new CodeAssignStatement(
                new CodePropertyReferenceExpression(new CodeVariableReferenceExpression(LookupName), propertyName),
                expression));
        }
    }

    private static string GetRuntimeResources(MemoryResourceService resources, CultureInfo culture)
    {
        using MemoryStream image = new();
        using ResourceWriter runtimeResources = new(image);
        using var reader = Assert.IsType<ResXResourceReader>(resources.GetResourceReader(culture));
        foreach (DictionaryEntry entry in reader)
        {
            runtimeResources.AddResource((string)entry.Key, entry.Value);
        }

        runtimeResources.Generate();
        return Convert.ToBase64String(image.ToArray());
    }

    private static void CompileAndApply(string language, string encodedSource, string encodedResources)
    {
        string source = Encoding.UTF8.GetString(Convert.FromBase64String(encodedSource));
        string[] images = encodedResources.Split(';');
        string coreLib = typeof(object).Assembly.Location;
        MetadataReference[] references =
        [
            MetadataReference.CreateFromFile(coreLib),
            MetadataReference.CreateFromFile(Path.Join(Path.GetDirectoryName(coreLib), "System.Runtime.dll")),
            MetadataReference.CreateFromFile(typeof(Component).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(ComponentResourceManager).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Strings).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(ResourceComponent).Assembly.Location)
        ];
        Compilation compilation = bool.Parse(language)
            ? VisualBasicCompilation.Create(FixtureName, [VisualBasicSyntaxTree.ParseText(source)], references,
                new VisualBasicCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optionStrict: OptionStrict.On))
            : CSharpCompilation.Create(FixtureName, [CSharpSyntaxTree.ParseText(source)], references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        CSharpCompilation satellite = CSharpCompilation.Create(
            $"{FixtureName}.resources",
            [CSharpSyntaxTree.ParseText("[assembly: System.Reflection.AssemblyCulture(\"fr\")]")],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        AssemblyLoadContext loadContext = new(nameof(LocalizedResourceExpressionTests));
        LoadAssembly(satellite, $"{FixtureName}.fr.resources", images[1]);
        Assembly assembly = LoadAssembly(compilation, $"{FixtureName}.resources", images[0]);
        var fixture = assembly.GetType(FixtureName, throwOnError: true)!;
        var method = fixture.GetMethod("Apply", BindingFlags.Public | BindingFlags.Static);
        Assert.NotNull(method);
        CultureInfo.CurrentUICulture = s_editCulture;
        using ResourceComponent item = new();
        using ResourceComponent lookup = new();
        method.Invoke(null, [item, lookup]);
        Assert.Equal("Parent caption", item.Caption);
        Assert.Equal(42, item.Count);
        Assert.Equal("Parent lookup", lookup.Caption);
        Assert.Equal(7, lookup.Count);

        Assembly LoadAssembly(Compilation output, string resourceName, string encodedImage)
        {
            byte[] resources = Convert.FromBase64String(encodedImage);
            using MemoryStream image = new();
            var result = output.Emit(image, manifestResources:
                [new ResourceDescription(resourceName, () => new MemoryStream(resources), isPublic: true)]);
            Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
            image.Position = 0;
            return loadContext.LoadFromStream(image);
        }
    }

    private static void SetContext(IDesignerSerializationManager manager, ResourceComponent root, CodeStatementCollection statements)
    {
        manager.SetName(root, FixtureName);
        manager.Context.Push(new RootContext(new CodeThisReferenceExpression(), root));
        manager.Context.Push(statements);
    }

    private static CodeExpression SerializeProperty(
        IDesignerSerializationManager manager, ResourceComponent component, string name, string propertyName, Func<CodeExpression?> serialize)
    {
        CodeExpression? expression = null;
        SerializeProperty(manager, component, name, propertyName, () => { expression = serialize(); });

        return Assert.IsAssignableFrom<CodeExpression>(expression);
    }

    private static void SerializeProperty(
        IDesignerSerializationManager manager, ResourceComponent component, string name, string propertyName, Action serialize)
    {
        PropertyDescriptor property = TypeDescriptor.GetProperties(component)[propertyName]!;
        manager.Context.Push(property);
        manager.Context.Push(new ExpressionContext(
            new CodePropertyReferenceExpression(new CodeVariableReferenceExpression(name), propertyName), property.PropertyType, component));
        try
        {
            serialize();
        }
        finally
        {
            manager.Context.Pop();
            manager.Context.Pop();
        }
    }

    private static string AssertDeclaration(object? statement)
    {
        var declaration = Assert.IsType<CodeVariableDeclarationStatement>(statement);
        Assert.Equal(typeof(ComponentResourceManager).FullName, declaration.Type.BaseType);
        var create = Assert.IsType<CodeObjectCreateExpression>(declaration.InitExpression);
        Assert.Equal(declaration.Type.BaseType, create.CreateType.BaseType);
        Assert.Equal(FixtureName, Assert.IsType<CodeTypeOfExpression>(Assert.Single(create.Parameters)).Type.BaseType);
        return declaration.Name;
    }

    private static void AssertLookup(CodeExpression expression, string variable, string method, string key)
    {
        var invocation = Assert.IsType<CodeMethodInvokeExpression>(expression);
        Assert.Equal(method, invocation.Method.MethodName);
        Assert.Equal(variable, Assert.IsType<CodeVariableReferenceExpression>(invocation.Method.TargetObject).VariableName);
        Assert.Equal(key, Assert.IsType<CodePrimitiveExpression>(Assert.Single(invocation.Parameters)).Value);
    }

    private static void AssertEntries(IDictionaryEnumerator? enumerator, params (string Key, object? Value)[] expected)
    {
        Assert.NotNull(enumerator);
        List<(string Key, object? Value)> entries = [];
        while (enumerator.MoveNext())
        {
            entries.Add(((string)enumerator.Key, enumerator.Value));
        }

        Assert.Equal(expected.OrderBy(entry => entry.Key, StringComparer.Ordinal), entries.OrderBy(entry => entry.Key, StringComparer.Ordinal));
    }

    private static void AssertEntriesOrNoResource(
        MemoryResourceService resources, CultureInfo culture, bool written, string key, object? value)
    {
        if (written)
        {
            AssertEntries(resources.Read(culture), (key, value));
        }
        else
        {
            using var reader = resources.GetResourceReader(culture);
            Assert.Null(reader);
        }
    }

    /// <summary>
    ///  Supplies designer language and ordinary properties without a design host or window.
    /// </summary>
    public sealed class ResourceComponent : Component
    {
        public CultureInfo LoadLanguage { get; set; } = CultureInfo.InvariantCulture;

        [DefaultValue(DefaultCaption)]
        public string? Caption { get; set; } = DefaultCaption;

        public int Count { get; set; }
    }

    /// <summary>
    ///  Exposes the resource operations available to CodeDOM serializers.
    /// </summary>
    private sealed class ResourceExpressionSerializer : CodeDomSerializer
    {
        internal CodeExpression? SerializeLookup(IDesignerSerializationManager manager, object value)
            => SerializeToResourceExpression(manager, value);

        internal CodeExpression? SerializeWithoutInvariant(IDesignerSerializationManager manager, object? value)
            => SerializeToResourceExpression(manager, value, ensureInvariant: false);

        internal void WriteInvariant(IDesignerSerializationManager manager, string key, object value)
            => SerializeResourceInvariant(manager, key, value);

        internal void WriteLocalized(IDesignerSerializationManager manager, string key, object value)
            => SerializeResource(manager, key, value);

        internal void RegisterComponent(IDesignerSerializationManager manager, ResourceComponent component, string name)
            => SetExpression(manager, component, new CodeVariableReferenceExpression(name));
    }

    /// <summary>
    ///  Keeps read snapshots separate from the ResX writers used during a serialization session.
    /// </summary>
    private sealed class MemoryResourceService : IResourceService
    {
        private readonly Dictionary<CultureInfo, byte[]> _images = [];
        private readonly Dictionary<CultureInfo, (ResXResourceWriter Writer, MemoryStream Image)> _pending = [];

        internal bool HasPendingWrites => _pending.Count != 0;

        public IResourceReader? GetResourceReader(CultureInfo info)
            => _images.TryGetValue(info, out byte[]? image) ? new ResXResourceReader(new MemoryStream(image)) : null;

        public IResourceWriter GetResourceWriter(CultureInfo info)
        {
            if (!_pending.TryGetValue(info, out var output))
            {
                MemoryStream image = new();
                output = (new ResXResourceWriter(image), image);
                _pending.Add(info, output);
            }

            return output.Writer;
        }

        internal void Seed(CultureInfo culture, Action<ResXResourceWriter> seed)
        {
            using MemoryStream image = new();
            using (ResXResourceWriter writer = new(image))
            {
                seed(writer);
            }

            _images.Add(culture, image.ToArray());
        }

        internal void SeedInvalid(CultureInfo culture)
            => _images.Add(culture, "<root><data>"u8.ToArray());

        internal void CommitWrites()
        {
            foreach (var (culture, (_, image)) in _pending)
            {
                Assert.False(image.CanWrite);
                _images[culture] = image.ToArray();
            }

            _pending.Clear();
        }

        internal IDictionaryEnumerator Read(CultureInfo culture, bool metadata = false)
        {
            using var reader = Assert.IsType<ResXResourceReader>(GetResourceReader(culture));
            return metadata ? reader.GetMetadataEnumerator() : reader.GetEnumerator();
        }
    }
}
