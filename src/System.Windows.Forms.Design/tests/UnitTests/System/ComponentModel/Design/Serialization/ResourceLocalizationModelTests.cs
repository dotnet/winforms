// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.CodeDom.Compiler;
using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Resources;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.VisualBasic;
using Microsoft.CSharp;
using Microsoft.DotNet.RemoteExecutor;
using Microsoft.VisualBasic;

namespace System.ComponentModel.Design.Serialization.Tests;

/// <summary>
///  Tests the localization provider with a non-visual designer host.
/// </summary>
public class ResourceLocalizationModelTests
{
    private const string LanguageProperty = "Language";
    private const string LoadLanguageProperty = "LoadLanguage";
    private const string LocalizableProperty = "Localizable";
    private const string TextResourceKey = "$this." + nameof(LocalizationRoot.Text);
    private const string FixtureName = "LocalizationFixture";
    private const string SavedValue = "Saved value";

    // The enabled model selects literal assignment, resource lookup, or ApplyResources.
    // Opting out at the root or on a property preserves literal assignment.
    [StaTheory]
    [InlineData(CodeDomLocalizationModel.None, true, nameof(LocalizationRoot.Text))]
    [InlineData(CodeDomLocalizationModel.PropertyAssignment, true, nameof(LocalizationRoot.Text))]
    [InlineData(CodeDomLocalizationModel.PropertyReflection, true, nameof(LocalizationRoot.Text))]
    [InlineData(CodeDomLocalizationModel.PropertyAssignment, false, nameof(LocalizationRoot.Text))]
    [InlineData(CodeDomLocalizationModel.PropertyReflection, false, nameof(LocalizationRoot.Text))]
    [InlineData(CodeDomLocalizationModel.PropertyAssignment, true, nameof(LocalizationRoot.Identifier))]
    [InlineData(CodeDomLocalizationModel.PropertyReflection, true, nameof(LocalizationRoot.Identifier))]
    public void SerializeProperty_ModelControlsResourceOutputAndRoundTrip(
        CodeDomLocalizationModel model,
        bool localizable,
        string propertyName)
    {
        MemoryResourceService resources = new();
        using ServiceContainer services = new();
        services.AddService(typeof(IResourceService), resources);
        using DesignSurface surface = new(services);
        using CodeDomLocalizationProvider provider = new(surface, model);
        LocalizationRoot root = LoadRoot(surface);
        GetProperty(root, LocalizableProperty).SetValue(root, localizable);
        PropertyDescriptor property = GetProperty(root, propertyName);
        property.SetValue(root, SavedValue);

        DesignerSerializationManager manager = CreateManager(surface);
        IDesignerSerializationManager serializationManager = manager;
        serializationManager.AddSerializationProvider(provider);
        CodeStatementCollection statements = new();
        using (manager.CreateSession())
        {
            serializationManager.SetName(root, FixtureName);
            PropertySerializer.SetRootContext(manager, root);
            PropertySerializer.WriteProperty(manager, statements, root, property);
            Assert.Empty(manager.Errors);
        }

        bool usesResource = localizable && propertyName == nameof(LocalizationRoot.Text)
            && model != CodeDomLocalizationModel.None;
        if (!usesResource)
        {
            CodeAssignStatement assignment = Assert.IsType<CodeAssignStatement>(Assert.Single(statements));
            AssertAssignmentTarget(assignment, propertyName);
            Assert.Equal(SavedValue, Assert.IsType<CodePrimitiveExpression>(assignment.Right).Value);
            Assert.Null(resources.Image);
        }
        else
        {
            Assert.Equal(2, statements.Count);
            var declaration = Assert.IsType<CodeVariableDeclarationStatement>(statements[0]);
            Assert.Equal(typeof(ComponentResourceManager).FullName, declaration.Type.BaseType);

            CodeMethodInvokeExpression invocation;
            if (model == CodeDomLocalizationModel.PropertyAssignment)
            {
                var assignment = Assert.IsType<CodeAssignStatement>(statements[1]);
                AssertAssignmentTarget(assignment, propertyName);
                invocation = Assert.IsType<CodeMethodInvokeExpression>(assignment.Right);
                Assert.Equal(nameof(ResourceManager.GetString), invocation.Method.MethodName);
                Assert.Equal(TextResourceKey, Assert.IsType<CodePrimitiveExpression>(Assert.Single(invocation.Parameters)).Value);
            }
            else
            {
                var statement = Assert.IsType<CodeExpressionStatement>(statements[1]);
                invocation = Assert.IsType<CodeMethodInvokeExpression>(statement.Expression);
                Assert.Equal(nameof(ComponentResourceManager.ApplyResources), invocation.Method.MethodName);
                Assert.Equal(2, invocation.Parameters.Count);
                Assert.IsType<CodeThisReferenceExpression>(invocation.Parameters[0]);
                Assert.Equal("$this", Assert.IsType<CodePrimitiveExpression>(invocation.Parameters[1]).Value);
            }

            var reference = Assert.IsType<CodeVariableReferenceExpression>(invocation.Method.TargetObject);
            Assert.Equal(declaration.Name, reference.VariableName);
            using var reader = resources.GetResourceReader(CultureInfo.InvariantCulture);
            Assert.NotNull(reader);
            DictionaryEntry entry = Assert.Single(reader.Cast<DictionaryEntry>());
            Assert.Equal(TextResourceKey, entry.Key);
            Assert.Equal(SavedValue, entry.Value);
        }

        AssertGeneratedCodeRoundTrips(statements, propertyName, resources.Image);
    }

