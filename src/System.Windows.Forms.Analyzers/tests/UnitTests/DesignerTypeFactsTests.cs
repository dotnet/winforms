// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.VisualBasic;
using Xunit;

namespace System.Windows.Forms.Analyzers.Tests;

/// <summary>
///  Tests language-neutral WinForms Designer type detection.
/// </summary>
public class DesignerTypeFactsTests
{
    private const string CSharpMain =
        """
        namespace System.Windows.Forms
        {
            public class Control { }
        }

        namespace Test
        {
            partial class TestControl : System.Windows.Forms.Control
            {
            }
        }
        """;

    private const string CSharpDesigner =
        """
        namespace Test;

        partial class TestControl
        {
            private void InitializeComponent()
            {
            }
        }
        """;

    private const string VisualBasicMain =
        """
        Namespace System.Windows.Forms
            Public Class Control
            End Class
        End Namespace

        Namespace Test
            Partial Class TestControl
                Inherits System.Windows.Forms.Control
            End Class
        End Namespace
        """;

    private const string VisualBasicDesigner =
        """
        Namespace Test
            Partial Class TestControl
                Private Sub InitializeComponent()
                End Sub
            End Class
        End Namespace
        """;

    [Fact]
    public void IsDesignerType_CSharpDesignerPair_ReturnsTrue()
    {
        CSharpCompilation compilation = CSharpCompilation.Create(
            assemblyName: "DesignerFacts",
            syntaxTrees:
            [
                CSharpSyntaxTree.ParseText(
                    CSharpMain,
                    path: "TestControl.cs",
                    cancellationToken: TestContext.Current.CancellationToken),
                CSharpSyntaxTree.ParseText(
                    CSharpDesigner,
                    path: "TestControl.Designer.cs",
                    cancellationToken: TestContext.Current.CancellationToken)
            ],
            references: [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)]);

        INamedTypeSymbol type = compilation.GetTypeByMetadataName("Test.TestControl")!;

