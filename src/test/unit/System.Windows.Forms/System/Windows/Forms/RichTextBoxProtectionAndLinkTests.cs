// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using Windows.Win32.UI.Controls.RichEdit;
using static Interop.Richedit;

namespace System.Windows.Forms.Tests;

public class RichTextBoxProtectionAndLinkTests
{
    private const string TwoWords = "Hello World";
    private const string LinkText = "https://example.com/a?b=1";
    private const string LinkDocument = $"see {LinkText} here";
    private const int LinkStart = 4;

    public static TheoryData<uint, uint, int, int> ProtectedNotification_TestData() => new()
    {
        // Replacing protected text or its paragraph formatting is blocked and reported.
        { PInvokeCore.EM_REPLACESEL, 0, 1, 1 },
        { PInvokeCore.EM_SETPARAFORMAT, 0, 1, 1 },

        // Streaming into a protected selection is blocked, but replacing the whole document is allowed.
        { PInvokeCore.EM_STREAMIN, PInvoke.SF_RTF | PInvoke.SFF_SELECTION, 1, 1 },
        { PInvokeCore.EM_STREAMIN, PInvoke.SF_RTF, 0, 0 },

        // Copying, setting the whole text and changing the text limit don't modify protected text.
        { PInvokeCore.WM_COPY, 0, 0, 0 },
        { PInvokeCore.WM_SETTEXT, 0, 0, 0 },
        { PInvokeCore.EM_EXLIMITTEXT, 0, 0, 0 },

        // Any other edit, such as a typed character, is blocked and reported.
        { PInvokeCore.WM_CHAR, 'X', 1, 1 }
    };

    // When the native control asks whether an operation may change protected text, only edits that would
    // modify that text are refused and reported through Protected; the document itself is left unchanged.
    [WinFormsTheory]
    [MemberData(nameof(ProtectedNotification_TestData))]
    public unsafe void RichTextBox_WndProc_ProtectedNotification_BlocksOnlyModifyingMessages(uint message, uint wParam, int expectedResult, int expectedProtectedCallCount)
    {
        using TestRichTextBox control = new() { Text = TwoWords };
        control.CreateControl();
        int protectedCallCount = 0;
        control.Protected += (sender, e) =>
        {
            sender.Should().BeSameAs(control);
            e.Should().BeSameAs(EventArgs.Empty);
            protectedCallCount++;
        };

        ENPROTECTED enprotected = new()
        {
            nmhdr = new NMHDR { hwndFrom = (HWND)control.Handle, code = PInvoke.EN_PROTECTED },
            msg = (int)message,
            wParam = wParam,
            chrg = new CHARRANGE { cpMin = 0, cpMax = 5 }
        };
        Message m = new()
        {
            Msg = (int)MessageId.WM_REFLECT_NOTIFY,
            HWnd = control.Handle,
            LParam = (IntPtr)(&enprotected),
            Result = 250
        };

        control.WndProc(ref m);

        m.Result.Should().Be(expectedResult);
        protectedCallCount.Should().Be(expectedProtectedCallCount);
        control.Text.Should().Be(TwoWords);
    }

    // Typing over or deleting inside protected text raises Protected and leaves the text unchanged, while
    // typing over unprotected text still edits it.
    [WinFormsFact]
    public void RichTextBox_KeyboardEdit_OnProtectedText_RaisesProtectedAndPreservesText()
    {
        using Form form = new();
        using RichTextBox control = new() { Text = TwoWords };
        form.Controls.Add(control);
        form.Handle.Should().NotBe(IntPtr.Zero);
        control.Handle.Should().NotBe(IntPtr.Zero);
        control.Select(0, 5);
        control.SelectionProtected = true;
        int protectedCallCount = 0;
        control.Protected += (sender, e) => protectedCallCount++;

        control.Select(0, 5);
        PInvokeCore.SendMessage(control, PInvokeCore.WM_CHAR, (WPARAM)'X');
        protectedCallCount.Should().Be(1);
        control.Text.Should().Be(TwoWords);

        control.Select(2, 0);
        PInvokeCore.SendMessage(control, PInvokeCore.WM_KEYDOWN, (WPARAM)(nuint)Keys.Delete);
        protectedCallCount.Should().Be(2);
        control.Text.Should().Be(TwoWords);

        control.Select(6, 5);
        PInvokeCore.SendMessage(control, PInvokeCore.WM_CHAR, (WPARAM)'X');
        protectedCallCount.Should().Be(2);
        control.Text.Should().Be("Hello X");
    }

