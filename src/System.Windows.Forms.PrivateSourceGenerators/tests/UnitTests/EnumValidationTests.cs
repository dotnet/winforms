// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.Collections.Immutable;
using System.ComponentModel;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace System.Windows.Forms.PrivateSourceGenerators.Tests;

public class EnumValidationTests
{
    [Fact]
    public void SequentialEnum()
    {
        string source = @"
namespace People
{
    enum Names
    {
        David,
        Igor,
        Jeremy,
        Hugh,
        Tobias,
        Olia,
        Merrie
    }

    class C
    {
        void M(Names value)
        {
            SourceGenerated.EnumValidator.Validate(value);
        }
    }
}";
        string expected =
@"if (intValue >= 0 && intValue <= 6) return;";

        VerifyGeneratedMethodLines(source, "People.Names", expected);
    }

    [Fact]
    public void MultipleCalls_OneValidateMethod()
    {
        string source = @"
namespace People
{
    enum Names
    {
        David,
        Igor,
        Jeremy,
        Hugh,
        Tobias,
        Olia,
        Merrie
    }

    class C
    {
        void M(Names value)
        {
            SourceGenerated.EnumValidator.Validate(value);
        }

        void N(Names input)
        {
            SourceGenerated.EnumValidator.Validate(input, nameof(input));
        }

        C(Names name)
        {
            SourceGenerated.EnumValidator.Validate(name, nameof(name));
            SourceGenerated.EnumValidator.Validate(name);
        }
    }
}";
        string expected =
@"if (intValue >= 0 && intValue <= 6) return;";

        VerifyGeneratedMethodLines(source, "People.Names", expected);
    }

    [Fact]
    public void DuplicateValues()
    {
        string source = @"
namespace People
{
    enum Names
    {
        David = 1,
        Igor = 2,
        Jeremy = 2,
        Hugh = 4,
        Tobias = 4
    }

    class C
    {
        void M(Names value)
        {
            SourceGenerated.EnumValidator.Validate(value);
        }
    }
}";
        string expected =
@"if (intValue >= 1 && intValue <= 2) return;
if (intValue == 4) return;";

        VerifyGeneratedMethodLines(source, "People.Names", expected);
    }

    [Fact]
    public void ValuesFromConstants()
    {
        string source = @"
namespace People
{
    static class Win32
    {
        public const int HResult = 2;
        public const int E_FAIL = 4;
    }

    enum Names
    {
        David = Win32.HResult,
        Igor = Win32.E_FAIL,
        Jeremy = Win32.HResult - 1,
        Hugh = Win32.E_FAIL + Win32.HResult,
        Tobias = Hugh
    }

    class C
    {
        void M(Names value)
        {
            SourceGenerated.EnumValidator.Validate(value);
        }
    }
}";
        string expected =
@"if (intValue >= 1 && intValue <= 2) return;
if (intValue == 4) return;
if (intValue == 6) return;";

        VerifyGeneratedMethodLines(source, "People.Names", expected);
    }

    [Fact]
    public void NonSequentialEnum()
    {
        string source = @"
namespace People
{
    enum Names
    {
        David = 1,
        Igor = 7,
        Jeremy = 6,
        Hugh = 9,
        Tobias = 2,
        Olia = 15,
        Merrie = 3
    }

    class C
    {
        void M(Names value)
        {
            SourceGenerated.EnumValidator.Validate(value);
        }
    }
}";
        string expected =
@"if (intValue >= 1 && intValue <= 3) return;
if (intValue >= 6 && intValue <= 7) return;
if (intValue == 9) return;
if (intValue == 15) return;";

        VerifyGeneratedMethodLines(source, "People.Names", expected);
    }

