// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Drawing.Design;
using System.Runtime.CompilerServices;
using System.Windows.Forms.Design;
using System.Windows.Forms.TestUtilities;
using Moq;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;
using Windows.Win32.System.Com.StructuredStorage;
using Windows.Win32.System.Ole;
using Windows.Win32.System.SystemServices;
using Windows.Win32.UI.Controls.RichEdit;
using Windows.Win32.UI.WindowsAndMessaging;
using Com = Windows.Win32.System.Com;

namespace System.ComponentModel.Design.Tests;

public unsafe class MultilineStringEditorTests
{
    private const string OriginalText = "Original first line\r\nOriginal second line";

    [Fact]
    public void MultilineStringEditor_Ctor_Default()
    {
        MultilineStringEditor editor = new();
        Assert.False(editor.IsDropDownResizable);
    }

    public static IEnumerable<TheoryDataRow<object>> EditValue_TestData()
    {
        yield return new(null);
        yield return new("value");
        yield return new(new object());
    }

    [Theory]
    [MemberData(nameof(EditValue_TestData))]
    public void MultilineStringEditor_EditValue_ValidProvider_ReturnsValue(object value)
    {
        MultilineStringEditor editor = new();
        Mock<IWindowsFormsEditorService> mockEditorService = new(MockBehavior.Strict);
        Mock<IServiceProvider> mockServiceProvider = new(MockBehavior.Strict);
        mockServiceProvider
            .Setup(p => p.GetService(typeof(IWindowsFormsEditorService)))
            .Returns(mockEditorService.Object)
            .Verifiable();
        mockEditorService
            .Setup(e => e.DropDownControl(It.IsAny<Control>()))
            .Verifiable();
        Assert.Same(string.Empty, editor.EditValue(null, mockServiceProvider.Object, value));
        mockServiceProvider.Verify(p => p.GetService(typeof(IWindowsFormsEditorService)), Times.Once());
        mockEditorService.Verify(e => e.DropDownControl(It.IsAny<Control>()), Times.Once());

        // Edit again.
        Assert.Same(string.Empty, editor.EditValue(null, mockServiceProvider.Object, value));
        mockServiceProvider.Verify(p => p.GetService(typeof(IWindowsFormsEditorService)), Times.Exactly(2));
        mockServiceProvider.Verify(p => p.GetService(typeof(IWindowsFormsEditorService)), Times.Exactly(2));
    }

    // Without an editor service there is nothing to show the editor in, so the value is returned unchanged and
    // no editing control is created.
    [Theory]
    [CommonMemberData(typeof(CommonTestHelperEx), nameof(CommonTestHelperEx.GetEditValueInvalidProviderTestData))]
    public void MultilineStringEditor_EditValue_InvalidProvider_ReturnsValue(IServiceProvider provider, object value)
    {
        MultilineStringEditor editor = new();
        Assert.Same(value, editor.EditValue(null, provider, value));
        Assert.Null((object)editor.TestAccessor.Dynamic._editorUI);
    }

    [Theory]
    [CommonMemberData(typeof(CommonTestHelperEx), nameof(CommonTestHelperEx.GetITypeDescriptorContextTestData))]
    public void MultilineStringEditor_GetEditStyle_Invoke_ReturnsDropDown(ITypeDescriptorContext context)
    {
        MultilineStringEditor editor = new();
        Assert.Equal(UITypeEditorEditStyle.DropDown, editor.GetEditStyle(context));
    }

    [Theory]
    [CommonMemberData(typeof(CommonTestHelperEx), nameof(CommonTestHelperEx.GetITypeDescriptorContextTestData))]
    public void MultilineStringEditor_GetPaintValueSupported_Invoke_ReturnsFalse(ITypeDescriptorContext context)
    {
        MultilineStringEditor editor = new();
        Assert.False(editor.GetPaintValueSupported(context));
    }

    public static TheoryData<string> MultilineText_TestData() => new()
    {
        "First line\r\nSecond line",
        "Line one\r\n\r\nLine three after a blank line",
        "Tab\tseparated\r\nends with a line break\r\n",
        "Ünïcödé 日本語 Ελληνικά\r\n😀 \U0001F468\u200D\U0001F469 שלום مرحبا"
    };

