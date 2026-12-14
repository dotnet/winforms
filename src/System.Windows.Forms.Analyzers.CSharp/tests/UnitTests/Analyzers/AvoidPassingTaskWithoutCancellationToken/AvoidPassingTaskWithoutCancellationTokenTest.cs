// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Windows.Forms.Analyzers.Diagnostics;
using System.Windows.Forms.CSharp.Analyzers.AvoidPassingTaskWithoutCancellationToken;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;

namespace System.Windows.Forms.Analyzers.Tests;

[ForceGC]
[SkipOnArchitecture(TestArchitectures.X86, "Analyzer tests hit OutOfMemoryException on x86 due to memory-mapped NuGet package extraction")]
public sealed class AvoidPassingTaskWithoutCancellationTokenTests
{
    private const string TestCode = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using System.Windows.Forms;
        
        namespace CSharpControls;
        
        public static class Program
        {
            public static void Main()
            {
                var control = new Control();
        
                // A sync Action delegate is always fine.
                var okAction = new Action(() => control.Text = "Hello, World!");

                // A sync Func delegate is also fine.
                var okFunc = new Func<int>(() => 42);
        
                // Just a Task we will get in trouble since it's handled as a fire and forget.
                var notOkAsyncFunc = new Func<Task>(() =>
                {
                    control.Text = "Hello, World!";
                    return Task.CompletedTask;
                });
        
                // A Task returning a value will also get us in trouble since it's handled as a fire and forget.
                var notOkAsyncFunc2 = new Func<Task<int>>(() =>
                {
                    control.Text = "Hello, World!";
                    return Task.FromResult(42);
                });
        
                // OK.
                var task1 = control.InvokeAsync(okAction);

                // Also OK.
                var task2 = control.InvokeAsync(okFunc);
        
                // Concerning. - Most likely fire and forget by accident. We should warn about this.
                var task3 = control.InvokeAsync(notOkAsyncFunc, System.Threading.CancellationToken.None);
        
                // Again: Concerning. - Most likely fire and forget by accident. We should warn about this.
                var task4 = control.InvokeAsync(notOkAsyncFunc, System.Threading.CancellationToken.None);
        
                // And again concerning. - We should warn about this, too.
                var task5 = control.InvokeAsync(notOkAsyncFunc2, System.Threading.CancellationToken.None);
        
                // This is OK, since we're passing a cancellation token.
                var okAsyncFunc = new Func<CancellationToken, ValueTask>((cancellation) =>
                {
                    control.Text = "Hello, World!";
                    return ValueTask.CompletedTask;
                });
        
                // This is also OK, again, because we're passing a cancellation token.
                var okAsyncFunc2 = new Func<CancellationToken, ValueTask<int>>((cancellation) =>
                {
                    control.Text = "Hello, World!";
                    return ValueTask.FromResult(42);
                });
        
                // And let's test that, too:
                var task6 = control.InvokeAsync(okAsyncFunc, System.Threading.CancellationToken.None);
        
                // And that, too:
                var task7 = control.InvokeAsync(okAsyncFunc2, System.Threading.CancellationToken.None);
            }
        }
                
        """;

    public static IEnumerable<TheoryDataRow<ReferenceAssemblies?, string?>> GetReferenceAssemblies()
    {
        yield return new(new ReferenceAssemblies(
            "net9.0",
            new PackageIdentity("Microsoft.NETCore.App.Ref", "9.0.0"),
            Path.Join("ref", "net9.0")).AddPackages(
            [new PackageIdentity("Microsoft.WindowsDesktop.App.Ref", "9.0.0")]), "");

        // The latest public API surface area build from this repository.
        yield return new(CurrentReferences.NetCoreAppReferences, CurrentReferences.WinFormsRefPath);
    }

    [Theory]
    [MemberData(nameof(GetReferenceAssemblies))]
    public async Task CS_AvoidPassingTaskWithoutCancellationAnalyzer(ReferenceAssemblies? referenceAssemblies, string? pathToWinFormsAssembly)
    {
        // Check the original mixed callback sample against stable .NET 9 and the repository's current API.
        Assert.NotNull(referenceAssemblies);
        Assert.NotNull(pathToWinFormsAssembly);
        Assert.True(pathToWinFormsAssembly == "" || File.Exists(pathToWinFormsAssembly));

        string diagnosticId = DiagnosticIDs.AvoidPassingFuncReturningTaskWithoutCancellationToken;

        AnalyzerTestCase testCase = new(
            referenceAssemblies,
            new AnalyzerTestSource("Test0.cs", TestCode))
        {
            OutputKind = OutputKind.WindowsApplication
        };

        testCase.ExpectedDiagnostics.AddRange(
        [
            DiagnosticResult.CompilerWarning(diagnosticId).WithSpan(41, 21, 41, 97),
            DiagnosticResult.CompilerWarning(diagnosticId).WithSpan(44, 21, 44, 97),
            DiagnosticResult.CompilerWarning(diagnosticId).WithSpan(47, 21, 47, 98),
        ]);

        if (pathToWinFormsAssembly != "")
        {
            testCase.AdditionalReferences.Add(pathToWinFormsAssembly);
        }

        var context = AnalyzerTestFactory.CreateCSharpAnalyzerTest
            <AvoidPassingTaskWithoutCancellationTokenAnalyzer>(testCase);

        await context.RunAsync(TestContext.Current.CancellationToken);
    }

    public static IEnumerable<TheoryDataRow<string, string>> AsyncCallbackCalls()
    {
        string[] returnTypes = ["Task", "Task<int>", "ValueTask", "ValueTask<int>"];
        string[] calls =
        [
            "control.InvokeAsync(callback)",
            "this.InvokeAsync(callback, default)",
            "InvokeAsync(callback, cancellationToken: CancellationToken.None)",
            "control.InvokeAsync<{0}>(callback, CancellationToken.None)",
            "InvokeAsync<{0}>(callback)",
            "control.InvokeAsync(() => callback(), default)",
            "control.InvokeAsync(GetValue, default)"
        ];

        foreach (string returnType in returnTypes)
        {
            foreach (string call in calls)
            {
                yield return new(returnType, call.Replace("{0}", returnType));
            }
        }
    }

    [Theory]
    [MemberData(nameof(AsyncCallbackCalls))]
    public async Task CS_AsyncCallback_ReportsSelectedSynchronousOverload(string returnType, string call)
    {
        // Typed callbacks and nested task assignments force the unsafe overload, including inherited calls and optional tokens.
        string source = $$"""
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using System.Windows.Forms;

