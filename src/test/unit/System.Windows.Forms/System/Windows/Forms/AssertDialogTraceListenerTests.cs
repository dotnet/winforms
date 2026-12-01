// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.CompilerServices;
using Microsoft.DotNet.RemoteExecutor;
using static System.Windows.Forms.AssertDialogTraceListener;

namespace System.Windows.Forms.Tests;

public class AssertDialogTraceListenerTests
{
    [Fact]
    public void Fail_NoDebugger_TerminateChosen_ShowsDialogThenTerminates()
    {
        TestListener listener = new() { Result = AssertDialogResult.Terminate };

        listener.Fail("short message", "detail message");

        listener.Calls.Should().Equal("ShowDialog", "Terminate");
        listener.DialogText.Should().Contain("short message").And.Contain("detail message")
            .And.Contain(SR.AssertDialogInstructions);
        listener.DialogCaption.Should().Be(SR.AssertDialogCaption);
        listener.TerminateMessages.Should().ContainSingle().Which.Should().Contain("short message").And.Contain("detail message");
    }

    [Fact]
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void Fail_DialogStackTrace_StartsAtAssertingCode()
    {
        TestListener listener = new() { Result = AssertDialogResult.Terminate };

        listener.Fail("message", null);

        string dialogText = listener.DialogText!;
        string stackTrace = dialogText[(dialogText.IndexOf(SR.AssertDialogInstructions, StringComparison.Ordinal) + SR.AssertDialogInstructions.Length)..].TrimStart();
        stackTrace.Should().NotContain($"{nameof(AssertDialogTraceListener)}.{nameof(AssertDialogTraceListener.Fail)}(");
        stackTrace.Split(Environment.NewLine)[0].Should().Contain(nameof(Fail_DialogStackTrace_StartsAtAssertingCode));
    }

    [Fact]
    public void Fail_DebugChosenAndDebuggerAttached_BreaksAndReturns()
    {
        TestListener listener = new() { Result = AssertDialogResult.Debug };
        listener.OnShowDialog = () => listener.DebuggerAttached = true;

        listener.Fail("message", null);

        listener.Calls.Should().Equal("ShowDialog", "Break");
    }

    [Fact]
    public void Fail_DebugChosenWithoutDebugger_Terminates()
    {
        // Debug.Assert and Trace.Assert must not return after a failure unless a debugger is attached.
        TestListener listener = new() { Result = AssertDialogResult.Debug };

        listener.Fail("message", null);

        listener.Calls.Should().Equal("ShowDialog", "Terminate");
    }

    [Fact]
    public void Fail_DebuggerAttached_BreaksWithoutDialog()
    {
        TestListener listener = new() { DebuggerAttached = true };

        listener.Fail("message", null);

        listener.Calls.Should().Equal("Break");
    }

    [Fact]
    public void Fail_DialogUnavailable_FallsBackToStockBehavior()
    {
        TestListener listener = new() { Result = AssertDialogResult.Unavailable };

        listener.Fail("message", null);

        listener.Calls.Should().Equal("ShowDialog", "Terminate");
    }

    [Fact]
    public void Fail_DialogThrows_FallsBackToStockBehaviorAndShowsDialogForNextAssertion()
    {
        // A critical exception (as from failed thread creation) must not escape Debug.Assert.
#pragma warning disable CA2201 // Do not raise reserved exception types
        TestListener listener = new() { OnShowDialog = () => throw new OutOfMemoryException() };
#pragma warning restore CA2201

        listener.Fail("first", null);

        listener.Calls.Should().Equal("ShowDialog", "Terminate");

        listener.OnShowDialog = null;
        listener.Result = AssertDialogResult.Terminate;

        listener.Fail("second", null);

        listener.Calls.Should().Equal("ShowDialog", "Terminate", "ShowDialog", "Terminate");
    }

    [Fact]
    public void Fail_AssertUiDisabled_DoesNotShowDialogOrTerminate()
    {
        TestListener listener = new() { AssertUiEnabled = false };

        listener.Fail("message", null);

        listener.Calls.Should().BeEmpty();
    }

    [Fact]
    public void Fail_ReentrantWhileDialogShown_DoesNotShowSecondDialog()
    {
        TestListener listener = new() { Result = AssertDialogResult.Terminate };
        listener.OnShowDialog = () => listener.Fail("nested", null);

        listener.Fail("outer", null);

        listener.Calls.Should().Equal("ShowDialog", "Terminate", "Terminate");
        listener.TerminateMessages[0].Should().Contain("nested");
        listener.TerminateMessages[1].Should().Contain("outer");
    }

