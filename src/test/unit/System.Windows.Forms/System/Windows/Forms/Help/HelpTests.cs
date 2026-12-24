// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Drawing;

namespace System.Windows.Forms.Tests;

public class HelpTests
{
    [Fact]
    public void ShowPopupTest()
    {
        Help.ShowPopup(null, "Popup", Point.Empty);
    }

    [WinFormsTheory]
    [InlineData("NoSuchHelpFile.htm")]
    [InlineData("NoSuchHelpFile")]
    [InlineData("file:///C:/NoSuchHelpFolder/NoSuchHelpFile.html")]
    public void Help_ShowHelp_MissingHtmlTarget_ThrowsArgumentException(string url)
    {
        // Help targets that are not CHM files are opened through the shell only after they resolve
        // to an existing file. Every overload rejects a missing target before anything is launched.
        AssertHelpTargetMissing(url);
        ArgumentException exception = Assert.Throws<ArgumentException>("url", () => Help.ShowHelp(null, url));
        Assert.Contains(url, exception.Message);
        Assert.Throws<ArgumentException>("url", () => Help.ShowHelp(null, url, HelpNavigator.Find));
        Assert.Throws<ArgumentException>("url", () => Help.ShowHelp(null, url, "Keyword"));
        Assert.Throws<ArgumentException>("url", () => Help.ShowHelp(null, url, (string)null));
        Assert.Throws<ArgumentException>("url", () => Help.ShowHelp(null, url, HelpNavigator.Topic, "Anchor"));
        Assert.Throws<ArgumentException>("url", () => Help.ShowHelpIndex(null, url));
    }

    [WinFormsTheory]
    [InlineData("NoSuchHelpFile.chm", "param")]
    [InlineData("NoSuchHelpFile.CHM", "param")]
    [InlineData("NoSuchHelpCollection.col", "param")]
    [InlineData("file:///C:/NoSuchHelpFolder/NoSuchHelpFile.chm", "param")]
    [InlineData("NoSuchHelpFile.htm", "url")]
    public void Help_ShowHelp_IntegerParameter_ThrowsForHelpFileType(string url, string expectedParamName)
    {
        // CHM and help collection files go to the HTML Help engine, which rejects a boxed integer
        // topic before calling the engine. Other targets go to the shell, which rejects the missing file.
        AssertHelpTargetMissing(url);
        Assert.Throws<ArgumentException>(expectedParamName, () => Help.ShowHelp(null, url, HelpNavigator.TopicId, 1));
    }

    private static void AssertHelpTargetMissing(string url)
    {
        // Help opens targets that exist, so fail before calling it if a supposedly missing target is present.
        string path = Uri.TryCreate(url, UriKind.Absolute, out Uri uri) && uri.IsFile
            ? uri.LocalPath
            : Path.Combine(AppContext.BaseDirectory, url);
        Assert.False(File.Exists(path), $"Help target unexpectedly exists: {path}");
    }
}
