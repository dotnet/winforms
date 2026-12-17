// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// Copyright (C) 2005-2006 Novell, Inc (http://www.novell.com)
//
// Permission is hereby granted, free of charge, to any person obtaining
// a copy of this software and associated documentation files (the
// "Software"), to deal in the Software without restriction, including
// without limitation the rights to use, copy, modify, merge, publish,
// distribute, sublicense, and/or sell copies of the Software, and to
// permit persons to whom the Software is furnished to do so, subject to
// the following conditions:
//
// The above copyright notice and this permission notice shall be
// included in all copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
// EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
// MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
// NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE
// LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION
// OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION
// WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
//

using System.Drawing.Drawing2D;

namespace System.Drawing.Printing.Tests;

public class PrintDocumentTests : FileCleanupTestBase
{
    private readonly PageSettings _pageSettings = new()
    {
        PaperSize = new PaperSize()
        {
            RawKind = (int)PaperKind.A3
        }
    };

    [Fact]
    public void Ctor_Default_Success()
    {
        using PrintDocument document = new();
        Assert.Equal("document", document.DocumentName);
        Assert.False(document.OriginAtMargins);
        AssertDefaultPageSettings(document.DefaultPageSettings);
    }

    // Assigning null replaces the document's page settings with a fresh instance, and assigning
    // a caller-supplied instance stores that exact instance rather than a copy.
    [Fact]
    public void DefaultPageSettings_SetValue_ReturnsExpected()
    {
        using PrintDocument document = new();
        PageSettings initialPageSettings = document.DefaultPageSettings;

        document.DefaultPageSettings = null;
        Assert.NotNull(document.DefaultPageSettings);

        // Compare references with constant messages so a failure never formats page settings,
        // whose string form can query the printer.
        Assert.False(
            ReferenceEquals(initialPageSettings, document.DefaultPageSettings),
            "Null page settings should be replaced by a new instance.");

        document.DefaultPageSettings = _pageSettings;
        Assert.True(
            ReferenceEquals(_pageSettings, document.DefaultPageSettings),
            "The assigned page settings should be stored.");
    }

    [Fact]
    public void DefaultPageSettings_Null_ReturnsExpected()
    {
        using PrintDocument document = new();
        document.DefaultPageSettings = null;
        AssertDefaultPageSettings(document.DefaultPageSettings);
    }

    [Theory]
    [InlineData("")]
    [InlineData("newDocument")]
    public void DocumentName_SetValue_ReturnsExpected(string documentName)
    {
        using PrintDocument document = new();
        document.DocumentName = documentName;
        Assert.Equal(documentName, document.DocumentName);
    }

