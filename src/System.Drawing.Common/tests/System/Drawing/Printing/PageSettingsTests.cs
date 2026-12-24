// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// Copyright (C) 2004-2005 Novell, Inc (http://www.novell.com)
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
// Author:
//
//  Jordi Mas i Hernandez (jordi@ximian.com)
//

namespace System.Drawing.Printing.Tests;

public class PageSettingsTests
{
    [Fact]
    public void Constructor_DefaultPrinterSettings_AreOwnedByEachPage()
    {
        // Each page retains its own settings when no printer settings are supplied.
        PageSettings page = new();
        PageSettings other = new();

        PrinterSettings settings = page.PrinterSettings;
        PrinterSettings otherSettings = other.PrinterSettings;

        // Pass only types and booleans to assertions: formatting either settings object can query the printer.
        Assert.Equal(typeof(PrinterSettings), settings?.GetType());
        Assert.Equal(typeof(PrinterSettings), otherSettings?.GetType());
        Assert.True(ReferenceEquals(settings, page.PrinterSettings), "Expected the page to retain its printer settings.");
        Assert.False(ReferenceEquals(settings, otherSettings), "Expected different pages to own different printer settings.");
    }

    [Fact]
    public void PrinterSettings_SetNull_CreatesFreshSettings()
    {
        // Clearing the printer binding twice creates a fresh managed settings object each time.
        PrinterSettings original = new();
        PageSettings page = new(original) { PrinterSettings = null! };

        PrinterSettings firstReset = page.PrinterSettings;
        Assert.True(ReferenceEquals(firstReset, page.PrinterSettings), "Expected the page to retain the first reset's settings.");

        page.PrinterSettings = null!;
        PrinterSettings secondReset = page.PrinterSettings;
        Assert.True(ReferenceEquals(secondReset, page.PrinterSettings), "Expected the page to retain the second reset's settings.");

        Assert.Equal(typeof(PrinterSettings), firstReset?.GetType());
        Assert.Equal(typeof(PrinterSettings), secondReset?.GetType());
        Assert.False(ReferenceEquals(original, firstReset), "Expected the first reset to replace the supplied settings.");
        Assert.False(ReferenceEquals(original, secondReset), "Expected the second reset not to restore the supplied settings.");
        Assert.False(ReferenceEquals(firstReset, secondReset), "Expected the second reset to replace the first reset's settings.");
    }

    [Fact]
    public void Clone_PrinterSettings_CanRebindWithoutChangingOriginal()
    {
        // The clone initially uses the supplied printer settings but can be rebound independently.
        PrinterSettings original = new();
        PrinterSettings replacement = new();
        PageSettings page = new(original);
        Assert.True(ReferenceEquals(original, page.PrinterSettings), "Expected the page to use the supplied settings.");

        object result = page.Clone();
        Assert.Equal(typeof(PageSettings), result?.GetType());
        var clone = (PageSettings)result!;
        Assert.False(ReferenceEquals(page, clone), "Expected a different page instance.");
        Assert.True(ReferenceEquals(original, clone.PrinterSettings), "Expected the clone to start with the same settings.");

        clone.PrinterSettings = replacement;

        Assert.True(ReferenceEquals(replacement, clone.PrinterSettings), "Expected the clone to use the replacement settings.");
        Assert.True(ReferenceEquals(original, page.PrinterSettings), "Expected the original page to keep its settings.");
    }

    [Fact]
    public void Clone_Margins_CopiesValuesAndCanChangeIndependently()
    {
        // Cloning preserves fractional margins; changing either page leaves the other page's margins intact.
        Margins original = new(left: 1201, right: 1302, top: 1403, bottom: 1504);
        PageSettings page = new()
        {
            Margins = PrinterUnitConvert.Convert(original, PrinterUnit.ThousandthsOfAnInch, PrinterUnit.Display)
        };

        object result = page.Clone();
        Assert.Equal(typeof(PageSettings), result?.GetType());
        var clone = (PageSettings)result!;
        Assert.NotSame(page.Margins, clone.Margins);
        Assert.Equal(original, ToThousandths(clone.Margins));

        clone.Margins.Left = 200;
        page.Margins.Right = 210;

        Assert.Equal(new Margins(left: 1201, right: 2100, top: 1403, bottom: 1504), ToThousandths(page.Margins));
        Assert.Equal(new Margins(left: 2000, right: 1302, top: 1403, bottom: 1504), ToThousandths(clone.Margins));

        static Margins ToThousandths(Margins margins)
            => PrinterUnitConvert.Convert(margins, PrinterUnit.Display, PrinterUnit.ThousandthsOfAnInch);
    }

    [Fact(Skip = "Condition not met", SkipType = typeof(Helpers), SkipUnless = nameof(Helpers.AnyInstalledPrinters))]
    public void Clone_Success()
    {
        PageSettings ps = new()
        {
            Color = false,
            Landscape = true,
            Margins = new Margins(120, 130, 140, 150),
            PaperSize = new PaperSize("My Custom Size", 222, 333)
        };
        PageSettings clone = (PageSettings)ps.Clone();

        Assert.Equal(ps.Color, clone.Color);
        Assert.Equal(ps.Landscape, clone.Landscape);
        Assert.Equal(ps.Margins, clone.Margins);
        Assert.Same(ps.PrinterSettings, clone.PrinterSettings);

        // PaperSize
        Assert.Equal(ps.PaperSize.PaperName, clone.PaperSize.PaperName);
        Assert.Equal(ps.PaperSize.Width, clone.PaperSize.Width);
        Assert.Equal(ps.PaperSize.Height, clone.PaperSize.Height);
        Assert.Equal(ps.PaperSize.Kind, clone.PaperSize.Kind);

        // PrinterResolution
        Assert.Equal(ps.PrinterResolution.X, clone.PrinterResolution.X);
        Assert.Equal(ps.PrinterResolution.Y, clone.PrinterResolution.Y);
        Assert.Equal(ps.PrinterResolution.Kind, clone.PrinterResolution.Kind);

        // PaperSource
        Assert.Equal(ps.PaperSource.Kind, clone.PaperSource.Kind);
        Assert.Equal(ps.PaperSource.SourceName, clone.PaperSource.SourceName);
    }

    [Fact(Skip = "Condition not met", SkipType = typeof(Helpers), SkipUnless = nameof(Helpers.AnyInstalledPrinters))]
    public void PrintToPDF_DefaultPageSettings_IsColor()
    {
        // Regression test for https://github.com/dotnet/winforms/issues/13367
        if (!Helpers.TryGetPdfPrinterName(out string? printerName))
        {
            return;
        }

        PrinterSettings printerSettings = new()
        {
            PrinterName = printerName
        };

        printerSettings.DefaultPageSettings.Color.Should().BeTrue("PDF printer should support color printing.");
    }
}