    // Recreating the handle restores the protected text, its protection and the selection, and the new
    // window still reports attempts to change the protected text.
    [WinFormsFact]
    public void RichTextBox_RecreateHandle_PreservesProtectionAndSelection()
    {
        using Form form = new();
        using TestRichTextBox control = new() { Text = TwoWords };
        form.Controls.Add(control);
        form.Handle.Should().NotBe(IntPtr.Zero);
        control.Handle.Should().NotBe(IntPtr.Zero);
        control.Select(0, 5);
        control.SelectionProtected = true;
        control.Select(1, 3);
        string rtf = control.Rtf!;
        IntPtr oldHandle = control.Handle;
        int protectedCallCount = 0;
        control.Protected += (sender, e) => protectedCallCount++;

        control.RecreateHandle();

        control.Handle.Should().NotBe(oldHandle);
        control.Text.Should().Be(TwoWords);
        control.Rtf.Should().Be(rtf);
        control.SelectionStart.Should().Be(1);
        control.SelectionLength.Should().Be(3);
        control.SelectionProtected.Should().BeTrue();
        protectedCallCount.Should().Be(0);

        control.SelectedText = "ELL";
        protectedCallCount.Should().Be(1);
        control.Text.Should().Be(TwoWords);
        control.SelectionStart.Should().Be(1);
        control.SelectionLength.Should().Be(3);

        control.Select(6, 0);
        control.SelectionProtected.Should().BeFalse();
    }

    // Handlers attached before the handle is recreated keep receiving selection changes, content resize
    // requests and protected edits, because the recreated window registers for those notifications again.
    [WinFormsFact]
    public void RichTextBox_RecreateHandle_KeepsRaisingSelectionResizeAndProtectedEvents()
    {
        using Form form = new();
        using TestRichTextBox control = new() { Text = TwoWords };
        form.Controls.Add(control);
        form.Handle.Should().NotBe(IntPtr.Zero);
        control.Handle.Should().NotBe(IntPtr.Zero);
        control.Select(0, 5);
        control.SelectionProtected = true;
        control.Select(0, 0);

        int selectionChangedCallCount = 0;
        control.SelectionChanged += (sender, e) =>
        {
            sender.Should().BeSameAs(control);
            selectionChangedCallCount++;
        };
        List<Rectangle> resizedRectangles = [];
        control.ContentsResized += (sender, e) =>
        {
            sender.Should().BeSameAs(control);
            resizedRectangles.Add(e.NewRectangle);
        };
        int protectedCallCount = 0;
        control.Protected += (sender, e) => protectedCallCount++;

        control.RecreateHandle();

        uint eventMask = (uint)(nint)PInvokeCore.SendMessage(control, PInvokeCore.EM_GETEVENTMASK);
        uint expectedMask = PInvoke.ENM_PROTECTED | PInvoke.ENM_SELCHANGE | PInvoke.ENM_REQUESTRESIZE
            | PInvoke.ENM_SCROLL | PInvoke.ENM_LINK;
        (eventMask & expectedMask).Should().Be(expectedMask);

        // Discard anything reported while the window was being rebuilt.
        selectionChangedCallCount = 0;
        resizedRectangles.Clear();
        protectedCallCount = 0;

        control.Select(6, 5);
        selectionChangedCallCount.Should().Be(1);
        control.SelectionStart.Should().Be(6);
        control.SelectionLength.Should().Be(5);

        PInvokeCore.SendMessage(control, PInvokeCore.EM_REQUESTRESIZE);
        resizedRectangles.Should().ContainSingle().Which.Height.Should().BeGreaterThan(0);

        control.Select(0, 5);
        control.SelectedText = "Howdy";
        protectedCallCount.Should().Be(1);
        control.Text.Should().Be(TwoWords);
    }

