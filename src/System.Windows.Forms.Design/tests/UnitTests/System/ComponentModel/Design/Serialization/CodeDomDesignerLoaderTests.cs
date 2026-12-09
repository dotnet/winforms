// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.CodeDom.Compiler;
using System.Globalization;
using System.Reflection;
using Microsoft.CSharp;

namespace System.ComponentModel.Design.Serialization.Tests;

public class CodeDomDesignerLoaderTests
{
    private const string DocumentNamespace = "CodeDomDesignerLoaderTestNamespace";
    private const string DocumentTypeName = "TestForm";
    private const string LoadedText = "Loaded text";

    // Before anything has been loaded there is no document to compare against, so the loader must
    // request a reload without parsing or consulting the provider, even when the provider could decide.
    [WinFormsFact]
    public void CodeDomDesignerLoader_IsReloadNeeded_NoLoadedDocument_ReturnsTrueWithoutParsing()
    {
        using ReloadAwareCodeDomProvider provider = new(CreateDocument(DocumentTypeName, LoadedText));
        TestCodeDomDesignerLoader loader = new(provider, CreateDocument(DocumentTypeName, LoadedText));

        Assert.True(loader.CallIsReloadNeeded());
        Assert.Equal(0, loader.ParseCount);
        Assert.Empty(provider.ReceivedTrees);
    }

    // A provider that does not implement ICodeDomDesignerReload cannot optimize the reload, so the loader
    // follows its default path: it requests a reload without re-parsing, even for an irrelevant user-code edit.
    [WinFormsFact]
    public void CodeDomDesignerLoader_IsReloadNeeded_ProviderWithoutReloadInterface_ReturnsTrueWithoutParsing()
    {
        using CSharpCodeProvider provider = new();
        TestCodeDomDesignerLoader loader = new(provider, CreateDocument(DocumentTypeName, LoadedText));
        using DesignSurface surface = new();
        LoadSurface(surface, loader);
        CodeTypeDeclaration loadedDeclaration = Assert.IsType<CodeTypeDeclaration>(surface.GetService(typeof(CodeTypeDeclaration)));

        loader.Document = CreateDocument(DocumentTypeName, LoadedText, userCodeValue: 42);

        Assert.True(loader.CallIsReloadNeeded());
        Assert.Equal(1, loader.ParseCount);
        Assert.Same(loadedDeclaration, surface.GetService(typeof(CodeTypeDeclaration)));
    }

    // When only user code outside InitializeComponent changes, a reload-aware provider receives the freshly
    // parsed compile unit, decides that the designer is unaffected, and the loader avoids the reload while
    // adopting the new parse tree as its current document.
    [WinFormsFact]
    public void CodeDomDesignerLoader_IsReloadNeeded_IrrelevantUserCodeChange_ProviderAvoidsReload()
    {
        using ReloadAwareCodeDomProvider provider = new(CreateDocument(DocumentTypeName, LoadedText));
        TestCodeDomDesignerLoader loader = new(provider, CreateDocument(DocumentTypeName, LoadedText));
        using DesignSurface surface = new();
        LoadSurface(surface, loader);
        CodeCompileUnit editedDocument = CreateDocument(DocumentTypeName, LoadedText, userCodeValue: 42);
        loader.Document = editedDocument;

        Assert.False(loader.CallIsReloadNeeded());
        Assert.Equal(2, loader.ParseCount);
        Assert.Same(editedDocument, Assert.Single(provider.ReceivedTrees));
        Assert.Same(editedDocument.Namespaces[0].Types[0], surface.GetService(typeof(CodeTypeDeclaration)));
        Assert.Equal(LoadedText, Assert.IsType<Form>(surface.ComponentContainer.Components[0]).Text);
    }

    // When the generated InitializeComponent code changes, the reload-aware provider receives the freshly
    // parsed compile unit and asks for a reload, which the loader honors.
    [WinFormsFact]
    public void CodeDomDesignerLoader_IsReloadNeeded_InitializeComponentChange_ProviderRequestsReload()
    {
        using ReloadAwareCodeDomProvider provider = new(CreateDocument(DocumentTypeName, LoadedText));
        TestCodeDomDesignerLoader loader = new(provider, CreateDocument(DocumentTypeName, LoadedText));
        using DesignSurface surface = new();
        LoadSurface(surface, loader);
        CodeCompileUnit editedDocument = CreateDocument(DocumentTypeName, "Edited text");
        loader.Document = editedDocument;

        Assert.True(loader.CallIsReloadNeeded());
        Assert.Equal(2, loader.ParseCount);
        Assert.Same(editedDocument, Assert.Single(provider.ReceivedTrees));
    }

    // Even when the provider considers the edit irrelevant, renaming the designed class always requires a
    // reload because the loaded root component no longer matches the document type.
    [WinFormsFact]
    public void CodeDomDesignerLoader_IsReloadNeeded_DesignedTypeRenamed_ReturnsTrueDespiteProviderDecision()
    {
        using ReloadAwareCodeDomProvider provider = new(CreateDocument(DocumentTypeName, LoadedText));
        TestCodeDomDesignerLoader loader = new(provider, CreateDocument(DocumentTypeName, LoadedText));
        using DesignSurface surface = new();
        LoadSurface(surface, loader);
        CodeCompileUnit editedDocument = CreateDocument("RenamedForm", LoadedText);
        loader.Document = editedDocument;

        Assert.True(loader.CallIsReloadNeeded());
        Assert.Same(editedDocument, Assert.Single(provider.ReceivedTrees));
        Assert.False(provider.LastDecision);
    }

