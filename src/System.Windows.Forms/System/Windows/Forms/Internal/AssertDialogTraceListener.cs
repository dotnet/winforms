// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text;

namespace System.Windows.Forms;

/// <summary>
///  A <see cref="DefaultTraceListener"/> that shows a dialog for failed assertions in interactive applications
///  instead of terminating the process silently when no debugger is attached.
/// </summary>
/// <remarks>
///  <para>
///   .NET Framework showed an Abort/Retry/Ignore dialog for failed <see cref="Debug.Assert(bool)"/> and
///   <see cref="Trace.Assert(bool)"/> calls. Modern .NET breaks into an attached debugger or calls
///   <see cref="Environment.FailFast(string)"/>. This listener replaces the stock <see cref="DefaultTraceListener"/>
///   in <see cref="Trace.Listeners"/> (keeping its name, position and settings) and, when no debugger is attached,
///   asks the user to debug or terminate the application. <see cref="AssertDialogInstaller"/> installs it.
///  </para>
///  <para>
///   The dialog never lets a failed assertion continue without a debugger: <see cref="Debug.Assert(bool)"/>,
///   <see cref="Debug.Fail(string)"/>, <see cref="Trace.Assert(bool)"/> and <see cref="Trace.Fail(string)"/> are
///   annotated as not returning, and code (including nullable flow analysis) relies on that. The only path that
///   returns is after a debugger is attached and the developer resumes from the break, which matches the
///   runtime's debugger-attached behavior.
///  </para>
///  <para>
///   The runtime calls <see cref="Fail(string, string)"/> while holding its global trace lock. To avoid
///   deadlocks and reentrancy, the dialog is a native message box shown on a dedicated thread that does not
///   trace and has no owner window, while the faulting thread waits without pumping messages. The runtime also
///   locks this listener (it is not thread safe) during <see cref="Fail(string, string)"/>, so assertions on
///   other threads wait until the dialog is closed. A nested assertion on the faulting thread (or a concurrent one
///   in a thread-safe derived listener) falls back to the stock behavior instead of showing another dialog.
///  </para>
/// </remarks>
internal class AssertDialogTraceListener : DefaultTraceListener
{
    // Mirrors the banner the runtime's DefaultTraceListener writes for failed assertions.
    private const string AssertBanner = "---- DEBUG ASSERTION FAILED ----";
    private const string AssertShortMessage = "---- Assert Short Message ----";
    private const string AssertLongMessage = "---- Assert Long Message ----";
    private const string ErrorSource = "Assertion Failed";
    private const string Ellipsis = "...";
    internal const int MaxDialogMessageLength = 1024;
    internal const int MaxDialogStackTraceLength = 2048;

    // 1 while an assertion dialog is shown, otherwise 0.
    private static int s_dialogShowing;

    /// <summary>
    ///  The outcome of the assertion dialog.
    /// </summary>
    internal enum AssertDialogResult
    {
        /// <summary>
        ///  The dialog could not be shown.
        /// </summary>
        Unavailable,

        /// <summary>
        ///  The user chose to terminate the application.
        /// </summary>
        Terminate,

        /// <summary>
        ///  The user chose to debug the application.
        /// </summary>
        Debug
    }

    /// <summary>
    ///  Replaces the stock <see cref="DefaultTraceListener"/> in <see cref="Trace.Listeners"/>.
    /// </summary>
    internal static bool TryInstall()
        => TryInstall(static () => Trace.Listeners, static () => new AssertDialogTraceListener());

    /// <summary>
    ///  Replaces the stock <see cref="DefaultTraceListener"/> in the collection returned by
    ///  <paramref name="getListeners"/> (normally <see cref="Trace.Listeners"/>) with a listener created by
    ///  <paramref name="createListener"/>.
    /// </summary>
    /// <returns>
    ///  <see langword="true"/> if the listener was installed; <see langword="false"/> if the trace configuration is
    ///  not the stock one (no exact <see cref="DefaultTraceListener"/>, assertion UI already disabled, or a listener
    ///  already installed).
    /// </returns>
    internal static bool TryInstall(
        Func<TraceListenerCollection> getListeners,
        Func<AssertDialogTraceListener> createListener)
    {
        try
        {
            // The first access to Trace.Listeners makes Debug.Assert route through the listeners, the same as any
            // other public use of Trace.
            TraceListenerCollection listeners = getListeners();

            DefaultTraceListener? stockListener = null;
            int index = -1;
            for (int i = 0; i < listeners.Count; i++)
            {
                TraceListener listener = listeners[i];
                if (listener is AssertDialogTraceListener)
                {
                    return false;
                }

                if (stockListener is null && listener.GetType() == typeof(DefaultTraceListener))
                {
                    stockListener = (DefaultTraceListener)listener;
                    index = i;
                }
            }

            if (stockListener is null || !stockListener.AssertUiEnabled)
            {
                return false;
            }

            AssertDialogTraceListener replacement = createListener();
            replacement.Name = stockListener.Name;
            replacement.LogFileName = stockListener.LogFileName;
            replacement.Filter = stockListener.Filter;
            replacement.TraceOutputOptions = stockListener.TraceOutputOptions;

            // Insert before removing so that there is never a moment without a listener that stops a failed
            // assertion. Both listeners are briefly present; that window is accepted because the replacement never
            // returns without a debugger, and removing by reference stays correct if the collection changes
            // concurrently (unlike replacing by index).
            listeners.Insert(index, replacement);
            listeners.Remove(stockListener);

            return true;
        }
        catch (Exception ex) when (!ex.IsCriticalException())
        {
            // Installation is best effort; the stock behavior remains in place.
            return false;
        }
    }

