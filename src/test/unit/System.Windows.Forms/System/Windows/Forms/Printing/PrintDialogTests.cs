// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Printing;
using Windows.Win32.UI.Controls.Dialogs;

namespace System.Windows.Forms.Tests;

// These tests only inspect the flags the dialog would pass to the native print dialog. They
// never show the dialog. Collate is assigned explicitly because reading it otherwise queries
// the default printer's device settings.
public class PrintDialogTests
{
    private const PRINTDLGEX_FLAGS RangeFlags = PRINTDLGEX_FLAGS.PD_SELECTION
        | PRINTDLGEX_FLAGS.PD_PAGENUMS
        | PRINTDLGEX_FLAGS.PD_CURRENTPAGE;

    private const PRINTDLGEX_FLAGS AllowedRangeFlags = PRINTDLGEX_FLAGS.PD_NOSELECTION
        | PRINTDLGEX_FLAGS.PD_NOPAGENUMS
        | PRINTDLGEX_FLAGS.PD_NOCURRENTPAGE;

    private static PRINTDLGEX_FLAGS GetFlags(PrintDialog dialog) =>
        dialog.TestAccessor.CreateDelegate<Func<PRINTDLGEX_FLAGS>>("GetFlags")();

    [Theory]
    [BoolData]
    public void GetFlags_Default_ReturnsExpected(bool useEXDialog)
    {
        // A new dialog selects all pages and disables the current page, page number and
        // selection options, and nothing else besides the hook flag used by the legacy dialog.
        using PrintDialog dialog = new()
        {
            UseEXDialog = useEXDialog
        };

        dialog.PrinterSettings.Collate = false;

        PRINTDLGEX_FLAGS expected = PRINTDLGEX_FLAGS.PD_ALLPAGES
            | PRINTDLGEX_FLAGS.PD_NOCURRENTPAGE
            | PRINTDLGEX_FLAGS.PD_NOPAGENUMS
            | PRINTDLGEX_FLAGS.PD_NOSELECTION;

        if (!useEXDialog)
        {
            expected |= PRINTDLGEX_FLAGS.PD_ENABLEPRINTHOOK;
        }

        Assert.Equal(expected, GetFlags(dialog));
    }

    [Theory]
    [InlineData(PrintRange.AllPages, (uint)PRINTDLGEX_FLAGS.PD_ALLPAGES)]
    [InlineData(PrintRange.Selection, (uint)PRINTDLGEX_FLAGS.PD_SELECTION)]
    [InlineData(PrintRange.SomePages, (uint)PRINTDLGEX_FLAGS.PD_PAGENUMS)]
    [InlineData(PrintRange.CurrentPage, (uint)PRINTDLGEX_FLAGS.PD_CURRENTPAGE)]
    public void GetFlags_PrintRange_SetsMatchingNativeRangeFlag(PrintRange printRange, uint expectedRangeFlag)
    {
        // Each print range mode is passed to the native dialog as exactly its own range flag.
        // Building the flags leaves an inconsistent page range unchanged; validating it is
        // left to the dialog itself.
        using PrintDialog dialog = new()
        {
            AllowCurrentPage = true,
            AllowSomePages = true,
            AllowSelection = true
        };

        PrinterSettings printerSettings = dialog.PrinterSettings;
        printerSettings.Collate = false;
        printerSettings.MinimumPage = 3;
        printerSettings.MaximumPage = 6;
        printerSettings.FromPage = 9;
        printerSettings.ToPage = 2;
        printerSettings.PrintRange = printRange;

        PRINTDLGEX_FLAGS flags = GetFlags(dialog);

        Assert.Equal((PRINTDLGEX_FLAGS)expectedRangeFlag, flags & RangeFlags);
        Assert.Equal((PRINTDLGEX_FLAGS)0, flags & AllowedRangeFlags);
        Assert.Equal(printRange, printerSettings.PrintRange);
        Assert.Equal(3, printerSettings.MinimumPage);
        Assert.Equal(6, printerSettings.MaximumPage);
        Assert.Equal(9, printerSettings.FromPage);
        Assert.Equal(2, printerSettings.ToPage);
    }

