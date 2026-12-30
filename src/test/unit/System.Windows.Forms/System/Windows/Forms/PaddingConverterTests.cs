// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Collections;
using System.ComponentModel;
using System.ComponentModel.Design.Serialization;
using System.Globalization;
using Moq;

namespace System.Windows.Forms.Tests;

// NB: doesn't require thread affinity
public class PaddingConverterTests
{
    [Theory]
    [CommonMemberData(typeof(CommonTestHelper), nameof(CommonTestHelper.GetConvertFromTheoryData))]
    [InlineData(typeof(Padding), false)]
    [InlineData(typeof(string), true)]
    public void PaddingConverter_CanConvertFrom_Invoke_ReturnsExpected(Type sourceType, bool expected)
    {
        PaddingConverter converter = new();
        Assert.Equal(expected, converter.CanConvertFrom(sourceType));
    }

    public static IEnumerable<TheoryDataRow<string, object>> ConvertFrom_TestData()
    {
        yield return new("1,2,3,4", new Padding(1, 2, 3, 4));
        yield return new("  1 , 1,  1, 1 ", new Padding(1));
        yield return new("   ", null);
        yield return new(string.Empty, null);
    }

    [Theory]
    [UseDefaultXunitCulture]
    [MemberData(nameof(ConvertFrom_TestData))]
    public void PaddingConverter_ConvertFrom_String_ReturnsExpected(string value, object expected)
    {
        PaddingConverter converter = new();
        Assert.Equal(expected, converter.ConvertFrom(value));
        Assert.Equal(expected, converter.ConvertFrom(null, null, value));
        Assert.Equal(expected, converter.ConvertFrom(null, CultureInfo.InvariantCulture, value));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(null)]
    public void PaddingConverter_ConvertFrom_InvalidValue_ThrowsNotSupportedException(object value)
    {
        PaddingConverter converter = new();
        Assert.Throws<NotSupportedException>(() => converter.ConvertFrom(value));
    }

    [Theory]
    [InlineData("1,2,3")]
    [InlineData("1,2,3,4,5")]
    [InlineData("1,2,3,4,")]
    public void PaddingConverter_ConvertFrom_InvalidString_ThrowsArgumentException(string value)
    {
        // Text that does not split into exactly four parts (including a trailing separator) is rejected by the
        // converter itself, with the original text and the expected format in the message and no underlying parse failure.
        PaddingConverter converter = new();
        Assert.Throws<ArgumentException>("value", () => converter.ConvertFrom(value));
        ArgumentException exception = Assert.Throws<ArgumentException>("value", () => converter.ConvertFrom(null, CultureInfo.InvariantCulture, value));
        Assert.Null(exception.InnerException);
        Assert.Contains(value, exception.Message);
        Assert.Contains("left, top, right, bottom", exception.Message);
    }

    public static IEnumerable<TheoryDataRow<string, Type>> ConvertFrom_InvalidComponent_TestData()
    {
        yield return new("1, 2, x, 4", typeof(FormatException));
        yield return new("1.5, 2, 3, 4", typeof(FormatException));
        yield return new("1, 2, 2147483648, 4", typeof(OverflowException));
        yield return new("-2147483649, 2, 3, 4", typeof(OverflowException));
        yield return new("1, , 3, 4", null);
        yield return new("1,,3,4", null);
    }

    [Theory]
    [MemberData(nameof(ConvertFrom_InvalidComponent_TestData))]
    public void PaddingConverter_ConvertFrom_InvalidComponent_ThrowsArgumentExceptionWithCause(string value, Type innerExceptionType)
    {
        // Text with the right number of parts still fails when one part is not a valid Int32 (non-numeric, fractional,
        // out of range or empty). The failure surfaces as an ArgumentException that wraps the underlying parse error.
        PaddingConverter converter = new();
        ArgumentException exception = Assert.Throws<ArgumentException>("value", () => converter.ConvertFrom(null, CultureInfo.InvariantCulture, value));
        Assert.NotNull(exception.InnerException);
        if (innerExceptionType is not null)
        {
            Assert.IsType(innerExceptionType, exception.InnerException);
        }
    }

