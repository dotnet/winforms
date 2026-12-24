// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.Formats.Nrbf;
using System.Reflection.Metadata;
using System.Runtime.Serialization.Formatters.Binary;
using Com = Windows.Win32.System.Com;

namespace System.Windows.Forms.Tests;

// Reads payloads that a legacy producer wrote with BinaryFormatter, the way another process places them on the
// clipboard or in a drag-and-drop data object, through the public DataObject read APIs.
public class DataObjectLegacyBinaryFormatTests
{
    private const string CustomFormat = "Legacy binary formatted payload";

    // FD9EA796-3B13-4370-A679-56106BB288FB, the marker that precedes binary formatted HGLOBAL content.
    private static readonly byte[] s_serializedObjectId =
    [
        0x96, 0xa7, 0x9e, 0xfd,
        0x13, 0x3b,
        0x70, 0x43,
        0xa6, 0x79, 0x56, 0x10, 0x6b, 0xb2, 0x88, 0xfb
    ];

    // Scenario: A legacy producer places a custom serializable type on a data object and the reader has not opted in
    // to BinaryFormatter. The payload can still be inspected as a SerializationRecord without instantiating the type.
    [WinFormsFact]
    public void TryGetData_SerializationRecord_CustomLegacyPayload_ReadsWithoutBinaryFormatter()
    {
        DataObject dataObject = CreateLegacyDataObject(CustomFormat, new LegacyPayload(42, "answer"));

        using BinaryFormatterScope formatterScope = new(enable: false);
        using BinaryFormatterInClipboardDragDropScope clipboardScope = new(enable: false);

        // SerializationRecord is abstract, so an unbounded custom format still asks for a resolver.
        Action withoutResolver = () => dataObject.TryGetData(CustomFormat, out SerializationRecord? _);
        withoutResolver.Should().Throw<NotSupportedException>()
            .WithMessage(expectedWildcardPattern: ResourceStrings.TypeRequiresResolver);

        // The record is returned before any type is resolved, so even a resolver that rejects every type works.
        dataObject.TryGetData(
            CustomFormat,
            RejectAllResolver,
            autoConvert: false,
            out SerializationRecord? record).Should().BeTrue();

        ClassRecord classRecord = record.Should().BeAssignableTo<ClassRecord>().Subject;
        classRecord.TypeNameMatches(typeof(LegacyPayload)).Should().BeTrue();
        classRecord.GetInt32(nameof(LegacyPayload.Id)).Should().Be(42);
        classRecord.GetClassRecord(nameof(LegacyPayload.Child))!
            .GetString(nameof(LegacyChild.Text)).Should().Be("answer");
    }

    // Scenario: A restricted predefined format carries a binary formatted custom type. Even with every switch enabled
    // and a permissive resolver, the payload is never handed to BinaryFormatter, but it can still be inspected safely.
    // DataFormats.CommaSeparatedValue, DataFormats.Tiff and DataFormats.Dif.
    [WinFormsTheory]
    [InlineData("Csv")]
    [InlineData("TaggedImageFileFormat")]
    [InlineData("DataInterchangeFormat")]
    public void TryGetData_RestrictedFormat_CustomLegacyPayload_NeverUsesBinaryFormatter(string format)
    {
        DataObject dataObject = CreateLegacyDataObject(format, new LegacyPayload(7, "restricted"));

        using BinaryFormatterScope formatterScope = new(enable: true);
        using BinaryFormatterInClipboardDragDropScope clipboardScope = new(enable: true);

        dataObject.TryGetData(format, AllowLegacyTypesResolver, autoConvert: false, out LegacyPayload? payload)
            .Should().BeFalse();
        payload.Should().BeNull();
#pragma warning disable WFDEV005 // Type or member is obsolete
        dataObject.GetData(format).Should().BeNull();
#pragma warning restore WFDEV005

        // Restricted formats don't require a resolver to inspect the record.
        dataObject.TryGetData(format, out SerializationRecord? record).Should().BeTrue();
        record!.TypeNameMatches(typeof(LegacyPayload)).Should().BeTrue();
    }

    // Scenario: Built-in types written by a legacy BinaryFormatter producer are decoded by the safe NRBF reader, so
    // both the constrained typed API and the obsolete untyped API return them with BinaryFormatter disabled.
    [WinFormsFact]
    public void TryGetData_BuiltInLegacyPayloads_ReadWithoutBinaryFormatter()
    {
        AssertSafeRead(new List<string> { "one", "two" });
        AssertSafeRead(new int[] { 1, 2, 3 });
        AssertSafeRead(new DateTime(2024, 1, 2, 3, 4, 5, DateTimeKind.Utc));
        AssertSafeRead(123.45m);
        AssertSafeRead(new Hashtable { ["key"] = "value" });

        static void AssertSafeRead<T>(T value) where T : notnull
        {
            DataObject dataObject = CreateLegacyDataObject(CustomFormat, value);

            using BinaryFormatterScope formatterScope = new(enable: false);
            using BinaryFormatterInClipboardDragDropScope clipboardScope = new(enable: false);

            dataObject.TryGetData(CustomFormat, out T? typed).Should().BeTrue();
            typed.Should().BeEquivalentTo(value);
#pragma warning disable WFDEV005 // Type or member is obsolete
            dataObject.GetData(CustomFormat).Should().BeEquivalentTo(value);
#pragma warning restore WFDEV005
        }
    }