    [Fact]
    public void Fail_OtherThreadWhileDialogShown_DoesNotShowSecondDialog()
    {
        // The runtime serializes Fail calls on this (non thread-safe) listener, so this calls Fail directly, as the
        // runtime would for a thread-safe derived listener.
        TestListener other = new() { Result = AssertDialogResult.Terminate };
        TestListener listener = new()
        {
            Result = AssertDialogResult.Terminate,
            OnShowDialog = () =>
            {
                Thread thread = new(() => other.Fail("other thread", null));
                thread.Start();
                thread.Join();
            }
        };

        listener.Fail("message", null);

        listener.Calls.Should().Equal("ShowDialog", "Terminate");
        other.Calls.Should().Equal("Terminate");
    }

    [Fact]
    public void Fail_AfterDialogClosed_ShowsDialogAgain()
    {
        TestListener listener = new() { Result = AssertDialogResult.Terminate };

        listener.Fail("first", null);
        listener.Fail("second", null);

        listener.Calls.Should().Equal("ShowDialog", "Terminate", "ShowDialog", "Terminate");
    }

    [Fact]
    public void GetDialogText_TruncatesBeforeSurrogatePair()
    {
        string message = $"{new string('m', MaxDialogMessageLength - 1)}\U0001F600tail";

        string text = GetDialogText(message, null, string.Empty);

        text.Should().StartWith($"{new string('m', MaxDialogMessageLength - 1)}...");
        text.Should().NotContain("\uD83D");
    }

    [Fact]
    public void GetDialogText_PutsInstructionsBeforeBoundedStackTrace()
    {
        string line = $"   at Frame{new string('x', 80)}";
        string stackTrace = string.Join(Environment.NewLine, Enumerable.Repeat(line, 100));

        string text = GetDialogText(new string('m', MaxDialogMessageLength + 10), "detail", stackTrace);

        string[] sections = text.Split($"{Environment.NewLine}{Environment.NewLine}");
        sections.Should().HaveCount(3);
        sections[0].Should().Be($"{new string('m', MaxDialogMessageLength)}...{Environment.NewLine}detail");
        sections[1].Should().Be(SR.AssertDialogInstructions);
        sections[2].Length.Should().BeLessThanOrEqualTo(MaxDialogStackTraceLength + Environment.NewLine.Length + 3);
        string[] stackLines = sections[2].Split(Environment.NewLine);
        stackLines[^1].Should().Be("...");
        stackLines[..^1].Should().OnlyContain(l => l == line);
    }