    // At the invariant language, only assignment forces a default-valued property to be written,
    // and it leaves inherited read-only properties alone. Reflection also writes defaults when
    // the designer loaded a non-invariant language.
    [StaTheory]
    [InlineData(CodeDomLocalizationModel.None, null, null, false, false)]
    [InlineData(CodeDomLocalizationModel.PropertyAssignment, null, null, false, true)]
    [InlineData(CodeDomLocalizationModel.PropertyAssignment, null, null, true, false)]
    [InlineData(CodeDomLocalizationModel.PropertyReflection, null, null, false, false)]
    [InlineData(CodeDomLocalizationModel.PropertyReflection, "fr-FR", null, false, true)]
    [InlineData(CodeDomLocalizationModel.PropertyReflection, null, "fr-FR", false, false)]
    public void ShouldSerialize_DefaultValueHonorsModelAndInheritance(
        CodeDomLocalizationModel model,
        string? cultureName,
        string? pendingCultureName,
        bool inheritedReadOnly,
        bool expected)
    {
        using DesignSurface surface = new();
        using CodeDomLocalizationProvider provider = new(surface, model);
        LocalizationRoot root;
        if (cultureName is null)
        {
            root = LoadRoot(surface);
        }
        else
        {
            CultureInfo culture = CultureInfo.GetCultureInfo(cultureName);
            surface.BeginLoad(new LocalizationLoader(culture));
            root = GetRoot(surface);
            Assert.Equal(culture, GetProperty(root, LoadLanguageProperty).GetValue(root));
        }

        if (pendingCultureName is not null)
        {
            CultureInfo pendingCulture = CultureInfo.GetCultureInfo(pendingCultureName);
            PropertyDescriptor language = GetProperty(root, LanguageProperty);
            language.SetValue(root, pendingCulture);
            Assert.Equal(pendingCulture, language.GetValue(root));
            Assert.Equal(CultureInfo.InvariantCulture, GetProperty(root, LoadLanguageProperty).GetValue(root));
        }

        GetProperty(root, LocalizableProperty).SetValue(root, true);
        PropertyDescriptor text = GetProperty(root, nameof(LocalizationRoot.Text));
        Assert.False(text.ShouldSerializeValue(root));

        DesignerSerializationManager manager = CreateManager(surface);
        IDesignerSerializationManager serializationManager = manager;
        serializationManager.AddSerializationProvider(provider);
        using IDisposable session = manager.CreateSession();
        PropertySerializer.SetRootContext(manager, root);
        serializationManager.Context.Push(inheritedReadOnly ? InheritanceAttribute.InheritedReadOnly : InheritanceAttribute.NotInherited);
        serializationManager.Context.Push(text);
        var serializer = Assert.IsAssignableFrom<MemberCodeDomSerializer>(
            manager.GetSerializer(text.GetType(), typeof(MemberCodeDomSerializer)));
        Assert.Equal(expected, serializer.ShouldSerialize(manager, root, text));
    }

