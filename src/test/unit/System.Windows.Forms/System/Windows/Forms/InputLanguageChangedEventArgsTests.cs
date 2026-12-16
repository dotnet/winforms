// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Globalization;

namespace System.Windows.Forms.Tests;

// NB: doesn't require thread affinity
public class InputLanguageChangedEventArgsTests
{
    // Scenario: constructing the event args from the culture of each installed keyboard layout resolves an
    // installed layout for that culture and preserves the culture and character set. No particular language is
    // assumed to be installed.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Ctor_CultureInfo_Byte(byte charSet)
    {
        foreach (InputLanguage installed in GetInstalledInputLanguages())
        {
            CultureInfo culture = installed.Culture;
            InputLanguageChangedEventArgs e = new(culture, charSet);
            Assert.Equal(InputLanguage.FromCulture(culture), e.InputLanguage);
            Assert.Equal(culture, e.InputLanguage.Culture);
            Assert.Equal(culture, e.Culture);
            Assert.Equal(charSet, e.CharSet);
        }
    }

    [Fact]
    public void Ctor_NullCultureInfo_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("culture", () => new InputLanguageChangedEventArgs((CultureInfo)null, 0));
    }

    public static IEnumerable<TheoryDataRow<CultureInfo>> Ctor_NoSuchCultureInfo_TestData()
    {
        yield return new(CultureInfo.InvariantCulture);
        yield return new(new CultureInfo("en"));
    }

    [Theory]
    [MemberData(nameof(Ctor_NoSuchCultureInfo_TestData))]
    public void Ctor_NoSuchCultureInfo_ThrowsArgumentException(CultureInfo culture)
    {
        Assert.Throws<ArgumentException>("culture", () => new InputLanguageChangedEventArgs(culture, 0));
    }

    // Scenario: constructing the event args from each installed keyboard layout keeps that exact layout and
    // reports its culture and the given character set.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Ctor_InputLanguage_Byte(byte charSet)
    {
        foreach (InputLanguage installed in GetInstalledInputLanguages())
        {
            InputLanguageChangedEventArgs e = new(installed, charSet);
            Assert.Same(installed, e.InputLanguage);
            Assert.Equal(installed.Culture, e.Culture);
            Assert.Equal(charSet, e.CharSet);
        }
    }

    [Fact]
    public void Ctor_NullInputLanguage_ThrowsNullReferenceException()
    {
        Assert.Throws<ArgumentNullException>("inputLanguage", () => new InputLanguageChangedEventArgs((InputLanguage)null, 0));
    }

    private static InputLanguageCollection GetInstalledInputLanguages()
    {
        InputLanguageCollection installed = InputLanguage.InstalledInputLanguages;
        Assert.NotEmpty(installed);
        return installed;
    }
}
