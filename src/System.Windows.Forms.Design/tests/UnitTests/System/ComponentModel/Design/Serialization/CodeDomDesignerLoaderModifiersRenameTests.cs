// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.CodeDom.Compiler;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.CSharp;
using Microsoft.VisualBasic;

namespace System.ComponentModel.Design.Serialization.Tests;

/// <summary>
///  Covers the design-time Modifiers property that <see cref="CodeDomDesignerLoader"/> offers for components and
///  how renaming a component on the design surface updates the parsed document.
/// </summary>
public class CodeDomDesignerLoaderModifiersRenameTests
{
    private const string DocumentNamespace = "ModifierDocuments";
    private const string DocumentTypeName = "ModifierDocument";
    private const string ComponentFieldName = "component1";
    private const string RenamedFieldName = "renamedComponent";
    private const string UserMethodName = "GetUserValue";
    private const string EditedText = "Edited text";
    private const int UserValue = 42;

    private static readonly MemberAttributes[] s_languageAccessLevels =
    [
        MemberAttributes.Public,
        MemberAttributes.Family,
        MemberAttributes.FamilyOrAssembly,
        MemberAttributes.Assembly,
        MemberAttributes.Private
    ];

    // When the host publishes the document's CodeDOM provider, the Modifiers drop-down offers exactly the member
    // accessibility levels of that language, shown and parsed with the language's own keywords.
    [WinFormsTheory]
    [InlineData(false, new[] { "Public", "Protected", "Protected Internal", "Internal", "Private" })]
    [InlineData(true, new[] { "Public", "Protected", "Protected Friend", "Friend", "Private" })]
    public void CodeDomDesignerLoader_ModifiersConverter_HostLanguage_OffersLanguageAccessLevels(bool visualBasic, string[] expectedNames)
    {
        using CodeDomProvider provider = CreateProvider(visualBasic);
        using DesignSurface surface = CreateSurface(provider, publishProvider: true);
        LoadSuccessfully(surface, new TestLoader(provider, CreateDocument()));
        IComponent component = GetComponent(surface, ComponentFieldName);
        PropertyDescriptor modifiers = GetModifiersProperty(component);
        ModifiersContext context = new(component, modifiers);
        TypeConverter converter = modifiers.Converter;

        Assert.True(converter.GetStandardValuesSupported(context));
        Assert.True(converter.GetStandardValuesExclusive(context));
        Assert.Equal(s_languageAccessLevels, converter.GetStandardValues(context)!.Cast<MemberAttributes>());

        for (int i = 0; i < s_languageAccessLevels.Length; i++)
        {
            Assert.True(converter.CanConvertTo(context, typeof(string)));
            Assert.Equal(expectedNames[i], converter.ConvertTo(context, CultureInfo.InvariantCulture, s_languageAccessLevels[i], typeof(string)));
            Assert.True(converter.CanConvertFrom(context, typeof(string)));
            Assert.Equal(s_languageAccessLevels[i], converter.ConvertFrom(context, CultureInfo.InvariantCulture, expectedNames[i]));
        }
    }

    // Without a language provider the converter falls back to the MemberAttributes enum, but the drop-down is
    // still limited to member accessibility levels: scope, vtable and mask values are never offered.
    [WinFormsFact]
    public void CodeDomDesignerLoader_ModifiersConverter_NoHostLanguage_OffersOnlyAccessLevels()
    {
        using CSharpCodeProvider provider = new();
        using DesignSurface surface = CreateSurface(provider, publishProvider: false);
        LoadSuccessfully(surface, new TestLoader(provider, CreateDocument()));
        IComponent component = GetComponent(surface, ComponentFieldName);
        PropertyDescriptor modifiers = GetModifiersProperty(component);
        ModifiersContext context = new(component, modifiers);

        MemberAttributes[] values = [.. modifiers.Converter.GetStandardValues(context)!.Cast<MemberAttributes>()];

        Assert.Equal(
            [
                MemberAttributes.Assembly,
                MemberAttributes.FamilyAndAssembly,
                MemberAttributes.Family,
                MemberAttributes.FamilyOrAssembly,
                MemberAttributes.Private,
                MemberAttributes.Public
            ],
            values.OrderBy(value => (int)value));
        Assert.Equal("Family", modifiers.Converter.ConvertTo(context, CultureInfo.InvariantCulture, MemberAttributes.Family, typeof(string)));
        Assert.Equal(MemberAttributes.Public, modifiers.Converter.ConvertFrom(context, CultureInfo.InvariantCulture, "Public"));
    }