    // The editor shows the current multiline value and returns the edited text with its line breaks, blank lines,
    // tabs and non-ASCII characters (including surrogate pairs) intact.
    [WinFormsTheory]
    [MemberData(nameof(MultilineText_TestData))]
    public void MultilineStringEditor_EditValue_EditedMultilineText_ReturnsTextWithoutFlattening(string text)
    {
        MultilineStringEditor editor = new();
        using RichTextBox editorUI = CreateEditorUI(editor);
        string shownText = null;

        object result = EditValue(editor, OriginalText, textBox =>
        {
            shownText = textBox.Text;
            textBox.Text = text;
        });

        shownText.Should().Be(OriginalText);
        result.Should().Be(text);
    }

    // Leaving a multiline value unchanged returns the same text rather than an empty or single-line string.
    [WinFormsFact]
    public void MultilineStringEditor_EditValue_UnchangedMultilineText_ReturnsOriginalText()
    {
        MultilineStringEditor editor = new();
        using RichTextBox editorUI = CreateEditorUI(editor);

        object result = EditValue(editor, OriginalText, textBox => { });

        result.Should().Be(OriginalText);
    }

    public static IEnumerable<TheoryDataRow<object>> CancelValue_TestData()
    {
        yield return new(null);
        yield return new(OriginalText);
        yield return new(new object());
    }

    // Pressing Escape cancels the edit, so the original value (whatever its type) is returned even though the
    // text was changed.
    [WinFormsTheory]
    [MemberData(nameof(CancelValue_TestData))]
    public void MultilineStringEditor_EditValue_EscapePressed_ReturnsOriginalValue(object value)
    {
        MultilineStringEditor editor = new();
        using RichTextBox editorUI = CreateEditorUI(editor);

        object result = EditValue(editor, value, textBox =>
        {
            textBox.Text = "Changed\r\ntext";
            textBox.TestAccessor.Dynamic.ProcessDialogKey(Keys.Escape);
        });

        result.Should().BeSameAs(value);
    }

    // Escape combined with Ctrl, Shift or Alt is not a cancel, so the edited text is kept.
    [WinFormsTheory]
    [InlineData(Keys.Control | Keys.Escape)]
    [InlineData(Keys.Shift | Keys.Escape)]
    [InlineData(Keys.Alt | Keys.Escape)]
    public void MultilineStringEditor_EditValue_ModifiedEscapePressed_ReturnsEditedText(Keys keyData)
    {
        MultilineStringEditor editor = new();
        using RichTextBox editorUI = CreateEditorUI(editor);

        object result = EditValue(editor, OriginalText, textBox =>
        {
            textBox.Text = "Changed\r\ntext";
            textBox.TestAccessor.Dynamic.ProcessDialogKey(keyData);
        });

        result.Should().Be("Changed\r\ntext");
    }

    // A cancelled edit must not cancel the next edit made with the same editor.
    [WinFormsFact]
    public void MultilineStringEditor_EditValue_AfterCancelledEdit_AcceptsNextEdit()
    {
        MultilineStringEditor editor = new();
        using RichTextBox editorUI = CreateEditorUI(editor);

        object cancelled = EditValue(editor, OriginalText, textBox =>
        {
            textBox.Text = "Discarded";
            textBox.TestAccessor.Dynamic.ProcessDialogKey(Keys.Escape);
        });

        object accepted = EditValue(editor, OriginalText, textBox => textBox.Text = "Kept\r\ntext");

        cancelled.Should().BeSameAs(OriginalText);
        accepted.Should().Be("Kept\r\ntext");
    }

    // Ctrl+Enter closes the drop-down and commits the text without the line break that the key press adds, while
    // Enter alone or with any other modifier keeps the line break and leaves the drop-down open.
    [WinFormsTheory]
    [InlineData(Keys.Control | Keys.Return, true, "First\r\nSecond")]
    [InlineData(Keys.Control | Keys.Shift | Keys.Return, false, "First\r\nSecond\r\n")]
    [InlineData(Keys.Shift | Keys.Return, false, "First\r\nSecond\r\n")]
    [InlineData(Keys.Return, false, "First\r\nSecond\r\n")]
    public void MultilineStringEditor_EditValue_EnterPressed_ClosesOnlyForCtrlEnter(Keys keyData, bool closes, string expected)
    {
        MultilineStringEditor editor = new();
        using RichTextBox editorUI = CreateEditorUI(editor);
        Mock<IWindowsFormsEditorService> editorService = new(MockBehavior.Strict);
        if (closes)
        {
            editorService.Setup(e => e.CloseDropDown());
        }

        object result = EditValue(
            editor,
            OriginalText,
            textBox =>
            {
                textBox.Text = "First\r\nSecond\r\n";
                textBox.TestAccessor.Dynamic.OnKeyDown(new KeyEventArgs(keyData));
            },
            editorService);

        result.Should().Be(expected);
        editorService.Verify(e => e.CloseDropDown(), closes ? Times.Once() : Times.Never());
    }

