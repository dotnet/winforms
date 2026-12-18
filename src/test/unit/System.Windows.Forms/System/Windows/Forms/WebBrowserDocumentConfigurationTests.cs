// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.InteropServices;
using System.Text;
using static Interop.Mshtml;
using Point = System.Drawing.Point;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Verifies how the legacy WebBrowser control loads in-memory documents, exposes a host object to page script,
///  and applies its script error, shortcut, drop and context menu options.
/// </summary>
[Collection("Sequential")] // The native WebBrowser cannot be instantiated on concurrent UI threads.
public class WebBrowserDocumentConfigurationTests
{
    // The page only defines a function, so loading it never depends on script running; the tests call the function
    // after the document has completed.
    private const string HostScriptHtml = """
        <html>
        <head>
            <script>
                function callHost(value) { try { return window.external.Echo(value); } catch (e) { return "no host"; } }
            </script>
        </head>
        <body></body>
        </html>
        """;

    // Scenario: markup assigned to DocumentText replaces the previous in-memory document, and non-ASCII text and
    // character references in it reach the new document's content at about:blank.
    [WinFormsFact]
    public async Task WebBrowser_DocumentText_LocalHtml_ReplacesDocumentContent()
    {
        using Control parent = new();
        using WebBrowser control = new() { Parent = parent };

        await LoadAsync(control, () => control.DocumentText = "<html><head><title>First</title></head><body><p id=\"first\">First page</p></body></html>");
        Assert.Equal("First", control.DocumentTitle);

        await LoadAsync(control, () => control.DocumentText = "<html><head><title>Second</title></head><body><p id=\"message\">Gr\u00FC\u00DFe &amp; \u65E5\u672C\u8A9E &copy;</p></body></html>");

        Assert.Equal(new Uri("about:blank"), control.Url);
        Assert.Equal("Second", control.DocumentTitle);
        HtmlDocument document = control.Document!;
        Assert.Null(document.GetElementById("first"));
        Assert.Equal("Gr\u00FC\u00DFe & \u65E5\u672C\u8A9E \u00A9", document.GetElementById("message")!.InnerText);
    }

    // Scenario: a caller-owned stream whose byte order mark identifies its encoding is loaded into the document, the
    // caller's stream is left open, and DocumentStream returns a read-only snapshot that loads back into the same
    // content in another browser.
    [WinFormsTheory]
    [InlineData("utf-8")]
    [InlineData("utf-16")]
    public async Task WebBrowser_DocumentStream_EncodedLocalHtml_LoadsAndLeavesStreamOpen(string encodingName)
    {
        const string Html = "<html><head><title>Stream</title></head><body><p id=\"message\">Caf\u00E9 \u65E5\u672C</p></body></html>";
        Encoding encoding = Encoding.GetEncoding(encodingName);
        byte[] bytes = [.. encoding.GetPreamble(), .. encoding.GetBytes(Html)];
        using MemoryStream value = new(bytes);
        using Control parent = new();
        using WebBrowser control = new() { Parent = parent };

        await LoadAsync(control, () => control.DocumentStream = value);

        // A disposed MemoryStream reports CanRead as false, so this shows the browser did not close the caller's stream.
        Assert.True(value.CanRead);
        Assert.Equal("Stream", control.DocumentTitle);
        Assert.Equal("Caf\u00E9 \u65E5\u672C", control.Document!.GetElementById("message")!.InnerText);

        using Stream snapshot = control.DocumentStream!;
        Assert.True(snapshot.CanRead);
        Assert.False(snapshot.CanWrite);

        // Compare the snapshot by loading it rather than by its exact serialized markup.
        using WebBrowser copy = new() { Parent = parent };
        await LoadAsync(copy, () => copy.DocumentStream = snapshot);
        Assert.Equal("Stream", copy.DocumentTitle);
        Assert.Equal("Caf\u00E9 \u65E5\u672C", copy.Document!.GetElementById("message")!.InnerText);
    }

