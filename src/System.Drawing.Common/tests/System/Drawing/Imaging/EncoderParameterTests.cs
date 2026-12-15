// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using NativeEncoderParameter = Windows.Win32.Graphics.GdiPlus.EncoderParameter;

namespace System.Drawing.Imaging.Tests;

public class EncoderParameterTests
{
    private static readonly Encoder s_anyEncoder = Encoder.ChrominanceTable;

    private static unsafe void CheckEncoderParameter(EncoderParameter encoderParameter, Encoder expectedEncoder, EncoderParameterValueType expectedType, int expectedNumberOfValues)
    {
        Assert.Equal(expectedEncoder.Guid, encoderParameter.Encoder.Guid);
        Assert.Equal(expectedType, encoderParameter.ValueType);
        Assert.Equal(expectedType, encoderParameter.Type);
        Assert.Equal(expectedNumberOfValues, encoderParameter.NumberOfValues);

        NativeEncoderParameter native = encoderParameter.ToNative();
        Assert.Equal(expectedEncoder.Guid, native.Guid);
        Assert.Equal((uint)expectedType, native.Type);
        Assert.Equal((uint)expectedNumberOfValues, native.NumberOfValues);
    }

    private static unsafe void CheckNativeValues<T>(EncoderParameter parameter, ReadOnlySpan<T> expected)
        where T : unmanaged
    {
        if (!expected.IsEmpty)
        {
            void* value = parameter.ToNative().Value;
            Assert.NotEqual(IntPtr.Zero, (nint)value);
            Assert.Equal(expected.ToArray(), new ReadOnlySpan<T>(value, expected.Length).ToArray());
            GC.KeepAlive(parameter);
        }
    }

    public static IEnumerable<TheoryDataRow<Encoder, object>> Ctor_Encoder_Byte_TestData
    {
        get
        {
            yield return new(Encoder.ChrominanceTable, byte.MinValue);
            yield return new(Encoder.ColorDepth, byte.MinValue);
            yield return new(Encoder.Compression, byte.MinValue);
            yield return new(Encoder.LuminanceTable, byte.MinValue);
            yield return new(Encoder.Quality, byte.MinValue);
            yield return new(Encoder.RenderMethod, byte.MinValue);
            yield return new(Encoder.SaveFlag, byte.MinValue);
            yield return new(Encoder.ScanMethod, byte.MinValue);
            yield return new(Encoder.Transformation, byte.MinValue);
            yield return new(Encoder.Version, byte.MinValue);
            yield return new(new Encoder(Guid.NewGuid()), byte.MinValue);
            yield return new(new Encoder(Guid.NewGuid()), 1);
            yield return new(new Encoder(Guid.NewGuid()), byte.MaxValue);
        }
    }

    // The byte overload stores the byte unchanged for built-in and custom encoder GUIDs.
    [Theory]
    [MemberData(nameof(Ctor_Encoder_Byte_TestData))]
    public void Ctor_Encoder_Byte(Encoder encoder,
#pragma warning disable xUnit1039 // Preserve boxed byte and integer rows; xUnit converts the integer to byte.
        byte value)
#pragma warning restore xUnit1039
    {
        using EncoderParameter ep = new(encoder, value);
        CheckEncoderParameter(ep, encoder, EncoderParameterValueType.ValueTypeByte, 1);
        CheckNativeValues<byte>(ep, [value]);
    }

    // The flag changes the native type, not the byte value.
    [Theory]
    [InlineData(false, EncoderParameterValueType.ValueTypeByte)]
    [InlineData(true, EncoderParameterValueType.ValueTypeUndefined)]
    public void Ctor_Encoder_ByteValue_Bool(bool undefined, EncoderParameterValueType expected)
    {
        const byte Value = 0xA5;
        using EncoderParameter ep = new(s_anyEncoder, Value, undefined);
        CheckEncoderParameter(ep, s_anyEncoder, expected, 1);
        CheckNativeValues<byte>(ep, [Value]);
    }

