// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.CompilerServices;

namespace System.Windows.Forms;

/// <summary>
///  Installs the <see cref="AssertDialogTraceListener"/> once per process from the <see cref="Application"/>
///  startup methods.
/// </summary>
/// <remarks>
///  <para>
///   This type intentionally does not reference <see cref="AssertDialogTraceListener"/> or other trace types until
///   the opt-out switch and <see cref="Environment.UserInteractive"/> checks pass, so that applications that do not
///   get the dialog do not load System.Diagnostics.TraceSource.
///  </para>
/// </remarks>
internal static class AssertDialogInstaller
{
    private static int s_installAttempted;

    /// <summary>
    ///  Installs the listener once per process, if the application did not opt out and is interactive.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void EnsureInstalled()
    {
        if (Volatile.Read(ref s_installAttempted) == 0)
        {
            EnsureInstalledSlow();
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void EnsureInstalledSlow()
    {
        // No lock is held while installing: the runtime takes its global trace lock while changing Trace.Listeners.
        if (Interlocked.Exchange(ref s_installAttempted, 1) == 0
            && ShouldInstall(static () => Environment.UserInteractive))
        {
            Install();
        }
    }

    /// <summary>
    ///  Determines whether the listener should be installed.
    /// </summary>
    /// <remarks>
    ///  <para>
    ///   The cached switch is checked first, so opted-out applications skip <paramref name="isUserInteractive"/>.
    ///  </para>
    /// </remarks>
    internal static bool ShouldInstall(Func<bool> isUserInteractive)
        => AppContextSwitches.ShowAssertDialog && isUserInteractive();

    // Kept separate so that compiling the callers does not load the trace listener types. The lambdas that reference
    // trace types live in AssertDialogTraceListener, so this type's closure class does not reference them either.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Install() => AssertDialogTraceListener.TryInstall();
}