    // Scenario: when the about:blank load started by DocumentText is canceled, the markup stays pending; a later
    // explicit navigation discards it, so the next blank document does not receive the stale markup.
    [WinFormsFact]
    public async Task WebBrowser_DocumentText_PendingLoadThenNavigate_DiscardsPendingDocument()
    {
        using Control parent = new();
        using WebBrowser control = new() { Parent = parent };
        bool cancelNextNavigation = true;
        TaskCompletionSource<bool> canceled = new(TaskCreationOptions.RunContinuationsAsynchronously);
        control.Navigating += (sender, e) =>
        {
            if (cancelNextNavigation)
            {
                cancelNextNavigation = false;
                e.Cancel = true;
                canceled.TrySetResult(true);
            }
        };

        control.DocumentText = "<html><head><title>Pending</title></head><body><p id=\"pending\">Pending</p></body></html>";
        Assert.True(await WaitAsync(canceled));

        await LoadAsync(control, () => control.Navigate("about:blank"));

        Assert.Equal(new Uri("about:blank"), control.Url);
        Assert.Null(control.Document!.GetElementById("pending"));
    }

    // Scenario: script in a local page reaches the COM-visible ObjectForScripting through window.external, passing an
    // argument to a host method and returning the value the host produces.
    [WinFormsFact]
    public async Task WebBrowser_ObjectForScripting_PageScript_CallsHostObject()
    {
        ScriptHost host = new();
        using Control parent = new();
        using WebBrowser control = new() { Parent = parent, ScriptErrorsSuppressed = true, ObjectForScripting = host };
        HtmlDocument document = await LoadFileAsync(control, HostScriptHtml);

        Assert.Equal("host:from page", document.InvokeScript("callHost", ["from page"]));
        Assert.Equal("from page", Assert.Single(host.Received));
    }

    // Scenario: without an ObjectForScripting, the document host gives the native engine no host object, so page
    // script cannot call one through window.external.
    [WinFormsFact]
    public async Task WebBrowser_ObjectForScripting_Null_PageScriptCannotCallHost()
    {
        using Control parent = new();
        using WebBrowser control = new() { Parent = parent, ScriptErrorsSuppressed = true };
        HtmlDocument document = await LoadFileAsync(control, HostScriptHtml);

        Assert.Equal(HRESULT.S_OK, ((IDocHostUIHandler)control.ActiveXSite).GetExternal(out object? external));
        Assert.Null(external);
        Assert.Equal("no host", document.InvokeScript("callHost", ["from page"]));
    }

    // Scenario: the browser's document host hands the current ObjectForScripting, or no object, to the native
    // engine when it asks for window.external.
    [WinFormsFact]
    public void WebBrowser_ObjectForScripting_HostUIHandlerGetExternal_ReturnsCurrentObject()
    {
        using WebBrowser control = new();
        var handler = (IDocHostUIHandler)control.ActiveXSite;

        Assert.Equal(HRESULT.S_OK, handler.GetExternal(out object? external));
        Assert.Null(external);

        ScriptHost host = new();
        control.ObjectForScripting = host;
        Assert.Equal(HRESULT.S_OK, handler.GetExternal(out external));
        Assert.Same(host, external);

        control.ObjectForScripting = null;
        Assert.Equal(HRESULT.S_OK, handler.GetExternal(out external));
        Assert.Null(external);
    }

    // Scenario: objects whose type is hidden from COM, either explicitly or through a non-public enclosing type, are
    // rejected and the previously assigned host object stays in effect.
    [WinFormsTheory]
    [InlineData(typeof(ComHiddenScriptHost))]
    [InlineData(typeof(NonPublicScope.NestedScriptHost))]
    public void WebBrowser_ObjectForScripting_SetTypeNotVisibleToCom_ThrowsAndKeepsPreviousValue(Type type)
    {
        using WebBrowser control = new();
        ScriptHost host = new();
        control.ObjectForScripting = host;
        object value = Activator.CreateInstance(type)!;

        Assert.Throws<ArgumentException>("value", () => control.ObjectForScripting = value);
        Assert.Same(host, control.ObjectForScripting);
        Assert.False(control.IsHandleCreated);
    }

