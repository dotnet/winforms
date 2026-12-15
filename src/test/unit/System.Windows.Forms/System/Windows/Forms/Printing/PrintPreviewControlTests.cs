// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Drawing;
using System.Drawing.Printing;

namespace System.Windows.Forms.Tests;

// NB: doesn't require thread affinity
public class PrintPreviewControlTests
{
    [Fact]
    public void ShowPrintPreviewControl_BackColorIsCorrect()
    {
        PrintPreviewControl control = new();

        int actualBackColorArgb = control.TestAccessor.Dynamic.GetBackColor(false).ToArgb();
        Assert.Equal(SystemColors.AppWorkspace.ToArgb(), actualBackColorArgb);

        control.BackColor = Color.Green;

        actualBackColorArgb = control.TestAccessor.Dynamic.GetBackColor(false).ToArgb();
        Assert.Equal(Color.Green.ToArgb(), actualBackColorArgb);
    }

    [Fact]
    public void PrintPreviewControl_ForeColor_DefaultIsControlText()
    {
        PrintPreviewControl control = new();

        Assert.Equal(SystemColors.ControlText.ToArgb(), control.ForeColor.ToArgb());
    }

    [Fact]
    public void PrintPreviewControl_ForeColorNotSet_ShouldSerializeReturnsFalse()
    {
        PrintPreviewControl control = new();

        // ForeColor not explicitly set: ShouldSerializeForeColor must return false.
        Assert.False(control.TestAccessor.Dynamic.ShouldSerializeForeColor());
    }

    [Fact]
    public void PrintPreviewControl_ForeColorWhiteExplicitlySet_ShouldSerializeReturnsTrue()
    {
        // Regression: #14420 (explicitly setting White must be distinguishable from the default).
        PrintPreviewControl control = new() { ForeColor = Color.White };

        Assert.True(control.TestAccessor.Dynamic.ShouldSerializeForeColor());
    }

    [Fact]
    public void PrintPreviewControl_ForeColorNonDefault_ShouldSerializeReturnsTrue()
    {
        PrintPreviewControl control = new() { ForeColor = Color.Red };

        Assert.True(control.TestAccessor.Dynamic.ShouldSerializeForeColor());
    }

    [Fact]
    public void PrintPreviewControl_ForeColorReset_ShouldSerializeReturnsFalse()
    {
        PrintPreviewControl control = new() { ForeColor = Color.Red };
        control.ResetForeColor();

        Assert.False(control.TestAccessor.Dynamic.ShouldSerializeForeColor());
        Assert.Equal(SystemColors.ControlText.ToArgb(), control.ForeColor.ToArgb());
    }

    [WinFormsFact]
    public void PrintPreviewControl_PageWithNoImage_DefaultForeColor_RendersWhite()
    {
        // Regression test for #14838: a page with no drawable content (e.g. from an empty
        // PrintDocument), with ForeColor left at its default, must render as white paper, not as
        // a solid black rectangle.
        using PrintPreviewControl control = new()
        {
            Size = new Size(200, 200)
        };

        control.CreateControl();

        PreviewPageInfo[] pageInfo = [new(image: null, physicalSize: new Size(850, 1100))];
        control.TestAccessor.Dynamic._pageInfo = pageInfo;

        using Bitmap bitmap = new(control.Width, control.Height);
        control.DrawToBitmap(bitmap, new Rectangle(Point.Empty, control.Size));

        // The single page fills nearly the whole control, so the center pixel lands well
        // inside the page interior, away from its 1px black border.
        Color centerPixel = bitmap.GetPixel(bitmap.Width / 2, bitmap.Height / 2);

        Assert.Equal(Color.White.ToArgb(), centerPixel.ToArgb());
    }

    [WinFormsFact]
    public void PrintPreviewControl_PageWithNoImage_ExplicitForeColor_RendersForeColor()
    {
        // ForeColor has driven the page background since the .NET Framework days; an explicit
        // value must still be honored, not overridden by the white-when-unset default.
        using PrintPreviewControl control = new()
        {
            ForeColor = Color.Red,
            Size = new Size(200, 200)
        };

        control.CreateControl();

        PreviewPageInfo[] pageInfo = [new(image: null, physicalSize: new Size(850, 1100))];
        control.TestAccessor.Dynamic._pageInfo = pageInfo;

        using Bitmap bitmap = new(control.Width, control.Height);
        control.DrawToBitmap(bitmap, new Rectangle(Point.Empty, control.Size));

        Color centerPixel = bitmap.GetPixel(bitmap.Width / 2, bitmap.Height / 2);

        Assert.Equal(Color.Red.ToArgb(), centerPixel.ToArgb());
    }