    [Fact]
    public void PaddingConverter_ConvertFrom_ComponentText_UsesCultureNumberFormatAndHexPrefixes()
    {
        // Each part is parsed as an Int32 with the supplied culture's number format, so a culture-specific negative
        // sign is honored; hexadecimal parts written with "0x", "&h" or "#" are also accepted.
        PaddingConverter converter = new();
        CultureInfo culture = CreateSemicolonListSeparatorCulture();
        culture.NumberFormat.NegativeSign = "~";

        Assert.Equal(new Padding(-1, 2, -3, 4), converter.ConvertFrom(null, culture, "~1; 2; ~3; 4"));
        Assert.Equal(new Padding(16, 31, 10, 0), converter.ConvertFrom(null, CultureInfo.InvariantCulture, "0x10, &h1F, #A, 0"));
    }

    [Theory]
    [InlineData(typeof(string), true)]
    [InlineData(typeof(InstanceDescriptor), true)]
    [InlineData(typeof(TableLayoutPanelCellPosition), false)]
    [InlineData(typeof(int), false)]
    [InlineData(null, false)]
    public void PaddingConverter_CanConvertTo_Invoke_ReturnsExpected(Type destinationType, bool expected)
    {
        PaddingConverter converter = new();
        Assert.Equal(expected, converter.CanConvertTo(destinationType));
    }

    [Fact]
    [UseDefaultXunitCulture]
    public void PaddingConverter_ConvertTo_String_ReturnsExpected()
    {
        PaddingConverter converter = new();
        Assert.Equal("1, 2, 3, 4", converter.ConvertTo(new Padding(1, 2, 3, 4), typeof(string)));
        Assert.Equal("1, 2, 3, 4", converter.ConvertTo(null, null, new Padding(1, 2, 3, 4), typeof(string)));
        Assert.Equal("1, 2, 3, 4", converter.ConvertTo(null, CultureInfo.InvariantCulture, new Padding(1, 2, 3, 4), typeof(string)));
    }

    private static CultureInfo CreateSemicolonListSeparatorCulture()
    {
        CultureInfo culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.TextInfo.ListSeparator = ";";
        return culture;
    }

    public static IEnumerable<TheoryDataRow<Padding, string, string>> ConvertToString_RoundTrip_TestData()
    {
        yield return new(new Padding(1, 2, 3, 4), "1, 2, 3, 4", "1; 2; 3; 4");
        yield return new(new Padding(5), "5, 5, 5, 5", "5; 5; 5; 5");
        yield return new(new Padding(-1, -2, -3, -4), "-1, -2, -3, -4", "-1; -2; -3; -4");
        yield return new(Padding.Empty, "0, 0, 0, 0", "0; 0; 0; 0");
        yield return new(default, "0, 0, 0, 0", "0; 0; 0; 0");

        // The smallest and largest Int32 sides are formatted in full and parse back without overflow.
        yield return new(new Padding(int.MinValue, int.MaxValue, 0, 1), "-2147483648, 2147483647, 0, 1", "-2147483648; 2147483647; 0; 1");

        // Equal sides whose uniform flag was cleared by a side assignment still round-trip to an equal value.
        yield return new(new Padding(5) { Left = 5 }, "5, 5, 5, 5", "5; 5; 5; 5");
    }

    [Theory]
    [MemberData(nameof(ConvertToString_RoundTrip_TestData))]
    public void PaddingConverter_ConvertToString_RoundTripsWithCultureListSeparator(Padding padding, string invariantText, string semicolonText)
    {
        // The string form is joined and parsed with the supplied culture's list separator, so text produced
        // for a culture converts back to an equal Padding with that same culture, including negative and empty values.
        // The numbers themselves are formatted with the current thread culture, which is pinned for the exact-text checks.
        using ThreadCultureChange cultureChange = new(CultureInfo.InvariantCulture);
        PaddingConverter converter = new();
        CultureInfo semicolonCulture = CreateSemicolonListSeparatorCulture();

        foreach ((CultureInfo culture, string expectedText) in new[] { (CultureInfo.InvariantCulture, invariantText), (semicolonCulture, semicolonText) })
        {
            string text = Assert.IsType<string>(converter.ConvertTo(null, culture, padding, typeof(string)));
            Assert.Equal(expectedText, text);

            Padding result = Assert.IsType<Padding>(converter.ConvertFrom(null, culture, text));
            Assert.Equal(padding, result);
            Assert.Equal(padding.GetHashCode(), result.GetHashCode());

            // Parsing goes through the four-side constructor, which collapses equal sides into a uniform All value.
            Assert.Equal(padding.Left == padding.Top && padding.Top == padding.Right && padding.Right == padding.Bottom ? padding.Left : -1, result.All);
        }
    }