    // Scenario: a public type without its own ComVisible attribute is visible to COM through the assembly default
    // and is accepted as the scripting object.
    [WinFormsFact]
    public void WebBrowser_ObjectForScripting_SetPublicTypeVisibleByDefault_Succeeds()
    {
        using WebBrowser control = new();
        DefaultVisibilityScriptHost value = new();

        control.ObjectForScripting = value;

        Assert.Same(value, control.ObjectForScripting);
    }

    // Scenario: the script error suppression option is a browser-level native setting, so it stays in effect for
    // documents loaded through DocumentText after it is turned on, and can be turned off again afterwards. The
    // documents contain no script errors, so no error dialog can appear.
    [WinFormsFact]
    public async Task WebBrowser_ScriptErrorsSuppressed_PersistsAcrossDocumentLoads()
    {
        using Control parent = new();
        using WebBrowser control = new() { Parent = parent, ScriptErrorsSuppressed = true };

        await LoadAsync(control, () => control.DocumentText = "<html><head><title>First</title></head><body></body></html>");
        Assert.True(control.ScriptErrorsSuppressed);
        Assert.True(GetNativeSilent(control));

        await LoadAsync(control, () => control.DocumentText = "<html><head><title>Second</title></head><body></body></html>");
        Assert.Equal("Second", control.DocumentTitle);
        Assert.True(control.ScriptErrorsSuppressed);
        Assert.True(GetNativeSilent(control));

        control.ScriptErrorsSuppressed = false;
        Assert.False(control.ScriptErrorsSuppressed);
        Assert.False(GetNativeSilent(control));
    }

    // Scenario: turning off AllowWebBrowserDrop reparses the current in-memory document with its content intact, and
    // the native drop registration stays off when a new document is loaded. The wait ends only when the element is a
    // new native element, so it cannot complete on the earlier document.
    [WinFormsFact]
    public async Task WebBrowser_AllowWebBrowserDrop_Disabled_PersistsAcrossDocumentLoads()
    {
        using Control parent = new();
        using WebBrowser control = new() { Parent = parent };
        await LoadAsync(control, () => control.DocumentText = "<html><head><title>First</title></head><body><p id=\"first\">First</p></body></html>");
        Assert.True(GetNativeRegisterAsDropTarget(control));
        HtmlElement original = control.Document!.GetElementById("first")!;

        await LoadAsync(
            control,
            () => control.AllowWebBrowserDrop = false,
            () => control.Document?.GetElementById("first") is { } reparsed && reparsed != original);
        Assert.Equal("First", control.Document!.GetElementById("first")!.InnerText);
        Assert.False(control.AllowWebBrowserDrop);
        Assert.False(GetNativeRegisterAsDropTarget(control));
        Assert.Equal("First", control.DocumentTitle);

        await LoadAsync(
            control,
            () => control.DocumentText = "<html><head><title>Second</title></head><body><p id=\"second\">Second</p></body></html>",
            () => control.Document?.GetElementById("second") is not null);
        Assert.Equal("Second", control.DocumentTitle);
        Assert.False(control.AllowWebBrowserDrop);
        Assert.False(GetNativeRegisterAsDropTarget(control));
    }

