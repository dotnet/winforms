// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel;
using System.ComponentModel.Design.Serialization;
using System.Globalization;
using Microsoft.DotNet.RemoteExecutor;

namespace System.Windows.Forms.Tests;

// NB: doesn't require thread affinity
public class OpacityConverterTests
{
    public static TheoryData<Type, bool> CanConvertFromData =>
        CommonTestHelper.GetConvertFromTheoryData();

    [Theory]
    [MemberData(nameof(CanConvertFromData))]
    [InlineData(typeof(string), true)]
    public void OpacityConverter_CanConvertFrom_Invoke_ReturnsExpected(Type sourceType, bool expected)
    {
        OpacityConverter converter = new();
        Assert.Equal(expected, converter.CanConvertFrom(sourceType));
    }

    public static IEnumerable<TheoryDataRow<string, double>> ConvertFrom_TestData()
    {
        yield return new("0%", 0.0);
        yield return new("100%", 1.0);
        yield return new("90%", 0.9);
        yield return new("  90  %  ", 0.9);
        yield return new("0.0", 0.0);
        yield return new("0.9", 0.9);
        yield return new("1.0", 1.0);
        yield return new("1.2%", 0.012);
        yield return new("1.1", 0.011);

        // A trailing percent sign divides values in [0, 1] by 100 first, so "1%" differs from "1".
        yield return new("1", 1.0);
        yield return new("1%", 0.01);
        yield return new("100", 1.0);
        yield return new("0.5 %", 0.005);

        // A leading percent sign is stripped without selecting the fractional percentage branch.
        yield return new("%0.5", 0.5);
        yield return new("%50", 0.5);
    }

    // Scenario: Fractions and percentages parse to the expected opacity, including the percent-sign normalization rules.
    [Theory]
    [MemberData(nameof(ConvertFrom_TestData))]
    public void OpacityConverter_ConvertFrom_String_ReturnsExpected(string value, double expected)
    {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            OpacityConverter converter = new();
            Assert.Equal(expected, Assert.IsType<double>(converter.ConvertFrom(value)), 5);
            Assert.Equal(expected, Assert.IsType<double>(converter.ConvertFrom(null, null, value)), 5);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Theory]
    [InlineData("en-US", "fr-FR", "0,5%", 0.005)]
    [InlineData("fr-FR", "en-US", "0.5%", 0.005)]
    [InlineData("de-DE", "en-US", "0.5%", 0.005)]
    [InlineData("fr-FR", "", "0.5%", 0.005)]
    [InlineData("fr-FR", "en-US", "0.5", 0.5)]
    public void OpacityConverter_ConvertFrom_DifferentCurrentCulture_UsesSpecifiedCulture(
        string currentCultureName, string cultureName, string value, double expected)
    {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(currentCultureName);
            OpacityConverter converter = new();

            object result = converter.ConvertFrom(null, CultureInfo.GetCultureInfo(cultureName), value);

            Assert.Equal(expected, Assert.IsType<double>(result), 5);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Theory]
    [InlineData("fr-FR")]
    [InlineData("de-DE")]
    public void OpacityConverter_ConvertFromInvariantString_DifferentCurrentCulture_UsesInvariantCulture(string cultureName)
    {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
            OpacityConverter converter = new();

            Assert.Equal(0.005, Assert.IsType<double>(converter.ConvertFromInvariantString("0.5%")), 5);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Theory]
    [InlineData("en-US", "0.5%")]
    [InlineData("fr-FR", "0,5%")]
    [InlineData("de-DE", "0,5%")]
    public void OpacityConverter_ConvertFrom_NullCulture_UsesCurrentCulture(string cultureName, string value)
    {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
            OpacityConverter converter = new();

            Assert.Equal(0.005, Assert.IsType<double>(converter.ConvertFrom(null, null, value)), 5);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(null)]
    public void OpacityConverter_ConvertFrom_InvalidValue_ThrowsNotSupportedException(object value)
    {
        OpacityConverter converter = new();
        Assert.Throws<NotSupportedException>(() => converter.ConvertFrom(value));
    }

    [Theory]
    [InlineData("")]
    [InlineData("1%.2")]
    [InlineData("-1")]
    [InlineData("101")]
    [InlineData("-1%")]
    [InlineData("101%")]
    [InlineData("-0.1")]
    [InlineData("-0.1%")]
    [InlineData("invalid")]
    public void OpacityConverter_ConvertFrom_InvalidString_ThrowsFormatException(string value)
    {
        OpacityConverter converter = new();
        Assert.Throws<FormatException>(() => converter.ConvertFrom(value));
    }

    // Scenario: Values outside 0% to 100% report the opacity bounds and the text that was range checked.
    [Theory]
    [InlineData("101", "101")]
    [InlineData("100.5", "100.5")]
    [InlineData("-1", "-1")]
    [InlineData("101%", "101")]
    [InlineData("100.01%", "100.01")]
    [InlineData("-1%", "-1")]
    [InlineData("-0.5%", "-0.5")]
    [InlineData("Infinity", "Infinity")]
    [InlineData("-Infinity", "-Infinity")]
    public void OpacityConverter_ConvertFrom_OutOfRange_ThrowsBoundFormatException(string value, string checkedText)
    {
        OpacityConverter converter = new();

        FormatException exception = Assert.Throws<FormatException>(
            () => converter.ConvertFrom(null, CultureInfo.InvariantCulture, value));

        Assert.Equal(string.Format(SR.InvalidBoundArgument, "Opacity", checkedText, "0%", "100%"), exception.Message);
        Assert.Null(exception.InnerException);
    }

