// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Printing.Tests;

// Printing depends on an installed printer driver. These tests target a printer name that cannot exist
// so that operations needing the driver fail explicitly instead of silently producing output or settings.
public class InvalidPrinterTests
{
    private static readonly string s_missingPrinterName = $"WinForms Missing Printer {Guid.NewGuid():N}";

    private static PrinterSettings CreateMissingPrinterSettings() => new() { PrinterName = s_missingPrinterName };

    // Scenario: naming a printer that is not installed is accepted, but the settings report themselves as
    // invalid and as no longer referring to the default printer.
    [Fact]
    public void PrinterSettings_MissingPrinter_IsInvalidAndNotDefault()
    {
        PrinterSettings settings = CreateMissingPrinterSettings();

        Assert.Equal(s_missingPrinterName, settings.PrinterName);
        Assert.False(settings.IsValid);
        Assert.False(settings.IsDefaultPrinter);
    }

    // Scenario: requesting a driver DEVMODE for a missing printer throws InvalidPrinterException naming that
    // printer rather than returning an empty or default handle.
    [Fact]
    public void PrinterSettings_GetHdevmode_MissingPrinter_ThrowsInvalidPrinterException()
    {
        PrinterSettings settings = CreateMissingPrinterSettings();

        InvalidPrinterException exception = Assert.Throws<InvalidPrinterException>(() => settings.GetHdevmode());
        Assert.Contains(s_missingPrinterName, exception.Message);

        exception = Assert.Throws<InvalidPrinterException>(() => settings.GetHdevmode(settings.DefaultPageSettings));
        Assert.Contains(s_missingPrinterName, exception.Message);
    }

    // Scenario: measurement graphics need a printer device context, so a missing printer fails explicitly
    // instead of substituting the screen or another printer.
    [Fact]
    public void PrinterSettings_CreateMeasurementGraphics_MissingPrinter_ThrowsInvalidPrinterException()
    {
        PrinterSettings settings = CreateMissingPrinterSettings();

        Assert.Throws<InvalidPrinterException>(() => settings.CreateMeasurementGraphics());
        Assert.Throws<InvalidPrinterException>(() => settings.CreateMeasurementGraphics(honorOriginAtMargins: true));
        Assert.Throws<InvalidPrinterException>(() => settings.CreateMeasurementGraphics(new PageSettings(settings)));
        Assert.Throws<InvalidPrinterException>(() => settings.CreateMeasurementGraphics(new PageSettings(settings), honorOriginAtMargins: true));
    }

    // Scenario: page metrics that are read from the printer driver throw for a missing printer.
    [Fact]
    public void PageSettings_DriverDerivedProperties_MissingPrinter_ThrowInvalidPrinterException()
    {
        PageSettings pageSettings = new(CreateMissingPrinterSettings());

        Assert.Throws<InvalidPrinterException>(() => pageSettings.Bounds);
        Assert.Throws<InvalidPrinterException>(() => pageSettings.PaperSize);
        Assert.Throws<InvalidPrinterException>(() => pageSettings.PaperSource);
        Assert.Throws<InvalidPrinterException>(() => pageSettings.PrinterResolution);
        Assert.Throws<InvalidPrinterException>(() => pageSettings.PrintableArea);
        Assert.Throws<InvalidPrinterException>(() => pageSettings.HardMarginX);
        Assert.Throws<InvalidPrinterException>(() => pageSettings.HardMarginY);
    }

    // Scenario: values supplied explicitly by the caller do not need the driver, so they remain readable
    // for a missing printer while driver-derived values still fail.
    [Fact]
    public void PageSettings_ExplicitValues_MissingPrinter_ReturnCallerValues()
    {
        PaperSize paperSize = new("Custom", 400, 600);
        PaperSource paperSource = new() { SourceName = "Tray" };
        PrinterResolution resolution = new() { X = 300, Y = 300 };
        PageSettings pageSettings = new(CreateMissingPrinterSettings())
        {
            Color = true,
            Landscape = true,
            PaperSize = paperSize,
            PaperSource = paperSource,
            PrinterResolution = resolution
        };

        Assert.True(pageSettings.Color);
        Assert.True(pageSettings.Landscape);
        Assert.Same(paperSize, pageSettings.PaperSize);
        Assert.Same(paperSource, pageSettings.PaperSource);
        Assert.Same(resolution, pageSettings.PrinterResolution);
        Assert.Throws<InvalidPrinterException>(() => pageSettings.PrintableArea);
    }

    // Scenario: printing to a missing printer through the standard controller raises BeginPrint, then fails
    // with InvalidPrinterException before any page is rendered. Output is redirected to a temporary file so
    // that a regression which substituted another printer could not submit a physical print job.
    [Fact]
    public void PrintDocument_Print_MissingPrinter_ThrowsBeforePrintingPages()
    {
        string outputPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.prn");
        PrinterSettings settings = CreateMissingPrinterSettings();
        settings.PrintToFile = true;
        settings.PrintFileName = outputPath;

        using PrintDocument document = new()
        {
            PrinterSettings = settings,
            PrintController = new StandardPrintController()
        };

        int beginPrintCount = 0;
        int queryPageSettingsCount = 0;
        int printPageCount = 0;
        document.BeginPrint += (sender, e) =>
        {
            Assert.Equal(PrintAction.PrintToFile, e.PrintAction);
            beginPrintCount++;
        };

        document.QueryPageSettings += (sender, e) => queryPageSettingsCount++;
        document.PrintPage += (sender, e) => printPageCount++;

        try
        {
            InvalidPrinterException exception = Assert.Throws<InvalidPrinterException>(document.Print);
            Assert.Contains(s_missingPrinterName, exception.Message);
            Assert.Equal(1, beginPrintCount);
            Assert.Equal(0, queryPageSettingsCount);
            Assert.Equal(0, printPageCount);
            Assert.False(File.Exists(outputPath));
        }
        finally
        {
            if (File.Exists(outputPath))
            {
                File.Delete(outputPath);
            }
        }
    }

    // Scenario: print preview also needs the printer driver, so previewing for a missing printer throws and
    // produces no preview pages instead of rendering against a substitute device.
    [Fact]
    public void PrintDocument_Print_PreviewMissingPrinter_ThrowsWithoutPreviewPages()
    {
        PreviewPrintController controller = new();
        using PrintDocument document = new()
        {
            PrinterSettings = CreateMissingPrinterSettings(),
            PrintController = controller
        };

        int printPageCount = 0;
        document.PrintPage += (sender, e) => printPageCount++;

        Assert.Throws<InvalidPrinterException>(document.Print);
        Assert.Equal(0, printPageCount);
        Assert.Empty(controller.GetPreviewPageInfo());
    }

    // Scenario: the exception message identifies the missing printer, and default-printer settings use a
    // distinct "no printers" message rather than an empty printer name.
    [Fact]
    public void InvalidPrinterException_Ctor_MissingPrinter_MessageNamesPrinter()
    {
        PrinterSettings settings = CreateMissingPrinterSettings();

        InvalidPrinterException exception = new(settings);

        Assert.Contains(s_missingPrinterName, exception.Message);
        Assert.NotEqual(new InvalidPrinterException(new PrinterSettings()).Message, exception.Message);
    }
}
