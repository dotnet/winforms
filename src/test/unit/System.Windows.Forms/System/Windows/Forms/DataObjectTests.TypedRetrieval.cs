// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection.Metadata;
using System.Windows.Forms.TestUtilities;

namespace System.Windows.Forms.Tests;

public partial class DataObjectTests
{
    public static TheoryData<string> TypedRetrieval_StringOnlyFormats =>
    [
        DataFormats.Text,
        DataFormats.UnicodeText,
        DataFormats.StringFormat,
        DataFormats.Rtf,
        DataFormats.Html,
        DataFormats.OemText
    ];

    public static TheoryData<string> TypedRetrieval_FileDropFormats =>
    [
        DataFormats.FileDrop,
        "FileName",
        "FileNameW"
    ];

    // Scenario: Text-like predefined formats only hold strings, so asking for a string array through any typed
    // overload, the ITypedDataObject view or the IDataObject extensions is rejected with NotSupportedException
    // before the data object's TryGetDataCore override is consulted.
    [Theory]
    [MemberData(nameof(TypedRetrieval_StringOnlyFormats))]
    public void TryGetData_StringOnlyFormat_StringArrayType_ThrowsBeforeTryGetDataCore(string format) =>
        AssertIncompatibleTypeThrowsBeforeTryGetDataCore<string[]>(format);

    // Scenario: File drop formats only hold string arrays, so asking for a single string is rejected with
    // NotSupportedException before TryGetDataCore runs, even though the payload is text based.
    [Theory]
    [MemberData(nameof(TypedRetrieval_FileDropFormats))]
    public void TryGetData_FileDropFormat_StringType_ThrowsBeforeTryGetDataCore(string format) =>
        AssertIncompatibleTypeThrowsBeforeTryGetDataCore<string>(format);

    // Scenario: Bitmap formats accept exactly Bitmap or Image; another Image-derived type such as Metafile is
    // rejected with NotSupportedException before TryGetDataCore runs.
    [Theory]
    [CommonMemberData(typeof(DataObjectTestHelpers), nameof(DataObjectTestHelpers.BitmapFormat))]
    public void TryGetData_BitmapFormat_MetafileType_ThrowsBeforeTryGetDataCore(string format) =>
        AssertIncompatibleTypeThrowsBeforeTryGetDataCore<Metafile>(format);

    // Scenario: Text-like predefined formats requested as string pass validation, so every typed overload
    // reaches TryGetDataCore and returns the value it produces.
    [Theory]
    [MemberData(nameof(TypedRetrieval_StringOnlyFormats))]
    public void TryGetData_StringOnlyFormat_StringType_ReturnsTryGetDataCoreResult(string format) =>
        AssertCompatibleTypeReturnsTryGetDataCoreResult(format, "text");

    // Scenario: File drop formats requested as string arrays pass validation and return the value produced by
    // TryGetDataCore.
    [Theory]
    [MemberData(nameof(TypedRetrieval_FileDropFormats))]
    public void TryGetData_FileDropFormat_StringArrayType_ReturnsTryGetDataCoreResult(string format) =>
        AssertCompatibleTypeReturnsTryGetDataCoreResult(format, new[] { "file.txt" });

    // Scenario: Bitmap formats requested as Bitmap or as Image pass validation and return the value produced by
    // TryGetDataCore.
    [Theory]
    [CommonMemberData(typeof(DataObjectTestHelpers), nameof(DataObjectTestHelpers.BitmapFormat))]
    public void TryGetData_BitmapFormat_BitmapAndImageTypes_ReturnTryGetDataCoreResult(string format)
    {
        using Bitmap bitmap = new(1, 1);
        AssertCompatibleTypeReturnsTryGetDataCoreResult(format, bitmap);
        AssertCompatibleTypeReturnsTryGetDataCoreResult<Image>(format, bitmap);
    }

    // Scenario: A null, empty or whitespace format can never identify data, so every typed overload returns
    // false with default data and does not call TryGetDataCore.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public void TryGetData_NullOrWhitespaceFormat_ReturnsFalseWithoutCallingTryGetDataCore(string? format)
    {
        DataObjectOverridesTryGetDataCore dataObject = new(
            format!,
            DataObjectOverridesTryGetDataCore.Resolver,
            autoConvert: true,
            typeof(string),
            resultToReturn: true,
            dataToReturn: "unexpected");

        dataObject.TryGetData(format!, out string? data).Should().BeFalse();
        data.Should().BeNull();
        dataObject.TryGetData(format!, autoConvert: true, out data).Should().BeFalse();
        data.Should().BeNull();
        dataObject.TryGetData(format!, autoConvert: false, out data).Should().BeFalse();
        data.Should().BeNull();
        dataObject.TryGetData(format!, DataObjectOverridesTryGetDataCore.Resolver, autoConvert: true, out data).Should().BeFalse();
        data.Should().BeNull();
        dataObject.TryGetData(format!, DataObjectOverridesTryGetDataCore.Resolver, autoConvert: false, out data).Should().BeFalse();
        data.Should().BeNull();

        dataObject.Count.Should().Be(0);
    }