    // Choosing a language access level for a component makes the next write declare its field with that
    // language's accessibility keyword while user-written members stay in the document.
    [WinFormsTheory]
    [InlineData(false, MemberAttributes.Family, "protected System.ComponentModel.Component component1;")]
    [InlineData(false, MemberAttributes.FamilyOrAssembly, "protected internal System.ComponentModel.Component component1;")]
    [InlineData(false, MemberAttributes.Assembly, "internal System.ComponentModel.Component component1;")]
    [InlineData(true, MemberAttributes.Family, "Protected component1 As System.ComponentModel.Component")]
    [InlineData(true, MemberAttributes.FamilyOrAssembly, "Protected Friend component1 As System.ComponentModel.Component")]
    [InlineData(true, MemberAttributes.Assembly, "Friend component1 As System.ComponentModel.Component")]
    public void CodeDomDesignerLoader_Flush_ModifiersChanged_WritesLanguageFieldAccessibility(bool visualBasic, MemberAttributes modifiers, string expectedDeclaration)
    {
        using CodeDomProvider provider = CreateProvider(visualBasic);
        CodeCompileUnit document = CreateDocument();
        CodeTypeDeclaration documentType = GetDocumentType(document);
        TestLoader loader = new(provider, document);
        using DesignSurface surface = CreateSurface(provider, publishProvider: true);
        LoadSuccessfully(surface, loader);
        IComponent component = GetComponent(surface, ComponentFieldName);

        GetModifiersProperty(component).SetValue(component, modifiers);
        surface.Flush();

        Assert.Same(document, Assert.Single(loader.WrittenUnits));
        CodeMemberField field = Assert.Single(documentType.Members.OfType<CodeMemberField>());
        Assert.Equal(modifiers, field.Attributes & MemberAttributes.AccessMask);
        string code = GenerateCode(provider, document);
        Assert.Contains(expectedDeclaration, code);
        AssertUserMethodUnchanged(documentType);
    }

    // Components inherited from the designed class's base type get a read-only Modifiers value that reports the
    // accessibility the base class declared, including members that are exposed through a property. Inherited
    // members that a derived class cannot reach are not added, and writing never declares inherited fields.
    [WinFormsFact]
    public void CodeDomDesignerLoader_InheritedComponents_ModifiersReflectBaseAccessibilityAndAreReadOnly()
    {
        using CSharpCodeProvider provider = new();
        CodeCompileUnit document = CreateDocument(typeof(InheritingRootComponent), includeComponent: false);
        CodeTypeDeclaration documentType = GetDocumentType(document);
        TestLoader loader = new(provider, document);
        using DesignSurface surface = CreateSurface(provider, publishProvider: true);
        LoadSuccessfully(surface, loader);

        (string Name, MemberAttributes Modifiers)[] expected =
        [
            (nameof(InheritingRootComponent.PublicComponent), MemberAttributes.Public),
            ("ProtectedComponent", MemberAttributes.Family),
            (nameof(InheritingRootComponent.ProtectedInternalComponent), MemberAttributes.FamilyOrAssembly),
            ("PropertyComponent", MemberAttributes.Family)
        ];

        foreach ((string name, MemberAttributes expectedModifiers) in expected)
        {
            IComponent inherited = GetComponent(surface, name);
            PropertyDescriptorCollection properties = TypeDescriptor.GetProperties(inherited);
            PropertyDescriptor modifiers = Assert.IsAssignableFrom<PropertyDescriptor>(properties["Modifiers"]);

            Assert.Equal(expectedModifiers, modifiers.GetValue(inherited));
            Assert.True(modifiers.IsReadOnly);
            Assert.Null(properties["GenerateMember"]);
        }

        Assert.Null(surface.ComponentContainer.Components["_internalComponent"]);
        Assert.Null(surface.ComponentContainer.Components["_privateComponent"]);
        Assert.Null(surface.ComponentContainer.Components["InternalPropertyComponent"]);
        Assert.Null(surface.ComponentContainer.Components["_internalPropertyComponent"]);

        IComponent root = GetRoot(surface);
        TypeDescriptor.GetProperties(root)[nameof(InheritingRootComponent.Text)]!.SetValue(root, EditedText);
        surface.Flush();

        Assert.Same(document, Assert.Single(loader.WrittenUnits));
        Assert.Empty(documentType.Members.OfType<CodeMemberField>());
    }

