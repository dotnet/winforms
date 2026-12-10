// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

#pragma warning disable WFDEV005 // Type or member is obsolete
public class DataObjectLocalStorageTests
{
    public static TheoryData<string, string[]> AliasFamilies_TheoryData() => new()
    {
        { DataFormats.Text, ["System.String", DataFormats.UnicodeText] },
        { DataFormats.UnicodeText, ["System.String", DataFormats.Text] },
        { "System.String", [DataFormats.Text, DataFormats.UnicodeText] },
        { DataFormats.FileDrop, ["FileNameW", "FileName"] },
        { "FileNameW", [DataFormats.FileDrop, "FileName"] },
        { "FileName", [DataFormats.FileDrop, "FileNameW"] },
        { DataFormats.Bitmap, ["System.Drawing.Bitmap"] },
        { "System.Drawing.Bitmap", [DataFormats.Bitmap] },
        { DataFormats.EnhancedMetafile, ["System.Drawing.Imaging.Metafile"] },
        { "System.Drawing.Imaging.Metafile", [DataFormats.EnhancedMetafile] }
    };

    // Storing a payload with conversion enabled, whether explicitly, through the two-argument SetData
    // overload, or through the format/data constructor, should advertise every synonym of the format and
    // return the same stored instance for each synonym, while lookups that disable conversion see only the
    // format that was actually stored.
    [WinFormsTheory]
    [MemberData(nameof(AliasFamilies_TheoryData))]
    public void DataObject_SetDataWithAutoConvert_ReportsAndResolvesAliases(string format, string[] aliases)
    {
        object payload = new();

        DataObject explicitAutoConvert = new();
        explicitAutoConvert.SetData(format, autoConvert: true, payload);
        DataObject defaultAutoConvert = new();
        defaultAutoConvert.SetData(format, payload);
        DataObject constructed = new(format, payload);

        foreach (DataObject dataObject in new[] { explicitAutoConvert, defaultAutoConvert, constructed })
        {
            dataObject.GetFormats(autoConvert: false).Should().Equal(format);
            dataObject.GetFormats(autoConvert: true).Should().Equal([format, .. aliases]);
            dataObject.GetFormats().Should().Equal([format, .. aliases]);

            foreach (string alias in aliases)
            {
                dataObject.GetDataPresent(alias).Should().BeTrue();
                dataObject.GetDataPresent(alias, autoConvert: true).Should().BeTrue();
                dataObject.GetDataPresent(alias, autoConvert: false).Should().BeFalse();

                dataObject.GetData(alias).Should().BeSameAs(payload);
                dataObject.GetData(alias, autoConvert: true).Should().BeSameAs(payload);
                dataObject.GetData(alias, autoConvert: false).Should().BeNull();
            }
        }
    }

    // Storing a payload with conversion disabled should hide all synonyms from GetFormats and GetDataPresent,
    // even when the caller asks for conversion. Retrieval is more permissive: a caller that requests
    // conversion can still read the payload through a synonym.
    [WinFormsTheory]
    [MemberData(nameof(AliasFamilies_TheoryData))]
    public void DataObject_SetDataWithoutAutoConvert_HidesAliases(string format, string[] aliases)
    {
        object payload = new();
        DataObject dataObject = new();
        dataObject.SetData(format, autoConvert: false, payload);

        dataObject.GetFormats(autoConvert: false).Should().Equal(format);
        dataObject.GetFormats(autoConvert: true).Should().Equal(format);
        dataObject.GetDataPresent(format, autoConvert: false).Should().BeTrue();
        dataObject.GetDataPresent(format, autoConvert: true).Should().BeTrue();
        dataObject.GetData(format, autoConvert: false).Should().BeSameAs(payload);

        foreach (string alias in aliases)
        {
            dataObject.GetDataPresent(alias).Should().BeFalse();
            dataObject.GetDataPresent(alias, autoConvert: true).Should().BeFalse();
            dataObject.GetDataPresent(alias, autoConvert: false).Should().BeFalse();

            dataObject.GetData(alias, autoConvert: false).Should().BeNull();
            dataObject.GetData(alias, autoConvert: true).Should().BeSameAs(payload);
        }
    }

