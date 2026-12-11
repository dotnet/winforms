// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel;
using System.ComponentModel.Design.Serialization;
using System.Globalization;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests binding construction and serialization without attaching a control or binding manager.
/// </summary>
public class ListBindingConverterTests
{
    [Theory]
    [InlineData(typeof(InstanceDescriptor), true)]
    [InlineData(typeof(string), true)]
    [InlineData(typeof(Binding), false)]
    [InlineData(typeof(int), false)]
    [InlineData(null, false)]
    public void CanConvertTo_ReturnsExpected(Type? destinationType, bool expected)
    {
        // The registered converter supports constructor descriptors in addition to base string conversion.
        var converter = Assert.IsType<ListBindingConverter>(TypeDescriptor.GetConverter(typeof(Binding)));

        Assert.Equal(expected, converter.CanConvertTo(destinationType));
    }

    [Fact]
    public void GetCreateInstanceSupported_ReturnsTrue()
    {
        // Property editing can replace a binding through its converter.
        ListBindingConverter converter = new();

        Assert.True(converter.GetCreateInstanceSupported());
    }

    [Theory]
    [InlineData("Text", "Orders.Total", true)]
    [InlineData("Text", "Total", true)]
    [InlineData("", "", true)]
    [InlineData(null, null, false)]
    [InlineData("Text", null, true)]
    public void CreateInstance_Properties_ConstructsFreshBinding(string? propertyName, string? dataMember, bool hasSource)
    {
        // Only the three construction entries are consumed, and each call creates an unattached binding.
        object? source = hasSource ? new object() : null;
        Hashtable properties = new()
        {
            [nameof(Binding.PropertyName)] = propertyName,
            [nameof(Binding.DataSource)] = source,
            ["DataMember"] = dataMember,
            [nameof(Binding.FormattingEnabled)] = true,
            [nameof(Binding.DataSourceUpdateMode)] = DataSourceUpdateMode.Never
        };
        ListBindingConverter converter = new();

        var binding = Assert.IsType<Binding>(converter.CreateInstance(null, properties));
        var second = Assert.IsType<Binding>(converter.CreateInstance(null, properties));

        Assert.NotSame(binding, second);
        Assert.Equal(propertyName, binding.PropertyName);
        Assert.Same(source, binding.DataSource);
        Assert.Equal(dataMember ?? string.Empty, binding.BindingMemberInfo.BindingMember);
        Assert.False(binding.FormattingEnabled);
        Assert.Equal(DataSourceUpdateMode.OnValidation, binding.DataSourceUpdateMode);
        Assert.Null(binding.NullValue);
        Assert.Empty(binding.FormatString);
        Assert.Null(binding.FormatInfo);
        Assert.Null(binding.BindableComponent);
        Assert.Null(binding.BindingManagerBase);
        Assert.False(binding.IsBinding);
    }

    [Theory]
    [InlineData("PropertyName")]
    [InlineData("DataSource")]
    [InlineData("DataMember")]
    public void CreateInstance_MissingEntry_PassesNullToConstructor(string missingEntry)
    {
        // A missing dictionary entry is a supported null value, not a malformed-value exception.
        object source = new();
        Hashtable properties = new()
        {
            [nameof(Binding.PropertyName)] = "Text",
            [nameof(Binding.DataSource)] = source,
            ["DataMember"] = "Orders.Total"
        };
        properties.Remove(missingEntry);
        ListBindingConverter converter = new();

        var binding = Assert.IsType<Binding>(converter.CreateInstance(null, properties));

        Assert.Equal(missingEntry == nameof(Binding.PropertyName) ? null : "Text", binding.PropertyName);
        Assert.Same(missingEntry == nameof(Binding.DataSource) ? null : source, binding.DataSource);
        Assert.Equal(missingEntry == "DataMember" ? string.Empty : "Orders.Total", binding.BindingMemberInfo.BindingMember);
    }

    [Theory]
    [InlineData("PropertyName")]
    [InlineData("DataMember")]
    public void CreateInstance_InvalidStringEntry_WrapsInvalidCastException(string invalidEntry)
    {
        // Wrongly typed string entries surface as an argument error with the original cast failure.
        Hashtable properties = new()
        {
            [nameof(Binding.PropertyName)] = "Text",
            [nameof(Binding.DataSource)] = new object(),
            ["DataMember"] = "Total"
        };
        properties[invalidEntry] = new object();
        ListBindingConverter converter = new();

        ArgumentException exception = Assert.Throws<ArgumentException>(() => converter.CreateInstance(null, properties));

        Assert.IsType<InvalidCastException>(exception.InnerException);
        Assert.Null(exception.ParamName);
        Assert.Equal(SR.PropertyValueInvalidEntry, exception.Message);
    }

    [Fact]
    public void CreateInstance_NullDictionary_WrapsNullReferenceException()
    {
        // A null dictionary is translated without losing the underlying null-reference failure.
        ListBindingConverter converter = new();

        ArgumentException exception = Assert.Throws<ArgumentException>(() => converter.CreateInstance(null, null!));

        Assert.IsType<NullReferenceException>(exception.InnerException);
        Assert.Null(exception.ParamName);
        Assert.Equal(SR.PropertyValueInvalidEntry, exception.Message);
    }