    // Renaming a component updates its field and every reference to it in the written code, for both languages,
    // while the field keeps its declared accessibility and the user's own members are left as they were.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CodeDomDesignerLoader_RenameComponent_UpdatesReferencesAndPreservesUserDocument(bool visualBasic)
    {
        using CodeDomProvider provider = CreateProvider(visualBasic);
        CodeCompileUnit document = CreateDocument(fieldModifiers: MemberAttributes.Public, referenceFromRoot: true);
        CodeTypeDeclaration documentType = GetDocumentType(document);
        CodeMemberField field = Assert.Single(documentType.Members.OfType<CodeMemberField>());
        CodeMemberMethod userMethod = GetMethod(documentType, UserMethodName);
        TestLoader loader = new(provider, document);
        using DesignSurface surface = CreateSurface(provider, publishProvider: true);
        LoadSuccessfully(surface, loader);
        IComponent component = GetComponent(surface, ComponentFieldName);
        Assert.Same(component, Assert.IsType<ModifierRootComponent>(GetRoot(surface)).Partner);

        component.Site!.Name = RenamedFieldName;
        surface.Flush();

        Assert.Same(document, Assert.Single(loader.WrittenUnits));
        Assert.Same(field, Assert.Single(documentType.Members.OfType<CodeMemberField>()));
        Assert.Equal(RenamedFieldName, field.Name);
        Assert.Equal(MemberAttributes.Public, field.Attributes & MemberAttributes.AccessMask);
        Assert.Same(userMethod, GetMethod(documentType, UserMethodName));
        AssertUserMethodUnchanged(documentType);
        Assert.Equal(MemberAttributes.Public, GetModifiersProperty(component).GetValue(component));

        // The written InitializeComponent creates the renamed component before handing it to the root.
        CodeStatementCollection statements = GetMethod(documentType, "InitializeComponent").Statements;
        int creation = IndexOfAssignment(statements, statement =>
            statement.Left is CodeFieldReferenceExpression { FieldName: RenamedFieldName }
            && statement.Right is CodeObjectCreateExpression create
            && create.CreateType.BaseType == typeof(Component).FullName);
        int reference = IndexOfAssignment(statements, statement =>
            statement.Left is CodePropertyReferenceExpression { PropertyName: nameof(ModifierRootComponent.Partner) }
            && statement.Right is CodeFieldReferenceExpression { FieldName: RenamedFieldName });
        Assert.True(creation >= 0 && reference > creation, $"creation: {creation}, reference: {reference}");

        string code = GenerateCode(provider, document);
        Assert.DoesNotContain(ComponentFieldName, code);
        Assert.Contains(
            visualBasic ? $"Me.Partner = Me.{RenamedFieldName}" : $"this.Partner = this.{RenamedFieldName};",
            code);
        Assert.Contains(
            visualBasic ? $"Public {RenamedFieldName} As System.ComponentModel.Component" : $"public System.ComponentModel.Component {RenamedFieldName};",
            code);
    }

    // A rename that only changes the letter case of a component's name is allowed even though the existing field
    // already uses that name case-insensitively, and the field is renamed to match.
    [WinFormsFact]
    public void CodeDomDesignerLoader_RenameComponent_CaseOnlyChange_RenamesField()
    {
        using CSharpCodeProvider provider = new();
        CodeCompileUnit document = CreateDocument();
        CodeTypeDeclaration documentType = GetDocumentType(document);
        CodeMemberField field = Assert.Single(documentType.Members.OfType<CodeMemberField>());
        using DesignSurface surface = CreateSurface(provider, publishProvider: true);
        LoadSuccessfully(surface, new TestLoader(provider, document));
        IComponent component = GetComponent(surface, ComponentFieldName);

        component.Site!.Name = "Component1";

        Assert.Equal("Component1", component.Site.Name);
        Assert.Equal("Component1", field.Name);
    }

