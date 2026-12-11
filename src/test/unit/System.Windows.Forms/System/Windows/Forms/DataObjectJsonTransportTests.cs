// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Formats.Nrbf;
using System.Reflection.Metadata;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Com = Windows.Win32.System.Com;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests JSON data transfer through in-memory managed and native data objects without accessing the clipboard.
/// </summary>
public class DataObjectJsonTransportTests
{
    private const string CustomFormat = "DataObject JSON transport payload";

    // Scenario: both setter overloads capture a JSON snapshot, including nested nulls, rather than retaining
    // the original object or returning a previously deserialized instance.
    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void JsonSnapshot_ManagedRetrieval_IsIndependent(bool explicitFormat)
    {
        JsonPayload original = new() { Id = 42, Values = ["first", null] };
        DataObject source = new();
        string format = explicitFormat ? CustomFormat : typeof(JsonPayload).FullName!;
        if (explicitFormat)
        {
            source.SetDataAsJson(format, original);
        }
        else
        {
            source.SetDataAsJson(original);
        }

        original.Id = -1;
        original.Values![0] = "changed";
        source.GetFormats(autoConvert: false).Should().Equal(format);
        source.TryGetData(format, out JsonPayload? first).Should().BeTrue();
        first.Should().NotBeSameAs(original);
        first!.Id.Should().Be(42);
        first.Values.Should().Equal("first", null);

        first.Id = 0;
        first.Values![0] = "changed again";
        source.TryGetData(format, out JsonPayload? second).Should().BeTrue();
        second.Should().NotBeSameAs(first);
        second!.Id.Should().Be(42);
        second.Values.Should().Equal("first", null);

        if (!explicitFormat)
        {
            source.TryGetData(out JsonPayload? inferred).Should().BeTrue();
            inferred.Should().BeEquivalentTo(second);
        }
    }

    // Scenario: a native consumer receives the virtual JSON NRBF envelope with the declared inner type
    // and UTF-8 payload, and a typed reader rehydrates that payload without enabling BinaryFormatter.
    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void JsonSnapshot_NativeRetrieval_PreservesEnvelopeAndPayload(bool explicitFormat)
    {
        JsonPayload original = new() { Id = 42, Values = ["first", null, "last"] };
        DataObject source = new();
        string format = explicitFormat ? CustomFormat : typeof(JsonPayload).FullName!;
        if (explicitFormat)
        {
            source.SetDataAsJson(format, original);
        }
        else
        {
            source.SetDataAsJson(original);
        }

        using BinaryFormatterScope formatterScope = new(enable: false);
        using BinaryFormatterInClipboardDragDropScope clipboardScope = new(enable: false);
        DataObject reader = CreateNativeView(source);
        reader.TryGetData(format, RejectType, autoConvert: false, out SerializationRecord? record).Should().BeTrue();
        ClassRecord envelope = record.Should().BeAssignableTo<ClassRecord>().Subject;
        envelope.TypeName.AssemblyQualifiedName.Should()
            .Be("System.Private.Windows.JsonData, System.Private.Windows.VirtualJson");
        envelope.GetString("<InnerTypeAssemblyQualifiedName>k__BackingField").Should()
            .Be(typeof(JsonPayload).AssemblyQualifiedName);
        SZArrayRecord<byte> bytes = envelope.GetRawValue("<JsonBytes>k__BackingField")
            .Should().BeAssignableTo<SZArrayRecord<byte>>().Subject;
        using JsonDocument document = JsonDocument.Parse(bytes.GetArray());
        document.RootElement.GetProperty(nameof(JsonPayload.Id)).GetInt32().Should().Be(42);
        document.RootElement.GetProperty(nameof(JsonPayload.Values)).GetArrayLength().Should().Be(3);
        document.RootElement.GetProperty(nameof(JsonPayload.Values))[0].GetString().Should().Be("first");
        document.RootElement.GetProperty(nameof(JsonPayload.Values))[1].ValueKind.Should().Be(JsonValueKind.Null);
        document.RootElement.GetProperty(nameof(JsonPayload.Values))[2].GetString().Should().Be("last");

        reader.TryGetData(format, autoConvert: false, out JsonPayload? result).Should().BeTrue();
        result.Should().NotBeSameAs(original);
        result.Should().BeEquivalentTo(original);
    }