    /// <inheritdoc/>
    public override void Fail(string? message, string? detailMessage)
    {
        StackTrace? stackTrace = null;
        string stackTraceText;
        try
        {
            stackTrace = new StackTrace(fNeedFileInfo: true);
            stackTraceText = stackTrace.ToString();
        }
        catch (Exception)
        {
            // As in DefaultTraceListener, the stack trace is optional.
            stackTraceText = string.Empty;
        }

        WriteLine($"{AssertBanner}{Environment.NewLine}{AssertShortMessage}{Environment.NewLine}{message}{Environment.NewLine}{AssertLongMessage}{Environment.NewLine}{detailMessage}{Environment.NewLine}{stackTraceText}");

        if (!AssertUiEnabled)
        {
            return;
        }

        if (IsDebuggerAttached || Interlocked.CompareExchange(ref s_dialogShowing, 1, 0) != 0)
        {
            // Keep the immediate debugger break, and never cascade dialogs.
            FailWithoutDialog(message, detailMessage);
            return;
        }

        AssertDialogResult result;
        try
        {
            string dialogStackTrace = stackTrace is null ? string.Empty : GetDialogStackTrace(stackTrace);
            result = ShowDialog(GetDialogText(message, detailMessage, dialogStackTrace), GetDialogCaption());
        }
        catch (Exception)
        {
            // Any failure, including out of memory while creating the dialog thread, keeps the stock behavior
            // instead of throwing out of Debug.Assert.
            result = AssertDialogResult.Unavailable;
        }
        finally
        {
            Volatile.Write(ref s_dialogShowing, 0);
        }

        switch (result)
        {
            case AssertDialogResult.Debug when IsDebuggerAttached:
                BreakIntoDebugger();
                return;
            case AssertDialogResult.Unavailable:
                FailWithoutDialog(message, detailMessage);
                return;
            default:
                Terminate(GetFailFastMessage(message, detailMessage));
                return;
        }
    }

    /// <summary>
    ///  Gets a value indicating whether a debugger is attached to the process.
    /// </summary>
    internal virtual bool IsDebuggerAttached => Debugger.IsAttached;

    /// <summary>
    ///  Shows the assertion dialog without pumping messages on the calling thread.
    /// </summary>
    internal virtual AssertDialogResult ShowDialog(string text, string caption)
    {
        MESSAGEBOX_STYLE style = GetDialogStyle(IsRightToLeftResources());
        MESSAGEBOX_RESULT result = 0;
        using ManualResetEvent completed = new(initialState: false);

        // The dialog thread must not trace (the faulting thread holds the global trace lock) and must not have an
        // owner window (the owner's thread may be the blocked faulting thread).
        Thread thread = new(() =>
        {
            try
            {
                result = PInvoke.MessageBox(HWND.Null, text, caption, style);

                if (result == MESSAGEBOX_RESULT.IDRETRY && !Debugger.IsAttached)
                {
                    Debugger.Launch();
                }
            }
            catch (Exception)
            {
                // An exception escaping this thread would crash the process; report the dialog as unavailable so
                // that the faulting thread applies the stock behavior.
                result = 0;
            }
            finally
            {
                completed.Set();
            }
        })
        {
            IsBackground = true,
            Name = ErrorSource
        };

        thread.Start();

        // Thread.Join and WaitHandle.WaitOne pump COM and SendMessage calls on STA threads, which could reenter
        // the application on the faulting thread. Wait natively instead. The using declaration keeps the event
        // (and its handle) alive until the wait returns.
        PInvoke.WaitForSingleObject((HANDLE)completed.SafeWaitHandle.DangerousGetHandle(), PInvoke.INFINITE);

        return result switch
        {
            MESSAGEBOX_RESULT.IDRETRY => AssertDialogResult.Debug,
            MESSAGEBOX_RESULT.IDCANCEL => AssertDialogResult.Terminate,
            _ => AssertDialogResult.Unavailable
        };
    }

    /// <summary>
    ///  Breaks into the attached debugger.
    /// </summary>
    internal virtual void BreakIntoDebugger() => Debugger.Break();

    /// <summary>
    ///  Terminates the process.
    /// </summary>
    internal virtual void Terminate(string message) => Environment.FailFast(message);

    /// <summary>
    ///  Applies the runtime's stock behavior: break into an attached debugger, otherwise terminate the process.
    /// </summary>
    internal virtual void FailWithoutDialog(string? message, string? detailMessage)
    {
        if (IsDebuggerAttached)
        {
            BreakIntoDebugger();
            return;
        }

        Terminate(GetFailFastMessage(message, detailMessage));
    }

