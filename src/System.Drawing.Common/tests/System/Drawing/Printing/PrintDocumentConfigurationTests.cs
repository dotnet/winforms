// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Printing.Tests;

/// <summary>
///  Verifies how <see cref="PrintDocument"/> wires its printer and page settings together using only
///  managed object identity, without querying any printer device.
/// </summary>
/// <remarks>
///  <para>
///   Identity checks compare references and report constant messages, so a failure never formats
///   printer or page settings, whose string forms can query the printer.
///  </para>
/// </remarks>
public class PrintDocumentConfigurationTests
{
    // A new document owns page settings that are bound to its own printer settings, rather than
    // sharing the printer's default page settings instance.
    [Fact]
    public void Ctor_Default_PageSettingsUseDocumentPrinterSettings()
    {
        using PrintDocument document = new();

        Assert.NotNull(document.PrinterSettings);
        Assert.NotNull(document.DefaultPageSettings);
        AssertSame(
            document.PrinterSettings,
            document.DefaultPageSettings.PrinterSettings,
            "The document's page settings should use the document's printer settings.");
        AssertNotSame(
            document.PrinterSettings.DefaultPageSettings,
            document.DefaultPageSettings,
            "A new document should not share the printer's default page settings.");
    }

    // While the page settings have not been assigned explicitly, each printer assignment replaces
    // them with that printer's default page settings.
    [Fact]
    public void PrinterSettings_SetWithImplicitPageSettings_AdoptsPrinterDefaultPageSettings()
    {
        using PrintDocument document = new();
        PrinterSettings first = new();
        PrinterSettings second = new();

        document.PrinterSettings = first;
        AssertSame(first, document.PrinterSettings, "The first printer settings should be stored.");
        AssertSame(
            first.DefaultPageSettings,
            document.DefaultPageSettings,
            "Implicit page settings should be the first printer's defaults.");

        document.PrinterSettings = second;
        AssertSame(second, document.PrinterSettings, "The second printer settings should be stored.");
        AssertSame(
            second.DefaultPageSettings,
            document.DefaultPageSettings,
            "Implicit page settings should be the second printer's defaults.");
    }

    // Reassigning the printer settings the document already uses still replaces its own initial page
    // settings with that printer's default page settings while the pages are implicit.
    [Fact]
    public void PrinterSettings_AssignCurrentInstanceWithImplicitPageSettings_AdoptsPrinterDefaultPageSettings()
    {
        using PrintDocument document = new();
        PrinterSettings current = document.PrinterSettings;
        PageSettings initialPageSettings = document.DefaultPageSettings;

        document.PrinterSettings = current;

        AssertSame(current, document.PrinterSettings, "The current printer settings should be kept.");
        AssertSame(
            current.DefaultPageSettings,
            document.DefaultPageSettings,
            "Implicit page settings should be the current printer's defaults.");
        AssertNotSame(
            initialPageSettings,
            document.DefaultPageSettings,
            "The document's initial page settings should be replaced.");
    }

    // Clearing the printer settings substitutes a new printer settings instance; implicit page
    // settings then follow that replacement's defaults.
    [Fact]
    public void PrinterSettings_SetNullWithImplicitPageSettings_UsesReplacementDefaults()
    {
        using PrintDocument document = new();
        PrinterSettings original = document.PrinterSettings;

        document.PrinterSettings = null;

        PrinterSettings replacement = document.PrinterSettings;
        Assert.NotNull(replacement);
        AssertNotSame(original, replacement, "Null printer settings should be replaced by a new instance.");
        AssertSame(
            replacement.DefaultPageSettings,
            document.DefaultPageSettings,
            "Implicit page settings should be the replacement printer's defaults.");
    }