    [WinFormsFact]
    public void PrintPreviewControl_PageWithNoImage_ExplicitForeColorMatchingDefault_RendersForeColor()
    {
        // Assigning ForeColor to the value it already holds must still count as explicit, even
        // though ForeColorChanged doesn't fire for a same-value reassignment.
        using PrintPreviewControl control = new()
        {
            Size = new Size(200, 200)
        };
        control.ForeColor = SystemColors.ControlText;

        control.CreateControl();

        PreviewPageInfo[] pageInfo = [new(image: null, physicalSize: new Size(850, 1100))];
        control.TestAccessor.Dynamic._pageInfo = pageInfo;

        using Bitmap bitmap = new(control.Width, control.Height);
        control.DrawToBitmap(bitmap, new Rectangle(Point.Empty, control.Size));

        Color centerPixel = bitmap.GetPixel(bitmap.Width / 2, bitmap.Height / 2);

        Assert.Equal(SystemColors.ControlText.ToArgb(), centerPixel.ToArgb());
        Assert.True(control.TestAccessor.Dynamic.ShouldSerializeForeColor());
    }

    [Fact]
    public void ShowPrintPreviewControlHighContrast_BackColorIsCorrect()
    {
        PrintPreviewControl control = new();

        int actualBackColorArgb = control.TestAccessor.Dynamic.GetBackColor(true).ToArgb();

        Assert.Equal(SystemColors.ControlDarkDark.ToArgb(), actualBackColorArgb);
        // Default AppWorkSpace color in HC theme does not allow to follow HC standards.
        Assert.False(SystemColors.AppWorkspace.ToArgb().Equals(actualBackColorArgb));

        control.BackColor = Color.Green;

        actualBackColorArgb = control.TestAccessor.Dynamic.GetBackColor(true).ToArgb();

        Assert.Equal(Color.Green.ToArgb(), actualBackColorArgb);
        Assert.False(SystemColors.AppWorkspace.ToArgb().Equals(actualBackColorArgb));
    }