    // Scroll notifications that arrive while the handle is being created or recreated are ignored, so the
    // control doesn't report spurious scrolling. Once the window exists, scrolling is reported for the current
    // window only, and the text is kept.
    [WinFormsFact]
    public void RichTextBox_ScrollNotifications_IgnoredDuringHandleCreationAndFromStaleHandle()
    {
        using TestRichTextBox control = new() { Multiline = true, Text = "First\nSecond" };
        int hScrollCallCount = 0;
        control.HScroll += (sender, e) =>
        {
            sender.Should().BeSameAs(control);
            e.Should().BeSameAs(EventArgs.Empty);
            hScrollCallCount++;
        };
        int vScrollCallCount = 0;
        control.VScroll += (sender, e) =>
        {
            sender.Should().BeSameAs(control);
            e.Should().BeSameAs(EventArgs.Empty);
            vScrollCallCount++;
        };
        int handleCreatedCallCount = 0;
        control.HandleCreatedCallback = () =>
        {
            handleCreatedCallCount++;
            SendScrollCommand(control, control.Handle, PInvoke.EN_HSCROLL);
            SendScrollCommand(control, control.Handle, PInvoke.EN_VSCROLL);
        };

        control.CreateControl();
        IntPtr oldHandle = control.Handle;
        control.RecreateHandle();

        handleCreatedCallCount.Should().Be(2);
        hScrollCallCount.Should().Be(0);
        vScrollCallCount.Should().Be(0);
        control.Handle.Should().NotBe(oldHandle);

        control.HandleCreatedCallback = null;
        SendScrollCommand(control, oldHandle, PInvoke.EN_HSCROLL);
        SendScrollCommand(control, oldHandle, PInvoke.EN_VSCROLL);
        hScrollCallCount.Should().Be(0);
        vScrollCallCount.Should().Be(0);

        SendScrollCommand(control, control.Handle, PInvoke.EN_HSCROLL);
        hScrollCallCount.Should().Be(1);
        vScrollCallCount.Should().Be(0);
        SendScrollCommand(control, control.Handle, PInvoke.EN_VSCROLL);
        hScrollCallCount.Should().Be(1);
        vScrollCallCount.Should().Be(1);
        control.Text.Should().Be("First\nSecond");
    }

    // After the handle is recreated, the address is still detected as a link, and clicking it reports the
    // exact link text and range to a handler attached before recreation. Only the event is raised: the text,
    // selection and modified state are untouched.
    [WinFormsFact]
    public unsafe void RichTextBox_LinkClicked_AfterRecreateHandle_ReportsLinkTextWithoutChangingContent()
    {
        using TestRichTextBox control = new() { Text = LinkDocument };
        control.CreateControl();
        IntPtr oldHandle = control.Handle;
        List<LinkClickedEventArgs> clicks = [];
        control.LinkClicked += (sender, e) =>
        {
            sender.Should().BeSameAs(control);
            clicks.Add(e);
        };

        control.RecreateHandle();

        control.Handle.Should().NotBe(oldHandle);
        uint eventMask = (uint)(nint)PInvokeCore.SendMessage(control, PInvokeCore.EM_GETEVENTMASK);
        (eventMask & PInvoke.ENM_LINK).Should().Be(PInvoke.ENM_LINK);
        control.Select(LinkStart, LinkText.Length);
        CHARFORMAT2W format = new()
        {
            cbSize = (uint)sizeof(CHARFORMAT2W),
            dwMask = CFM_MASK.CFM_LINK
        };
        PInvokeCore.SendMessage(control, PInvokeCore.EM_GETCHARFORMAT, (WPARAM)PInvoke.SCF_SELECTION, ref format);
        format.dwMask.Should().HaveFlag(CFM_MASK.CFM_LINK);
        format.dwEffects.Should().HaveFlag(CFE_EFFECTS.CFE_LINK);

        control.Select(0, 0);
        control.Modified = false;
        clicks.Should().BeEmpty();

        Message m = SendLinkNotification(control, control.Handle, PInvokeCore.WM_LBUTTONDOWN, LinkStart, LinkStart + LinkText.Length);

        m.Result.Should().Be(1);
        LinkClickedEventArgs click = clicks.Should().ContainSingle().Subject;
        click.LinkText.Should().Be(LinkText);
        click.LinkStart.Should().Be(LinkStart);
        click.LinkLength.Should().Be(LinkText.Length);
        control.Text.Should().Be(LinkDocument);
        control.SelectionStart.Should().Be(0);
        control.SelectionLength.Should().Be(0);
        control.Modified.Should().BeFalse();
    }