    // Scenario: Text that is only valid in another culture is rejected by the supplied culture, or by the current culture when none is supplied.
    [Theory]
    [InlineData("en-US", "fr-FR", "0.5%")]
    [InlineData("en-US", "fr-FR", "0.5")]
    [InlineData("fr-FR", null, "0.5%")]
    [InlineData("fr-FR", null, "0.5")]
    public void OpacityConverter_ConvertFrom_TextInvalidForEffectiveCulture_ThrowsFormatException(
        string currentCultureName, string cultureName, string value)
    {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(currentCultureName);
            CultureInfo culture = cultureName is null ? null : CultureInfo.GetCultureInfo(cultureName);
            OpacityConverter converter = new();

            Assert.Throws<FormatException>(() => converter.ConvertFrom(null, culture, value));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    // Scenario: In a fresh process, the registered-types switch selects the matching double converter lookup
    // while parsing and formatting results stay the same.
    [Theory]
    [InlineData("unset")]
    [InlineData("false")]
    [InlineData("true")]
    public void OpacityConverter_RegisteredTypesSwitch_UsesSelectedDoubleConverterLookup(string switchSetting)
    {
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke(static setting =>
        {
            const string SwitchName = "System.Windows.Forms.Control.UseComponentModelRegisteredTypes";
            Assert.False(AppContext.TryGetSwitch(SwitchName, out _));
            if (setting is not "unset")
            {
                AppContext.SetSwitch(SwitchName, bool.Parse(setting));
            }

            bool useRegisteredTypes = setting is "true";
            Assert.Equal(useRegisteredTypes, Control.UseComponentModelRegisteredTypes);

            AssertConversionResults();
            AssertDoubleConverterLookup(useRegisteredTypes ? RecordingDoubleProvider.RegisteredLookup : RecordingDoubleProvider.OrdinaryLookup);
        }, switchSetting);

        Assert.Equal(RemoteExecutor.SuccessExitCode, handle.ExitCode);
    }

    private static void AssertConversionResults()
    {
        OpacityConverter converter = new();
        CultureInfo invariant = CultureInfo.InvariantCulture;
        CultureInfo french = CultureInfo.GetCultureInfo("fr-FR");

        Assert.Equal(0.25, Assert.IsType<double>(converter.ConvertFrom(null, invariant, "0.25")), 5);
        Assert.Equal(0.25, Assert.IsType<double>(converter.ConvertFrom(null, invariant, "25%")), 5);
        Assert.Equal(0.005, Assert.IsType<double>(converter.ConvertFrom(null, invariant, "0.5%")), 5);
        Assert.Equal(0.01, Assert.IsType<double>(converter.ConvertFrom(null, invariant, "1%")), 5);
        Assert.Equal(1.0, Assert.IsType<double>(converter.ConvertFrom(null, invariant, "1")), 5);
        Assert.Equal(0.015, Assert.IsType<double>(converter.ConvertFrom(null, invariant, "1.5")), 5);
        Assert.Equal(0.005, Assert.IsType<double>(converter.ConvertFrom(null, french, "0,5%")), 5);
        Assert.Throws<FormatException>(() => converter.ConvertFrom(null, french, "0.5%"));
        Assert.Throws<FormatException>(() => converter.ConvertFrom(null, invariant, "invalid"));

        FormatException exception = Assert.Throws<FormatException>(() => converter.ConvertFrom(null, invariant, "100.5"));
        Assert.Equal(string.Format(SR.InvalidBoundArgument, "Opacity", "100.5", "0%", "100%"), exception.Message);

        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = french;
            Assert.Equal(0.005, Assert.IsType<double>(converter.ConvertFrom(null, null, "0,5%")), 5);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }

        Assert.Equal("28%", converter.ConvertTo(null, invariant, 0.29, typeof(string)));
    }

    private static void AssertDoubleConverterLookup(string expectedLookup)
    {
        RecordingDoubleProvider provider = new(TypeDescriptor.GetProvider(typeof(double)));
        TypeDescriptor.AddProvider(provider, typeof(double));
        try
        {
            OpacityConverter converter = new();
            Assert.Equal(0.25, Assert.IsType<double>(converter.ConvertFrom(null, CultureInfo.InvariantCulture, "25%")), 5);
        }
        finally
        {
            TypeDescriptor.RemoveProvider(provider, typeof(double));
        }

        Assert.Equal(expectedLookup, Assert.Single(provider.ConversionLookups));
    }

    // Records which TypeDescriptor lookup supplied the double converter that performed a conversion.
    private sealed class RecordingDoubleProvider : TypeDescriptionProvider
    {
        public const string OrdinaryLookup = "ordinary";
        public const string RegisteredLookup = "registered";