    // Replacing a format's payload also replaces its conversion policy: overwriting without conversion
    // withdraws the advertised synonyms, and overwriting through the default overload restores them.
    [WinFormsFact]
    public void DataObject_SetDataOverwrite_ReplacesPayloadAndAutoConvertPolicy()
    {
        object first = new();
        object second = new();
        object third = new();
        DataObject dataObject = new();

        dataObject.SetData(DataFormats.Text, autoConvert: true, first);
        dataObject.GetFormats().Should().Equal(DataFormats.Text, "System.String", DataFormats.UnicodeText);

        dataObject.SetData(DataFormats.Text, autoConvert: false, second);
        dataObject.GetFormats().Should().Equal(DataFormats.Text);
        dataObject.GetDataPresent(DataFormats.UnicodeText).Should().BeFalse();
        dataObject.GetData(DataFormats.Text).Should().BeSameAs(second);

        dataObject.SetData(DataFormats.Text, third);
        dataObject.GetFormats().Should().Equal(DataFormats.Text, "System.String", DataFormats.UnicodeText);
        dataObject.GetDataPresent(DataFormats.UnicodeText).Should().BeTrue();
        dataObject.GetData(DataFormats.UnicodeText).Should().BeSameAs(third);
    }

    // A stored null payload for a format that allows conversion makes lookups of that format fall back to
    // its synonyms, even when the caller disabled conversion. Without conversion on the stored entry the
    // lookup returns null.
    [WinFormsTheory]
    [BoolData]
    public void DataObject_SetDataNullPayload_StoredAutoConvertEnablesAliasFallback(bool storedAutoConvert)
    {
        object payload = new();
        DataObject dataObject = new();
        dataObject.SetData(DataFormats.Text, storedAutoConvert, null);
        dataObject.SetData(DataFormats.UnicodeText, autoConvert: false, payload);

        dataObject.GetDataPresent(DataFormats.Text, autoConvert: false).Should().BeTrue();
        dataObject.GetData(DataFormats.Text, autoConvert: false).Should().BeSameAs(storedAutoConvert ? payload : null);
        dataObject.GetData(DataFormats.Text, autoConvert: true).Should().BeSameAs(payload);
    }

    // Exact lookups are case-sensitive, but conversion-enabled presence checks match formats ignoring case.
    // Text synonyms are also resolved ignoring case, while a custom format can only be read with its exact name.
    [WinFormsFact]
    public void DataObject_GetDataPresent_AutoConvertMatchesFormatsIgnoringCase()
    {
        object text = new();
        object custom = new();
        DataObject dataObject = new();
        dataObject.SetData(DataFormats.UnicodeText, text);
        dataObject.SetData("custom format", custom);

        dataObject.GetDataPresent("unicodetext", autoConvert: false).Should().BeFalse();
        dataObject.GetDataPresent("unicodetext", autoConvert: true).Should().BeTrue();
        dataObject.GetDataPresent("TEXT", autoConvert: true).Should().BeTrue();
        dataObject.GetData("TEXT", autoConvert: true).Should().BeSameAs(text);
        dataObject.GetData("TEXT", autoConvert: false).Should().BeNull();

        dataObject.GetDataPresent("CUSTOM FORMAT", autoConvert: false).Should().BeFalse();
        dataObject.GetDataPresent("CUSTOM FORMAT", autoConvert: true).Should().BeTrue();
        dataObject.GetData("CUSTOM FORMAT", autoConvert: true).Should().BeNull();
        dataObject.GetData("custom format", autoConvert: false).Should().BeSameAs(custom);
    }

