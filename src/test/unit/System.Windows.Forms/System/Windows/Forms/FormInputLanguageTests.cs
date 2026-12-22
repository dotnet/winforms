// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

// These tests route synthetic WM_INPUTLANGCHANGEREQUEST/WM_INPUTLANGCHANGE messages through the protected
// WndProc of handle-less forms and controls. DefWndProc is overridden to record the message instead of reaching
// the native default window procedure, so no keyboard layout is ever activated. Only layouts reported by
// InputLanguage.InstalledInputLanguages are used as message payloads.
public class FormInputLanguageTests
{
    private const int INPUTLANGCHANGE_SYSCHARSET = 0x0001;
    private const int INPUTLANGCHANGE_FORWARD = 0x0002;
    private const int INPUTLANGCHANGE_BACKWARD = 0x0004;

    // Scenario: a language change request sent to a form raises InputLanguageChanging with the requested
    // installed layout and the system character set flag, and then lets the default window procedure apply it.
    [WinFormsTheory]
    [InlineData(0, false)]
    [InlineData(INPUTLANGCHANGE_SYSCHARSET, true)]
    [InlineData(INPUTLANGCHANGE_FORWARD, true)]
    [InlineData(INPUTLANGCHANGE_BACKWARD, true)]
    public void Form_WndProc_InputLangChangeRequest_RaisesInputLanguageChangingWithRequestedLayout(int flags, bool expectedSysCharSet)
    {
        foreach (InputLanguage installed in GetInstalledInputLanguages())
        {
            using RecordingForm form = new();
            List<(object? Sender, InputLanguageChangingEventArgs Args, bool CancelOnEntry)> calls = [];
            form.InputLanguageChanging += (sender, e) => calls.Add((sender, e, e.Cancel));
            int changedCount = 0;
            form.InputLanguageChanged += (sender, e) => changedCount++;

            Message sent = Message.Create(IntPtr.Zero, (int)PInvokeCore.WM_INPUTLANGCHANGEREQUEST, flags, installed.Handle);
            Message m = sent;
            form.ProcessMessage(ref m);

            var call = Assert.Single(calls);
            Assert.Same(form, call.Sender);
            Assert.False(call.CancelOnEntry);
            AssertRequestedLayout(installed, call.Args.InputLanguage);
            Assert.Equal(installed.Culture, call.Args.Culture);
            Assert.Equal(expectedSysCharSet, call.Args.SysCharSet);
            Assert.False(call.Args.Cancel);
            Assert.Equal(0, changedCount);

            AssertForwardedToDefWndProc(form, sent);
            Assert.False(form.IsHandleCreated);
        }
    }

    // Scenario: canceling InputLanguageChanging blocks the language switch, so the request must not reach the
    // default window procedure and the message result must report that the request was handled (zero).
    [WinFormsFact]
    public void Form_WndProc_InputLangChangeRequest_Canceled_SuppressesDefWndProcAndReturnsZero()
    {
        foreach (InputLanguage installed in GetInstalledInputLanguages())
        {
            using RecordingForm form = new();
            int callCount = 0;
            form.InputLanguageChanging += (sender, e) =>
            {
                callCount++;
                AssertRequestedLayout(installed, e.InputLanguage);
                e.Cancel = true;
            };
            int changedCount = 0;
            form.InputLanguageChanged += (sender, e) => changedCount++;

            Message m = Message.Create(IntPtr.Zero, (int)PInvokeCore.WM_INPUTLANGCHANGEREQUEST, INPUTLANGCHANGE_SYSCHARSET, installed.Handle);
            m.Result = 1;
            form.ProcessMessage(ref m);

            Assert.Equal(1, callCount);
            Assert.Equal(0, changedCount);
            Assert.Empty(form.DefWndProcMessages);
            Assert.Equal(IntPtr.Zero, m.Result);
            Assert.False(form.IsHandleCreated);
        }
    }