    // If the edited source can no longer be parsed, the loader cannot ask the provider about it and requests
    // a reload so that the error surfaces to the user during the actual reload.
    [WinFormsFact]
    public void CodeDomDesignerLoader_IsReloadNeeded_ParseThrows_ReturnsTrueWithoutConsultingProvider()
    {
        using ReloadAwareCodeDomProvider provider = new(CreateDocument(DocumentTypeName, LoadedText));
        TestCodeDomDesignerLoader loader = new(provider, CreateDocument(DocumentTypeName, LoadedText));
        using DesignSurface surface = new();
        LoadSurface(surface, loader);
        loader.ParseException = new InvalidOperationException("Parse failure");

        Assert.True(loader.CallIsReloadNeeded());
        Assert.Equal(2, loader.ParseCount);
        Assert.Empty(provider.ReceivedTrees);
    }

    // If the edited source parses but no longer contains a designable class, the parse tree is discarded,
    // the provider is not consulted, and the loader requests a reload.
    [WinFormsFact]
    public void CodeDomDesignerLoader_IsReloadNeeded_ParsedDocumentNotDesignable_ReturnsTrueWithoutConsultingProvider()
    {
        using ReloadAwareCodeDomProvider provider = new(CreateDocument(DocumentTypeName, LoadedText));
        TestCodeDomDesignerLoader loader = new(provider, CreateDocument(DocumentTypeName, LoadedText));
        using DesignSurface surface = new();
        LoadSurface(surface, loader);
        loader.Document = CreateDocument(DocumentTypeName, LoadedText, baseType: "Missing.UnresolvableBaseType");

        Assert.True(loader.CallIsReloadNeeded());
        Assert.Equal(2, loader.ParseCount);
        Assert.Empty(provider.ReceivedTrees);
    }

    private static void LoadSurface(DesignSurface surface, TestCodeDomDesignerLoader loader)
    {
        surface.BeginLoad(loader);

        Assert.True(surface.IsLoaded);
        Assert.Empty(surface.LoadErrors);
        Assert.Equal(1, loader.ParseCount);
        Assert.Equal(LoadedText, Assert.IsType<Form>(surface.ComponentContainer.Components[0]).Text);
    }

    private static CodeCompileUnit CreateDocument(
        string typeName,
        string text,
        int userCodeValue = 0,
        string baseType = "System.Windows.Forms.Form")
    {
        CodeMemberMethod initializeComponent = new()
        {
            Name = "InitializeComponent",
            Attributes = MemberAttributes.Private
        };

        initializeComponent.Statements.Add(new CodeAssignStatement(
            new CodePropertyReferenceExpression(new CodeThisReferenceExpression(), nameof(Form.Text)),
            new CodePrimitiveExpression(text)));

        CodeMemberMethod userCode = new()
        {
            Name = "GetUserValue",
            Attributes = MemberAttributes.Private,
            ReturnType = new CodeTypeReference(typeof(int))
        };

        userCode.Statements.Add(new CodeMethodReturnStatement(new CodePrimitiveExpression(userCodeValue)));

        CodeTypeDeclaration type = new(typeName);
        type.BaseTypes.Add(new CodeTypeReference(baseType));
        type.Members.Add(initializeComponent);
        type.Members.Add(userCode);

        CodeNamespace codeNamespace = new(DocumentNamespace);
        codeNamespace.Types.Add(type);

        CodeCompileUnit unit = new();
        unit.Namespaces.Add(codeNamespace);
        return unit;
    }

    private sealed class TestCodeDomDesignerLoader : CodeDomDesignerLoader
    {
        private readonly CodeDomProvider _provider;

        public TestCodeDomDesignerLoader(CodeDomProvider provider, CodeCompileUnit document)
        {
            _provider = provider;
            Document = document;
        }

        public CodeCompileUnit Document { get; set; }

        public Exception? ParseException { get; set; }

        public int ParseCount { get; private set; }

        protected override CodeDomProvider CodeDomProvider => _provider;

        protected override ITypeResolutionService TypeResolutionService { get; } = new TestTypeResolutionService();

        public bool CallIsReloadNeeded() => IsReloadNeeded();

        protected override CodeCompileUnit Parse()
        {
            ParseCount++;
            return ParseException is { } exception ? throw exception : Document;
        }

        protected override void Write(CodeCompileUnit unit)
        {
        }
    }

    private sealed class ReloadAwareCodeDomProvider : CSharpCodeProvider, ICodeDomDesignerReload
    {
        private readonly string _loadedInitializeComponent;

        public ReloadAwareCodeDomProvider(CodeCompileUnit loadedDocument)
        {
            _loadedInitializeComponent = GetInitializeComponentCode(loadedDocument);
        }

        public List<CodeCompileUnit> ReceivedTrees { get; } = [];

        public bool? LastDecision { get; private set; }

        public bool ShouldReloadDesigner(CodeCompileUnit newTree)
        {
            ReceivedTrees.Add(newTree);
            LastDecision = GetInitializeComponentCode(newTree) != _loadedInitializeComponent;
            return LastDecision.Value;
        }

        private string GetInitializeComponentCode(CodeCompileUnit unit)
        {
            foreach (CodeNamespace codeNamespace in unit.Namespaces)
            {
                foreach (CodeTypeDeclaration type in codeNamespace.Types)
                {
                    foreach (CodeTypeMember member in type.Members)
                    {
                        if (member is CodeMemberMethod { Name: "InitializeComponent" })
                        {
                            using StringWriter writer = new(CultureInfo.InvariantCulture);
                            GenerateCodeFromMember(member, writer, new CodeGeneratorOptions());
                            return writer.ToString();
                        }
                    }
                }
            }

            return string.Empty;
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
