// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.CodeDom.Compiler;
using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Resources;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.VisualBasic;
using Microsoft.CSharp;
using Microsoft.VisualBasic;

namespace System.ComponentModel.Design.Serialization.Tests;

/// <summary>
///  Covers how a derived <see cref="CodeDomDesignerLoader"/> parses a host-provided CodeDOM document, selects the
///  designable class, loads it through the CodeDOM serializers and writes designer changes back to the document.
/// </summary>
public class CodeDomDesignerLoaderParseWriteTests
{
    private const string DocumentNamespace = "LoaderDocuments";
    private const string DocumentTypeName = "TestDocument";
    private const string LoadedText = "Loaded text";
    private const string EditedText = "Edited text";
    private const string ComponentFieldName = "component1";
    private const string UserMethodName = "GetUserValue";
    private const int UserValue = 42;

    // A document whose first class derives from a designable component is parsed exactly once, the root is
    // created through the type serializer with the values assigned in InitializeComponent, and the loader
    // publishes the parsed class and its own design-time services to the host.
    [WinFormsFact]
    public void CodeDomDesignerLoader_BeginLoad_DesignableDocument_LoadsRootAndPublishesServices()
    {
        using CSharpCodeProvider provider = new();
        CodeCompileUnit document = CreateDocument();
        TestLoader loader = new(provider, document);
        using DesignSurface surface = new();

        LoadSuccessfully(surface, loader);

        IDesignerHost host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        LoaderRootComponent root = Assert.IsType<LoaderRootComponent>(host.RootComponent);
        Assert.Equal(LoadedText, root.Text);
        Assert.Equal(DocumentTypeName, root.Site!.Name);
        Assert.Equal($"{DocumentNamespace}.{DocumentTypeName}", host.RootComponentClassName);
        Assert.Same(GetDocumentType(document), surface.GetService(typeof(CodeTypeDeclaration)));
        Assert.Same(loader, surface.GetService(typeof(INameCreationService)));
        Assert.Same(loader, surface.GetService(typeof(IDesignerSerializationService)));
        Assert.IsType<CodeDomComponentSerializationService>(surface.GetService(typeof(ComponentSerializationService)));
        Assert.Same(loader.OwnTypeResolutionService, surface.GetService(typeof(ITypeResolutionService)));
        Assert.Equal(1, loader.TypeResolutionServiceRequests);
        Assert.Empty(loader.WrittenUnits);
    }

    // The loader cannot interpret source code without a type resolution service. When neither the host nor the
    // derived loader supplies one, the load fails with an explicit error before the document is parsed.
    [WinFormsFact]
    public void CodeDomDesignerLoader_BeginLoad_NoTypeResolutionService_ReportsErrorWithoutParsing()
    {
        using CSharpCodeProvider provider = new();
        TestLoader loader = new(provider, CreateDocument(), supplyTypeResolution: false);
        using DesignSurface surface = new();

        surface.BeginLoad(loader);

        InvalidOperationException error = Assert.IsType<InvalidOperationException>(Assert.Single(surface.LoadErrors));
        Assert.Equal(SR.CodeDomDesignerLoaderNoTypeResolution, error.Message);
        Assert.False(surface.IsLoaded);
        Assert.Equal(0, loader.ParseCount);
        Assert.Equal(1, loader.TypeResolutionServiceRequests);
    }

    // When the host already offers a type resolution service, the loader uses it and never asks the derived
    // loader for its own service.
    [WinFormsFact]
    public void CodeDomDesignerLoader_BeginLoad_HostProvidesTypeResolution_UsesHostService()
    {
        using CSharpCodeProvider provider = new();
        TestLoader loader = new(provider, CreateDocument(), supplyTypeResolution: false);
        TestTypeResolutionService hostTypeResolution = new();
        ServiceContainer parentServices = new();
        parentServices.AddService(typeof(ITypeResolutionService), hostTypeResolution);
        using DesignSurface surface = new(parentServices);

        LoadSuccessfully(surface, loader);

        Assert.Same(hostTypeResolution, surface.GetService(typeof(ITypeResolutionService)));
        Assert.Equal(0, loader.TypeResolutionServiceRequests);
    }

    // A loader whose language cannot produce a compile unit reports that the language has no parser for the file.
    [WinFormsFact]
    public void CodeDomDesignerLoader_BeginLoad_ParseReturnsNull_ReportsNoLanguageSupport()
    {
        using CSharpCodeProvider provider = new();
        TestLoader loader = new(provider, document: null);
        using DesignSurface surface = new();

        surface.BeginLoad(loader);

        NotSupportedException error = Assert.IsType<NotSupportedException>(Assert.Single(surface.LoadErrors));
        Assert.Equal(SR.CodeDomDesignerLoaderNoLanguageSupport, error.Message);
        Assert.Equal(SR.CodeDomDesignerLoaderNoLanguageSupport, error.HelpLink);
        AssertNotLoaded(surface, loader);
    }

