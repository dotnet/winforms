// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

public class FileDialogCustomPlaceTests
{
    public static TheoryData<string?> GetStringWithNullTheoryData()
    {
        var data = new TheoryData<string?>
        {
            (string?)null,
            string.Empty,
            "reasonable"
        };
        return data;
    }

    [Theory]
    [MemberData(nameof(GetStringWithNullTheoryData))]
    public void FileDialogCustomPlace_Ctor_String(string? path)
    {
        FileDialogCustomPlace place = new(path);
        Assert.Equal(Guid.Empty, place.KnownFolderGuid);
        Assert.Same(path ?? string.Empty, place.Path);
    }

    public static TheoryData<Guid> GetGuidTheoryData()
    {
        TheoryData<Guid> data = new()
        {
            Guid.Empty,
            Guid.NewGuid()
        };
        return data;
    }

    [Theory]
    [MemberData(nameof(GetGuidTheoryData))]
    public void FileDialogCustomPlace_Ctor_Guid(Guid knownFolderGuid)
    {
        FileDialogCustomPlace place = new(knownFolderGuid);
        Assert.Equal(knownFolderGuid, place.KnownFolderGuid);
        Assert.Empty(place.Path);
    }

    [Theory]
    [MemberData(nameof(GetGuidTheoryData))]
    public void FileDialogCustomPlace_KnownFolderGuid_Set_GetReturnsExpected(Guid value)
    {
        FileDialogCustomPlace place = new("path")
        {
            KnownFolderGuid = value
        };
        Assert.Equal(value, place.KnownFolderGuid);
        Assert.Empty(place.Path);

        // Set same.
        place.KnownFolderGuid = value;
        Assert.Equal(value, place.KnownFolderGuid);
        Assert.Empty(place.Path);
    }

    [Theory]
    [MemberData(nameof(GetStringWithNullTheoryData))]
    public void FileDialogCustomPlace_Path_Set_GetReturnsExpected(string? value)
    {
        FileDialogCustomPlace place = new(Guid.NewGuid())
        {
            Path = value
        };
        Assert.Same(value ?? string.Empty, place.Path);
        Assert.Equal(Guid.Empty, place.KnownFolderGuid);

        // Set same.
        place.Path = value;
        Assert.Same(value ?? string.Empty, place.Path);
        Assert.Equal(Guid.Empty, place.KnownFolderGuid);
    }

    public static IEnumerable<TheoryDataRow<FileDialogCustomPlace, string>> ToString_TestData()
    {
        yield return new(new FileDialogCustomPlace("path"), "System.Windows.Forms.FileDialogCustomPlace Path: path KnownFolderGuid: 00000000-0000-0000-0000-000000000000");
        yield return new(new FileDialogCustomPlace(new Guid(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11)), "System.Windows.Forms.FileDialogCustomPlace Path:  KnownFolderGuid: 00000001-0002-0003-0405-060708090a0b");
    }

    [Theory]
    [MemberData(nameof(ToString_TestData))]
    public void FileDialogCustomPlace_ToString_Invoke_ReturnsExpected(FileDialogCustomPlace place, string expected)
    {
        Assert.Equal(expected, place.ToString());
    }

    private const string FirstGuidText = "0ac0837c-bbf8-452a-850d-79d08e667ca7";
    private const string SecondGuidText = "fdd39ad0-238f-46af-adb4-6c85480369c7";
    private const string EmptyGuidText = "00000000-0000-0000-0000-000000000000";

    private static void AssertPlaceState(FileDialogCustomPlace place, string expectedPath, string expectedGuidText)
    {
        Assert.Same(expectedPath, place.Path);
        Assert.Equal(Guid.Parse(expectedGuidText), place.KnownFolderGuid);
        Assert.Equal($"System.Windows.Forms.FileDialogCustomPlace Path: {expectedPath} KnownFolderGuid: {expectedGuidText}", place.ToString());
    }

