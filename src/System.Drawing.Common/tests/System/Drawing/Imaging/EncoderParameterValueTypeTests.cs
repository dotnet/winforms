// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Imaging.Tests;

/// <summary>
///  Tests the encoder parameter type discriminator contract.
/// </summary>
public class EncoderParameterValueTypeTests
{
    // Each public name has a stable, independent numeric value.
    [Theory]
    [InlineData(EncoderParameterValueType.ValueTypeByte, "ValueTypeByte", 1)]
    [InlineData(EncoderParameterValueType.ValueTypeAscii, "ValueTypeAscii", 2)]
    [InlineData(EncoderParameterValueType.ValueTypeShort, "ValueTypeShort", 3)]
    [InlineData(EncoderParameterValueType.ValueTypeLong, "ValueTypeLong", 4)]
    [InlineData(EncoderParameterValueType.ValueTypeRational, "ValueTypeRational", 5)]
    [InlineData(EncoderParameterValueType.ValueTypeLongRange, "ValueTypeLongRange", 6)]
    [InlineData(EncoderParameterValueType.ValueTypeUndefined, "ValueTypeUndefined", 7)]
    [InlineData(EncoderParameterValueType.ValueTypeRationalRange, "ValueTypeRationalRange", 8)]
    [InlineData(EncoderParameterValueType.ValueTypePointer, "ValueTypePointer", 9)]
    public void NamedValue_HasExpectedNameAndNumber(EncoderParameterValueType value, string name, int number)
    {
        Assert.Equal(number, (int)value);
        Assert.Equal(name, Enum.GetName(value));
        Assert.Equal(value, Enum.Parse<EncoderParameterValueType>(name));
    }

    // The discriminator is an ordinary Int32 enum with no extra names or aliases.
    [Fact]
    public void Enum_HasExpectedShape()
    {
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(typeof(EncoderParameterValueType)));
        Assert.False(Attribute.IsDefined(typeof(EncoderParameterValueType), typeof(FlagsAttribute)));
        Assert.Equal(9, Enum.GetNames<EncoderParameterValueType>().Length);
    }

    // Undeclared discriminator values are rejected before the zero-length buffer is used.
    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(int.MaxValue)]
    public void PointerConstructor_RejectsUndeclaredType(int type)
    {
        Assert.Throws<InvalidOperationException>(() =>
            new EncoderParameter(Encoder.Quality, 0, (EncoderParameterValueType)type, IntPtr.Zero));
    }

    // The legacy integer overload also rejects Pointer, which it does not support.
    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(int.MaxValue)]
    public void LegacyConstructor_RejectsUnsupportedType(int type)
    {
#pragma warning disable CS0618 // Exercise the legacy overload's discriminator switch.
        Assert.Throws<InvalidOperationException>(() => new EncoderParameter(Encoder.Quality, 0, type, 0));
#pragma warning restore CS0618
    }
}
