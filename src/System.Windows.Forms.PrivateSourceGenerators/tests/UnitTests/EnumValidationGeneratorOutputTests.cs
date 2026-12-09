// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace System.Windows.Forms.PrivateSourceGenerators.Tests;

/// <summary>
///  Verifies which sources the enum validation generator emits and how calls bind to them.
/// </summary>
public class EnumValidationGeneratorOutputTests
{
    private const string BaseValidatorHintName = "BaseValidator.cs";
    private const string ValidationHintName = "Validation.cs";
    private const string BaseOverloadParameterType = "System.Enum";

    private const string NamesEnum = """
        namespace People
        {
            enum Names
            {
                David,
                Igor
            }
        }
        """;

    private static readonly MetadataReference[] s_references =
    [
        .. AppDomain.CurrentDomain
            .GetAssemblies()
            .Where(assembly => !assembly.IsDynamic && !string.IsNullOrEmpty(assembly.Location))
            .Select(assembly => MetadataReference.CreateFromFile(assembly.Location))
    ];

    // Scenario: The generator always emits a base EnumValidator stub with a System.Enum overload,
    // whether or not the source calls Validate, so that calls have something to bind to before
    // type-specific overloads exist.
    [Theory]
    [InlineData("SourceGenerated.EnumValidator.Validate(value);")]
    [InlineData("")]
    public void Generator_AnySource_EmitsBaseValidatorStubOnce(string invocation)
    {
        GeneratorDriverRunResult runResult = RunGenerator(out _, CreateCaller(invocation), NamesEnum);

        GeneratedSourceResult baseValidator = Assert.Single(
            runResult.Results.Single().GeneratedSources,
            source => source.HintName == BaseValidatorHintName);

        MethodDeclarationSyntax method = Assert.Single(GetValidateMethods(baseValidator.SyntaxTree));
        Assert.Equal(BaseOverloadParameterType, method.ParameterList.Parameters[0].Type.ToString());
        Assert.Equal("parameterName", method.ParameterList.Parameters[1].Identifier.ValueText);
        Assert.Equal("\"value\"", method.ParameterList.Parameters[1].Default.Value.ToString());

        ClassDeclarationSyntax validatorClass = method.Ancestors().OfType<ClassDeclarationSyntax>().Single();
        Assert.Equal("EnumValidator", validatorClass.Identifier.ValueText);
        Assert.Contains(validatorClass.Modifiers, modifier => modifier.IsKind(SyntaxKind.PartialKeyword));
        Assert.Contains(validatorClass.Modifiers, modifier => modifier.IsKind(SyntaxKind.StaticKeyword));
        Assert.Equal(
            "SourceGenerated",
            validatorClass.Ancestors().OfType<NamespaceDeclarationSyntax>().Single().Name.ToString());
    }