    [Fact]
    public void PaddingConverter_ConvertFrom_TextWithOtherCultureSeparator_ThrowsArgumentException()
    {
        // Comma-separated text is not split by a culture whose list separator is a semicolon.
        PaddingConverter converter = new();
        Assert.Throws<ArgumentException>("value", () => converter.ConvertFrom(null, CreateSemicolonListSeparatorCulture(), "1, 2, 3, 4"));
    }

    public static IEnumerable<TheoryDataRow<Padding, int>> ConvertToInstanceDescriptor_RoundTrip_TestData()
    {
        yield return new(default, 0);
        yield return new(Padding.Empty, 0);
        yield return new(new Padding(5), 5);
        yield return new(new Padding(1, 2, 3, 4), -1);
        yield return new(new Padding(-1, -2, -3, -4), -1);

        // Int32 extremes survive the descriptor: a uniform maximum uses the single-value constructor, while
        // mixed minimum and maximum sides use the four-side constructor and rebuild with All = -1.
        yield return new(new Padding(int.MaxValue), int.MaxValue);
        yield return new(new Padding(int.MinValue, int.MaxValue, 0, 1), -1);
    }

    [Theory]
    [MemberData(nameof(ConvertToInstanceDescriptor_RoundTrip_TestData))]
    public void PaddingConverter_ConvertToInstanceDescriptor_InvokeRecreatesEqualPadding(Padding padding, int expectedAll)
    {
        // Designer code generated from the descriptor must rebuild an equal Padding. Default padding is emitted
        // through the four-side constructor, which collapses equal sides, so the rebuilt value reports All = 0.
        PaddingConverter converter = new();
        InstanceDescriptor descriptor = Assert.IsType<InstanceDescriptor>(converter.ConvertTo(padding, typeof(InstanceDescriptor)));

        Padding result = Assert.IsType<Padding>(descriptor.Invoke());
        Assert.Equal(padding, result);
        Assert.Equal(expectedAll, result.All);
    }

    public static IEnumerable<TheoryDataRow<Padding, object[], int>> ConvertToInstanceDescriptor_SideHistory_TestData()
    {
        yield return new(new Padding(5) { Left = 5 }, [5, 5, 5, 5], 5);
        yield return new(new Padding(1, 2, 3, 4) { All = 7 }, [7], 7);
    }

    [Theory]
    [MemberData(nameof(ConvertToInstanceDescriptor_SideHistory_TestData))]
    public void PaddingConverter_ConvertTo_InstanceDescriptor_FollowsUniformFlagFromEditHistory(Padding padding, object[] expectedArguments, int expectedAll)
    {
        // The descriptor follows whether the value is currently flagged as uniform, not whether its sides happen to
        // be equal: assigning a side (even to the same value) emits the four-side constructor, while assigning All
        // emits the single-value constructor. Either way the rebuilt Padding is equal to the original.
        PaddingConverter converter = new();
        InstanceDescriptor descriptor = Assert.IsType<InstanceDescriptor>(converter.ConvertTo(padding, typeof(InstanceDescriptor)));

        Type[] parameterTypes = expectedArguments.Length == 1 ? [typeof(int)] : [typeof(int), typeof(int), typeof(int), typeof(int)];
        Assert.Equal(typeof(Padding).GetConstructor(parameterTypes), descriptor.MemberInfo);
        Assert.Equal(expectedArguments, descriptor.Arguments);
        Assert.True(descriptor.IsComplete);

        Padding result = Assert.IsType<Padding>(descriptor.Invoke());
        Assert.Equal(padding, result);
        Assert.Equal(expectedAll, result.All);
    }

    [Fact]
    [UseDefaultXunitCulture]
    public void PaddingConverter_ConvertTo_String_UsesSpecifiedCultureForNumbers()
    {
        PaddingConverter converter = new();
        CultureInfo culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.NegativeSign = "~";
        culture.TextInfo.ListSeparator = ";";
        Padding padding = new(-1, 2, -3, 4);

        string serialized = converter.ConvertToString(null, culture, padding);

        Assert.Equal("~1; 2; ~3; 4", serialized);
        Assert.Equal(padding, converter.ConvertFromString(null, culture, serialized));
    }

    [Fact]
    public void PaddingConverter_ConvertTo_InstanceDescriptor_ReturnsExpected()
    {
        PaddingConverter converter = new();
        InstanceDescriptor descriptor = Assert.IsType<InstanceDescriptor>(converter.ConvertTo(new Padding(1, 2, 3, 4), typeof(InstanceDescriptor)));
        Assert.Equal(typeof(Padding).GetConstructor([typeof(int), typeof(int), typeof(int), typeof(int)]), descriptor.MemberInfo);
        Assert.Equal(new object[] { 1, 2, 3, 4 }, descriptor.Arguments);
    }