            class DerivedControl : Control
            {
                void Run(Control control, Func<{{returnType}}> callback)
                {
                    Task<{{returnType}}> result = {|#0:{{call}}|};
                }

                {{returnType}} GetValue() => throw new NotImplementedException();
            }
            """;

        AnalyzerTestCase testCase = new(
            CurrentReferences.NetCoreAppReferences!,
            new AnalyzerTestSource("Callback.cs", source));
        testCase.AdditionalReferences.Add(CurrentReferences.WinFormsRefPath!);
        testCase.ExpectedDiagnostics.Add(
            new DiagnosticResult("WFO2001", DiagnosticSeverity.Warning).WithLocation(0));

        var test = AnalyzerTestFactory.CreateCSharpAnalyzerTest
            <AvoidPassingTaskWithoutCancellationTokenAnalyzer>(testCase);
        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task CS_CorrectAndUnrelatedCallbacks_DoNotReport()
    {
        // Safe async overloads, synchronous callbacks and an unrelated InvokeAsync must compile without analyzer warnings.
        const string source = """
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using System.Windows.Forms;

            namespace Results
            {
                class Task { }
                class Task<T> { }
                struct ValueTask { }
                struct ValueTask<T> { }
            }

            class Other
            {
                public Task<T> InvokeAsync<T>(Func<T> callback, CancellationToken cancellationToken = default)
                    => Task.FromResult(callback());

                void Run()
                {
                    Task<Task> unrelated = InvokeAsync<Task>(() => Task.CompletedTask);
                }
            }

            class OtherControl : Control
            {
                public T InvokeAsync<T>(Func<T> callback, int mode) => callback();

                void Run()
                {
                    Task result = InvokeAsync<Task>(() => Task.CompletedTask, 0);
                    ValueTask<int> genericResult = this.InvokeAsync(() => ValueTask.FromResult(1), 0);
                }
            }

            class DerivedControl : Control
            {
                void Run(Control control, Other other)
                {
                    Func<CancellationToken, ValueTask> callback = token => ValueTask.CompletedTask;
                    Func<CancellationToken, ValueTask<int>> genericCallback = token => ValueTask.FromResult(1);
                    Task safe = control.InvokeAsync(callback);
                    Task safeExplicit = InvokeAsync(callback, cancellationToken: default);
                    Task<int> safeGeneric = this.InvokeAsync(genericCallback, CancellationToken.None);
                    Task<int> safeImplicitGeneric = InvokeAsync<int>(genericCallback);
                    Task<int> sync = control.InvokeAsync(() => 1);
                    Task action = control.InvokeAsync((Action)(() => { }), default);
                    Task<Task> unrelated = other.InvokeAsync(() => Task.CompletedTask);
                    Task<ValueTask<int>> unrelatedGeneric = other.InvokeAsync(() => ValueTask.FromResult(1), default);
                    Task<Task> differentName = Task.FromResult(Task.CompletedTask);
                    Task<Results.Task> sameName = InvokeAsync<Results.Task>(() => new Results.Task());
                    Task<Results.Task<int>> sameGenericName = InvokeAsync<Results.Task<int>>(() => new Results.Task<int>());
                    Task<Results.ValueTask> sameValueName = control.InvokeAsync(() => new Results.ValueTask());
                    Task<Results.ValueTask<int>> sameGenericValueName = InvokeAsync<Results.ValueTask<int>>(() => new Results.ValueTask<int>());
                }
            }
            """;

        AnalyzerTestCase testCase = new(
            CurrentReferences.NetCoreAppReferences!,
            new AnalyzerTestSource("Callbacks.cs", source));
        testCase.AdditionalReferences.Add(CurrentReferences.WinFormsRefPath!);

        var test = AnalyzerTestFactory.CreateCSharpAnalyzerTest
            <AvoidPassingTaskWithoutCancellationTokenAnalyzer>(testCase);
        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task CS_ConditionalCallback_ReportsInvocation()
    {
        // A null-conditional receiver does not change the selected parameterless async callback overload.
        const string source = """
            using System;
            using System.Threading.Tasks;
            using System.Windows.Forms;

            class Caller
            {
                void Run(Control control, Func<Task> callback)
                {
                    Task<Task> result = control?{|#0:.InvokeAsync(callback)|};
                }
            }
            """;

        AnalyzerTestCase testCase = new(
            CurrentReferences.NetCoreAppReferences!,
            new AnalyzerTestSource("ConditionalCallback.cs", source));
        testCase.AdditionalReferences.Add(CurrentReferences.WinFormsRefPath!);
        testCase.ExpectedDiagnostics.Add(
            new DiagnosticResult("WFO2001", DiagnosticSeverity.Warning).WithLocation(0));

        var test = AnalyzerTestFactory.CreateCSharpAnalyzerTest
            <AvoidPassingTaskWithoutCancellationTokenAnalyzer>(testCase);
        await test.RunAsync(TestContext.Current.CancellationToken);
    }
}