    // Scenario: Without the generator a Validate call cannot bind, but the base stub alone is
    // enough for the call to compile and bind to the System.Enum overload.
    [Fact]
    public void BaseValidatorStub_Alone_MakesValidateCallBindToEnumOverload()
    {
        string caller = CreateCaller("SourceGenerated.EnumValidator.Validate(value);");
        CSharpCompilation withoutGenerator = CreateCompilation(caller, NamesEnum);
        Assert.Contains(withoutGenerator.GetDiagnostics(TestContext.Current.CancellationToken), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

        GeneratorDriverRunResult runResult = RunGenerator(out _, caller, NamesEnum);
        SyntaxTree baseValidator = runResult.Results.Single().GeneratedSources.Single(source => source.HintName == BaseValidatorHintName).SyntaxTree;

        CSharpCompilation withStubOnly = withoutGenerator.AddSyntaxTrees(baseValidator);

        AssertNoErrors(withStubOnly);
        Assert.Equal([BaseOverloadParameterType], GetBoundParameterTypes(withStubOnly));
    }

    // Scenario: Each supported invocation form is discovered, producing exactly one overload for the
    // argument's enum type that the call then binds to instead of the System.Enum stub.
    [Theory]
    [InlineData("", "SourceGenerated.EnumValidator.Validate(value);")]
    [InlineData("using SourceGenerated;", "EnumValidator.Validate(value);")]
    [InlineData("", "global::SourceGenerated.EnumValidator.Validate(value);")]
    [InlineData("using SourceGenerated;", "EnumValidator.Validate(value, nameof(value));")]
    [InlineData("using SourceGenerated;", "EnumValidator.Validate((People.Names)number);")]
    public void Generator_SupportedInvocationSyntax_EmitsOverloadForArgumentType(string usingDirective, string invocation)
    {
        GeneratorDriverRunResult runResult = RunGenerator(out Compilation outputCompilation, CreateCaller(invocation, usingDirective), NamesEnum);

        Assert.Equal(["People.Names"], GetGeneratedOverloadTypes(runResult));
        AssertNoErrors(outputCompilation);
        Assert.Equal(["People.Names"], GetBoundParameterTypes(outputCompilation));
    }

    // Scenario: Invocation forms the generator does not recognize produce no type-specific overloads,
    // so the call still compiles by binding to the System.Enum stub.
    [Theory]
    [InlineData("using static SourceGenerated.EnumValidator;", "Validate(value);")]
    [InlineData("using Validator = SourceGenerated.EnumValidator;", "Validator.Validate(value);")]
    public void Generator_UnsupportedInvocationSyntax_BindsToBaseValidatorStub(string usingDirective, string invocation)
    {
        GeneratorDriverRunResult runResult = RunGenerator(out Compilation outputCompilation, CreateCaller(invocation, usingDirective), NamesEnum);

        Assert.DoesNotContain(runResult.Results.Single().GeneratedSources, source => source.HintName == ValidationHintName);
        Assert.Single(runResult.Results.Single().GeneratedSources, source => source.HintName == BaseValidatorHintName);
        AssertNoErrors(outputCompilation);
        Assert.Equal([BaseOverloadParameterType], GetBoundParameterTypes(outputCompilation));
    }

    // Scenario: Repeated calls for several enum types spread across multiple files produce exactly one
    // overload per distinct type, and every call binds to the overload for its own type.
    [Fact]
    public void Generator_RepeatedCallsAcrossFiles_EmitsOneOverloadPerEnumType()
    {
        const string Enums = """
            namespace People
            {
                enum Names
                {
                    David,
                    Igor
                }

                class Outer
                {
                    public enum Inner
                    {
                        First = 1,
                        Second = 2
                    }
                }
            }

            namespace Paint
            {
                [System.Flags]
                enum Colours
                {
                    Red = 1,
                    Green = 2
                }
            }
            """;

        const string FirstCaller = """
            using SourceGenerated;

            class FirstCaller
            {
                void M(People.Names name, People.Outer.Inner inner, Paint.Colours colour)
                {
                    EnumValidator.Validate(name);
                    EnumValidator.Validate(inner, nameof(inner));
                    EnumValidator.Validate(name, nameof(name));
                    SourceGenerated.EnumValidator.Validate(colour);
                }
            }
            """;

        const string SecondCaller = """
            class SecondCaller
            {
                void M(People.Names name, Paint.Colours colour, People.Outer.Inner inner)
                {
                    SourceGenerated.EnumValidator.Validate(colour);
                    SourceGenerated.EnumValidator.Validate(name);
                    SourceGenerated.EnumValidator.Validate(inner);
                }
            }
            """;

        GeneratorDriverRunResult runResult = RunGenerator(out Compilation outputCompilation, FirstCaller, SecondCaller, Enums);

        Assert.Equal(["Paint.Colours", "People.Names", "People.Outer.Inner"], GetGeneratedOverloadTypes(runResult));
        AssertNoErrors(outputCompilation);
        Assert.Equal(
            ["People.Names", "People.Outer.Inner", "People.Names", "Paint.Colours", "Paint.Colours", "People.Names", "People.Outer.Inner"],
            GetBoundParameterTypes(outputCompilation));
    }

    // Scenario: Rerunning the same generator driver as Validate calls are added and removed keeps a
    // single overload per enum type, adds overloads only for newly validated types and drops
    // overloads for types that are no longer validated.
    [Fact]
    public void Generator_RerunWithChangedCalls_KeepsOneOverloadPerValidatedEnumType()
    {
        const string Enums = """
            namespace People
            {
                enum Names
                {
                    David,
                    Igor
                }

                enum Teams
                {
                    Core = 5,
                    Design = 6
                }
            }
            """;

        CSharpCompilation compilation = CreateCompilation(
            CreateCaller("SourceGenerated.EnumValidator.Validate(value);"),
            Enums);
        GeneratorDriver driver = CSharpGeneratorDriver
            .Create(new EnumValidationGenerator())
            .RunGenerators(compilation, TestContext.Current.CancellationToken);

        Assert.Equal(["People.Names"], GetGeneratedOverloadTypes(driver.GetRunResult()));

        CSharpCompilation sameTypeAdded = compilation.AddSyntaxTrees(ParseText("""
            class AnotherCaller
            {
                void M(People.Names name) => SourceGenerated.EnumValidator.Validate(name, nameof(name));
            }
            """));
        driver = driver.RunGenerators(sameTypeAdded, TestContext.Current.CancellationToken);

        Assert.Equal(["People.Names"], GetGeneratedOverloadTypes(driver.GetRunResult()));

        SyntaxTree teamCaller = ParseText("""
            class TeamCaller
            {
                void M(People.Teams team) => SourceGenerated.EnumValidator.Validate(team);
            }
            """);
        CSharpCompilation newTypeAdded = sameTypeAdded.AddSyntaxTrees(teamCaller);
        driver = driver.RunGeneratorsAndUpdateCompilation(newTypeAdded, out Compilation outputCompilation, out _, TestContext.Current.CancellationToken);

        GeneratorDriverRunResult runResult = driver.GetRunResult();
        Assert.Equal(["People.Names", "People.Teams"], GetGeneratedOverloadTypes(runResult));
        Assert.Single(runResult.Results.Single().GeneratedSources, source => source.HintName == BaseValidatorHintName);
        AssertNoErrors(outputCompilation);
        Assert.Equal(["People.Names", "People.Names", "People.Teams"], GetBoundParameterTypes(outputCompilation));

        CSharpCompilation newTypeRemoved = newTypeAdded.RemoveSyntaxTrees(teamCaller);
        driver = driver.RunGeneratorsAndUpdateCompilation(newTypeRemoved, out outputCompilation, out _, TestContext.Current.CancellationToken);

        runResult = driver.GetRunResult();
        Assert.Equal(["People.Names"], GetGeneratedOverloadTypes(runResult));
        Assert.Single(runResult.Results.Single().GeneratedSources, source => source.HintName == BaseValidatorHintName);
        AssertNoErrors(outputCompilation);
        Assert.Equal(["People.Names", "People.Names"], GetBoundParameterTypes(outputCompilation));
    }

    private static string CreateCaller(string invocation, string usingDirective = "") => $$"""
        {{usingDirective}}

        class Caller
        {
            void M(People.Names value, int number)
            {
                {{invocation}}
            }
        }
        """;

    private static SyntaxTree ParseText(string source)
        => CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken);