    [Fact]
    public void PaddingConverter_ConvertTo_InstanceDescriptorAll_ReturnsExpected()
    {
        PaddingConverter converter = new();
        InstanceDescriptor descriptor = Assert.IsType<InstanceDescriptor>(converter.ConvertTo(new Padding(1, 1, 1, 1), typeof(InstanceDescriptor)));
        Assert.Equal(typeof(Padding).GetConstructor([typeof(int)]), descriptor.MemberInfo);
        Assert.Equal(new object[] { 1 }, descriptor.Arguments);
    }

    [Fact]
    public void PaddingConverter_ConvertTo_NullDestinationType_ThrowsArgumentNullException()
    {
        PaddingConverter converter = new();
        Assert.Throws<ArgumentNullException>("destinationType", () => converter.ConvertTo(new object(), null));
    }

    [Fact]
    public void PaddingConverter_ConvertTo_ValueNotPadding_ThrowsNotSupportedException()
    {
        PaddingConverter converter = new();
        Assert.Throws<NotSupportedException>(() => converter.ConvertTo(1, typeof(InstanceDescriptor)));
    }

    [Theory]
    [InlineData(typeof(Padding))]
    [InlineData(typeof(int))]
    public void PaddingConverter_ConvertTo_InvalidDestinationType_ThrowsNotSupportedException(Type destinationType)
    {
        PaddingConverter converter = new();
        Assert.Throws<NotSupportedException>(() => converter.ConvertTo(default(Padding), destinationType));
    }

    public static IEnumerable<TheoryDataRow<Padding, int, Padding>> CreateInstance_TestData()
    {
        yield return new(new Padding(1), 1, new Padding(1, 2, 3, 4));
        yield return new(new Padding(1), 2, new Padding(2));
        yield return new(new Padding(1, 2, 3, 4), -1, new Padding(1, 2, 3, 4));
        yield return new(new Padding(1, 2, 3, 4), 1, new Padding(1));
    }

    [Theory]
    [MemberData(nameof(CreateInstance_TestData))]
    public void PaddingConverter_CreateInstance_ValidPropertyValuesAll_ReturnsExpected(Padding instance, int all, Padding result)
    {
        PaddingConverter converter = new();
        Mock<ITypeDescriptorContext> mockContext = new(MockBehavior.Strict);
        mockContext
            .Setup(c => c.Instance)
            .Returns(new ClassWithPadding { Padding = instance });
        mockContext
            .Setup(c => c.PropertyDescriptor)
            .Returns(TypeDescriptor.GetProperties(typeof(ClassWithPadding))[0]);
        Padding padding = Assert.IsType<Padding>(converter.CreateInstance(
            mockContext.Object, new Dictionary<string, object>
            {
                { nameof(Padding.All), all },
                { nameof(Padding.Left), 1 },
                { nameof(Padding.Top), 2 },
                { nameof(Padding.Right), 3 },
                { nameof(Padding.Bottom), 4 }
            }));
        Assert.Equal(result, padding);
    }

    [Fact]
    public void PaddingConverter_CreateInstance_ValidPropertyValuesNullContext_ReturnsExpected()
    {
        PaddingConverter converter = new();
        Padding expected = new(1, 2, 3, 4);
        Padding padding = Assert.IsType<Padding>(converter.CreateInstance(
            null, new Dictionary<string, object>
            {
                { nameof(Padding.All), expected.All },
                { nameof(Padding.Left), expected.Left },
                { nameof(Padding.Top), expected.Top },
                { nameof(Padding.Right), expected.Right },
                { nameof(Padding.Bottom), expected.Bottom }
            }));
        Assert.Equal(expected, padding);
    }

    [Fact]
    public void PaddingConverter_CreateInstance_NullPropertyValues_ThrowsArgumentNullException()
    {
        PaddingConverter converter = new();
        Assert.Throws<ArgumentNullException>("propertyValues", () => converter.CreateInstance(new Mock<ITypeDescriptorContext>(MockBehavior.Strict).Object, null));
    }