    [Fact]
    public void PrintPreviewControl_Defaults_ShowFirstSinglePageWithAutoZoom()
    {
        // A new preview has no document, shows one page at a time starting at the first page and
        // sizes it automatically without antialiasing.
        using PrintPreviewControl control = new();

        Assert.Null(control.Document);
        Assert.Equal(0, control.StartPage);
        Assert.Equal(1, control.Rows);
        Assert.Equal(1, control.Columns);
        Assert.True(control.AutoZoom);
        Assert.Equal(0.3, control.Zoom);
        Assert.False(control.UseAntiAlias);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-0.1)]
    [InlineData(double.NegativeInfinity)]
    public void PrintPreviewControl_Zoom_NotPositive_ThrowsAndKeepsSettings(double value)
    {
        // A zoom factor must be positive; rejecting it must not switch off automatic zoom or
        // replace the current factor.
        using PrintPreviewControl control = new();

        Assert.Throws<ArgumentException>(() => control.Zoom = value);
        Assert.True(control.AutoZoom);
        Assert.Equal(0.3, control.Zoom);
    }

    [Theory]
    [InlineData(double.Epsilon)]
    [InlineData(0.01)]
    [InlineData(1.0)]
    [InlineData(5.0)]
    public void PrintPreviewControl_Zoom_Positive_SetsZoomAndDisablesAutoZoom(double value)
    {
        // Choosing an explicit zoom factor takes over from automatic zoom.
        using PrintPreviewControl control = new();

        control.Zoom = value;

        Assert.Equal(value, control.Zoom);
        Assert.False(control.AutoZoom);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void PrintPreviewControl_RowsAndColumns_NotPositive_ThrowsAndKeepsLayout(int value)
    {
        // The page grid needs at least one row and one column; invalid values leave the grid intact.
        using PrintPreviewControl control = new() { Rows = 2, Columns = 3 };

        Assert.Equal("value", Assert.Throws<ArgumentOutOfRangeException>(() => control.Rows = value).ParamName);
        Assert.Equal("value", Assert.Throws<ArgumentOutOfRangeException>(() => control.Columns = value).ParamName);
        Assert.Equal(2, control.Rows);
        Assert.Equal(3, control.Columns);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void PrintPreviewControl_StartPage_Negative_ThrowsAndKeepsPage(int value)
    {
        // Navigating before the first page is rejected without moving the current page.
        using PrintPreviewControl control = new() { StartPage = 2 };

        Assert.Equal("value", Assert.Throws<ArgumentOutOfRangeException>(() => control.StartPage = value).ParamName);
        Assert.Equal(2, control.StartPage);
    }

    [Theory]
    [InlineData(1, 1, 3, 3)]
    [InlineData(1, 1, 4, 4)]
    [InlineData(1, 1, 10, 4)]
    [InlineData(1, 2, 10, 3)]
    [InlineData(2, 2, 10, 1)]
    [InlineData(2, 3, 2, 0)]
    public void PrintPreviewControl_StartPage_WithPages_ClampsToLastFullScreen(
        int rows,
        int columns,
        int requestedStartPage,
        int expectedStartPage)
    {
        // With five generated pages, navigating past the end stops at the first page of the last
        // full grid of pages, and never goes below the first page.
        using PrintPreviewControl control = new() { Rows = rows, Columns = columns };
        control.TestAccessor.Dynamic._pageInfo = CreatePages(5);

        control.StartPage = requestedStartPage;

        Assert.Equal(expectedStartPage, control.StartPage);
    }

    [Fact]
    public void PrintPreviewControl_StartPage_WithoutPages_KeepsRequestedPage()
    {
        // Before any preview is generated there is nothing to clamp against, so the requested page
        // is kept for when pages become available.
        using PrintPreviewControl control = new();

        control.StartPage = 7;

        Assert.Equal(7, control.StartPage);
    }

    [Fact]
    public void PrintPreviewControl_StartPage_RaisesStartPageChangedOnlyOnChange()
    {
        // Navigation listeners are notified when the start page moves, but not when the same page
        // is assigned again.
        using PrintPreviewControl control = new();
        int callCount = 0;
        control.StartPageChanged += (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };

        control.StartPage = 2;
        Assert.Equal(1, callCount);

        control.StartPage = 2;
        Assert.Equal(1, callCount);

        control.StartPage = 0;
        Assert.Equal(2, callCount);
    }

    [WinFormsFact]
    public void PrintPreviewControl_StartPage_SelectsRenderedPage()
    {
        // Changing the start page changes which generated page is displayed.
        using PrintPreviewControl control = new() { Size = new Size(200, 200) };
        control.CreateControl();
        PreviewPageInfo[] pages = CreatePages(Color.Red, Color.Lime, Color.Blue);
        control.TestAccessor.Dynamic._pageInfo = pages;

        try
        {
            Assert.Equal(Color.Red.ToArgb(), RenderCenterPixel(control).ToArgb());

            control.StartPage = 1;
            Assert.Equal(Color.Lime.ToArgb(), RenderCenterPixel(control).ToArgb());

            control.StartPage = 2;
            Assert.Equal(Color.Blue.ToArgb(), RenderCenterPixel(control).ToArgb());
        }
        finally
        {
            DisposeImages(pages);
        }
    }

    [WinFormsTheory]
    [InlineData(1, 2, 400, 200)]
    [InlineData(2, 1, 200, 400)]
    public void PrintPreviewControl_RowsAndColumns_RenderPagesSideBySide(int rows, int columns, int width, int height)
    {
        // A multi-page grid shows consecutive pages in order: the first page in the first cell and
        // the next page in the following row or column.
        using PrintPreviewControl control = new() { Rows = rows, Columns = columns, Size = new Size(width, height) };
        control.CreateControl();
        PreviewPageInfo[] pages = CreatePages(Color.Red, Color.Blue);
        control.TestAccessor.Dynamic._pageInfo = pages;

        try
        {
            using Bitmap bitmap = Render(control);

            Point firstCell = columns > 1 ? new(width / 4, height / 2) : new(width / 2, height / 4);
            Point secondCell = columns > 1 ? new(width * 3 / 4, height / 2) : new(width / 2, height * 3 / 4);

            Assert.Equal(Color.Red.ToArgb(), bitmap.GetPixel(firstCell.X, firstCell.Y).ToArgb());
            Assert.Equal(Color.Blue.ToArgb(), bitmap.GetPixel(secondCell.X, secondCell.Y).ToArgb());
        }
        finally
        {
            DisposeImages(pages);
        }
    }

    [WinFormsFact]
    public void PrintPreviewControl_AutoZoom_FitsPagesAndYieldsToManualZoom()
    {
        // Automatic zoom shrinks pages when more columns must fit; a manual zoom is kept across
        // layout changes; turning automatic zoom back on recomputes the fitted zoom.
        using PrintPreviewControl control = new() { Size = new Size(400, 400) };
        control.CreateControl();
        control.TestAccessor.Dynamic._pageInfo = CreatePages(2);

        // Each property change must invalidate the layout so the next paint recomputes the scrollable area.
        Render(control).Dispose();
        double singleColumnZoom = control.Zoom;
        Size singleColumnSize = control.TestAccessor.Dynamic._virtualSize;

        control.Columns = 2;
        Render(control).Dispose();
        double twoColumnZoom = control.Zoom;
        Size twoColumnSize = control.TestAccessor.Dynamic._virtualSize;

        Assert.True(control.AutoZoom);
        Assert.True(twoColumnZoom > 0);
        Assert.True(twoColumnZoom < singleColumnZoom);
        Assert.NotEqual(singleColumnSize, twoColumnSize);

        control.Zoom = 0.5;
        control.Columns = 1;
        Render(control).Dispose();

        Assert.False(control.AutoZoom);
        Assert.Equal(0.5, control.Zoom);
        Assert.NotEqual(twoColumnSize, (Size)control.TestAccessor.Dynamic._virtualSize);

        control.Columns = 2;
        Render(control).Dispose();
        Assert.Equal(0.5, control.Zoom);

        control.AutoZoom = true;
        Render(control).Dispose();

        Assert.Equal(twoColumnZoom, control.Zoom);
        Assert.Equal(twoColumnSize, (Size)control.TestAccessor.Dynamic._virtualSize);
    }

    [WinFormsFact]
    public void PrintPreviewControl_Zoom_ScalesScrollableArea()
    {
        // A larger manual zoom makes the scrollable page area proportionally larger.
        using PrintPreviewControl control = new() { Size = new Size(200, 200) };
        control.CreateControl();
        control.TestAccessor.Dynamic._pageInfo = CreatePages(1);

        control.Zoom = 0.5;
        Render(control).Dispose();
        Size halfZoomSize = control.TestAccessor.Dynamic._virtualSize;

        control.Zoom = 1.0;
        Render(control).Dispose();
        Size fullZoomSize = control.TestAccessor.Dynamic._virtualSize;

        Assert.True(fullZoomSize.Width > halfZoomSize.Width);
        Assert.True(fullZoomSize.Height > halfZoomSize.Height);
    }

    [WinFormsTheory]
    [BoolData]
    public void PrintPreviewControl_GeneratePreview_UsesDocumentEventsAndRestoresController(bool useAntiAlias)
    {
        // Painting a preview with no cached pages prints the document to a preview controller that
        // honors UseAntiAlias. A document that cancels in BeginPrint produces an empty preview
        // without contacting a printer, and the document's own print controller is restored.
        using PrintPreviewControl control = new() { Size = new Size(200, 200), UseAntiAlias = useAntiAlias };
        control.CreateControl();

        using PrintDocument document = new();
        PrintController originalController = document.PrintController;
        PrintController controllerDuringPrint = null;
        PrintAction printAction = PrintAction.PrintToFile;
        int beginPrintCount = 0;
        int printPageCount = 0;
        int endPrintCount = 0;
        document.BeginPrint += (sender, e) =>
        {
            beginPrintCount++;
            controllerDuringPrint = ((PrintDocument)sender).PrintController;
            printAction = e.PrintAction;
            e.Cancel = true;
        };

        document.PrintPage += (sender, e) => printPageCount++;
        document.EndPrint += (sender, e) => endPrintCount++;

        control.StartPage = 3;
        int startPageChangedCount = 0;
        control.StartPageChanged += (sender, e) => startPageChangedCount++;
        control.Document = document;

        // Painting schedules the preview generation; pumping messages runs it.
        Render(control).Dispose();
        Application.DoEvents();

        Assert.Equal(1, beginPrintCount);
        Assert.Equal(0, printPageCount);
        Assert.Equal(1, endPrintCount);
        Assert.Equal(PrintAction.PrintToPreview, printAction);
        Assert.True(controllerDuringPrint.IsPreview);
        PreviewPrintController previewController = Assert.IsType<PreviewPrintController>(
            (PrintController)controllerDuringPrint.TestAccessor.Dynamic._underlyingController);
        Assert.Equal(useAntiAlias, previewController.UseAntiAlias);
        Assert.Same(originalController, document.PrintController);
        Assert.Empty((PreviewPageInfo[])control.TestAccessor.Dynamic._pageInfo);

        // The empty preview clamps the pending start page back to the first page.
        Assert.Equal(0, control.StartPage);
        Assert.Equal(1, startPageChangedCount);

        // Repainting reuses the cached preview instead of printing the document again.
        Render(control).Dispose();
        Application.DoEvents();
        Assert.Equal(1, beginPrintCount);
    }

    [WinFormsFact]
    public void PrintPreviewControl_GeneratePreview_DisplaysPagesCollectedByPreviewController()
    {
        // Pages collected by the preview controller while the document prints become the
        // control's displayed pages. The pages are supplied directly to the active preview
        // controller and printing is then canceled, so no printer is needed.
        using PrintPreviewControl control = new() { Size = new Size(200, 200) };
        control.CreateControl();

        PreviewPageInfo[] collectedPages = CreatePages(Color.Red, Color.Blue);
        using PrintDocument document = new();
        document.BeginPrint += (sender, e) =>
        {
            PrintController controller = (PrintController)((PrintDocument)sender).PrintController.TestAccessor.Dynamic._underlyingController;
            List<PreviewPageInfo> pageList = controller.TestAccessor.Dynamic._list;
            pageList.AddRange(collectedPages);
            e.Cancel = true;
        };

        try
        {
            control.Document = document;
            GeneratePreview(control);

            PreviewPageInfo[] displayedPages = control.TestAccessor.Dynamic._pageInfo;
            Assert.Equal(collectedPages, displayedPages);
            Assert.Equal(Color.Red.ToArgb(), RenderCenterPixel(control).ToArgb());

            control.StartPage = 1;
            Assert.Equal(1, control.StartPage);
            Assert.Equal(Color.Blue.ToArgb(), RenderCenterPixel(control).ToArgb());
        }
        finally
        {
            DisposeImages(collectedPages);
        }
    }

    [WinFormsFact]
    public void PrintPreviewControl_DocumentChange_RegeneratesPreview()
    {
        // Assigning a document, or explicitly invalidating the preview, discards cached pages so the
        // next paint prints the current document again.
        using PrintPreviewControl control = new() { Size = new Size(200, 200) };
        control.CreateControl();

        using PrintDocument first = new();
        using PrintDocument second = new();
        int firstCount = 0;
        int secondCount = 0;
        first.BeginPrint += (sender, e) => { firstCount++; e.Cancel = true; };
        second.BeginPrint += (sender, e) => { secondCount++; e.Cancel = true; };

        control.Document = first;
        GeneratePreview(control);
        Assert.Equal((1, 0), (firstCount, secondCount));

        control.TestAccessor.Dynamic._pageInfo = CreatePages(2);
        control.Document = second;
        Assert.Null(control.TestAccessor.Dynamic._pageInfo);
        Assert.Same(second, control.Document);

        GeneratePreview(control);
        Assert.Equal((1, 1), (firstCount, secondCount));

        control.InvalidatePreview();
        Assert.Null(control.TestAccessor.Dynamic._pageInfo);

        GeneratePreview(control);
        Assert.Equal((1, 2), (firstCount, secondCount));

        control.Document = null;
        GeneratePreview(control);
        Assert.Equal((1, 2), (firstCount, secondCount));
        Assert.Empty((PreviewPageInfo[])control.TestAccessor.Dynamic._pageInfo);
    }

    [WinFormsFact]
    public void PrintPreviewControl_PrintingException_ShowsErrorUntilPreviewInvalidated()
    {
        // An exception thrown by the document while generating the preview propagates and leaves no
        // cached pages. Repainting then shows the printing-error message without retrying the
        // document, until invalidating the preview clears the error and regenerates it.
        using PrintPreviewControl control = new() { Size = new Size(200, 200), ForeColor = Color.Red };
        control.CreateControl();

        using PrintDocument document = new();
        bool fail = true;
        int beginPrintCount = 0;
        document.BeginPrint += (sender, e) =>
        {
            beginPrintCount++;
            if (fail)
            {
                throw new InvalidOperationException();
            }

            e.Cancel = true;
        };

        control.Document = document;

        Assert.Throws<InvalidOperationException>(() => control.TestAccessor.Dynamic.CalculatePageInfo());
        Assert.True(control.TestAccessor.Dynamic._exceptionPrinting);
        Assert.Null(control.TestAccessor.Dynamic._pageInfo);
        Assert.Equal(1, beginPrintCount);

        // The document would now succeed, but painting in the error state must not schedule a retry.
        fail = false;
        using Bitmap errorBitmap = Render(control);
        Application.DoEvents();
        Assert.Equal(1, beginPrintCount);
        Assert.True(control.TestAccessor.Dynamic._exceptionPrinting);
        Assert.Null(control.TestAccessor.Dynamic._pageInfo);
        Assert.True(ContainsRedPixel(errorBitmap));

        control.InvalidatePreview();
        Assert.False(control.TestAccessor.Dynamic._exceptionPrinting);

        GeneratePreview(control);
        Assert.Equal(2, beginPrintCount);
        Assert.Empty((PreviewPageInfo[])control.TestAccessor.Dynamic._pageInfo);

        // Without pages the control shows its "no pages" message, which differs from the error message.
        using Bitmap noPagesBitmap = Render(control);
        Assert.True(ContainsRedPixel(noPagesBitmap));
        Assert.False(BitmapsEqual(errorBitmap, noPagesBitmap));
    }

    [Fact]
    public void PrintPreviewControl_DocumentChange_WithoutHandle_KeepsCachedPages()
    {
        // Before the control has a window there is nothing to repaint, so assigning a document only
        // records it.
        using PrintPreviewControl control = new();
        PreviewPageInfo[] pages = CreatePages(1);
        control.TestAccessor.Dynamic._pageInfo = pages;

        using PrintDocument document = new();
        control.Document = document;

        Assert.Same(document, control.Document);
        Assert.Same(pages, control.TestAccessor.Dynamic._pageInfo);
    }

    [WinFormsFact]
    public void PrintPreviewControl_Dispose_DoesNotDisposeDocument()
    {
        // The previewed document belongs to the caller; disposing the preview must not dispose it.
        using PrintDocument document = new();
        bool documentDisposed = false;
        document.Disposed += (sender, e) => documentDisposed = true;

        PrintPreviewControl control = new() { Document = document };
        control.CreateControl();
        control.TestAccessor.Dynamic._pageInfo = CreatePages(1);

        control.Dispose();

        Assert.True(control.IsDisposed);
        Assert.False(documentDisposed);
        Assert.Same(document, control.Document);
    }

    private static PreviewPageInfo[] CreatePages(int count)
    {
        PreviewPageInfo[] pages = new PreviewPageInfo[count];
        for (int i = 0; i < count; i++)
        {
            pages[i] = new(image: null, physicalSize: new Size(850, 1100));
        }

        return pages;
    }

    private static PreviewPageInfo[] CreatePages(params Color[] colors)
    {
        PreviewPageInfo[] pages = new PreviewPageInfo[colors.Length];
        for (int i = 0; i < colors.Length; i++)
        {
            Bitmap image = new(85, 110);
            using (Graphics graphics = Graphics.FromImage(image))
            {
                graphics.Clear(colors[i]);
            }

            pages[i] = new(image, physicalSize: new Size(850, 1100));
        }

        return pages;
    }

    private static void DisposeImages(PreviewPageInfo[] pages)
    {
        foreach (PreviewPageInfo page in pages)
        {
            page.Image?.Dispose();
        }
    }

    private static Bitmap Render(PrintPreviewControl control)
    {
        Bitmap bitmap = new(control.Width, control.Height);
        control.DrawToBitmap(bitmap, new Rectangle(Point.Empty, control.Size));
        return bitmap;
    }

    private static Color RenderCenterPixel(PrintPreviewControl control)
    {
        using Bitmap bitmap = Render(control);
        return bitmap.GetPixel(bitmap.Width / 2, bitmap.Height / 2);
    }

    private static void GeneratePreview(PrintPreviewControl control)
    {
        Render(control).Dispose();
        Application.DoEvents();
    }

    // Text is antialiased, so look for a predominantly red pixel rather than an exact match.
    private static bool ContainsRedPixel(Bitmap bitmap)
    {
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                Color pixel = bitmap.GetPixel(x, y);
                if (pixel.R > 128 && pixel.G < 128 && pixel.B < 128)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool BitmapsEqual(Bitmap first, Bitmap second)
    {
        if (first.Size != second.Size)
        {
            return false;
        }

        for (int y = 0; y < first.Height; y++)
        {
            for (int x = 0; x < first.Width; x++)
            {
                if (first.GetPixel(x, y) != second.GetPixel(x, y))
                {
                    return false;
                }
            }
        }

        return true;
    }
}
