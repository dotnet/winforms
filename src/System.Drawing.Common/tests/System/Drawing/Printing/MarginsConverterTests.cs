// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel;
using System.ComponentModel.Design.Serialization;
using System.Globalization;
using System.Reflection;

namespace System.Drawing.Printing.Tests;

public class MarginsConverterTests
{
    // Verifies the converter accepts strings and instance descriptors as sources.
    [Fact]
    public void CanConvertFrom()
    {
        MarginsConverter mc = new();

        // try once with then once without context
        for (MyTypeDescriptorContext context = new(); context is not null; context = null)
        {
            Assert.True(mc.CanConvertFrom(context, typeof(string)));
            Assert.True(mc.CanConvertFrom(context, typeof(InstanceDescriptor)));
            Assert.False(mc.CanConvertFrom(context, typeof(Guid)));
            Assert.False(mc.CanConvertFrom(context, typeof(object)));
            Assert.False(mc.CanConvertFrom(context, typeof(int)));
        }
    }

    // Verifies the converter produces strings and instance descriptors as destinations.
    [Fact]
    public void CanConvertTo()
    {
        MarginsConverter mc = new();

        // try once with then once without context
        for (MyTypeDescriptorContext context = new(); context is not null; context = null)
        {
            Assert.True(mc.CanConvertTo(context, typeof(string)));
            Assert.True(mc.CanConvertTo(context, typeof(InstanceDescriptor)));
            Assert.False(mc.CanConvertTo(context, typeof(Guid)));
            Assert.False(mc.CanConvertTo(context, typeof(object)));
            Assert.False(mc.CanConvertTo(context, typeof(int)));
        }
    }

    [Fact]
    public void CreateInstance()
    {
        MarginsConverter mc = new();
        MyTypeDescriptorContext context = new();

        IDictionary values = new Dictionary<string, int>
        {
            { "Left", 1 },
            { "Right", 2 },
            { "Top", 3 }
        };

        Assert.Throws<ArgumentException>(() => mc.CreateInstance(context, values));
        values.Add("Bottom", 4);

        object result = mc.CreateInstance(context, values);
        Assert.NotNull(result);

        Assert.IsType<Margins>(result);
        Margins margins = result as Margins;
        Assert.Equal(1, margins.Left);
        Assert.Equal(2, margins.Right);
        Assert.Equal(3, margins.Top);
        Assert.Equal(4, margins.Bottom);
    }

    [Fact]
    public void GetCreateInstanceSupported()
    {
        MarginsConverter mc = new();
        Assert.True(mc.GetCreateInstanceSupported(null));
        Assert.True(mc.GetCreateInstanceSupported(new MyTypeDescriptorContext()));
    }

    [Fact]
    public void ConvertFrom()
    {
        MarginsConverter mc = new();
        CultureInfo culture = CultureInfo.InvariantCulture;

        // try once with then once without context
        for (MyTypeDescriptorContext context = new(); context is not null; context = null)
        {
            object result;
            Assert.Equal(',', culture.TextInfo.ListSeparator[0]);
            AssertExtensions.Throws<ArgumentException, Exception>(() => mc.ConvertFrom(context, culture, "1;2;3;4"));
            result = mc.ConvertFrom(context, culture, "1,2,3,4");
            Assert.IsType<Margins>(result);
            Margins margins = result as Margins;
            Assert.Equal(1, margins.Left);
            Assert.Equal(2, margins.Right);
            Assert.Equal(3, margins.Top);
            Assert.Equal(4, margins.Bottom);
        }
    }

    [Fact]
    public void ConvertFrom_Throws()
    {
        MarginsConverter mc = new();
        CultureInfo culture = CultureInfo.InvariantCulture;

        // try once with then once without context
        for (MyTypeDescriptorContext context = new(); context is not null; context = null)
        {
            Assert.Throws<NotSupportedException>(() => mc.ConvertFrom(context, null, null));
            Assert.Throws<NotSupportedException>(() => mc.ConvertFrom(context, culture, null));
            Assert.Throws<NotSupportedException>(() => mc.ConvertFrom(context, culture, Guid.NewGuid()));
            AssertExtensions.Throws<ArgumentException, Exception>(() => mc.ConvertFrom(context, null, "wrong string format"));
            AssertExtensions.Throws<ArgumentException, Exception>(() => mc.ConvertFrom(context, culture, "wrong string format"));
        }
    }

