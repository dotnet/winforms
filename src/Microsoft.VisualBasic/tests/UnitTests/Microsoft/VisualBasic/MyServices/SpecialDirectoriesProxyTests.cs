// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.VisualBasic.Devices;

namespace Microsoft.VisualBasic.MyServices.Tests;

public class SpecialDirectoriesProxyTests
{
    [Fact]
    public void Properties()
    {
        SpecialDirectoriesProxy specialDirectories = new ServerComputer().FileSystem.SpecialDirectories;
        VerifySpecialDirectory(() => FileIO.SpecialDirectories.AllUsersApplicationData, () => specialDirectories.AllUsersApplicationData);
        VerifySpecialDirectory(() => FileIO.SpecialDirectories.CurrentUserApplicationData, () => specialDirectories.CurrentUserApplicationData);
        VerifySpecialDirectory(() => FileIO.SpecialDirectories.Desktop, () => specialDirectories.Desktop);
        VerifySpecialDirectory(() => FileIO.SpecialDirectories.MyDocuments, () => specialDirectories.MyDocuments);
        VerifySpecialDirectory(() => FileIO.SpecialDirectories.MyMusic, () => specialDirectories.MyMusic);
        VerifySpecialDirectory(() => FileIO.SpecialDirectories.MyPictures, () => specialDirectories.MyPictures);
        VerifySpecialDirectory(() => FileIO.SpecialDirectories.Programs, () => specialDirectories.Programs);
        VerifySpecialDirectory(() => FileIO.SpecialDirectories.ProgramFiles, () => specialDirectories.ProgramFiles);
        VerifySpecialDirectory(() => FileIO.SpecialDirectories.Temp, () => specialDirectories.Temp);
    }

    private static void VerifySpecialDirectory(Func<string> getExpected, Func<string> getActual)
    {
        string expected;
        try
        {
            expected = getExpected();
        }
        catch (Exception)
        {
            return;
        }

        string actual = getActual();
        Assert.Equal(expected, actual);
    }

    // Each of these proxy properties forwards to the matching FileIO.SpecialDirectories property. When
    // the host provides the folder, the proxy returns the same normalized, fully qualified path with no
    // trailing separator, except that a root such as C:\ keeps its separator. When the runtime reports
    // the folder as unavailable, which it does only by throwing DirectoryNotFoundException, the proxy
    // must surface that same exception type and message.
    // Temp is documented to always return a value, so it may not take the unavailable path. Any other
    // exception is unexpected and fails the test instead of being ignored.
    [Theory]
    [InlineData(nameof(SpecialDirectoriesProxy.Desktop), true)]
    [InlineData(nameof(SpecialDirectoriesProxy.MyDocuments), true)]
    [InlineData(nameof(SpecialDirectoriesProxy.MyMusic), true)]
    [InlineData(nameof(SpecialDirectoriesProxy.MyPictures), true)]
    [InlineData(nameof(SpecialDirectoriesProxy.Programs), true)]
    [InlineData(nameof(SpecialDirectoriesProxy.ProgramFiles), true)]
    [InlineData(nameof(SpecialDirectoriesProxy.Temp), false)]
    public void FolderProperties_MatchSpecialDirectories(string propertyName, bool mayBeUnavailable)
    {
        SpecialDirectoriesProxy specialDirectories = new ServerComputer().FileSystem.SpecialDirectories;
        (Func<string> GetExpected, Func<string> GetActual) getters = propertyName switch
        {
            nameof(SpecialDirectoriesProxy.Desktop) => (() => FileIO.SpecialDirectories.Desktop, () => specialDirectories.Desktop),
            nameof(SpecialDirectoriesProxy.MyDocuments) => (() => FileIO.SpecialDirectories.MyDocuments, () => specialDirectories.MyDocuments),
            nameof(SpecialDirectoriesProxy.MyMusic) => (() => FileIO.SpecialDirectories.MyMusic, () => specialDirectories.MyMusic),
            nameof(SpecialDirectoriesProxy.MyPictures) => (() => FileIO.SpecialDirectories.MyPictures, () => specialDirectories.MyPictures),
            nameof(SpecialDirectoriesProxy.Programs) => (() => FileIO.SpecialDirectories.Programs, () => specialDirectories.Programs),
            nameof(SpecialDirectoriesProxy.ProgramFiles) => (() => FileIO.SpecialDirectories.ProgramFiles, () => specialDirectories.ProgramFiles),
            nameof(SpecialDirectoriesProxy.Temp) => (() => FileIO.SpecialDirectories.Temp, () => specialDirectories.Temp),
            _ => throw new ArgumentOutOfRangeException(nameof(propertyName), propertyName, null)
        };

        string expected;
        try
        {
            expected = getters.GetExpected();
        }
        catch (DirectoryNotFoundException expectedException) when (mayBeUnavailable)
        {
            DirectoryNotFoundException actualException = Assert.Throws<DirectoryNotFoundException>(getters.GetActual);
            Assert.Equal(expectedException.Message, actualException.Message);
            return;
        }

        string actual = getters.GetActual();
        Assert.Equal(expected, actual);
        Assert.True(Path.IsPathFullyQualified(actual), $"'{actual}' is not fully qualified.");
        Assert.Equal(Path.TrimEndingDirectorySeparator(actual), actual);
    }
}