    // A native short preserves the signed 16-bit payload.
    [Theory]
    [InlineData(0)]
    [InlineData(short.MinValue)]
    [InlineData(short.MaxValue)]
    public void Ctor_Encoder_Short(short value)
    {
        using EncoderParameter ep = new(s_anyEncoder, value);
        CheckEncoderParameter(ep, s_anyEncoder, EncoderParameterValueType.ValueTypeShort, 1);
        CheckNativeValues<short>(ep, [value]);
    }

    // A managed long supplies the low 32 bits to GDI+.
    [Theory]
    [InlineData(0)]
    [InlineData(long.MinValue)]
    [InlineData(long.MaxValue)]
    [InlineData(0x0000_0001_1234_5678L)]
    public void Ctor_Encoder_Long(long value)
    {
        using EncoderParameter ep = new(s_anyEncoder, value);
        CheckEncoderParameter(ep, s_anyEncoder, EncoderParameterValueType.ValueTypeLong, 1);
        CheckNativeValues<int>(ep, [unchecked((int)value)]);
    }

    // A rational stores the numerator followed by the denominator.
    [Theory]
    [InlineData(int.MaxValue, int.MaxValue)]
    [InlineData(10, 5)]
    [InlineData(-10, -5)]
    public void Ctor_Encoder_Numerator_Denominator(int numerator, int denominator)
    {
        using EncoderParameter ep = new(s_anyEncoder, numerator, denominator);
        CheckEncoderParameter(ep, s_anyEncoder, EncoderParameterValueType.ValueTypeRational, 1);
        CheckNativeValues<int>(ep, [numerator, denominator]);
    }

