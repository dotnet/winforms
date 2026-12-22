// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Printing.Tests;

/// <summary>
///  Tests the page event data and how its flags drive the print loop, without a printer.
/// </summary>
public class PrintPageEventArgsTests
{
    public static TheoryData<bool, Rectangle, Rectangle, bool> Ctor_TestData() => new()
    {
        { true, new Rectangle(10, 20, 760, 1040), new Rectangle(0, 0, 800, 1100), true },
        { false, Rectangle.Empty, Rectangle.Empty, false },
        { false, new Rectangle(-5, -6, -7, -8), new Rectangle(1, 2, 3, 4), true }
    };

    // Scenario: the constructor keeps the exact Graphics, bounds and page settings it is given, without
    // validating or copying them, and starts with both flags cleared. Each flag can then be set and
    // cleared on its own without affecting the other.
    [Theory]
    [MemberData(nameof(Ctor_TestData))]
    public void Ctor_Values_RetainsValuesWithFlagsCleared(
        bool hasGraphics,
        Rectangle marginBounds,
        Rectangle pageBounds,
        bool hasPageSettings)
    {
        using Bitmap bitmap = new(2, 2);
        using Graphics? graphics = hasGraphics ? Graphics.FromImage(bitmap) : null;
        PageSettings? pageSettings = hasPageSettings ? new PageSettings() : null;

        PrintPageEventArgs args = new(graphics, marginBounds, pageBounds, pageSettings!);

        Assert.Same(graphics, args.Graphics);
        Assert.Equal(marginBounds, args.MarginBounds);
        Assert.Equal(pageBounds, args.PageBounds);
        Assert.Same(pageSettings, args.PageSettings);
        Assert.False(args.Cancel);
        Assert.False(args.HasMorePages);

        args.Cancel = true;
        Assert.True(args.Cancel);
        Assert.False(args.HasMorePages);

        args.HasMorePages = true;
        Assert.True(args.HasMorePages);
        Assert.True(args.Cancel);

        args.Cancel = false;
        Assert.False(args.Cancel);
        Assert.True(args.HasMorePages);

        args.HasMorePages = false;
        Assert.False(args.HasMorePages);
    }

    // Scenario: a PrintPage handler asks for more pages until the requested count is reached. Every page
    // gets fresh event data with both flags cleared and the controller's own Graphics, which stays
    // usable until the controller ends the page. The print loop disposes it before the next page starts
    // (or the job ends), so event data that a caller keeps after the page holds a Graphics that can no
    // longer be used.
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Print_HasMorePages_PrintsRequestedPagesAndDisposesEachPageGraphics(int pageCount)
    {
        using PageGraphicsPrintController controller = new();
        using PrintDocument document = CreateDocument(controller);
        List<PrintPageEventArgs> handledPages = [];
        document.PrintPage += (sender, e) =>
        {
            Assert.Same(document, sender);
            Assert.Same(controller.Pages[^1], e);
            Assert.False(e.Cancel);
            Assert.False(e.HasMorePages);
            Assert.Same(controller.PageGraphics[^1], e.Graphics);
            Assert.Equal(new Rectangle(0, 0, 800, 1100), e.PageBounds);
            Assert.Equal(new Rectangle(10, 20, 760, 1040), e.MarginBounds);

            e.Graphics!.Clear(Color.Red);
            handledPages.Add(e);
            e.HasMorePages = handledPages.Count < pageCount;
        };

        document.Print();

        Assert.Equal(CreateExpectedCalls(pageCount, endPage: true), controller.Calls);
        Assert.Equal(controller.Pages, handledPages);
        Assert.Equal(pageCount, handledPages.Distinct().Count());
        Assert.Equal(pageCount, controller.PageGraphics.Distinct().Count());
        Assert.Equal(Enumerable.Repeat(true, pageCount), controller.GraphicsUsableAtEndPage);
        Assert.Equal(Enumerable.Repeat(true, pageCount - 1), controller.PreviousGraphicsDisposedAtStartPage);
        Assert.True(controller.LastGraphicsDisposedAtEndPrint);
        Assert.False(controller.EndPrintCancel);
        for (int i = 0; i < pageCount; i++)
        {
            Assert.Same(controller.PageGraphics[i], handledPages[i].Graphics);
            AssertDisposed(handledPages[i].Graphics!);
            Assert.Equal(Color.Red.ToArgb(), controller.PageBitmaps[i].GetPixel(0, 0).ToArgb());
        }
    }

