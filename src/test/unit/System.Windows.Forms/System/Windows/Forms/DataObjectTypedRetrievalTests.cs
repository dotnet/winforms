// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;
using System.Reflection.Metadata;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests typed retrieval overrides without accessing the system clipboard.
/// </summary>
public class DataObjectTypedRetrievalTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TryGetData_InferredValueType_PreservesOverrideResult(bool wrap, bool succeeds)
    {
        // Inferred retrieval preserves both successful and missing value-type results through a wrapper.
        RecordingDataObject source = new(succeeds);
        DataObject target = wrap ? new DataObject(source) : source;

        target.TryGetData(out int data).Should().Be(succeeds);

        data.Should().Be(succeeds ? 42 : 0);
        source.CallCount.Should().Be(1);
        source.Format.Should().Be(typeof(int).FullName);
        source.RequestedType.Should().Be(typeof(int));
        source.Resolver.Should().BeNull();
        source.AutoConvert.Should().BeTrue();
    }

    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(false, false, false, true)]
    [InlineData(false, false, true, false)]
    [InlineData(false, false, true, true)]
    [InlineData(false, true, false, false)]
    [InlineData(false, true, false, true)]
    [InlineData(false, true, true, false)]
    [InlineData(false, true, true, true)]
    [InlineData(true, false, false, false)]
    [InlineData(true, false, false, true)]
    [InlineData(true, false, true, false)]
    [InlineData(true, false, true, true)]
    [InlineData(true, true, false, false)]
    [InlineData(true, true, false, true)]
    [InlineData(true, true, true, false)]
    [InlineData(true, true, true, true)]
    public void TryGetData_ExplicitValueType_PreservesOverrideArgumentsAndResult(
        bool wrap,
        bool autoConvert,
        bool useResolver,
        bool succeeds)
    {
        // Forwarding preserves the exact resolver and both successful and missing value-type results.
        const string Format = "CustomTypedRetrieval";
        RecordingDataObject source = new(succeeds);
        DataObject target = wrap ? new DataObject(source) : source;
        Func<TypeName, Type?> resolver = _ => throw new InvalidOperationException("The resolver must not be invoked.");
        int data;

        bool result = useResolver
            ? target.TryGetData(Format, resolver, autoConvert, out data)
            : target.TryGetData(Format, autoConvert, out data);

        result.Should().Be(succeeds);
        data.Should().Be(succeeds ? 42 : 0);
        source.CallCount.Should().Be(1);
        source.Format.Should().Be(Format);
        source.RequestedType.Should().Be(typeof(int));
        source.Resolver.Should().BeSameAs(useResolver ? resolver : null);
        source.AutoConvert.Should().Be(autoConvert);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TryGetData_WrappedBitmapAsString_RejectsBeforeOverride(bool autoConvert)
    {
        // An incompatible predefined format is rejected before the wrapped override can run.
        RecordingDataObject source = new(succeeds: true);
        DataObject wrapper = new(source);

        Action action = () => wrapper.TryGetData<string>(DataFormats.Bitmap, autoConvert, out _);

        action.Should().ThrowExactly<NotSupportedException>();
        source.CallCount.Should().Be(0);
    }

    /// <summary>
    ///  Records virtual dispatch arguments and supplies a deterministic value-type result.
    /// </summary>
    private sealed class RecordingDataObject(bool succeeds) : DataObject
    {
        public int CallCount { get; private set; }
        public string? Format { get; private set; }
        public Type? RequestedType { get; private set; }
        public Func<TypeName, Type?>? Resolver { get; private set; }
        public bool AutoConvert { get; private set; }

        /// <inheritdoc/>
        protected override bool TryGetDataCore<T>(
            string format,
            Func<TypeName, Type?>? resolver,
            bool autoConvert,
            [NotNullWhen(true), MaybeNullWhen(false)] out T data)
        {
            CallCount++;
            Format = format;
            RequestedType = typeof(T);
            Resolver = resolver;
            AutoConvert = autoConvert;

            if (succeeds)
            {
                data = (T)(object)42;
                return true;
            }

            data = default;
            return false;
        }
    }
}