    public static IEnumerable<TheoryDataRow<IDictionary>> CreateInstance_InvalidPropertyValueType_TestData()
    {
        yield return new(
            new Dictionary<string, object>
            {
                { nameof(Padding.All), new object() },
                { nameof(Padding.Left), 2 },
                { nameof(Padding.Top), 2 },
                { nameof(Padding.Right), 3 },
                { nameof(Padding.Bottom), 4 }
            });
        yield return new(
            new Dictionary<string, object>
            {
                { nameof(Padding.All), null },
                { nameof(Padding.Left), 2 },
                { nameof(Padding.Top), 2 },
                { nameof(Padding.Right), 3 },
                { nameof(Padding.Bottom), 4 }
            });
        yield return new(
            new Dictionary<string, object>
            {
                { nameof(Padding.Left), 2 },
                { nameof(Padding.Top), 2 },
                { nameof(Padding.Right), 3 },
                { nameof(Padding.Bottom), 4 }
            });

        yield return new(
            new Dictionary<string, object>
            {
                { nameof(Padding.All), 1 },
                { nameof(Padding.Left), new object() },
                { nameof(Padding.Top), 2 },
                { nameof(Padding.Right), 3 },
                { nameof(Padding.Bottom), 4 }
            });
        yield return new(
            new Dictionary<string, object>
            {
                { nameof(Padding.All), 1 },
                { nameof(Padding.Left), null },
                { nameof(Padding.Top), 2 },
                { nameof(Padding.Right), 3 },
                { nameof(Padding.Bottom), 4 }
            });
        yield return new(
            new Dictionary<string, object>
            {
                { nameof(Padding.All), 1 },
                { nameof(Padding.Top), 2 },
                { nameof(Padding.Right), 3 },
                { nameof(Padding.Bottom), 4 }
            });

        yield return new(
            new Dictionary<string, object>
            {
                { nameof(Padding.All), 1 },
                { nameof(Padding.Left), 2 },
                { nameof(Padding.Top), new object() },
                { nameof(Padding.Right), 3 },
                { nameof(Padding.Bottom), 4 }
            });
        yield return new(
            new Dictionary<string, object>
            {
                { nameof(Padding.All), 1 },
                { nameof(Padding.Left), 2 },
                { nameof(Padding.Top), null },
                { nameof(Padding.Right), 3 },
                { nameof(Padding.Bottom), 4 }
            });
        yield return new(
            new Dictionary<string, object>
            {
                { nameof(Padding.All), 1 },
                { nameof(Padding.Left), 2 },
                { nameof(Padding.Right), 3 },
                { nameof(Padding.Bottom), 4 }
            });

        yield return new(
            new Dictionary<string, object>
            {
                { nameof(Padding.All), 1 },
                { nameof(Padding.Left), 2 },
                { nameof(Padding.Top), 2 },
                { nameof(Padding.Right), new object() },
                { nameof(Padding.Bottom), 4 }
            });
        yield return new(
            new Dictionary<string, object>
            {
                { nameof(Padding.All), 1 },
                { nameof(Padding.Left), 2 },
                { nameof(Padding.Top), 2 },
                { nameof(Padding.Right), null },
                { nameof(Padding.Bottom), 4 }
            });
        yield return new(
            new Dictionary<string, object>
            {
                { nameof(Padding.All), 1 },
                { nameof(Padding.Left), 2 },
                { nameof(Padding.Top), 2 },
                { nameof(Padding.Bottom), 4 }
            });

        yield return new(
            new Dictionary<string, object>
            {
                { nameof(Padding.All), 1 },
                { nameof(Padding.Left), 2 },
                { nameof(Padding.Top), 2 },
                { nameof(Padding.Right), 3 },
                { nameof(Padding.Bottom), new object() }
            });
        yield return new(
            new Dictionary<string, object>
            {
                { nameof(Padding.All), 1 },
                { nameof(Padding.Left), 2 },
                { nameof(Padding.Top), 2 },
                { nameof(Padding.Right), 3 },
                { nameof(Padding.Bottom), null }
            });
        yield return new(
            new Dictionary<string, object>
            {
                { nameof(Padding.All), 1 },
                { nameof(Padding.Left), 2 },
                { nameof(Padding.Top), 2 },
                { nameof(Padding.Right), 3 }
            });
    }

    [Theory]
    [MemberData(nameof(CreateInstance_InvalidPropertyValueType_TestData))]
    public void PaddingConverter_CreateInstance_InvalidPropertyValueType_ThrowsArgumentException(IDictionary propertyValues)
    {
        PaddingConverter converter = new();
        Mock<ITypeDescriptorContext> mockContext = new(MockBehavior.Strict);
        mockContext
            .Setup(c => c.Instance)
            .Returns(new ClassWithPadding { Padding = new(1) });
        mockContext
            .Setup(c => c.PropertyDescriptor)
            .Returns(TypeDescriptor.GetProperties(typeof(ClassWithPadding))[0]);

        Assert.Throws<ArgumentException>("propertyValues", () => converter.CreateInstance(mockContext.Object, propertyValues));
    }