    // Parsers record source errors on the compile unit; the loader surfaces that recorded error instead of
    // trying to design the partially parsed document.
    [WinFormsFact]
    public void CodeDomDesignerLoader_BeginLoad_CompileUnitCarriesParserError_ReportsParserError()
    {
        using CSharpCodeProvider provider = new();
        CodeCompileUnit document = CreateDocument();
        InvalidOperationException parserError = new("Parser error");
        document.UserData[typeof(InvalidOperationException)] = parserError;
        TestLoader loader = new(provider, document);
        using DesignSurface surface = new();

        surface.BeginLoad(loader);

        Assert.Same(parserError, Assert.Single(surface.LoadErrors));
        AssertNotLoaded(surface, loader);
    }

    // Documents that contain no class with a resolvable, non-interface base type give the loader nothing to
    // inspect, so it reports that no class in the file can be designed without listing any inspected classes.
    [WinFormsTheory]
    [InlineData("NoNamespaces")]
    [InlineData("NoTypes")]
    [InlineData("NoBaseTypes")]
    [InlineData("InterfaceBaseTypesOnly")]
    public void CodeDomDesignerLoader_BeginLoad_NoCandidateClass_ReportsNoRootSerializer(string shape)
    {
        CodeCompileUnit document = new();
        if (shape != "NoNamespaces")
        {
            CodeNamespace codeNamespace = new(DocumentNamespace);
            document.Namespaces.Add(codeNamespace);
            if (shape != "NoTypes")
            {
                CodeTypeDeclaration type = new(DocumentTypeName);
                if (shape == "InterfaceBaseTypesOnly")
                {
                    type.BaseTypes.Add(typeof(IDisposable));
                    type.BaseTypes.Add(typeof(ICloneable));
                }

                codeNamespace.Types.Add(type);
            }
        }

        using CSharpCodeProvider provider = new();
        TestLoader loader = new(provider, document);
        using DesignSurface surface = new();

        surface.BeginLoad(loader);

        InvalidOperationException error = Assert.IsType<InvalidOperationException>(Assert.Single(surface.LoadErrors));
        Assert.Equal(SR.CodeDomDesignerLoaderNoRootSerializer, error.Message);
        Assert.Equal(SR.CodeDomDesignerLoaderNoRootSerializer, error.HelpLink);
        AssertNotLoaded(surface, loader);
    }

    // When no class can be designed, the error lists every inspected class in document order together with the
    // reason: a base type that cannot be resolved, or a resolved base type that has no root designer.
    [WinFormsFact]
    public void CodeDomDesignerLoader_BeginLoad_NoDesignableClass_ReportsEachInspectedClass()
    {
        CodeCompileUnit document = new();
        CodeNamespace firstNamespace = new(DocumentNamespace);
        firstNamespace.Types.Add(CreateType("Unresolved", "Missing.UnresolvableBase"));
        CodeNamespace secondNamespace = new($"{DocumentNamespace}.Other");
        secondNamespace.Types.Add(CreateType("NotDesignable", typeof(NonDesignableBase)));
        document.Namespaces.Add(firstNamespace);
        document.Namespaces.Add(secondNamespace);
        using CSharpCodeProvider provider = new();
        TestLoader loader = new(provider, document);
        using DesignSurface surface = new();

        surface.BeginLoad(loader);

        InvalidOperationException error = Assert.IsType<InvalidOperationException>(Assert.Single(surface.LoadErrors));
        string failures = Environment.NewLine + string.Join(
            Environment.NewLine,
            string.Format(SR.CodeDomDesignerLoaderDocumentFailureTypeNotFound, "Unresolved", "Missing.UnresolvableBase"),
            string.Format(SR.CodeDomDesignerLoaderDocumentFailureTypeNotDesignable, "NotDesignable", typeof(NonDesignableBase).FullName));
        Assert.Equal(string.Format(SR.CodeDomDesignerLoaderNoRootSerializerWithFailures, failures), error.Message);
        Assert.Equal(SR.CodeDomDesignerLoaderNoRootSerializer, error.HelpLink);
        AssertNotLoaded(surface, loader);
    }

    // Interfaces listed among the base types are skipped while searching for the class to design, so a
    // designable base class listed after an interface is still selected.
    [WinFormsFact]
    public void CodeDomDesignerLoader_BeginLoad_InterfaceListedBeforeBaseClass_LoadsBaseClass()
    {
        CodeCompileUnit document = CreateDocument();
        CodeTypeDeclaration type = GetDocumentType(document);
        type.BaseTypes.Insert(0, new CodeTypeReference(typeof(IDisposable)));
        using CSharpCodeProvider provider = new();
        TestLoader loader = new(provider, document);
        using DesignSurface surface = new();

        LoadSuccessfully(surface, loader);

        Assert.Equal(LoadedText, Assert.IsType<LoaderRootComponent>(GetRoot(surface)).Text);
    }