    // Enter, with or without Ctrl or Shift, goes to the editor so that it can add a line break (or commit for
    // Ctrl+Enter) instead of being handled as a dialog key. Alt+Enter is left to the dialog.
    [WinFormsTheory]
    [InlineData(Keys.Return, true)]
    [InlineData(Keys.Shift | Keys.Return, true)]
    [InlineData(Keys.Control | Keys.Return, true)]
    [InlineData(Keys.Control | Keys.Shift | Keys.Return, true)]
    [InlineData(Keys.Alt | Keys.Return, false)]
    public void MultilineStringEditor_EditorUI_IsInputKey_Enter_ReturnsExpected(Keys keyData, bool expected)
    {
        using RichTextBox editorUI = CreateEditorUI(new MultilineStringEditor());

        bool result = editorUI.TestAccessor.Dynamic.IsInputKey(keyData);

        result.Should().Be(expected);
    }

    // When an edit finishes the editor control keeps neither the editor service nor the edited text, and the same
    // control is reused for the next edit.
    [WinFormsFact]
    public void MultilineStringEditor_EditValue_EditFinished_ReleasesEditorServiceAndText()
    {
        MultilineStringEditor editor = new();
        using RichTextBox editorUI = CreateEditorUI(editor);
        RichTextBox editedControl = null;
        object serviceDuringEdit = null;

        object result = EditValue(editor, OriginalText, textBox =>
        {
            editedControl = textBox;
            serviceDuringEdit = textBox.TestAccessor.Dynamic._editorService;
            textBox.Text = "Large\r\nedited text";
        });

        result.Should().Be("Large\r\nedited text");
        editedControl.Should().BeSameAs(editorUI);
        serviceDuringEdit.Should().NotBeNull();
        ((object)editorUI.TestAccessor.Dynamic._editorService).Should().BeNull();
        editorUI.IsHandleCreated.Should().BeTrue();
        editorUI.Text.Should().BeEmpty();
    }