    // Names the language cannot use as a member, or that would collide with a member already in the document,
    // are rejected before anything is renamed, so the component, its field and the user's code are unchanged.
    [WinFormsTheory]
    [InlineData(false, "")]
    [InlineData(false, "class")]
    [InlineData(false, "1component")]
    [InlineData(false, "getUserValue")]
    [InlineData(true, "Class")]
    [InlineData(true, "[Public]")]
    [InlineData(true, "GETUSERVALUE")]
    public void CodeDomDesignerLoader_RenameComponent_InvalidName_RejectedWithoutChangingDocument(bool visualBasic, string newName)
    {
        using CodeDomProvider provider = CreateProvider(visualBasic);
        CodeCompileUnit document = CreateDocument();
        CodeTypeDeclaration documentType = GetDocumentType(document);
        CodeMemberField field = Assert.Single(documentType.Members.OfType<CodeMemberField>());
        TestLoader loader = new(provider, document);
        using DesignSurface surface = CreateSurface(provider, publishProvider: true);
        LoadSuccessfully(surface, loader);
        IComponent component = GetComponent(surface, ComponentFieldName);
        INameCreationService nameService = (INameCreationService)surface.GetService(typeof(INameCreationService))!;
        IComponentChangeService changeService = (IComponentChangeService)surface.GetService(typeof(IComponentChangeService))!;
        int renameEvents = 0;
        ComponentRenameEventHandler onRename = (sender, e) => renameEvents++;
        changeService.ComponentRename += onRename;

        try
        {
            Assert.False(nameService.IsValidName(newName));
            Assert.ThrowsAny<ArgumentException>(() => component.Site!.Name = newName);
        }
        finally
        {
            changeService.ComponentRename -= onRename;
        }

        Assert.Equal(0, renameEvents);
        Assert.Equal(ComponentFieldName, component.Site!.Name);
        Assert.Equal(ComponentFieldName, field.Name);
        AssertUserMethodUnchanged(documentType);

        // The rejected rename leaves nothing to write.
        surface.Flush();
        Assert.Empty(loader.WrittenUnits);
    }

    // Once the design surface has unsaved changes, a component that has not been written to the document yet
    // still reserves its name: the loader reports the name as taken and renaming another component to it fails
    // without touching either component or the document.
    [WinFormsFact]
    public void CodeDomDesignerLoader_RenameComponent_NameOfUnwrittenComponent_Rejected()
    {
        using CSharpCodeProvider provider = new();
        CodeCompileUnit document = CreateDocument();
        CodeTypeDeclaration documentType = GetDocumentType(document);
        CodeMemberField field = Assert.Single(documentType.Members.OfType<CodeMemberField>());
        TestLoader loader = new(provider, document);
        using DesignSurface surface = CreateSurface(provider, publishProvider: true);
        LoadSuccessfully(surface, loader);
        IDesignerHost host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        INameCreationService nameService = (INameCreationService)surface.GetService(typeof(INameCreationService))!;
        IComponent component = GetComponent(surface, ComponentFieldName);
        IComponent added = host.CreateComponent(typeof(Component), "component2");

        Assert.False(nameService.IsValidName("component2"));
        Assert.Throws<InvalidOperationException>(() => component.Site!.Name = "component2");

        Assert.Equal(ComponentFieldName, component.Site!.Name);
        Assert.Equal("component2", added.Site!.Name);
        Assert.Equal(ComponentFieldName, field.Name);

        // Writing the changes keeps the original field and declares the new component under its own name only.
        surface.Flush();

        Assert.Same(document, Assert.Single(loader.WrittenUnits));
        Assert.Equal(
            [ComponentFieldName, "component2"],
            documentType.Members.OfType<CodeMemberField>().Select(member => member.Name).Order(StringComparer.Ordinal));
        AssertUserMethodUnchanged(documentType);
    }

    private static int IndexOfAssignment(CodeStatementCollection statements, Func<CodeAssignStatement, bool> match)
    {
        for (int i = 0; i < statements.Count; i++)
        {
            if (statements[i] is CodeAssignStatement assignment && match(assignment))
            {
                return i;
            }
        }

        return -1;
    }