    // Designers only support the first class in a file. A designable class, whether through a root designer or
    // a legacy root designer serializer, that follows another class is rejected with an explicit error.
    [WinFormsTheory]
    [InlineData(typeof(LoaderRootComponent))]
    [InlineData(typeof(LegacyRootComponent))]
    public void CodeDomDesignerLoader_BeginLoad_DesignableClassNotFirst_ReportsNotFirstType(Type designableBase)
    {
        CodeCompileUnit document = new();
        CodeNamespace codeNamespace = new(DocumentNamespace);
        codeNamespace.Types.Add(CreateType("Helper", typeof(NonDesignableBase)));
        codeNamespace.Types.Add(CreateType("Designable", designableBase));
        document.Namespaces.Add(codeNamespace);
        using CSharpCodeProvider provider = new();
        TestLoader loader = new(provider, document);
        using DesignSurface surface = new();

        surface.BeginLoad(loader);

        InvalidOperationException error = Assert.IsType<InvalidOperationException>(Assert.Single(surface.LoadErrors));
        Assert.Equal(string.Format(SR.CodeDomDesignerLoaderSerializerTypeNotFirstType, "Designable"), error.Message);
        AssertNotLoaded(surface, loader);
    }

    // A base class that declares a legacy root designer serializer for CodeDOM is loaded and written through
    // that serializer, and the serialized declaration is merged into the parsed document.
    [WinFormsFact]
    public void CodeDomDesignerLoader_LegacyRootDesignerSerializer_LoadsAndWritesThroughSerializer()
    {
        CodeCompileUnit document = new();
        CodeNamespace codeNamespace = new(DocumentNamespace);
        CodeTypeDeclaration documentType = CreateType(DocumentTypeName, typeof(LegacyRootComponent));
        codeNamespace.Types.Add(documentType);
        document.Namespaces.Add(codeNamespace);
        using CSharpCodeProvider provider = new();
        TestLoader loader = new(provider, document);
        using DesignSurface surface = new();

        LoadSuccessfully(surface, loader);
        LegacyRootComponent root = Assert.IsType<LegacyRootComponent>(GetRoot(surface));
        Assert.Same(documentType, root.LoadedDeclaration);
        Assert.Equal(0, root.SerializeCount);

        TypeDescriptor.GetProperties(root)[nameof(LegacyRootComponent.Text)]!.SetValue(root, EditedText);
        surface.Flush();

        Assert.Equal(1, root.SerializeCount);
        Assert.Same(document, Assert.Single(loader.WrittenUnits));
        CodeMemberField marker = Assert.IsType<CodeMemberField>(Assert.Single(documentType.Members.Cast<CodeTypeMember>()));
        Assert.Equal(LegacyRootSerializer.MarkerFieldName, marker.Name);
        Assert.Equal(1, loader.ParseCount);
    }

    // Writing merges designer changes into the cached parse tree instead of replacing it: the same compile unit
    // is written, InitializeComponent keeps its identity with new statements, user code and a user constructor
    // are preserved, and the document is not parsed again.
    [WinFormsFact]
    public void CodeDomDesignerLoader_Flush_ChangedProperty_MergesIntoParsedDocument()
    {
        CodeCompileUnit document = CreateDocument();
        CodeTypeDeclaration documentType = GetDocumentType(document);
        CodeConstructor userConstructor = new() { Attributes = MemberAttributes.Public };
        userConstructor.Statements.Add(new CodeCommentStatement("user constructor"));
        documentType.Members.Add(userConstructor);
        CodeTypeMember[] originalMembers = [.. documentType.Members.Cast<CodeTypeMember>()];
        CodeMemberMethod initializeComponent = GetMethod(documentType, "InitializeComponent");
        using CSharpCodeProvider provider = new();
        TestLoader loader = new(provider, document);
        using DesignSurface surface = new();
        LoadSuccessfully(surface, loader);
        LoaderRootComponent root = Assert.IsType<LoaderRootComponent>(GetRoot(surface));

        TypeDescriptor.GetProperties(root)[nameof(LoaderRootComponent.Text)]!.SetValue(root, EditedText);
        surface.Flush();

        Assert.Same(document, Assert.Single(loader.WrittenUnits));
        Assert.Equal(1, loader.ParseCount);
        Assert.Equal(originalMembers, documentType.Members.Cast<CodeTypeMember>());
        Assert.Equal([EditedText], GetAssignedTextValues(initializeComponent));
        Assert.IsType<CodeCommentStatement>(Assert.Single(userConstructor.Statements.Cast<CodeStatement>()));
        Assert.Same(documentType, surface.GetService(typeof(CodeTypeDeclaration)));
    }