    [Fact]
    public void DocumentName_Null_ReturnsExpected()
    {
        using PrintDocument document = new();
        document.DocumentName = null;
        Assert.Equal(string.Empty, document.DocumentName);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OriginAtMargins_SetValue_ReturnsExpected(bool originAtMargins)
    {
        using PrintDocument document = new();
        document.OriginAtMargins = originAtMargins;
        Assert.Equal(originAtMargins, document.OriginAtMargins);
    }

    // A new document lazily supplies a standard controller and keeps returning it, keeps an
    // assigned controller, and falls back to a standard controller when the assignment is cleared.
    [Fact]
    public void PrintController_SetValue_ReturnsExpected()
    {
        using PrintDocument document = new();
        PrintController defaultController = document.PrintController;
        Assert.IsType<StandardPrintController>(defaultController);
        Assert.Same(defaultController, document.PrintController);

        document.PrintController = null;
        Assert.IsType<StandardPrintController>(document.PrintController);

        PreviewPrintController printController = new();
        document.PrintController = printController;
        Assert.Same(printController, document.PrintController);

        document.PrintController = null;
        PrintController resetController = document.PrintController;
        Assert.IsType<StandardPrintController>(resetController);
        Assert.Same(resetController, document.PrintController);
    }

    [Fact(Skip = "Condition not met", SkipType = typeof(Helpers), SkipUnless = nameof(Helpers.AnyInstalledPrinters))]
    public void PrinterSettings_SetValue_ReturnsExpected()
    {
        using PrintDocument document = new();
        document.PrinterSettings = null;
        Assert.IsAssignableFrom<PrinterSettings>(document.PrinterSettings);

        PrinterSettings printerSettings = new();
        document.PrinterSettings = printerSettings;
        Assert.Same(printerSettings, document.PrinterSettings);
        Assert.Equal(
            document.PrinterSettings.DefaultPageSettings.PaperSize.Kind,
            document.DefaultPageSettings.PaperSize.Kind);

        document.DefaultPageSettings = _pageSettings;
        document.PrinterSettings = printerSettings;
        Assert.Equal(
            _pageSettings.PaperSize.Kind,
            document.DefaultPageSettings.PaperSize.Kind);
    }

    [Fact(Skip = "Condition not met", SkipType = typeof(Helpers), SkipUnless = nameof(Helpers.AnyInstalledPrinters))]
    public void BeginPrint_SetValue_ReturnsExpected()
    {
        bool flag = false;
        PrintEventHandler beginPrintHandler = new((sender, e) => flag = true);

        using PrintDocument document = new();
        document.PrintController = new TestPrintController();
        document.BeginPrint += beginPrintHandler;
        document.Print();
        Assert.True(flag);

        flag = false;
        document.BeginPrint -= beginPrintHandler;
        document.Print();
        Assert.False(flag);
    }

    [Fact(Skip = "Condition not met", SkipType = typeof(Helpers), SkipUnless = nameof(Helpers.AnyInstalledPrinters))]
    public void EndPrint_SetValue_ReturnsExpected()
    {
        bool flag = false;
        PrintEventHandler endPrintHandler = new((sender, e) => flag = true);

        using PrintDocument document = new();
        document.PrintController = new TestPrintController();
        document.EndPrint += endPrintHandler;
        document.Print();
        Assert.True(flag);

        flag = false;
        document.EndPrint -= endPrintHandler;
        document.Print();
        Assert.False(flag);
    }

    [Fact(Skip = "Condition not met", SkipType = typeof(Helpers), SkipUnless = nameof(Helpers.CanPrintToPdf))]
    public void Print_DefaultPrintController_Success()
    {
        if (!Helpers.TryGetPdfPrinterName(out string? printerName))
        {
            return;
        }

        bool endPrintCalled = false;
        PrintEventHandler endPrintHandler = new((sender, e) => endPrintCalled = true);
        using (PrintDocument document = new())
        {
            document.PrinterSettings.PrinterName = printerName;
            document.PrinterSettings.PrintFileName = GetTestFilePath();
            document.PrinterSettings.PrintToFile = true;
            document.EndPrint += endPrintHandler;
            document.Print();
            document.EndPrint -= endPrintHandler;
        }

        // File may not have finished saving to disk when Print returns,
        // so we check for EndPrint being called instead of file existence.
        Assert.True(endPrintCalled);
    }

    [Fact(Skip = "Condition not met", SkipType = typeof(Helpers), SkipUnless = nameof(Helpers.AnyInstalledPrinters))]
    public void PrintPage_SetValue_ReturnsExpected()
    {
        bool flag = false;
        PrintPageEventHandler printPageHandler = new((sender, e) => flag = true);

        using PrintDocument document = new();
        document.PrintController = new TestPrintController();
        document.PrintPage += printPageHandler;
        document.Print();
        Assert.True(flag);

        flag = false;
        document.PrintPage -= printPageHandler;
        document.Print();
        Assert.False(flag);
    }

    [Fact(Skip = "Condition not met", SkipType = typeof(Helpers), SkipUnless = nameof(Helpers.AnyInstalledPrinters))]
    public void QueryPageSettings_SetValue_ReturnsExpected()
    {
        bool flag = false;
        QueryPageSettingsEventHandler queryPageSettingsHandler = new((sender, e) => flag = true);

        using PrintDocument document = new();
        document.PrintController = new TestPrintController();
        document.QueryPageSettings += queryPageSettingsHandler;
        document.Print();
        Assert.True(flag);

        flag = false;
        document.QueryPageSettings -= queryPageSettingsHandler;
        document.Print();
        Assert.False(flag);
    }

    public enum PrintHook
    {
        BeginPrint,
        EndPrint,
        PrintPage,
        QueryPageSettings
    }

    // An override that calls the base hook dispatches the exact same event args to the matching event only,
    // with the document as sender, between the override's own pre and post work. The handler still runs when
    // the args are already canceled (for example, the end hook after a canceled start), sees the incoming
    // cancellation state, and its change to it is visible to the override after base returns.
    [Theory]
    [MemberData(nameof(HookAndCancel_TestData))]
    public void OnHook_OverrideCallsBase_DispatchesSameArgsToHandler(PrintHook hook, bool initialCancel)
    {
        EventArgs args = CreateArgs(hook);
        using HookPrintDocument document = new() { ExpectedArgs = args };
        SetCancel(args, initialCancel);
        bool senderIsDocument = false;
        bool handlerReceivedSameArgs = false;
        bool cancelSeenByHandler = !initialCancel;
        Subscribe(document, hook, (sender, e) =>
        {
            document.Log.Add("handler");
            senderIsDocument = ReferenceEquals(document, sender);
            handlerReceivedSameArgs = ReferenceEquals(args, e);
            cancelSeenByHandler = GetCancel(e);
            SetCancel(e, !initialCancel);
        });

        int otherEventCalls = 0;
        foreach (PrintHook otherHook in Enum.GetValues<PrintHook>())
        {
            if (otherHook != hook)
            {
                Subscribe(document, otherHook, (sender, e) => otherEventCalls++);
            }
        }

        Raise(document, hook, args);

        Assert.Equal([$"{hook}:before", "handler", $"{hook}:after"], document.Log);
        Assert.True(senderIsDocument);
        Assert.True(handlerReceivedSameArgs);
        Assert.Equal(1, document.ReceivedArgsCount);
        Assert.True(document.ReceivedExpectedArgs);
        Assert.Equal(initialCancel, cancelSeenByHandler);
        Assert.Equal(!initialCancel, document.CancelSeenAfterBase);
        Assert.Equal(!initialCancel, GetCancel(args));
        Assert.Equal(0, otherEventCalls);

        // Dispatching to a handler that ignores the page settings must not mark them as changed.
        if (args is QueryPageSettingsEventArgs queryArgs)
        {
            Assert.False(queryArgs.PageSettingsChanged);
        }
    }

    // An override that does not call the base hook suppresses the public event entirely, while the override
    // itself still receives the args and the args are left untouched.
    [Theory]
    [EnumData<PrintHook>]
    public void OnHook_OverrideSuppressesBase_DoesNotRaiseEvent(PrintHook hook)
    {
        using HookPrintDocument document = new() { CallBase = false };
        EventArgs args = CreateArgs(hook);
        document.ExpectedArgs = args;
        int handlerCalls = 0;
        Subscribe(document, hook, (sender, e) => handlerCalls++);

        Raise(document, hook, args);

        Assert.Equal(0, handlerCalls);
        Assert.Equal([$"{hook}:before", $"{hook}:after"], document.Log);
        Assert.Equal(1, document.ReceivedArgsCount);
        Assert.True(document.ReceivedExpectedArgs);
        Assert.False(GetCancel(args));
    }

    // When the base hook runs with no subscribers it is a no-op, so an override calling base completes
    // normally and leaves the args unchanged, including an already-set cancellation request (for example,
    // the end hook receiving args that were canceled at the start). Page args without a Graphics object
    // are accepted.
    [Theory]
    [MemberData(nameof(HookAndCancel_TestData))]
    public void OnHook_OverrideCallsBaseWithoutHandlers_CompletesNormally(PrintHook hook, bool initialCancel)
    {
        using HookPrintDocument document = new();
        EventArgs args = CreateArgs(hook);
        SetCancel(args, initialCancel);

        Raise(document, hook, args);

        Assert.Equal([$"{hook}:before", $"{hook}:after"], document.Log);
        Assert.Equal(initialCancel, GetCancel(args));

        // Dispatching must not read the page settings, which would mark them as changed for the print loop.
        if (args is QueryPageSettingsEventArgs queryArgs)
        {
            Assert.False(queryArgs.PageSettingsChanged);
        }
    }

    public static TheoryData<PrintHook, bool> HookAndCancel_TestData()
    {
        TheoryData<PrintHook, bool> data = [];
        foreach (PrintHook hook in Enum.GetValues<PrintHook>())
        {
            data.Add(hook, false);
            data.Add(hook, true);
        }

        return data;
    }

    // An exception thrown by the override after base dispatch propagates unchanged to the caller, and the
    // handler has already run exactly once.
    [Theory]
    [EnumData<PrintHook>]
    public void OnHook_OverrideThrowsAfterBase_PropagatesException(PrintHook hook)
    {
        InvalidOperationException expected = new();
        using HookPrintDocument document = new() { ExceptionToThrow = expected };
        int handlerCalls = 0;
        Subscribe(document, hook, (sender, e) => handlerCalls++);

        InvalidOperationException actual = Assert.Throws<InvalidOperationException>(
            () => Raise(document, hook, CreateArgs(hook)));

        Assert.Same(expected, actual);
        Assert.Equal(1, handlerCalls);
        Assert.Equal([$"{hook}:before"], document.Log);
    }

    // An exception thrown by a subscribed handler propagates through the base hook and the override
    // unchanged; the override's code after base and any later handlers do not run.
    [Theory]
    [EnumData<PrintHook>]
    public void OnHook_HandlerThrows_PropagatesThroughOverride(PrintHook hook)
    {
        InvalidOperationException expected = new();
        using HookPrintDocument document = new();
        int laterHandlerCalls = 0;
        Subscribe(document, hook, (sender, e) => throw expected);
        Subscribe(document, hook, (sender, e) => laterHandlerCalls++);

        InvalidOperationException actual = Assert.Throws<InvalidOperationException>(
            () => Raise(document, hook, CreateArgs(hook)));

        Assert.Same(expected, actual);
        Assert.Equal(0, laterHandlerCalls);
        Assert.Equal([$"{hook}:before"], document.Log);
    }

    // Calling the page hook directly hands the caller's Graphics to the handler as-is. The hook never takes
    // ownership: whether the handler returns or throws, and whether the override calls base or not, the
    // Graphics is still usable by the caller afterwards (disposal is the print loop's job, not the hook's).
    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void OnPrintPage_CallerOwnedGraphics_IsNotDisposedByHook(bool callBase, bool handlerThrows)
    {
        using Bitmap bitmap = new(2, 2);
        using Graphics graphics = Graphics.FromImage(bitmap);
        PrintPageEventArgs args = new(graphics, new Rectangle(1, 1, 8, 8), new Rectangle(0, 0, 10, 10), new PageSettings());
        using HookPrintDocument document = new() { CallBase = callBase };
        InvalidOperationException expected = new();
        bool handlerReceivedCallerGraphics = false;
        PrintPageEventHandler handler = (sender, e) =>
        {
            handlerReceivedCallerGraphics = ReferenceEquals(graphics, e.Graphics);
            e.Graphics!.Clear(Color.Red);
            if (handlerThrows)
            {
                throw expected;
            }
        };

        document.PrintPage += handler;
        try
        {
            if (handlerThrows)
            {
                Assert.Same(expected, Assert.Throws<InvalidOperationException>(() => document.OnPrintPage(args)));
            }
            else
            {
                document.OnPrintPage(args);
            }
        }
        finally
        {
            document.PrintPage -= handler;
        }

        Assert.True(ReferenceEquals(graphics, args.Graphics));
        Assert.Equal(callBase, handlerReceivedCallerGraphics);

        graphics.Flush(FlushIntention.Sync);
        Assert.Equal((callBase ? Color.Red : Color.Empty).ToArgb(), bitmap.GetPixel(0, 0).ToArgb());

        // The caller can still draw with its Graphics, which would throw if the hook had disposed it.
        graphics.Clear(Color.Blue);
        graphics.Flush(FlushIntention.Sync);
        Assert.Equal(Color.Blue.ToArgb(), bitmap.GetPixel(0, 0).ToArgb());
    }

    private static EventArgs CreateArgs(PrintHook hook) => hook switch
    {
        PrintHook.BeginPrint or PrintHook.EndPrint => new PrintEventArgs(),
        PrintHook.PrintPage => new PrintPageEventArgs(null, new Rectangle(1, 2, 3, 4), new Rectangle(0, 0, 10, 20), new PageSettings()),
        PrintHook.QueryPageSettings => new QueryPageSettingsEventArgs(new PageSettings()),
        _ => throw new ArgumentOutOfRangeException(nameof(hook))
    };

    private static void Raise(PrintDocument document, PrintHook hook, EventArgs args)
    {
        switch (hook)
        {
            case PrintHook.BeginPrint:
                document.OnBeginPrint((PrintEventArgs)args);
                break;
            case PrintHook.EndPrint:
                document.OnEndPrint((PrintEventArgs)args);
                break;
            case PrintHook.PrintPage:
                document.OnPrintPage((PrintPageEventArgs)args);
                break;
            case PrintHook.QueryPageSettings:
                document.OnQueryPageSettings((QueryPageSettingsEventArgs)args);
                break;
        }
    }

    private static void Subscribe(PrintDocument document, PrintHook hook, Action<object?, EventArgs> handler)
    {
        switch (hook)
        {
            case PrintHook.BeginPrint:
                document.BeginPrint += (sender, e) => handler(sender, e);
                break;
            case PrintHook.EndPrint:
                document.EndPrint += (sender, e) => handler(sender, e);
                break;
            case PrintHook.PrintPage:
                document.PrintPage += (sender, e) => handler(sender, e);
                break;
            case PrintHook.QueryPageSettings:
                document.QueryPageSettings += (sender, e) => handler(sender, e);
                break;
        }
    }

    // QueryPageSettingsEventArgs derives from PrintEventArgs, so the first pattern covers three of the hooks.
    private static bool GetCancel(EventArgs args) => args switch
    {
        PrintEventArgs printArgs => printArgs.Cancel,
        PrintPageEventArgs pageArgs => pageArgs.Cancel,
        _ => throw new ArgumentException(null, nameof(args))
    };

    private static void SetCancel(EventArgs args, bool value)
    {
        switch (args)
        {
            case PrintEventArgs printArgs:
                printArgs.Cancel = value;
                break;
            case PrintPageEventArgs pageArgs:
                pageArgs.Cancel = value;
                break;
        }
    }

    [Fact]
    public void ToString_ReturnsExpected()
    {
        using PrintDocument document = new();
        string expected = $"[PrintDocument {document.DocumentName}]";
        Assert.Equal(expected, document.ToString());
    }

    private static void AssertDefaultPageSettings(PageSettings pageSettings)
    {
        // A4 and Letter are both common default sizes for systems to have.
        switch (pageSettings.PaperSize.Kind)
        {
            case PaperKind.A4:
                Assert.Equal(new Rectangle(0, 0, 827, 1169), pageSettings.Bounds);
                break;

            case PaperKind.Letter:
                Assert.Equal(new Rectangle(0, 0, 850, 1100), pageSettings.Bounds);
                break;
        }

        Assert.True(Enum.IsDefined(typeof(PrinterResolutionKind), pageSettings.PrinterResolution.Kind));
        Assert.True(pageSettings.PrinterSettings.IsDefaultPrinter);
    }

    private sealed class HookPrintDocument : PrintDocument
    {
        public bool CallBase { get; set; } = true;

        public Exception? ExceptionToThrow { get; set; }

        public List<string> Log { get; } = [];

        // Only the identity check result is kept, so the document never holds on to page args or graphics.
        public EventArgs? ExpectedArgs { get; set; }

        public int ReceivedArgsCount { get; private set; }

        public bool ReceivedExpectedArgs { get; private set; }

        public bool CancelSeenAfterBase { get; private set; }

        protected internal override void OnBeginPrint(PrintEventArgs e) =>
            Intercept(PrintHook.BeginPrint, e, () => base.OnBeginPrint(e));

        protected internal override void OnEndPrint(PrintEventArgs e) =>
            Intercept(PrintHook.EndPrint, e, () => base.OnEndPrint(e));

        protected internal override void OnPrintPage(PrintPageEventArgs e) =>
            Intercept(PrintHook.PrintPage, e, () => base.OnPrintPage(e));

        protected internal override void OnQueryPageSettings(QueryPageSettingsEventArgs e) =>
            Intercept(PrintHook.QueryPageSettings, e, () => base.OnQueryPageSettings(e));

        private void Intercept(PrintHook hook, EventArgs e, Action callBase)
        {
            Log.Add($"{hook}:before");
            ReceivedArgsCount++;
            ReceivedExpectedArgs = ReferenceEquals(ExpectedArgs, e);
            ExpectedArgs = null;
            if (CallBase)
            {
                callBase();
                CancelSeenAfterBase = GetCancel(e);
            }

            if (ExceptionToThrow is not null)
            {
                throw ExceptionToThrow;
            }

            Log.Add($"{hook}:after");
        }
    }

    private class TestPrintController : PrintController
    {
        public override Graphics OnStartPage(PrintDocument document, PrintPageEventArgs e)
        {
            using Bitmap bitmap = new(20, 20);
            return Graphics.FromImage(bitmap);
        }

        public override void OnStartPrint(PrintDocument document, PrintEventArgs e)
        {
            base.OnStartPrint(document, e);
        }

        public override void OnEndPrint(PrintDocument document, PrintEventArgs e)
        {
            base.OnEndPrint(document, e);
        }

        public override void OnEndPage(PrintDocument document, PrintPageEventArgs e)
        {
            base.OnEndPage(document, e);
            e.Graphics.Dispose();
        }
    }
}