    // Scenario: when several handlers are attached, the cancellation decision is the state left by the last
    // handler; a later handler that clears Cancel lets the request through to the default window procedure.
    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Form_WndProc_InputLangChangeRequest_MultipleHandlers_LastCancelValueWins(bool firstCancel, bool lastCancel)
    {
        InputLanguage installed = GetInstalledInputLanguages()[0];
        using RecordingForm form = new();
        List<bool> cancelOnEntry = [];
        form.InputLanguageChanging += (sender, e) =>
        {
            cancelOnEntry.Add(e.Cancel);
            e.Cancel = firstCancel;
        };
        form.InputLanguageChanging += (sender, e) =>
        {
            cancelOnEntry.Add(e.Cancel);
            e.Cancel = lastCancel;
        };
        int changedCount = 0;
        form.InputLanguageChanged += (sender, e) => changedCount++;

        Message sent = Message.Create(IntPtr.Zero, (int)PInvokeCore.WM_INPUTLANGCHANGEREQUEST, 0, installed.Handle);
        sent.Result = 1;
        Message m = sent;
        form.ProcessMessage(ref m);

        Assert.Equal(new[] { false, firstCancel }, cancelOnEntry);
        Assert.Equal(0, changedCount);
        if (lastCancel)
        {
            Assert.Empty(form.DefWndProcMessages);
            Assert.Equal(IntPtr.Zero, m.Result);
        }
        else
        {
            AssertForwardedToDefWndProc(form, sent);
        }

        Assert.False(form.IsHandleCreated);
    }

    // Scenario: a language change request received by a child control (the focused window in practice) is
    // forwarded to the containing form's InputLanguageChanging event, and the form's cancellation decision
    // controls whether the child's default window procedure runs.
    [WinFormsTheory]
    [BoolData]
    public void Control_WndProc_InputLangChangeRequest_ForwardsToContainingForm(bool cancel)
    {
        InputLanguage installed = GetInstalledInputLanguages()[0];
        using RecordingForm form = new();
        using Panel panel = new();
        using RecordingControl child = new();
        panel.Controls.Add(child);
        form.Controls.Add(panel);

        List<(object? Sender, InputLanguageChangingEventArgs Args)> calls = [];
        form.InputLanguageChanging += (sender, e) =>
        {
            calls.Add((sender, e));
            e.Cancel = cancel;
        };
        int changedCount = 0;
        form.InputLanguageChanged += (sender, e) => changedCount++;

        Message sent = Message.Create(IntPtr.Zero, (int)PInvokeCore.WM_INPUTLANGCHANGEREQUEST, INPUTLANGCHANGE_FORWARD, installed.Handle);
        sent.Result = 1;
        Message m = sent;
        child.ProcessMessage(ref m);

        var call = Assert.Single(calls);
        Assert.Same(form, call.Sender);
        AssertRequestedLayout(installed, call.Args.InputLanguage);
        Assert.True(call.Args.SysCharSet);
        Assert.Equal(0, changedCount);

        Assert.Empty(form.DefWndProcMessages);
        if (cancel)
        {
            Assert.Empty(child.DefWndProcMessages);
            Assert.Equal(IntPtr.Zero, m.Result);
        }
        else
        {
            AssertForwardedToDefWndProc(child, sent);
        }

        Assert.False(form.IsHandleCreated);
        Assert.False(child.IsHandleCreated);
    }

    // Scenario: a control that is not hosted on a form has no InputLanguageChanging subscriber to consult,
    // so a language change request always proceeds to its default window procedure.
    [WinFormsFact]
    public void Control_WndProc_InputLangChangeRequest_WithoutForm_CallsDefWndProc()
    {
        InputLanguage installed = GetInstalledInputLanguages()[0];
        using RecordingControl control = new();

        Message sent = Message.Create(IntPtr.Zero, (int)PInvokeCore.WM_INPUTLANGCHANGEREQUEST, INPUTLANGCHANGE_SYSCHARSET, installed.Handle);
        Message m = sent;
        control.ProcessMessage(ref m);

        Assert.Null(control.FindForm());
        AssertForwardedToDefWndProc(control, sent);
        Assert.False(control.IsHandleCreated);
    }

