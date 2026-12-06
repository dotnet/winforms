// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Imaging;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;
using System.Windows.Forms.TestUtilities;

namespace System.Windows.Forms.Tests;

// Each registered Clipboard format is an OS singleton, so these tests must not run alongside other Clipboard tests.
[Collection("Sequential")]
[UISettings(MaxAttempts = 3)] // Try up to 3 times before failing.
public class ClipboardTypedRetrievalTests
{
    private static Type? SerializableTestDataResolver(TypeName typeName) =>
        typeName.FullName == typeof(SerializableTestData).FullName ? typeof(SerializableTestData) : null;

    // Argument checks run on a non-STA thread, where any clipboard access throws ThreadStateException. This proves
    // the expected result is produced before Clipboard.TryGetData reads the clipboard.
    private static void AssertClipboardAccessRequiresSta()
    {
        Thread.CurrentThread.GetApartmentState().Should().NotBe(ApartmentState.STA);
        Action getDataObject = () => Clipboard.GetDataObject();
        getDataObject.Should().Throw<ThreadStateException>();
    }

    // Scenario: Clipboard.TryGetData validates the requested type against predefined formats first, so an
    // incompatible combination throws NotSupportedException from both overloads without reading the clipboard.
    [Fact] // x-thread
    public void TryGetData_IncompatiblePredefinedFormatAndType_ThrowsNotSupportedException()
    {
        AssertClipboardAccessRequiresSta();

        Action[] tryGetDataCalls =
        [
            () => Clipboard.TryGetData(DataFormats.UnicodeText, out string[]? _),
            () => Clipboard.TryGetData(DataFormats.FileDrop, out string? _),
            () => Clipboard.TryGetData(DataFormats.Bitmap, out Metafile? _),
            () => Clipboard.TryGetData(DataFormats.Text, SerializableTestDataResolver, out SerializableTestData? _),
            () => Clipboard.TryGetData(DataFormats.Bitmap, SerializableTestDataResolver, out object? _)
        ];

        foreach (Action tryGetData in tryGetDataCalls)
        {
            tryGetData.Should().Throw<NotSupportedException>()
                .WithMessage(expectedWildcardPattern: ResourceStrings.InvalidTypeFormatCombinationMessage);
        }
    }

    // Scenario: A null, empty or whitespace format cannot identify clipboard data, so Clipboard.TryGetData returns
    // false with default data from both overloads without reading the clipboard.
    [Theory] // x-thread
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void TryGetData_NullOrWhitespaceFormat_ReturnsFalse(string? format)
    {
        AssertClipboardAccessRequiresSta();

        Clipboard.TryGetData(format!, out string? text).Should().BeFalse();
        text.Should().BeNull();

        Clipboard.TryGetData(format!, SerializableTestDataResolver, out SerializableTestData? data).Should().BeFalse();
        data.Should().BeNull();
    }

    // Scenario: The Clipboard.TryGetData resolver overload requires a resolver and throws ArgumentNullException
    // when it is null, before reading the clipboard.
    [Fact] // x-thread
    public void TryGetData_NullResolver_ThrowsArgumentNullException()
    {
        AssertClipboardAccessRequiresSta();

        Action tryGetData = () => Clipboard.TryGetData("something custom", resolver: null!, out string? _);
        tryGetData.Should().Throw<ArgumentNullException>().WithParameterName("resolver");
    }

    // Scenario: When an in-process custom IDataObject lacking ITypedDataObject is placed on the clipboard without
    // copying, Clipboard.TryGetData throws NotSupportedException naming the missing interface even though the data
    // is present and readable through the legacy GetData path.
    [WinFormsFact]
    public void TryGetData_UntypedDataObjectOnClipboard_ThrowsTypedInterfaceNotImplemented()
    {
        SerializableTestData expected = new();
        UntypedDataObject untyped = new();
        untyped.SetData(UntypedDataObject.s_format, expected);
        string format = UntypedDataObject.s_format;

        // Only clear the clipboard once this test has successfully placed its own data on it.
        Clipboard.SetDataObject(untyped, copy: false);
        try
        {
            Clipboard.GetDataObject().Should().BeSameAs(untyped);

            Action tryGetData = () => Clipboard.TryGetData(format, out SerializableTestData? _);
            tryGetData.Should().Throw<NotSupportedException>()
                .WithMessage(expectedWildcardPattern: ResourceStrings.TypedInterfaceNotImplemented);

            Action tryGetDataWithResolver = () => Clipboard.TryGetData(format, SerializableTestDataResolver, out SerializableTestData? _);
            tryGetDataWithResolver.Should().Throw<NotSupportedException>()
                .WithMessage(expectedWildcardPattern: ResourceStrings.TypedInterfaceNotImplemented);

#pragma warning disable WFDEV005 // Type or member is obsolete
            Clipboard.GetData(format).Should().BeSameAs(expected);
#pragma warning restore WFDEV005
        }
        finally
        {
            // Best-effort cleanup: only clear data this test still owns, and never mask the test's own failure.
            try
            {
                if (ReferenceEquals(Clipboard.GetDataObject(), untyped))
                {
                    Clipboard.Clear();
                }
            }
            catch (ExternalException)
            {
            }
        }
    }
}
