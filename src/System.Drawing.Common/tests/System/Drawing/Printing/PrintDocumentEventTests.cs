// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Printing.Tests;

/// <summary>
///  Tests the public print event lifecycle without a printer.
/// </summary>
public class PrintDocumentEventTests
{
    // Print two pages with handlers attached; the second page switches to landscape settings with
    // their own margins. Then print again with the same controller after removing the handlers.
    // The controller still processes a page, but the handlers no longer run. Each job ends with
    // the same uncanceled args it started with.
    [Fact]
    public void Print_HandlersReceiveLifecycleEventsUntilRemoved()
    {
        List<string> calls = [];
        RecordingPrintController controller = new(calls) { ExpectedPages = 2 };
        PageSettings defaultSettings = new()
        {
            PaperSize = new PaperSize("Test paper", 800, 1100),
            Landscape = false,
            Margins = new Margins(left: 10, right: 30, top: 20, bottom: 40)
        };
        var landscapeSettings = (PageSettings)defaultSettings.Clone();
        landscapeSettings.Landscape = true;
        landscapeSettings.Margins = new Margins(left: 50, right: 70, top: 60, bottom: 80);

        using PrintDocument document = new()
        {
            PrintController = controller,
            DefaultPageSettings = defaultSettings
        };
        int pagesPrinted = 0;
        PrintEventArgs? beginArgs = null;
        PageSettings? queriedSettings = null;
        PrintEventHandler begin = (sender, e) =>
        {
            calls.Add("BeginPrint");
            Assert.Same(document, sender);
            Assert.Equal(PrintAction.PrintToPrinter, e.PrintAction);
            Assert.False(e.Cancel);
            beginArgs = e;
        };
        QueryPageSettingsEventHandler query = (sender, e) =>
        {
            calls.Add("QueryPageSettings");
            Assert.Same(document, sender);
            Assert.False(e.Cancel);
            queriedSettings = e.PageSettings;
            Assert.NotSame(defaultSettings, queriedSettings);
            Assert.False(queriedSettings.Landscape);
            Assert.Equal(800, queriedSettings.PaperSize.Width);
            Assert.Equal(1100, queriedSettings.PaperSize.Height);
            if (pagesPrinted == 1)
            {
                e.PageSettings = queriedSettings = landscapeSettings;
            }
        };
        PrintPageEventHandler print = (sender, e) =>
        {
            calls.Add("PrintPage");
            Assert.Same(document, sender);
            Assert.Same(controller.PageArgs, e);
            Assert.Same(queriedSettings, e.PageSettings);
            Assert.Null(e.Graphics);
            Assert.False(e.Cancel);

            bool firstPage = pagesPrinted == 0;
            Assert.Equal(firstPage ? new Rectangle(0, 0, 800, 1100) : new Rectangle(0, 0, 1100, 800), e.PageBounds);
            Assert.Equal(firstPage ? new Rectangle(10, 20, 760, 1040) : new Rectangle(50, 60, 980, 660), e.MarginBounds);
            e.HasMorePages = ++pagesPrinted == 1;
        };
        PrintEventHandler end = (sender, e) =>
        {
            calls.Add("EndPrint");
            Assert.Same(document, sender);
            Assert.Same(beginArgs, e);
            Assert.Same(controller.StartArgs, e);
            Assert.Equal(PrintAction.PrintToPrinter, e.PrintAction);
            Assert.False(e.Cancel);
        };

        document.BeginPrint += begin;
        document.QueryPageSettings += query;
        document.PrintPage += print;
        document.EndPrint += end;
        document.Print();

        Assert.Equal(
            [
                "BeginPrint", "OnStartPrint",
                "QueryPageSettings", "OnStartPage", "PrintPage", "OnEndPage",
                "QueryPageSettings", "OnStartPage", "PrintPage", "OnEndPage",
                "EndPrint", "OnEndPrint"
            ],
            calls);
        Assert.Same(controller.StartArgs, controller.EndArgs);
        Assert.False(controller.EndCancel);

        PrintEventArgs? firstJobArgs = controller.StartArgs;
        calls.Clear();
        document.BeginPrint -= begin;
        document.QueryPageSettings -= query;
        document.PrintPage -= print;
        document.EndPrint -= end;
        controller.ExpectedPages = 1;
        document.Print();

        Assert.Equal(["OnStartPrint", "OnStartPage", "OnEndPage", "OnEndPrint"], calls);
        Assert.Equal(new Rectangle(0, 0, 800, 1100), controller.PageArgs!.PageBounds);
        Assert.NotNull(controller.StartArgs);
        Assert.NotSame(firstJobArgs, controller.StartArgs);
        Assert.Same(controller.StartArgs, controller.EndArgs);
        Assert.False(controller.EndCancel);
    }

    /// <summary>
    ///  Records controller callbacks without starting a printer or creating a drawing surface.
    /// </summary>
    private sealed class RecordingPrintController(List<string> calls) : PrintController
    {
        private int _pagesStarted;

        public int ExpectedPages { get; set; }

        public PrintEventArgs? StartArgs { get; private set; }

        public PrintPageEventArgs? PageArgs { get; private set; }

        public PrintEventArgs? EndArgs { get; private set; }

        public bool? EndCancel { get; private set; }

        /// <inheritdoc/>
        public override void OnStartPrint(PrintDocument document, PrintEventArgs e)
        {
            calls.Add(nameof(OnStartPrint));
            StartArgs = e;
            EndArgs = null;
            EndCancel = null;
            _pagesStarted = 0;
            // Both the default and replacement page settings specify paper size and orientation,
            // so page bounds never need to dereference this empty device-mode handle.
            _modeHandle = new SafeDeviceModeHandle();
        }

        /// <inheritdoc/>
        public override Graphics? OnStartPage(PrintDocument document, PrintPageEventArgs e)
        {
            calls.Add(nameof(OnStartPage));
            Assert.True(++_pagesStarted <= ExpectedPages, "Print started more pages than requested.");
            PageArgs = e;

            return null;
        }

        /// <inheritdoc/>
        public override void OnEndPage(PrintDocument document, PrintPageEventArgs e)
            => calls.Add(nameof(OnEndPage));

        /// <inheritdoc/>
        public override void OnEndPrint(PrintDocument document, PrintEventArgs e)
        {
            EndArgs = e;
            EndCancel = e.Cancel;
            base.OnEndPrint(document, e);
            calls.Add(nameof(OnEndPrint));
        }
    }
}