    [Fact]
    public void SequentialEnumWithPowersOf2()
    {
        string source = @"
namespace People
{
    enum Names
    {
        David = 1,
        Igor = 2,
        Jeremy = 4,
        Hugh = 8,
        Tobias = 16,
        Olia = 32,
        Merrie = 64
    }

    class C
    {
        void M(Names value)
        {
            SourceGenerated.EnumValidator.Validate(value);
        }
    }
}";
        string expected =
@"if (intValue >= 1 && intValue <= 2) return;
if (intValue == 4) return;
if (intValue == 8) return;
if (intValue == 16) return;
if (intValue == 32) return;
if (intValue == 64) return;";

        VerifyGeneratedMethodLines(source, "People.Names", expected);
    }

    [Fact]
    public void SequentialEnumWithPowersOf2_BinaryNotation()
    {
        string source = @"
namespace People
{
    enum Names
    {
        David =  0b0000001,
        Igor =   0b0000010,
        Jeremy = 0b0000100,
        Hugh =   0b0001000,
        Tobias = 0b0010000,
        Olia =   0b0100000,
        Merrie = 0b1000000
    }

    class C
    {
        void M(Names value)
        {
            SourceGenerated.EnumValidator.Validate(value);
        }
    }
}";
        string expected =
@"if (intValue >= 1 && intValue <= 2) return;
if (intValue == 4) return;
if (intValue == 8) return;
if (intValue == 16) return;
if (intValue == 32) return;
if (intValue == 64) return;";

        VerifyGeneratedMethodLines(source, "People.Names", expected);
    }

    [Fact]
    public void FlagsEnum()
    {
        string source = @"
namespace Paint
{
    [System.Flags]
    enum Colours
    {
        Red = 1,
        Green = 2,
        Blue = 4,
        Purple = 8
    }

    class C
    {
        void M(Colours value)
        {
            SourceGenerated.EnumValidator.Validate(value);
        }
    }
}";
        string expected =
@"if ((intValue & 15) == intValue) return;";

        VerifyGeneratedMethodLines(source, "Paint.Colours", expected);
    }