    private static void AssertUserMethodUnchanged(CodeTypeDeclaration documentType)
    {
        CodeMemberMethod userMethod = GetMethod(documentType, UserMethodName);
        CodeMethodReturnStatement statement = Assert.IsType<CodeMethodReturnStatement>(Assert.Single(userMethod.Statements));
        Assert.Equal(UserValue, Assert.IsType<CodePrimitiveExpression>(statement.Expression).Value);
    }

    private static CodeDomProvider CreateProvider(bool visualBasic)
        => visualBasic ? new VBCodeProvider() : new CSharpCodeProvider();

    private static DesignSurface CreateSurface(CodeDomProvider provider, bool publishProvider)
    {
        ServiceContainer hostServices = new();
        if (publishProvider)
        {
            hostServices.AddService(typeof(CodeDomProvider), provider);
        }

        return new DesignSurface(hostServices);
    }

    private static void LoadSuccessfully(DesignSurface surface, TestLoader loader)
    {
        surface.BeginLoad(loader);

        Assert.Empty(surface.LoadErrors);
        Assert.True(surface.IsLoaded);
    }

    private static IComponent GetRoot(DesignSurface surface)
        => ((IDesignerHost)surface.GetService(typeof(IDesignerHost))!).RootComponent;

    private static IComponent GetComponent(DesignSurface surface, string name)
        => Assert.IsAssignableFrom<IComponent>(surface.ComponentContainer.Components[name]);

    private static PropertyDescriptor GetModifiersProperty(IComponent component)
        => Assert.IsAssignableFrom<PropertyDescriptor>(TypeDescriptor.GetProperties(component)["Modifiers"]);

    private static CodeTypeDeclaration GetDocumentType(CodeCompileUnit document) => document.Namespaces[0].Types[0];

    private static CodeMemberMethod GetMethod(CodeTypeDeclaration type, string name)
        => Assert.Single(type.Members.OfType<CodeMemberMethod>(), method => method.Name == name);

    private static string GenerateCode(CodeDomProvider provider, CodeCompileUnit document)
    {
        using StringWriter writer = new(CultureInfo.InvariantCulture);
        provider.GenerateCodeFromCompileUnit(document, writer, new CodeGeneratorOptions());
        return writer.ToString();
    }

    private static CodeCompileUnit CreateDocument(
        Type? rootType = null,
        bool includeComponent = true,
        MemberAttributes fieldModifiers = MemberAttributes.Private,
        bool referenceFromRoot = false)
    {
        CodeTypeDeclaration type = new(DocumentTypeName);
        type.BaseTypes.Add(rootType ?? typeof(ModifierRootComponent));

        CodeMemberMethod initializeComponent = new()
        {
            Name = "InitializeComponent",
            Attributes = MemberAttributes.Private
        };

        if (includeComponent)
        {
            type.Members.Add(new CodeMemberField(typeof(Component), ComponentFieldName) { Attributes = fieldModifiers });
            initializeComponent.Statements.Add(new CodeAssignStatement(
                new CodeFieldReferenceExpression(new CodeThisReferenceExpression(), ComponentFieldName),
                new CodeObjectCreateExpression(typeof(Component))));
        }

        if (referenceFromRoot)
        {
            initializeComponent.Statements.Add(new CodeAssignStatement(
                new CodePropertyReferenceExpression(new CodeThisReferenceExpression(), nameof(ModifierRootComponent.Partner)),
                new CodeFieldReferenceExpression(new CodeThisReferenceExpression(), ComponentFieldName)));
        }

        CodeMemberMethod userMethod = new()
        {
            Name = UserMethodName,
            Attributes = MemberAttributes.Private,
            ReturnType = new CodeTypeReference(typeof(int))
        };

        userMethod.Statements.Add(new CodeMethodReturnStatement(new CodePrimitiveExpression(UserValue)));

        type.Members.Add(initializeComponent);
        type.Members.Add(userMethod);

        CodeNamespace codeNamespace = new(DocumentNamespace);
        codeNamespace.Types.Add(type);

        CodeCompileUnit unit = new();
        unit.Namespaces.Add(codeNamespace);
        return unit;
    }