    [Theory]
    [InlineData(false, false, false, PrintRange.SomePages)]
    [InlineData(true, false, false, PrintRange.CurrentPage)]
    [InlineData(false, true, false, PrintRange.SomePages)]
    [InlineData(false, false, true, PrintRange.Selection)]
    [InlineData(true, true, false, PrintRange.Selection)]
    [InlineData(true, false, true, PrintRange.AllPages)]
    [InlineData(false, true, true, PrintRange.CurrentPage)]
    [InlineData(true, true, true, PrintRange.SomePages)]
    public void GetFlags_AllowedRangeOptions_SetDisableFlagsIndependently(
        bool allowCurrentPage,
        bool allowSomePages,
        bool allowSelection,
        PrintRange printRange)
    {
        // Each disallowed range option disables only its own native option. The chosen print
        // range is still passed through even when its option is disallowed.
        using PrintDialog dialog = new()
        {
            AllowCurrentPage = allowCurrentPage,
            AllowSomePages = allowSomePages,
            AllowSelection = allowSelection
        };

        dialog.PrinterSettings.Collate = false;
        dialog.PrinterSettings.PrintRange = printRange;

        PRINTDLGEX_FLAGS flags = GetFlags(dialog);

        Assert.Equal(!allowCurrentPage, flags.HasFlag(PRINTDLGEX_FLAGS.PD_NOCURRENTPAGE));
        Assert.Equal(!allowSomePages, flags.HasFlag(PRINTDLGEX_FLAGS.PD_NOPAGENUMS));
        Assert.Equal(!allowSelection, flags.HasFlag(PRINTDLGEX_FLAGS.PD_NOSELECTION));
        Assert.Equal((PRINTDLGEX_FLAGS)printRange, flags & RangeFlags);
    }

    [Fact]
    public void GetFlags_Document_UsesDocumentPrintRange()
    {
        // When a document is assigned, the dialog reads the range from the document's printer
        // settings, including later changes, until other printer settings are assigned.
        using PrintDocument document = new();
        document.PrinterSettings.Collate = false;
        document.PrinterSettings.PrintRange = PrintRange.Selection;

        using PrintDialog dialog = new()
        {
            AllowSelection = true,
            AllowSomePages = true,
            Document = document
        };

        Assert.True(ReferenceEquals(document.PrinterSettings, dialog.PrinterSettings));
        Assert.Equal(PRINTDLGEX_FLAGS.PD_SELECTION, GetFlags(dialog) & RangeFlags);

        document.PrinterSettings.PrintRange = PrintRange.SomePages;
        Assert.Equal(PRINTDLGEX_FLAGS.PD_PAGENUMS, GetFlags(dialog) & RangeFlags);

        PrinterSettings replacement = new()
        {
            Collate = false,
            PrintRange = PrintRange.CurrentPage
        };

        dialog.PrinterSettings = replacement;

        Assert.Null(dialog.Document);
        Assert.True(ReferenceEquals(replacement, dialog.PrinterSettings));
        Assert.Equal(PRINTDLGEX_FLAGS.PD_CURRENTPAGE, GetFlags(dialog) & RangeFlags);
        Assert.Equal(PrintRange.SomePages, document.PrinterSettings.PrintRange);
    }

    [Fact]
    public void Reset_RestoresRangeOptionsAndReleasesPrinterSettings()
    {
        // Resetting re-disables every range option and drops the assigned printer settings, so
        // the next settings start again with all pages and the default page limits.
        PrinterSettings original = new()
        {
            Collate = false,
            PrintRange = PrintRange.SomePages,
            FromPage = 4,
            ToPage = 8,
            MinimumPage = 1,
            MaximumPage = 10
        };

        using PrintDialog dialog = new()
        {
            AllowCurrentPage = true,
            AllowSomePages = true,
            AllowSelection = true,
            PrinterSettings = original
        };

        dialog.Reset();

        Assert.False(dialog.AllowCurrentPage);
        Assert.False(dialog.AllowSomePages);
        Assert.False(dialog.AllowSelection);

        PrinterSettings current = dialog.PrinterSettings;
        Assert.False(ReferenceEquals(original, current));
        Assert.Equal(PrintRange.AllPages, current.PrintRange);
        Assert.Equal(0, current.FromPage);
        Assert.Equal(0, current.ToPage);
        Assert.Equal(0, current.MinimumPage);
        Assert.Equal(9999, current.MaximumPage);

        current.Collate = false;
        PRINTDLGEX_FLAGS flags = GetFlags(dialog);
        Assert.Equal(PRINTDLGEX_FLAGS.PD_ALLPAGES, flags & RangeFlags);
        Assert.Equal(AllowedRangeFlags, flags & AllowedRangeFlags);

        Assert.Equal(PrintRange.SomePages, original.PrintRange);
        Assert.Equal(4, original.FromPage);
        Assert.Equal(8, original.ToPage);
    }
}