    // A component added on the design surface gets a member field inserted into the parsed document and a
    // creation statement in InitializeComponent when changes are written.
    [WinFormsFact]
    public void CodeDomDesignerLoader_Flush_AddedComponent_InsertsFieldIntoParsedDocument()
    {
        CodeCompileUnit document = CreateDocument();
        CodeTypeDeclaration documentType = GetDocumentType(document);
        using CSharpCodeProvider provider = new();
        TestLoader loader = new(provider, document);
        using DesignSurface surface = new();
        LoadSuccessfully(surface, loader);
        IDesignerHost host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;

        IComponent component = host.CreateComponent(typeof(Component), ComponentFieldName);
        surface.Flush();

        Assert.Same(document, Assert.Single(loader.WrittenUnits));
        CodeMemberField field = Assert.Single(documentType.Members.OfType<CodeMemberField>());
        Assert.Equal(ComponentFieldName, field.Name);
        Assert.Equal(typeof(Component).FullName, field.Type.BaseType);
        Assert.Same(field, documentType.Members[0]);
        CodeMemberMethod initializeComponent = GetMethod(documentType, "InitializeComponent");
        Assert.Contains(
            initializeComponent.Statements.OfType<CodeAssignStatement>(),
            statement => statement.Left is CodeFieldReferenceExpression { FieldName: ComponentFieldName }
                && statement.Right is CodeObjectCreateExpression);
        Assert.Same(component, host.Container.Components[ComponentFieldName]);
    }

    // A declared component field whose type and modifiers still match the designer is kept as is when changes
    // are written, while changing the component's Modifiers design-time property replaces the field
    // declaration. The loader offers Modifiers and GenerateMember on child components only, not on the root.
    [WinFormsFact]
    public void CodeDomDesignerLoader_Flush_ExistingComponentField_KeptUntilModifiersChange()
    {
        CodeCompileUnit document = CreateDocument(includeComponent: true);
        CodeTypeDeclaration documentType = GetDocumentType(document);
        CodeMemberField originalField = Assert.Single(documentType.Members.OfType<CodeMemberField>());
        using CSharpCodeProvider provider = new();
        TestLoader loader = new(provider, document);
        using DesignSurface surface = new();
        LoadSuccessfully(surface, loader);
        IComponent component = GetComponent(surface, ComponentFieldName);
        LoaderRootComponent root = Assert.IsType<LoaderRootComponent>(GetRoot(surface));
        PropertyDescriptorCollection rootProperties = TypeDescriptor.GetProperties(root);
        Assert.Null(rootProperties["Modifiers"]);
        Assert.Null(rootProperties["GenerateMember"]);
        PropertyDescriptor modifiers = Assert.IsAssignableFrom<PropertyDescriptor>(TypeDescriptor.GetProperties(component)["Modifiers"]);
        Assert.Equal(typeof(MemberAttributes), modifiers.PropertyType);
        Assert.Equal(MemberAttributes.Private, modifiers.GetValue(component));
        Assert.Equal(true, TypeDescriptor.GetProperties(component)["GenerateMember"]!.GetValue(component));

        rootProperties[nameof(LoaderRootComponent.Text)]!.SetValue(root, EditedText);
        surface.Flush();
        Assert.Same(originalField, Assert.Single(documentType.Members.OfType<CodeMemberField>()));

        modifiers.SetValue(component, MemberAttributes.Public);
        surface.Flush();

        Assert.Equal(MemberAttributes.Public, modifiers.GetValue(component));
        Assert.Equal(2, loader.WrittenUnits.Count);
        CodeMemberField replacedField = Assert.Single(documentType.Members.OfType<CodeMemberField>());
        Assert.NotSame(originalField, replacedField);
        Assert.Equal(ComponentFieldName, replacedField.Name);
        Assert.Equal(MemberAttributes.Public, replacedField.Attributes & MemberAttributes.AccessMask);
    }

    // The access modifiers declared on a component field in the parsed document become the component's
    // Modifiers design-time property, so writing changes keeps the declared field instead of resetting it.
    [WinFormsTheory]
    [InlineData(MemberAttributes.Private)]
    [InlineData(MemberAttributes.Public)]
    [InlineData(MemberAttributes.Family)]
    [InlineData(MemberAttributes.Assembly)]
    public void CodeDomDesignerLoader_BeginLoad_ComponentFieldModifiers_RestoredAndPreserved(MemberAttributes fieldModifiers)
    {
        CodeCompileUnit document = CreateDocument(includeComponent: true, fieldModifiers);
        CodeTypeDeclaration documentType = GetDocumentType(document);
        CodeMemberField originalField = Assert.Single(documentType.Members.OfType<CodeMemberField>());
        using CSharpCodeProvider provider = new();
        TestLoader loader = new(provider, document);
        using DesignSurface surface = new();
        LoadSuccessfully(surface, loader);
        IComponent component = GetComponent(surface, ComponentFieldName);
        LoaderRootComponent root = Assert.IsType<LoaderRootComponent>(GetRoot(surface));

        Assert.Equal(fieldModifiers, TypeDescriptor.GetProperties(component)["Modifiers"]!.GetValue(component));

        TypeDescriptor.GetProperties(root)[nameof(LoaderRootComponent.Text)]!.SetValue(root, EditedText);
        surface.Flush();

        Assert.Same(document, Assert.Single(loader.WrittenUnits));
        Assert.Same(originalField, Assert.Single(documentType.Members.OfType<CodeMemberField>()));
        Assert.Equal(fieldModifiers, originalField.Attributes);
    }

