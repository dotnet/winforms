// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.Design.Serialization;
using System.Globalization;

namespace System.Windows.Forms.Tests;

public class DataGridViewCellStyleConverterTests
{
    private readonly DataGridViewCellStyleConverter _converter;
    private readonly DataGridViewCellStyle _style;

    public DataGridViewCellStyleConverterTests()
    {
        _converter = new();
        _style = new();
    }

    [WinFormsFact]
    public void CanConvertTo_InstanceDescriptor_ReturnsTrue()
    {
        _converter.CanConvertTo(null, typeof(InstanceDescriptor)).Should().BeTrue();
    }

    [WinFormsFact]
    public void CanConvertTo_OtherType_ReturnsFalse()
    {
        _converter.CanConvertTo(null, typeof(int)).Should().BeFalse();
    }

    [WinFormsFact]
    public void ConvertTo_InstanceDescriptor_ReturnsInstanceDescriptor()
    {
        // The default constructor creates an incomplete style; changed properties require separate serialization.
        _style.Format = "N2";
        object? convertTo = _converter.ConvertTo(null, CultureInfo.InvariantCulture, _style, typeof(InstanceDescriptor));
        var descriptor = convertTo.Should().BeOfType<InstanceDescriptor>().Subject;
        descriptor.MemberInfo.Should().Be(typeof(DataGridViewCellStyle).GetConstructor(Type.EmptyTypes));
        descriptor.Arguments.Count.Should().Be(0);
        descriptor.IsComplete.Should().BeFalse();
        var restored = descriptor.Invoke().Should().BeOfType<DataGridViewCellStyle>().Subject;
        restored.Format.Should().BeEmpty();
    }

    [WinFormsFact]
    public void ConvertTo_UnsupportedType_ThrowsNotSupportedException()
    {
        Action action = () => _converter.ConvertTo(null, CultureInfo.InvariantCulture, _style, typeof(int));
        action.Should().Throw<NotSupportedException>();
    }

    [WinFormsFact]
    public void ConvertTo_InvalidInputs_UsesValidationAndBaseFallback()
    {
        // Invalid destinations and values retain the converter's validation and base fallback.
        Action nullDestination = () => _converter.ConvertTo(null, null, _style, null!);
        Action unsupportedValue = () => _converter.ConvertTo(null, null, 1, typeof(InstanceDescriptor));
        nullDestination.Should().Throw<ArgumentNullException>().WithParameterName("destinationType");
        unsupportedValue.Should().Throw<NotSupportedException>();
    }
}
