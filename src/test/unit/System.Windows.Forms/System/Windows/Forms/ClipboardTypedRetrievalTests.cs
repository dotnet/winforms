// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Imaging;
using System.Reflection.Metadata;
using System.Windows.Forms.TestUtilities;

namespace System.Windows.Forms.Tests;

// These tests cover only argument validation that Clipboard.TryGetData completes before it reads the clipboard, so
// they never touch the system clipboard. Each test requires an MTA thread, where any clipboard access would throw
// ThreadStateException before the system clipboard is opened.
public class ClipboardTypedRetrievalTests
{
    private static Type? SerializableTestDataResolver(TypeName typeName) =>
        typeName.FullName == typeof(SerializableTestData).FullName ? typeof(SerializableTestData) : null;

    // Scenario: Clipboard.TryGetData validates the requested type against predefined formats first, so an
    // incompatible combination throws NotSupportedException from both overloads without reading the clipboard.
    [Fact] // x-thread
    public void TryGetData_IncompatiblePredefinedFormatAndType_ThrowsNotSupportedException()
    {
        Thread.CurrentThread.GetApartmentState().Should().Be(ApartmentState.MTA);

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
        Thread.CurrentThread.GetApartmentState().Should().Be(ApartmentState.MTA);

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
        Thread.CurrentThread.GetApartmentState().Should().Be(ApartmentState.MTA);

        Action tryGetData = () => Clipboard.TryGetData("something custom", resolver: null!, out string? _);
        tryGetData.Should().Throw<ArgumentNullException>().WithParameterName("resolver");
    }
}