    private static CSharpCompilation CreateCompilation(params string[] sources)
        => CSharpCompilation.Create(
            assemblyName: "original",
            syntaxTrees: sources.Select(ParseText),
            references: s_references,
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

    private static GeneratorDriverRunResult RunGenerator(out Compilation outputCompilation, params string[] sources)
    {
        GeneratorDriver driver = CSharpGeneratorDriver
            .Create(new EnumValidationGenerator())
            .RunGeneratorsAndUpdateCompilation(
                CreateCompilation(sources),
                out outputCompilation,
                out ImmutableArray<Diagnostic> diagnostics,
                TestContext.Current.CancellationToken);

        Assert.Empty(diagnostics);

        GeneratorDriverRunResult runResult = driver.GetRunResult();
        Assert.Null(runResult.Results.Single().Exception);

        return runResult;
    }

    private static IEnumerable<MethodDeclarationSyntax> GetValidateMethods(SyntaxTree syntaxTree)
        => syntaxTree
            .GetRoot(TestContext.Current.CancellationToken)
            .DescendantNodes()
            .OfType<MethodDeclarationSyntax>()
            .Where(method => method.Identifier.ValueText == "Validate");

    // Overload types are returned in ordinal order so assertions check presence and count, not emission order.
    private static string[] GetGeneratedOverloadTypes(GeneratorDriverRunResult runResult)
    {
        GeneratedSourceResult validation = Assert.Single(
            runResult.Results.Single().GeneratedSources,
            source => source.HintName == ValidationHintName);

        return [.. GetValidateMethods(validation.SyntaxTree)
            .Select(method => method.ParameterList.Parameters[0].Type.ToString())
            .Order(StringComparer.Ordinal)];
    }

    private static string[] GetBoundParameterTypes(Compilation compilation)
    {
        List<string> parameterTypes = [];
        foreach (SyntaxTree syntaxTree in compilation.SyntaxTrees)
        {
            SemanticModel semanticModel = compilation.GetSemanticModel(syntaxTree);
            foreach (InvocationExpressionSyntax invocation in syntaxTree
                .GetRoot(TestContext.Current.CancellationToken)
                .DescendantNodes()
                .OfType<InvocationExpressionSyntax>())
            {
                ISymbol symbol = semanticModel.GetSymbolInfo(invocation, TestContext.Current.CancellationToken).Symbol;
                if (symbol is IMethodSymbol { Name: "Validate", ContainingType.Name: "EnumValidator" } method)
                {
                    parameterTypes.Add(method.Parameters[0].Type.ToDisplayString());
                }
            }
        }

        return [.. parameterTypes];
    }

    private static void AssertNoErrors(Compilation compilation)
    {
        Diagnostic[] errors = [.. compilation
            .GetDiagnostics(TestContext.Current.CancellationToken)
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)];

        Assert.True(errors.Length == 0, string.Join(Environment.NewLine, errors.Select(error => error.ToString())));
    }
}