    // Reflection stores every localized property but applies the saved values only once per root.
    [StaFact]
    public void SerializeProperties_ReflectionEmitsOneApplyResourcesCallForRoot()
    {
        MemoryResourceService resources = new();
        using ServiceContainer services = new();
        services.AddService(typeof(IResourceService), resources);
        using DesignSurface surface = new(services);
        using CodeDomLocalizationProvider provider = new(surface, CodeDomLocalizationModel.PropertyReflection);
        LocalizationRoot root = LoadRoot(surface);
        GetProperty(root, LocalizableProperty).SetValue(root, true);
        root.Text = SavedValue;
        root.Caption = "Saved caption";

        DesignerSerializationManager manager = CreateManager(surface);
        IDesignerSerializationManager serializationManager = manager;
        serializationManager.AddSerializationProvider(provider);
        CodeStatementCollection statements = new();
        using (manager.CreateSession())
        {
            serializationManager.SetName(root, FixtureName);
            PropertySerializer.SetRootContext(manager, root);
            PropertySerializer.WriteProperty(manager, statements, root, GetProperty(root, nameof(LocalizationRoot.Text)));
            PropertySerializer.WriteProperty(manager, statements, root, GetProperty(root, nameof(LocalizationRoot.Caption)));
            Assert.Empty(manager.Errors);
        }

        Assert.Equal(2, statements.Count);
        Assert.IsType<CodeVariableDeclarationStatement>(statements[0]);
        var call = Assert.IsType<CodeExpressionStatement>(statements[1]);
        Assert.Equal(nameof(ComponentResourceManager.ApplyResources), Assert.IsType<CodeMethodInvokeExpression>(call.Expression).Method.MethodName);
        using var reader = resources.GetResourceReader(CultureInfo.InvariantCulture);
        Assert.NotNull(reader);
        Dictionary<string, object?> entries = reader.Cast<DictionaryEntry>().ToDictionary(entry => (string)entry.Key, entry => entry.Value);
        Assert.Equal(2, entries.Count);
        Assert.Equal(SavedValue, entries[TextResourceKey]);
        Assert.Equal(root.Caption, entries["$this." + nameof(LocalizationRoot.Caption)]);
    }

    // Design-time language properties apply only to the root and return to defaults when reset.
    [StaFact]
    public void RootProperties_SelectLanguageAndResetLocalization()
    {
        using DesignSurface surface = new();
        using CodeDomLocalizationProvider provider = new(surface, CodeDomLocalizationModel.PropertyAssignment);
        LocalizationRoot root = LoadRoot(surface);
        var host = Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
        var child = Assert.IsType<Component>(host.CreateComponent(typeof(Component)));
        Assert.Null(TypeDescriptor.GetProperties(child)[LocalizableProperty]);
        Assert.Null(TypeDescriptor.GetProperties(child)[LanguageProperty]);
        Assert.Null(TypeDescriptor.GetProperties(child)[LoadLanguageProperty]);

        PropertyDescriptor language = GetProperty(root, LanguageProperty);
        PropertyDescriptor localizable = GetProperty(root, LocalizableProperty);
        PropertyDescriptor loadLanguage = GetProperty(root, LoadLanguageProperty);
        Assert.Equal(CultureInfo.InvariantCulture, language.GetValue(root));
        Assert.Equal(CultureInfo.InvariantCulture, loadLanguage.GetValue(root));
        Assert.Equal(false, localizable.GetValue(root));
        Assert.False(loadLanguage.IsBrowsable);
        Assert.False(language.ShouldSerializeValue(root));
        Assert.False(localizable.ShouldSerializeValue(root));

        CultureInfo selectedLanguage = CultureInfo.GetCultureInfo("fr-FR");
        language.SetValue(root, selectedLanguage);
        Assert.Equal(selectedLanguage, language.GetValue(root));
        Assert.Equal(true, localizable.GetValue(root));
        Assert.Equal(CultureInfo.InvariantCulture, loadLanguage.GetValue(root));
        Assert.True(language.ShouldSerializeValue(root));
        Assert.True(localizable.ShouldSerializeValue(root));

        language.ResetValue(root);
        Assert.Equal(CultureInfo.InvariantCulture, language.GetValue(root));
        Assert.Equal(true, localizable.GetValue(root));

        language.SetValue(root, selectedLanguage);
        localizable.ResetValue(root);
        Assert.Equal(CultureInfo.InvariantCulture, language.GetValue(root));
        Assert.Equal(false, localizable.GetValue(root));
        Assert.False(language.ShouldSerializeValue(root));
        Assert.False(localizable.ShouldSerializeValue(root));
    }

