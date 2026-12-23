// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Drawing.Text;

namespace System.Drawing.Tests;

public partial class StringFormatTests
{
    private const int RandomLanguageCode = 10;
    private const int EnglishLanguageCode = 2057;

    [Fact]
    public void Ctor_Default()
    {
        using StringFormat format = new();
        Assert.Equal(StringAlignment.Near, format.Alignment);
        Assert.Equal(0, format.DigitSubstitutionLanguage);
        Assert.Equal(StringDigitSubstitute.User, format.DigitSubstitutionMethod);
        Assert.Equal((StringFormatFlags)0, format.FormatFlags);
        Assert.Equal(HotkeyPrefix.None, format.HotkeyPrefix);
        Assert.Equal(StringAlignment.Near, format.LineAlignment);
        Assert.Equal(StringTrimming.Character, format.Trimming);
    }

    [Theory]
    [InlineData(StringFormatFlags.DirectionRightToLeft | StringFormatFlags.DirectionVertical)]
    [InlineData((StringFormatFlags)(-1))]
    public void Ctor_Options(StringFormatFlags options)
    {
        using StringFormat format = new(options);
        Assert.Equal(StringAlignment.Near, format.Alignment);
        Assert.Equal(0, format.DigitSubstitutionLanguage);
        Assert.Equal(StringDigitSubstitute.User, format.DigitSubstitutionMethod);
        Assert.Equal(options, format.FormatFlags);
        Assert.Equal(HotkeyPrefix.None, format.HotkeyPrefix);
        Assert.Equal(StringAlignment.Near, format.LineAlignment);
        Assert.Equal(StringTrimming.Character, format.Trimming);
    }

    [Theory]
    [InlineData(StringFormatFlags.DirectionRightToLeft | StringFormatFlags.DirectionVertical, RandomLanguageCode)]
    [InlineData(StringFormatFlags.NoClip, EnglishLanguageCode)]
    [InlineData((StringFormatFlags)(-1), -1)]
    public void Ctor_Options_Language(StringFormatFlags options, int language)
    {
        using StringFormat format = new(options, language);
        Assert.Equal(StringAlignment.Near, format.Alignment);
        Assert.Equal(0, format.DigitSubstitutionLanguage);
        Assert.Equal(StringDigitSubstitute.User, format.DigitSubstitutionMethod);
        Assert.Equal(options, format.FormatFlags);
        Assert.Equal(HotkeyPrefix.None, format.HotkeyPrefix);
        Assert.Equal(StringAlignment.Near, format.LineAlignment);
        Assert.Equal(StringTrimming.Character, format.Trimming);
    }

    [Fact]
    public void Ctor_Format()
    {
        // A copy preserves configured state and remains usable after the original is disposed.
        using StringFormat original = new(StringFormatFlags.NoClip, EnglishLanguageCode) { Alignment = StringAlignment.Far };
        using StringFormat format = new(original);
        Assert.Equal(StringAlignment.Far, format.Alignment);
        Assert.Equal(0, format.DigitSubstitutionLanguage);
        Assert.Equal(StringDigitSubstitute.User, format.DigitSubstitutionMethod);
        Assert.Equal(StringFormatFlags.NoClip, format.FormatFlags);
        Assert.Equal(HotkeyPrefix.None, format.HotkeyPrefix);
        Assert.Equal(StringAlignment.Near, format.LineAlignment);
        Assert.Equal(StringTrimming.Character, format.Trimming);

        original.FormatFlags = StringFormatFlags.NoFontFallback;
        Assert.Equal(StringFormatFlags.NoClip, format.FormatFlags);

        format.Alignment = StringAlignment.Center;
        Assert.Equal(StringAlignment.Far, original.Alignment);

        original.Dispose();
        Assert.Equal(StringAlignment.Center, format.Alignment);
    }

    [Fact]
    public void Ctor_NullFormat_ThrowsArgumentNullException()
    {
        AssertExtensions.Throws<ArgumentNullException>("format", () => new StringFormat(null));
    }