    // Scenario: the document host lets the native engine run browser shortcut keys while WebBrowserShortcutsEnabled
    // is true, and cancels them when it is false; character messages and keys that are not shortcuts always pass.
    // The host combines the key with the current modifier state, and F5 is a defined shortcut on its own and with
    // Shift, Ctrl, Ctrl+Shift or Alt only, so a cancellation is expected only under one of those modifier states.
    [WinFormsTheory]
    [InlineData(true, PInvokeCore.WM_KEYDOWN, Keys.F5, false)]
    [InlineData(false, PInvokeCore.WM_KEYDOWN, Keys.F5, true)]
    [InlineData(false, PInvokeCore.WM_SYSKEYDOWN, Keys.F5, true)]
    [InlineData(false, PInvokeCore.WM_CHAR, Keys.F5, false)]
    [InlineData(false, PInvokeCore.WM_KEYDOWN, Keys.NumPad5, false)]
    public unsafe void WebBrowser_WebBrowserShortcutsEnabled_HostUIHandlerTranslateAccelerator_ReturnsExpected(
        bool shortcutsEnabled,
        uint message,
        Keys key,
        bool expectedCancel)
    {
        using WebBrowser control = new() { WebBrowserShortcutsEnabled = shortcutsEnabled };
        var handler = (IDocHostUIHandler)control.ActiveXSite;
        MSG msg = new() { message = message, wParam = (WPARAM)(nuint)key };
        Guid commandGroup = Guid.Empty;
        bool f5ShortcutWithCurrentModifiers = Control.ModifierKeys is Keys.None
            or Keys.Shift
            or Keys.Control
            or (Keys.Control | Keys.Shift)
            or Keys.Alt;

        HRESULT result = handler.TranslateAccelerator(&msg, &commandGroup, nCmdID: 0);

        Assert.Equal(expectedCancel && f5ShortcutWithCurrentModifiers ? HRESULT.S_OK : HRESULT.S_FALSE, result);
        Assert.False(control.IsHandleCreated);
    }

    // Scenario: the document host rejects a missing message or command group pointer whatever the shortcut setting.
    [WinFormsTheory]
    [BoolData]
    public unsafe void WebBrowser_WebBrowserShortcutsEnabled_HostUIHandlerTranslateAcceleratorNullPointer_ReturnsPointerError(bool shortcutsEnabled)
    {
        using WebBrowser control = new() { WebBrowserShortcutsEnabled = shortcutsEnabled };
        var handler = (IDocHostUIHandler)control.ActiveXSite;
        MSG msg = new() { message = PInvokeCore.WM_KEYDOWN, wParam = (WPARAM)(nuint)Keys.F5 };
        Guid commandGroup = Guid.Empty;

        Assert.Equal(HRESULT.E_POINTER, handler.TranslateAccelerator(null, &commandGroup, nCmdID: 0));
        Assert.Equal(HRESULT.E_POINTER, handler.TranslateAccelerator(&msg, null, nCmdID: 0));
    }

    // Scenario: while IsWebBrowserContextMenuEnabled is true the document host lets the native engine show its own
    // menu; when it is false the host handles the request itself, converting the keyboard location (0, 0) to
    // (-1, -1). No ContextMenuStrip is assigned, so no menu is displayed.
    [WinFormsTheory]
    [InlineData(true, 0, 0, false, 0, 0)]
    [InlineData(true, 15, 25, false, 15, 25)]
    [InlineData(false, 0, 0, true, -1, -1)]
    [InlineData(false, 15, 25, true, 15, 25)]
    public unsafe void WebBrowser_IsWebBrowserContextMenuEnabled_HostUIHandlerShowContextMenu_ReturnsExpected(
        bool contextMenuEnabled,
        int x,
        int y,
        bool expectedHandledByHost,
        int expectedX,
        int expectedY)
    {
        using WebBrowser control = new() { IsWebBrowserContextMenuEnabled = contextMenuEnabled };
        var handler = (IDocHostUIHandler)control.ActiveXSite;
        Point location = new(x, y);

        HRESULT result = handler.ShowContextMenu(dwID: 0, &location, pcmdtReserved: null!, pdispReserved: null!);

        Assert.Equal(expectedHandledByHost ? HRESULT.S_OK : HRESULT.S_FALSE, result);
        Assert.Equal(new Point(expectedX, expectedY), location);
        Assert.False(control.IsHandleCreated);
    }