    // The actual Language descriptor uses the caller's culture list, including an empty list,
    // and does not observe edits to the original array.
    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void LanguageConverter_UsesSnapshotOfSuppliedCultures(bool empty)
    {
        CultureInfo french = CultureInfo.GetCultureInfo("fr-FR");
        CultureInfo japanese = CultureInfo.GetCultureInfo("ja-JP");
        CultureInfo?[] cultures = empty ? [] : [CultureInfo.InvariantCulture, french];
        using DesignSurface surface = new();
        using CodeDomLocalizationProvider provider = new(surface, CodeDomLocalizationModel.PropertyReflection, cultures);
        LocalizationRoot root = LoadRoot(surface);
        PropertyDescriptor language = GetProperty(root, LanguageProperty);

        if (!empty)
        {
            cultures[1] = japanese;
        }

        CultureInfo[] expected = empty ? [] : [CultureInfo.InvariantCulture, french];
        var context = new LanguageContext(root, language);
        Assert.Equal(expected, language.Converter.GetStandardValues(context)!.Cast<CultureInfo>());
    }

    // Without a supplied list, the Language descriptor offers the regular runtime cultures.
    [StaFact]
    public void LanguageConverter_WithoutFilterOffersRuntimeCultures()
    {
        using DesignSurface surface = new();
        using CodeDomLocalizationProvider provider = new(surface, CodeDomLocalizationModel.PropertyAssignment);
        LocalizationRoot root = LoadRoot(surface);
        PropertyDescriptor language = GetProperty(root, LanguageProperty);
        var context = new LanguageContext(root, language);

        TypeConverter.StandardValuesCollection choices = Assert.IsType<TypeConverter.StandardValuesCollection>(
            language.Converter.GetStandardValues(context));
        Assert.Contains(CultureInfo.InvariantCulture, choices.Cast<CultureInfo>());
        Assert.Contains(CultureInfo.GetCultureInfo("ja-JP"), choices.Cast<CultureInfo>());
    }

    // Disposal removes the root extender and stops the registered provider from wrapping members.
    [StaFact]
    public void Dispose_RemovesRootExtenderAndStopsMemberSubstitution()
    {
        using DesignSurface surface = new();
        using CodeDomLocalizationProvider provider = new(surface, CodeDomLocalizationModel.PropertyAssignment);
        LocalizationRoot root = LoadRoot(surface);
        GetProperty(root, LocalizableProperty).SetValue(root, true);
        PropertyDescriptor language = GetProperty(root, LanguageProperty);
        var attribute = Assert.IsType<ExtenderProvidedPropertyAttribute>(
            language.Attributes[typeof(ExtenderProvidedPropertyAttribute)]);
        var extenders = Assert.IsAssignableFrom<IExtenderListService>(surface.GetService(typeof(IExtenderListService)));
        Assert.Contains(attribute.Provider, extenders.GetExtenderProviders());

        PropertyDescriptor text = GetProperty(root, nameof(LocalizationRoot.Text));
        Type descriptorType = text.GetType();
        DesignerSerializationManager manager = CreateManager(surface);
        IDesignerSerializationManager serializationManager = manager;
        serializationManager.AddSerializationProvider(provider);

        bool ShouldSerializeDefaultText()
        {
            using IDisposable session = manager.CreateSession();
            serializationManager.Context.Push(text);
            var serializer = Assert.IsAssignableFrom<MemberCodeDomSerializer>(
                manager.GetSerializer(descriptorType, typeof(MemberCodeDomSerializer)));
            return serializer.ShouldSerialize(manager, root, text);
        }

        Assert.True(ShouldSerializeDefaultText());
        serializationManager.RemoveSerializationProvider(provider);
        Assert.False(ShouldSerializeDefaultText());
        Assert.Contains(attribute.Provider, extenders.GetExtenderProviders());
        Assert.Equal(true, GetProperty(root, LocalizableProperty).GetValue(root));

        serializationManager.AddSerializationProvider(provider);
        Assert.True(ShouldSerializeDefaultText());

        provider.Dispose();
        TypeDescriptor.Refresh(root);
        Assert.DoesNotContain(attribute.Provider, extenders.GetExtenderProviders());
        Assert.Null(TypeDescriptor.GetProperties(root)[LanguageProperty]);
        Assert.Null(TypeDescriptor.GetProperties(root)[LoadLanguageProperty]);
        Assert.Null(TypeDescriptor.GetProperties(root)[LocalizableProperty]);

        Assert.False(ShouldSerializeDefaultText());
        serializationManager.RemoveSerializationProvider(provider);
    }

