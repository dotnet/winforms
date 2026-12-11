// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using static System.ComponentModel.TypeConverter;

namespace System.Windows.Forms.Tests;

// NB: doesn't require thread affinity
public class TreeViewImageIndexConverterTests
{
    [Theory]
    [InlineData("en-US")]
    [InlineData("fr-FR")]
    public void ConvertFrom_ResourceLabels_IgnoresCase(string uiCulture)
    {
        // Resource labels accept either case under explicit UI cultures, including neutral-resource fallback.
        using ThreadCultureChange culture = new(CultureInfo.InvariantCulture, CultureInfo.GetCultureInfo(uiCulture));
        CultureInfo parsingCulture = CultureInfo.GetCultureInfo("tr-TR");
        TreeViewImageIndexConverter converter = new();
        string defaultLabel = SR.toStringDefault;
        string noneLabel = SR.toStringNone;

        if (uiCulture == "en-US")
        {
            defaultLabel.Should().Be("(default)");
            noneLabel.Should().Be("(none)");
        }

        converter.ConvertFrom(null, parsingCulture, defaultLabel.ToUpper(parsingCulture)).Should().Be(-1);
        converter.ConvertFrom(null, parsingCulture, defaultLabel.ToLower(parsingCulture)).Should().Be(-1);
        converter.ConvertFrom(null, parsingCulture, noneLabel.ToUpper(parsingCulture)).Should().Be(-2);
        converter.ConvertFrom(null, parsingCulture, noneLabel.ToLower(parsingCulture)).Should().Be(-2);
        converter.ConvertTo(null, parsingCulture, -1, typeof(string)).Should().Be(defaultLabel);
        converter.ConvertTo(null, parsingCulture, -2, typeof(string)).Should().Be(noneLabel);
    }

    [Theory]
    [InlineData(-3)]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(int.MaxValue)]
    public void ConvertFrom_OrdinaryIndex_RoundTrips(int index)
    {
        // Values outside the two display sentinels retain ordinary Int32 conversion semantics.
        TreeViewImageIndexConverter converter = new();
        string text = index.ToString(CultureInfo.InvariantCulture);

        converter.ConvertFrom(null, CultureInfo.InvariantCulture, text).Should().Be(index);
        converter.ConvertTo(null, CultureInfo.InvariantCulture, index, typeof(string)).Should().Be(text);
    }

    [Fact]
    public void TreeViewImageIndexConverter_IncludeNoneAsStandardValue_ReturnsFalse()
    {
        Assert.False(new TreeViewImageIndexConverter().TestAccessor.Dynamic.IncludeNoneAsStandardValue);
    }

    [Fact]
    public void TreeViewImageIndexConverter_ConvertTo_destinationType_null_ThrowsArgumentNullException()
    {
        TreeViewImageIndexConverter converter = new();

        Assert.Throws<ArgumentNullException>("destinationType", () => converter.ConvertTo(context: null, culture: null, new object(), destinationType: (Type)null!));
    }

    public static IEnumerable<TheoryDataRow<string, int>> TreeViewImageIndexConverter_ConvertFrom_special_string_to_int_ReturnsExpected_TestData()
    {
        yield return new(SR.toStringDefault, -1);
        yield return new(SR.toStringDefault, ImageList.Indexer.DefaultIndex);
        yield return new(SR.toStringNone, -2);
        yield return new(SR.toStringNone, ImageList.Indexer.NoneIndex);
    }

    [Theory]
    [MemberData(nameof(TreeViewImageIndexConverter_ConvertFrom_special_string_to_int_ReturnsExpected_TestData))]
    public void TreeViewImageIndexConverter_ConvertFrom_special_string_to_int_ReturnsExpected(object value, object expected)
    {
        TreeViewImageIndexConverter converter = new();

        object? result = converter.ConvertFrom(context: null, culture: null, value);

        Assert.Equal(expected, result);
    }

    public static IEnumerable<TheoryDataRow<int, string>> TreeViewImageIndexConverter_ConvertTo_special_int_to_string_ReturnsExpected_TestData()
    {
        yield return new(-1, SR.toStringDefault);
        yield return new(ImageList.Indexer.DefaultIndex, SR.toStringDefault);
        yield return new(-2, SR.toStringNone);
        yield return new(ImageList.Indexer.NoneIndex, SR.toStringNone);
    }

    [Theory]
    [MemberData(nameof(TreeViewImageIndexConverter_ConvertTo_special_int_to_string_ReturnsExpected_TestData))]
    public void TreeViewImageIndexConverter_ConvertTo_special_int_to_string_ReturnsExpected(object value, object expected)
    {
        TreeViewImageIndexConverter converter = new();

        object? result = converter.ConvertTo(context: null, culture: null, value, destinationType: typeof(string));

        Assert.Equal(expected, result);
    }

    [Fact]
    public void TreeViewImageIndexConverter_GetStandardValues_Null_Context_ReturnsExpected()
    {
        TreeViewImageIndexConverter converter = new();

        StandardValuesCollection result = converter.GetStandardValues(context: null);

        Assert.Equal(2, result.Count);
        Assert.Equal(ImageList.Indexer.DefaultIndex, result[0]);
        Assert.Equal(ImageList.Indexer.NoneIndex, result[1]);
    }

    [Fact]
    public void TreeViewImageIndexConverter_GetStandardValues_WithContext_ReturnsExpected()
    {
        using ImageList imageList = new();
        using Bitmap image1 = new(10, 10);
        using Bitmap image2 = new(10, 10);
        imageList.Images.Add(image1);
        imageList.Images.Add(image2);

        using TreeView treeView = new TreeView { ImageList = imageList };
        PropertyDescriptor? propertyDescriptor = TypeDescriptor.GetProperties(treeView)["ImageList"];
        TypeDescriptorContext context = new(treeView, propertyDescriptor!);

        TreeViewImageIndexConverter converter = new();
        var result = converter.GetStandardValues(context);

        result.Count.Should().Be(imageList.Images.Count + 2);
        result.Cast<int>().Should().ContainInOrder(0, 1, ImageList.Indexer.DefaultIndex, -2);
    }

    private class TypeDescriptorContext : ITypeDescriptorContext
    {
        private readonly object _instance;
        private readonly PropertyDescriptor _propertyDescriptor;

        public TypeDescriptorContext(object instance, PropertyDescriptor propertyDescriptor)
        {
            _instance = instance;
            _propertyDescriptor = propertyDescriptor;
        }

        public IContainer? Container => null;
        public object Instance => _instance;
        public PropertyDescriptor PropertyDescriptor => _propertyDescriptor;
        public bool OnComponentChanging() => true;
        public void OnComponentChanged() { }
        public object? GetService(Type serviceType) => null;
    }
}