    // Scenario: a PrintPage handler cancels the job on a given page, either while still asking for more
    // pages or on what would have been the last page. Cancel wins in both cases: the controller still
    // ends and disposes that page, but no further page starts, and the controller's end of the job sees
    // it as canceled rather than completed. The document's EndPrint is raised before the page
    // cancellation is copied to the job's event data, so it still sees the job as uncanceled.
    [Theory]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void Print_PageCanceled_StopsAfterThatPage(int canceledPage, bool hasMorePages)
    {
        using PageGraphicsPrintController controller = new();
        using PrintDocument document = CreateDocument(controller);
        int pagesPrinted = 0;
        document.PrintPage += (sender, e) =>
        {
            pagesPrinted++;
            e.Cancel = pagesPrinted == canceledPage;
            e.HasMorePages = !e.Cancel || hasMorePages;
        };
        bool? cancelSeenAtDocumentEndPrint = null;
        document.EndPrint += (sender, e) => cancelSeenAtDocumentEndPrint = e.Cancel;

        document.Print();

        Assert.Equal(canceledPage, pagesPrinted);
        Assert.Equal(CreateExpectedCalls(canceledPage, endPage: true), controller.Calls);
        Assert.True(controller.Pages[^1].Cancel);
        Assert.Equal(hasMorePages, controller.Pages[^1].HasMorePages);
        Assert.Equal(Enumerable.Repeat(true, canceledPage), controller.GraphicsUsableAtEndPage);
        Assert.Equal(Enumerable.Repeat(true, canceledPage - 1), controller.PreviousGraphicsDisposedAtStartPage);
        Assert.True(controller.LastGraphicsDisposedAtEndPrint);
        Assert.All(controller.PageGraphics, AssertDisposed);
        Assert.False(cancelSeenAtDocumentEndPrint);
        Assert.True(controller.EndPrintCancel);
    }

    // Scenario: a PrintPage handler throws. The exception escapes Print unchanged and the controller
    // never ends that page, but the page Graphics is still disposed and both the document and the
    // controller still end the job, with the controller seeing it as canceled.
    [Fact]
    public void Print_PrintPageThrows_DisposesPageGraphicsAndEndsJob()
    {
        using PageGraphicsPrintController controller = new();
        using PrintDocument document = CreateDocument(controller);
        InvalidOperationException failure = new("PrintPage failed.");
        document.PrintPage += (sender, e) =>
        {
            e.HasMorePages = true;
            throw failure;
        };
        bool endPrintRaised = false;
        document.EndPrint += (sender, e) => endPrintRaised = true;

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(document.Print));