    // The Type overload stores the payload under the supplied type's full name, not the payload's own type,
    // with conversion enabled, so a string format is also advertised through the text synonyms. The text
    // helpers disable conversion, so they don't see it.
    [WinFormsFact]
    public void DataObject_SetDataType_StoresUnderFullNameWithAutoConvert()
    {
        object payload = new();
        DataObject dataObject = new();
        dataObject.SetData(typeof(string), payload);

        dataObject.GetFormats(autoConvert: false).Should().Equal("System.String");
        dataObject.GetFormats(autoConvert: true).Should().Equal("System.String", DataFormats.Text, DataFormats.UnicodeText);
        dataObject.GetDataPresent(typeof(string)).Should().BeTrue();
        dataObject.GetData(typeof(string)).Should().BeSameAs(payload);
        dataObject.GetData(DataFormats.UnicodeText).Should().BeSameAs(payload);
        dataObject.GetData(DataFormats.UnicodeText, autoConvert: false).Should().BeNull();
        dataObject.ContainsText().Should().BeFalse();
        dataObject.GetText().Should().BeEmpty();
    }

    // The Type overload accepts a null payload and still records the format as present.
    [WinFormsFact]
    public void DataObject_SetDataType_NullPayload_RecordsFormat()
    {
        DataObject dataObject = new();
        dataObject.SetData(typeof(Uri), null);

        dataObject.GetFormats(autoConvert: false).Should().Equal(typeof(Uri).FullName);
        dataObject.GetDataPresent(typeof(Uri)).Should().BeTrue();
        dataObject.GetData(typeof(Uri)).Should().BeNull();
    }

    // A type without a full name, such as a generic type parameter, can't be used as a format. Storing with
    // it is rejected without storing anything, while looking it up simply reports no data, whether or not
    // other data is stored.
    [WinFormsFact]
    public void DataObject_TypeWithoutFullName_SetDataThrowsAndLookupsReportNoData()
    {
        Type genericParameter = typeof(List<>).GetGenericArguments()[0];
        genericParameter.FullName.Should().BeNull();
        DataObject dataObject = new();

        dataObject.GetData(genericParameter).Should().BeNull();
        dataObject.GetDataPresent(genericParameter).Should().BeFalse();

        Action action = () => dataObject.SetData(genericParameter, new object());

        action.Should().Throw<ArgumentNullException>().WithParameterName("format.FullName");
        dataObject.GetFormats(autoConvert: false).Should().BeEmpty();

        dataObject.SetData(DataFormats.Text, "value");
        dataObject.GetData(genericParameter).Should().BeNull();
        dataObject.GetDataPresent(genericParameter).Should().BeFalse();
    }

    // Storing a string without a format uses its type name with conversion enabled, exposing the text
    // synonyms just like the Type overload.
    [WinFormsFact]
    public void DataObject_SetDataObject_StringPayloadExposesTextAliases()
    {
        const string Payload = "value";
        DataObject dataObject = new();
        dataObject.SetData(Payload);

        dataObject.GetFormats(autoConvert: false).Should().Equal("System.String");
        dataObject.GetFormats(autoConvert: true).Should().Equal("System.String", DataFormats.Text, DataFormats.UnicodeText);
        dataObject.GetDataPresent(DataFormats.Text).Should().BeTrue();
        dataObject.GetData(DataFormats.Text).Should().BeSameAs(Payload);
    }

    // The format/data constructor rejects a null payload before it validates the format.
    [WinFormsTheory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("format")]
    public void DataObject_Ctor_NullData_ThrowsArgumentNullException(string? format)
    {
        Action action = () => _ = new DataObject(format!, null!);
        action.Should().Throw<ArgumentNullException>().WithParameterName("data");
    }

    // The format/data constructor rejects a null format.
    [WinFormsFact]
    public void DataObject_Ctor_NullFormat_ThrowsArgumentNullException()
    {
        Action action = () => _ = new DataObject(null!, new object());
        action.Should().Throw<ArgumentNullException>().WithParameterName("format");
    }

    // The format/data constructor rejects empty and whitespace formats.
    [WinFormsTheory]
    [InlineData("")]
    [InlineData("  ")]
    public void DataObject_Ctor_EmptyOrWhitespaceFormat_ThrowsArgumentException(string format)
    {
        Action action = () => _ = new DataObject(format, new object());
        action.Should().ThrowExactly<ArgumentException>().WithParameterName("format");
    }
}
