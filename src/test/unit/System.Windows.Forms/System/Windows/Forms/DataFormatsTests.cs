// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel;

namespace System.Windows.Forms.Tests;

// NB: doesn't require thread affinity
public partial class DataFormatsTests
{
    public static IEnumerable<TheoryDataRow<string, string>> KnownFormats_TestData()
    {
        yield return new(DataFormats.Bitmap, "Bitmap");
        yield return new(DataFormats.CommaSeparatedValue, "Csv");
        yield return new(DataFormats.Dib, "DeviceIndependentBitmap");
        yield return new(DataFormats.Dif, "DataInterchangeFormat");
        yield return new(DataFormats.EnhancedMetafile, "EnhancedMetafile");
        yield return new(DataFormats.FileDrop, "FileDrop");
        yield return new(DataFormats.Html, "HTML Format");
        yield return new(DataFormats.Locale, "Locale");
        yield return new(DataFormats.MetafilePict, "MetaFilePict");
        yield return new(DataFormats.OemText, "OEMText");
        yield return new(DataFormats.Palette, "Palette");
        yield return new(DataFormats.PenData, "PenData");
        yield return new(DataFormats.Riff, "RiffAudio");
        yield return new(DataFormats.Rtf, "Rich Text Format");
        yield return new(DataFormats.Serializable, "PersistentObject");
        yield return new(DataFormats.StringFormat, "System.String");
        yield return new(DataFormats.SymbolicLink, "SymbolicLink");
        yield return new(DataFormats.Text, "Text");
        yield return new(DataFormats.Tiff, "TaggedImageFileFormat");
        yield return new(DataFormats.UnicodeText, "UnicodeText");
        yield return new(DataFormats.WaveAudio, "WaveAudio");
    }

    [Theory]
    [MemberData(nameof(KnownFormats_TestData))]
    public void DataFormats_KnownFormat_Get_ReturnsExpected(string value, string expected)
    {
        Assert.Equal(expected, value);
    }

    public static IEnumerable<TheoryDataRow<string, string, int>> GetFormat_KnownString_TestData()
    {
        yield return new(DataFormats.Bitmap, "Bitmap", 2);
        yield return new(DataFormats.Dib, "DeviceIndependentBitmap", 8);
        yield return new(DataFormats.Dif, "DataInterchangeFormat", 5);
        yield return new(DataFormats.EnhancedMetafile, "EnhancedMetafile", 14);
        yield return new(DataFormats.FileDrop, "FileDrop", 15);
        yield return new(DataFormats.Locale, "Locale", 16);
        yield return new(DataFormats.MetafilePict, "MetaFilePict", 3);
        yield return new(DataFormats.OemText, "OEMText", 7);
        yield return new(DataFormats.Palette, "Palette", 9);
        yield return new(DataFormats.PenData, "PenData", 10);
        yield return new(DataFormats.Riff, "RiffAudio", 11);
        yield return new(DataFormats.SymbolicLink, "SymbolicLink", 4);
        yield return new(DataFormats.Text, "Text", 1);
        yield return new(DataFormats.Tiff, "TaggedImageFileFormat", 6);
        yield return new(DataFormats.UnicodeText, "UnicodeText", 13);
        yield return new(DataFormats.WaveAudio, "WaveAudio", 12);
    }

    [Theory]
    [MemberData(nameof(GetFormat_KnownString_TestData))]
    public void DataFormats_GetFormat_InvokeKnownString_ReturnsExpected(string format, string expectedName, int expectedId)
    {
        DataFormats.Format result = DataFormats.GetFormat(format);
        Assert.Same(result, DataFormats.GetFormat(format.ToLowerInvariant()));
        Assert.Equal(expectedName, result.Name);
        Assert.Equal(expectedId, result.Id);

        // Call again to test caching behavior.
        Assert.Same(result, DataFormats.GetFormat(format));
    }