        DesignerTypeFacts facts = new(compilation);
        Assert.True(facts.IsDesignerType(type));
        Assert.True(facts.IsDesignerDeclaration(type, compilation.SyntaxTrees.Last()));
    }

    [Fact]
    public void IsDesignerType_VisualBasicDesignerPair_ReturnsTrue()
    {
        VisualBasicCompilation compilation = VisualBasicCompilation.Create(
            assemblyName: "DesignerFacts",
            syntaxTrees:
            [
                VisualBasicSyntaxTree.ParseText(
                    VisualBasicMain,
                    path: "TestControl.vb",
                    cancellationToken: TestContext.Current.CancellationToken),
                VisualBasicSyntaxTree.ParseText(
                    VisualBasicDesigner,
                    path: "TestControl.Designer.vb",
                    cancellationToken: TestContext.Current.CancellationToken)
            ],
            references: [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)]);

        INamedTypeSymbol type = compilation.GetTypeByMetadataName("Test.TestControl")!;

        DesignerTypeFacts facts = new(compilation);
        Assert.True(facts.IsDesignerType(type));
        Assert.True(facts.IsDesignerDeclaration(type, compilation.SyntaxTrees.Last()));
    }

    [Theory]
    [InlineData("TestControl.g.cs")]
    [InlineData("TestControl.Designer.generated.cs")]
    [InlineData("TestControl.cs")]
    public void IsDesignerFile_NonDesignerPath_ReturnsFalse(string path)
    {
        SyntaxTree syntaxTree = CSharpSyntaxTree.ParseText(
            CSharpDesigner,
            path: path,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(DesignerTypeFacts.IsDesignerFile(syntaxTree));
    }

    [Fact]
    public void IsDesignerType_UnrelatedType_ReturnsFalse()
    {
        CSharpCompilation compilation = CSharpCompilation.Create(
            assemblyName: "DesignerFacts",
            syntaxTrees:
            [
                CSharpSyntaxTree.ParseText(
                    "partial class TestControl { }",
                    path: "TestControl.cs",
                    cancellationToken: TestContext.Current.CancellationToken),
                CSharpSyntaxTree.ParseText(
                    "partial class TestControl { private void InitializeComponent() { } }",
                    path: "TestControl.Designer.cs",
                    cancellationToken: TestContext.Current.CancellationToken)
            ],
            references: [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)]);

        INamedTypeSymbol type = compilation.GetTypeByMetadataName("TestControl")!;

        Assert.False(new DesignerTypeFacts(compilation).IsDesignerType(type));
    }

    // Scenario: C# designer guardrails require a correctly named designer part and an instance initializer in that part.
    [Theory]
    [InlineData("TestControl.cs", "TestControl.dEsIgNeR.cS", "", "private void InitializeComponent() { }", true)]
    [InlineData("TestControl.cs", "TestControl.generated.cs", "", "private void InitializeComponent() { }", false)]
    [InlineData("TestControl.Designer.cs", "Other.Designer.cs", "", "private void InitializeComponent() { }", false)]
    [InlineData("TestControl.cs", "TestControl.Designer.cs", "private void InitializeComponent() { }", "", false)]
    [InlineData("TestControl.cs", "TestControl.Designer.cs", "", "private static void InitializeComponent() { }", false)]
    [InlineData("TestControl.cs", "TestControl.Designer.cs", "", "private void InitializeComponent<T>() { }", false)]
    [InlineData("TestControl.cs", "TestControl.Designer.cs", "", "private void InitializeComponent(int value) { }", false)]
    [InlineData("TestControl.cs", "TestControl.Designer.cs", "", "private int InitializeComponent() => 0;", false)]
    [InlineData("TestControl.cs", "TestControl.Designer.cs", "", "private void initializecomponent() { }", false)]
    public void IsDesignerType_CSharpRequiresDesignerPair(
        string mainPath,
        string designerPath,
        string mainMethod,
        string designerMethod,
        bool expected)
    {
        string mainSource =
            $$"""
            namespace System.Windows.Forms { public class Control { } }
            namespace Test { partial class TestControl : System.Windows.Forms.Control { {{mainMethod}} } }
            """;
        string designerSource = $$"""namespace Test { partial class TestControl { {{designerMethod}} } }""";

        SyntaxTree mainTree = CSharpSyntaxTree.ParseText(
            mainSource, path: mainPath, cancellationToken: TestContext.Current.CancellationToken);
        SyntaxTree designerTree = CSharpSyntaxTree.ParseText(
            designerSource, path: designerPath, cancellationToken: TestContext.Current.CancellationToken);
        CSharpCompilation compilation = CSharpCompilation.Create(
            "DesignerFacts",
            [mainTree, designerTree],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)]);

        INamedTypeSymbol type = compilation.GetTypeByMetadataName("Test.TestControl")!;
        DesignerTypeFacts facts = new(compilation);
        Assert.Equal(expected, facts.IsDesignerType(type));
        Assert.Equal(expected, facts.IsDesignerDeclaration(type, designerTree));
        Assert.False(facts.IsDesignerDeclaration(type, mainTree));
    }

    // Scenario: VB designer guardrails recognize case-insensitive names but reject invalid or misplaced initializers.
    [Theory]
    [InlineData("TestControl.vb", "TestControl.dEsIgNeR.vB", "", "Private Sub initializecomponent()\nEnd Sub", true)]
    [InlineData("TestControl.vb", "TestControl.generated.vb", "", "Private Sub InitializeComponent()\nEnd Sub", false)]
    [InlineData("TestControl.Designer.vb", "Other.Designer.vb", "", "Private Sub InitializeComponent()\nEnd Sub", false)]
    [InlineData("TestControl.vb", "TestControl.Designer.vb", "Private Sub InitializeComponent()\nEnd Sub", "", false)]
    [InlineData("TestControl.vb", "TestControl.Designer.vb", "", "Private Shared Sub InitializeComponent()\nEnd Sub", false)]
    [InlineData("TestControl.vb", "TestControl.Designer.vb", "", "Private Sub InitializeComponent(Of T)()\nEnd Sub", false)]
    [InlineData("TestControl.vb", "TestControl.Designer.vb", "", "Private Sub InitializeComponent(value As Integer)\nEnd Sub", false)]
    [InlineData("TestControl.vb", "TestControl.Designer.vb", "", "Private Function InitializeComponent() As Integer\nReturn 0\nEnd Function", false)]
    public void IsDesignerType_VisualBasicRequiresDesignerPair(
        string mainPath,
        string designerPath,
        string mainMethod,
        string designerMethod,
        bool expected)
    {
        string mainSource =
            $$"""
            Namespace System.Windows.Forms
                Public Class Control
                End Class
            End Namespace
            Namespace Test
                Partial Class TestControl
                    Inherits System.Windows.Forms.Control
                    {{mainMethod}}
                End Class
            End Namespace
            """;
        string designerSource =
            $$"""
            Namespace Test
                Partial Class TestControl
                    {{designerMethod}}
                End Class
            End Namespace
            """;

        SyntaxTree mainTree = VisualBasicSyntaxTree.ParseText(
            mainSource, path: mainPath, cancellationToken: TestContext.Current.CancellationToken);
        SyntaxTree designerTree = VisualBasicSyntaxTree.ParseText(
            designerSource, path: designerPath, cancellationToken: TestContext.Current.CancellationToken);
        VisualBasicCompilation compilation = VisualBasicCompilation.Create(
            "DesignerFacts",
            [mainTree, designerTree],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)]);

        INamedTypeSymbol type = compilation.GetTypeByMetadataName("Test.TestControl")!;
        DesignerTypeFacts facts = new(compilation);
        Assert.Equal(expected, facts.IsDesignerType(type));
        Assert.Equal(expected, facts.IsDesignerDeclaration(type, designerTree));
        Assert.False(facts.IsDesignerDeclaration(type, mainTree));
    }

    // Scenario: A component with only a designer declaration is not treated as a paired designer type.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IsDesignerType_SingleDesignerDeclaration_ReturnsFalse(bool visualBasic)
    {
        string source = visualBasic
            ? """
              Namespace System.Windows.Forms
                  Public Class Control
                  End Class
              End Namespace
              Partial Class TestControl
                  Inherits System.Windows.Forms.Control
                  Private Sub InitializeComponent()
                  End Sub
              End Class
              """
            : """
              namespace System.Windows.Forms { public class Control { } }
              partial class TestControl : System.Windows.Forms.Control
              {
                  private void InitializeComponent() { }
              }
              """;

        SyntaxTree tree = visualBasic
            ? VisualBasicSyntaxTree.ParseText(
                source, path: "TestControl.Designer.vb", cancellationToken: TestContext.Current.CancellationToken)
            : CSharpSyntaxTree.ParseText(
                source, path: "TestControl.Designer.cs", cancellationToken: TestContext.Current.CancellationToken);
        MetadataReference reference = MetadataReference.CreateFromFile(typeof(object).Assembly.Location);
        Compilation compilation = visualBasic
            ? VisualBasicCompilation.Create("DesignerFacts", [tree], [reference])
            : CSharpCompilation.Create("DesignerFacts", [tree], [reference]);

        INamedTypeSymbol type = compilation.GetTypeByMetadataName("TestControl")!;
        DesignerTypeFacts facts = new(compilation);
        Assert.False(facts.IsDesignerType(type));
        Assert.False(facts.IsDesignerDeclaration(type, tree));
    }
}
