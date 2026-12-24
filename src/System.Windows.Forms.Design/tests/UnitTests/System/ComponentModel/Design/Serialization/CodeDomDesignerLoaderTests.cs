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
    private const string DocumentTypeName = "TestDocument";
    private const string LoadedText = "Loaded text";

    private static readonly string[] s_expectedReloadEvents = ["Unloading", "Unloaded", "Loading", "Loaded(HasSucceeded: True)"];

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
        Assert.Equal(LoadedText, Assert.IsType<TestRootComponent>(surface.ComponentContainer.Components[0]).Text);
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
        CodeCompileUnit editedDocument = CreateDocument("RenamedDocument", LoadedText);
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

    // End to end through the loader's idle-time reload: after an edit that only touches user code, a
    // reload-aware provider lets the active designer skip the reload, so the surface is neither unloaded nor
    // reloaded and keeps its original root component.
    [WinFormsFact]
    public void CodeDomDesignerLoader_Reload_IrrelevantUserCodeChange_ReloadAwareProviderKeepsDesignerLoaded()
    {
        using ReloadAwareCodeDomProvider provider = new(CreateDocument(DocumentTypeName, LoadedText));
        TestCodeDomDesignerLoader loader = new(provider, CreateDocument(DocumentTypeName, LoadedText));
        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadActiveSurface(manager, surface, loader);
        TestRootComponent loadedRoot = Assert.IsType<TestRootComponent>(surface.ComponentContainer.Components[0]);
        List<string> surfaceEvents = RecordSurfaceEvents(surface);
        CodeCompileUnit editedDocument = CreateDocument(DocumentTypeName, LoadedText, userCodeValue: 42);
        loader.Document = editedDocument;

        loader.RequestReload(force: false);
        Assert.Equal(1, loader.ParseCount);
        Application.RaiseIdle(EventArgs.Empty);

        Assert.Empty(surfaceEvents);
        Assert.Equal(2, loader.ParseCount);
        Assert.Same(editedDocument, Assert.Single(provider.ReceivedTrees));
        Assert.Same(loadedRoot, Assert.Single(surface.ComponentContainer.Components.Cast<IComponent>()));
        Assert.Equal(LoadedText, loadedRoot.Text);
    }

    // End to end through the loader's idle-time reload: when generated InitializeComponent code changes, the
    // reload-aware provider asks for a reload, so the surface unloads and reloads a new root component that
    // reflects the edited initialization.
    [WinFormsFact]
    public void CodeDomDesignerLoader_Reload_InitializeComponentChange_ReloadAwareProviderReloadsDesigner()
    {
        using ReloadAwareCodeDomProvider provider = new(CreateDocument(DocumentTypeName, LoadedText));
        TestCodeDomDesignerLoader loader = new(provider, CreateDocument(DocumentTypeName, LoadedText));
        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadActiveSurface(manager, surface, loader);
        TestRootComponent loadedRoot = Assert.IsType<TestRootComponent>(surface.ComponentContainer.Components[0]);
        List<string> surfaceEvents = RecordSurfaceEvents(surface);
        CodeCompileUnit editedDocument = CreateDocument(DocumentTypeName, "Edited text");
        loader.Document = editedDocument;

        loader.RequestReload(force: false);
        Assert.Empty(surfaceEvents);
        Application.RaiseIdle(EventArgs.Empty);

        Assert.Equal(s_expectedReloadEvents, surfaceEvents);
        Assert.Same(editedDocument, Assert.Single(provider.ReceivedTrees));
        Assert.Empty(surface.LoadErrors);
        TestRootComponent reloadedRoot = Assert.IsType<TestRootComponent>(Assert.Single(surface.ComponentContainer.Components.Cast<IComponent>()));
        Assert.NotSame(loadedRoot, reloadedRoot);
        Assert.Equal("Edited text", reloadedRoot.Text);
    }

    // End to end through the loader's idle-time reload: a provider without ICodeDomDesignerReload cannot tell
    // the loader that an edit is irrelevant, so even a user-code-only change follows the default path and the
    // surface is unloaded and reloaded.
    [WinFormsFact]
    public void CodeDomDesignerLoader_Reload_ProviderWithoutReloadInterface_ReloadsDesignerForUserCodeChange()
    {
        using CSharpCodeProvider provider = new();
        TestCodeDomDesignerLoader loader = new(provider, CreateDocument(DocumentTypeName, LoadedText));
        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadActiveSurface(manager, surface, loader);
        TestRootComponent loadedRoot = Assert.IsType<TestRootComponent>(surface.ComponentContainer.Components[0]);
        List<string> surfaceEvents = RecordSurfaceEvents(surface);
        CodeCompileUnit editedDocument = CreateDocument(DocumentTypeName, LoadedText, userCodeValue: 42);
        loader.Document = editedDocument;

        loader.RequestReload(force: false);
        Assert.Empty(surfaceEvents);
        Application.RaiseIdle(EventArgs.Empty);

        Assert.Equal(s_expectedReloadEvents, surfaceEvents);
        Assert.Empty(surface.LoadErrors);
        Assert.Same(editedDocument.Namespaces[0].Types[0], surface.GetService(typeof(CodeTypeDeclaration)));
        Assert.NotSame(loadedRoot, Assert.Single(surface.ComponentContainer.Components.Cast<IComponent>()));
    }

    // A forced reload bypasses the provider's optimization: even an irrelevant user-code edit reloads the
    // designer, and the reload-aware provider is never asked whether the reload is needed.
    [WinFormsFact]
    public void CodeDomDesignerLoader_Reload_Forced_ReloadsDesignerWithoutConsultingProvider()
    {
        using ReloadAwareCodeDomProvider provider = new(CreateDocument(DocumentTypeName, LoadedText));
        TestCodeDomDesignerLoader loader = new(provider, CreateDocument(DocumentTypeName, LoadedText));
        using TestDesignSurfaceManager manager = new();
        using DesignSurface surface = manager.CreateDesignSurface();
        LoadActiveSurface(manager, surface, loader);
        TestRootComponent loadedRoot = Assert.IsType<TestRootComponent>(surface.ComponentContainer.Components[0]);
        List<string> surfaceEvents = RecordSurfaceEvents(surface);
        CodeCompileUnit editedDocument = CreateDocument(DocumentTypeName, LoadedText, userCodeValue: 42);
        loader.Document = editedDocument;

        loader.RequestReload(force: true);
        Assert.Empty(surfaceEvents);
        Application.RaiseIdle(EventArgs.Empty);

        Assert.Equal(s_expectedReloadEvents, surfaceEvents);
        Assert.Empty(provider.ReceivedTrees);
        Assert.Empty(surface.LoadErrors);
        Assert.Same(editedDocument.Namespaces[0].Types[0], surface.GetService(typeof(CodeTypeDeclaration)));
        Assert.NotSame(loadedRoot, Assert.Single(surface.ComponentContainer.Components.Cast<IComponent>()));
    }

    private static void LoadActiveSurface(DesignSurfaceManager manager, DesignSurface surface, TestCodeDomDesignerLoader loader)
    {
        LoadSurface(surface, loader);

        // The loader only reloads at idle while its design surface is the manager's active surface.
        manager.ActiveDesignSurface = surface;
        Assert.Same(surface, manager.ActiveDesignSurface);
    }

    private static List<string> RecordSurfaceEvents(DesignSurface surface)
    {
        List<string> events = [];
        surface.Unloading += (sender, e) => events.Add("Unloading");
        surface.Unloaded += (sender, e) => events.Add("Unloaded");
        surface.Loading += (sender, e) => events.Add("Loading");
        surface.Loaded += (sender, e) => events.Add($"Loaded(HasSucceeded: {e.HasSucceeded})");

        return events;
    }

    private static void LoadSurface(DesignSurface surface, TestCodeDomDesignerLoader loader)
    {
        surface.BeginLoad(loader);

        Assert.True(surface.IsLoaded);
        Assert.Empty(surface.LoadErrors);
        Assert.Equal(1, loader.ParseCount);
        Assert.Equal(LoadedText, Assert.IsType<TestRootComponent>(surface.ComponentContainer.Components[0]).Text);
    }

    private static CodeCompileUnit CreateDocument(
        string typeName,
        string text,
        int userCodeValue = 0,
        string? baseType = null)
    {
        CodeMemberMethod initializeComponent = new()
        {
            Name = "InitializeComponent",
            Attributes = MemberAttributes.Private
        };

        initializeComponent.Statements.Add(new CodeAssignStatement(
            new CodePropertyReferenceExpression(new CodeThisReferenceExpression(), nameof(TestRootComponent.Text)),
            new CodePrimitiveExpression(text)));

        CodeMemberMethod userCode = new()
        {
            Name = "GetUserValue",
            Attributes = MemberAttributes.Private,
            ReturnType = new CodeTypeReference(typeof(int))
        };

        userCode.Statements.Add(new CodeMethodReturnStatement(new CodePrimitiveExpression(userCodeValue)));

        CodeTypeDeclaration type = new(typeName);
        type.BaseTypes.Add(baseType is null ? new CodeTypeReference(typeof(TestRootComponent)) : new CodeTypeReference(baseType));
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

        public void RequestReload(bool force) => Reload(force ? ReloadOptions.Force : ReloadOptions.Default);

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

    // Design hosts such as Visual Studio publish the DesignSurfaceManager as a service; the loader's idle-time
    // reload looks it up to confirm that its surface is still the active one.
    private sealed class TestDesignSurfaceManager : DesignSurfaceManager
    {
        public TestDesignSurfaceManager() => ServiceContainer.AddService(typeof(DesignSurfaceManager), this);
    }

    // A designable root with a minimal root designer. Unlike the Form designer, it installs no menu commands,
    // so activating the designer never queries the system clipboard to update paste status.
    [Designer(typeof(TestRootDesigner), typeof(IRootDesigner))]
    private sealed class TestRootComponent : Component
    {
        public string? Text { get; set; }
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
}