    [Theory]
    [InlineData(4, false, DataSourceUpdateMode.OnValidation, null, "", null)]
    [InlineData(4, true, DataSourceUpdateMode.OnValidation, null, "", null)]
    [InlineData(4, false, DataSourceUpdateMode.OnValidation, null, null, null)]
    [InlineData(5, false, DataSourceUpdateMode.OnPropertyChanged, null, "", null)]
    [InlineData(5, false, DataSourceUpdateMode.Never, null, "", null)]
    [InlineData(6, false, DataSourceUpdateMode.OnValidation, "", "", null)]
    [InlineData(6, false, DataSourceUpdateMode.OnValidation, "missing", "", null)]
    [InlineData(7, false, DataSourceUpdateMode.OnValidation, null, "N2", null)]
    [InlineData(7, false, DataSourceUpdateMode.OnValidation, null, " ", null)]
    [InlineData(8, false, DataSourceUpdateMode.OnValidation, null, "", "")]
    [InlineData(8, false, DataSourceUpdateMode.OnValidation, null, "", "fr-FR")]
    [InlineData(8, false, DataSourceUpdateMode.Never, "missing", "N3", "fr-FR")]
    public void ConvertTo_InstanceDescriptor_SelectsConstructorAndRoundTrips(
        int parameterCount,
        bool formattingEnabled,
        DataSourceUpdateMode updateMode,
        object? nullValue,
        string? formatString,
        string? cultureName)
    {
        // Real serialization metadata selects the shortest supported constructor after formatting is enabled.
        object source = new();
        IFormatProvider? formatInfo = cultureName is null ? null : CultureInfo.GetCultureInfo(cultureName);
        Binding binding = new("Text", source, "Orders.Total", formattingEnabled, updateMode, nullValue, formatString!, formatInfo);
        ListBindingConverter converter = new();
        Assert.Equal(formattingEnabled, binding.FormattingEnabled);

        var descriptor = Assert.IsType<InstanceDescriptor>(
            converter.ConvertTo(null, CultureInfo.InvariantCulture, binding, typeof(InstanceDescriptor)));

        Assert.True(binding.FormattingEnabled);
        PropertyDescriptorCollection properties = TypeDescriptor.GetProperties(binding);
        Assert.True(properties[nameof(Binding.FormattingEnabled)]!.ShouldSerializeValue(binding));
        Assert.Equal(updateMode != DataSourceUpdateMode.OnValidation, properties[nameof(Binding.DataSourceUpdateMode)]!.ShouldSerializeValue(binding));
        Assert.Equal(nullValue is not null, properties[nameof(Binding.NullValue)]!.ShouldSerializeValue(binding));
        Assert.Equal(!string.IsNullOrEmpty(formatString), properties[nameof(Binding.FormatString)]!.ShouldSerializeValue(binding));
        Assert.Equal(formatInfo is not null, properties[nameof(Binding.FormatInfo)]!.ShouldSerializeValue(binding));

        Type[] parameterTypes =
        [
            typeof(string), typeof(object), typeof(string), typeof(bool),
            typeof(DataSourceUpdateMode), typeof(object), typeof(string), typeof(IFormatProvider)
        ];
        object?[] arguments = ["Text", source, "Orders.Total", true, updateMode, nullValue, formatString, formatInfo];
        Assert.Equal(typeof(Binding).GetConstructor(parameterTypes[..parameterCount]), descriptor.MemberInfo);
        Assert.Equal(arguments[..parameterCount], descriptor.Arguments.Cast<object?>());
        Assert.True(descriptor.IsComplete);

        var reconstructed = Assert.IsType<Binding>(descriptor.Invoke());

        Assert.NotSame(binding, reconstructed);
        Assert.Equal("Text", reconstructed.PropertyName);
        Assert.Equal("Orders.Total", reconstructed.BindingMemberInfo.BindingMember);
        Assert.Same(source, binding.DataSource);
        Assert.Same(source, reconstructed.DataSource);
        Assert.True(reconstructed.FormattingEnabled);
        Assert.Equal(updateMode, binding.DataSourceUpdateMode);
        Assert.Equal(updateMode, reconstructed.DataSourceUpdateMode);
        Assert.Same(nullValue, binding.NullValue);
        Assert.Same(nullValue, reconstructed.NullValue);
        Assert.Equal(formatString ?? string.Empty, binding.FormatString ?? string.Empty);
        Assert.Equal(formatString ?? string.Empty, reconstructed.FormatString);
        Assert.Same(formatInfo, binding.FormatInfo);
        Assert.Same(formatInfo, reconstructed.FormatInfo);
        Assert.Null(binding.BindableComponent);
        Assert.Null(binding.BindingManagerBase);
        Assert.False(binding.IsBinding);
        Assert.Null(reconstructed.BindableComponent);
        Assert.Null(reconstructed.BindingManagerBase);
        Assert.False(reconstructed.IsBinding);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConvertTo_ReferenceNullValue_PreservesIdentity(bool useDbNull)
    {
        // Object sentinels, including DBNull, must not be narrowed to strings during serialization.
        object source = new();
        object nullValue = useDbNull ? DBNull.Value : new object();
        Binding binding = new("Text", source, "Total") { NullValue = nullValue };
        ListBindingConverter converter = new();

        var descriptor = Assert.IsType<InstanceDescriptor>(converter.ConvertTo(binding, typeof(InstanceDescriptor)));

        Assert.True(binding.FormattingEnabled);
        Assert.Equal(
            typeof(Binding).GetConstructor(
                [typeof(string), typeof(object), typeof(string), typeof(bool), typeof(DataSourceUpdateMode), typeof(object)]),
            descriptor.MemberInfo);
        Assert.Equal(new object[] { "Text", source, "Total", true, DataSourceUpdateMode.OnValidation, nullValue }, descriptor.Arguments);
        Assert.True(descriptor.IsComplete);
        var reconstructed = Assert.IsType<Binding>(descriptor.Invoke());
        Assert.NotSame(binding, reconstructed);
        Assert.Same(source, reconstructed.DataSource);
        Assert.Same(nullValue, binding.NullValue);
        Assert.Same(nullValue, reconstructed.NullValue);
        Assert.Equal("Text", reconstructed.PropertyName);
        Assert.Equal("Total", reconstructed.BindingMemberInfo.BindingMember);
        Assert.True(reconstructed.FormattingEnabled);
        Assert.Equal(DataSourceUpdateMode.OnValidation, reconstructed.DataSourceUpdateMode);
        Assert.Empty(reconstructed.FormatString);
        Assert.Null(reconstructed.FormatInfo);
        Assert.Null(reconstructed.BindableComponent);
        Assert.Null(reconstructed.BindingManagerBase);
        Assert.False(reconstructed.IsBinding);
    }

    [Fact]
    public void ConvertTo_ResetProperties_SelectsFormattingConstructor()
    {
        // Selection reflects current serialization state rather than a previously created descriptor.
        object source = new();
        Binding binding = new("Text", source, "Total", false, DataSourceUpdateMode.Never, "missing", "N2", CultureInfo.InvariantCulture);
        ListBindingConverter converter = new();
        var original = Assert.IsType<InstanceDescriptor>(converter.ConvertTo(binding, typeof(InstanceDescriptor)));
        Assert.Equal(8, original.Arguments.Count);

        binding.FormattingEnabled = false;
        binding.DataSourceUpdateMode = DataSourceUpdateMode.OnValidation;
        binding.NullValue = null;
        binding.FormatString = string.Empty;
        binding.FormatInfo = null;
        var descriptor = Assert.IsType<InstanceDescriptor>(converter.ConvertTo(binding, typeof(InstanceDescriptor)));

        Assert.True(binding.FormattingEnabled);
        Assert.Equal(typeof(Binding).GetConstructor([typeof(string), typeof(object), typeof(string), typeof(bool)]), descriptor.MemberInfo);
        Assert.Equal(new object[] { "Text", source, "Total", true }, descriptor.Arguments);
        Assert.True(descriptor.IsComplete);
        var reconstructed = Assert.IsType<Binding>(descriptor.Invoke());
        Assert.Same(source, reconstructed.DataSource);
        Assert.True(reconstructed.FormattingEnabled);
        Assert.Equal(DataSourceUpdateMode.OnValidation, reconstructed.DataSourceUpdateMode);
        Assert.Null(reconstructed.NullValue);
        Assert.Empty(reconstructed.FormatString);
        Assert.Null(reconstructed.FormatInfo);
    }

    [Fact]
    public void ConvertTo_NullDestinationType_ThrowsWithoutEnablingFormatting()
    {
        // Destination validation occurs before the descriptor-specific mutation.
        Binding binding = new("Text", new object(), "Total");
        ListBindingConverter converter = new();

        Assert.Throws<ArgumentNullException>("destinationType", () => converter.ConvertTo(binding, null!));
        Assert.False(binding.FormattingEnabled);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    public void ConvertTo_NonBindingDescriptor_ThrowsNotSupportedException(object? value)
    {
        // Descriptor conversion does not accept null or values of another type.
        ListBindingConverter converter = new();

        Assert.Throws<NotSupportedException>(() => converter.ConvertTo(value, typeof(InstanceDescriptor)));
    }

    [Fact]
    public void ConvertTo_UnsupportedDestination_ThrowsWithoutEnablingFormatting()
    {
        // Unsupported destinations use the base converter without changing the binding.
        Binding binding = new("Text", new object(), "Total");
        ListBindingConverter converter = new();

        Assert.Throws<NotSupportedException>(() => converter.ConvertTo(binding, typeof(int)));
        Assert.False(binding.FormattingEnabled);
    }
}
