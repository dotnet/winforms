// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.ExceptionServices;
using Microsoft.DotNet.RemoteExecutor;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests canceling and completing the close of an unowned modal dialog in an isolated process.
/// </summary>
public class FormShowDialogCloseTests
{
    // Scenario: canceling a modal close, requested through Close or by setting DialogResult, keeps the dialog
    // open; a later request closes it once and ShowDialog returns without disposing the dialog.
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Form_ShowDialog_CloseCanceled_KeepsDialogOpenAndLaterCloseReturnsWithoutDisposing(
        bool closeWithDialogResult,
        bool cancelInLegacyClosing)
        => RemoteExecutor.Invoke(
            static (closeWithDialogResult, cancelInLegacyClosing) => RunOnStaThread(
                () => CanceledCloseCore(bool.Parse(closeWithDialogResult), bool.Parse(cancelInLegacyClosing))),
            closeWithDialogResult.ToString(),
            cancelInLegacyClosing.ToString(),
            new RemoteInvokeOptions { TimeOut = 60_000 }).Dispose();

    private static void CanceledCloseCore(bool closeWithDialogResult, bool cancelInLegacyClosing)
    {
        // A cancellation from the legacy Closing event is seen by FormClosing. Canceling resets DialogResult
        // and leaves the dialog shown; the accepted request raises the closed events once.
        using Form dialog = new() { ShowInTaskbar = false };
        List<object?> senders = [];
        List<string> events = TrackCloseEvents(dialog, senders);
        bool cancel = true;
        if (cancelInLegacyClosing)
        {
#pragma warning disable WFDEV004 // Type or member is obsolete - compat
            dialog.Closing += (_, e) => e.Cancel |= cancel;
#pragma warning restore WFDEV004
        }
        else
        {
            dialog.FormClosing += (_, e) => e.Cancel |= cancel;
        }

        using Timer timer = new() { Interval = 10 };
        int ticks = 0;
        bool visibleAfterCanceledClose = false;
        bool disposedAfterCanceledClose = true;
        DialogResult resultAfterCanceledClose = DialogResult.Abort;
        List<string> eventsAfterCanceledClose = [];

        // Each request runs in its own timer message so the modal loop checks the dialog in between.
        timer.Tick += (_, _) =>
        {
            ticks++;
            switch (ticks)
            {
                case 1:
                    RequestClose();
                    break;
                case 2:
                    visibleAfterCanceledClose = dialog.Visible;
                    disposedAfterCanceledClose = dialog.IsDisposed;
                    resultAfterCanceledClose = dialog.DialogResult;
                    eventsAfterCanceledClose = [.. events];
                    cancel = false;
                    RequestClose();
                    break;
                default:
                    timer.Stop();
                    break;
            }
        };

        dialog.Shown += (_, _) => timer.Start();

        // If the dialog never closes but its loop still pumps, hiding it ends the modal loop so the failure is
        // reported. A loop that stops pumping is bounded by the thread join and the remote process timeout.
        using Timer watchdog = new() { Interval = 10_000 };
        bool timedOut = false;
        watchdog.Tick += (_, _) =>
        {
            watchdog.Stop();
            timedOut = true;
            cancel = false;
            dialog.Hide();
        };

        DialogResult result;
        watchdog.Start();
        try
        {
            result = dialog.ShowDialog();
        }
        finally
        {
            watchdog.Stop();
            timer.Stop();
        }

        CloseReason reason = closeWithDialogResult ? CloseReason.None : CloseReason.UserClosing;
        string[] canceledClose = [$"Closing:{reason}:False", $"FormClosing:{reason}:{cancelInLegacyClosing}"];
        string[] acceptedClose = [$"Closing:{reason}:False", $"FormClosing:{reason}:False"];
        Assert.False(timedOut);
        Assert.Equal(2, ticks);
        Assert.True(visibleAfterCanceledClose);
        Assert.False(disposedAfterCanceledClose);
        Assert.Equal(DialogResult.None, resultAfterCanceledClose);
        Assert.Equal(canceledClose, eventsAfterCanceledClose);
        Assert.Equal(
            [.. canceledClose, .. acceptedClose, $"Closed:{reason}", $"FormClosed:{reason}"],
            events);
        Assert.All(senders, sender => Assert.Same(dialog, sender));

        DialogResult expectedResult = closeWithDialogResult ? DialogResult.OK : DialogResult.Cancel;
        Assert.Equal(expectedResult, result);
        Assert.Equal(expectedResult, dialog.DialogResult);
        Assert.False(dialog.IsDisposed);
        Assert.False(dialog.IsHandleCreated);
        Assert.False(dialog.Visible);

        void RequestClose()
        {
            if (closeWithDialogResult)
            {
                dialog.DialogResult = DialogResult.OK;
            }
            else
            {
                dialog.Close();
            }
        }
    }

    // Records the close notifications in the order they are raised, with each closing event's reason and the
    // cancellation value it received, followed by disposal.
    private static List<string> TrackCloseEvents(Form form, List<object?> senders)
    {
        List<string> events = [];
#pragma warning disable WFDEV004 // Type or member is obsolete - compat
        form.Closing += (sender, e) =>
        {
            senders.Add(sender);
            events.Add($"Closing:{((FormClosingEventArgs)e).CloseReason}:{e.Cancel}");
        };
        form.Closed += (sender, e) =>
        {
            senders.Add(sender);
            events.Add($"Closed:{((FormClosedEventArgs)e).CloseReason}");
        };
#pragma warning restore WFDEV004
        form.FormClosing += (sender, e) =>
        {
            senders.Add(sender);
            events.Add($"FormClosing:{e.CloseReason}:{e.Cancel}");
        };
        form.FormClosed += (sender, e) =>
        {
            senders.Add(sender);
            events.Add($"FormClosed:{e.CloseReason}");
        };
        form.Disposed += (_, _) => events.Add("Disposed");

        return events;
    }

    private static void RunOnStaThread(Action action)
    {
        Exception? failure = null;
        Thread thread = new(() =>
        {
            failure = Record.Exception(() =>
            {
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                action();
            });
        })
        {
            IsBackground = true
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "The modal dialog thread did not finish.");
        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }
}