    [Fact]
    public void GetDialogText_NoDetailOrStackTrace_OmitsEmptySections()
    {
        GetDialogText("message", null, string.Empty)
            .Should().Be($"message{Environment.NewLine}{Environment.NewLine}{SR.AssertDialogInstructions}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GetDialogStyle_CancelIsDefaultAndRightToLeftIsApplied(bool rightToLeft)
    {
        MESSAGEBOX_STYLE style = GetDialogStyle(rightToLeft);

        style.HasFlag(MESSAGEBOX_STYLE.MB_RETRYCANCEL).Should().BeTrue();
        style.HasFlag(MESSAGEBOX_STYLE.MB_DEFBUTTON2).Should().BeTrue();
        style.HasFlag(MESSAGEBOX_STYLE.MB_RIGHT).Should().Be(rightToLeft);
        style.HasFlag(MESSAGEBOX_STYLE.MB_RTLREADING).Should().Be(rightToLeft);
    }

    [Fact]
    public void TryInstall_StockListener_ReplacesInPlaceAndKeepsOtherListeners()
    {
        TraceListenerCollection listeners = CreateListeners();
        DefaultTraceListener stock = listeners.OfType<DefaultTraceListener>().Single();
        stock.TraceOutputOptions = TraceOptions.ThreadId;
        EventTypeFilter filter = new(SourceLevels.Error);
        stock.Filter = filter;
        string logFileName = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.log");
        stock.LogFileName = logFileName;
        using TextWriterTraceListener custom = new(TextWriter.Null);
        listeners.Insert(0, custom);

        TryInstall(() => listeners, () => new TestListener()).Should().BeTrue();

        listeners.Count.Should().Be(2);
        listeners[0].Should().BeSameAs(custom);
        TestListener installed = listeners[1].Should().BeOfType<TestListener>().Subject;
        installed.Name.Should().Be("Default");
        installed.TraceOutputOptions.Should().Be(TraceOptions.ThreadId);
        installed.Filter.Should().BeSameAs(filter);
        installed.LogFileName.Should().Be(logFileName);
    }

    [Fact]
    public void TryInstall_AlreadyInstalled_DoesNothing()
    {
        TraceListenerCollection listeners = CreateListeners();
        TryInstall(() => listeners, () => new TestListener()).Should().BeTrue();
        TraceListener installed = listeners[0];

        // Another stock listener added later (for example, by another framework) is left alone.
        listeners.Add(new DefaultTraceListener());

        TryInstall(() => listeners, () => new TestListener()).Should().BeFalse();

        listeners.Count.Should().Be(2);
        listeners[0].Should().BeSameAs(installed);
        listeners[1].Should().BeOfType<DefaultTraceListener>();
    }

    [Fact]
    public void TryInstall_AssertUiDisabled_DoesNothing()
    {
        TraceListenerCollection listeners = CreateListeners();
        DefaultTraceListener stock = listeners.OfType<DefaultTraceListener>().Single();
        stock.AssertUiEnabled = false;

        TryInstall(() => listeners, () => new TestListener()).Should().BeFalse();

        listeners.Cast<TraceListener>().Should().Equal(stock);
    }

    [Fact]
    public void TryInstall_CustomListenersOnly_DoesNothing()
    {
        TraceListenerCollection listeners = CreateListeners();
        listeners.Clear();
        CustomDefaultTraceListener derived = new();
        listeners.Add(derived);

        TryInstall(() => listeners, () => new TestListener()).Should().BeFalse();

        listeners.Cast<TraceListener>().Should().Equal(derived);
    }

    [Theory]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    public void AssertDialogInstaller_ShouldInstall_ChecksSwitchBeforeUserInteractive(bool switchEnabled, bool userInteractive, bool expected)
    {
        using ShowAssertDialogScope scope = new(switchEnabled);
        bool userInteractiveChecked = false;

        AssertDialogInstaller.ShouldInstall(() =>
        {
            userInteractiveChecked = true;
            return userInteractive;
        }).Should().Be(expected);

        userInteractiveChecked.Should().Be(switchEnabled);
    }

    [Fact]
    public void ShowAssertDialog_DefaultValue_IsTrue()
    {
        // The switch defaults to true for .NET 12+ applications.
        ShowAssertDialogScope.GetDefaultValue().Should().BeTrue();
    }

    [Theory]
    [InlineData(nameof(Application.EnableVisualStyles))]
    [InlineData(nameof(Application.SetCompatibleTextRenderingDefault))]
    [InlineData(nameof(Application.SetHighDpiMode))]
    public void Application_StartupMethod_StockTraceConfiguration_InstallsListener(string method)
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(static (string method) =>
        {
            // The switch default depends on the entry assembly's target framework, which is the remote executor host
            // here, and the test module initializer opts out, so set it explicitly.
            AppContext.SetSwitch(WinFormsAppContextSwitchNames.ShowAssertDialog, true);
            DefaultTraceListener stock = RestoreStockTraceConfiguration();

            switch (method)
            {
                case nameof(Application.EnableVisualStyles):
                    Application.EnableVisualStyles();
                    break;
                case nameof(Application.SetCompatibleTextRenderingDefault):
                    Application.SetCompatibleTextRenderingDefault(false);
                    break;
                case nameof(Application.SetHighDpiMode):
                    Application.SetHighDpiMode(HighDpiMode.SystemAware);
                    break;
            }

            if (Environment.UserInteractive)
            {
                Trace.Listeners.Contains(stock).Should().BeFalse();
                Trace.Listeners.OfType<AssertDialogTraceListener>().Should().ContainSingle()
                    .Which.Name.Should().Be("Default");
            }
            else
            {
                Trace.Listeners.Cast<TraceListener>().Should().Equal(stock);
            }

            // Installation is attempted once per process.
            Trace.Listeners.Clear();
            Trace.Listeners.Add(stock);
            Application.EnableVisualStyles();
            Trace.Listeners.Cast<TraceListener>().Should().Equal(stock);
        }, method);
    }

    [Fact]
    public void Application_Run_StockTraceConfiguration_InstallsListener()
    {
        // Applications that call none of the configuration methods still get the dialog once the message loop starts.
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(static () =>
        {
            AppContext.SetSwitch(WinFormsAppContextSwitchNames.ShowAssertDialog, true);
            DefaultTraceListener stock = RestoreStockTraceConfiguration();

            using ApplicationContext context = new();
            Application.Idle += (sender, e) => context.ExitThread();
            Application.Run(context);

            if (Environment.UserInteractive)
            {
                Trace.Listeners.Contains(stock).Should().BeFalse();
                Trace.Listeners.OfType<AssertDialogTraceListener>().Should().ContainSingle();
            }
            else
            {
                Trace.Listeners.Cast<TraceListener>().Should().Equal(stock);
            }
        });
    }

    [Fact]
    public void Form_ShowDialog_StockTraceConfiguration_InstallsListener()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(static () =>
        {
            AppContext.SetSwitch(WinFormsAppContextSwitchNames.ShowAssertDialog, true);
            DefaultTraceListener stock = RestoreStockTraceConfiguration();

            using Form form = new() { ShowInTaskbar = false, Opacity = 0 };
            form.Shown += (sender, e) => form.Close();
            form.ShowDialog();

            if (Environment.UserInteractive)
            {
                Trace.Listeners.Contains(stock).Should().BeFalse();
                Trace.Listeners.OfType<AssertDialogTraceListener>().Should().ContainSingle();
            }
            else
            {
                Trace.Listeners.Cast<TraceListener>().Should().Equal(stock);
            }
        });
    }