    // Scenario: an applied language change notification sent to a form raises InputLanguageChanged with the
    // applied installed layout and the character set taken from the low byte of wParam, and always reaches the
    // default window procedure.
    [WinFormsTheory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(128, 128)]
    [InlineData(255, 255)]
    [InlineData(0x0101, 1)]
    public void Form_WndProc_InputLangChange_RaisesInputLanguageChangedWithAppliedLayout(int charSetParam, int expectedCharSet)
    {
        foreach (InputLanguage installed in GetInstalledInputLanguages())
        {
            RunWithPropagatingImeModeRestored(() =>
            {
                using RecordingForm form = new();
                List<(object? Sender, InputLanguageChangedEventArgs Args)> calls = [];
                form.InputLanguageChanged += (sender, e) => calls.Add((sender, e));
                int changingCount = 0;
                form.InputLanguageChanging += (sender, e) => changingCount++;

                Message sent = Message.Create(IntPtr.Zero, (int)PInvokeCore.WM_INPUTLANGCHANGE, charSetParam, installed.Handle);
                Message m = sent;
                form.ProcessMessage(ref m);

                var call = Assert.Single(calls);
                Assert.Same(form, call.Sender);
                AssertRequestedLayout(installed, call.Args.InputLanguage);
                Assert.Equal(installed.Culture, call.Args.Culture);
                Assert.Equal((byte)expectedCharSet, call.Args.CharSet);
                Assert.Equal(0, changingCount);

                AssertForwardedToDefWndProc(form, sent);
                Assert.False(form.IsHandleCreated);
            });
        }
    }

    // Scenario: an applied language change notification received by a child control is forwarded to the
    // containing form's InputLanguageChanged event, and the child still runs its default window procedure.
    // When the thread's current layout has no IME conversion table, the notification also resets the shared
    // propagating IME mode to Off so a later IME reattach starts in direct input.
    [WinFormsFact]
    public void Control_WndProc_InputLangChange_ForwardsToContainingFormAndUpdatesPropagatingImeMode()
    {
        InputLanguage installed = GetInstalledInputLanguages()[0];

        RunWithPropagatingImeModeRestored(() =>
        {
            using RecordingForm form = new();
            using RecordingControl child = new();
            form.Controls.Add(child);

            List<(object? Sender, InputLanguageChangedEventArgs Args)> calls = [];
            form.InputLanguageChanged += (sender, e) => calls.Add((sender, e));
            int changingCount = 0;
            form.InputLanguageChanging += (sender, e) => changingCount++;

            // Mark the shared value as uninitialized so the effect of the notification is observable.
            typeof(Control).TestAccessor.Dynamic.s_propagatingImeMode = ImeMode.Inherit;
            bool imeUnsupported = ImeModeConversion.InputLanguageTable == ImeModeConversion.UnsupportedTable;

            Message sent = Message.Create(IntPtr.Zero, (int)PInvokeCore.WM_INPUTLANGCHANGE, 1, installed.Handle);
            Message m = sent;
            child.ProcessMessage(ref m);

            var call = Assert.Single(calls);
            Assert.Same(form, call.Sender);
            AssertRequestedLayout(installed, call.Args.InputLanguage);
            Assert.Equal((byte)1, call.Args.CharSet);
            Assert.Equal(0, changingCount);

            Assert.Empty(form.DefWndProcMessages);
            AssertForwardedToDefWndProc(child, sent);

            ImeMode propagatingImeMode = typeof(Control).TestAccessor.Dynamic.s_propagatingImeMode;
            Assert.Equal(imeUnsupported ? ImeMode.Off : ImeMode.Inherit, propagatingImeMode);

            Assert.False(form.IsHandleCreated);
            Assert.False(child.IsHandleCreated);
        });
    }