    [Fact]
    public void ConvertTo()
    {
        MarginsConverter mc = new();
        Guid guid = Guid.NewGuid();
        CultureInfo culture = CultureInfo.InvariantCulture;
        Margins margins = new() { Left = 1, Right = 2, Top = 3, Bottom = 4 };

        // try once with then once without context
        for (MyTypeDescriptorContext context = new(); context is not null; context = null)
        {
            Assert.Equal("1;2;3;4", mc.ConvertTo(context, culture, "1;2;3;4", typeof(string)));

            object converted = mc.ConvertTo(context, culture, margins, typeof(string));
            Assert.IsType<string>(converted);
            Assert.Equal(',', culture.TextInfo.ListSeparator[0]);
            Assert.Equal("1, 2, 3, 4", converted);

            converted = mc.ConvertTo(context, culture, margins, typeof(InstanceDescriptor));
            Assert.IsType<InstanceDescriptor>(converted);
            Assert.Equal(new object[] { 1, 2, 3, 4 }, ((InstanceDescriptor)converted).Arguments);

            Assert.Throws<NotSupportedException>(() => mc.ConvertTo(context, culture, new object(), typeof(object)));
            Assert.Throws<NotSupportedException>(() => mc.ConvertTo(context, culture, 12, typeof(int)));
            Assert.Throws<NotSupportedException>(() => mc.ConvertTo(context, culture, guid, typeof(Guid)));

            Assert.Equal(string.Empty, (string)mc.ConvertTo(null, typeof(string)));
            Assert.Equal(string.Empty, (string)mc.ConvertTo(context, CultureInfo.CreateSpecificCulture("ru-RU"), null, typeof(string)));
        }
    }

    // Parsing splits on the first character of the supplied culture's list separator, trims each
    // token and accepts hexadecimal tokens, producing margins in left, right, top, bottom order.
    [Theory]
    [InlineData(";", "1;2;3;4", 1, 2, 3, 4)]
    [InlineData(";", "  10 ; 20 ;30;  40  ", 10, 20, 30, 40)]
    [InlineData("; ", "5;6;7;8", 5, 6, 7, 8)]
    [InlineData("|", "0|0|0|0", 0, 0, 0, 0)]
    [InlineData(",", "#A, 0x14, 30, 2147483647", 10, 20, 30, int.MaxValue)]
    public void ConvertFrom_CultureListSeparator_ReturnsMargins(string listSeparator, string text, int left, int right, int top, int bottom)
    {
        MarginsConverter converter = new();

        object result = converter.ConvertFrom(context: null, CreateCulture(listSeparator), text);

        Assert.Equal(new Margins(left, right, top, bottom), Assert.IsType<Margins>(result));
    }

    // Each token is parsed with the supplied culture's number format rather than the current
    // culture's, so a culture-specific positive sign is accepted.
    [Fact]
    public void ConvertFrom_ExplicitCulture_UsesCultureNumberFormat()
    {
        MarginsConverter converter = new();
        using ThreadCultureChange cultureChange = new(CultureInfo.InvariantCulture);
        CultureInfo culture = CreateCulture(";");
        culture.NumberFormat.PositiveSign = "~";

        Assert.Equal(new Margins(1, 2, 3, 4), converter.ConvertFrom(context: null, culture, "~1;2;3;~4"));
        Assert.Throws<ArgumentException>(() => converter.ConvertFrom(context: null, CreateCulture(";"), "~1;2;3;~4"));
    }

    // Without an explicit culture, parsing uses the current culture's list separator, so text
    // separated by a different character is rejected.
    [Fact]
    public void ConvertFrom_NullCulture_UsesCurrentCultureListSeparator()
    {
        MarginsConverter converter = new();
        using ThreadCultureChange cultureChange = new(CreateCulture(";"));

        Assert.Equal(new Margins(1, 2, 3, 4), converter.ConvertFrom(context: null, culture: null, "1;2;3;4"));
        Assert.Equal(new Margins(5, 6, 7, 8), converter.ConvertFromString("5;6;7;8"));
        Assert.Throws<ArgumentException>(() => converter.ConvertFrom(context: null, culture: null, "1,2,3,4"));
    }