    [Fact]
    public void GetEnumValidationInfo_CancellationRequested_ThrowsOperationCanceledException()
    {
        SyntaxTree syntaxTree = CSharpSyntaxTree.ParseText(
            "enum Example { Value }",
            cancellationToken: TestContext.Current.CancellationToken);
        CSharpCompilation compilation = CSharpCompilation.Create("original", [syntaxTree]);
        MethodInfo method = typeof(EnumValidationGenerator).GetMethod(
            "GetEnumValidationInfo",
            BindingFlags.NonPublic | BindingFlags.Static)!;
        using CancellationTokenSource cancellationTokenSource = new();
        cancellationTokenSource.Cancel();

        var validationInfos = (IEnumerable)method.Invoke(
            null,
            [
                compilation,
                ImmutableArray.Create<SyntaxNode>(syntaxTree.GetRoot(TestContext.Current.CancellationToken)),
                cancellationTokenSource.Token
            ])!;

        IEnumerator enumerator = validationInfos.GetEnumerator();
        OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() => enumerator.MoveNext());
        Assert.Equal(cancellationTokenSource.Token, exception.CancellationToken);
    }

    // Scenario: validating an enum without members reports the empty-enum error and
    // generates a compilable validator that rejects every value instead of accepting any.
    [Fact]
    public void EmptyEnum_ReportsEmptyEnumDiagnosticAndRejectsAllValues()
    {
        string source = @"
namespace People
{
    enum Nobody
    {
    }

    class C
    {
        void M(Nobody value)
        {
            SourceGenerated.EnumValidator.Validate(value);
        }
    }
}";

        GeneratorDriverRunResult result = RunEnumValidationGenerator(source, out Compilation outputCompilation);

        Diagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("EV1", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal("Can't validate an enum that has no elements", diagnostic.GetMessage());
        Assert.Equal(
            [
                "int intValue = (int)enumToValidate;",
                "ReportEnumValidationError(parameterName, intValue, typeof(People.Nobody));"
            ],
            GetGeneratedValidateMethodBody(result, "People.Nobody"));
        Assert.Empty(outputCompilation.GetDiagnostics(TestContext.Current.CancellationToken).Where(d => d.Severity == DiagnosticSeverity.Error));

        string[] generatedLines = [.. GetGeneratedSource(result, "Validation.cs").Split('\n').Select(line => line.Trim())];
        int reportErrorIndex = Array.IndexOf(
            generatedLines,
            "private static void ReportEnumValidationError(string parameterName, int value, System.Type enumType)");
        Assert.True(reportErrorIndex >= 0);
        Assert.Equal(
            [
                "{",
                "throw new System.ComponentModel.InvalidEnumArgumentException(parameterName, value, enumType);",
                "}"
            ],
            generatedLines[(reportErrorIndex + 1)..(reportErrorIndex + 4)]);
    }

    // Scenario: an empty flags enum is validated through its (zero) flag mask, so the
    // empty-enum error is specific to non-flags enums.
    [Fact]
    public void EmptyFlagsEnum_DoesNotReportEmptyEnumDiagnostic()
    {
        string source = @"
namespace Paint
{
    [System.Flags]
    enum NoColours
    {
    }

    class C
    {
        void M(NoColours value)
        {
            SourceGenerated.EnumValidator.Validate(value);
        }
    }
}";

        GeneratorDriverRunResult result = RunEnumValidationGenerator(source, out _);

        Assert.Empty(result.Diagnostics);
        Assert.Equal(
            [
                "int intValue = (int)enumToValidate;",
                "if ((intValue & 0) == intValue) return;",
                "ReportEnumValidationError(parameterName, intValue, typeof(Paint.NoColours));"
            ],
            GetGeneratedValidateMethodBody(result, "Paint.NoColours"));
    }

    // Scenario: the generator only collects members whose constant values are ints, so
    // enums with any other underlying type (including 64-bit ones) are treated as having
    // no members and report the empty-enum error rather than claiming a complete validator.
    [Theory]
    [InlineData("byte")]
    [InlineData("sbyte")]
    [InlineData("short")]
    [InlineData("ushort")]
    [InlineData("uint")]
    [InlineData("long")]
    [InlineData("ulong")]
    public void NonInt32BackedEnum_ReportsEmptyEnumDiagnostic(string underlyingType)
    {
        string source = $@"
namespace Storage
{{
    enum Sizes : {underlyingType}
    {{
        Small = 1,
        Large = 2
    }}

    class C
    {{
        void M(Sizes value)
        {{
            SourceGenerated.EnumValidator.Validate(value);
        }}
    }}
}}";

        GeneratorDriverRunResult result = RunEnumValidationGenerator(source, out _);

        Diagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("EV1", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(
            [
                "int intValue = (int)enumToValidate;",
                "ReportEnumValidationError(parameterName, intValue, typeof(Storage.Sizes));"
            ],
            GetGeneratedValidateMethodBody(result, "Storage.Sizes"));
    }

    // Scenario: when no code calls the validator, only the base stub is generated, no
    // diagnostics are reported, and running the generator again gives the same result.
    [Fact]
    public void NoValidateCall_GeneratesOnlyBaseValidatorDeterministically()
    {
        string source = @"
namespace People
{
    enum Nobody
    {
    }

    class C
    {
        void M(Nobody value)
        {
            Validate(value);
        }

        static void Validate(Nobody value)
        {
        }
    }
}";
        GeneratorDriverRunResult[] results = RunEnumValidationGeneratorRepeatedly(CreateEnumValidationCompilation(source));

        foreach (GeneratorDriverRunResult result in results)
        {
            Assert.Empty(result.Diagnostics);
            GeneratedSourceResult generatedSource = Assert.Single(result.Results[0].GeneratedSources);
            Assert.Equal("BaseValidator.cs", generatedSource.HintName);
            Assert.Equal(
                GetGeneratedSource(results[0], "BaseValidator.cs"),
                generatedSource.SourceText.ToString());
        }
    }

    // Scenario: generating again for an unchanged compilation, with a new or a reused
    // generator driver, reports the same empty-enum error and produces identical source.
    [Fact]
    public void EmptyEnum_Rerun_ReportsSameDiagnosticAndSource()
    {
        string source = @"
namespace People
{
    enum Nobody
    {
    }

    class C
    {
        void M(Nobody value)
        {
            SourceGenerated.EnumValidator.Validate(value);
        }
    }
}";
        GeneratorDriverRunResult[] results = RunEnumValidationGeneratorRepeatedly(CreateEnumValidationCompilation(source));

        foreach (GeneratorDriverRunResult result in results)
        {
            Diagnostic diagnostic = Assert.Single(result.Diagnostics);
            Assert.Equal("EV1", diagnostic.Id);
            Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
            Assert.Equal("Can't validate an enum that has no elements", diagnostic.GetMessage());
            Assert.Equal(
                GetGeneratedSource(results[0], "Validation.cs"),
                GetGeneratedSource(result, "Validation.cs"));
        }
    }

    // Scenario: cancellation requested after the first enum has been discovered stops
    // discovery before the next enum is processed, using the caller's token.
    [Fact]
    public void GetEnumValidationInfo_CancelledAfterFirstEnum_ThrowsOnNextEnum()
    {
        string source = @"
enum First { A }
enum Second { B }

class C
{
    void M(First first, Second second)
    {
        SourceGenerated.EnumValidator.Validate(first);
        SourceGenerated.EnumValidator.Validate(second);
    }
}";
        CSharpCompilation compilation = CreateEnumValidationCompilation(source);
        SyntaxTree syntaxTree = compilation.SyntaxTrees.Single();
        ImmutableArray<SyntaxNode> arguments =
        [
            .. syntaxTree.GetRoot(TestContext.Current.CancellationToken)
                .DescendantNodes()
                .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.InvocationExpressionSyntax>()
                .Select(invocation => (SyntaxNode)invocation.ArgumentList.Arguments[0].Expression)
        ];
        MethodInfo method = typeof(EnumValidationGenerator).GetMethod(
            "GetEnumValidationInfo",
            BindingFlags.NonPublic | BindingFlags.Static)!;
        using CancellationTokenSource cancellationTokenSource = new();

        var validationInfos = (IEnumerable)method.Invoke(null, [compilation, arguments, cancellationTokenSource.Token])!;
        IEnumerator enumerator = validationInfos.GetEnumerator();

        Assert.True(enumerator.MoveNext());
        Assert.Equal("First", enumerator.Current.GetType().GetProperty("EnumType")!.GetValue(enumerator.Current)!.ToString());

        cancellationTokenSource.Cancel();

        OperationCanceledException exception = Assert.Throws<OperationCanceledException>(() => enumerator.MoveNext());
        Assert.Equal(cancellationTokenSource.Token, exception.CancellationToken);
    }

    private static CSharpCompilation CreateEnumValidationCompilation(string source)
    {
        SyntaxTree syntaxTree = CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken);

        List<MetadataReference> references =
        [
            MetadataReference.CreateFromFile(typeof(InvalidEnumArgumentException).Assembly.Location)
        ];

        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (!assembly.IsDynamic && !string.IsNullOrEmpty(assembly.Location))
            {
                references.Add(MetadataReference.CreateFromFile(assembly.Location));
            }
        }

        return CSharpCompilation.Create(
            "original",
            [syntaxTree],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }

    private static GeneratorDriverRunResult RunEnumValidationGenerator(string source, out Compilation outputCompilation)
    {
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new EnumValidationGenerator().AsSourceGenerator());
        driver = driver.RunGeneratorsAndUpdateCompilation(
            CreateEnumValidationCompilation(source),
            out outputCompilation,
            out _,
            TestContext.Current.CancellationToken);

        return driver.GetRunResult();
    }

    private static GeneratorDriverRunResult[] RunEnumValidationGeneratorRepeatedly(CSharpCompilation compilation)
    {
        GeneratorDriver firstDriver = CSharpGeneratorDriver.Create(new EnumValidationGenerator().AsSourceGenerator())
            .RunGenerators(compilation, TestContext.Current.CancellationToken);
        GeneratorDriver secondDriver = CSharpGeneratorDriver.Create(new EnumValidationGenerator().AsSourceGenerator())
            .RunGenerators(compilation, TestContext.Current.CancellationToken);
        GeneratorDriver reusedDriver = firstDriver.RunGenerators(compilation, TestContext.Current.CancellationToken);

        return [firstDriver.GetRunResult(), secondDriver.GetRunResult(), reusedDriver.GetRunResult()];
    }

    private static string GetGeneratedSource(GeneratorDriverRunResult result, string hintName) =>
        Assert.Single(result.Results[0].GeneratedSources, generated => generated.HintName == hintName).SourceText.ToString();

    private static string[] GetGeneratedValidateMethodBody(GeneratorDriverRunResult result, string enumName)
    {
        string[] lines = [.. GetGeneratedSource(result, "Validation.cs")
            .Split('\n')
            .Select(line => line.Trim())];

        int signatureIndex = Array.IndexOf(
            lines,
            $"public static void Validate({enumName} enumToValidate, string parameterName = \"value\")");
        Assert.True(signatureIndex >= 0);
        Assert.Equal("{", lines[signatureIndex + 1]);

        int endIndex = Array.IndexOf(lines, "}", signatureIndex + 2);
        Assert.True(endIndex > signatureIndex);

        return lines[(signatureIndex + 2)..endIndex];
    }

    private static void VerifyGeneratedMethodLines(string source, string expectedEnumName, string expectedBody)
    {
        SyntaxTree syntaxTree = CSharpSyntaxTree.ParseText(source);

        List<MetadataReference> references = [];
        Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
        foreach (Assembly assembly in assemblies)
        {
            if (!assembly.IsDynamic)
            {
                references.Add(MetadataReference.CreateFromFile(assembly.Location));
            }
        }

        CSharpCompilation compilation = CSharpCompilation.Create("original", new SyntaxTree[] { syntaxTree }, references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        ISourceGenerator generator = new EnumValidationGenerator().AsSourceGenerator();

        CSharpGeneratorDriver driver = CSharpGeneratorDriver.Create(generator);
        driver.RunGeneratorsAndUpdateCompilation(compilation, out Compilation outputCompilation, out ImmutableArray<Diagnostic> diagnostics);
        Assert.False(diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error), $"Failed: {diagnostics.FirstOrDefault()?.GetMessage()}");

        string output = outputCompilation.SyntaxTrees.Skip(2).First().ToString();

        List<string> lines = [.. output.Split("\r\n")];

        AssertFirstLineAndRemove(lines, "// <auto-generated />");
        AssertFirstLineAndRemove(lines, "namespace SourceGenerated");
        AssertFirstLineAndRemove(lines, "{");
        AssertFirstLineAndRemove(lines, "internal static partial class EnumValidator");
        AssertFirstLineAndRemove(lines, "{");

        AssertFirstLineAndRemove(lines, "/// <summary>Validates that the enum value passed in is valid for the enum type.</summary>");
        AssertFirstLineAndRemove(lines, $"public static void Validate({expectedEnumName} enumToValidate, string parameterName = \"value\")");
        AssertFirstLineAndRemove(lines, "{");
        AssertFirstLineAndRemove(lines, "int intValue = (int)enumToValidate;");

        foreach (string line in expectedBody.Split("\r\n"))
        {
            AssertFirstLineAndRemove(lines, line.Trim());
        }

        AssertFirstLineAndRemove(lines, $"ReportEnumValidationError(parameterName, intValue, typeof({expectedEnumName}));");

        AssertFirstLineAndRemove(lines, "}");

        static void AssertFirstLineAndRemove(List<string> lines, string expected)
        {
            Assert.True(lines.Count > 0);

            string line = lines[0].Trim();
            lines.RemoveAt(0);
            Assert.Equal(expected, line);
        }
    }
}
