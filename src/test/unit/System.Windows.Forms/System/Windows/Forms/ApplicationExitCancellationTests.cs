// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Concurrent;
using System.ComponentModel;
using Microsoft.DotNet.RemoteExecutor;

namespace System.Windows.Forms.Tests;

public class ApplicationExitCancellationTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

    [WinFormsTheory]
    [BoolData]
    public void Application_ExitWithShowAsync_ThrowingFormClosedHandler_CompletesExit(bool disposeBeforeThrowParam)
    {
        RemoteExecutor.Invoke(static disposeBeforeThrowString =>
        {
            bool disposeBeforeThrow = bool.Parse(disposeBeforeThrowString);
            using Form control = new();
            using Form form = new();
            int controlClosedCount = 0;
            bool cancel = true;
            InvalidOperationException expected = new("FormClosed failed.");
            control.FormClosed += (sender, e) => controlClosedCount++;
            form.FormClosing += (sender, e) => e.Cancel = cancel;
            form.FormClosed += (sender, e) =>
            {
                if (disposeBeforeThrow)
                {
                    form.Dispose();
                }

                throw expected;
            };

            control.Show();
            Task showTask = form.ShowAsync();
            Application.DoEvents();
            form.Visible.Should().BeTrue();
            showTask.IsCompleted.Should().BeFalse();

            CancelEventArgs args = new();
            Application.Exit(args);

            args.Cancel.Should().BeTrue();
            showTask.IsCompleted.Should().BeFalse();
            form.Visible.Should().BeTrue();
            controlClosedCount.Should().Be(0);

            cancel = false;
            Application.Exit(args);

            args.Cancel.Should().BeFalse();
            Application.OpenForms.Count.Should().Be(0);
            controlClosedCount.Should().Be(1);
            if (disposeBeforeThrow)
            {
                form.IsDisposed.Should().BeTrue();
                showTask.IsCompletedSuccessfully.Should().BeTrue();
            }
            else
            {
                showTask.IsFaulted.Should().BeTrue();
                showTask.Exception!.InnerException.Should().BeSameAs(expected);
            }
        }, disposeBeforeThrowParam.ToString()).Dispose();
    }

    // Application.Exit notifies open forms from the most recently opened one backwards. When one of them
    // cancels, the cancellation is reported through the CancelEventArgs, earlier forms are not notified,
    // no form is closed, and the application does not exit. A later uncancelled call closes everything.
    [WinFormsTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Application_ExitWithCancelEventArgs_FormCancels_ReportsCancellationAndKeepsFormsOpen(int cancellingIndexParam)
    {
        RemoteExecutor.Invoke(static (cancellingIndexString) =>
        {
            int cancellingIndex = int.Parse(cancellingIndexString);
            const int formCount = 3;
            List<(int Index, CloseReason Reason)> closing = [];
            List<(int Index, CloseReason Reason)> closed = [];
            bool allowClose = false;

            Form[] forms = new Form[formCount];
            for (int i = 0; i < formCount; i++)
            {
                int index = i;
                Form form = new() { Text = $"Form {index}" };
                form.FormClosing += (sender, e) =>
                {
                    closing.Add((index, e.CloseReason));
                    if (index == cancellingIndex && !allowClose)
                    {
                        e.Cancel = true;
                    }
                };

                form.FormClosed += (sender, e) => closed.Add((index, e.CloseReason));
                form.Show();
                forms[i] = form;
            }

            Application.OpenForms.Count.Should().Be(formCount);

            CancelEventArgs args = new();
            Application.Exit(args);

            args.Cancel.Should().BeTrue();
            closing.Should().Equal(
                Enumerable.Range(cancellingIndex, formCount - cancellingIndex)
                    .Reverse()
                    .Select(index => (index, CloseReason.ApplicationExitCall)));
            closed.Should().BeEmpty();
            Application.OpenForms.Cast<Form>().Should().Equal(forms);
            foreach (Form form in forms)
            {
                form.IsDisposed.Should().BeFalse();
                form.IsHandleCreated.Should().BeTrue();
                form.Visible.Should().BeTrue();
            }

            // Retrying without the cancellation closes every form and clears a stale Cancel value.
            allowClose = true;
            closing.Clear();
            args = new CancelEventArgs(cancel: true);
            Application.Exit(args);

            (int, CloseReason)[] expectedAll =
                [.. Enumerable.Range(0, formCount).Reverse().Select(index => (index, CloseReason.ApplicationExitCall))];
            args.Cancel.Should().BeFalse();
            closing.Should().Equal(expectedAll);
            closed.Should().Equal(expectedAll);
            Application.OpenForms.Count.Should().Be(0);
        }, cancellingIndexParam.ToString()).Dispose();
    }

    // With no open forms nothing can cancel the exit, so a Cancel value set by the caller is cleared.
    [WinFormsFact]
    public void Application_ExitWithCancelEventArgs_NoOpenForms_ClearsCancel()
    {
        RemoteExecutor.Invoke(static () =>
        {
            Application.OpenForms.Count.Should().Be(0);

            CancelEventArgs args = new(cancel: true);
            Application.Exit(args);

            args.Cancel.Should().BeFalse();
        }).Dispose();
    }

    // Calling Application.Exit from a FormClosing handler while an exit is already in progress returns
    // immediately without notifying any form again and reports that it was not cancelled. The outer
    // call still reports the cancellation made by the handler and leaves the forms open.
    [WinFormsFact]
    public void Application_ExitWithCancelEventArgs_ReentrantCallDuringClosing_ReturnsWithoutCancellation()
    {
        RemoteExecutor.Invoke(static () =>
        {
            using Form first = new();
            using Form second = new();
            int firstClosingCount = 0;
            int secondClosingCount = 0;
            CancelEventArgs? reentrantArgs = null;
            int secondClosingCountAfterReentrantExit = -1;

            first.FormClosing += (sender, e) => firstClosingCount++;
            second.FormClosing += (sender, e) =>
            {
                secondClosingCount++;
                if (reentrantArgs is null)
                {
                    reentrantArgs = new CancelEventArgs(cancel: true);
                    Application.Exit(reentrantArgs);
                    secondClosingCountAfterReentrantExit = secondClosingCount;
                }

                e.Cancel = true;
            };

            first.Show();
            second.Show();

            CancelEventArgs args = new();
            Application.Exit(args);

            reentrantArgs.Should().NotBeNull();
            reentrantArgs!.Cancel.Should().BeFalse();
            secondClosingCountAfterReentrantExit.Should().Be(1);
            args.Cancel.Should().BeTrue();
            secondClosingCount.Should().Be(1);
            firstClosingCount.Should().Be(0);
            Application.OpenForms.Cast<Form>().Should().Equal(first, second);
        }).Dispose();
    }

    // With a single message loop, a cancelled Application.Exit keeps the loop running and does not raise
    // ApplicationExit. A later uncancelled call ends the loop and raises ApplicationExit exactly once.
    [WinFormsFact]
    public void Application_ExitWithCancelEventArgs_SingleMessageLoop_RaisesApplicationExitOnlyWhenNotCancelled()
    {
        RemoteExecutor.Invoke(static () =>
        {
            Form? form = null;
            Exception? threadException = null;
            bool cancel = true;
            bool disposedAfterRun = false;
            int applicationExitCount = 0;
            Application.ApplicationExit += (sender, e) => Interlocked.Increment(ref applicationExitCount);

            ManualResetEventSlim shown = new();
            Thread thread = new(() =>
            {
                try
                {
                    Form uiForm = new();
                    uiForm.FormClosing += (sender, e) => e.Cancel = Volatile.Read(ref cancel);
                    uiForm.Shown += (sender, e) => shown.Set();
                    form = uiForm;
                    Application.Run(uiForm);

                    // Record what shutdown itself left behind before this test disposes the form.
                    disposedAfterRun = uiForm.IsDisposed;
                    uiForm.Dispose();
                }
                catch (Exception ex)
                {
                    threadException = ex;
                    shown.Set();
                }
            });

            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
            shown.Wait(s_timeout).Should().BeTrue();
            threadException.Should().BeNull();

            CancelEventArgs args = new();
            form!.Invoke(() => Application.Exit(args));

            args.Cancel.Should().BeTrue();
            Volatile.Read(ref applicationExitCount).Should().Be(0);
            thread.IsAlive.Should().BeTrue();
            form.Invoke(() => !form.IsDisposed && form.Visible).Should().BeTrue();

            Volatile.Write(ref cancel, false);
            args = new CancelEventArgs();
            form.Invoke(() => Application.Exit(args));

            thread.Join(s_timeout).Should().BeTrue();
            threadException.Should().BeNull();
            args.Cancel.Should().BeFalse();
            disposedAfterRun.Should().BeTrue();
            Volatile.Read(ref applicationExitCount).Should().Be(1);
        }).Dispose();
    }

    // Application.Exit covers forms on every UI thread. When a form on one thread cancels, the call
    // reports the cancellation, no form is closed and every thread keeps pumping messages. A later
    // uncancelled call closes the forms on all threads and ends every message loop.
    [WinFormsFact]
    public void Application_ExitWithCancelEventArgs_FormOnAnotherUIThreadCancels_KeepsAllMessageLoopsRunning()
    {
        RemoteExecutor.Invoke(static () =>
        {
            const int threadCount = 3;
            const int cancellingIndex = 1;
            Form[] forms = new Form[threadCount];
            Thread[] threads = new Thread[threadCount];
            ConcurrentQueue<(int Index, CloseReason Reason)> closing = new();
            ConcurrentQueue<(int Index, CloseReason Reason)> closed = new();
            ConcurrentQueue<Exception> threadExceptions = new();
            bool[] handleCreatedAfterRun = new bool[threadCount];
            bool[] disposedAfterRun = new bool[threadCount];
            int allowClose = 0;
            int applicationExitCount = 0;
            Application.ApplicationExit += (sender, e) => Interlocked.Increment(ref applicationExitCount);

            // Start the threads one at a time so the forms are opened in a known order.
            for (int i = 0; i < threadCount; i++)
            {
                int index = i;
                ManualResetEventSlim shown = new();
                threads[i] = new Thread(() =>
                {
                    try
                    {
                        Form form = new() { Text = $"UI thread {index}" };
                        form.FormClosing += (sender, e) =>
                        {
                            closing.Enqueue((index, e.CloseReason));
                            if (index == cancellingIndex && Volatile.Read(ref allowClose) == 0)
                            {
                                e.Cancel = true;
                            }
                        };

                        form.FormClosed += (sender, e) => closed.Enqueue((index, e.CloseReason));
                        form.Shown += (sender, e) => shown.Set();
                        forms[index] = form;
                        Application.Run(form);

                        // Record what shutdown itself left behind before this test disposes the form.
                        handleCreatedAfterRun[index] = form.IsHandleCreated;
                        disposedAfterRun[index] = form.IsDisposed;
                        form.Dispose();
                    }
                    catch (Exception ex)
                    {
                        threadExceptions.Enqueue(ex);
                        shown.Set();
                    }
                });

                threads[i].SetApartmentState(ApartmentState.STA);
                threads[i].IsBackground = true;
                threads[i].Start();
                shown.Wait(s_timeout).Should().BeTrue();
                threadExceptions.Should().BeEmpty();
            }

            Application.OpenForms.Cast<Form>().Should().Equal(forms);

            CancelEventArgs args = new();
            forms[0].Invoke(() => Application.Exit(args));

            args.Cancel.Should().BeTrue();
            closing.Should().Equal(
                (2, CloseReason.ApplicationExitCall),
                (cancellingIndex, CloseReason.ApplicationExitCall));
            closed.Should().BeEmpty();
            Volatile.Read(ref applicationExitCount).Should().Be(0);
            Application.OpenForms.Cast<Form>().Should().Equal(forms);
            for (int i = 0; i < threadCount; i++)
            {
                Form form = forms[i];
                threads[i].IsAlive.Should().BeTrue();

                // Invoke only completes if the owning thread is still pumping messages.
                form.Invoke(() => !form.IsDisposed && form.IsHandleCreated && form.Visible).Should().BeTrue();
            }

            // Retrying without the cancellation closes the forms on every thread and clears a stale Cancel value.
            Volatile.Write(ref allowClose, 1);
            closing.Clear();
            args = new CancelEventArgs(cancel: true);
            forms[0].Invoke(() => Application.Exit(args));

            foreach (Thread thread in threads)
            {
                thread.Join(s_timeout).Should().BeTrue();
            }

            (int, CloseReason)[] expectedAll =
                [(2, CloseReason.ApplicationExitCall), (1, CloseReason.ApplicationExitCall), (0, CloseReason.ApplicationExitCall)];
            threadExceptions.Should().BeEmpty();
            args.Cancel.Should().BeFalse();
            closing.Should().Equal(expectedAll);
            closed.Should().Equal(expectedAll);
            Application.OpenForms.Count.Should().Be(0);
            handleCreatedAfterRun.Should().AllBeEquivalentTo(false);
            disposedAfterRun.Should().AllBeEquivalentTo(true);
        }).Dispose();
    }
}