    // Scenario: The resolver overload requires a resolver; passing null throws ArgumentNullException from both the
    // DataObject method and the IDataObject extension without calling TryGetDataCore.
    [Theory]
    [BoolData]
    public void TryGetData_NullResolver_ThrowsArgumentNullExceptionWithoutCallingTryGetDataCore(bool autoConvert)
    {
        string format = "something custom";
        DataObjectOverridesTryGetDataCore dataObject = new(format, resolver: null, autoConvert);
        IDataObject untypedView = dataObject;

        Action tryGetData = () => dataObject.TryGetData(format, resolver: null!, autoConvert, out string? _);
        tryGetData.Should().Throw<ArgumentNullException>().WithParameterName("resolver");

        Action extensionTryGetData = () => untypedView.TryGetData(format, resolver: null!, autoConvert, out string? _);
        extensionTryGetData.Should().Throw<ArgumentNullException>().WithParameterName("resolver");

        dataObject.Count.Should().Be(0);
    }

    // Scenario: When TryGetDataCore reports failure, the typed overloads return false and default data instead of
    // throwing, for both predefined and custom formats.
    [Theory]
    [BoolData]
    public void TryGetData_TryGetDataCoreFails_ReturnsFalseAndDefault(bool autoConvert)
    {
        DataObjectOverridesTryGetDataCore predefined = new(DataFormats.UnicodeText, resolver: null, autoConvert);
        predefined.TryGetData(DataFormats.UnicodeText, autoConvert, out string? text).Should().BeFalse();
        text.Should().BeNull();
        predefined.Count.Should().Be(1);

        DataObjectOverridesTryGetDataCore custom = new("something custom", DataObjectOverridesTryGetDataCore.Resolver, autoConvert);
        custom.TryGetData("something custom", DataObjectOverridesTryGetDataCore.Resolver, autoConvert, out text).Should().BeFalse();
        text.Should().BeNull();
        custom.Count.Should().Be(1);
    }

    // Scenario: Typed retrieval from a real DataObject returns false and default data, rather than throwing, when a
    // compatible predefined format is missing or when stored data is not of the requested type.
    [Theory]
    [BoolData]
    public void TryGetData_MissingOrMismatchedStoredData_ReturnsFalseAndDefault(bool autoConvert)
    {
        DataObject dataObject = new();
        dataObject.SetData(DataFormats.UnicodeText, "text");
        dataObject.SetData("something custom", 5);

        dataObject.TryGetData(DataFormats.Rtf, autoConvert, out string? text).Should().BeFalse();
        text.Should().BeNull();
        dataObject.TryGetData(DataFormats.FileDrop, autoConvert, out string[]? files).Should().BeFalse();
        files.Should().BeNull();
        dataObject.TryGetData(DataFormats.Bitmap, autoConvert, out Bitmap? bitmap).Should().BeFalse();
        bitmap.Should().BeNull();
        dataObject.TryGetData("something custom", autoConvert, out text).Should().BeFalse();
        text.Should().BeNull();

        dataObject.TryGetData("something custom", autoConvert, out int value).Should().BeTrue();
        value.Should().Be(5);
    }

    // Scenario: A DataObject that wraps a custom IDataObject lacking ITypedDataObject rejects typed retrieval with
    // NotSupportedException even when the data is present, while the legacy GetData path still returns it.
    [Theory]
    [BoolData]
    public void TryGetData_WrappedUntypedDataObject_ThrowsNotSupportedException(bool autoConvert)
    {
        SerializableTestData expected = new();
        UntypedDataObject untyped = new();
        untyped.SetData(UntypedDataObject.s_format, expected);
        DataObject wrapper = new(untyped);
        string format = UntypedDataObject.s_format;

        Action[] tryGetDataCalls =
        [
            () => wrapper.TryGetData(format, out SerializableTestData? _),
            () => wrapper.TryGetData(format, autoConvert, out SerializableTestData? _),
            () => wrapper.TryGetData(format, SerializableTestDataResolver, autoConvert, out SerializableTestData? _)
        ];

        foreach (Action tryGetData in tryGetDataCalls)
        {
            tryGetData.Should().Throw<NotSupportedException>()
                .WithMessage(expectedWildcardPattern: ResourceStrings.TypedInterfaceNotImplemented);
        }

#pragma warning disable WFDEV005 // Type or member is obsolete
        wrapper.GetData(format, autoConvert).Should().BeSameAs(expected);
#pragma warning restore WFDEV005
    }