    // Empty or whitespace-only text converts to null rather than to a Margins instance.
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(" \t ")]
    public void ConvertFrom_EmptyOrWhitespace_ReturnsNull(string text)
    {
        MarginsConverter converter = new();

        Assert.Null(converter.ConvertFrom(context: null, CultureInfo.InvariantCulture, text));
    }

    // Text with valid integers but not exactly four of them is rejected by the converter itself,
    // so the exception carries no inner integer-parsing exception.
    [Theory]
    [InlineData("1")]
    [InlineData("1,2,3")]
    [InlineData("1,2,3,4,5")]
    public void ConvertFrom_WrongTokenCount_ThrowsArgumentException(string text)
    {
        MarginsConverter converter = new();

        ArgumentException exception = Assert.Throws<ArgumentException>(() => converter.ConvertFrom(context: null, CultureInfo.InvariantCulture, text));
        Assert.Null(exception.InnerException);
    }

    // A token that is not an integer fails integer parsing, which wraps the underlying parse
    // failure; this happens before the token count is checked.
    [Theory]
    [InlineData(",", "1,a,3,4", typeof(FormatException))]
    [InlineData(",", "1,2.5,3,4", typeof(FormatException))]
    [InlineData(",", "1,2,3,2147483648", typeof(OverflowException))]
    [InlineData(",", "1,,3,4", typeof(IndexOutOfRangeException))]
    [InlineData(",", "x,2", typeof(FormatException))]
    [InlineData(";", "1,2,3,4", typeof(FormatException))]
    public void ConvertFrom_InvalidToken_ThrowsArgumentException(string listSeparator, string text, Type innerExceptionType)
    {
        MarginsConverter converter = new();

        ArgumentException exception = Assert.Throws<ArgumentException>(() => converter.ConvertFrom(context: null, CreateCulture(listSeparator), text));
        Assert.IsType(innerExceptionType, exception.InnerException);
    }

    // A negative parsed value is rejected by the Margins constructor for the matching side.
    [Theory]
    [InlineData("-1,2,3,4", "left")]
    [InlineData("1,-2,3,4", "right")]
    [InlineData("1,2,-3,4", "top")]
    [InlineData("1,2,3,-4", "bottom")]
    public void ConvertFrom_NegativeValue_ThrowsArgumentOutOfRangeException(string text, string paramName)
    {
        MarginsConverter converter = new();

        ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(() => converter.ConvertFrom(context: null, CultureInfo.InvariantCulture, text));
        Assert.Equal(paramName, exception.ParamName);
    }

    // Formatting joins left, right, top and bottom with the culture's full list separator plus a
    // space, and the text parses back to equal margins with the same culture.
    [Theory]
    [InlineData(";", "1; 2; 3; 4")]
    [InlineData("; ", "1;  2;  3;  4")]
    [InlineData("|", "1| 2| 3| 4")]
    public void ConvertTo_String_UsesCultureListSeparatorAndRoundTrips(string listSeparator, string expected)
    {
        MarginsConverter converter = new();
        CultureInfo culture = CreateCulture(listSeparator);
        Margins margins = new(1, 2, 3, 4);

        string text = Assert.IsType<string>(converter.ConvertTo(context: null, culture, margins, typeof(string)));

        Assert.Equal(expected, text);
        Assert.Equal(margins, converter.ConvertFrom(context: null, culture, text));
    }

    // Without an explicit culture, formatting uses the current culture's list separator.
    [Fact]
    public void ConvertTo_String_NullCulture_UsesCurrentCultureListSeparator()
    {
        MarginsConverter converter = new();
        using ThreadCultureChange cultureChange = new(CreateCulture(";"));
        Margins margins = new(0, 10, 200, int.MaxValue);

        Assert.Equal("0; 10; 200; 2147483647", converter.ConvertTo(context: null, culture: null, margins, typeof(string)));
        Assert.Equal("0; 10; 200; 2147483647", converter.ConvertToString(margins));
    }

    // The instance descriptor targets the four-integer constructor with the margins in left,
    // right, top, bottom order, and invoking it (directly or through ConvertFrom) rebuilds equal
    // but distinct margins.
    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(1, 2, 3, 4)]
    [InlineData(int.MaxValue, 50, 0, 75)]
    public void ConvertTo_InstanceDescriptor_ReconstructsMargins(int left, int right, int top, int bottom)
    {
        MarginsConverter converter = new();
        Margins margins = new(left, right, top, bottom);

        InstanceDescriptor descriptor = Assert.IsType<InstanceDescriptor>(converter.ConvertTo(context: null, CultureInfo.InvariantCulture, margins, typeof(InstanceDescriptor)));

        ConstructorInfo constructor = Assert.IsAssignableFrom<ConstructorInfo>(descriptor.MemberInfo);
        Assert.Equal(typeof(Margins), constructor.DeclaringType);
        Assert.Equal(new[] { typeof(int), typeof(int), typeof(int), typeof(int) }, constructor.GetParameters().Select(p => p.ParameterType));
        Assert.Equal(new object[] { left, right, top, bottom }, descriptor.Arguments);
        Assert.True(descriptor.IsComplete);

        Margins invoked = Assert.IsType<Margins>(descriptor.Invoke());
        Assert.Equal(margins, invoked);
        Assert.NotSame(margins, invoked);

        Margins converted = Assert.IsType<Margins>(converter.ConvertFrom(context: null, CultureInfo.InvariantCulture, descriptor));
        Assert.Equal(margins, converted);
        Assert.NotSame(margins, converted);
    }

    // A null destination type is rejected before the value is inspected.
    [Fact]
    public void ConvertTo_NullDestinationType_ThrowsArgumentNullException()
    {
        MarginsConverter converter = new();

        Assert.Throws<ArgumentNullException>("destinationType", () => converter.ConvertTo(context: null, CultureInfo.InvariantCulture, new Margins(), destinationType: null));
        Assert.Throws<ArgumentNullException>("destinationType", () => converter.ConvertTo(context: null, CultureInfo.InvariantCulture, value: null, destinationType: null));
    }

    // CreateInstance rebuilds margins from a property dictionary keyed by side name, ignoring
    // unrelated entries.
    [Fact]
    public void CreateInstance_ValidDictionary_ReturnsMargins()
    {
        MarginsConverter converter = new();
        Hashtable values = new()
        {
            { "Left", 0 },
            { "Right", int.MaxValue },
            { "Top", 25 },
            { "Bottom", 50 },
            { "Other", "ignored" }
        };

        Assert.Equal(new Margins(0, int.MaxValue, 25, 50), converter.CreateInstance(context: null, values));
    }

    // The property values exposed by the expandable converter can be fed back into CreateInstance
    // to reconstruct equal but distinct margins.
    [Fact]
    public void CreateInstance_PropertiesFromGetProperties_ReconstructsMargins()
    {
        MarginsConverter converter = new();
        Margins margins = new(11, 22, 33, 44);

        Assert.True(converter.GetPropertiesSupported());
        Hashtable values = new();
        foreach (PropertyDescriptor property in converter.GetProperties(margins))
        {
            values[property.Name] = property.GetValue(margins);
        }

        Margins result = Assert.IsType<Margins>(converter.CreateInstance(context: null, values));
        Assert.Equal(margins, result);
        Assert.NotSame(margins, result);
    }

    // A null property dictionary is rejected.
    [Fact]
    public void CreateInstance_NullPropertyValues_ThrowsArgumentNullException()
    {
        MarginsConverter converter = new();

        Assert.Throws<ArgumentNullException>("propertyValues", () => converter.CreateInstance(context: null, propertyValues: null));
    }

    public static TheoryData<string, object> CreateInstance_InvalidEntry_TestData()
    {
        TheoryData<string, object> data = [];
        foreach (string key in new[] { "Left", "Right", "Top", "Bottom" })
        {
            data.Add(key, null);
            data.Add(key, 1L);
            data.Add(key, "1");
            data.Add(key, 1.0);
        }

        return data;
    }

    // Each side must be a boxed int; a null, long, string or double entry for any side is rejected.
    [Theory]
    [MemberData(nameof(CreateInstance_InvalidEntry_TestData))]
    public void CreateInstance_InvalidEntry_ThrowsArgumentException(string key, object value)
    {
        MarginsConverter converter = new();
        Hashtable values = new()
        {
            { "Left", 1 },
            { "Right", 2 },
            { "Top", 3 },
            { "Bottom", 4 }
        };

        values[key] = value;
        Assert.Throws<ArgumentException>(() => converter.CreateInstance(context: null, values));
    }

    // Each side must be present in the property dictionary.
    [Theory]
    [InlineData("Left")]
    [InlineData("Right")]
    [InlineData("Top")]
    [InlineData("Bottom")]
    public void CreateInstance_MissingEntry_ThrowsArgumentException(string key)
    {
        MarginsConverter converter = new();
        Hashtable values = new()
        {
            { "Left", 1 },
            { "Right", 2 },
            { "Top", 3 },
            { "Bottom", 4 }
        };

        values.Remove(key);
        Assert.Throws<ArgumentException>(() => converter.CreateInstance(context: null, values));
    }

    // A negative int entry passes the type check but is rejected by the Margins constructor for
    // the matching side.
    [Theory]
    [InlineData("Left", "left")]
    [InlineData("Right", "right")]
    [InlineData("Top", "top")]
    [InlineData("Bottom", "bottom")]
    public void CreateInstance_NegativeValue_ThrowsArgumentOutOfRangeException(string key, string paramName)
    {
        MarginsConverter converter = new();
        Hashtable values = new()
        {
            { "Left", 1 },
            { "Right", 2 },
            { "Top", 3 },
            { "Bottom", 4 }
        };

        values[key] = -1;
        Assert.Throws<ArgumentOutOfRangeException>(paramName, () => converter.CreateInstance(context: null, values));
    }

    private static CultureInfo CreateCulture(string listSeparator)
    {
        CultureInfo culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.TextInfo.ListSeparator = listSeparator;
        return culture;
    }

    private class MyTypeDescriptorContext : ITypeDescriptorContext
    {
        public IContainer Container => null;
        public object Instance { get { return null; } }
        public PropertyDescriptor PropertyDescriptor { get { return null; } }
        public bool OnComponentChanging() { return true; }
        public void OnComponentChanged() { }
        public object GetService(Type serviceType) { return null; }
    }
}
