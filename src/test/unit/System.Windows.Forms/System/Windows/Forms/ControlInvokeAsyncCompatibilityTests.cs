// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.Versioning;
using System.Windows.Forms.Primitives;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the compatibility of asynchronous invocation cancellation.
/// </summary>
[Collection(nameof(ControlInvokeAsyncCompatibilityTests))]
[CollectionDefinition(nameof(ControlInvokeAsyncCompatibilityTests), DisableParallelization = true)]
public class ControlInvokeAsyncCompatibilityTests
{
    // Scenario: the default cancellation behavior changes only for applications targeting .NET 12 or later.
    [Theory]
    [InlineData(0, false)]
    [InlineData(11, false)]
    [InlineData(12, true)]
    [InlineData(13, true)]
    public void InvokeAsync_CancellationSwitch_DefaultDependsOnTarget(int majorVersion, bool expected)
    {
        FrameworkName? framework = majorVersion == 0
            ? null
            : new(".NETCoreApp", new Version(majorVersion, 0));
        Func<string, FrameworkName?, bool> getDefault = typeof(LocalAppContextSwitches).TestAccessor
            .CreateDelegate<Func<string, FrameworkName?, bool>>("GetTargetFrameworkSwitchDefaultValue");

        Assert.Equal(expected, getDefault(LocalAppContextSwitches.InvokeAsyncFaultOnMismatchedCancellationSwitchName, framework));
    }

    // Scenario: the compatibility switch controls mismatched-token exceptions without changing matching cancellation.
    [WinFormsTheory]
    [InlineData(false, false, false, false)]
    [InlineData(false, false, false, true)]
    [InlineData(false, false, true, false)]
    [InlineData(false, false, true, true)]
    [InlineData(false, true, false, false)]
    [InlineData(false, true, false, true)]
    [InlineData(false, true, true, false)]
    [InlineData(false, true, true, true)]
    [InlineData(true, false, false, false)]
    [InlineData(true, false, false, true)]
    [InlineData(true, false, true, false)]
    [InlineData(true, false, true, true)]
    [InlineData(true, true, false, false)]
    [InlineData(true, true, false, true)]
    [InlineData(true, true, true, false)]
    [InlineData(true, true, true, true)]
    public void InvokeAsync_CallbackCancellation_RespectsCompatibilitySwitch(
        bool enabled,
        bool asynchronous,
        bool hasResult,
        bool matchingToken)
    {
        const string SwitchName = LocalAppContextSwitches.InvokeAsyncFaultOnMismatchedCancellationSwitchName;
        using AppContextSwitchScope scope = new(
            SwitchName,
            getDefaultValue: () => typeof(LocalAppContextSwitches).TestAccessor
                .CreateDelegate<Func<string, bool>>("GetSwitchDefaultValue")(SwitchName),
            enable: enabled);
        using Control control = new();
        _ = control.Handle;
        using CancellationTokenSource cancellation = new();
        using CancellationTokenSource otherCancellation = new();
        OperationCanceledException expected = new(matchingToken ? cancellation.Token : otherCancellation.Token);
        Task invocation = ControlTests.InvokeAsyncWithCallback(
            control,
            asynchronous,
            hasResult,
            _ => throw expected,
            cancellation.Token);

        Application.DoEvents();
        OperationCanceledException actual = Assert.ThrowsAny<OperationCanceledException>(
            () => invocation.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken)
                .GetAwaiter()
                .GetResult());

        bool faulted = enabled && !matchingToken;
        Assert.Equal(expected.CancellationToken, actual.CancellationToken);
        Assert.Equal(faulted, invocation.IsFaulted);
        Assert.Equal(!faulted, invocation.IsCanceled);
        if (faulted)
        {
            Assert.Same(expected, actual);
            Assert.Same(expected, Assert.Single(invocation.Exception!.InnerExceptions));
        }
    }

    // Scenario: disabling the new cancellation behavior still propagates ordinary callback failures as faults.
    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void InvokeAsync_CallbackFault_RemainsFaultedWithLegacyCancellation(bool asynchronous, bool hasResult)
    {
        const string SwitchName = LocalAppContextSwitches.InvokeAsyncFaultOnMismatchedCancellationSwitchName;
        using AppContextSwitchScope scope = new(
            SwitchName,
            getDefaultValue: () => typeof(LocalAppContextSwitches).TestAccessor
                .CreateDelegate<Func<string, bool>>("GetSwitchDefaultValue")(SwitchName),
            enable: false);
        using Control control = new();
        _ = control.Handle;
        InvalidOperationException expected = new("Callback failed.");
        Task invocation = ControlTests.InvokeAsyncWithCallback(
            control,
            asynchronous,
            hasResult,
            _ => throw expected,
            TestContext.Current.CancellationToken);

        Application.DoEvents();
        InvalidOperationException actual = Assert.Throws<InvalidOperationException>(
            () => invocation.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken)
                .GetAwaiter()
                .GetResult());

        Assert.Same(expected, actual);
        Assert.True(invocation.IsFaulted);
        Assert.Same(expected, Assert.Single(invocation.Exception!.InnerExceptions));
    }
}