    // The editor's own rich edit callback is handed to the native control when its window is created: while the
    // managed field is briefly cleared, only the native control's reference keeps it alive. Destroying the window,
    // by recreating it or by disposing the control, clears the managed field and makes the native control release
    // the callback, and a recreated window gets a new callback. Closing the drop-down keeps the window (and so the
    // callback) for reuse by the next edit.
    [WinFormsFact]
    public void MultilineStringEditor_EditorUI_WindowDestroyed_ReleasesRichEditCallback()
    {
        MultilineStringEditor editor = new();
        RichTextBox editorUI = CreateEditorUI(editor);
        try
        {
            editorUI.CreateControl();
            WeakReference firstCallback = DetachRegisteredCallback(editorUI, previous: null);
            Collect(firstCallback);
            firstCallback.IsAlive.Should().BeTrue("the native control holds the registered callback");
            RestoreCallback(editorUI, firstCallback);

            editorUI.TestAccessor.Dynamic.RecreateHandle();
            WeakReference secondCallback = DetachRegisteredCallback(editorUI, firstCallback);
            Collect(firstCallback);
            Collect(secondCallback);

            firstCallback.IsAlive.Should().BeFalse("destroying the old window releases its callback");
            secondCallback.IsAlive.Should().BeTrue("the new window holds its own callback");
            RestoreCallback(editorUI, secondCallback);

            editorUI.Dispose();
            ((object)editorUI.TestAccessor.Dynamic._oleCallback).Should().BeNull();
            Collect(secondCallback);

            secondCallback.IsAlive.Should().BeFalse("disposing the control releases its callback");
        }
        finally
        {
            editorUI.Dispose();
        }

        // Returns a weak reference to the callback registered for the current window, checks that it is not the
        // previous window's callback, and clears the managed field so that only the native control can keep the
        // callback alive.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference DetachRegisteredCallback(RichTextBox editorUI, WeakReference previous)
        {
            object callback = editorUI.TestAccessor.Dynamic._oleCallback;
            callback.Should().BeAssignableTo<IRichEditOleCallback.Interface>();
            callback.GetType().DeclaringType.Should().Be(typeof(MultilineStringEditor));
            if (previous is not null)
            {
                callback.Should().NotBeSameAs(previous.Target);
            }

            editorUI.TestAccessor.Dynamic._oleCallback = null;
            return new WeakReference(callback);
        }

        // Puts the callback back in the managed field so that window destruction runs its normal cleanup.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void RestoreCallback(RichTextBox editorUI, WeakReference callback)
        {
            object target = callback.Target;
            target.Should().NotBeNull();
            editorUI.TestAccessor.Dynamic._oleCallback = target;
        }

        static void Collect(WeakReference reference)
        {
            for (int i = 0; i < 5 && reference.IsAlive; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
        }
    }

    // The callback creates in-memory storage for embedded objects and rejects a missing output pointer.
    [WinFormsFact]
    public void MultilineStringEditor_OleCallback_GetNewStorage_CreatesStorage()
    {
        IRichEditOleCallback.Interface callback = CreateOleCallback(out RichTextBox editorUI);
        using (editorUI)
        {
            callback.GetNewStorage(null).Should().Be(HRESULT.E_POINTER);

            using ComScope<IStorage> storage = new(null);
            callback.GetNewStorage(storage).Should().Be(HRESULT.S_OK);
            storage.IsNull.Should().BeFalse();
        }
    }

    // Only picture objects (metafile, enhanced metafile, DIB and Paintbrush) may be inserted into the text.
    [WinFormsTheory]
    [InlineData("00000315-0000-0000-c000-000000000046", true)]
    [InlineData("00000316-0000-0000-c000-000000000046", true)]
    [InlineData("00000319-0000-0000-c000-000000000046", true)]
    [InlineData("0003000a-0000-0000-c000-000000000046", true)]
    [InlineData("00000000-0000-0000-0000-000000000000", false)]
    [InlineData("00020906-0000-0000-c000-000000000046", false)]
    public void MultilineStringEditor_OleCallback_QueryInsertObject_AcceptsOnlyPictures(string classId, bool accepted)
    {
        IRichEditOleCallback.Interface callback = CreateOleCallback(out RichTextBox editorUI);
        using (editorUI)
        {
            using ComScope<IStorage> storage = new(null);
            callback.GetNewStorage(storage).Should().Be(HRESULT.S_OK);
            Guid clsid = Guid.Parse(classId);

            callback.QueryInsertObject(&clsid, storage, 0).Should().Be(accepted ? HRESULT.S_OK : HRESULT.S_FALSE);
        }
    }

    // The class stored in the object's storage decides whether it can be inserted; the passed class is used
    // only when the storage has none, and is then required.
    [WinFormsFact]
    public void MultilineStringEditor_OleCallback_QueryInsertObject_PrefersStoredClass()
    {
        IRichEditOleCallback.Interface callback = CreateOleCallback(out RichTextBox editorUI);
        using (editorUI)
        {
            Guid metafile = Guid.Parse("00000315-0000-0000-c000-000000000046");
            Guid document = Guid.Parse("00020906-0000-0000-c000-000000000046");

            using ComScope<IStorage> emptyStorage = new(null);
            callback.GetNewStorage(emptyStorage).Should().Be(HRESULT.S_OK);
            callback.QueryInsertObject(null, emptyStorage, 0).Should().Be(HRESULT.E_POINTER);

            using ComScope<IStorage> metafileStorage = new(null);
            callback.GetNewStorage(metafileStorage).Should().Be(HRESULT.S_OK);
            metafileStorage.Value->SetClass(&metafile).Should().Be(HRESULT.S_OK);
            callback.QueryInsertObject(&document, metafileStorage, 0).Should().Be(HRESULT.S_OK);
            callback.QueryInsertObject(null, metafileStorage, 0).Should().Be(HRESULT.S_OK);

            using ComScope<IStorage> documentStorage = new(null);
            callback.GetNewStorage(documentStorage).Should().Be(HRESULT.S_OK);
            documentStorage.Value->SetClass(&document).Should().Be(HRESULT.S_OK);
            callback.QueryInsertObject(&metafile, documentStorage, 0).Should().Be(HRESULT.S_FALSE);
        }
    }

    // A paste is accepted when the data offers ANSI or Unicode text; the callback asks for ANSI text first and
    // only asks for Unicode text when ANSI text is unavailable. A local data object is used, not the clipboard.
    [WinFormsTheory]
    [InlineData((int)CLIPBOARD_FORMAT.CF_TEXT, 1)]
    [InlineData((int)CLIPBOARD_FORMAT.CF_UNICODETEXT, 2)]
    public void MultilineStringEditor_OleCallback_QueryAcceptData_PasteWithText_Accepts(int format, int expectedQueries)
    {
        IRichEditOleCallback.Interface callback = CreateOleCallback(out RichTextBox editorUI);
        using (editorUI)
        {
            TextDataObject data = new((CLIPBOARD_FORMAT)format);
            using ComScope<Com.IDataObject> dataObject = ComHelpers.GetComScope<Com.IDataObject>(data);

            callback.QueryAcceptData(dataObject, null, RECO_FLAGS.RECO_PASTE, true, default).Should().Be(HRESULT.S_OK);

            data.Queries.Should().HaveCount(expectedQueries);
            data.Queries.Select(q => (CLIPBOARD_FORMAT)q.cfFormat).Should().Equal(
                new[] { CLIPBOARD_FORMAT.CF_TEXT, CLIPBOARD_FORMAT.CF_UNICODETEXT }.Take(expectedQueries));
            data.Queries.Should().AllSatisfy(q =>
            {
                q.dwAspect.Should().Be((uint)DVASPECT.DVASPECT_CONTENT);
                q.lindex.Should().Be(-1);
                q.tymed.Should().Be((uint)(TYMED.TYMED_HGLOBAL | TYMED.TYMED_ISTREAM | TYMED.TYMED_GDI));
            });
        }
    }

    // A paste without data is rejected, and drops, drags, copies and cuts are left to the default handling
    // without inspecting the data.
    [WinFormsTheory]
    [InlineData((int)RECO_FLAGS.RECO_DROP)]
    [InlineData((int)RECO_FLAGS.RECO_DRAG)]
    [InlineData((int)RECO_FLAGS.RECO_COPY)]
    [InlineData((int)RECO_FLAGS.RECO_CUT)]
    public void MultilineStringEditor_OleCallback_QueryAcceptData_NotPaste_ReturnsNotImplemented(int reco)
    {
        IRichEditOleCallback.Interface callback = CreateOleCallback(out RichTextBox editorUI);
        using (editorUI)
        {
            callback.QueryAcceptData(null, null, RECO_FLAGS.RECO_PASTE, true, default).Should().Be(HRESULT.E_POINTER);

            TextDataObject data = new(CLIPBOARD_FORMAT.CF_UNICODETEXT);
            using ComScope<Com.IDataObject> dataObject = ComHelpers.GetComScope<Com.IDataObject>(data);

            callback.QueryAcceptData(dataObject, null, (RECO_FLAGS)reco, true, default).Should().Be(HRESULT.E_NOTIMPL);
            data.Queries.Should().BeEmpty();
        }
    }

    // Dragging or dropping inside the editor never moves or copies data, and the editor offers no context menu.
    [WinFormsTheory]
    [BoolData]
    public void MultilineStringEditor_OleCallback_DragDropAndContextMenu_AreDisabled(bool drag)
    {
        IRichEditOleCallback.Interface callback = CreateOleCallback(out RichTextBox editorUI);
        using (editorUI)
        {
            callback.GetDragDropEffect(drag, default, null).Should().Be(HRESULT.E_POINTER);

            DROPEFFECT effect = DROPEFFECT.DROPEFFECT_COPY | DROPEFFECT.DROPEFFECT_MOVE;
            callback.GetDragDropEffect(drag, default, &effect).Should().Be(HRESULT.S_OK);
            effect.Should().Be(DROPEFFECT.DROPEFFECT_NONE);

            HMENU menu = (HMENU)(nint)1;
            callback.GetContextMenu(RICH_EDIT_GET_CONTEXT_MENU_SEL_TYPE.SEL_TEXT, null, null, &menu).Should().Be(HRESULT.S_OK);
            menu.Should().Be(HMENU.Null);
            callback.GetContextMenu(RICH_EDIT_GET_CONTEXT_MENU_SEL_TYPE.SEL_EMPTY, null, null, null).Should().Be(HRESULT.S_OK);
        }
    }

    // The callback leaves clipboard data, in-place activation and help to the default handling, and allows
    // container UI changes and object deletion.
    [WinFormsFact]
    public void MultilineStringEditor_OleCallback_OtherCallbacks_UseDefaultHandling()
    {
        IRichEditOleCallback.Interface callback = CreateOleCallback(out RichTextBox editorUI);
        using (editorUI)
        {
            callback.GetClipboardData(null, 0, null).Should().Be(HRESULT.E_NOTIMPL);
            callback.GetInPlaceContext(null, null, null).Should().Be(HRESULT.E_NOTIMPL);
            callback.ContextSensitiveHelp(true).Should().Be(HRESULT.E_NOTIMPL);
            callback.ShowContainerUI(true).Should().Be(HRESULT.S_OK);
            callback.ShowContainerUI(false).Should().Be(HRESULT.S_OK);
            callback.DeleteObject(null).Should().Be(HRESULT.S_OK);
        }
    }

    // Runs EditValue without showing anything: the editor service double creates the editor control's window
    // (parked, never shown) and applies the given edit while the drop-down would be open.
    private static object EditValue(
        MultilineStringEditor editor,
        object value,
        Action<RichTextBox> edit,
        Mock<IWindowsFormsEditorService> editorService = null)
    {
        editorService ??= new(MockBehavior.Strict);
        editorService
            .Setup(e => e.DropDownControl(It.IsAny<Control>()))
            .Callback<Control>(control =>
            {
                RichTextBox textBox = Assert.IsAssignableFrom<RichTextBox>(control);
                textBox.CreateControl();
                edit(textBox);
            });

        Mock<IServiceProvider> provider = new(MockBehavior.Strict);
        provider
            .Setup(p => p.GetService(typeof(IWindowsFormsEditorService)))
            .Returns(editorService.Object);

        return editor.EditValue(null, provider.Object, value);
    }

    private static RichTextBox CreateEditorUI(MultilineStringEditor editor)
    {
        Mock<IWindowsFormsEditorService> editorService = new(MockBehavior.Strict);
        RichTextBox editorUI = null;
        editorService
            .Setup(e => e.DropDownControl(It.IsAny<Control>()))
            .Callback<Control>(control => editorUI = Assert.IsAssignableFrom<RichTextBox>(control));

        Mock<IServiceProvider> provider = new(MockBehavior.Strict);
        provider
            .Setup(p => p.GetService(typeof(IWindowsFormsEditorService)))
            .Returns(editorService.Object);

        editor.EditValue(null, provider.Object, null);
        editorUI.Should().NotBeNull();
        return editorUI;
    }

    private static IRichEditOleCallback.Interface CreateOleCallback(out RichTextBox editorUI)
    {
        editorUI = CreateEditorUI(new MultilineStringEditor());
        object callback = editorUI.TestAccessor.Dynamic.CreateRichEditOleCallback();
        return callback.Should().BeAssignableTo<IRichEditOleCallback.Interface>().Which;
    }

    // A local data object that reports which formats were queried and offers only the given text format.
    private sealed class TextDataObject(CLIPBOARD_FORMAT supportedFormat)
        : Com.IDataObject.Interface, IManagedWrapper<Com.IDataObject>
    {
        public List<FORMATETC> Queries { get; } = [];

        public HRESULT QueryGetData(FORMATETC* pformatetc)
        {
            Queries.Add(*pformatetc);
            return (CLIPBOARD_FORMAT)pformatetc->cfFormat == supportedFormat ? HRESULT.S_OK : HRESULT.DV_E_FORMATETC;
        }

        public HRESULT GetData(FORMATETC* pformatetcIn, STGMEDIUM* pmedium) => HRESULT.E_NOTIMPL;

        public HRESULT GetDataHere(FORMATETC* pformatetc, STGMEDIUM* pmedium) => HRESULT.E_NOTIMPL;

        public HRESULT GetCanonicalFormatEtc(FORMATETC* pformatectIn, FORMATETC* pformatetcOut) => HRESULT.E_NOTIMPL;

        public HRESULT SetData(FORMATETC* pformatetc, STGMEDIUM* pmedium, BOOL fRelease) => HRESULT.E_NOTIMPL;

        public HRESULT EnumFormatEtc(uint dwDirection, IEnumFORMATETC** ppenumFormatEtc) => HRESULT.E_NOTIMPL;

        public HRESULT DAdvise(FORMATETC* pformatetc, uint advf, IAdviseSink* pAdvSink, uint* pdwConnection) => HRESULT.E_NOTIMPL;

        public HRESULT DUnadvise(uint dwConnection) => HRESULT.E_NOTIMPL;

        public HRESULT EnumDAdvise(IEnumSTATDATA** ppenumAdvise) => HRESULT.E_NOTIMPL;
    }
}
