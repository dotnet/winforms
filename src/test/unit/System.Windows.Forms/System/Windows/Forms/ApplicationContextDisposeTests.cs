// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;
using System.Runtime.CompilerServices;

namespace System.Windows.Forms.Tests;

public class ApplicationContextDisposeTests
{
    // Disposing a context whose main form has a live handle disposes the form, which destroys its handle.
    // The context still listens to the form at that point, so ThreadExit is raised exactly once while
    // MainForm is still set. MainForm is cleared afterwards and a second Dispose raises nothing more.
    [WinFormsFact]
    public void Dispose_HandleCreatedMainForm_DisposesFormAndRaisesThreadExitOnce()
    {
        using CountingForm mainForm = new();
        using ApplicationContext context = new(mainForm);
        mainForm.Handle.Should().NotBe(IntPtr.Zero);

        int threadExitCount = 0;
        object? threadExitSender = null;
        Form? mainFormDuringThreadExit = null;
        context.ThreadExit += (sender, e) =>
        {
            threadExitSender = sender;
            threadExitCount++;
            mainFormDuringThreadExit = context.MainForm;
        };

        context.Dispose();

        mainForm.IsDisposed.Should().BeTrue();
        mainForm.IsHandleCreated.Should().BeFalse();
        mainForm.DisposingCallCount.Should().Be(1);
        threadExitCount.Should().Be(1);
        threadExitSender.Should().BeSameAs(context);
        mainFormDuringThreadExit.Should().BeSameAs(mainForm);
        context.MainForm.Should().BeNull();

        context.Dispose();

        mainForm.DisposingCallCount.Should().Be(1);
        threadExitCount.Should().Be(1);
        context.MainForm.Should().BeNull();
    }

    // A main form that never created a handle is disposed by the context without raising ThreadExit,
    // because no handle is destroyed.
    [WinFormsFact]
    public void Dispose_MainFormWithoutHandle_DisposesFormWithoutRaisingThreadExit()
    {
        using CountingForm mainForm = new();
        using ApplicationContext context = new(mainForm);
        int threadExitCount = 0;
        context.ThreadExit += (sender, e) => threadExitCount++;

        context.Dispose();

        mainForm.IsDisposed.Should().BeTrue();
        mainForm.IsHandleCreated.Should().BeFalse();
        mainForm.DisposingCallCount.Should().Be(1);
        threadExitCount.Should().Be(0);
        context.MainForm.Should().BeNull();
    }

    // When the main form was already disposed (for example, the user closed it), disposing the context
    // must not dispose the form a second time and must not raise ThreadExit again; it only clears MainForm.
    [WinFormsTheory]
    [BoolData]
    public void Dispose_AlreadyDisposedMainForm_DoesNotDisposeFormAgain(bool createHandle)
    {
        using CountingForm mainForm = new();
        using ApplicationContext context = new(mainForm);
        if (createHandle)
        {
            mainForm.Handle.Should().NotBe(IntPtr.Zero);
        }

        int threadExitCount = 0;
        context.ThreadExit += (sender, e) => threadExitCount++;

        mainForm.Dispose();
        mainForm.IsDisposed.Should().BeTrue();
        mainForm.DisposingCallCount.Should().Be(1);
        int expectedThreadExitCount = createHandle ? 1 : 0;
        threadExitCount.Should().Be(expectedThreadExitCount);
        context.MainForm.Should().BeSameAs(mainForm);

        context.Dispose();

        mainForm.DisposingCallCount.Should().Be(1);
        threadExitCount.Should().Be(expectedThreadExitCount);
        context.MainForm.Should().BeNull();
    }

    // A context can be given a new main form after it was disposed. A later Dispose disposes only the
    // new form and leaves the previously disposed form untouched.
    [WinFormsFact]
    public void Dispose_MainFormAssignedAfterDispose_DisposesOnlyNewForm()
    {
        using CountingForm firstForm = new();
        using CountingForm secondForm = new();
        using ApplicationContext context = new(firstForm);

        context.Dispose();
        firstForm.DisposingCallCount.Should().Be(1);
        context.MainForm.Should().BeNull();

        context.MainForm = secondForm;
        context.MainForm.Should().BeSameAs(secondForm);
        secondForm.IsDisposed.Should().BeFalse();

        context.Dispose();

        secondForm.IsDisposed.Should().BeTrue();
        secondForm.DisposingCallCount.Should().Be(1);
        firstForm.DisposingCallCount.Should().Be(1);
        context.MainForm.Should().BeNull();
    }