        public RecordingDoubleProvider(TypeDescriptionProvider parent) : base(parent)
        {
        }

        public List<string> ConversionLookups { get; } = [];

        public override ICustomTypeDescriptor GetTypeDescriptor(Type objectType, object instance) =>
            new RecordingDescriptor(base.GetTypeDescriptor(objectType, instance), ConversionLookups, OrdinaryLookup);

        public override ICustomTypeDescriptor GetTypeDescriptorFromRegisteredType(Type objectType, object instance) =>
            new RecordingDescriptor(base.GetTypeDescriptorFromRegisteredType(objectType, instance), ConversionLookups, RegisteredLookup);

        private sealed class RecordingDescriptor : CustomTypeDescriptor
        {
            private readonly List<string> _lookups;
            private readonly string _lookup;

            public RecordingDescriptor(ICustomTypeDescriptor parent, List<string> lookups, string lookup) : base(parent)
            {
                _lookups = lookups;
                _lookup = lookup;
            }

            public override TypeConverter GetConverter() => new RecordingDoubleConverter(_lookups, _lookup);

            public override TypeConverter GetConverterFromRegisteredType() => new RecordingDoubleConverter(_lookups, _lookup);
        }

        private sealed class RecordingDoubleConverter : DoubleConverter
        {
            private readonly List<string> _lookups;
            private readonly string _lookup;

            public RecordingDoubleConverter(List<string> lookups, string lookup)
            {
                _lookups = lookups;
                _lookup = lookup;
            }

            public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
            {
                _lookups.Add(_lookup);
                return base.ConvertFrom(context, culture, value);
            }
        }
    }

    [Theory]
    [InlineData(typeof(string), true)]
    [InlineData(typeof(InstanceDescriptor), false)]
    [InlineData(typeof(double), false)]
    [InlineData(typeof(int), false)]
    [InlineData(null, false)]
    public void OpacityConverter_CanConvertTo_Invoke_ReturnsExpected(Type destinationType, bool expected)
    {
        OpacityConverter converter = new();
        Assert.Equal(expected, converter.CanConvertTo(destinationType));
    }

    // Scenario: Doubles format as whole percentages by truncating value * 100, independent of the supplied culture;
    // non-double values fall back to the default conversion.
    [Theory]
    [InlineData(0.0, "0%")]
    [InlineData(0.5, "50%")]
    [InlineData(1.0, "100%")]
    [InlineData(0.555, "55%")]
    [InlineData(0.999, "99%")]
    [InlineData(0.0099, "0%")]
    [InlineData(0.29, "28%")]
    [InlineData(0.57, "56%")]
    [InlineData(1.5, "150%")]
    [InlineData(0, "0")]
    public void OpacityConverter_ConvertTo_String_ReturnsExpected(object value, string expected)
    {
        OpacityConverter converter = new();
        Assert.Equal(expected, converter.ConvertTo(value, typeof(string)));
        Assert.Equal(expected, converter.ConvertTo(null, null, value, typeof(string)));
        Assert.Equal(expected, converter.ConvertTo(null, CultureInfo.GetCultureInfo("fr-FR"), value, typeof(string)));
    }

    // Scenario: Negative values truncate toward zero and are formatted with the current culture, not the supplied culture.
    [Fact]
    public void OpacityConverter_ConvertTo_NegativeValue_IgnoresSuppliedCulture()
    {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo supplied = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            supplied.NumberFormat.NegativeSign = "~";
            OpacityConverter converter = new();

            Assert.Equal("-55%", converter.ConvertTo(null, supplied, -0.555, typeof(string)));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Fact]
    public void OpacityConverter_ConvertTo_NullDestinationType_ThrowsArgumentNullException()
    {
        OpacityConverter converter = new();
        Assert.Throws<ArgumentNullException>("destinationType", () => converter.ConvertTo(new object(), null));
    }

    [Fact]
    public void OpacityConverter_ConvertTo_ValueNotDouble_ThrowsNotSupportedException()
    {
        OpacityConverter converter = new();
        Assert.Throws<NotSupportedException>(() => converter.ConvertTo(1, typeof(InstanceDescriptor)));
    }

    [Theory]
    [InlineData(typeof(double))]
    [InlineData(typeof(InstanceDescriptor))]
    [InlineData(typeof(int))]
    public void OpacityConverter_ConvertTo_InvalidDestinationType_ThrowsNotSupportedException(Type destinationType)
    {
        OpacityConverter converter = new();
        Assert.Throws<NotSupportedException>(() => converter.ConvertTo(1.1, destinationType));
    }

    [Fact]
    public void OpacityConverter_ConverterGetCreateInstanceSupported_Invoke_ReturnsFalse()
    {
        OpacityConverter converter = new();
        Assert.False(converter.GetCreateInstanceSupported());
    }

    [Fact]
    public void OpacityConverter_ConverterGetPropertiesSupported_Invoke_ReturnsFalse()
    {
        OpacityConverter converter = new();
        Assert.False(converter.GetPropertiesSupported());
    }
}
