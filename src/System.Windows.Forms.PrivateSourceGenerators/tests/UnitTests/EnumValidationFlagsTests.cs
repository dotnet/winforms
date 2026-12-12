// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Immutable;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace System.Windows.Forms.PrivateSourceGenerators.Tests;

/// <summary>
///  Compiles and runs the validator generated for <see cref="FlagsAttribute"/> enums.
/// </summary>
public class EnumValidationFlagsTests
{
    private const string EnumTypeName = "Paint.Colours";
    private const string CallerTypeName = "Paint.Caller";

    // Scenario: For a flags enum the generator ORs every declared value into a single mask, and the
    // compiled validator accepts exactly the values whose bits are a subset of that mask (zero, each
    // member, any combination and the full mask) while rejecting any value carrying an undeclared bit.
    [Theory]
    [InlineData("Red = 1, Green = 2, Blue = 4, Purple = 8", "15")]
    [InlineData("None = 0, Read = 1, Write = 2, ReadWrite = Read | Write", "3")]
    [InlineData("Low = 1, High = 64", "65")]
    [InlineData("Lower = 0x0F, Upper = 0x30", "63")]
    [InlineData("First = 1, Again = 1, Second = 2", "3")]
    [InlineData("Shifted = 1 << 3, Doubled = Shifted << 1", "24")]
    [InlineData("Sign = int.MinValue, One = 1", "-2147483647")]
    [InlineData("AllButLowest = -2", "-2")]
    [InlineData("All = -1", "-1")]
    [InlineData("", "0")]
    public void FlagsEnum_GeneratedValidatorAcceptsOnlySubsetsOfDeclaredMask(string members, string expectedMask)
    {
        using GeneratedValidator validator = GeneratedValidator.Create(members);

        int mask = 0;
        foreach (int value in validator.DeclaredValues)
        {
            mask |= value;
        }

        Assert.Equal(int.Parse(expectedMask, CultureInfo.InvariantCulture), mask);

        HashSet<int> probes = [0, -1, int.MinValue, int.MaxValue, mask, ~mask];
        for (int bit = 0; bit < 32; bit++)
        {
            probes.Add(1 << bit);
            probes.Add(mask | (1 << bit));
        }

        foreach (int first in validator.DeclaredValues)
        {
            foreach (int second in validator.DeclaredValues)
            {
                probes.Add(first | second);
            }
        }

        foreach (int probe in probes)
        {
            if ((probe & ~mask) == 0)
            {
                validator.Validate(probe, "flags");
            }
            else
            {
                validator.AssertRejected(probe, "flags");
            }
        }

        Assert.Equal([$"if ((intValue & {expectedMask}) == intValue) return;"], validator.ValidationBody);
    }

