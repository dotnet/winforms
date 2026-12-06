// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.Collections.Immutable;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Runtime.Loader;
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

    // Scenario: For a non-flags enum, the generated validator collapses adjacent declared values into ranges
    // (including negative, aliased and constant-expression members) and, when compiled and run, accepts exactly
    // the values the enum declares while rejecting every gap or out-of-range value.
    [Theory]
    [InlineData("A, B, C, D", new[] { "if (intValue >= 0 && intValue <= 3) return;" })]
    [InlineData(
        "A = 1, B = 7, C = 6, D = 9, E = 15",
        new[] { "if (intValue == 1) return;", "if (intValue >= 6 && intValue <= 7) return;", "if (intValue == 9) return;", "if (intValue == 15) return;" })]
    [InlineData(
        "A = -5, B = -4, C = -3, D = -1, E = 0, F = 1, G = 3",
        new[] { "if (intValue >= -5 && intValue <= -3) return;", "if (intValue >= -1 && intValue <= 1) return;", "if (intValue == 3) return;" })]
    [InlineData("A = -2, B, C, D = 10, E", new[] { "if (intValue >= -2 && intValue <= 0) return;", "if (intValue >= 10 && intValue <= 11) return;" })]
    [InlineData("A = 2, B = A, C = 3, D = C + 2, E = 5", new[] { "if (intValue >= 2 && intValue <= 3) return;", "if (intValue == 5) return;" })]
    [InlineData(
        "A = Constants.Base, B = Constants.Base - 3, C = -Constants.Base, D = Constants.Base * 2",
        new[] { "if (intValue == -4) return;", "if (intValue == 1) return;", "if (intValue == 4) return;", "if (intValue == 8) return;" })]
    [InlineData(
        "Min = int.MinValue, NextToMin = int.MinValue + 1, Max = int.MaxValue",
        new[] { "if (intValue >= -2147483648 && intValue <= -2147483647) return;", "if (intValue == 2147483647) return;" })]
    public void NonFlagsEnum_GeneratedValidatorAcceptsOnlyDeclaredValues(string members, string[] expectedLines)
    {
        VerifyNonFlagsValidator(members, expectedLines);
    }

    // Scenario: When generation runs under a culture whose negative sign is not an ASCII hyphen, negative members are
    // still emitted as valid C# literals, so the generated validator compiles and accepts exactly the declared values.
    [Fact]
    public void NegativeValues_CultureWithNonAsciiNegativeSign_EmitsInvariantLiterals()
    {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.NegativeSign = "\u2212";
        CultureInfo.CurrentCulture = culture;
        try
        {
            VerifyNonFlagsValidator(
                "A = -3, B, C = -10",
                ["if (intValue == -10) return;", "if (intValue >= -3 && intValue <= -2) return;"]);

            VerifyGeneratedMethodLines(
                """
                namespace Paint
                {
                    [System.Flags]
                    enum Colours
                    {
                        Red = 1,
                        Sign = int.MinValue
                    }

                    class C
                    {
                        void M(Colours value)
                        {
                            SourceGenerated.EnumValidator.Validate(value);
                        }
                    }
                }
                """,
                "Paint.Colours",
                "if ((intValue & -2147483647) == intValue) return;");
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    private static void VerifyNonFlagsValidator(string members, string[] expectedLines)
    {
        string source = $$"""
            namespace People
            {
                static class Constants
                {
                    public const int Base = 4;
                }

                enum Names
                {
                    {{members}}
                }

                class C
                {
                    void M(Names value)
                    {
                        SourceGenerated.EnumValidator.Validate(value);
                    }
                }
            }
            """;

        // The emitted lines are inspected in the same compilation that is emitted and executed below.
        (byte[] image, string[] validatorBody) = CompileWithGeneratedValidator(source);
        Assert.Equal(expectedLines, validatorBody);

        ProbeInCollectibleContext(image);
    }

    private static void ProbeInCollectibleContext(byte[] image)
    {
        AssemblyLoadContext loadContext = new(nameof(ProbeInCollectibleContext), isCollectible: true);
        try
        {
            using MemoryStream stream = new(image);
            AssertValidatorAcceptsOnlyDeclaredValues(loadContext.LoadFromStream(stream));
        }
        finally
        {
            loadContext.Unload();
        }
    }

    private static void AssertValidatorAcceptsOnlyDeclaredValues(Assembly assembly)
    {
        Type enumType = assembly.GetType("People.Names", throwOnError: true)!;
        MethodInfo validate = assembly.GetType("SourceGenerated.EnumValidator", throwOnError: true)!
            .GetMethod("Validate", BindingFlags.Public | BindingFlags.Static, [enumType, typeof(string)])!;

        HashSet<int> declared = [.. Enum.GetValues(enumType).Cast<object>().Select(Convert.ToInt32)];
        HashSet<int> probes = [0, int.MinValue, int.MaxValue];
        foreach (int value in declared)
        {
            probes.Add(value);
            probes.Add(unchecked(value - 1));
            probes.Add(unchecked(value + 1));
        }

        foreach (int probe in probes)
        {
            object enumValue = Enum.ToObject(enumType, probe);
            if (declared.Contains(probe))
            {
                validate.Invoke(null, [enumValue, "candidate"]);
            }
            else
            {
                TargetInvocationException exception = Assert.Throws<TargetInvocationException>(
                    () => validate.Invoke(null, [enumValue, "candidate"]));
                InvalidEnumArgumentException invalid = Assert.IsType<InvalidEnumArgumentException>(exception.InnerException);
                Assert.Equal("candidate", invalid.ParamName);
                Assert.Equal(new InvalidEnumArgumentException("candidate", probe, enumType).Message, invalid.Message);
            }
        }
    }

    private static (byte[] Image, string[] ValidatorBody) CompileWithGeneratedValidator(string source)
    {
        SyntaxTree syntaxTree = CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken);

        HashSet<string> locations = [typeof(InvalidEnumArgumentException).Assembly.Location];
        foreach (Assembly loaded in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (!loaded.IsDynamic && !string.IsNullOrEmpty(loaded.Location))
            {
                locations.Add(loaded.Location);
            }
        }

        CSharpCompilation compilation = CSharpCompilation.Create(
            $"EnumValidation_{Guid.NewGuid():N}",
            [syntaxTree],
            locations.Select(location => MetadataReference.CreateFromFile(location)),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        CSharpGeneratorDriver.Create(new EnumValidationGenerator().AsSourceGenerator())
            .RunGeneratorsAndUpdateCompilation(compilation, out Compilation outputCompilation, out ImmutableArray<Diagnostic> generatorDiagnostics, TestContext.Current.CancellationToken);
        Assert.Empty(generatorDiagnostics);

        const string BodyStart = "int intValue = (int)enumToValidate;";
        const string BodyEnd = "ReportEnumValidationError(parameterName, intValue, typeof(People.Names));";
        string[] validatorLines = outputCompilation.SyntaxTrees
            .Select(tree => tree.ToString())
            .Single(text => text.Contains("public static void Validate(People.Names enumToValidate", StringComparison.Ordinal))
            .Split("\r\n")
            .Select(line => line.Trim())
            .ToArray();
        int start = Array.IndexOf(validatorLines, BodyStart);
        int end = Array.IndexOf(validatorLines, BodyEnd);
        Assert.True(start >= 0 && end > start, string.Join(Environment.NewLine, validatorLines));
        string[] validatorBody = validatorLines[(start + 1)..end];

        using MemoryStream stream = new();
        Microsoft.CodeAnalysis.Emit.EmitResult result = outputCompilation.Emit(stream, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(
            result.Success,
            string.Join(Environment.NewLine, result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));

        return (stream.ToArray(), validatorBody);
    }

    private static void VerifyGeneratedMethodLines(string source, string expectedEnumName, string expectedBody)
    {
        SyntaxTree syntaxTree = CSharpSyntaxTree.ParseText(source);

        List<MetadataReference> references = [];
        Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
        foreach (Assembly assembly in assemblies)
        {
            if (!assembly.IsDynamic && !string.IsNullOrEmpty(assembly.Location))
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