    [Fact]
    public void Control_Ctor_DoesNotInstallListener()
    {
        // Only the Application startup methods install the listener, so that processes that merely create controls
        // (test hosts, designers, scripting hosts) keep the runtime behavior.
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(static () =>
        {
            AppContext.SetSwitch(WinFormsAppContextSwitchNames.ShowAssertDialog, true);
            DefaultTraceListener stock = RestoreStockTraceConfiguration();

            using Form form = new();
            using Control control = new();

            Trace.Listeners.Cast<TraceListener>().Should().Equal(stock);
        });
    }

    [Fact]
    public void Application_EnableVisualStyles_OptedOut_KeepsStockListener()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(static () =>
        {
            AppContext.SetSwitch(WinFormsAppContextSwitchNames.ShowAssertDialog, false);
            DefaultTraceListener stock = RestoreStockTraceConfiguration();

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetHighDpiMode(HighDpiMode.SystemAware);

            Trace.Listeners.Cast<TraceListener>().Should().Equal(stock);
        });
    }

    [Fact]
    public void InstalledListener_FailedAssertion_ReachesDialogThroughRuntime()
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(static () =>
        {
            RestoreStockTraceConfiguration();
            TestListener listener = new() { Result = AssertDialogResult.Terminate };
            TryInstall(static () => Trace.Listeners, () => listener).Should().BeTrue();

            Trace.Assert(false, "trace assert message");

            listener.Calls.Should().Equal("ShowDialog", "Terminate");
            listener.DialogText.Should().Contain("trace assert message");
            listener.TerminateMessages.Should().ContainSingle().Which.Should().Contain("trace assert message");

#if DEBUG
            // Debug.Fail is compiled only into Debug builds of the calling assembly.
            Debug.Fail("debug fail message");

            listener.Calls.Should().Equal("ShowDialog", "Terminate", "ShowDialog", "Terminate");
            listener.TerminateMessages[1].Should().Contain("debug fail message");

            // The Debug, Trace and listener frames are skipped, so the dialog starts at the asserting code.
            string dialogText = listener.DialogText!;
            string stackTrace = dialogText[(dialogText.IndexOf(SR.AssertDialogInstructions, StringComparison.Ordinal) + SR.AssertDialogInstructions.Length)..].TrimStart();
            stackTrace.Split(Environment.NewLine)[0].Should().Contain(nameof(InstalledListener_FailedAssertion_ReachesDialogThroughRuntime));
#endif
        });
    }

    private static DefaultTraceListener RestoreStockTraceConfiguration()
    {
        // The test module initializers replace the stock listener (so that test assertions never reach a dialog) and
        // already attempted the one-time installation through EnableVisualStyles.
        DefaultTraceListener stock = new();
        Trace.Listeners.Clear();
        Trace.Listeners.Add(stock);
        typeof(AssertDialogInstaller).TestAccessor.Dynamic.s_installAttempted = 0;
        return stock;
    }

    private static TraceListenerCollection CreateListeners()
    {
        // A new TraceSource gets its own collection containing a stock DefaultTraceListener, which keeps these tests
        // isolated from the process-wide Trace.Listeners.
        TraceListenerCollection listeners = new TraceSource(Guid.NewGuid().ToString()).Listeners;
        listeners.Cast<TraceListener>().Should().ContainSingle().Which.Should().BeOfType<DefaultTraceListener>();
        return listeners;
    }

    private class CustomDefaultTraceListener : DefaultTraceListener
    {
    }

    private class TestListener : AssertDialogTraceListener
    {
        public List<string> Calls { get; } = [];
        public bool DebuggerAttached { get; set; }
        public AssertDialogResult Result { get; set; }
        public Action? OnShowDialog { get; set; }
        public string? DialogText { get; private set; }
        public string? DialogCaption { get; private set; }
        public List<string> TerminateMessages { get; } = [];

        internal override bool IsDebuggerAttached => DebuggerAttached;

        internal override AssertDialogResult ShowDialog(string text, string caption)
        {
            Calls.Add("ShowDialog");
            DialogText = text;
            DialogCaption = caption;
            OnShowDialog?.Invoke();
            return Result;
        }

        internal override void BreakIntoDebugger() => Calls.Add("Break");

        internal override void Terminate(string message)
        {
            Calls.Add("Terminate");
            TerminateMessages.Add(message);
        }
    }
}