    // Turning off GenerateMember for a component removes its field from the parsed document right away, and
    // the next write creates the component in a local variable of InitializeComponent instead of a field while
    // saving the design-only setting with the document's resources.
    [WinFormsFact]
    public void CodeDomDesignerLoader_GenerateMemberDisabled_ReplacesFieldWithLocal()
    {
        CodeCompileUnit document = CreateDocument(includeComponent: true);
        CodeTypeDeclaration documentType = GetDocumentType(document);
        using CSharpCodeProvider provider = new();
        TestLoader loader = new(provider, document);
        TestResourceService resources = new();
        ServiceContainer hostServices = new();
        hostServices.AddService(typeof(IResourceService), resources);
        using DesignSurface surface = new(hostServices);
        LoadSuccessfully(surface, loader);
        IComponent component = GetComponent(surface, ComponentFieldName);

        TypeDescriptor.GetProperties(component)["GenerateMember"]!.SetValue(component, false);

        Assert.Empty(documentType.Members.OfType<CodeMemberField>());
        Assert.Equal(false, TypeDescriptor.GetProperties(component)["GenerateMember"]!.GetValue(component));
        Assert.Empty(loader.WrittenUnits);

        surface.Flush();

        Assert.Same(document, Assert.Single(loader.WrittenUnits));
        Assert.Empty(documentType.Members.OfType<CodeMemberField>());
        CodeMemberMethod initializeComponent = GetMethod(documentType, "InitializeComponent");
        CodeVariableDeclarationStatement local = Assert.Single(
            initializeComponent.Statements.OfType<CodeVariableDeclarationStatement>(),
            statement => statement.Name == ComponentFieldName);
        Assert.Equal(typeof(Component).FullName, local.Type.BaseType);
        Assert.Contains(
            initializeComponent.Statements.OfType<CodeAssignStatement>(),
            statement => statement.Left is CodeVariableReferenceExpression { VariableName: ComponentFieldName }
                && statement.Right is CodeObjectCreateExpression);
        Assert.DoesNotContain(
            initializeComponent.Statements.OfType<CodeAssignStatement>(),
            statement => statement.Left is CodeFieldReferenceExpression { FieldName: ComponentFieldName });

        // The design-only setting is stored with the document's resources so a reload keeps it.
        byte[] writtenResources = resources.WrittenResources.ToArray();
        using (ResourceReader reader = new(new MemoryStream(writtenResources)))
        {
            Assert.Contains(
                reader.Cast<DictionaryEntry>(),
                entry => (string)entry.Key == $"{ComponentFieldName}.GenerateMember" && Equals(entry.Value, false));
        }

        // Reopening the written document with its saved resources keeps the component as a local, and the
        // next write does not bring the field back.
        TestLoader reloadLoader = new(provider, document);
        ServiceContainer reloadServices = new();
        reloadServices.AddService(typeof(IResourceService), new TestResourceService(writtenResources));
        using DesignSurface reloadSurface = new(reloadServices);
        LoadSuccessfully(reloadSurface, reloadLoader);
        IComponent reloadedComponent = GetComponent(reloadSurface, ComponentFieldName);
        Assert.Equal(false, TypeDescriptor.GetProperties(reloadedComponent)["GenerateMember"]!.GetValue(reloadedComponent));

        IComponent reloadedRoot = GetRoot(reloadSurface);
        TypeDescriptor.GetProperties(reloadedRoot)[nameof(LoaderRootComponent.Text)]!.SetValue(reloadedRoot, EditedText);
        reloadSurface.Flush();

        Assert.Same(document, Assert.Single(reloadLoader.WrittenUnits));
        Assert.Empty(documentType.Members.OfType<CodeMemberField>());
        Assert.Contains(
            GetMethod(documentType, "InitializeComponent").Statements.OfType<CodeVariableDeclarationStatement>(),
            statement => statement.Name == ComponentFieldName);
    }