    [Fact]
    public void Ctor_DisposedFormat_ThrowsArgumentException()
    {
        StringFormat format = new();
        format.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => new StringFormat(format));
    }

    [Fact]
    public void Dispose_MultipleTimes_Success()
    {
        StringFormat format = new();
        format.Dispose();
        format.Dispose();
    }

    [Fact]
    public void Clone_Valid_Success()
    {
        // A clone preserves configured state and can be changed and disposed without affecting the original.
        using StringFormat original = new(StringFormatFlags.NoClip, EnglishLanguageCode) { Alignment = StringAlignment.Far };
        using StringFormat format = Assert.IsType<StringFormat>(original.Clone());
        Assert.Equal(StringAlignment.Far, format.Alignment);
        Assert.Equal(0, format.DigitSubstitutionLanguage);
        Assert.Equal(StringDigitSubstitute.User, format.DigitSubstitutionMethod);
        Assert.Equal(StringFormatFlags.NoClip, format.FormatFlags);
        Assert.Equal(HotkeyPrefix.None, format.HotkeyPrefix);
        Assert.Equal(StringAlignment.Near, format.LineAlignment);
        Assert.Equal(StringTrimming.Character, format.Trimming);

        original.FormatFlags = StringFormatFlags.NoFontFallback;
        Assert.Equal(StringFormatFlags.NoClip, format.FormatFlags);

        format.Alignment = StringAlignment.Center;
        Assert.Equal(StringAlignment.Far, original.Alignment);

        format.Dispose();
        Assert.Equal(StringFormatFlags.NoFontFallback, original.FormatFlags);
    }

    [Fact]
    public void Clone_Disposed_ThrowsArgumentException()
    {
        StringFormat format = new();
        format.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, format.Clone);
    }

    [Theory]
    [InlineData(0, StringDigitSubstitute.None, 0)]
    [InlineData(0x10000 + EnglishLanguageCode, StringDigitSubstitute.National, EnglishLanguageCode)]
    [InlineData(EnglishLanguageCode, StringDigitSubstitute.Traditional, EnglishLanguageCode)]
    [InlineData(int.MaxValue, StringDigitSubstitute.Traditional + 1, 65535)]
    [InlineData(-1, StringDigitSubstitute.User - 1, 65535)]
    public void SetDigitSubstitution_Invoke_SetsProperties(int language, StringDigitSubstitute substitute, int expectedLanguage)
    {
        // Named and adjacent undefined modes round-trip with the stored 16-bit language.
        using StringFormat format = new();
        format.SetDigitSubstitution(language, substitute);
        Assert.Equal(expectedLanguage, format.DigitSubstitutionLanguage);
        Assert.Equal(substitute, format.DigitSubstitutionMethod);
    }

    [Fact]
    public void SetDigitSubstitution_User_ReplacesPreviousValues()
    {
        // Setting User replaces a previously stored non-default mode and language.
        using StringFormat format = new();
        format.SetDigitSubstitution(EnglishLanguageCode, StringDigitSubstitute.Traditional);
        format.SetDigitSubstitution(0, StringDigitSubstitute.User);

        Assert.Equal(0, format.DigitSubstitutionLanguage);
        Assert.Equal(StringDigitSubstitute.User, format.DigitSubstitutionMethod);
    }

    [Fact]
    public void SetDigitSubstitution_Disposed_ThrowsArgumentException()
    {
        StringFormat format = new();
        format.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => format.SetDigitSubstitution(0, StringDigitSubstitute.None));
    }

    [Theory]
    [InlineData(0, new float[0])]
    [InlineData(10, new float[] { 1, 2.3f, 4, float.PositiveInfinity, float.NaN })]
    public void SetTabStops_GetTabStops_ReturnsExpected(float firstTabOffset, float[] tabStops)
    {
        using StringFormat format = new();
        format.SetTabStops(firstTabOffset, tabStops);

        Assert.Equal(tabStops, format.GetTabStops(out float actualFirstTabOffset));
        Assert.Equal(firstTabOffset, actualFirstTabOffset);
    }

    [Fact]
    public void SetTabStops_NullTabStops_ThrowsArgumentNullException()
    {
        using StringFormat format = new();
        Assert.Throws<ArgumentNullException>(() => format.SetTabStops(0, null));
    }

    [Fact]
    public void SetTabStops_NegativeFirstTabOffset_ThrowsArgumentException()
    {
        using StringFormat format = new();
        AssertExtensions.Throws<ArgumentException>(null, () => format.SetTabStops(-1, []));
    }

    [Fact]
    public void SetTabStops_NegativeInfinityInTabStops_ThrowsNotImplementedException()
    {
        using StringFormat format = new();
        Assert.Throws<NotImplementedException>(() => format.SetTabStops(0, [float.NegativeInfinity]));
    }

    [Fact]
    public void SetTabStops_Disposed_ThrowsArgumentException()
    {
        StringFormat format = new();
        format.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => format.SetTabStops(0, []));
    }

    [Fact]
    public void GetTabStops_Disposed_ThrowsArgumentException()
    {
        StringFormat format = new();
        format.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => format.GetTabStops(out float firstTabOffset));
    }

    public static IEnumerable<TheoryDataRow<CharacterRange[]>> SetMeasurableCharacterRanges_TestData()
    {
        yield return new(Array.Empty<CharacterRange>());
        yield return new(new CharacterRange[] { new(1, 2) });
        yield return new(new CharacterRange[] { new(-1, -1) });
        yield return new(new CharacterRange[32]);
    }

    [Theory]
    [MemberData(nameof(SetMeasurableCharacterRanges_TestData))]
    public void SetMeasurableCharacterRanges_Valid_Success(CharacterRange[] ranges)
    {
        using StringFormat format = new();
        format.SetMeasurableCharacterRanges(ranges);
    }

    [Fact]
    public void SetMeasurableCharacterRanges_NullRanges_ThrowsArgumentNullException()
    {
        using StringFormat format = new();
        Assert.Throws<ArgumentNullException>(() => format.SetMeasurableCharacterRanges(null));
    }

    [Fact]
    public void SetMeasurableCharacterRanges_RangesTooLarge_ThrowsOverflowException()
    {
        using StringFormat format = new();
        Assert.Throws<OverflowException>(() => format.SetMeasurableCharacterRanges(new CharacterRange[33]));
    }

    [Fact]
    public void SetMeasurableCharacterRanges_Disposed_ThrowsArgumentException()
    {
        StringFormat format = new();
        format.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => format.SetMeasurableCharacterRanges([]));
    }

    [Theory]
    [InlineData(StringAlignment.Center)]
    [InlineData(StringAlignment.Far)]
    [InlineData(StringAlignment.Near)]
    public void Alignment_SetValid_GetReturnsExpected(StringAlignment alignment)
    {
        using StringFormat format = new() { Alignment = alignment };
        Assert.Equal(alignment, format.Alignment);
    }

    [Theory]
    [InlineData(StringAlignment.Near - 1)]
    [InlineData(StringAlignment.Far + 1)]
    [InlineData((StringAlignment)int.MinValue)]
    [InlineData((StringAlignment)int.MaxValue)]
    public void Alignment_SetInvalid_ThrowsInvalidEnumArgumentException(StringAlignment alignment)
    {
        // An undefined alignment is rejected for the value parameter and the previous alignment is kept.
        using StringFormat format = new() { Alignment = StringAlignment.Center };
        AssertExtensions.Throws<InvalidEnumArgumentException>("value", () => format.Alignment = alignment);
        Assert.Equal(StringAlignment.Center, format.Alignment);
    }

    [Fact]
    public void Alignment_GetSetWhenDisposed_ThrowsArgumentException()
    {
        StringFormat format = new();
        format.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => format.Alignment);
        AssertExtensions.Throws<ArgumentException>(null, () => format.Alignment = StringAlignment.Center);
    }

    [Fact]
    public void DigitSubstitutionMethod_GetSetWhenDisposed_ThrowsArgumentException()
    {
        StringFormat format = new();
        format.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => format.DigitSubstitutionMethod);
    }

    [Fact]
    public void DigitSubstitutionLanguage_GetSetWhenDisposed_ThrowsArgumentException()
    {
        StringFormat format = new();
        format.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => format.DigitSubstitutionLanguage);
    }

    [Theory]
    [InlineData(StringFormatFlags.DirectionRightToLeft)]
    [InlineData((StringFormatFlags)int.MinValue)]
    [InlineData((StringFormatFlags)int.MaxValue)]
    public void FormatFlags_Set_GetReturnsExpected(StringFormatFlags formatFlags)
    {
        using StringFormat format = new() { FormatFlags = formatFlags };
        Assert.Equal(formatFlags, format.FormatFlags);
    }

    [Theory]
    [InlineData(StringFormatFlags.DirectionVertical)]
    [InlineData(StringFormatFlags.FitBlackBox)]
    [InlineData(StringFormatFlags.DisplayFormatControl)]
    [InlineData(StringFormatFlags.NoFontFallback)]
    [InlineData(StringFormatFlags.MeasureTrailingSpaces)]
    [InlineData(StringFormatFlags.NoWrap)]
    [InlineData(StringFormatFlags.LineLimit)]
    [InlineData(StringFormatFlags.NoClip)]
    [InlineData(StringFormatFlags.DirectionRightToLeft | StringFormatFlags.DirectionVertical | StringFormatFlags.FitBlackBox
        | StringFormatFlags.DisplayFormatControl | StringFormatFlags.NoFontFallback | StringFormatFlags.MeasureTrailingSpaces
        | StringFormatFlags.NoWrap | StringFormatFlags.LineLimit | StringFormatFlags.NoClip)]
    public void FormatFlags_SetReplacesPreviousFlags_GetReturnsExpected(StringFormatFlags formatFlags)
    {
        // Each defined flag, and all of them together, round-trip. Setting the flags replaces the previous
        // flags rather than adding to them, and setting zero clears every flag.
        using StringFormat format = new(StringFormatFlags.DirectionRightToLeft);
        format.FormatFlags = formatFlags;
        Assert.Equal(formatFlags, format.FormatFlags);

        format.FormatFlags = 0;
        Assert.Equal((StringFormatFlags)0, format.FormatFlags);
    }

    [Fact]
    public void FormatFlags_GetSetWhenDisposed_ThrowsArgumentException()
    {
        StringFormat format = new();
        format.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => format.FormatFlags);
        AssertExtensions.Throws<ArgumentException>(null, () => format.FormatFlags = StringFormatFlags.NoClip);
    }

    [Theory]
    [InlineData(StringAlignment.Center)]
    [InlineData(StringAlignment.Far)]
    [InlineData(StringAlignment.Near)]
    public void LineAlignment_SetValid_GetReturnsExpected(StringAlignment alignment)
    {
        using StringFormat format = new() { LineAlignment = alignment };
        Assert.Equal(alignment, format.LineAlignment);
    }

    [Theory]
    [InlineData(StringAlignment.Near - 1)]
    [InlineData(StringAlignment.Far + 1)]
    [InlineData((StringAlignment)int.MinValue)]
    [InlineData((StringAlignment)int.MaxValue)]
    public void LineAlignment_SetInvalid_ThrowsInvalidEnumArgumentException(StringAlignment alignment)
    {
        // An undefined line alignment is rejected for the value parameter and the previous line alignment is kept.
        using StringFormat format = new() { LineAlignment = StringAlignment.Far };
        AssertExtensions.Throws<InvalidEnumArgumentException>("value", () => format.LineAlignment = alignment);
        Assert.Equal(StringAlignment.Far, format.LineAlignment);
    }

    [Fact]
    public void LineAlignment_GetSetWhenDisposed_ThrowsArgumentException()
    {
        StringFormat format = new();
        format.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => format.LineAlignment);
        AssertExtensions.Throws<ArgumentException>(null, () => format.LineAlignment = StringAlignment.Center);
    }

    [Theory]
    [InlineData(HotkeyPrefix.Hide)]
    [InlineData(HotkeyPrefix.None)]
    [InlineData(HotkeyPrefix.Show)]
    public void HotKeyPrefix_SetValid_GetReturnsExpected(HotkeyPrefix prefix)
    {
        using StringFormat format = new() { HotkeyPrefix = prefix };
        Assert.Equal(prefix, format.HotkeyPrefix);
    }

    [Theory]
    [InlineData(HotkeyPrefix.None - 1)]
    [InlineData(HotkeyPrefix.Hide + 1)]
    [InlineData((HotkeyPrefix)int.MinValue)]
    [InlineData((HotkeyPrefix)int.MaxValue)]
    public void HotKeyPrefix_SetInvalid_ThrowsInvalidEnumArgumentException(HotkeyPrefix prefix)
    {
        // An undefined hotkey prefix mode is rejected for the value parameter and the previous mode is kept.
        using StringFormat format = new() { HotkeyPrefix = HotkeyPrefix.Show };
        AssertExtensions.Throws<InvalidEnumArgumentException>("value", () => format.HotkeyPrefix = prefix);
        Assert.Equal(HotkeyPrefix.Show, format.HotkeyPrefix);
    }

    [Fact]
    public void HotkeyPrefix_GetSetWhenDisposed_ThrowsArgumentException()
    {
        StringFormat format = new();
        format.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => format.HotkeyPrefix);
        AssertExtensions.Throws<ArgumentException>(null, () => format.HotkeyPrefix = HotkeyPrefix.Hide);
    }

    [Theory]
    [InlineData(StringTrimming.Word)]
    [InlineData(StringTrimming.None)]
    [InlineData(StringTrimming.Character)]
    [InlineData(StringTrimming.EllipsisCharacter)]
    [InlineData(StringTrimming.EllipsisWord)]
    [InlineData(StringTrimming.EllipsisPath)]
    public void Trimming_SetValid_GetReturnsExpected(StringTrimming trimming)
    {
        // Every defined trimming mode is stored and returned unchanged.
        using StringFormat format = new() { Trimming = trimming };
        Assert.Equal(trimming, format.Trimming);
    }

    [Theory]
    [InlineData(StringTrimming.None - 1)]
    [InlineData(StringTrimming.EllipsisPath + 1)]
    [InlineData((StringTrimming)int.MinValue)]
    [InlineData((StringTrimming)int.MaxValue)]
    public void Trimming_SetInvalid_ThrowsInvalidEnumArgumentException(StringTrimming trimming)
    {
        // An undefined trimming mode is rejected for the value parameter and the previous mode is kept.
        using StringFormat format = new() { Trimming = StringTrimming.EllipsisWord };
        AssertExtensions.Throws<InvalidEnumArgumentException>("value", () => format.Trimming = trimming);
        Assert.Equal(StringTrimming.EllipsisWord, format.Trimming);
    }

    [Fact]
    public void LayoutProperties_SetIndividually_ChangeOnlyThatSetting()
    {
        // Flags, alignments, hotkey prefix and trimming are separate settings: setting each one, one at a time
        // and always to a value that differs from the other alignment, changes only that setting.
        const StringFormatFlags Flags = StringFormatFlags.DirectionRightToLeft | StringFormatFlags.NoWrap
            | StringFormatFlags.NoClip | StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoFontFallback;
        using StringFormat format = new();
        AssertLayout(0, StringAlignment.Near, StringAlignment.Near, HotkeyPrefix.None, StringTrimming.Character);

        format.FormatFlags = Flags;
        AssertLayout(Flags, StringAlignment.Near, StringAlignment.Near, HotkeyPrefix.None, StringTrimming.Character);

        format.Alignment = StringAlignment.Far;
        AssertLayout(Flags, StringAlignment.Far, StringAlignment.Near, HotkeyPrefix.None, StringTrimming.Character);

        format.LineAlignment = StringAlignment.Center;
        AssertLayout(Flags, StringAlignment.Far, StringAlignment.Center, HotkeyPrefix.None, StringTrimming.Character);

        format.HotkeyPrefix = HotkeyPrefix.Show;
        AssertLayout(Flags, StringAlignment.Far, StringAlignment.Center, HotkeyPrefix.Show, StringTrimming.Character);

        format.Trimming = StringTrimming.EllipsisPath;
        AssertLayout(Flags, StringAlignment.Far, StringAlignment.Center, HotkeyPrefix.Show, StringTrimming.EllipsisPath);

        format.FormatFlags = StringFormatFlags.DirectionVertical;
        AssertLayout(StringFormatFlags.DirectionVertical, StringAlignment.Far, StringAlignment.Center, HotkeyPrefix.Show, StringTrimming.EllipsisPath);

        format.Alignment = StringAlignment.Near;
        AssertLayout(StringFormatFlags.DirectionVertical, StringAlignment.Near, StringAlignment.Center, HotkeyPrefix.Show, StringTrimming.EllipsisPath);

        format.LineAlignment = StringAlignment.Far;
        AssertLayout(StringFormatFlags.DirectionVertical, StringAlignment.Near, StringAlignment.Far, HotkeyPrefix.Show, StringTrimming.EllipsisPath);

        format.HotkeyPrefix = HotkeyPrefix.Hide;
        AssertLayout(StringFormatFlags.DirectionVertical, StringAlignment.Near, StringAlignment.Far, HotkeyPrefix.Hide, StringTrimming.EllipsisPath);

        format.Trimming = StringTrimming.None;
        AssertLayout(StringFormatFlags.DirectionVertical, StringAlignment.Near, StringAlignment.Far, HotkeyPrefix.Hide, StringTrimming.None);

        void AssertLayout(StringFormatFlags flags, StringAlignment alignment, StringAlignment lineAlignment, HotkeyPrefix prefix, StringTrimming trimming)
        {
            Assert.Equal(flags, format.FormatFlags);
            Assert.Equal(alignment, format.Alignment);
            Assert.Equal(lineAlignment, format.LineAlignment);
            Assert.Equal(prefix, format.HotkeyPrefix);
            Assert.Equal(trimming, format.Trimming);
        }
    }

    [Fact]
    public void Trimming_GetSetWhenDisposed_ThrowsArgumentException()
    {
        StringFormat format = new();
        format.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => format.Trimming);
        AssertExtensions.Throws<ArgumentException>(null, () => format.Trimming = StringTrimming.Word);
    }

    [Fact]
    public void GenericDefault_Get_ReturnsExpected()
    {
        // Change only a clone of the shared default preset, then dispose and reacquire the preset wrapper.
        using StringFormat preset = StringFormat.GenericDefault;
        Assert.Equal((StringFormatFlags)0, preset.FormatFlags);

        using StringFormat modified = Assert.IsType<StringFormat>(preset.Clone());
        modified.FormatFlags = StringFormatFlags.NoWrap;
        Assert.Equal(StringFormatFlags.NoWrap, modified.FormatFlags);
        Assert.Equal((StringFormatFlags)0, preset.FormatFlags);

        preset.Dispose();
        AssertExtensions.Throws<ArgumentException>(null, () => preset.FormatFlags);

        using StringFormat format = StringFormat.GenericDefault;
        Assert.NotSame(preset, format);
        Assert.Equal(StringAlignment.Near, format.Alignment);
        Assert.Equal(0, format.DigitSubstitutionLanguage);
        Assert.Equal(StringDigitSubstitute.User, format.DigitSubstitutionMethod);
        Assert.Equal((StringFormatFlags)0, format.FormatFlags);
        Assert.Empty(format.GetTabStops(out _));
        Assert.Equal(HotkeyPrefix.None, format.HotkeyPrefix);
        Assert.Equal(StringAlignment.Near, format.LineAlignment);
        Assert.Equal(StringTrimming.Character, format.Trimming);
    }

    [Fact]
    public void GenericTypographic_Get_ReturnsExpected()
    {
        // Change only a clone of the shared typographic preset, then dispose and reacquire the preset wrapper.
        const StringFormatFlags ExpectedFlags = StringFormatFlags.FitBlackBox | StringFormatFlags.LineLimit | StringFormatFlags.NoClip;
        using StringFormat preset = StringFormat.GenericTypographic;
        Assert.Equal(ExpectedFlags, preset.FormatFlags);

        using StringFormat modified = Assert.IsType<StringFormat>(preset.Clone());
        modified.FormatFlags = StringFormatFlags.NoWrap;
        Assert.Equal(StringFormatFlags.NoWrap, modified.FormatFlags);
        Assert.Equal(ExpectedFlags, preset.FormatFlags);

        preset.Dispose();
        AssertExtensions.Throws<ArgumentException>(null, () => preset.FormatFlags);

        using StringFormat format = StringFormat.GenericTypographic;
        Assert.NotSame(preset, format);
        Assert.Equal(StringAlignment.Near, format.Alignment);
        Assert.Equal(0, format.DigitSubstitutionLanguage);
        Assert.Equal(StringDigitSubstitute.User, format.DigitSubstitutionMethod);
        Assert.Equal(ExpectedFlags, format.FormatFlags);
        Assert.Empty(format.GetTabStops(out _));
        Assert.Equal(HotkeyPrefix.None, format.HotkeyPrefix);
        Assert.Equal(StringAlignment.Near, format.LineAlignment);
        Assert.Equal(StringTrimming.None, format.Trimming);
    }

    [Fact]
    public void ToString_Flags_ReturnsExpected()
    {
        using StringFormat format = new(StringFormatFlags.DirectionVertical);
        Assert.Equal("[StringFormat, FormatFlags=DirectionVertical]", format.ToString());
    }

    [Fact]
    public void ToString_Disposed_ThrowsArgumentException()
    {
        StringFormat format = new(StringFormatFlags.DirectionVertical);
        format.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, format.ToString);
    }
}