    [Fact]
    public void PaddingConverter_CreateInstance_UnknownInstanceType_ReturnsExpected()
    {
        PaddingConverter converter = new();
        Mock<ITypeDescriptorContext> mockContext = new(MockBehavior.Strict);
        mockContext
            .Setup(c => c.Instance)
            .Returns("abc");
        mockContext
            .Setup(c => c.PropertyDescriptor)
            .Returns(TypeDescriptor.GetProperties(typeof(string))[0]);

        var propertyValues = new Dictionary<string, object>
        {
            { nameof(Padding.All), 1 },
            { nameof(Padding.Left), 2 },
            { nameof(Padding.Top), 2 },
            { nameof(Padding.Right), 3 },
            { nameof(Padding.Bottom), 4 },
        };

        Padding expected = new(2, 2, 3, 4);
        Padding padding = Assert.IsType<Padding>(converter.CreateInstance(mockContext.Object, propertyValues));
        Assert.Equal(expected, padding);
    }

    public static IEnumerable<TheoryDataRow<Padding, int, IDictionary>> CreateInstance_AllChanged_TestData()
    {
        yield return new(new Padding(1, 2, 3, 4), 7, new Dictionary<string, object> { { nameof(Padding.All), 7 } });
        yield return new(
            new Padding(1),
            0,
            new Dictionary<string, object>
            {
                { nameof(Padding.All), 0 },
                { nameof(Padding.Left), new object() },
                { nameof(Padding.Top), "2" },
                { nameof(Padding.Right), 3L },
                { nameof(Padding.Bottom), 4.0 }
            });
        yield return new(
            new Padding(1, 2, 3, 4),
            9,
            new Dictionary<string, object>
            {
                { nameof(Padding.All), 9 },
                { nameof(Padding.Left), null },
                { nameof(Padding.Top), null },
                { nameof(Padding.Right), null },
                { nameof(Padding.Bottom), null }
            });
        yield return new(new Padding(1), -1, new Dictionary<string, object> { { nameof(Padding.All), -1 } });
        yield return new(
            new Padding(1, 2, 3, 4),
            3,
            new Dictionary<string, object>
            {
                { nameof(Padding.All), 3 },
                { nameof(Padding.Left), 1 },
                { nameof(Padding.Top), 2 },
                { nameof(Padding.Right), 3 },
                { nameof(Padding.Bottom), 4 }
            });
    }

    [Theory]
    [MemberData(nameof(CreateInstance_AllChanged_TestData))]
    public void PaddingConverter_CreateInstance_AllChanged_IgnoresSideEntries(Padding original, int all, IDictionary propertyValues)
    {
        // When the edited Padding's All differs from the original, a uniform Padding is created from All
        // alone, so absent, null, wrongly typed or still-valid side entries are never used.
        PaddingConverter converter = new();
        Mock<ITypeDescriptorContext> mockContext = new(MockBehavior.Strict);
        mockContext
            .Setup(c => c.Instance)
            .Returns(new ClassWithPadding { Padding = original });
        mockContext
            .Setup(c => c.PropertyDescriptor)
            .Returns(TypeDescriptor.GetProperties(typeof(ClassWithPadding))[0]);

        Padding padding = Assert.IsType<Padding>(converter.CreateInstance(mockContext.Object, propertyValues));

        Assert.Equal(all, padding.All);
        Assert.Equal(all, padding.Left);
        Assert.Equal(all, padding.Top);
        Assert.Equal(all, padding.Right);
        Assert.Equal(all, padding.Bottom);

        // All returns -1 both for a uniform -1 Padding and for a nonuniform one, so check that the
        // result is uniform through the All descriptor.
        object boxedPadding = padding;
        Assert.True(converter.GetProperties(boxedPadding)[nameof(Padding.All)].ShouldSerializeValue(boxedPadding));
    }