    // Replacing a live main form does not dispose it; Dispose later disposes only the form that is
    // current at that point and leaves the replaced form alive.
    [WinFormsFact]
    public void Dispose_MainFormReplacedBeforeDispose_DisposesOnlyCurrentForm()
    {
        using CountingForm firstForm = new();
        using CountingForm secondForm = new();
        using ApplicationContext context = new(firstForm);

        context.MainForm = secondForm;
        firstForm.IsDisposed.Should().BeFalse();

        context.Dispose();

        secondForm.IsDisposed.Should().BeTrue();
        secondForm.DisposingCallCount.Should().Be(1);
        firstForm.IsDisposed.Should().BeFalse();
        firstForm.DisposingCallCount.Should().Be(0);
        context.MainForm.Should().BeNull();
    }

    // The public Dispose method calls an overridden Dispose(bool) with disposing set to true, so a
    // subclass performs its managed cleanup and the base implementation disposes the main form.
    [WinFormsFact]
    public void Dispose_OverriddenDisposeBool_ReceivesDisposingTrueAndPerformsManagedCleanup()
    {
        using Form mainForm = new();
        using TrackingApplicationContext context = new(mainForm);

        context.Dispose();

        context.DisposingValues.Should().Equal(true);
        context.ManagedCleanupCount.Should().Be(1);
        context.MainFormSeenByManagedCleanup.Should().BeSameAs(mainForm);
        mainForm.IsDisposed.Should().BeTrue();
        context.MainForm.Should().BeNull();
    }

    // The finalizer calls an overridden Dispose(bool) with disposing set to false. Managed cleanup is
    // skipped and the main form is neither disposed nor cleared, because managed objects must not be
    // touched during finalization.
    [WinFormsFact]
    public void Finalize_OverriddenDisposeBool_ReceivesDisposingFalseAndSkipsManagedCleanup()
    {
        using Form mainForm = new();
        using TrackingApplicationContext context = new(mainForm);
        MethodInfo finalize = typeof(ApplicationContext).GetMethod("Finalize", BindingFlags.Instance | BindingFlags.NonPublic)!;

        finalize.Invoke(context, null);

        context.DisposingValues.Should().Equal(false);
        context.ManagedCleanupCount.Should().Be(0);
        mainForm.IsDisposed.Should().BeFalse();
        context.MainForm.Should().BeSameAs(mainForm);

        context.Dispose();

        context.DisposingValues.Should().Equal(false, true);
        context.ManagedCleanupCount.Should().Be(1);
        mainForm.IsDisposed.Should().BeTrue();
        context.MainForm.Should().BeNull();
    }

    // A derived context is not exempt from finalization. If it is never disposed, the garbage collector
    // finalizes it and the override receives disposing set to false exactly once. If it was disposed,
    // Dispose suppresses finalization, so the override only ever sees the managed (true) call.
    [WinFormsTheory]
    [BoolData]
    public void Finalizer_DerivedContext_CallsDisposeBoolWithDisposingFalseOnlyWhenNotDisposed(bool disposeBeforeCollection)
    {
        DisposeProbe probe = new();

        CreateContext(probe, disposeBeforeCollection);
        GC.Collect();
        GC.WaitForPendingFinalizers();

        bool[] expected = disposeBeforeCollection ? [true] : [false];
        probe.GetValues().Should().Equal(expected);

        // Must be a separate method so the context is unreachable when the collection runs.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void CreateContext(DisposeProbe probe, bool dispose)
        {
            ProbeApplicationContext context = new(probe);
            if (dispose)
            {
                context.Dispose();
            }
        }
    }

    private class CountingForm : Form
    {
        public int DisposingCallCount { get; private set; }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposingCallCount++;
            }

            base.Dispose(disposing);
        }
    }

    private class TrackingApplicationContext : ApplicationContext
    {
        public TrackingApplicationContext(Form mainForm) : base(mainForm)
        {
        }

        public List<bool> DisposingValues { get; } = [];

        public int ManagedCleanupCount { get; private set; }

        public Form? MainFormSeenByManagedCleanup { get; private set; }

        protected override void Dispose(bool disposing)
        {
            DisposingValues.Add(disposing);
            if (disposing)
            {
                ManagedCleanupCount++;
                MainFormSeenByManagedCleanup = MainForm;
            }

            base.Dispose(disposing);
        }
    }

    private class DisposeProbe
    {
        private readonly List<bool> _values = [];

        public void Record(bool disposing)
        {
            lock (_values)
            {
                _values.Add(disposing);
            }
        }

        public bool[] GetValues()
        {
            lock (_values)
            {
                return [.. _values];
            }
        }
    }

    private class ProbeApplicationContext : ApplicationContext
    {
        private readonly DisposeProbe _probe;

        public ProbeApplicationContext(DisposeProbe probe) => _probe = probe;

        protected override void Dispose(bool disposing)
        {
            _probe.Record(disposing);
            base.Dispose(disposing);
        }
    }
}