    // Renaming a component on the design surface renames its field in the parsed document right away, so the
    // next write updates the existing declaration instead of adding a second one.
    [WinFormsFact]
    public void CodeDomDesignerLoader_RenameComponent_RenamesDocumentField()
    {
        CodeCompileUnit document = CreateDocument(includeComponent: true);
        CodeTypeDeclaration documentType = GetDocumentType(document);
        CodeMemberField field = Assert.Single(documentType.Members.OfType<CodeMemberField>());
        using CSharpCodeProvider provider = new();
        TestLoader loader = new(provider, document);
        using DesignSurface surface = new();
        LoadSuccessfully(surface, loader);
        IComponent component = GetComponent(surface, ComponentFieldName);

        component.Site!.Name = "renamedComponent";

        Assert.Equal("renamedComponent", field.Name);
        Assert.Empty(loader.WrittenUnits);

        surface.Flush();

        Assert.Same(document, Assert.Single(loader.WrittenUnits));
        Assert.Equal("renamedComponent", Assert.Single(documentType.Members.OfType<CodeMemberField>()).Name);
        string code = GenerateCode(provider, document);
        Assert.Contains("this.renamedComponent = new System.ComponentModel.Component()", code);
        Assert.DoesNotContain(ComponentFieldName, code);
    }

    // Renaming the root component renames the designed class in the parsed document.
    [WinFormsFact]
    public void CodeDomDesignerLoader_RenameRootComponent_RenamesDocumentClass()
    {
        CodeCompileUnit document = CreateDocument();
        CodeTypeDeclaration documentType = GetDocumentType(document);
        using CSharpCodeProvider provider = new();
        TestLoader loader = new(provider, document);
        using DesignSurface surface = new();
        LoadSuccessfully(surface, loader);

        GetRoot(surface).Site!.Name = "RenamedDocument";

        Assert.Equal("RenamedDocument", documentType.Name);
        Assert.Same(documentType, surface.GetService(typeof(CodeTypeDeclaration)));
    }

    // Removing a component from the design surface removes its field from the parsed document.
    [WinFormsFact]
    public void CodeDomDesignerLoader_RemoveComponent_RemovesDocumentField()
    {
        CodeCompileUnit document = CreateDocument(includeComponent: true);
        CodeTypeDeclaration documentType = GetDocumentType(document);
        using CSharpCodeProvider provider = new();
        TestLoader loader = new(provider, document);
        using DesignSurface surface = new();
        LoadSuccessfully(surface, loader);
        IDesignerHost host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;

        host.DestroyComponent(GetComponent(surface, ComponentFieldName));

        Assert.Empty(documentType.Members.OfType<CodeMemberField>());
        Assert.Null(host.Container.Components[ComponentFieldName]);

        // The next write also drops the component's initialization code.
        surface.Flush();

        Assert.Same(document, Assert.Single(loader.WrittenUnits));
        Assert.DoesNotContain(ComponentFieldName, GenerateCode(provider, document));
    }

    // Member names are matched using the language's case sensitivity when changes are merged: a
    // case-insensitive language reuses an existing method whose name differs only by case, while a
    // case-sensitive language adds a separate InitializeComponent method.
    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void CodeDomDesignerLoader_Flush_MemberNameDiffersOnlyByCase_UsesLanguageCaseSensitivity(bool visualBasic)
    {
        CodeCompileUnit document = CreateDocument();
        CodeTypeDeclaration documentType = GetDocumentType(document);
        CodeMemberMethod lowerCaseMethod = GetMethod(documentType, "InitializeComponent");
        lowerCaseMethod.Name = "initializecomponent";
        using CodeDomProvider provider = visualBasic ? new VBCodeProvider() : new CSharpCodeProvider();
        TestLoader loader = new(provider, document);
        using DesignSurface surface = new();
        surface.BeginLoad(loader);
        Assert.Empty(surface.LoadErrors);
        LoaderRootComponent root = Assert.IsType<LoaderRootComponent>(GetRoot(surface));
        Assert.Null(root.Text);

        TypeDescriptor.GetProperties(root)[nameof(LoaderRootComponent.Text)]!.SetValue(root, EditedText);
        surface.Flush();

        CodeMemberMethod[] initializeMethods = [.. documentType.Members.OfType<CodeMemberMethod>()
            .Where(method => string.Equals(method.Name, "InitializeComponent", StringComparison.OrdinalIgnoreCase))];
        if (visualBasic)
        {
            Assert.Same(lowerCaseMethod, Assert.Single(initializeMethods));
        }
        else
        {
            Assert.Equal(2, initializeMethods.Length);
            Assert.Equal([LoadedText], GetAssignedTextValues(lowerCaseMethod));
        }

        Assert.Equal([EditedText], GetAssignedTextValues(initializeMethods.Single(method => method != lowerCaseMethod || visualBasic)));
    }