    // Scenario: With the bit flags 1, 2, 4 and 8 the validator accepts zero, single flags, combinations
    // and the full mask, but rejects values with any bit above the mask or the sign bit set.
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(8, true)]
    [InlineData(5, true)]
    [InlineData(10, true)]
    [InlineData(15, true)]
    [InlineData(16, false)]
    [InlineData(17, false)]
    [InlineData(31, false)]
    [InlineData(0x100, false)]
    [InlineData(-1, false)]
    [InlineData(int.MinValue, false)]
    [InlineData(int.MinValue | 1, false)]
    public void FlagsEnum_GeneratedValidator_AcceptsKnownCombinationsAndRejectsUnknownBits(int value, bool accepted)
    {
        using GeneratedValidator validator = GeneratedValidator.Create("Red = 1, Green = 2, Blue = 4, Purple = 8");

        if (accepted)
        {
            validator.Validate(value, "colour");
        }
        else
        {
            validator.AssertRejected(value, "colour");
        }
    }

    // Scenario: A rejected flags value raises InvalidEnumArgumentException naming the parameter, the
    // numeric value and the enum type, using "value" when the caller omits the parameter name and the
    // supplied name otherwise.
    [Theory]
    [InlineData(false, "value")]
    [InlineData(true, "colour")]
    public void FlagsEnum_UnknownBits_ExceptionReportsParameterNameValueAndEnumType(bool passName, string expectedName)
    {
        using GeneratedValidator validator = GeneratedValidator.Create("Red = 1, Green = 2, Blue = 4, Purple = 8");

        InvalidEnumArgumentException exception = validator.AssertCallerRejected(passName, 0x13);

        Assert.Equal(expectedName, exception.ParamName);
        Assert.Contains($"'{expectedName}'", exception.Message, StringComparison.Ordinal);
        Assert.Contains("(19)", exception.Message, StringComparison.Ordinal);
        Assert.Contains($"'{validator.EnumType.Name}'", exception.Message, StringComparison.Ordinal);
        Assert.Equal(new InvalidEnumArgumentException(expectedName, 0x13, validator.EnumType).Message, exception.Message);

        // A combination of declared flags passes through the same caller without throwing.
        validator.InvokeCaller(passName, 0x0B);
    }

    private sealed class GeneratedValidator : IDisposable
    {
        private readonly AssemblyLoadContext _loadContext;
        private readonly MethodInfo _validate;
        private readonly Type _callerType;
        private readonly string _generatedSource;

        private GeneratedValidator(AssemblyLoadContext loadContext, Assembly assembly, string generatedSource)
        {
            _loadContext = loadContext;
            EnumType = assembly.GetType(EnumTypeName, throwOnError: true)!;
            _callerType = assembly.GetType(CallerTypeName, throwOnError: true)!;
            _validate = assembly.GetType("SourceGenerated.EnumValidator", throwOnError: true)!
                .GetMethod("Validate", BindingFlags.Public | BindingFlags.Static, [EnumType, typeof(string)])!;
            Assert.NotNull(_validate);
            _generatedSource = generatedSource;
            DeclaredValues = [.. Enum.GetValues(EnumType).Cast<object>().Select(Convert.ToInt32)];
        }

        public Type EnumType { get; }

        // The emitted lines between the int conversion and the error report. Extracted on demand so that
        // only tests comparing emitted text depend on the generated source layout.
        public string[] ValidationBody
        {
            get
            {
                string[] lines = [.. _generatedSource.Split('\n').Select(line => line.Trim())];
                int start = Array.IndexOf(lines, "int intValue = (int)enumToValidate;");
                int end = Array.IndexOf(lines, $"ReportEnumValidationError(parameterName, intValue, typeof({EnumTypeName}));");
                Assert.True(start >= 0 && end > start, _generatedSource);
                return lines[(start + 1)..end];
            }
        }

        public int[] DeclaredValues { get; }

        public static GeneratedValidator Create(string members)
        {
            string source = $$"""
                namespace Paint
                {
                    [System.Flags]
                    enum Colours
                    {
                        {{members}}
                    }

                    static class Caller
                    {
                        public static void WithDefaultName(Colours value) => SourceGenerated.EnumValidator.Validate(value);

                        public static void WithName(Colours colour) => SourceGenerated.EnumValidator.Validate(colour, nameof(colour));
                    }
                }
                """;

            HashSet<string> locations = [typeof(InvalidEnumArgumentException).Assembly.Location];
            foreach (Assembly loaded in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (!loaded.IsDynamic && !string.IsNullOrEmpty(loaded.Location))
                {
                    locations.Add(loaded.Location);
                }
            }

            CSharpCompilation compilation = CSharpCompilation.Create(
                $"FlagsValidation_{Guid.NewGuid():N}",
                [CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)],
                locations.Select(location => MetadataReference.CreateFromFile(location)),
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            // Generation runs under the invariant culture so negative masks are emitted with an ASCII minus sign
            // regardless of the machine's regional settings.
            GeneratorDriver driver;
            Compilation outputCompilation;
            ImmutableArray<Diagnostic> diagnostics;
            CultureInfo originalCulture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            try
            {
                driver = CSharpGeneratorDriver.Create(new EnumValidationGenerator())
                    .RunGeneratorsAndUpdateCompilation(
                        compilation,
                        out outputCompilation,
                        out diagnostics,
                        TestContext.Current.CancellationToken);
            }
            finally
            {
                CultureInfo.CurrentCulture = originalCulture;
            }

            Assert.Empty(diagnostics);
            Assert.Empty(driver.GetRunResult().Diagnostics);

            GeneratedSourceResult validation = Assert.Single(
                driver.GetRunResult().Results.Single().GeneratedSources,
                generated => generated.HintName == "Validation.cs");
            using MemoryStream stream = new();
            Microsoft.CodeAnalysis.Emit.EmitResult emitResult = outputCompilation.Emit(
                stream,
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.True(
                emitResult.Success,
                string.Join(Environment.NewLine, emitResult.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));

            AssemblyLoadContext loadContext = new(nameof(EnumValidationFlagsTests), isCollectible: true);
            try
            {
                stream.Position = 0;
                return new GeneratedValidator(loadContext, loadContext.LoadFromStream(stream), validation.SourceText.ToString());
            }
            catch
            {
                loadContext.Unload();
                throw;
            }
        }

        public void Validate(int value, string parameterName)
            => _validate.Invoke(null, [Enum.ToObject(EnumType, value), parameterName]);

        public void AssertRejected(int value, string parameterName)
        {
            TargetInvocationException exception = Assert.Throws<TargetInvocationException>(() => Validate(value, parameterName));
            InvalidEnumArgumentException invalid = Assert.IsType<InvalidEnumArgumentException>(exception.InnerException);
            Assert.Equal(parameterName, invalid.ParamName);
            Assert.Equal(new InvalidEnumArgumentException(parameterName, value, EnumType).Message, invalid.Message);
        }

        public void InvokeCaller(bool passName, int value)
            => _callerType
                .GetMethod(passName ? "WithName" : "WithDefaultName", BindingFlags.Public | BindingFlags.Static)!
                .Invoke(null, [Enum.ToObject(EnumType, value)]);

        public InvalidEnumArgumentException AssertCallerRejected(bool passName, int value)
        {
            TargetInvocationException exception = Assert.Throws<TargetInvocationException>(() => InvokeCaller(passName, value));
            return Assert.IsType<InvalidEnumArgumentException>(exception.InnerException);
        }

        public void Dispose() => _loadContext.Unload();
    }
}