    // Scenario: A custom legacy type falls back to BinaryFormatter only when the runtime switch, the clipboard and
    // drag-and-drop switch, and a resolver are all present. Missing any one of them reads nothing.
    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void TryGetData_CustomLegacyPayload_RequiresBothSwitchesAndResolver(bool runtimeSwitch, bool clipboardSwitch)
    {
        LegacyPayload value = new(5, "gated");
        DataObject dataObject = CreateLegacyDataObject(CustomFormat, value);

        using BinaryFormatterScope formatterScope = new(enable: runtimeSwitch);
        using BinaryFormatterInClipboardDragDropScope clipboardScope = new(enable: clipboardSwitch);

        // Without a resolver the typed API never reaches BinaryFormatter.
        dataObject.TryGetData(CustomFormat, out LegacyPayload? payload).Should().BeFalse();
        payload.Should().BeNull();

        bool expected = runtimeSwitch && clipboardSwitch;
        dataObject.TryGetData(CustomFormat, AllowLegacyTypesResolver, autoConvert: false, out payload)
            .Should().Be(expected);

        if (expected)
        {
            payload.Should().BeEquivalentTo(value);
        }
        else
        {
            payload.Should().BeNull();
        }
    }

    // Scenario: With the full BinaryFormatter opt-in, the resolver still restricts the fallback. Rejecting a nested
    // type, rejecting the root type, or asking for an unrelated root type all fail to read the payload.
    [WinFormsFact]
    public void TryGetData_CustomLegacyPayload_ResolverRestrictsBinaryFormatter()
    {
        DataObject dataObject = CreateLegacyDataObject(CustomFormat, new LegacyPayload(9, "restricted"));

        using BinaryFormatterScope formatterScope = new(enable: true);
        using BinaryFormatterInClipboardDragDropScope clipboardScope = new(enable: true);

        dataObject.TryGetData(CustomFormat, RootOnlyResolver, autoConvert: false, out LegacyPayload? payload)
            .Should().BeFalse();
        payload.Should().BeNull();

        dataObject.TryGetData(CustomFormat, RejectAllResolver, autoConvert: false, out payload).Should().BeFalse();
        payload.Should().BeNull();

        dataObject.TryGetData(CustomFormat, AllowLegacyTypesResolver, autoConvert: false, out LegacyChild? child)
            .Should().BeFalse();
        child.Should().BeNull();

        static Type? RootOnlyResolver(TypeName typeName) =>
            typeName.FullName == typeof(LegacyPayload).FullName
                ? typeof(LegacyPayload)
                : throw new NotSupportedException(typeName.FullName);
    }

    // Scenario: The obsolete untyped GetData is not equivalent to the constrained TryGetData. Once BinaryFormatter is
    // fully enabled, GetData instantiates the custom legacy type without any resolver, while TryGetData still refuses.
    [WinFormsFact]
    public void GetData_CustomLegacyPayload_IsNotConstrainedLikeTryGetData()
    {
        LegacyPayload value = new(11, "unconstrained");
        DataObject dataObject = CreateLegacyDataObject(CustomFormat, value);

#pragma warning disable WFDEV005 // Type or member is obsolete
        using (BinaryFormatterScope disabledScope = new(enable: false))
        using (BinaryFormatterInClipboardDragDropScope disabledClipboardScope = new(enable: false))
        {
            // Without the opt-in, the untyped API can't read the custom type either.
            dataObject.GetData(CustomFormat).Should().BeNull();
        }

        using BinaryFormatterScope formatterScope = new(enable: true);
        using BinaryFormatterInClipboardDragDropScope clipboardScope = new(enable: true);

        dataObject.GetData(CustomFormat).Should().BeOfType<LegacyPayload>().Which.Should().BeEquivalentTo(value);
        dataObject.GetData(CustomFormat, autoConvert: false).Should().BeOfType<LegacyPayload>();
#pragma warning restore WFDEV005

        dataObject.TryGetData(CustomFormat, out LegacyPayload? payload).Should().BeFalse();
        payload.Should().BeNull();

        Action asObject = () => dataObject.TryGetData(CustomFormat, out object? _);
        asObject.Should().Throw<NotSupportedException>()
            .WithMessage(expectedWildcardPattern: ResourceStrings.TypeRequiresResolver);
    }

    private static unsafe DataObject CreateLegacyDataObject(string format, object value)
    {
        using MemoryStream stream = new();
        stream.Write(s_serializedObjectId);

        using (BinaryFormatterScope scope = new(enable: true))
        {
#pragma warning disable SYSLIB0011 // Type or member is obsolete
            new BinaryFormatter().Serialize(stream, value);
#pragma warning restore SYSLIB0011
        }

        // Streams are copied to the HGLOBAL as is, so the reader sees exactly the legacy producer's bytes.
        DataObject source = new();
        source.SetData(format, new MemoryStream(stream.ToArray()));
        using var comDataObject = ComHelpers.GetComScope<Com.IDataObject>(source);
        return new DataObject(comDataObject.Value);
    }

    private static Type? AllowLegacyTypesResolver(TypeName typeName) =>
        typeName.FullName == typeof(LegacyPayload).FullName ? typeof(LegacyPayload)
        : typeName.FullName == typeof(LegacyChild).FullName ? typeof(LegacyChild)
        : throw new NotSupportedException(typeName.FullName);

    private static Type? RejectAllResolver(TypeName typeName) => throw new NotSupportedException(typeName.FullName);

    [Serializable]
    private sealed class LegacyPayload
    {
        public LegacyPayload(int id, string text)
        {
            Id = id;
            Child = new LegacyChild { Text = text };
        }

        public int Id;
        public LegacyChild? Child;
    }

    [Serializable]
    private sealed class LegacyChild
    {
        public string? Text;
    }
}
