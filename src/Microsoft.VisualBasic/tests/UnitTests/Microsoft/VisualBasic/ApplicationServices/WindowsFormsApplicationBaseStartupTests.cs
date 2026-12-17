// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable enable

using System.Collections.ObjectModel;

namespace Microsoft.VisualBasic.ApplicationServices.Tests;

/// <summary>
///  Tests the Startup event without running a WinForms message loop.
/// </summary>
public class WindowsFormsApplicationBaseStartupTests
{
    [StaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Run_StartupSharesReadOnlyCommandLineAndHonorsCancellation(bool cancel)
    {
        // Two Startup subscribers see the same read-only arguments, and only uncanceled startup proceeds.
        string[] expected = ["--open", "two words", string.Empty];
        ReadOnlyCollection<string>? firstPayload = null;
        ReadOnlyCollection<string>? secondPayload = null;
        Exception? mutationError = null;
        bool? observedCancellation = null;

        SynchronizationContext? previousContext = SynchronizationContext.Current;
        try
        {
            StartupApplication app = new();
            app.Startup += (_, e) =>
            {
                firstPayload = e.CommandLine;
                var args = (IList<string>)firstPayload;
                mutationError = Record.Exception(() => { args[0] = "--changed"; });
                if (cancel)
                {
                    e.Cancel = true;
                }
            };
            app.Startup += (_, e) =>
            {
                secondPayload = e.CommandLine;
                observedCancellation = e.Cancel;
            };

            app.Run([.. expected]);

            Assert.IsType<NotSupportedException>(mutationError);
            Assert.Same(app.CommandLineArgs, firstPayload);
            Assert.Same(firstPayload, secondPayload);
            Assert.Equal<string>(expected, secondPayload);
            Assert.Equal(cancel, observedCancellation);
            int expectedContinuationCalls = cancel ? 0 : 1;
            Assert.Equal(expectedContinuationCalls, app.RunCalls);
            Assert.Equal(expectedContinuationCalls, app.CreateMainFormCalls);
            Assert.Equal(expectedContinuationCalls, app.ShutdownCalls);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previousContext);
        }
    }

    /// <summary>
    ///  Leaves Startup intact while replacing native initialization and the message loop.
    /// </summary>
    private sealed class StartupApplication() : WindowsFormsApplicationBase(AuthenticationMode.ApplicationDefined)
    {
        public int CreateMainFormCalls { get; private set; }

        public int RunCalls { get; private set; }

        public int ShutdownCalls { get; private set; }

        /// <inheritdoc/>
        protected override bool OnInitialize(ReadOnlyCollection<string> commandLineArgs) => true;

        /// <inheritdoc/>
        protected override void OnCreateMainForm() => CreateMainFormCalls++;

        /// <inheritdoc/>
        protected override void OnRun()
        {
            RunCalls++;

            // Model continuation into form creation without constructing a form or entering a message loop.
            OnCreateMainForm();
        }

        /// <inheritdoc/>
        protected override void OnShutdown() => ShutdownCalls++;
    }
}