    [Fact]
    public void FileDialogCustomPlace_AlternatingAssignments_KeepOnlyLatestRepresentation()
    {
        // A single custom place is switched back and forth between a path and a known folder,
        // passing through null, empty and Guid.Empty values. After every step only the most
        // recently assigned representation may be visible, including in the diagnostic string.
        string firstPath = "first";
        string secondPath = "second";
        Guid firstGuid = Guid.Parse(FirstGuidText);
        Guid secondGuid = Guid.Parse(SecondGuidText);

        FileDialogCustomPlace place = new(firstPath);
        AssertPlaceState(place, firstPath, EmptyGuidText);

        place.KnownFolderGuid = firstGuid;
        AssertPlaceState(place, string.Empty, FirstGuidText);

        place.Path = null;
        AssertPlaceState(place, string.Empty, EmptyGuidText);

        place.KnownFolderGuid = secondGuid;
        AssertPlaceState(place, string.Empty, SecondGuidText);

        place.KnownFolderGuid = Guid.Empty;
        AssertPlaceState(place, string.Empty, EmptyGuidText);

        place.Path = secondPath;
        AssertPlaceState(place, secondPath, EmptyGuidText);

        place.Path = string.Empty;
        AssertPlaceState(place, string.Empty, EmptyGuidText);

        place.KnownFolderGuid = firstGuid;
        AssertPlaceState(place, string.Empty, FirstGuidText);

        place.KnownFolderGuid = firstGuid;
        AssertPlaceState(place, string.Empty, FirstGuidText);

        place.Path = secondPath;
        AssertPlaceState(place, secondPath, EmptyGuidText);

        place.Path = secondPath;
        AssertPlaceState(place, secondPath, EmptyGuidText);

        place.KnownFolderGuid = Guid.Empty;
        AssertPlaceState(place, string.Empty, EmptyGuidText);
    }

    [Fact]
    public void FileDialogCustomPlace_Path_ReassignedOnSameInstance_StoresEachValueVerbatim()
    {
        // The constructor and successive path assignments on one custom place store each string
        // exactly as given (no trimming or path normalization), replace the previous path, map
        // null to empty, and never produce a known folder Guid.
        string whitespace = " ";
        string trailingSeparator = @"C:\Folder\";
        string relative = @"relative\..\path";

        FileDialogCustomPlace place = new(trailingSeparator);
        AssertPlaceState(place, trailingSeparator, EmptyGuidText);

        place.Path = whitespace;
        AssertPlaceState(place, whitespace, EmptyGuidText);

        place.Path = relative;
        AssertPlaceState(place, relative, EmptyGuidText);

        place.Path = null;
        AssertPlaceState(place, string.Empty, EmptyGuidText);

        place.Path = trailingSeparator;
        AssertPlaceState(place, trailingSeparator, EmptyGuidText);

        place.Path = string.Empty;
        AssertPlaceState(place, string.Empty, EmptyGuidText);
    }

    [Fact]
    public void FileDialogCustomPlace_KnownFolderGuid_ReassignedOnSameInstance_ReplacesPreviousGuid()
    {
        // Successive known folder assignments on one custom place replace the previous Guid,
        // including resetting to and leaving Guid.Empty, while the path stays empty throughout.
        Guid firstGuid = Guid.Parse(FirstGuidText);
        Guid secondGuid = Guid.Parse(SecondGuidText);

        FileDialogCustomPlace place = new(Guid.Empty);
        AssertPlaceState(place, string.Empty, EmptyGuidText);

        place.KnownFolderGuid = firstGuid;
        AssertPlaceState(place, string.Empty, FirstGuidText);

        place.KnownFolderGuid = secondGuid;
        AssertPlaceState(place, string.Empty, SecondGuidText);

        place.KnownFolderGuid = Guid.Empty;
        AssertPlaceState(place, string.Empty, EmptyGuidText);

        place.KnownFolderGuid = firstGuid;
        AssertPlaceState(place, string.Empty, FirstGuidText);
    }
}