    public static IEnumerable<TheoryDataRow<IDictionary>> CreateInstance_NoOriginalAllEntry_TestData()
    {
        yield return new(new Dictionary<string, object>
        {
            { nameof(Padding.Left), 1 },
            { nameof(Padding.Top), 2 },
            { nameof(Padding.Right), 3 },
            { nameof(Padding.Bottom), 4 }
        });
        yield return new(new Dictionary<string, object>
        {
            { nameof(Padding.All), new object() },
            { nameof(Padding.Left), 1 },
            { nameof(Padding.Top), 2 },
            { nameof(Padding.Right), 3 },
            { nameof(Padding.Bottom), 4 }
        });
        yield return new(new Dictionary<string, object>
        {
            { nameof(Padding.All), null },
            { nameof(Padding.Left), 1 },
            { nameof(Padding.Top), 2 },
            { nameof(Padding.Right), 3 },
            { nameof(Padding.Bottom), 4 }
        });
    }

    [Theory]
    [MemberData(nameof(CreateInstance_NoOriginalAllEntry_TestData))]
    public void PaddingConverter_CreateInstance_NullContext_IgnoresAllEntry(IDictionary propertyValues)
    {
        // Without a context there is no original Padding, so the All entry is never read and the
        // result is built from the individual sides even when All is missing or malformed.
        PaddingConverter converter = new();

        Padding padding = Assert.IsType<Padding>(converter.CreateInstance(null, propertyValues));

        Assert.Equal(new Padding(1, 2, 3, 4), padding);
        Assert.Equal(-1, padding.All);
    }

    [Theory]
    [MemberData(nameof(CreateInstance_NoOriginalAllEntry_TestData))]
    public void PaddingConverter_CreateInstance_NullPropertyDescriptor_IgnoresAllEntryAndInstance(IDictionary propertyValues)
    {
        // A context without a property descriptor provides no original Padding. The strict mock does not
        // set up Instance, so this also verifies the instance is never requested.
        PaddingConverter converter = new();
        Mock<ITypeDescriptorContext> mockContext = new(MockBehavior.Strict);
        mockContext
            .Setup(c => c.PropertyDescriptor)
            .Returns((PropertyDescriptor)null);

        Padding padding = Assert.IsType<Padding>(converter.CreateInstance(mockContext.Object, propertyValues));

        Assert.Equal(new Padding(1, 2, 3, 4), padding);
        mockContext.Verify(c => c.PropertyDescriptor, Times.Once());
    }

    [Fact]
    public void PaddingConverter_CreateInstance_UnchangedAllWithEqualSides_ReturnsUniformPadding()
    {
        // A nonuniform original keeps All at -1; when the edited sides become equal the rebuilt
        // Padding is uniform again and reports the shared value through All.
        PaddingConverter converter = new();
        Mock<ITypeDescriptorContext> mockContext = new(MockBehavior.Strict);
        mockContext
            .Setup(c => c.Instance)
            .Returns(new ClassWithPadding { Padding = new Padding(1, 2, 3, 4) });
        mockContext
            .Setup(c => c.PropertyDescriptor)
            .Returns(TypeDescriptor.GetProperties(typeof(ClassWithPadding))[0]);

        Padding padding = Assert.IsType<Padding>(converter.CreateInstance(
            mockContext.Object, new Dictionary<string, object>
            {
                { nameof(Padding.All), -1 },
                { nameof(Padding.Left), 5 },
                { nameof(Padding.Top), 5 },
                { nameof(Padding.Right), 5 },
                { nameof(Padding.Bottom), 5 }
            }));

        Assert.Equal(5, padding.All);
        Assert.Equal(new Padding(5), padding);
    }

    [Fact]
    public void PaddingConverter_GetProperties_NullAttributes_OrdersSidesBeforeOtherProperties()
    {
        // Without an attribute filter the non-browsable computed properties are also returned; the
        // padding properties stay first in All, Left, Top, Right, Bottom order and the rest follow by name.
        PaddingConverter converter = new();

        PropertyDescriptorCollection properties = converter.GetProperties(null, new Padding(1, 2, 3, 4), null);

        Assert.Equal(
            [
                nameof(Padding.All),
                nameof(Padding.Left),
                nameof(Padding.Top),
                nameof(Padding.Right),
                nameof(Padding.Bottom),
                nameof(Padding.Horizontal),
                nameof(Padding.Size),
                nameof(Padding.Vertical)
            ],
            properties.Cast<PropertyDescriptor>().Select(p => p.Name));
    }