    // A provider cannot attach without the host service that registers its root extender.
    [Fact]
    public void Constructor_MissingExtenderService_Throws()
    {
        using ServiceContainer services = new();
        var exception = Assert.Throws<NotSupportedException>(
            () => new CodeDomLocalizationProvider(services, CodeDomLocalizationModel.PropertyAssignment));
        Assert.Contains(nameof(IExtenderProviderService), exception.Message);
    }

    private static PropertyDescriptor GetProperty(Component component, string name)
        => Assert.IsAssignableFrom<PropertyDescriptor>(TypeDescriptor.GetProperties(component)[name]);

    private static DesignerSerializationManager CreateManager(DesignSurface surface)
    {
        DesignerSerializationManager manager = new(surface);
        ((IDesignerSerializationManager)manager).AddSerializationProvider(new CodeDomSerializationProvider());
        return manager;
    }

    private static LocalizationRoot LoadRoot(DesignSurface surface)
    {
        surface.BeginLoad(typeof(LocalizationRoot));
        return GetRoot(surface);
    }

    private static LocalizationRoot GetRoot(DesignSurface surface)
    {
        Assert.True(surface.IsLoaded);
        var host = Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
        return Assert.IsType<LocalizationRoot>(host.RootComponent);
    }

    private static void AssertAssignmentTarget(CodeAssignStatement assignment, string propertyName)
    {
        var target = Assert.IsType<CodePropertyReferenceExpression>(assignment.Left);
        Assert.IsType<CodeThisReferenceExpression>(target.TargetObject);
        Assert.Equal(propertyName, target.PropertyName);
    }

    private static void AssertGeneratedCodeRoundTrips(CodeStatementCollection statements, string propertyName, byte[]? resources)
    {
        const string FieldName = "_savedValue";
        CodeTypeDeclaration fixture = new(FixtureName);
        fixture.Members.Add(new CodeMemberField(typeof(string), FieldName));
        CodeFieldReferenceExpression field = new(new CodeThisReferenceExpression(), FieldName);
        CodeMemberProperty property = new()
        {
            Name = propertyName,
            Type = new CodeTypeReference(typeof(string)),
            Attributes = MemberAttributes.Public | MemberAttributes.Final
        };
        property.GetStatements.Add(new CodeMethodReturnStatement(field));
        property.SetStatements.Add(new CodeAssignStatement(field, new CodePropertySetValueReferenceExpression()));
        fixture.Members.Add(property);
        CodeConstructor constructor = new() { Attributes = MemberAttributes.Public };
        constructor.Statements.AddRange(statements);
        fixture.Members.Add(constructor);
        CodeNamespace codeNamespace = new();
        codeNamespace.Types.Add(fixture);
        CodeCompileUnit unit = new();
        unit.Namespaces.Add(codeNamespace);
        unit.UserData["AllowLateBound"] = false;

        foreach (bool visualBasic in new[] { false, true })
        {
            using CodeDomProvider provider = visualBasic ? new VBCodeProvider() : new CSharpCodeProvider();
            using StringWriter source = new(CultureInfo.InvariantCulture);
            provider.GenerateCodeFromCompileUnit(unit, source, new CodeGeneratorOptions());
            RemoteExecutor.Invoke(
                static (language, name, encodedSource, encodedResources) => CompileAndCheck(language, name, encodedSource, encodedResources),
                visualBasic.ToString(),
                propertyName,
                Convert.ToBase64String(Encoding.UTF8.GetBytes(source.ToString())),
                Convert.ToBase64String(resources ?? [])).Dispose();
        }
    }