    // Scenario: a missing location is rejected only when the host would handle the menu itself; otherwise the native
    // engine is told to show its own menu.
    [WinFormsTheory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public unsafe void WebBrowser_IsWebBrowserContextMenuEnabled_HostUIHandlerShowContextMenuNullLocation_ReturnsExpected(
        bool contextMenuEnabled,
        bool expectedInvalidArgument)
    {
        using WebBrowser control = new() { IsWebBrowserContextMenuEnabled = contextMenuEnabled };
        var handler = (IDocHostUIHandler)control.ActiveXSite;

        HRESULT result = handler.ShowContextMenu(dwID: 0, pt: null, pcmdtReserved: null!, pdispReserved: null!);

        Assert.Equal(expectedInvalidArgument ? HRESULT.E_INVALIDARG : HRESULT.S_FALSE, result);
    }

    // Runs a load on the UI thread and waits for its DocumentCompleted. When a condition is given, only a completion
    // for which it holds ends the wait.
    private static async Task LoadAsync(WebBrowser control, Action load, Func<bool>? isExpectedDocument = null)
    {
        TaskCompletionSource<bool> source = new(TaskCreationOptions.RunContinuationsAsynchronously);
        WebBrowserDocumentCompletedEventHandler handler = (sender, e) =>
        {
            if (isExpectedDocument is null || isExpectedDocument())
            {
                source.TrySetResult(true);
            }
        };
        control.DocumentCompleted += handler;
        try
        {
            load();
            Assert.True(await WaitAsync(source));
        }
        finally
        {
            control.DocumentCompleted -= handler;
        }
    }

    // Loads markup from a local file and waits for its DocumentCompleted. Script-bearing pages use this path with
    // script errors suppressed, so no dialog can block the load.
    private static async Task<HtmlDocument> LoadFileAsync(WebBrowser control, string html)
    {
        TaskCompletionSource<bool> source = new(TaskCreationOptions.RunContinuationsAsynchronously);
        WebBrowserDocumentCompletedEventHandler handler = (sender, e) => source.TrySetResult(true);
        control.DocumentCompleted += handler;
        try
        {
            using TempFile file = TempFile.Create(Encoding.UTF8.GetBytes(html));
            await Task.Run(() => control.Navigate(file.Path));
            Assert.True(await WaitAsync(source));
        }
        finally
        {
            control.DocumentCompleted -= handler;
        }

        return control.Document!;
    }

    // Bounds a wait for a native browser event so that a missing event fails the test instead of hanging the run.
    private static Task<bool> WaitAsync(TaskCompletionSource<bool> source)
        => source.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

    private static unsafe bool GetNativeSilent(WebBrowser control)
    {
        using var webBrowser = ComHelpers.GetComScope<IWebBrowser2>(control.ActiveXInstance);
        VARIANT_BOOL silent = default;
        Assert.True(webBrowser.Value->get_Silent(&silent).Succeeded);

        return silent;
    }

    private static unsafe bool GetNativeRegisterAsDropTarget(WebBrowser control)
    {
        using var webBrowser = ComHelpers.GetComScope<IWebBrowser2>(control.ActiveXInstance);
        VARIANT_BOOL register = default;
        Assert.True(webBrowser.Value->get_RegisterAsDropTarget(&register).Succeeded);

        return register;
    }

    /// <summary>
    ///  Host object that page script calls through window.external; it must be public and COM-visible so the native
    ///  engine can reach it through IDispatch.
    /// </summary>
    [ComVisible(true)]
    [ClassInterface(ClassInterfaceType.AutoDispatch)]
    public class ScriptHost
    {
        private readonly List<string> _received = [];

        internal IReadOnlyList<string> Received => _received;

        public string Echo(string value)
        {
            _received.Add(value);

            return $"host:{value}";
        }
    }

    /// <summary>
    ///  Public scripting candidate explicitly hidden from COM.
    /// </summary>
    [ComVisible(false)]
    public class ComHiddenScriptHost
    {
    }

    /// <summary>
    ///  Public scripting candidate without its own ComVisible attribute, so the assembly default applies.
    /// </summary>
    public class DefaultVisibilityScriptHost
    {
    }

    /// <summary>
    ///  Non-public scope that hides its public nested type from COM.
    /// </summary>
    private static class NonPublicScope
    {
        /// <summary>
        ///  Public, COM-visible type that is still hidden from COM by its enclosing type.
        /// </summary>
        [ComVisible(true)]
        public class NestedScriptHost
        {
        }
    }
}