    public static IEnumerable<TheoryDataRow<string, string>> GetFormat_UnknownString_TestData()
    {
        yield return new(DataFormats.CommaSeparatedValue, "Csv");
        yield return new(DataFormats.Html, "HTML Format");
        yield return new(DataFormats.Rtf, "Rich Text Format");
        yield return new(DataFormats.Serializable, "PersistentObject");
        yield return new(DataFormats.StringFormat, "System.String");
        yield return new("Custom", "Custom");
    }

    [Theory]
    [MemberData(nameof(GetFormat_UnknownString_TestData))]
    public void DataFormats_GetFormat_InvokeUnknownFormatString_ReturnsExpected(string format, string expectedName)
    {
        DataFormats.Format result = DataFormats.GetFormat(format);
        Assert.Same(result, DataFormats.GetFormat(format));
        Assert.Same(result, DataFormats.GetFormat(format.ToLowerInvariant()));
        Assert.Equal(expectedName, result.Name);

        // Internally the format is registered with RegisterClipboardFormat.
        // According to the documentation: "Registered clipboard formats are
        // identified by values in the range 0xC000 through 0xFFFF."
        Assert.True(result.Id >= 0xC000);
        Assert.True(result.Id < 0xFFFF);

        // Should register the format.
        Assert.Same(result, DataFormats.GetFormat(result.Id));
    }

    [Fact]
    public void DataFormats_GetFormat_NullOrEmptyString_ArgumentException()
    {
        Assert.Throws<ArgumentException>("format", () => DataFormats.GetFormat(""));
        Assert.Throws<ArgumentNullException>("format", () => DataFormats.GetFormat(null));
    }

    public static IEnumerable<TheoryDataRow<string>> GetFormat_InvalidFormat_TestData()
    {
        yield return new(new string('a', 256));
    }

    [Theory]
    [MemberData(nameof(GetFormat_InvalidFormat_TestData))]
    public void DataFormats_GetFormat_InvalidFormat_ThrowsWin32Exception(string format)
    {
        Assert.Throws<Win32Exception>(() => DataFormats.GetFormat(format));
    }

    public static IEnumerable<TheoryDataRow<object, string>> GetFormat_Int_TestData()
    {
        yield return new(2, "Bitmap");
        yield return new(8, "DeviceIndependentBitmap");
        yield return new(5, "DataInterchangeFormat");
        yield return new(14, "EnhancedMetafile");
        yield return new(15, "FileDrop");
        yield return new(16, "Locale");
        yield return new(3, "MetaFilePict");
        yield return new(7, "OEMText");
        yield return new(9, "Palette");
        yield return new(10, "PenData");
        yield return new(11, "RiffAudio");
        yield return new(4, "SymbolicLink");
        yield return new(1, "Text");
        yield return new(6, "TaggedImageFileFormat");
        yield return new(13, "UnicodeText");
        yield return new(12, "WaveAudio");
        yield return new(12 & 0xFFFFFFFF, "WaveAudio");

        yield return new(-1, "Format65535");
        yield return new(1234, "Format1234");
    }

    [Theory]
    [MemberData(nameof(GetFormat_Int_TestData))]
#pragma warning disable xUnit1039 // Preserve the original boxed uint row; xUnit converts it to the int parameter.
    public void DataFormats_GetFormat_InvokeId_ReturnsExpected(int id, string expectedName)
#pragma warning restore xUnit1039
    {
        DataFormats.Format result = DataFormats.GetFormat(id);
        Assert.Equal(result, DataFormats.GetFormat(id));
        Assert.Equal(expectedName, result.Name);
        Assert.Equal(id & 0xFFFF, result.Id);
    }

    [Theory]
    [InlineData(null, -1)]
    [InlineData("", 0)]
    [InlineData("name", int.MaxValue)]
    public void DataFormats_Format_Ctor_String_Int(string name, int id)
    {
        var format = new DataFormats.Format(name, id);
        Assert.Equal(name, format.Name);
    }
}