    private static void CompileAndCheck(string language, string propertyName, string encodedSource, string encodedResources)
    {
        string source = Encoding.UTF8.GetString(Convert.FromBase64String(encodedSource));
        byte[] resources = Convert.FromBase64String(encodedResources);
        string coreLib = typeof(object).Assembly.Location;
        MetadataReference[] references =
        [
            MetadataReference.CreateFromFile(coreLib),
            MetadataReference.CreateFromFile(Path.Join(Path.GetDirectoryName(coreLib), "System.Runtime.dll")),
            MetadataReference.CreateFromFile(typeof(ComponentResourceManager).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Strings).Assembly.Location)
        ];
        Compilation compilation = bool.Parse(language)
            ? VisualBasicCompilation.Create(
                FixtureName,
                [VisualBasicSyntaxTree.ParseText(source)],
                references,
                new VisualBasicCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            : CSharpCompilation.Create(
                FixtureName,
                [CSharpSyntaxTree.ParseText(source)],
                references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using MemoryStream image = new();
        var result = compilation.Emit(image, manifestResources: resources.Length == 0
            ? []
            : [new ResourceDescription($"{FixtureName}.resources", () => new MemoryStream(resources), isPublic: true)]);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));

        Assembly assembly = Assembly.Load(image.ToArray());
        Type type = assembly.GetType(FixtureName, throwOnError: true)!;
        object? instance = Activator.CreateInstance(type);
        var property = type.GetProperty(propertyName);
        Assert.NotNull(property);
        Assert.Equal(SavedValue, property.GetValue(instance));
    }

    /// <summary>
    ///  Non-visual root with localizable properties and an opt-out.
    /// </summary>
    [Designer(typeof(RootDesigner), typeof(IRootDesigner))]
    private sealed class LocalizationRoot : Component
    {
        [DefaultValue("")]
        [Localizable(true)]
        public string Text { get; set; } = string.Empty;

        [DefaultValue("")]
        [Localizable(true)]
        public string Caption { get; set; } = string.Empty;

        [DefaultValue("")]
        public string Identifier { get; set; } = string.Empty;
    }

    /// <summary>
    ///  Supplies a root designer without creating a design view.
    /// </summary>
    private sealed class RootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology)
            => throw new NotSupportedException();
    }

    /// <summary>
    ///  Selects a language while the host is loading, before the resource culture is fixed.
    /// </summary>
    private sealed class LocalizationLoader(CultureInfo culture) : DesignerLoader
    {
        /// <inheritdoc/>
        public override void BeginLoad(IDesignerLoaderHost host)
        {
            var root = Assert.IsType<LocalizationRoot>(host.CreateComponent(typeof(LocalizationRoot)));
            GetProperty(root, LanguageProperty).SetValue(root, culture);
            host.EndLoad(typeof(LocalizationRoot).FullName!, successful: true, errorCollection: null);
        }

        /// <inheritdoc/>
        public override void Dispose() { }
    }

    /// <summary>
    ///  Exposes the individual property pipeline for AST assertions.
    /// </summary>
    private sealed class PropertySerializer : CodeDomSerializer
    {
        public static void SetRootContext(IDesignerSerializationManager manager, LocalizationRoot root)
        {
            CodeThisReferenceExpression expression = new();
            manager.Context.Push(new RootContext(expression, root));
            new PropertySerializer().SetExpression(manager, root, expression);
        }

        public static void WriteProperty(IDesignerSerializationManager manager, CodeStatementCollection statements, object value, PropertyDescriptor property)
            => new PropertySerializer().SerializeProperty(manager, statements, value, property);
    }

    /// <summary>
    ///  Provides the real extender descriptor to the culture converter.
    /// </summary>
    private sealed class LanguageContext(Component root, PropertyDescriptor property) : ITypeDescriptorContext
    {
        public IContainer? Container => root.Site?.Container;
        public object Instance => root;
        public PropertyDescriptor PropertyDescriptor => property;

        public object? GetService(Type serviceType) => root.Site?.GetService(serviceType);
        public bool OnComponentChanging() => true;
        public void OnComponentChanged() { }
    }

    /// <summary>
    ///  Stores compiled resources in memory for serialization and replay.
    /// </summary>
    private sealed class MemoryResourceService : IResourceService
    {
        private MemoryStream? _stream;

        public byte[]? Image => _stream?.ToArray();

        public IResourceReader? GetResourceReader(CultureInfo info)
        {
            Assert.Equal(CultureInfo.InvariantCulture, info);
            return Image is { } image ? new ResourceReader(new MemoryStream(image)) : null;
        }

        public IResourceWriter GetResourceWriter(CultureInfo info)
        {
            Assert.Equal(CultureInfo.InvariantCulture, info);
            Assert.Null(_stream);
            _stream = new MemoryStream();
            return new ResourceWriter(_stream);
        }
    }
}