        Assert.Equal(CreateExpectedCalls(1, endPage: false), controller.Calls);
        Assert.Empty(controller.GraphicsUsableAtEndPage);
        AssertDisposed(Assert.Single(controller.PageGraphics));
        Assert.True(controller.LastGraphicsDisposedAtEndPrint);
        Assert.True(endPrintRaised);
        Assert.True(controller.EndPrintCancel);
    }

    private static PrintDocument CreateDocument(PageGraphicsPrintController controller)
    {
        PrintDocument document = new()
        {
            PrintController = controller,
            // Explicit paper size and orientation keep page bounds managed, so they are never read from a printer.
            DefaultPageSettings = new PageSettings
            {
                PaperSize = new PaperSize("Test paper", 800, 1100),
                Landscape = false,
                Margins = new Margins(left: 10, right: 30, top: 20, bottom: 40)
            }
        };

        // The document's EndPrint is the first point after the page loop where caller code runs, so the last
        // page's Graphics must already be disposed by then.
        document.EndPrint += (sender, e) => controller.LastGraphicsDisposedAtEndPrint =
            controller.PageGraphics.Count > 0 ? IsDisposed(controller.PageGraphics[^1]) : null;

        return document;
    }

    private static List<string> CreateExpectedCalls(int pages, bool endPage)
    {
        List<string> calls = [nameof(PrintController.OnStartPrint)];
        for (int i = 0; i < pages; i++)
        {
            calls.Add(nameof(PrintController.OnStartPage));
            if (endPage)
            {
                calls.Add(nameof(PrintController.OnEndPage));
            }
        }

        calls.Add(nameof(PrintController.OnEndPrint));
        return calls;
    }

    // A disposed Graphics no longer has a native object, so reading any of its state throws.
    private static void AssertDisposed(Graphics graphics) =>
        Assert.Throws<ArgumentException>(() => graphics.PageUnit);

    private static bool IsDisposed(Graphics graphics)
    {
        try
        {
            _ = graphics.PageUnit;
            return false;
        }
        catch (ArgumentException)
        {
            return true;
        }
    }

    /// <summary>
    ///  Gives each page its own Graphics over a test-owned bitmap, without starting a printer.
    /// </summary>
    private sealed class PageGraphicsPrintController : PrintController, IDisposable
    {
        public List<string> Calls { get; } = [];

        public List<PrintPageEventArgs> Pages { get; } = [];

        public List<Bitmap> PageBitmaps { get; } = [];

        public List<Graphics> PageGraphics { get; } = [];

        public List<bool> GraphicsUsableAtEndPage { get; } = [];

        // Whether the previous page's Graphics was already disposed when each later page started.
        public List<bool> PreviousGraphicsDisposedAtStartPage { get; } = [];

        public bool? LastGraphicsDisposedAtEndPrint { get; set; }

        public bool? EndPrintCancel { get; private set; }

        /// <inheritdoc/>
        public override void OnStartPrint(PrintDocument document, PrintEventArgs e)
        {
            Calls.Add(nameof(OnStartPrint));
            // The document's page settings specify paper size and orientation, so page bounds never need
            // to dereference this empty device-mode handle.
            _modeHandle = new SafeDeviceModeHandle();
        }

        /// <inheritdoc/>
        public override Graphics? OnStartPage(PrintDocument document, PrintPageEventArgs e)
        {
            Calls.Add(nameof(OnStartPage));
            Assert.True(Pages.Count < 3, "Print started more pages than any test requests.");
            Assert.Null(e.Graphics);
            if (PageGraphics.Count > 0)
            {
                PreviousGraphicsDisposedAtStartPage.Add(IsDisposed(PageGraphics[^1]));
            }

            Bitmap bitmap = new(2, 2);
            PageBitmaps.Add(bitmap);
            Graphics graphics = Graphics.FromImage(bitmap);
            PageGraphics.Add(graphics);
            Pages.Add(e);
            return graphics;
        }

        /// <inheritdoc/>
        public override void OnEndPage(PrintDocument document, PrintPageEventArgs e)
        {
            Calls.Add(nameof(OnEndPage));
            Assert.Same(PageGraphics[^1], e.Graphics);
            GraphicsUsableAtEndPage.Add(e.Graphics!.PageUnit == GraphicsUnit.Display);
        }

        /// <inheritdoc/>
        public override void OnEndPrint(PrintDocument document, PrintEventArgs e)
        {
            EndPrintCancel = e.Cancel;
            base.OnEndPrint(document, e);
            Calls.Add(nameof(OnEndPrint));
        }

        public void Dispose()
        {
            // Normally a no-op because the print loop already disposed each Graphics, but it keeps a
            // failing test from leaving native Graphics behind for the finalizer.
            foreach (Graphics graphics in PageGraphics)
            {
                graphics.Dispose();
            }

            foreach (Bitmap bitmap in PageBitmaps)
            {
                bitmap.Dispose();
            }
        }
    }
}