    // The reported text is whatever the clicked range contains, not a resolved address, and other mouse
    // messages over the link don't raise LinkClicked.
    [WinFormsTheory]
    [InlineData(PInvokeCore.WM_LBUTTONDOWN, 0, 3, 1, "see")]
    [InlineData(PInvokeCore.WM_LBUTTONDOWN, LinkStart, LinkStart + 8, 1, "https://")]
    [InlineData(PInvokeCore.WM_LBUTTONUP, LinkStart, LinkStart + 8, 0, null)]
    [InlineData(PInvokeCore.WM_LBUTTONDBLCLK, LinkStart, LinkStart + 8, 0, null)]
    [InlineData(PInvokeCore.WM_RBUTTONDOWN, LinkStart, LinkStart + 8, 0, null)]
    public void RichTextBox_LinkClicked_ReportsClickedRangeTextOnlyOnLeftButtonDown(uint message, int cpMin, int cpMax, int expectedResult, string? expectedLinkText)
    {
        using TestRichTextBox control = new() { Text = LinkDocument };
        control.CreateControl();
        List<LinkClickedEventArgs> clicks = [];
        control.LinkClicked += (sender, e) => clicks.Add(e);

        Message m = SendLinkNotification(control, control.Handle, message, cpMin, cpMax);

        m.Result.Should().Be(expectedResult);
        if (expectedLinkText is null)
        {
            clicks.Should().BeEmpty();
        }
        else
        {
            LinkClickedEventArgs click = clicks.Should().ContainSingle().Subject;
            click.LinkText.Should().Be(expectedLinkText);
            click.LinkStart.Should().Be(cpMin);
            click.LinkLength.Should().Be(cpMax - cpMin);
        }

        control.Text.Should().Be(LinkDocument);
    }

    // A click on an empty or reversed range has no text to report, so LinkClicked isn't raised, but the
    // click is still marked as handled.
    [WinFormsTheory]
    [InlineData(LinkStart, LinkStart)]
    [InlineData(LinkStart + 5, LinkStart)]
    public void RichTextBox_LinkClicked_EmptyRange_DoesNotRaiseLinkClicked(int cpMin, int cpMax)
    {
        using TestRichTextBox control = new() { Text = LinkDocument };
        control.CreateControl();
        int linkClickedCallCount = 0;
        control.LinkClicked += (sender, e) => linkClickedCallCount++;

        // The control asserts in debug builds when it is asked for the text of an empty range.
        using NoAssertContext noAssertContext = new();
        Message m = SendLinkNotification(control, control.Handle, PInvokeCore.WM_LBUTTONDOWN, cpMin, cpMax);

        m.Result.Should().Be(1);
        linkClickedCallCount.Should().Be(0);
        control.Text.Should().Be(LinkDocument);
    }

    private static unsafe Message SendLinkNotification(TestRichTextBox control, IntPtr hwnd, uint message, int cpMin, int cpMax)
    {
        ENLINK enlink = new()
        {
            nmhdr = new NMHDR { hwndFrom = (HWND)hwnd, code = PInvoke.EN_LINK },
            msg = (int)message,
            charrange = new CHARRANGE { cpMin = cpMin, cpMax = cpMax }
        };
        Message m = new()
        {
            Msg = (int)MessageId.WM_REFLECT_NOTIFY,
            HWnd = hwnd,
            LParam = (IntPtr)(&enlink),
            Result = 250
        };

        control.WndProc(ref m);
        return m;
    }

    private static void SendScrollCommand(TestRichTextBox control, IntPtr hwnd, uint notification)
    {
        Message m = new()
        {
            Msg = (int)MessageId.WM_REFLECT_COMMAND,
            WParam = PARAM.FromLowHigh(0, (int)notification),
            LParam = hwnd
        };

        control.WndProc(ref m);
    }

    private sealed class TestRichTextBox : RichTextBox
    {
        public Action? HandleCreatedCallback { get; set; }

        public new void RecreateHandle() => base.RecreateHandle();

        public new void WndProc(ref Message m) => base.WndProc(ref m);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            HandleCreatedCallback?.Invoke();
        }
    }
}