    // Scenario: a native typed request rejects a mismatched root, an unapproved type, or a resolver exception
    // before constructing the type named in the envelope.
    [StaTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void JsonNativeTypeConstraint_RejectedRequest_DoesNotConstructPayload(int request)
    {
        DataObject source = new();
        source.SetDataAsJson(CustomFormat, new TrackedPayload { Id = 42 });
        DataObject reader = CreateNativeView(source);
        JsonPayload? mismatched = new();
        TrackedPayload? tracked = new();
        int constructions = TrackedPayload.Constructions;

        bool success = request switch
        {
            0 => reader.TryGetData(CustomFormat, out mismatched),
            1 => reader.TryGetData(CustomFormat, _ => null, autoConvert: false, out tracked),
            2 => reader.TryGetData(CustomFormat, RejectType, autoConvert: false, out tracked),
            _ => reader.TryGetData(CustomFormat, _ => typeof(TrackedPayload), autoConvert: false, out mismatched)
        };

        success.Should().BeFalse();
        (request is 0 or 3 ? (object?)mismatched : tracked).Should().BeNull();
        TrackedPayload.Constructions.Should().Be(constructions);
    }

    // Scenario: a base-class request does not implicitly authorize the serialized derived type; an explicit
    // resolver can approve it, in which case exactly one new derived instance is created.
    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void JsonNativeTypeConstraint_BaseRequest_RequiresApproval(bool approve)
    {
        DataObject source = new();
        source.SetDataAsJson(CustomFormat, new TrackedPayload { Id = 42 });
        DataObject reader = CreateNativeView(source);
        int constructions = TrackedPayload.Constructions;
        PayloadBase? result;

        bool success = approve
            ? reader.TryGetData(CustomFormat, ResolvePayload, autoConvert: false, out result)
            : reader.TryGetData(CustomFormat, autoConvert: false, out result);

        success.Should().Be(approve);
        TrackedPayload.Constructions.Should().Be(constructions + (approve ? 1 : 0));
        if (approve)
        {
            result.Should().BeOfType<TrackedPayload>().Which.Id.Should().Be(42);
        }
        else
        {
            result.Should().BeNull();
        }

        static Type ResolvePayload(TypeName name)
        {
            name.AssemblyQualifiedName.Should().Be(typeof(TrackedPayload).AssemblyQualifiedName);
            return typeof(TrackedPayload);
        }
    }

    // Scenario: empty JSON, truncated objects, incompatible property types and a JSON null
    // inside an otherwise valid native envelope all fail cleanly and clear the caller's output.
    [StaTheory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("{\"Id\":\"not an integer\"}")]
    [InlineData("null")]
    public void JsonNativeInvalidPayload_ReturnsFalseAndNull(string json)
    {
        DataObject control = CreateJsonNativeView<JsonPayload>("{\"Id\":42}");
        control.TryGetData(CustomFormat, autoConvert: false, out JsonPayload? valid).Should().BeTrue();
        valid!.Id.Should().Be(42);

        DataObject reader = CreateJsonNativeView<JsonPayload>(json);

        reader.TryGetData(CustomFormat, autoConvert: false, out JsonPayload? result).Should().BeFalse();
        result.Should().BeNull();
    }

    // Scenario: a converter read exception is treated as an unsuccessful native retrieval, not as usable data.
    [StaFact]
    public void JsonNativeConverterReadFailure_ReturnsFalseAndNull()
    {
        DataObject control = CreateJsonNativeView<JsonPayload>("{}");
        control.TryGetData(CustomFormat, autoConvert: false, out JsonPayload? _).Should().BeTrue();
        DataObject reader = CreateJsonNativeView<FailingPayload>("{}");
        int reads = FailingPayloadConverter.Reads;

        reader.TryGetData(CustomFormat, autoConvert: false, out FailingPayload? result).Should().BeFalse();
        result.Should().BeNull();
        FailingPayloadConverter.Reads.Should().Be(reads + 1);
    }

    // Scenario: null reference or nullable-value inputs are rejected before replacing previously stored JSON.
    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void JsonSetter_NullExplicitPayload_PreservesExistingData(bool nullableValue)
    {
        DataObject source = new();
        source.SetDataAsJson(CustomFormat, new JsonPayload { Id = 42 });

        Action set = nullableValue
            ? () => source.SetDataAsJson<int?>(CustomFormat, null)
            : () => source.SetDataAsJson<JsonPayload?>(CustomFormat, null);

        set.Should().Throw<ArgumentNullException>().WithParameterName("data");
        source.GetFormats(autoConvert: false).Should().Equal(CustomFormat);
        source.TryGetData(CustomFormat, out JsonPayload? result).Should().BeTrue();
        result!.Id.Should().Be(42);
    }

    // Scenario: serializer exceptions propagate with their cause; neither replacement nor insertion can partially
    // update a data object when a custom converter fails to write.
    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void JsonSetter_SerializerFailure_IsAtomic(bool unsupported)
    {
        DataObject source = new();
        source.SetDataAsJson(CustomFormat, new JsonPayload { Id = 42 });
        Exception failure = unsupported ? new NotSupportedException("Cannot write payload.") : new JsonException("Cannot write payload.");
        FailingPayload payload = new() { Failure = failure };

        foreach (string format in new[] { CustomFormat, "Unwritten JSON format" })
        {
            Action set = () => source.SetDataAsJson(format, payload);
            Exception? thrown = Record.Exception(set);
            if (unsupported)
            {
                thrown.Should().BeOfType<NotSupportedException>().Which.InnerException.Should().BeSameAs(failure);
            }
            else
            {
                thrown.Should().BeSameAs(failure);
            }

            source.GetFormats(autoConvert: false).Should().Equal(CustomFormat);
            source.TryGetData(CustomFormat, out JsonPayload? result).Should().BeTrue();
            result!.Id.Should().Be(42);
        }
    }

    private static unsafe DataObject CreateNativeView(DataObject source)
    {
        using var native = ComHelpers.GetComScope<Com.IDataObject>(source);
        return new DataObject(native.Value);
    }

    private static DataObject CreateJsonNativeView<T>(string json)
    {
        DataObject source = new();
        source.SetData(CustomFormat, new JsonData<T> { JsonBytes = Encoding.UTF8.GetBytes(json) });
        return CreateNativeView(source);
    }

    private static Type RejectType(TypeName name)
        => throw new NotSupportedException(name.FullName);

    /// <summary>
    ///  A custom JSON payload with nullable nested content.
    /// </summary>
    public sealed class JsonPayload
    {
        public int Id { get; set; }

        public List<string?>? Values { get; set; }
    }

    /// <summary>
    ///  A base type that does not implicitly authorize derived payload creation.
    /// </summary>
    public class PayloadBase
    {
        public int Id { get; set; }
    }

    /// <summary>
    ///  Tracks constructor calls so a failed retrieval cannot hide unexpected type creation.
    /// </summary>
    public sealed class TrackedPayload : PayloadBase
    {
        public TrackedPayload() => Constructions++;

        public static int Constructions { get; private set; }
    }

    /// <summary>
    ///  Uses a converter that exercises serialization and deserialization failures.
    /// </summary>
    [JsonConverter(typeof(FailingPayloadConverter))]
    public sealed class FailingPayload
    {
        public Exception Failure { get; set; } = new JsonException("Cannot write payload.");
    }

    /// <summary>
    ///  Throws deterministic exceptions at the serializer boundary.
    /// </summary>
    public sealed class FailingPayloadConverter : JsonConverter<FailingPayload>
    {
        public static int Reads { get; private set; }

        public override FailingPayload Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            Reads++;
            throw new JsonException("Cannot read payload.");
        }

        public override void Write(Utf8JsonWriter writer, FailingPayload value, JsonSerializerOptions options)
            => throw value.Failure;
    }
}