    // A rational range stores both endpoint fractions in order.
    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(1, 2, 3, 4)]
    public void Ctor_Encoder_Numerator1_Denominator1_Numerator2_Denominator2(int numerator1, int denominator1, int numerator2, int denominator2)
    {
        using EncoderParameter ep = new(s_anyEncoder, numerator1, denominator1, numerator2, denominator2);
        CheckEncoderParameter(ep, s_anyEncoder, EncoderParameterValueType.ValueTypeRationalRange, 1);
        CheckNativeValues<int>(ep, [numerator1, denominator1, numerator2, denominator2]);
    }

    // A long range stores two consecutive 32-bit endpoints.
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 2)]
    [InlineData(0x0000_0001_1234_5678L, long.MaxValue)]
    public void Ctor_Encoder_RangeBegin_RangeEnd(long rangeBegin, long rangeEnd)
    {
        using EncoderParameter ep = new(s_anyEncoder, rangeBegin, rangeEnd);
        CheckEncoderParameter(ep, s_anyEncoder, EncoderParameterValueType.ValueTypeLongRange, 1);
        CheckNativeValues<int>(ep, [unchecked((int)rangeBegin), unchecked((int)rangeEnd)]);
    }

    // ASCII text includes a native terminator that is not counted as a value.
    [Theory]
    [InlineData("someStringValue")]
    [InlineData("")]
    public void Ctor_Encoder_String(string value)
    {
        using EncoderParameter ep = new(s_anyEncoder, value);
        CheckEncoderParameter(ep, s_anyEncoder, EncoderParameterValueType.ValueTypeAscii, value.Length);
        CheckNativeValues<byte>(ep, [.. System.Text.Encoding.ASCII.GetBytes(value), 0]);
    }

    // The byte array is copied in order and can be empty.
    [Theory]
    [InlineData(new byte[] { })]
    [InlineData(new byte[] { 0, 1, 2, 3 })]
    public void Ctor_Encoder_ByteArray(byte[] value)
    {
        using EncoderParameter ep = new(s_anyEncoder, value);
        CheckEncoderParameter(ep, s_anyEncoder, EncoderParameterValueType.ValueTypeByte, value.Length);
        CheckNativeValues<byte>(ep, value);
    }

    // Both flags preserve the byte array contents and accept an empty array.
    [Theory]
    [InlineData(new byte[] { 1, 2 }, false, EncoderParameterValueType.ValueTypeByte)]
    [InlineData(new byte[] { 1, 2 }, true, EncoderParameterValueType.ValueTypeUndefined)]
    [InlineData(new byte[] { }, false, EncoderParameterValueType.ValueTypeByte)]
    [InlineData(new byte[] { }, true, EncoderParameterValueType.ValueTypeUndefined)]
    public void Ctor_Encoder_ByteArray_Bool(byte[] value, bool undefined, EncoderParameterValueType expected)
    {
        using EncoderParameter ep = new(s_anyEncoder, value, undefined);
        CheckEncoderParameter(ep, s_anyEncoder, expected, value.Length);
        CheckNativeValues<byte>(ep, value);
    }

    // Short arrays are packed as consecutive 16-bit entries.
    [Theory]
    [InlineData(new short[] { })]
    [InlineData(new short[] { 0, 1, 2, 3 })]
    [InlineData(new short[] { short.MinValue, short.MaxValue })]
    public void Ctor_Encoder_ShortArray(short[] value)
    {
        using EncoderParameter ep = new(s_anyEncoder, value);
        CheckEncoderParameter(ep, s_anyEncoder, EncoderParameterValueType.ValueTypeShort, value.Length);
        CheckNativeValues<short>(ep, value);
    }

    // Long arrays are packed as consecutive 32-bit entries without retaining upper bits.
    [Theory]
    [InlineData(new long[] { })]
    [InlineData(new long[] { 0, 1, 2, 3 })]
    [InlineData(new long[] { 0x0000_0001_1234_5678L, long.MaxValue, long.MinValue })]
    public void Ctor_Encoder_LongArray(long[] value)
    {
        using EncoderParameter ep = new(s_anyEncoder, value);
        CheckEncoderParameter(ep, s_anyEncoder, EncoderParameterValueType.ValueTypeLong, value.Length);
        CheckNativeValues<int>(ep, value.Select(static item => unchecked((int)item)).ToArray());
    }

    // Rational arrays interleave each numerator with its matching denominator.
    [Theory]
    [InlineData(new int[] { 0, 1, 2, 3 }, new int[] { 5, 6, 7, 8 })]
    [InlineData(new int[] { }, new int[] { })]
    public void Ctor_Encoder_NumeratorArray_DenominatorArray(int[] numerator, int[] denominator)
    {
        using EncoderParameter ep = new(s_anyEncoder, numerator, denominator);
        CheckEncoderParameter(ep, s_anyEncoder, EncoderParameterValueType.ValueTypeRational, numerator.Length);
        CheckNativeValues<int>(ep, numerator.Zip(denominator).SelectMany(static pair => new[] { pair.First, pair.Second }).ToArray());
    }

    // Long-range arrays interleave the low 32 bits of each begin and end value.
    [Theory]
    [InlineData(new long[] { 0, 1, 2, 3 }, new long[] { 5, 6, 7, 8 })]
    [InlineData(new long[] { }, new long[] { })]
    [InlineData(new long[] { 0x0000_0001_1234_5678L, long.MinValue }, new long[] { long.MaxValue, 3 })]
    public void Ctor_Encoder_RangeBeginArray_RangeEndArray(long[] rangeBegin, long[] rangeEnd)
    {
        using EncoderParameter ep = new(s_anyEncoder, rangeBegin, rangeEnd);
        CheckEncoderParameter(ep, s_anyEncoder, EncoderParameterValueType.ValueTypeLongRange, rangeBegin.Length);
        CheckNativeValues<int>(ep, rangeBegin.Zip(rangeEnd).SelectMany(static pair => new[] { unchecked((int)pair.First), unchecked((int)pair.Second) }).ToArray());
    }

    // Rational-range arrays pack both fractions for each range before the next range.
    [Theory]
    [InlineData(new int[] { 0, 1, 2, 3 }, new int[] { 4, 5, 6, 7 }, new int[] { 8, 9, 10, 11 }, new int[] { 12, 13, 14, 15 })]
    [InlineData(new int[] { }, new int[] { }, new int[] { }, new int[] { })]
    public void Ctor_Encoder_Numerator1Array_Denominator1Array_Numerator2Array_Denominator2Array(int[] numerator1, int[] denominator1, int[] numerator2, int[] denominator2)
    {
        using EncoderParameter ep = new(s_anyEncoder, numerator1, denominator1, numerator2, denominator2);
        CheckEncoderParameter(ep, s_anyEncoder, EncoderParameterValueType.ValueTypeRationalRange, numerator1.Length);
        int[] expected = Enumerable.Range(0, numerator1.Length)
            .SelectMany(i => new[] { numerator1[i], denominator1[i], numerator2[i], denominator2[i] })
            .ToArray();
        CheckNativeValues<int>(ep, expected);
    }

    public static IEnumerable<TheoryDataRow<int, EncoderParameterValueType, IntPtr>> Encoder_NumberOfValues_TestData
    {
        get
        {
            yield return new(0, EncoderParameterValueType.ValueTypeAscii, IntPtr.Zero);
            yield return new(0, EncoderParameterValueType.ValueTypeByte, IntPtr.Zero);
            yield return new(0, EncoderParameterValueType.ValueTypeLong, IntPtr.Zero);
            yield return new(0, EncoderParameterValueType.ValueTypeLongRange, IntPtr.Zero);
            yield return new(0, EncoderParameterValueType.ValueTypeRational, IntPtr.Zero);
            yield return new(0, EncoderParameterValueType.ValueTypeRationalRange, IntPtr.Zero);
            yield return new(0, EncoderParameterValueType.ValueTypeShort, IntPtr.Zero);
            yield return new(0, EncoderParameterValueType.ValueTypePointer, IntPtr.Zero);
            yield return new(0, EncoderParameterValueType.ValueTypeUndefined, IntPtr.Zero);
        }
    }

    // A null input pointer is valid when there are no values to copy.
    [Theory]
    [MemberData(nameof(Encoder_NumberOfValues_TestData))]
    public void Ctor_Encoder_NumberOfValues_Type_Value(int numberOfValues, EncoderParameterValueType type, IntPtr value)
    {
        using EncoderParameter ep = new(s_anyEncoder, numberOfValues, type, value);
        CheckEncoderParameter(ep, s_anyEncoder, type, numberOfValues);
    }

    // Each native type copies two complete elements into independently owned storage.
    [Theory]
    [InlineData(EncoderParameterValueType.ValueTypeAscii, 1)]
    [InlineData(EncoderParameterValueType.ValueTypeByte, 1)]
    [InlineData(EncoderParameterValueType.ValueTypeShort, sizeof(short))]
    [InlineData(EncoderParameterValueType.ValueTypeLong, sizeof(int))]
    [InlineData(EncoderParameterValueType.ValueTypeRational, 2 * sizeof(int))]
    [InlineData(EncoderParameterValueType.ValueTypeLongRange, 2 * sizeof(int))]
    [InlineData(EncoderParameterValueType.ValueTypeUndefined, 1)]
    [InlineData(EncoderParameterValueType.ValueTypeRationalRange, 4 * sizeof(int))]
    [InlineData(EncoderParameterValueType.ValueTypePointer, null)]
    public unsafe void Ctor_Encoder_NumberOfValues_Type_Value_CopiesValues(EncoderParameterValueType type, int? elementSize)
    {
        const int Count = 2;
        byte[] expected = Enumerable.Range(1, Count * (elementSize ?? IntPtr.Size)).Select(static i => (byte)i).ToArray();
        IntPtr source = Marshal.AllocHGlobal(Count * 4 * sizeof(int));
        try
        {
            Marshal.Copy(expected, 0, source, expected.Length);
            using EncoderParameter ep = new(s_anyEncoder, Count, type, source);
            if ((nint)ep.ToNative().Value == source)
            {
                // If the constructor erroneously adopts the input, do not free it twice.
                source = IntPtr.Zero;
                Assert.Fail("The encoder parameter must not take ownership of the input buffer.");
            }

            new Span<byte>((void*)source, expected.Length).Clear();
            CheckEncoderParameter(ep, s_anyEncoder, type, Count);
            CheckNativeValues<byte>(ep, expected);
        }
        finally
        {
            Marshal.FreeHGlobal(source);
        }
    }

    // Replacing the encoder updates the native GUID without changing the payload or metadata.
    [Fact]
    public void Encoder_ReturnsExpected()
    {
        Encoder encoder = new(Guid.NewGuid());
        const byte Value = 0xA5;
        using EncoderParameter ep = new(s_anyEncoder, Value)
        {
            Encoder = encoder
        };
        CheckEncoderParameter(ep, encoder, EncoderParameterValueType.ValueTypeByte, 1);
        CheckNativeValues<byte>(ep, [Value]);
    }

    [Fact]
    public void Ctor_Encoder_NumberOfValues_NotExistingType_ThrowsInvalidOperationException()
    {
        Assert.Throws<InvalidOperationException>(() => new EncoderParameter(s_anyEncoder, 1, (EncoderParameterValueType)999, IntPtr.Zero));
    }

    // All four rational-range arrays must have matching lengths and be non-null.
    [Theory]
    [InlineData(new int[] { 1, 2 }, new int[] { 1 }, new int[] { 1 }, new int[] { 1 }, typeof(ArgumentException))]
    [InlineData(new int[] { 1 }, new int[] { 1, 2 }, new int[] { 1 }, new int[] { 1 }, typeof(ArgumentException))]
    [InlineData(new int[] { 1 }, new int[] { 1 }, new int[] { 1, 2 }, new int[] { 1 }, typeof(ArgumentException))]
    [InlineData(new int[] { 1, 2 }, new int[] { 1, 2 }, new int[] { 1 }, new int[] { 1, 2 }, typeof(ArgumentException))]
    [InlineData(new int[] { 1 }, new int[] { 1 }, new int[] { 1 }, new int[] { 1, 2 }, typeof(ArgumentException))]
    [InlineData(null, new int[] { 1 }, new int[] { 1 }, new int[] { 1 }, typeof(NullReferenceException))]
    [InlineData(new int[] { 1 }, null, new int[] { 1 }, new int[] { 1 }, typeof(NullReferenceException))]
    [InlineData(new int[] { 1 }, new int[] { 1 }, null, new int[] { 1 }, typeof(NullReferenceException))]
    [InlineData(new int[] { 1 }, new int[] { 1 }, new int[] { 1 }, null, typeof(NullReferenceException))]
    public void Ctor_Encoder_Numerator1Array_Denominator1Array_Numerator2Array_Denominator2Array_InvalidParameters_ThrowsExpected(int[]? numerator1, int[]? denominator1, int[]? numerator2, int[]? denominator2, Type expected)
    {
        Assert.Throws(expected, () => new EncoderParameter(s_anyEncoder, numerator1, denominator1, numerator2, denominator2));
    }

    [Fact]
    public void Encoder_Null_ThrowsNullReferenceException()
    {
        using EncoderParameter ep = new(s_anyEncoder, 0);
        Assert.Throws<NullReferenceException>(() => ep.Encoder = null);
    }

    [Theory]
    [InlineData(new int[] { 0 }, new int[] { 0, 1 }, typeof(ArgumentException))]
    [InlineData(new int[] { 0, 1 }, new int[] { 0 }, typeof(ArgumentException))]
    [InlineData(new int[] { 0, 1 }, null, typeof(NullReferenceException))]
    [InlineData(null, new int[] { 0, 1 }, typeof(NullReferenceException))]
    public void Ctor_Numerator_Denominator_IvalidValues_ThrowsExpected(int[]? numerator, int[]? denominator, Type expected)
    {
        Assert.Throws(expected, () => new EncoderParameter(s_anyEncoder, numerator, denominator));
    }

    [Theory]
    [InlineData(new long[] { 0 }, new long[] { 0, 1 }, typeof(ArgumentException))]
    [InlineData(new long[] { 0, 1 }, new long[] { 0 }, typeof(ArgumentException))]
    [InlineData(new long[] { 0, 1 }, null, typeof(NullReferenceException))]
    [InlineData(null, new long[] { 0, 1 }, typeof(NullReferenceException))]
    public void Ctor_RangeBegin_RangeEnd_InvalidValues_ThrowsExpected(long[]? rangeBegin, long[]? rangeEnd, Type expected)
    {
        Assert.Throws(expected, () => new EncoderParameter(s_anyEncoder, rangeBegin, rangeEnd));
    }

    [Fact]
    public void Ctor_Encoder_NullString_ThrowsNullReferenceException()
    {
        Assert.Throws<NullReferenceException>(() => new EncoderParameter(s_anyEncoder, (string)null));
    }

    [Fact]
    public void Ctor_Encoder_ByteArray_ThrowsNullReferenceException()
    {
        Assert.Throws<NullReferenceException>(() => new EncoderParameter(s_anyEncoder, (byte[])null));
    }

    // The remaining simple array overloads reject null instead of treating it as empty.
    [Fact]
    public void Ctor_Encoder_NullArray_ThrowsNullReferenceException()
    {
        Assert.Throws<NullReferenceException>(() => new EncoderParameter(s_anyEncoder, (byte[])null, undefined: true));
        Assert.Throws<NullReferenceException>(() => new EncoderParameter(s_anyEncoder, (short[])null));
        Assert.Throws<NullReferenceException>(() => new EncoderParameter(s_anyEncoder, (long[])null));
    }

    public static IEnumerable<object[]> EncoderParameterCtor_NullEncoder_TestData
    {
        get
        {
            yield return new object[] { new Action(() => new EncoderParameter(null, 0)) };
            yield return new object[] { new Action(() => new EncoderParameter(null, 0, false)) };
            yield return new object[] { new Action(() => new EncoderParameter(null, (short)0)) };
            yield return new object[] { new Action(() => new EncoderParameter(null, numerator: 0, denominator: 0)) };
            yield return new object[] { new Action(() => new EncoderParameter(null, rangebegin: 0, rangeend: 0)) };
            yield return new object[] { new Action(() => new EncoderParameter(null, 0, 0, 0, 0)) };
            yield return new object[] { new Action(() => new EncoderParameter(null, "anyString")) };
            yield return new object[] { new Action(() => new EncoderParameter(null, Array.Empty<byte>())) };
            yield return new object[] { new Action(() => new EncoderParameter(null, [], false)) };
            yield return new object[] { new Action(() => new EncoderParameter(null, Array.Empty<short>())) };
            yield return new object[] { new Action(() => new EncoderParameter(null, Array.Empty<long>())) };
            yield return new object[] { new Action(() => new EncoderParameter(null, Array.Empty<int>(), [])) };
            yield return new object[] { new Action(() => new EncoderParameter(null, Array.Empty<long>(), [])) };
        }
    }

    // Every typed constructor requires an encoder.
    [Fact]
    public void Ctor_NullEncoder_ThrowsNullReferenceException()
    {
        Assert.Throws<NullReferenceException>(() => new EncoderParameter(null, 0));
        Assert.Throws<NullReferenceException>(() => new EncoderParameter(null, 0, false));
        Assert.Throws<NullReferenceException>(() => new EncoderParameter(null, (short)0));
        Assert.Throws<NullReferenceException>(() => new EncoderParameter(null, 0L));
        Assert.Throws<NullReferenceException>(() => new EncoderParameter(null, numerator: 0, denominator: 0));
        Assert.Throws<NullReferenceException>(() => new EncoderParameter(null, rangebegin: 0, rangeend: 0));
        Assert.Throws<NullReferenceException>(() => new EncoderParameter(null, 0, 0, 0, 0));
        Assert.Throws<NullReferenceException>(() => new EncoderParameter(null, "anyString"));
        Assert.Throws<NullReferenceException>(() => new EncoderParameter(null, Array.Empty<byte>()));
        Assert.Throws<NullReferenceException>(() => new EncoderParameter(null, [], false));
        Assert.Throws<NullReferenceException>(() => new EncoderParameter(null, Array.Empty<short>()));
        Assert.Throws<NullReferenceException>(() => new EncoderParameter(null, Array.Empty<long>()));
        Assert.Throws<NullReferenceException>(() => new EncoderParameter(null, Array.Empty<int>(), []));
        Assert.Throws<NullReferenceException>(() => new EncoderParameter(null, Array.Empty<long>(), []));
        Assert.Throws<NullReferenceException>(() => new EncoderParameter(null, [], [], [], []));
        Assert.Throws<NullReferenceException>(() => new EncoderParameter(null, 0, EncoderParameterValueType.ValueTypePointer, IntPtr.Zero));
    }

    // Sizes that overflow a 32-bit byte count are rejected before the pointer is read.
    [Fact]
    public void Ctor_Encoder_PointerCountOverflow_ThrowsOverflowException()
    {
        int count = (int.MaxValue / IntPtr.Size) + 1;
        Assert.Throws<OverflowException>(() => new EncoderParameter(s_anyEncoder, count, EncoderParameterValueType.ValueTypePointer, IntPtr.Zero));
    }

    [Theory]
    [InlineData(EncoderParameterValueType.ValueTypeShort, (int.MaxValue / 2) + 1, typeof(OverflowException))]
    [InlineData(EncoderParameterValueType.ValueTypeLong, (int.MaxValue / 4) + 1, typeof(OverflowException))]
    [InlineData(EncoderParameterValueType.ValueTypeRational, (int.MaxValue / 8) + 1, typeof(OverflowException))]
    [InlineData(EncoderParameterValueType.ValueTypeLongRange, (int.MaxValue / 8) + 1, typeof(OverflowException))]
    [InlineData(EncoderParameterValueType.ValueTypeRationalRange, (int.MaxValue / 16) + 1, typeof(OverflowException))]
    public void Ctor_Encoder_TooBigNumberOfValues_Type_Value_AccessViolationException(EncoderParameterValueType type, int numberOfValues, Type expected)
    {
        Assert.Throws(expected, () => new EncoderParameter(s_anyEncoder, numberOfValues, type, IntPtr.Zero));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    [SkipOnArchitecture(TestArchitectures.X86, "backwards compatibility on 32 bit platforms may not throw")]
    // This test may depend on amount of RAM and system configuration and load.
    public void Ctor_Encoder_NegativeNumberOfValues_Type_Value_OutOfMemoryException(int numberOfValues)
    {
        IntPtr anyValue = IntPtr.Zero;
        EncoderParameterValueType anyType = EncoderParameterValueType.ValueTypeAscii;
        Assert.Throws<OutOfMemoryException>(() => new EncoderParameter(s_anyEncoder, numberOfValues, anyType, anyValue));
    }

    // Disposing twice clears the owned native buffer while leaving the parameter metadata intact.
    [Fact]
    public unsafe void Dispose_Repeated_ClearsNativeValue()
    {
        using EncoderParameter ep = new(s_anyEncoder, (byte)42);
        Assert.NotEqual(IntPtr.Zero, (nint)ep.ToNative().Value);

        ep.Dispose();
        Assert.Equal(IntPtr.Zero, (nint)ep.ToNative().Value);
        ep.Dispose();
        Assert.Equal(IntPtr.Zero, (nint)ep.ToNative().Value);
        CheckEncoderParameter(ep, s_anyEncoder, EncoderParameterValueType.ValueTypeByte, 1);
    }

    // An abandoned parameter clears its owned native buffer during finalization.
    [Fact]
    public unsafe void Finalize_AbandonedParameter_ClearsNativeValue()
    {
        const int MaxAttempts = 3;
        for (int attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var (beforeFinalization, afterFinalization) = CreateAbandonedParameter();
            GC.Collect();
            GC.WaitForPendingFinalizers();

            if (afterFinalization.TryGetTarget(out EncoderParameter? parameter))
            {
                Assert.False(beforeFinalization.TryGetTarget(out _));
                Assert.Equal(IntPtr.Zero, (nint)parameter.ToNative().Value);
                return;
            }

            // A second collection may reclaim the finalized object before the weak reference can be read.
        }

        Assert.Fail("Could not observe the parameter between finalization and reclamation.");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static unsafe (WeakReference<EncoderParameter>, WeakReference<EncoderParameter>) CreateAbandonedParameter()
    {
        EncoderParameter ep = new(s_anyEncoder, (byte)42);
        Assert.NotEqual(IntPtr.Zero, (nint)ep.ToNative().Value);
        return (new(ep), new(ep, trackResurrection: true));
    }
}
