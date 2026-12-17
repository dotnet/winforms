// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Globalization;

namespace System.Windows.Forms.Tests;

// NB: doesn't require thread affinity
public class InputLanguageChangingEventArgsTests
{
    // Scenario: constructing the event args from the culture of each installed keyboard layout resolves an
    // installed layout for that culture, preserves the culture and system character set flag, and starts
    // uncanceled. No particular language is assumed to be installed.
    [Theory]
    [BoolData]
    public void Ctor_CultureInfo_Bool(bool sysCharSet)
    {
        foreach (InputLanguage installed in GetInstalledInputLanguages())
        {
            CultureInfo culture = installed.Culture;
            InputLanguageChangingEventArgs e = new(culture, sysCharSet);
            Assert.Equal(InputLanguage.FromCulture(culture), e.InputLanguage);
            Assert.Equal(culture, e.InputLanguage.Culture);
            Assert.Equal(culture, e.Culture);
            Assert.Equal(sysCharSet, e.SysCharSet);
            Assert.False(e.Cancel);
        }
    }

    [Fact]
    public void Ctor_NullCultureInfo_ThrowsNullReferenceException()
    {
        Assert.Throws<ArgumentNullException>("culture", () => new InputLanguageChangingEventArgs((CultureInfo)null, true));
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
        Assert.Throws<ArgumentException>("culture", () => new InputLanguageChangingEventArgs(culture, true));
    }

    // Scenario: constructing the event args from each installed keyboard layout keeps that exact layout,
    // reports its culture and the given system character set flag, and starts uncanceled.
    [Theory]
    [BoolData]
    public void Ctor_InputLanguage_Bool(bool sysCharSet)
    {
        foreach (InputLanguage installed in GetInstalledInputLanguages())
        {
            InputLanguageChangingEventArgs e = new(installed, sysCharSet);
            Assert.Same(installed, e.InputLanguage);
            Assert.Equal(installed.Culture, e.Culture);
            Assert.Equal(sysCharSet, e.SysCharSet);
            Assert.False(e.Cancel);
        }
    }

    [Fact]
    public void Ctor_NullInputLanguage_ThrowsNullReferenceException()
    {
        Assert.Throws<ArgumentNullException>("inputLanguage", () => new InputLanguageChangingEventArgs((InputLanguage)null, true));
    }

    private static InputLanguageCollection GetInstalledInputLanguages()
    {
        InputLanguageCollection installed = InputLanguage.InstalledInputLanguages;
        Assert.NotEmpty(installed);
        return installed;
    }
}