    // Scenario: Calling the IDataObject typed extensions on a custom IDataObject lacking ITypedDataObject throws
    // NotSupportedException naming the missing interface, even when the requested data is present.
    [Theory]
    [BoolData]
    public void TryGetData_UntypedDataObjectExtension_ThrowsTypedInterfaceNotImplemented(bool autoConvert)
    {
        UntypedDataObject untyped = new();
        untyped.SetData(UntypedDataObject.s_format, new SerializableTestData());
        string format = UntypedDataObject.s_format;

        Action[] tryGetDataCalls =
        [
            () => untyped.TryGetData(out SerializableTestData? _),
            () => untyped.TryGetData(format, out SerializableTestData? _),
            () => untyped.TryGetData(format, autoConvert, out SerializableTestData? _),
            () => untyped.TryGetData(format, SerializableTestDataResolver, autoConvert, out SerializableTestData? _)
        ];

        foreach (Action tryGetData in tryGetDataCalls)
        {
            tryGetData.Should().Throw<NotSupportedException>()
                .WithMessage(expectedWildcardPattern: ResourceStrings.TypedInterfaceNotImplemented);
        }
    }

    private static Type? SerializableTestDataResolver(TypeName typeName) =>
        typeName.FullName == typeof(SerializableTestData).FullName ? typeof(SerializableTestData) : null;

    private static void AssertIncompatibleTypeThrowsBeforeTryGetDataCore<T>(string format)
    {
        DataObjectOverridesTryGetDataCore dataObject = new(
            format,
            DataObjectOverridesTryGetDataCore.Resolver,
            autoConvert: true,
            typeof(T),
            resultToReturn: true,
            dataToReturn: null);
        DataObject wrapper = new(dataObject);
        ITypedDataObject typedView = dataObject;
        IDataObject untypedView = dataObject;

        Action[] tryGetDataCalls =
        [
            () => dataObject.TryGetData(format, out T? _),
            () => dataObject.TryGetData(format, autoConvert: true, out T? _),
            () => dataObject.TryGetData(format, autoConvert: false, out T? _),
            () => dataObject.TryGetData(format, DataObjectOverridesTryGetDataCore.Resolver, autoConvert: true, out T? _),
            () => dataObject.TryGetData(format, DataObjectOverridesTryGetDataCore.Resolver, autoConvert: false, out T? _),
            () => wrapper.TryGetData(format, autoConvert: false, out T? _),
            () => wrapper.TryGetData(format, DataObjectOverridesTryGetDataCore.Resolver, autoConvert: true, out T? _),
            () => typedView.TryGetData(format, autoConvert: true, out T? _),
            () => untypedView.TryGetData(format, out T? _),
            () => untypedView.TryGetData(format, autoConvert: false, out T? _),
            () => untypedView.TryGetData(format, DataObjectOverridesTryGetDataCore.Resolver, autoConvert: true, out T? _)
        ];

        foreach (Action tryGetData in tryGetDataCalls)
        {
            tryGetData.Should().Throw<NotSupportedException>()
                .WithMessage(expectedWildcardPattern: ResourceStrings.InvalidTypeFormatCombinationMessage);
        }

        dataObject.Count.Should().Be(0);
    }

    private static void AssertCompatibleTypeReturnsTryGetDataCoreResult<T>(string format, T expected) where T : class
    {
        DataObjectOverridesTryGetDataCore autoConverting = new(
            format,
            resolver: null,
            autoConvert: true,
            typeof(T),
            resultToReturn: true,
            expected);
        autoConverting.TryGetData(format, out T? data).Should().BeTrue();
        data.Should().BeSameAs(expected);
        autoConverting.TryGetData(format, autoConvert: true, out data).Should().BeTrue();
        data.Should().BeSameAs(expected);
        autoConverting.Count.Should().Be(2);

        DataObjectOverridesTryGetDataCore notConverting = new(
            format,
            resolver: null,
            autoConvert: false,
            typeof(T),
            resultToReturn: true,
            expected);
        notConverting.TryGetData(format, autoConvert: false, out data).Should().BeTrue();
        data.Should().BeSameAs(expected);
        notConverting.Count.Should().Be(1);

        DataObjectOverridesTryGetDataCore resolving = new(
            format,
            DataObjectOverridesTryGetDataCore.Resolver,
            autoConvert: false,
            typeof(T),
            resultToReturn: true,
            expected);
        resolving.TryGetData(format, DataObjectOverridesTryGetDataCore.Resolver, autoConvert: false, out data).Should().BeTrue();
        data.Should().BeSameAs(expected);
        resolving.Count.Should().Be(1);
    }
}