    private sealed class TestLoader(CodeDomProvider provider, CodeCompileUnit document) : CodeDomDesignerLoader
    {
        public List<CodeCompileUnit> WrittenUnits { get; } = [];

        protected override CodeDomProvider CodeDomProvider => provider;

        protected override ITypeResolutionService TypeResolutionService { get; } = new TestTypeResolutionService();

        protected override CodeCompileUnit Parse() => document;

        protected override void Write(CodeCompileUnit unit) => WrittenUnits.Add(unit);
    }

    private sealed class ModifiersContext(IComponent component, PropertyDescriptor property) : ITypeDescriptorContext
    {
        public IContainer? Container => component.Site?.Container;

        public object Instance => component;

        public PropertyDescriptor PropertyDescriptor => property;

        public object? GetService(Type serviceType) => component.Site?.GetService(serviceType);

        public void OnComponentChanged()
        {
        }

        public bool OnComponentChanging() => true;
    }

    // A designable root with a minimal root designer. Unlike the Form designer, it installs no menu commands,
    // so activating the designer never queries the system clipboard.
    [Designer(typeof(TestRootDesigner), typeof(IRootDesigner))]
    public class ModifierRootComponent : Component
    {
        public string? Text { get; set; }

        public Component? Partner { get; set; }
    }

    // A designable root whose base class already creates components, so the designer discovers them as
    // inherited components the way the Form designer does.
    [Designer(typeof(InheritingRootDesigner), typeof(IRootDesigner))]
    public class InheritingRootComponent : Component
    {
#pragma warning disable CA1051 // Inherited components are discovered from instance fields.
        public Component PublicComponent = new();
        protected Component ProtectedComponent = new();
        protected internal Component ProtectedInternalComponent = new();
        internal Component _internalComponent = new();
#pragma warning restore CA1051
        private readonly Component _privateComponent = new();

        [AccessedThroughProperty(nameof(PropertyComponent))]
        private readonly Component _propertyComponent = new();

        [AccessedThroughProperty(nameof(InternalPropertyComponent))]
        private readonly Component _internalPropertyComponent = new();

        public string? Text { get; set; }

        protected Component PropertyComponent => _propertyComponent;

        internal Component InternalPropertyComponent => _internalPropertyComponent;

        internal Component PrivateComponent => _privateComponent;
    }

    private class TestRootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    private sealed class InheritingRootDesigner : TestRootDesigner
    {
        private InheritanceService? _inheritanceService;

        public override void Initialize(IComponent component)
        {
            base.Initialize(component);

            IDesignerHost host = (IDesignerHost)GetService(typeof(IDesignerHost))!;
            _inheritanceService = new InheritanceService();
            host.AddService(typeof(IInheritanceService), _inheritanceService);
            _inheritanceService.AddInheritedComponents(component, component.Site!.Container!);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _inheritanceService is not null)
            {
                ((IDesignerHost?)GetService(typeof(IDesignerHost)))?.RemoveService(typeof(IInheritanceService));
                _inheritanceService.Dispose();
                _inheritanceService = null;
            }

            base.Dispose(disposing);
        }
    }

    private sealed class TestTypeResolutionService : ITypeResolutionService
    {
        public Assembly? GetAssembly(AssemblyName name) => GetAssembly(name, throwOnError: false);

        public Assembly? GetAssembly(AssemblyName name, bool throwOnError) => Assembly.Load(name);

        public string? GetPathOfAssembly(AssemblyName name) => null;

        public Type? GetType(string name) => GetType(name, throwOnError: false, ignoreCase: false);

        public Type? GetType(string name, bool throwOnError) => GetType(name, throwOnError, ignoreCase: false);

        public Type? GetType(string name, bool throwOnError, bool ignoreCase)
        {
            Type? type = Type.GetType(name, throwOnError: false, ignoreCase);
            if (type is null)
            {
                foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    type = assembly.GetType(name, throwOnError: false, ignoreCase);
                    if (type is not null)
                    {
                        break;
                    }
                }
            }

            return type is null && throwOnError ? throw new TypeLoadException(name) : type;
        }

        public void ReferenceAssembly(AssemblyName name)
        {
        }
    }
}