    /// <summary>
    ///  Gets the message box style. Terminate (Cancel) is the default button so that pressing Enter does not
    ///  launch a debugger.
    /// </summary>
    internal static MESSAGEBOX_STYLE GetDialogStyle(bool rightToLeft)
    {
        MESSAGEBOX_STYLE style = MESSAGEBOX_STYLE.MB_RETRYCANCEL
            | MESSAGEBOX_STYLE.MB_ICONERROR
            | MESSAGEBOX_STYLE.MB_DEFBUTTON2
            | MESSAGEBOX_STYLE.MB_SETFOREGROUND
            | MESSAGEBOX_STYLE.MB_TOPMOST;

        return rightToLeft ? style | MESSAGEBOX_STYLE.MB_RIGHT | MESSAGEBOX_STYLE.MB_RTLREADING : style;
    }

    /// <summary>
    ///  Builds the dialog text: the bounded message and detail, then the instructions (so that they stay visible),
    ///  then the bounded stack trace.
    /// </summary>
    internal static string GetDialogText(string? message, string? detailMessage, string stackTrace)
    {
        string instructions;
        try
        {
            instructions = SR.AssertDialogInstructions;
        }
        catch (Exception ex) when (!ex.IsCriticalException())
        {
            instructions = string.Empty;
        }

        string summary = string.IsNullOrEmpty(detailMessage)
            ? Truncate(message ?? string.Empty, MaxDialogMessageLength, atLineBoundary: false)
            : $"{Truncate(message ?? string.Empty, MaxDialogMessageLength, atLineBoundary: false)}{Environment.NewLine}{Truncate(detailMessage, MaxDialogMessageLength, atLineBoundary: false)}";

        StringBuilder text = new(summary);
        AppendSection(text, instructions);
        AppendSection(text, Truncate(stackTrace.TrimEnd(), MaxDialogStackTraceLength, atLineBoundary: true));
        return text.ToString();

        static void AppendSection(StringBuilder text, string section)
        {
            if (section.Length == 0)
            {
                return;
            }

            if (text.Length > 0)
            {
                text.Append(Environment.NewLine).Append(Environment.NewLine);
            }

            text.Append(section);
        }
    }

    /// <summary>
    ///  Formats <paramref name="stackTrace"/> without the leading frames of the assertion infrastructure
    ///  (the runtime's Debug and Trace implementation and this listener), so that the dialog starts at the code
    ///  that asserted.
    /// </summary>
    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2026:Members annotated with 'RequiresUnreferencedCodeAttribute' require dynamic access otherwise can break functionality when trimming application code",
        Justification = "Frames whose method metadata was trimmed are kept, which only makes the stack trace longer.")]
    internal static string GetDialogStackTrace(StackTrace stackTrace)
    {
        StackFrame[] frames = stackTrace.GetFrames();
        int first = 0;
        while (first < frames.Length - 1
            && frames[first].GetMethod()?.DeclaringType is Type type
            && IsAssertionInfrastructure(type))
        {
            first++;
        }

        return first == 0 ? stackTrace.ToString() : new StackTrace(frames[first..]).ToString();

        // Debug lives in CoreLib and Trace in System.Diagnostics.TraceSource. Only those assemblies are skipped, so
        // that application types in a System.Diagnostics namespace stay visible.
        static bool IsAssertionInfrastructure(Type type)
            => type.Assembly == typeof(Debug).Assembly
                || type.Assembly == typeof(Trace).Assembly
                || type.IsAssignableTo(typeof(AssertDialogTraceListener));
    }

    private static string Truncate(string text, int maxLength, bool atLineBoundary)
    {
        if (text.Length <= maxLength)
        {
            return text;
        }

        int length = maxLength;
        if (atLineBoundary)
        {
            int lineEnd = text.LastIndexOf('\n', maxLength - 1);
            if (lineEnd > 0)
            {
                length = lineEnd + 1;
            }
        }

        if (char.IsHighSurrogate(text[length - 1]))
        {
            // Don't split a surrogate pair.
            length--;
        }

        return $"{text[..length].TrimEnd()}{(atLineBoundary ? Environment.NewLine : string.Empty)}{Ellipsis}";
    }

    // The SR accessors are guarded because this code runs in a failing process under the runtime's global trace
    // lock; a resource lookup failure must not turn the assertion into a different exception.
    private static bool IsRightToLeftResources()
    {
        try
        {
            return SR.RTL != "RTL_False";
        }
        catch (Exception ex) when (!ex.IsCriticalException())
        {
            return false;
        }
    }

    private static string GetDialogCaption()
    {
        try
        {
            return SR.AssertDialogCaption;
        }
        catch (Exception ex) when (!ex.IsCriticalException())
        {
            return ErrorSource;
        }
    }

    private static string GetFailFastMessage(string? message, string? detailMessage)
        => string.IsNullOrEmpty(detailMessage)
            ? $"{ErrorSource}: {message}"
            : $"{ErrorSource}: {message}{Environment.NewLine}{detailMessage}";
}
