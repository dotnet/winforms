// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Windows.Forms.CSharp.Analyzers.Designer;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Testing;

namespace System.Windows.Forms.Analyzers.Tests;

/// <summary>
///  Tests the C# WinForms Designer guardrails.
/// </summary>
[ForceGC]
[SkipOnArchitecture(TestArchitectures.X86, "Analyzer tests require Roslyn reference assembly extraction")]
public class DesignerAnalyzerTests
{
    private const string MainSource =
        """
        using System.Windows.Forms;

        namespace Test;

        partial class Form1 : Form
        {
            public Form1()
            {
                InitializeComponent();
            }
        }
        """;

    private static readonly ReferenceAssemblies s_windowsDesktopReferences =
        ReferenceAssemblies.Net.Net90.AddPackages(
            [new PackageIdentity("Microsoft.WindowsDesktop.App.Ref", "9.0.0")]);

    [Fact]
    public async Task InitializeComponent_ValidGeneratedCode_NoDiagnostic()
    {
        const string designerSource =
            """
            using System.ComponentModel;
            using System.Windows.Forms;

            namespace Test;

            partial class Form1
            {
                private IContainer? components;

                protected override void Dispose(bool disposing)
                {
                    components?.Dispose();
                    base.Dispose(disposing);
                }

                private void InitializeComponent()
                {
                    button1 = new Button();
                    Controls.Add(button1);
                }

                private Button button1;
            }
            """;

        AnalyzerTestCase testCase = CreateTestCase(designerSource);

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<DesignerFileStructureAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task InitializeComponent_ControlFlow_ReportsDiagnostic()
    {
        const string designerSource =
            """
            using System.Windows.Forms;

            namespace Test;

            partial class Form1
            {
                private void InitializeComponent()
                {
                    {|WFO3000:if|} (true)
                    {
                        Controls.Add(new Button());
                    }
                }
            }
            """;

        AnalyzerTestCase testCase = CreateTestCase(designerSource);

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("{|WFO3000:for|} (int i = 0; i < Controls.Count; i++) { }")]
    [InlineData("{|WFO3000:foreach|} (Control control in Controls) { }")]
    [InlineData("{|WFO3000:while|} (DesignMode) { }")]
    [InlineData("{|WFO3000:do|} { } while (DesignMode);")]
    [InlineData("{|WFO3000:if|} (DesignMode) { }")]
    [InlineData("{|WFO3000:switch|} (Controls.Count) { default: break; }")]
    [InlineData("_ = Controls.Count {|WFO3000:switch|} { _ => 0 };")]
    [InlineData("void {|WFO3000:Configure|}() { }")]
    [InlineData("{|WFO3000:goto|} End; End:;")]
    [InlineData("{|WFO3000:try|} { } catch { }")]
    [InlineData("{|WFO3000:lock|} (this) { }")]
    [InlineData("Tag {|WFO3007:??=|} new object();")]
    [InlineData("{|WFO3000:foreach|} (var (x, y) in new (int, int)[] { (1, 2) }) { }")]
    [InlineData("{|WFO3000:using|} (var component = new System.ComponentModel.Component()) { }")]
    [InlineData("{|WFO3000:using|} var component = new System.ComponentModel.Component();")]
    public async Task InitializeComponent_UnsupportedConstruct_ReportsDiagnostic(string statement)
    {
        string designerSource =
            $$"""
            using System.Windows.Forms;

            namespace Test;

            partial class Form1
            {
                private void InitializeComponent()
                {
                    {{statement}}
                }
            }
            """;

        AnalyzerTestCase testCase = CreateTestCase(designerSource);

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task InitializeComponent_CodeDomUnsupportedExpressions_ReportDiagnostics()
    {
        const string designerSource =
            """
            using System;
            using System.Windows.Forms;

            namespace Test;

            partial class Form1
            {
                private void InitializeComponent()
                {
                    string name = {|WFO3005:nameof|}(Form1);
                    string text = {|WFO3009:$"|}{name}: {Controls.Count}";
                    EventHandler handler = (_, _) {|WFO3010:=>|} Text = text;
                    EventHandler alternate = {|WFO3010:delegate|} { };
                    object value = Tag {|WFO3007:??|} this;
                    Control? control = Parent{|WFO3008:?|}.Parent;
                    int count = DesignMode {|WFO3006:?|} 0 : Controls.Count;
                }
            }
            """;

        AnalyzerTestCase testCase = CreateTestCase(designerSource);

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task DesignerFile_CollectionExpression_ReportsDiagnostic()
    {
        const string designerSource =
            """
            using System.Windows.Forms;

            namespace Test;

            partial class Form1
            {
                private void InitializeComponent()
                {
                    Control[] controls = {|WFO3004:[|}new Button()];
                }
            }
            """;

        AnalyzerTestCase testCase = CreateTestCase(designerSource);

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<DesignerFileStructureAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task DesignerMembers_ReportStructuralDiagnostics()
    {
        const string designerSource =
            """
            using System;
            using System.Windows.Forms;

            namespace Test;

            partial class Form1
            {
                private Button {|WFO3002:button1|};

                private void InitializeComponent()
                {
                    button1 = new Button();
                }

                public int {|WFO3001:Value|} { get; set; }
                public event EventHandler? {|WFO3003:Changed|};
                public delegate void {|WFO3003:Callback|}();
            }
            """;

        AnalyzerTestCase testCase = CreateTestCase(designerSource);

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<DesignerFileStructureAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task MainFileField_ReferencedByInitializeComponent_ReportsDiagnosticAtDeclaration()
    {
        const string mainSource =
            """
            using System.Windows.Forms;

            namespace Test;

            partial class Form1 : Form
            {
                private Button {|WFO3002:button1|};

                public Form1()
                {
                    InitializeComponent();
                }
            }
            """;

        const string designerSource =
            """
            using System.Windows.Forms;

            namespace Test;

            partial class Form1
            {
                private void InitializeComponent()
                {
                    button1 = new Button();
                    Controls.Add(button1);
                }
            }
            """;

        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90Windows,
            new AnalyzerTestSource("Form1.cs", mainSource),
            new AnalyzerTestSource("Form1.Designer.cs", designerSource));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<DesignerFileStructureAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task InitializeComponent_LocalAndMethodReferences_DoNotReportFieldDiagnostic()
    {
        const string designerSource =
            """
            using System.Windows.Forms;

            namespace Test;

            partial class Form1
            {
                private void InitializeComponent()
                {
                    Button button1 = CreateButton();
                    Controls.Add(button1);
                }

                private Button {|WFO3001:CreateButton|}()
                {
                    return new Button();
                }
            }
            """;

        AnalyzerTestCase testCase = CreateTestCase(designerSource);

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<DesignerFileStructureAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task DesignerFile_MultipleTypes_AnalyzesMatchingControlOnly()
    {
        const string mainSource =
            """
            using System.Windows.Forms;

            namespace Test;

            partial class Form1<T> : Form
            {
                public Form1()
                {
                    InitializeComponent();
                }

                public partial class Nested : UserControl
                {
                }
            }

            partial class Model
            {
            }
            """;

        const string designerSource =
            """
            namespace Test;

            partial class Form1<T>
            {
                private void InitializeComponent()
                {
                    {|WFO3000:if|} (DesignMode) { }
                }

                public partial class Nested
                {
                    private void InitializeComponent()
                    {
                    }

                    public int Value { get; set; }
                }
            }

            partial class Model
            {
                private void InitializeComponent()
                {
                    if (true) { }
                }

                public int Value { get; set; }
            }
            """;

        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90Windows,
            new AnalyzerTestSource("Form1.cs", mainSource),
            new AnalyzerTestSource("Form1.Designer.cs", designerSource));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task DesignerFile_MalformedDispose_ReportsUnexpectedMember()
    {
        const string designerSource =
            """
            namespace Test;

            partial class Form1
            {
                private void InitializeComponent()
                {
                }

                private void {|WFO3001:Dispose|}(int disposing)
                {
                }
            }
            """;

        AnalyzerTestCase testCase = CreateTestCase(designerSource);

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<DesignerFileStructureAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task DesignerFile_MalformedInitializeComponent_IsNotDesignerPair()
    {
        const string designerSource =
            """
            namespace Test;

            partial class Form1
            {
                private int InitializeComponent()
                {
                    if (DesignMode) { }
                    return 0;
                }

                public int Value { get; set; }
            }
            """;

        AnalyzerTestCase testCase = CreateTestCase(designerSource);

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<DesignerFileStructureAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task InitializeComponent_DiagnosticSuppressedByAnalyzerConfig()
    {
        const string designerSource =
            """
            namespace Test;

            partial class Form1
            {
                private void InitializeComponent()
                {
                    if (DesignMode) { }
                }
            }
            """;

        AnalyzerTestCase testCase = CreateTestCase(designerSource);
        testCase.AnalyzerConfigFiles.Add(
            ("/.globalconfig",
            """
            is_global = true

            dotnet_diagnostic.WFO3000.severity = none
            """));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task UnrelatedDesignerNamedFile_NoDiagnostic()
    {
        const string mainSource =
            """
            namespace Test;

            partial class Model
            {
            }
            """;

        const string designerSource =
            """
            namespace Test;

            partial class Model
            {
                private void InitializeComponent()
                {
                    if (true)
                    {
                    }
                }

                public int Value { get; set; }
            }
            """;

        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90Windows,
            new AnalyzerTestSource("Model.cs", mainSource),
            new AnalyzerTestSource("Model.Designer.cs", designerSource));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<DesignerFileStructureAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    // Scenario: Guardrail diagnostics are emitted only for a matching designer file, regardless of suffix casing.
    [Theory]
    [InlineData("Form1.Designer.cs", true)]
    [InlineData("Form1.dEsIgNeR.cS", true)]
    [InlineData("Form1.generated.cs", false)]
    [InlineData("Form1.Designer.generated.cs", false)]
    public async Task DesignerPair_FileNameControlsDiagnostic(string path, bool expected)
    {
        string token = expected ? "{|#0:if|}" : "if";
        string designerSource =
            $$"""
            namespace Test;
            partial class Form1
            {
                private void InitializeComponent()
                {
                    {{token}} (DesignMode) { }
                }
            }
            """;

        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90Windows,
            new AnalyzerTestSource("Form1.cs", MainSource),
            new AnalyzerTestSource(path, designerSource));

        if (expected)
        {
            testCase.ExpectedDiagnostics.Add(
                new DiagnosticResult("WFO3000", DiagnosticSeverity.Error)
                    .WithLocation(0)
                    .WithArguments("if statement"));
        }

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    // Scenario: Analyzer configuration changes the severity of a diagnostic for a valid designer pair.
    [Theory]
    [InlineData("warning", DiagnosticSeverity.Warning)]
    [InlineData("error", DiagnosticSeverity.Error)]
    public async Task DesignerPair_DiagnosticSeverityFollowsConfiguration(string severity, DiagnosticSeverity expected)
    {
        AnalyzerTestCase testCase = CreateTestCase(
            """
            namespace Test;
            partial class Form1
            {
                private void InitializeComponent() { {|#0:if|} (DesignMode) { } }
            }
            """);
        testCase.AnalyzerConfigFiles.Add(
            ("/.globalconfig", $"is_global = true\ndotnet_diagnostic.WFO3000.severity = {severity}\n"));
        testCase.ExpectedDiagnostics.Add(
            new DiagnosticResult("WFO3000", expected).WithLocation(0).WithArguments("if statement"));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    // Scenario: Shipped form and control-library templates compile and pass guardrails with their older and current language options.
    [Theory]
    [InlineData("WinFormsApplication-CSharp", "Form1", false)]
    [InlineData("WinFormsApplication-CSharp", "Form1", true)]
    [InlineData("WinFormsControlLibrary-CSharp", "UserControl1", false)]
    [InlineData("WinFormsControlLibrary-CSharp", "UserControl1", true)]
    public async Task ProjectTemplate_DesignerPairHasNoDiagnostics(
        string template, string typeName, bool modernLanguage)
    {
        string folder = Path.Combine(
            CurrentReferences.RepoRootPath!, "pkg", "Microsoft.Dotnet.WinForms.ProjectTemplates", "content", template, "net6.0");
        string mainName = $"{typeName}.cs";
        string designerName = $"{typeName}.Designer.cs";
        string designerSource = File.ReadAllText(Path.Combine(folder, designerName));
        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90Windows,
            new AnalyzerTestSource(mainName, File.ReadAllText(Path.Combine(folder, mainName))),
            new AnalyzerTestSource(designerName, designerSource));

        if (modernLanguage)
        {
            testCase.Sources.Add(new AnalyzerTestSource(
                "GlobalUsings.cs",
                "global using global::System.Drawing; global using global::System.Windows.Forms;"));
        }

        string[] symbols = modernLanguage
            ? ["csharpFeature_FileScopedNamespaces", "csharpFeature_ImplicitUsings"]
            : [];
        LanguageVersion languageVersion = modernLanguage ? LanguageVersion.CSharp10 : LanguageVersion.CSharp9;
        Func<Solution, ProjectId, Solution> configureParseOptions =
            (solution, projectId) => solution.WithProjectParseOptions(
                projectId,
                ((CSharpParseOptions)solution.GetProject(projectId)!.ParseOptions!)
                    .WithLanguageVersion(languageVersion)
                    .WithPreprocessorSymbols(symbols));

        var initializerTest = AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase);
        initializerTest.SolutionTransforms.Add(configureParseOptions);
        await initializerTest.RunAsync(TestContext.Current.CancellationToken);

        var structureTest = AnalyzerTestFactory.CreateCSharpAnalyzerTest<DesignerFileStructureAnalyzer>(testCase);
        structureTest.SolutionTransforms.Add(configureParseOptions);
        await structureTest.RunAsync(TestContext.Current.CancellationToken);

        const string initialization = "components = new System.ComponentModel.Container();";
        int insertionIndex = modernLanguage
            ? designerSource.IndexOf(initialization, StringComparison.Ordinal)
            : designerSource.LastIndexOf(initialization, StringComparison.Ordinal);
        Assert.True(insertionIndex >= 0);
        testCase.Sources[1] = new AnalyzerTestSource(
            designerName, designerSource.Insert(insertionIndex, "{|#0:if|} (DesignMode) { }\n        "));
        testCase.ExpectedDiagnostics.Add(
            new DiagnosticResult("WFO3000", DiagnosticSeverity.Error).WithLocation(0).WithArguments("if statement"));
        var sentinelTest = AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase);
        sentinelTest.SolutionTransforms.Add(configureParseOptions);
        await sentinelTest.RunAsync(TestContext.Current.CancellationToken);
    }

    private static AnalyzerTestCase CreateTestCase(string designerSource)
        => new(
            ReferenceAssemblies.Net.Net90Windows,
            new AnalyzerTestSource("Form1.cs", MainSource),
            new AnalyzerTestSource("Form1.Designer.cs", designerSource));

    [Fact]
    public async Task InitializeComponent_ExpressionBody_ReportsDiagnostics()
    {
        AnalyzerTestCase testCase = CreateTestCase(
            """
            namespace Test;
            partial class Form1
            {
                private void InitializeComponent() {|WFO3000:=>|} Tag = Tag {|WFO3007:??|} new object();
            }
            """);

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task InitializeComponent_NonDesignerOwnedFields_NoDiagnostic()
    {
        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90Windows,
            new AnalyzerTestSource("Form1.cs",
                """
                using System.Windows.Forms;
                namespace Test;
                class BaseForm : Form { protected Button inherited; }
                class External { public static Button Value; }
                partial class Form1 : BaseForm
                {
                    private readonly int customValue = 42;
                    private Button runtimeButton = new Button();
                }
                """),
            new AnalyzerTestSource("Form1.Designer.cs",
                """
                using System.Windows.Forms;
                namespace Test;
                partial class Form1
                {
                    private void InitializeComponent()
                    {
                        inherited = new Button();
                        External.Value = new Button();
                        TabIndex = customValue;
                        Controls.Add(runtimeButton);
                    }
                }
                """));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<DesignerFileStructureAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("System.ComponentModel.Component", true)]
    [InlineData("ActualComponent", true)]
    [InlineData("DerivedComponent", true)]
    [InlineData("System.Windows.Forms.UserControl", true)]
    [InlineData("Other.Component", false)]
    [InlineData("Other.Control", false)]
    public async Task DesignerType_UsesFrameworkIdentity(string baseType, bool expected)
    {
        string condition = expected ? "{|WFO3000:if|}" : "if";
        AnalyzerTestCase testCase = new(
            ReferenceAssemblies.Net.Net90Windows,
            new AnalyzerTestSource("Form1.cs",
                $$"""
                using ActualComponent = System.ComponentModel.Component;
                class DerivedComponent : ActualComponent { }
                namespace Other { class Component { } class Control { } }
                namespace Test { partial class Form1 : {{baseType}} { } }
                """),
            new AnalyzerTestSource("Form1.Designer.cs",
                $$"""
                namespace Test
                {
                    partial class Form1
                    {
                        private void InitializeComponent()
                        {
                            {{condition}} (true) { }
                        }
                    }
                }
                """));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task InitializeComponent_MethodNamedNameof_NoDiagnostic()
    {
        AnalyzerTestCase testCase = CreateTestCase(
            """
            namespace Test;
            partial class Form1
            {
                private void InitializeComponent() { Text = nameof(1); }
            }
            """);
        testCase.Sources.Add(new AnalyzerTestSource("Methods.cs",
            """
            namespace Test;
            partial class Form1 { private string nameof(int value) => value.ToString(); }
            """));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task InitializeComponent_AsyncAwait_ReportsDiagnostic()
    {
        AnalyzerTestCase testCase = CreateTestCase(
            """
            namespace Test;
            partial class Form1
            {
                private async void InitializeComponent()
                {
                    {|WFO3000:await|} System.Threading.Tasks.Task.CompletedTask;
                }
            }
            """);

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<InitializeComponentAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task DesignerFile_NestedCollectionExpression_ReportsOnce()
    {
        AnalyzerTestCase testCase = CreateTestCase(
            """
            namespace Test;
            partial class Form1
            {
                private void InitializeComponent() { }
                partial class {|WFO3001:Nested|}
                {
                    private void InitializeComponent() { int[] values = {|WFO3004:[|}1, 2]; }
                }
            }
            """);
        testCase.Sources.Add(new AnalyzerTestSource("Nested.cs",
            """
            namespace Test;
            partial class Form1
            {
                partial class Nested : System.Windows.Forms.Form { }
            }
            """));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<DesignerFileStructureAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task DesignerMembers_EventAndDelegateForms_ReportEventOrDelegateDiagnostic()
    {
        // Every event and delegate form declared directly in the guarded Designer partial is reported once
        // as WFO3003 at its name with the matching kind, while other unexpected members stay WFO3001 and
        // declarations nested in an unguarded type or outside the class are not reported.
        const string mainSource =
            """
            using System;
            using System.Windows.Forms;

            namespace Test;

            interface INotifier
            {
                event EventHandler Notified;
            }

            partial class Form1 : Form, INotifier
            {
                public Form1()
                {
                    InitializeComponent();
                }
            }
            """;

        const string designerSource =
            """
            using System;

            namespace Test;

            delegate void NamespaceCallback();

            partial class Form1
            {
                private void InitializeComponent()
                {
                }

                public event EventHandler? {|#0:First|}, {|#1:Second|};
                public static event EventHandler? {|#2:SharedChanged|};

                public event EventHandler {|#3:Custom|}
                {
                    add { }
                    remove { }
                }

                event EventHandler INotifier.{|#4:Notified|}
                {
                    add { }
                    remove { }
                }

                public delegate T {|#5:Factory|}<T>(int value);
                public int {|#6:Value|} { get; set; }

                private class {|#7:Nested|}
                {
                    public event EventHandler? NestedChanged;
                    public delegate void NestedCallback();
                }
            }
            """;

        AnalyzerTestCase testCase = new(
            s_windowsDesktopReferences,
            new AnalyzerTestSource("Form1.cs", mainSource),
            new AnalyzerTestSource("Form1.Designer.cs", designerSource));
        testCase.ExpectedDiagnostics.AddRange(
        [
            EventOrDelegate(0, "Event", "First"),
            EventOrDelegate(1, "Event", "Second"),
            EventOrDelegate(2, "Event", "SharedChanged"),
            EventOrDelegate(3, "Event", "Custom"),
            EventOrDelegate(4, "Event", "Notified"),
            EventOrDelegate(5, "Delegate", "Factory"),
            new DiagnosticResult("WFO3001", DiagnosticSeverity.Error).WithLocation(6).WithArguments("Value"),
            new DiagnosticResult("WFO3001", DiagnosticSeverity.Error).WithLocation(7).WithArguments("Nested")
        ]);

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<DesignerFileStructureAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task UserCode_EventAndDelegateDeclarations_NoDiagnostic()
    {
        // Events and delegates declared in user-code partials of a guarded Designer type are legal; only the
        // declaration placed in the Designer partial is reported.
        const string mainSource =
            """
            using System;
            using System.Windows.Forms;

            namespace Test;

            partial class Form1 : Form
            {
                public Form1()
                {
                    InitializeComponent();
                }

                public event EventHandler? Changed, Moved;
                public static event EventHandler? SharedChanged;

                public event EventHandler Custom
                {
                    add { }
                    remove { }
                }

                public delegate T Factory<T>(int value);
            }
            """;

        const string eventsSource =
            """
            using System;

            namespace Test;

            partial class Form1
            {
                public event EventHandler? Closed;
                public delegate void Callback();
            }
            """;

        const string designerSource =
            """
            using System;

            namespace Test;

            partial class Form1
            {
                private void InitializeComponent()
                {
                }

                public event EventHandler? {|#0:DesignerChanged|};
            }
            """;

        AnalyzerTestCase testCase = new(
            s_windowsDesktopReferences,
            new AnalyzerTestSource("Form1.cs", mainSource),
            new AnalyzerTestSource("Form1.Events.cs", eventsSource),
            new AnalyzerTestSource("Form1.Designer.cs", designerSource));
        testCase.ExpectedDiagnostics.Add(EventOrDelegate(0, "Event", "DesignerChanged"));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<DesignerFileStructureAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("Form1.cs", "Form1.designer.cs", " : System.Windows.Forms.Form", "void InitializeComponent()", true)]
    [InlineData("Form1.cs", "Form1.g.cs", " : System.Windows.Forms.Form", "void InitializeComponent()", false)]
    [InlineData("Form1.cs", "Form1.Designer.cs", "", "void InitializeComponent()", false)]
    [InlineData("Form1.cs", "Form1.Designer.cs", " : System.Windows.Forms.Form", "void InitializeComponent(int value)", false)]
    [InlineData("Form1.cs", "Form1.Designer.cs", " : System.Windows.Forms.Form", "static void InitializeComponent()", false)]
    [InlineData("Form1.cs", "Form1.Designer.cs", " : System.Windows.Forms.Form", "void InitializeComponent<T>()", false)]
    [InlineData(null, "Form1.Designer.cs", " : System.Windows.Forms.Form", "void InitializeComponent()", false)]
    public async Task EventAndDelegate_DesignerPairGuards_ReportOnlyForGuardedType(
        string? userPath,
        string designerPath,
        string baseClause,
        string initializeComponent,
        bool expected)
    {
        // Event and delegate declarations are reported only when the file name (case-insensitively), the
        // component base type, a separate user partial and a valid InitializeComponent identify a Designer pair.
        string designerBaseClause = userPath is null ? baseClause : "";
        string eventName = expected ? "{|#0:Changed|}" : "Changed";
        string delegateName = expected ? "{|#1:Callback|}" : "Callback";

        AnalyzerTestCase testCase = new(
            s_windowsDesktopReferences,
            new AnalyzerTestSource(designerPath,
                $$"""
                namespace Test;

                partial class Form1{{designerBaseClause}}
                {
                    private {{initializeComponent}}
                    {
                    }

                    public event System.EventHandler? {{eventName}};
                    public delegate void {{delegateName}}();
                }
                """));

        if (userPath is not null)
        {
            testCase.Sources.Add(new AnalyzerTestSource(userPath,
                $$"""
                namespace Test;

                partial class Form1{{baseClause}}
                {
                }
                """));
        }

        if (expected)
        {
            testCase.ExpectedDiagnostics.AddRange(
            [
                EventOrDelegate(0, "Event", "Changed"),
                EventOrDelegate(1, "Delegate", "Callback")
            ]);
        }

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<DesignerFileStructureAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task EventAndDelegate_InitializeComponentOnlyInUserCode_NoDiagnostic()
    {
        // A Designer-named partial is not guarded when the only valid InitializeComponent is declared in
        // user code, so its event and delegate declarations are not reported.
        AnalyzerTestCase testCase = new(
            s_windowsDesktopReferences,
            new AnalyzerTestSource("Form1.cs",
                """
                namespace Test;

                partial class Form1 : System.Windows.Forms.Form
                {
                    private void InitializeComponent()
                    {
                    }
                }
                """),
            new AnalyzerTestSource("Form1.Designer.cs",
                """
                namespace Test;

                partial class Form1
                {
                    public event System.EventHandler? Changed;
                    public delegate void Callback();
                }
                """));

        await AnalyzerTestFactory.CreateCSharpAnalyzerTest<DesignerFileStructureAnalyzer>(testCase)
            .RunAsync(TestContext.Current.CancellationToken);
    }

    private static DiagnosticResult EventOrDelegate(int location, string kind, string name)
        => new DiagnosticResult("WFO3003", DiagnosticSeverity.Error)
            .WithLocation(location)
            .WithArguments(kind, name);
}
