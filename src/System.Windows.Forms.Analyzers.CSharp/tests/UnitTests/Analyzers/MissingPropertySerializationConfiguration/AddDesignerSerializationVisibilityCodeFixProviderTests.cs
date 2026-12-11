// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Windows.Forms.CSharp.Analyzers.MissingPropertySerializationConfiguration;
using System.Windows.Forms.CSharp.CodeFixes.AddDesignerSerializationVisibility;
using Microsoft.CodeAnalysis.Testing;

namespace System.Windows.Forms.Analyzers.Tests;

[ForceGC]
[SkipOnArchitecture(TestArchitectures.X86, "Analyzer tests hit OutOfMemoryException on x86 due to memory-mapped NuGet package extraction")]
public sealed class AddDesignerSerializationVisibilityCodeFixProviderTests
{
    private static readonly ReferenceAssemblies s_referenceAssemblies = ReferenceAssemblies.Net.Net90.AddPackages(
        [new PackageIdentity("Microsoft.WindowsDesktop.App.Ref", "9.0.0")]);

    private static async Task VerifyCodeFixAsync(
        AnalyzerTestSource[] sources,
        AnalyzerTestSource[] fixedSources,
        int numberOfFixAllInDocumentIterations = 1)
    {
        AnalyzerTestCase testCase = new(s_referenceAssemblies, sources)
        {
            NumberOfFixAllIterations = 1
        };

        testCase.FixedSources.AddRange(fixedSources);

        var test = AnalyzerTestFactory.CreateCSharpCodeFixTest
            <MissingPropertySerializationConfigurationAnalyzer,
             AddDesignerSerializationVisibilityCodeFixProvider>(testCase);

        // Fail on compiler warnings too, so a duplicated using directive is caught.
        test.CompilerDiagnostics = CompilerDiagnostics.Warnings;
        test.NumberOfFixAllInDocumentIterations = numberOfFixAllInDocumentIterations;

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    private static Task VerifyCodeFixAsync(string source, string fixedSource)
        => VerifyCodeFixAsync(
            [new AnalyzerTestSource("Test0.cs", source)],
            [new AnalyzerTestSource("Test0.cs", fixedSource)]);

    [Fact]
    public async Task CodeFix_FileWithoutUsings_AddsUsingDirectiveAndHiddenAttribute()
    {
        // Scenario: the fix is applied in a file without any using directives. It must add
        // 'using System.ComponentModel;' so the short attribute name compiles, and separate it
        // from the namespace declaration with a blank line.
        const string source = """
            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                public int [|Value|] { get; set; }
            }
            """;

        const string fixedSource = """
            using System.ComponentModel;

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                public int Value { get; set; }
            }
            """;

        await VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task CodeFix_FileHeaderWithoutUsings_KeepsFileHeaderFirst()
    {
        // Scenario: a file that starts with a license header comment and has no using directives.
        // The added using directive must not be placed above the file header.
        const string source = """
            // File header comment.

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                public int [|Value|] { get; set; }
            }
            """;

        const string fixedSource = """
            // File header comment.

            using System.ComponentModel;

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                public int Value { get; set; }
            }
            """;

        await VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task CodeFix_CommentDirectlyAboveFirstDeclaration_StaysWithDeclaration()
    {
        // Scenario: a file without using directives starts with a comment that describes the first
        // declaration (no blank line in between). The comment is not a file header, so the new using
        // directive goes above it and the comment stays attached to the declaration.
        const string source = """
            // Describes the namespace below.
            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                public int [|Value|] { get; set; }
            }
            """;

        const string fixedSource = """
            using System.ComponentModel;

            // Describes the namespace below.
            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                public int Value { get; set; }
            }
            """;

        await VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task CodeFix_DefineDirectiveWithoutUsings_KeepsDirectiveFirst()
    {
        // Scenario: a file starts with #define and #undef directives and has no using directives.
        // C# requires these directives before the first token, so the using directive must follow them.
        const string source = """
            #define FEATURE
            #undef OTHER

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                public int [|Value|] { get; set; }
            }
            """;

        const string fixedSource = """
            #define FEATURE
            #undef OTHER

            using System.ComponentModel;

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                public int Value { get; set; }
            }
            """;

        await VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task CodeFix_DefineInsideConditionalBlock_KeepsQualifiedNamesWithoutUsing()
    {
        // Scenario: the file starts with a conditional block that contains a #define and has no using
        // directives. A using directive inside the block would be conditional, and one after it would
        // follow the #define in the other configuration. The fix adds no using and keeps the names qualified.
        const string source = """
            #if !LEGACY
            #define FEATURE
            #endif

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                public int [|Value|] { get; set; }
            }
            """;

        const string fixedSource = """
            #if !LEGACY
            #define FEATURE
            #endif

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                [global::System.ComponentModel.DesignerSerializationVisibility(global::System.ComponentModel.DesignerSerializationVisibility.Hidden)]
                public int Value { get; set; }
            }
            """;

        await VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task CodeFixAll_DefineInsideOpenConditionalBlock_KeepsQualifiedNamesWithoutUsing()
    {
        // Scenario: a #define sits in a nested conditional block whose outer block is still open at the first
        // declaration, and another control follows that outer block. No using directive position is valid
        // for both controls in every configuration, so the fix adds no using and keeps the names qualified.
        const string source = """
            #if !LEGACY
            #if !OTHER
            #define FEATURE
            #endif

            namespace Sample
            {
                internal class MyControl : System.Windows.Forms.Control
                {
                    public int [|Value|] { get; set; }
                }
            }
            #endif

            namespace Sample.Other
            {
                internal class OtherControl : System.Windows.Forms.Control
                {
                    public int [|Count|] { get; set; }
                }
            }
            """;

        const string fixedSource = """
            #if !LEGACY
            #if !OTHER
            #define FEATURE
            #endif

            namespace Sample
            {
                internal class MyControl : System.Windows.Forms.Control
                {
                    [global::System.ComponentModel.DesignerSerializationVisibility(global::System.ComponentModel.DesignerSerializationVisibility.Hidden)]
                    public int Value { get; set; }
                }
            }
            #endif

            namespace Sample.Other
            {
                internal class OtherControl : System.Windows.Forms.Control
                {
                    [global::System.ComponentModel.DesignerSerializationVisibility(global::System.ComponentModel.DesignerSerializationVisibility.Hidden)]
                    public int Count { get; set; }
                }
            }
            """;

        await VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task CodeFix_OtherUsingsPresent_AppendsSystemComponentModelUsing()
    {
        // Scenario: the file already has unrelated using directives. The fix appends
        // 'using System.ComponentModel;' after them without disturbing the existing ones.
        const string source = """
            using System.Drawing;
            using System.Windows.Forms;

            namespace Sample;

            internal class MyControl : Control
            {
                public Color [|Accent|] { get; set; }
            }
            """;

        const string fixedSource = """
            using System.Drawing;
            using System.Windows.Forms;
            using System.ComponentModel;

            namespace Sample;

            internal class MyControl : Control
            {
                [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                public Color Accent { get; set; }
            }
            """;

        await VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task CodeFix_ConditionalUnrelatedUsing_KeepsQualifiedNamesWithoutUsing()
    {
        // Scenario: an unrelated using directive is inside an #if block. A new using directive next to it
        // would be conditional too, and names shortened by it would not compile in the other configuration,
        // so the fix adds no using directive and keeps the names qualified.
        const string source = """
            using System.Windows.Forms;
            #if !LEGACY
            using System.Drawing;
            #endif

            namespace Sample;

            internal class MyControl : Control
            {
                public int [|Value|] { get; set; }
            }
            """;

        const string fixedSource = """
            using System.Windows.Forms;
            #if !LEGACY
            using System.Drawing;
            #endif

            namespace Sample;

            internal class MyControl : Control
            {
                [global::System.ComponentModel.DesignerSerializationVisibility(global::System.ComponentModel.DesignerSerializationVisibility.Hidden)]
                public int Value { get; set; }
            }
            """;

        await VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task CodeFix_ConditionalSystemComponentModelUsing_KeepsQualifiedNames()
    {
        // Scenario: 'using System.ComponentModel;' exists only inside an #if block. Short names would not
        // compile in the other configuration, so the fix keeps the names qualified.
        const string source = """
            using System.Windows.Forms;
            #if !LEGACY
            using System.ComponentModel;
            #endif

            namespace Sample;

            internal class MyControl : Control
            {
                public int [|Value|] { get; set; }
            }
            """;

        const string fixedSource = """
            using System.Windows.Forms;
            #if !LEGACY
            using System.ComponentModel;
            #endif

            namespace Sample;

            internal class MyControl : Control
            {
                [global::System.ComponentModel.DesignerSerializationVisibility(global::System.ComponentModel.DesignerSerializationVisibility.Hidden)]
                public int Value { get; set; }
            }
            """;

        await VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task CodeFix_InactiveConditionalSystemComponentModelUsing_DoesNotAddDuplicate()
    {
        // Scenario: 'using System.ComponentModel;' exists only in an inactive #if branch. A new using
        // directive would duplicate it in the other configuration, so the fix keeps the names qualified.
        const string source = """
            using System.Windows.Forms;
            #if LEGACY
            using System.ComponentModel;
            #endif

            namespace Sample;

            internal class MyControl : Control
            {
                public int [|Value|] { get; set; }
            }
            """;

        const string fixedSource = """
            using System.Windows.Forms;
            #if LEGACY
            using System.ComponentModel;
            #endif

            namespace Sample;

            internal class MyControl : Control
            {
                [global::System.ComponentModel.DesignerSerializationVisibility(global::System.ComponentModel.DesignerSerializationVisibility.Hidden)]
                public int Value { get; set; }
            }
            """;

        await VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task CodeFix_InactiveShadowingNamespace_KeepsGloballyQualifiedNames()
    {
        // Scenario: a namespace Sample.System.ComponentModel exists only in an inactive #if branch. In that
        // configuration it shadows the framework namespace inside Sample, so the qualified names need the
        // global alias even though they would bind correctly in the active configuration.
        const string source = """
            using System.Windows.Forms;

            #if LEGACY
            namespace Sample.System.ComponentModel
            {
                internal class Marker { }
            }
            #endif

            namespace Sample
            {
                internal class MyControl : Control
                {
                    public int [|Value|] { get; set; }
                }
            }
            """;

        const string fixedSource = """
            using System.Windows.Forms;

            #if LEGACY
            namespace Sample.System.ComponentModel
            {
                internal class Marker { }
            }
            #endif

            namespace Sample
            {
                internal class MyControl : Control
                {
                    [global::System.ComponentModel.DesignerSerializationVisibility(global::System.ComponentModel.DesignerSerializationVisibility.Hidden)]
                    public int Value { get; set; }
                }
            }
            """;

        await VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task CodeFix_ConditionalUsingInLaterNamespace_KeepsQualifiedNames()
    {
        // Scenario: the flagged control is in the second namespace of the file, which imports
        // System.ComponentModel only inside an #if block. Short names would not compile in the other
        // configuration, so the fix keeps the names qualified.
        const string source = """
            namespace First
            {
                internal class Other { }
            }

            namespace Sample
            {
                using System.Windows.Forms;
            #if !LEGACY
                using System.ComponentModel;
            #endif

                internal class MyControl : Control
                {
                    public int [|Value|] { get; set; }
                }
            }
            """;

        const string fixedSource = """
            namespace First
            {
                internal class Other { }
            }

            namespace Sample
            {
                using System.Windows.Forms;
            #if !LEGACY
                using System.ComponentModel;
            #endif

                internal class MyControl : Control
                {
                    [global::System.ComponentModel.DesignerSerializationVisibility(global::System.ComponentModel.DesignerSerializationVisibility.Hidden)]
                    public int Value { get; set; }
                }
            }
            """;

        await VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task CodeFix_ConditionalGlobalUsingInOtherFile_KeepsQualifiedNames()
    {
        // Scenario: System.ComponentModel is imported by a global using in another file, but only inside
        // an #if block. Short names would not compile in the other configuration, so the fix keeps them
        // qualified and adds no local using.
        const string globalUsings = """
            #if !LEGACY
            global using System.ComponentModel;
            #endif
            """;

        const string source = """
            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                public int [|Value|] { get; set; }
            }
            """;

        const string fixedSource = """
            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                [global::System.ComponentModel.DesignerSerializationVisibility(global::System.ComponentModel.DesignerSerializationVisibility.Hidden)]
                public int Value { get; set; }
            }
            """;

        await VerifyCodeFixAsync(
            [new AnalyzerTestSource("Test0.cs", source), new AnalyzerTestSource("GlobalUsings.cs", globalUsings)],
            [new AnalyzerTestSource("Test0.cs", fixedSource), new AnalyzerTestSource("GlobalUsings.cs", globalUsings)]);
    }

    [Fact]
    public async Task CodeFix_InactiveGlobalAliasInOtherFile_KeepsGloballyQualifiedNames()
    {
        // Scenario: another file declares a global alias named DesignerSerializationVisibility for an
        // unrelated enum, but only in an inactive #if branch, with a comment and a nested #if between its keywords.
        // In that configuration shortened names would bind to the alias, so the fix keeps the names fully qualified.
        const string globalUsings = """
            #if LEGACY
            global /* legacy alias */
            #if WIDE
            using DesignerSerializationVisibility = System.DayOfWeek;
            #else
            using DesignerSerializationVisibility = System.DateTimeKind;
            #endif
            #endif
            """;

        const string source = """
            using System.ComponentModel;

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                public int [|Value|] { get; set; }
            }
            """;

        const string fixedSource = """
            using System.ComponentModel;

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                [global::System.ComponentModel.DesignerSerializationVisibility(global::System.ComponentModel.DesignerSerializationVisibility.Hidden)]
                public int Value { get; set; }
            }
            """;

        await VerifyCodeFixAsync(
            [new AnalyzerTestSource("Test0.cs", source), new AnalyzerTestSource("GlobalUsings.cs", globalUsings)],
            [new AnalyzerTestSource("Test0.cs", fixedSource), new AnalyzerTestSource("GlobalUsings.cs", globalUsings)]);
    }

    [Fact]
    public async Task CodeFix_InactiveGlobalModifierInOtherFile_KeepsGloballyQualifiedNames()
    {
        // Scenario: another file has an active alias named DesignerSerializationVisibility for an unrelated
        // enum, and only an inactive #if branch makes it global. In that configuration shortened names would
        // bind to the alias, so the fix keeps the names fully qualified.
        const string globalUsings = """
            #if LEGACY
            global
            #endif
            using DesignerSerializationVisibility = System.DayOfWeek;
            """;

        const string source = """
            using System.ComponentModel;

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                public int [|Value|] { get; set; }
            }
            """;

        const string fixedSource = """
            using System.ComponentModel;

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                [global::System.ComponentModel.DesignerSerializationVisibility(global::System.ComponentModel.DesignerSerializationVisibility.Hidden)]
                public int Value { get; set; }
            }
            """;

        await VerifyCodeFixAsync(
            [new AnalyzerTestSource("Test0.cs", source), new AnalyzerTestSource("GlobalUsings.cs", globalUsings)],
            [new AnalyzerTestSource("Test0.cs", fixedSource), new AnalyzerTestSource("GlobalUsings.cs", globalUsings)]);
    }

    [Fact]
    public async Task CodeFix_SystemComponentModelAlreadyImported_DoesNotDuplicateUsing()
    {
        // Scenario: 'using System.ComponentModel;' is already present. The fix must only add the
        // attribute; a second using directive would produce a duplicate-using compiler warning.
        const string source = """
            using System.ComponentModel;
            using System.Windows.Forms;

            namespace Sample;

            internal class MyControl : Control
            {
                public int [|Value|] { get; set; }
            }
            """;

        const string fixedSource = """
            using System.ComponentModel;
            using System.Windows.Forms;

            namespace Sample;

            internal class MyControl : Control
            {
                [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                public int Value { get; set; }
            }
            """;

        await VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task CodeFix_UsingInsideNamespaceBlock_DoesNotAddTopLevelUsing()
    {
        // Scenario: 'using System.ComponentModel;' is declared inside a block-scoped namespace.
        // The fix must recognize it and must not add another using at the top of the file.
        const string source = """
            namespace Sample
            {
                using System.ComponentModel;

                internal class MyControl : System.Windows.Forms.Control
                {
                    [Category("Data")]
                    public int [|Value|] { get; set; }
                }
            }
            """;

        const string fixedSource = """
            namespace Sample
            {
                using System.ComponentModel;

                internal class MyControl : System.Windows.Forms.Control
                {
                    [Category("Data")]
                    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                    public int Value { get; set; }
                }
            }
            """;

        await VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task CodeFix_GlobalUsingInOtherFile_DoesNotAddLocalUsing()
    {
        // Scenario: System.ComponentModel is imported by a global using in another file, as is
        // common with implicit usings. The fix only needs to add the attribute.
        const string globalUsings = """
            global using System.ComponentModel;
            """;

        const string source = """
            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                public int [|Value|] { get; set; }
            }
            """;

        const string fixedSource = """
            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                public int Value { get; set; }
            }
            """;

        await VerifyCodeFixAsync(
            [new AnalyzerTestSource("Test0.cs", source), new AnalyzerTestSource("GlobalUsings.cs", globalUsings)],
            [new AnalyzerTestSource("Test0.cs", fixedSource), new AnalyzerTestSource("GlobalUsings.cs", globalUsings)]);
    }

    [Fact]
    public async Task CodeFix_AliasedSystemComponentModelUsing_AddsUsableUsing()
    {
        // Scenario: System.ComponentModel is only imported through an alias, which does not bring
        // the unqualified attribute name into scope. The fixed code must still compile.
        const string source = """
            using CM = System.ComponentModel;

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                [CM.Category("Data")]
                public int [|Value|] { get; set; }
            }
            """;

        const string fixedSource = """
            using CM = System.ComponentModel;
            using System.ComponentModel;

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                [CM.Category("Data")]
                [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                public int Value { get; set; }
            }
            """;

        await VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task CodeFix_ExistingAttributesAndAccessorBodies_ArePreserved()
    {
        // Scenario: the property already has a multi-attribute list, documentation, a region
        // directive and accessor bodies with comments. The fix must add a separate attribute list
        // after the existing ones and leave the documentation, directives and bodies untouched.
        const string source = """
            using System.ComponentModel;

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                private string _caption = string.Empty;

                #region Properties

                /// <summary>
                ///  Gets or sets the caption.
                /// </summary>
                [Browsable(true), Category("Appearance")]
                [Description("The caption.")]
                public string [|Caption|]
                {
                    // Keep this comment.
                    get { return _caption; }
                    set
                    {
                        _caption = value ?? string.Empty; // Trailing comment.
                        Invalidate();
                    }
                }

                #endregion
            }
            """;

        const string fixedSource = """
            using System.ComponentModel;

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                private string _caption = string.Empty;

                #region Properties

                /// <summary>
                ///  Gets or sets the caption.
                /// </summary>
                [Browsable(true), Category("Appearance")]
                [Description("The caption.")]
                [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                public string Caption
                {
                    // Keep this comment.
                    get { return _caption; }
                    set
                    {
                        _caption = value ?? string.Empty; // Trailing comment.
                        Invalidate();
                    }
                }

                #endregion
            }
            """;

        await VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task CodeFix_InitializerInitAccessorAndInternalProperty_KeepDeclarations()
    {
        // Scenario: properties with an initializer, an init accessor, an internal setter and
        // internal accessibility are all fixed. Only the attribute is added; modifiers,
        // accessors and initializers stay exactly as written.
        const string source = """
            using System.ComponentModel;

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                public float [|Factor|] { get; set; } = 1.5f;

                public int [|CreatedOn|] { get; init; }

                public int [|Count|] { get; internal set; }

                internal int [|Hidden|] { get; set; }
            }
            """;

        const string fixedSource = """
            using System.ComponentModel;

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                public float Factor { get; set; } = 1.5f;

                [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                public int CreatedOn { get; init; }

                [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                public int Count { get; internal set; }

                [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                internal int Hidden { get; set; }
            }
            """;

        await VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task CodeFix_AlreadyConfiguredProperties_AreNotChanged()
    {
        // Scenario: one property is flagged next to properties that already carry the Hidden
        // attribute or a DefaultValue. Applying the fix must touch only the flagged property and
        // must not add a second attribute to the already-configured ones.
        const string source = """
            using System.ComponentModel;

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                public int Configured { get; set; }

                [DefaultValue(0)]
                public int WithDefault { get; set; }

                public int [|Pending|] { get; set; }
            }
            """;

        const string fixedSource = """
            using System.ComponentModel;

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                public int Configured { get; set; }

                [DefaultValue(0)]
                public int WithDefault { get; set; }

                [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                public int Pending { get; set; }
            }
            """;

        await VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task CodeFix_InactiveNestedEnumInOtherPartialFile_KeepsGloballyQualifiedNames()
    {
        // Scenario: another part of the partial control, in another file, declares a nested enum named
        // DesignerSerializationVisibility only in an inactive #if branch. In that configuration shortened names
        // would bind to the nested enum, which has no Hidden member, so the fix keeps the names fully qualified.
        const string otherPart = """
            namespace Sample;

            internal partial class MyControl
            {
            #if LEGACY
                public enum DesignerSerializationVisibility
                {
                    Shown
                }
            #endif
            }
            """;

        const string source = """
            namespace Sample;

            internal partial class MyControl : System.Windows.Forms.Control
            {
                public int [|Value|] { get; set; }
            }
            """;

        const string fixedSource = """
            namespace Sample;

            internal partial class MyControl : System.Windows.Forms.Control
            {
                [global::System.ComponentModel.DesignerSerializationVisibility(global::System.ComponentModel.DesignerSerializationVisibility.Hidden)]
                public int Value { get; set; }
            }
            """;

        await VerifyCodeFixAsync(
            [new AnalyzerTestSource("Test0.cs", source), new AnalyzerTestSource("MyControl.Legacy.cs", otherPart)],
            [new AnalyzerTestSource("Test0.cs", fixedSource), new AnalyzerTestSource("MyControl.Legacy.cs", otherPart)]);
    }

    [Fact]
    public async Task CodeFix_ControlInsideSystemComponentModelNamespace_DoesNotAddUsing()
    {
        // Scenario: the control is declared in a namespace inside System.ComponentModel, where the framework
        // types are already visible. A using directive would be redundant and could make unrelated short names
        // elsewhere in the file ambiguous, so the fix only adds the attribute.
        const string source = """
            namespace System.ComponentModel.Custom;

            internal class MyControl : System.Windows.Forms.Control
            {
                public int [|Value|] { get; set; }
            }
            """;

        const string fixedSource = """
            namespace System.ComponentModel.Custom;

            internal class MyControl : System.Windows.Forms.Control
            {
                [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                public int Value { get; set; }
            }
            """;

        await VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task CodeFix_NamespaceUsingWithNestedAttributeClass_DoesNotAddTopLevelUsing()
    {
        // Scenario: System.ComponentModel is imported inside the namespace, and the control declares a nested
        // DesignerSerializationVisibilityAttribute class. The namespace import already applies, so the fix must
        // not add a top-level using directive, which would affect other namespaces in the file.
        const string source = """
            namespace Sample
            {
                using System.ComponentModel;

                internal class MyControl : System.Windows.Forms.Control
                {
                    public sealed class DesignerSerializationVisibilityAttribute : System.Attribute
                    {
                    }

                    public int [|Value|] { get; set; }
                }
            }
            """;

        const string fixedSource = """
            namespace Sample
            {
                using System.ComponentModel;

                internal class MyControl : System.Windows.Forms.Control
                {
                    public sealed class DesignerSerializationVisibilityAttribute : System.Attribute
                    {
                    }

                    [System.ComponentModel.DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                    public int Value { get; set; }
                }
            }
            """;

        await VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task CodeFix_InactiveNestedEnumShadowsFrameworkEnum_KeepsGloballyQualifiedNames()
    {
        // Scenario: the control declares a nested enum named DesignerSerializationVisibility only in an
        // inactive #if branch. In that configuration a shortened argument would bind to the nested enum,
        // which has no Hidden member, so the fix keeps the names fully qualified.
        const string source = """
            using System.ComponentModel;

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
            #if LEGACY
                public enum DesignerSerializationVisibility
                {
                    Shown
                }
            #endif

                public int [|Value|] { get; set; }
            }
            """;

        const string fixedSource = """
            using System.ComponentModel;

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
            #if LEGACY
                public enum DesignerSerializationVisibility
                {
                    Shown
                }
            #endif

                [global::System.ComponentModel.DesignerSerializationVisibility(global::System.ComponentModel.DesignerSerializationVisibility.Hidden)]
                public int Value { get; set; }
            }
            """;

        await VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task CodeFix_NestedEnumShadowsFrameworkEnum_KeepsQualifiedEnumReference()
    {
        // Scenario: the control declares its own nested enum named DesignerSerializationVisibility
        // without a Hidden member. The generated argument must still refer to the framework enum, so
        // the fixed code compiles.
        const string source = """
            using System.ComponentModel;

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                public enum DesignerSerializationVisibility
                {
                    Shown
                }

                public int [|Value|] { get; set; }
            }
            """;

        const string fixedSource = """
            using System.ComponentModel;

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                public enum DesignerSerializationVisibility
                {
                    Shown
                }

                [DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
                public int Value { get; set; }
            }
            """;

        await VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task CodeFix_NestedAttributeClassShadowsFrameworkAttribute_KeepsQualifiedNameWithoutDuplicateUsing()
    {
        // Scenario: 'using global::System.ComponentModel;' is present, but the control declares a nested
        // DesignerSerializationVisibilityAttribute class. The fix must not add a duplicate using and must
        // keep the attribute name qualified so it refers to the framework attribute.
        const string source = """
            using global::System.ComponentModel;

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                private sealed class DesignerSerializationVisibilityAttribute : System.Attribute
                {
                }

                public int [|Value|] { get; set; }
            }
            """;

        const string fixedSource = """
            using global::System.ComponentModel;

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                private sealed class DesignerSerializationVisibilityAttribute : System.Attribute
                {
                }

                [System.ComponentModel.DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                public int Value { get; set; }
            }
            """;

        await VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task CodeFix_FieldTargetedAttribute_StillAddsPropertyAttribute()
    {
        // Scenario: the auto-property already applies the attribute to its backing field only. That
        // does not configure the property, so the fix must still add the property attribute.
        const string source = """
            using System.ComponentModel;

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                [field: DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                public int [|Value|] { get; set; }
            }
            """;

        const string fixedSource = """
            using System.ComponentModel;

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                [field: DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                public int Value { get; set; }
            }
            """;

        await VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task CodeFixAll_PropertyAndIndexer_FixesBoth()
    {
        // Scenario: a read/write indexer is flagged alongside an ordinary property. The fix must handle
        // the indexer declaration as well, so Fix All adds the attribute to both in one pass.
        const string source = """
            using System.ComponentModel;

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                private readonly int[] _values = new int[4];

                public int [|Value|] { get; set; }

                public int [|this|][int index]
                {
                    get => _values[index];
                    set => _values[index] = value;
                }
            }
            """;

        const string fixedSource = """
            using System.ComponentModel;

            namespace Sample;

            internal class MyControl : System.Windows.Forms.Control
            {
                private readonly int[] _values = new int[4];

                [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                public int Value { get; set; }

                [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                public int this[int index]
                {
                    get => _values[index];
                    set => _values[index] = value;
                }
            }
            """;

        await VerifyCodeFixAsync(source, fixedSource);
    }

    [Fact]
    public async Task CodeFixAll_MultipleTypesAndDocuments_AddsOneUsingPerDocument()
    {
        // Scenario: several flagged properties in two types of one file and in a second file.
        // Fix All must complete in a single pass, add exactly one attribute per property and
        // exactly one using directive per document.
        const string first = """
            namespace Sample;

            internal class FirstControl : System.Windows.Forms.Control
            {
                public int [|Alpha|] { get; set; }

                public int [|Beta|] { get; set; }
            }

            internal class FirstComponent : System.ComponentModel.Component
            {
                public string [|Gamma|] { get; set; } = "";
            }
            """;

        const string second = """
            using System.Drawing;

            namespace Sample;

            internal class SecondControl : System.Windows.Forms.Control
            {
                public Point [|Delta|] { get; set; }
            }
            """;

        const string firstFixed = """
            using System.ComponentModel;

            namespace Sample;

            internal class FirstControl : System.Windows.Forms.Control
            {
                [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                public int Alpha { get; set; }

                [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                public int Beta { get; set; }
            }

            internal class FirstComponent : System.ComponentModel.Component
            {
                [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                public string Gamma { get; set; } = "";
            }
            """;

        const string secondFixed = """
            using System.Drawing;
            using System.ComponentModel;

            namespace Sample;

            internal class SecondControl : System.Windows.Forms.Control
            {
                [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
                public Point Delta { get; set; }
            }
            """;

        // Fix All in document scope fixes one document per iteration.
        await VerifyCodeFixAsync(
            [new AnalyzerTestSource("First.cs", first), new AnalyzerTestSource("Second.cs", second)],
            [new AnalyzerTestSource("First.cs", firstFixed), new AnalyzerTestSource("Second.cs", secondFixed)],
            numberOfFixAllInDocumentIterations: 2);
    }
}