    [Fact]
    public void PaddingConverter_GetProperties_NonBrowsableFilter_ReturnsOnlyComputedProperties()
    {
        // Filtering for non-browsable properties excludes every side property, so the sort order
        // falls back to property names for the computed properties that remain.
        PaddingConverter converter = new();

        PropertyDescriptorCollection properties = converter.GetProperties(null, new Padding(1), [BrowsableAttribute.No]);

        Assert.Equal(
            [nameof(Padding.Horizontal), nameof(Padding.Size), nameof(Padding.Vertical)],
            properties.Cast<PropertyDescriptor>().Select(p => p.Name));
    }

    [Theory]
    [InlineData(nameof(Padding.Left))]
    [InlineData(nameof(Padding.Top))]
    [InlineData(nameof(Padding.Right))]
    [InlineData(nameof(Padding.Bottom))]
    public void PaddingConverter_GetProperties_ResetSideOnUniformPadding_StopsSerializingAll(string sideName)
    {
        // Resetting one side of a uniform Padding through the exposed descriptors zeroes only that side,
        // makes the Padding nonuniform and switches the All descriptor from serializable to not serializable.
        PaddingConverter converter = new();
        object boxedPadding = new Padding(5);
        PropertyDescriptorCollection properties = converter.GetProperties(boxedPadding);
        PropertyDescriptor allProperty = properties[nameof(Padding.All)];
        PropertyDescriptor sideProperty = properties[sideName];
        Assert.True(allProperty.CanResetValue(boxedPadding));
        Assert.True(allProperty.ShouldSerializeValue(boxedPadding));

        sideProperty.ResetValue(boxedPadding);

        Padding padding = (Padding)boxedPadding;
        Assert.Equal(-1, padding.All);
        Assert.Equal(sideName == nameof(Padding.Left) ? 0 : 5, padding.Left);
        Assert.Equal(sideName == nameof(Padding.Top) ? 0 : 5, padding.Top);
        Assert.Equal(sideName == nameof(Padding.Right) ? 0 : 5, padding.Right);
        Assert.Equal(sideName == nameof(Padding.Bottom) ? 0 : 5, padding.Bottom);
        Assert.Equal(0, sideProperty.GetValue(boxedPadding));
        Assert.False(allProperty.CanResetValue(boxedPadding));
        Assert.False(allProperty.ShouldSerializeValue(boxedPadding));
    }

    [Fact]
    public void PaddingConverter_GetProperties_ResetLastSideToMatch_KeepsAllUnset()
    {
        // Resetting the only nonzero side makes every side zero, but side resets never restore the
        // uniform state; only a subsequent All reset makes All serializable again.
        PaddingConverter converter = new();
        object boxedPadding = new Padding(0, 0, 0, 4);
        PropertyDescriptorCollection properties = converter.GetProperties(boxedPadding);
        PropertyDescriptor allProperty = properties[nameof(Padding.All)];

        properties[nameof(Padding.Bottom)].ResetValue(boxedPadding);

        Assert.Equal(new Padding(0), (Padding)boxedPadding);
        Assert.Equal(-1, ((Padding)boxedPadding).All);
        Assert.Equal(-1, allProperty.GetValue(boxedPadding));
        Assert.False(allProperty.ShouldSerializeValue(boxedPadding));

        allProperty.ResetValue(boxedPadding);

        Assert.Equal(0, ((Padding)boxedPadding).All);
        Assert.Equal(0, allProperty.GetValue(boxedPadding));
        Assert.True(allProperty.CanResetValue(boxedPadding));
        Assert.True(allProperty.ShouldSerializeValue(boxedPadding));
    }

    [Fact]
    public void PaddingConverter_GetCreateInstanceSupported_Invoke_ReturnsTrue()
    {
        PaddingConverter converter = new();
        Assert.True(converter.GetCreateInstanceSupported());
    }

    [Fact]
    public void PaddingConverter_GetProperties_Invoke_ReturnsExpected()
    {
        PaddingConverter converter = new();
        PropertyDescriptorCollection properties = converter.GetProperties(null);
        Assert.Equal(5, properties.Count);
        Assert.Equal(nameof(Padding.All), properties[0].Name);
        Assert.Equal(nameof(Padding.Left), properties[1].Name);
        Assert.Equal(nameof(Padding.Top), properties[2].Name);
        Assert.Equal(nameof(Padding.Right), properties[3].Name);
        Assert.Equal(nameof(Padding.Bottom), properties[4].Name);
    }

    [Fact]
    public void PaddingConverter_GetPropertiesSupported_Invoke_ReturnsTrue()
    {
        PaddingConverter converter = new();
        Assert.True(converter.GetPropertiesSupported());
    }

    private class ClassWithPadding
    {
        public Padding Padding { get; set; }
    }
}