    // Once page settings are assigned explicitly, including by assigning null, changing or clearing
    // the printer settings keeps those page settings and does not rebind them to the new printer.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PrinterSettings_SetWithExplicitPageSettings_RetainsPageSettings(bool assignNull)
    {
        using PrintDocument document = new();
        PageSettings? explicitPageSettings = assignNull ? null : new PageSettings();
        document.DefaultPageSettings = explicitPageSettings;

        PageSettings retained = document.DefaultPageSettings;
        PrinterSettings retainedPrinterSettings = retained.PrinterSettings;
        if (explicitPageSettings is not null)
        {
            AssertSame(explicitPageSettings, retained, "The assigned page settings should be stored.");
        }

        PrinterSettings newPrinterSettings = new();
        document.PrinterSettings = newPrinterSettings;
        AssertSame(newPrinterSettings, document.PrinterSettings, "The new printer settings should be stored.");
        AssertSame(retained, document.DefaultPageSettings, "Explicit page settings should survive a printer change.");
        AssertSame(
            retainedPrinterSettings,
            retained.PrinterSettings,
            "Explicit page settings should not be rebound to the new printer.");
        AssertNotSame(
            newPrinterSettings.DefaultPageSettings,
            document.DefaultPageSettings,
            "Explicit page settings should not be replaced by the new printer's defaults.");

        document.PrinterSettings = null;
        Assert.NotNull(document.PrinterSettings);
        AssertNotSame(
            newPrinterSettings,
            document.PrinterSettings,
            "Null printer settings should be replaced by a new instance.");
        AssertSame(
            retained,
            document.DefaultPageSettings,
            "Explicit page settings should survive clearing the printer.");
        AssertSame(
            retainedPrinterSettings,
            retained.PrinterSettings,
            "Explicit page settings should not be rebound to the replacement printer.");
    }

    // Explicit page settings assigned after the document has adopted a printer's defaults stay in
    // place when the same printer settings are assigned again.
    [Fact]
    public void PrinterSettings_ReassignAfterExplicitPageSettings_RetainsPageSettings()
    {
        using PrintDocument document = new();
        PrinterSettings printerSettings = new();
        document.PrinterSettings = printerSettings;
        AssertSame(
            printerSettings.DefaultPageSettings,
            document.DefaultPageSettings,
            "Implicit page settings should be the printer's defaults.");

        PageSettings explicitPageSettings = new(printerSettings);
        document.DefaultPageSettings = explicitPageSettings;
        document.PrinterSettings = printerSettings;

        AssertSame(printerSettings, document.PrinterSettings, "The printer settings should be kept.");
        AssertSame(
            explicitPageSettings,
            document.DefaultPageSettings,
            "Explicit page settings should survive reassigning the printer.");
        AssertNotSame(
            printerSettings.DefaultPageSettings,
            document.DefaultPageSettings,
            "Explicit page settings should not be replaced by the printer's defaults.");
    }

    // Assigning the page settings the document already exposes still marks them as explicit, so a
    // later printer change keeps them instead of adopting the new printer's defaults.
    [Fact]
    public void DefaultPageSettings_AssignCurrentInstance_RetainsPageSettingsOnPrinterChange()
    {
        using PrintDocument document = new();
        PageSettings current = document.DefaultPageSettings;
        document.DefaultPageSettings = current;

        PrinterSettings newPrinterSettings = new();
        document.PrinterSettings = newPrinterSettings;

        AssertSame(newPrinterSettings, document.PrinterSettings, "The new printer settings should be stored.");
        AssertSame(current, document.DefaultPageSettings, "Reassigned page settings should survive a printer change.");
        AssertNotSame(
            newPrinterSettings.DefaultPageSettings,
            document.DefaultPageSettings,
            "Reassigned page settings should not be replaced by the new printer's defaults.");
    }

    private static void AssertSame(object expected, object actual, string message)
        => Assert.True(ReferenceEquals(expected, actual), message);

    private static void AssertNotSame(object unexpected, object actual, string message)
        => Assert.False(ReferenceEquals(unexpected, actual), message);
}