    // Scenario: removing the form's input language handlers stops both events from being raised, while the
    // messages still reach the default window procedure unchanged.
    [WinFormsFact]
    public void Form_WndProc_InputLanguageMessages_RemovedHandlers_NotRaised()
    {
        InputLanguage installed = GetInstalledInputLanguages()[0];

        RunWithPropagatingImeModeRestored(() =>
        {
            using RecordingForm form = new();
            int changingCount = 0;
            int changedCount = 0;
            InputLanguageChangingEventHandler changingHandler = (sender, e) =>
            {
                changingCount++;
                e.Cancel = true;
            };
            InputLanguageChangedEventHandler changedHandler = (sender, e) => changedCount++;
            form.InputLanguageChanging += changingHandler;
            form.InputLanguageChanged += changedHandler;
            form.InputLanguageChanging -= changingHandler;
            form.InputLanguageChanged -= changedHandler;

            Message request = Message.Create(IntPtr.Zero, (int)PInvokeCore.WM_INPUTLANGCHANGEREQUEST, INPUTLANGCHANGE_SYSCHARSET, installed.Handle);
            Message m = request;
            form.ProcessMessage(ref m);
            Message change = Message.Create(IntPtr.Zero, (int)PInvokeCore.WM_INPUTLANGCHANGE, 1, installed.Handle);
            m = change;
            form.ProcessMessage(ref m);

            Assert.Equal(0, changingCount);
            Assert.Equal(0, changedCount);
            Assert.Equal(2, form.DefWndProcMessages.Count);
            AssertSameMessage(request, form.DefWndProcMessages[0]);
            AssertSameMessage(change, form.DefWndProcMessages[1]);
            Assert.False(form.IsHandleCreated);
        });
    }

    private static InputLanguage[] GetInstalledInputLanguages()
    {
        InputLanguageCollection installed = InputLanguage.InstalledInputLanguages;
        Assert.NotEmpty(installed);

        InputLanguage[] languages = new InputLanguage[installed.Count];
        installed.CopyTo(languages, 0);
        return languages;
    }

    private static void AssertRequestedLayout(InputLanguage expected, InputLanguage actual)
    {
        Assert.Equal(expected, actual);
        Assert.Equal(expected.Handle, actual.Handle);
        Assert.Equal(expected.Culture, actual.Culture);
        Assert.Equal(expected.LayoutName, actual.LayoutName);
    }

    private static void AssertForwardedToDefWndProc(IRecordingDefWndProc target, Message expected)
    {
        Message forwarded = Assert.Single(target.DefWndProcMessages);
        AssertSameMessage(expected, forwarded);
    }

    private static void AssertSameMessage(Message expected, Message actual)
    {
        Assert.Equal(expected.HWnd, actual.HWnd);
        Assert.Equal(expected.Msg, actual.Msg);
        Assert.Equal(expected.WParam, actual.WParam);
        Assert.Equal(expected.LParam, actual.LParam);
    }

    // WM_INPUTLANGCHANGE writes the process-wide propagating IME mode, so restore it for other tests.
    private static void RunWithPropagatingImeModeRestored(Action action)
    {
        ImeMode original = typeof(Control).TestAccessor.Dynamic.s_propagatingImeMode;
        try
        {
            action();
        }
        finally
        {
            typeof(Control).TestAccessor.Dynamic.s_propagatingImeMode = original;
        }
    }

    private interface IRecordingDefWndProc
    {
        List<Message> DefWndProcMessages { get; }
    }

    private class RecordingForm : Form, IRecordingDefWndProc
    {
        public List<Message> DefWndProcMessages { get; } = [];

        public void ProcessMessage(ref Message m) => WndProc(ref m);

        protected override void DefWndProc(ref Message m) => DefWndProcMessages.Add(m);
    }

    private class RecordingControl : Control, IRecordingDefWndProc
    {
        public List<Message> DefWndProcMessages { get; } = [];

        public void ProcessMessage(ref Message m) => WndProc(ref m);

        protected override void DefWndProc(ref Message m) => DefWndProcMessages.Add(m);
    }
}