    // The written document is real source for the loader's language: generated C# and Visual Basic compile,
    // the compiled class applies the designer's value and keeps user code, and loading the written document
    // again restores the edited value.
    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void CodeDomDesignerLoader_Flush_WrittenDocument_CompilesAndReloads(bool visualBasic)
    {
        using CodeDomProvider provider = visualBasic ? new VBCodeProvider() : new CSharpCodeProvider();
        TestLoader loader = new(provider, CreateDocument());
        using (DesignSurface surface = new())
        {
            LoadSuccessfully(surface, loader);
            LoaderRootComponent root = Assert.IsType<LoaderRootComponent>(GetRoot(surface));
            TypeDescriptor.GetProperties(root)[nameof(LoaderRootComponent.Text)]!.SetValue(root, EditedText);
            surface.Flush();
        }

        CodeCompileUnit written = Assert.Single(loader.WrittenUnits);
        AssertCompiledDocument(provider, written);

        TestLoader reloader = new(provider, written);
        using DesignSurface reloadedSurface = new();
        reloadedSurface.BeginLoad(reloader);
        Assert.Empty(reloadedSurface.LoadErrors);
        Assert.Equal(EditedText, Assert.IsType<LoaderRootComponent>(GetRoot(reloadedSurface)).Text);
    }

    private static string GenerateCode(CodeDomProvider provider, CodeCompileUnit unit)
    {
        using StringWriter writer = new(CultureInfo.InvariantCulture);
        provider.GenerateCodeFromCompileUnit(unit, writer, new CodeGeneratorOptions());
        return writer.ToString();
    }

    private static void AssertCompiledDocument(CodeDomProvider provider, CodeCompileUnit unit)
    {
        string fullName = $"{DocumentNamespace}.{DocumentTypeName}";
        if (provider is VBCodeProvider)
        {
            // Prevent the generated Option Strict directive from overriding the compilation options.
            unit.UserData["AllowLateBound"] = false;
        }

        string source = GenerateCode(provider, unit);
        MetadataReference[] references =
        [
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(Assembly.Load("System.Runtime").Location),
            MetadataReference.CreateFromFile(typeof(Component).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(LoaderRootComponent).Assembly.Location)
        ];

        Compilation compilation = provider is VBCodeProvider
            ? VisualBasicCompilation.Create(
                fullName,
                [VisualBasicSyntaxTree.ParseText(source)],
                references,
                new VisualBasicCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optionStrict: OptionStrict.On))
            : CSharpCompilation.Create(
                fullName,
                [CSharpSyntaxTree.ParseText(source)],
                references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        using MemoryStream image = new();
        var result = compilation.Emit(image, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics) + Environment.NewLine + source);

        image.Position = 0;
        AssemblyLoadContext context = new(name: null, isCollectible: true);
        try
        {
            Type generatedType = context.LoadFromStream(image).GetType(fullName, throwOnError: true)!;
            using LoaderRootComponent instance = Assert.IsAssignableFrom<LoaderRootComponent>(Activator.CreateInstance(generatedType, nonPublic: true));
            Assert.Equal(EditedText, instance.Text);
            MethodInfo userMethod = generatedType.GetMethod(UserMethodName, BindingFlags.Instance | BindingFlags.NonPublic)!;
            Assert.Equal(UserValue, userMethod.Invoke(instance, null));
        }
        finally
        {
            context.Unload();
        }
    }

    private static void LoadSuccessfully(DesignSurface surface, TestLoader loader)
    {
        surface.BeginLoad(loader);

        Assert.Empty(surface.LoadErrors);
        Assert.True(surface.IsLoaded);
        Assert.Equal(1, loader.ParseCount);
    }

    private static void AssertNotLoaded(DesignSurface surface, TestLoader loader)
    {
        Assert.False(surface.IsLoaded);
        Assert.Equal(1, loader.ParseCount);
        Assert.Null(surface.GetService(typeof(CodeTypeDeclaration)));
        Assert.Null(((IDesignerHost)surface.GetService(typeof(IDesignerHost))!).RootComponent);
    }

    private static IComponent GetRoot(DesignSurface surface)
        => ((IDesignerHost)surface.GetService(typeof(IDesignerHost))!).RootComponent;

    private static IComponent GetComponent(DesignSurface surface, string name)
        => Assert.IsAssignableFrom<IComponent>(surface.ComponentContainer.Components[name]);

    private static CodeTypeDeclaration GetDocumentType(CodeCompileUnit document) => document.Namespaces[0].Types[0];

    private static CodeMemberMethod GetMethod(CodeTypeDeclaration type, string name)
        => Assert.Single(type.Members.OfType<CodeMemberMethod>(), method => method.Name == name);

    private static string[] GetAssignedTextValues(CodeMemberMethod method)
        => [.. method.Statements.OfType<CodeAssignStatement>()
            .Where(statement => statement.Left is CodePropertyReferenceExpression { PropertyName: nameof(LoaderRootComponent.Text) })
            .Select(statement => Assert.IsType<string>(Assert.IsType<CodePrimitiveExpression>(statement.Right).Value))];

    private static CodeTypeDeclaration CreateType(string name, Type baseType)
    {
        CodeTypeDeclaration type = new(name);
        type.BaseTypes.Add(baseType);
        return type;
    }

    private static CodeTypeDeclaration CreateType(string name, string baseType)
    {
        CodeTypeDeclaration type = new(name);
        type.BaseTypes.Add(new CodeTypeReference(baseType));
        return type;
    }

    private static CodeCompileUnit CreateDocument(bool includeComponent = false, MemberAttributes fieldModifiers = MemberAttributes.Private)
    {
        CodeTypeDeclaration type = CreateType(DocumentTypeName, typeof(LoaderRootComponent));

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

        initializeComponent.Statements.Add(new CodeAssignStatement(
            new CodePropertyReferenceExpression(new CodeThisReferenceExpression(), nameof(LoaderRootComponent.Text)),
            new CodePrimitiveExpression(LoadedText)));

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

    private sealed class TestLoader : CodeDomDesignerLoader
    {
        private readonly CodeDomProvider? _provider;
        private readonly CodeCompileUnit? _document;
        private readonly bool _supplyTypeResolution;

        public TestLoader(CodeDomProvider? provider, CodeCompileUnit? document, bool supplyTypeResolution = true)
        {
            _provider = provider;
            _document = document;
            _supplyTypeResolution = supplyTypeResolution;
        }

        public TestTypeResolutionService OwnTypeResolutionService { get; } = new();

        public int ParseCount { get; private set; }

        public int TypeResolutionServiceRequests { get; private set; }

        public List<CodeCompileUnit> WrittenUnits { get; } = [];

        protected override CodeDomProvider? CodeDomProvider => _provider;

        protected override ITypeResolutionService? TypeResolutionService
        {
            get
            {
                TypeResolutionServiceRequests++;
                return _supplyTypeResolution ? OwnTypeResolutionService : null;
            }
        }

        protected override CodeCompileUnit Parse()
        {
            ParseCount++;
            return _document!;
        }

        protected override void Write(CodeCompileUnit unit) => WrittenUnits.Add(unit);
    }

    // A designable root with a minimal root designer. Unlike the Form designer, it installs no menu commands,
    // so activating the designer never queries the system clipboard.
    [Designer(typeof(TestRootDesigner), typeof(IRootDesigner))]
    public class LoaderRootComponent : Component
    {
        public string? Text { get; set; }
    }

#pragma warning disable CS0618 // RootDesignerSerializerAttribute is obsolete but still honored by the loader.
    [Designer(typeof(TestRootDesigner), typeof(IRootDesigner))]
    [RootDesignerSerializer(typeof(LegacyRootSerializer), typeof(CodeDomSerializer), reloadable: true)]
#pragma warning restore CS0618
    public class LegacyRootComponent : Component
    {
        public string? Text { get; set; }

        internal CodeTypeDeclaration? LoadedDeclaration { get; set; }

        internal int SerializeCount { get; set; }
    }

    public class NonDesignableBase
    {
    }

    private sealed class LegacyRootSerializer : CodeDomSerializer
    {
        public const string MarkerFieldName = "legacyMarker";

        public override object Deserialize(IDesignerSerializationManager manager, object codeObject)
        {
            CodeTypeDeclaration declaration = (CodeTypeDeclaration)codeObject;
            LegacyRootComponent root = (LegacyRootComponent)manager.CreateInstance(typeof(LegacyRootComponent), arguments: null, declaration.Name, addToContainer: true);
            root.LoadedDeclaration = declaration;
            return root;
        }

        public override object Serialize(IDesignerSerializationManager manager, object value)
        {
            LegacyRootComponent root = (LegacyRootComponent)value;
            root.SerializeCount++;
            CodeTypeDeclaration declaration = CreateType(manager.GetName(value)!, typeof(LegacyRootComponent));
            declaration.Members.Add(new CodeMemberField(typeof(string), MarkerFieldName));
            return declaration;
        }
    }

    private sealed class TestRootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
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

    private sealed class TestResourceService(byte[]? existingResources = null) : IResourceService
    {
        public MemoryStream WrittenResources { get; } = new();

        public IResourceReader GetResourceReader(CultureInfo info)
            => new ResourceReader(new MemoryStream(existingResources ?? EmptyResources));

        public IResourceWriter GetResourceWriter(CultureInfo info) => new ResourceWriter(WrittenResources);

        private static byte[] EmptyResources
        {
            get
            {
                using MemoryStream stream = new();
                using (ResourceWriter writer = new(stream))
                {
                    writer.Generate();
                }

                return stream.ToArray();
            }
        }
    }
}
