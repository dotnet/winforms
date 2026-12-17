// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

public class FileDialogCustomPlacesCollectionTests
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
    public void FileDialogCustomPlacesCollection_Add_String_Success(string? path)
    {
        FileDialogCustomPlacesCollection collection = new()
        {
            path
        };
        FileDialogCustomPlace place = Assert.Single(collection);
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
    public void FileDialogCustomPlacesCollection_Add_Guid_Success(Guid knownFolderGuid)
    {
        FileDialogCustomPlacesCollection collection = new()
        {
            knownFolderGuid
        };
        FileDialogCustomPlace place = Assert.Single(collection);
        Assert.Equal(knownFolderGuid, place.KnownFolderGuid);
        Assert.Empty(place.Path);
    }

    [Fact]
    public void FileDialogCustomPlacesCollection_Add_MixedOverloads_PreservesInsertionOrder()
    {
        // Places added through the path, known folder and inherited item overloads are kept in the
        // order they were added, the item overload stores the caller's instance, and duplicates are kept.
        Guid documentsGuid = new("FDD39AD0-238F-46AF-ADB4-6C85480369C7");
        FileDialogCustomPlace existing = new(@"C:\Existing");
        FileDialogCustomPlacesCollection collection = [];

        collection.Add(@"C:\First");
        collection.Add(documentsGuid);
        collection.Add(existing);
        collection.Add((string?)null);
        collection.Add(@"C:\First");

        Assert.Equal(5, collection.Count);
        Assert.Equal(@"C:\First", collection[0].Path);
        Assert.Equal(Guid.Empty, collection[0].KnownFolderGuid);
        Assert.Empty(collection[1].Path);
        Assert.Equal(documentsGuid, collection[1].KnownFolderGuid);
        Assert.Same(existing, collection[2]);
        Assert.Empty(collection[3].Path);
        Assert.Equal(Guid.Empty, collection[3].KnownFolderGuid);
        Assert.Equal(@"C:\First", collection[4].Path);
        Assert.NotSame(collection[0], collection[4]);
    }

    [Fact]
    public void FileDialogCustomPlacesCollection_Add_NullStringAndNullPlace_AreDistinct()
    {
        // A null path creates a real place with an empty path, while a null place is stored as a
        // null entry because the inherited collection accepts null items.
        FileDialogCustomPlace nullPlace = null!;
        FileDialogCustomPlacesCollection collection = [];

        collection.Add((string?)null);
        collection.Add(nullPlace);

        Assert.Equal(2, collection.Count);
        Assert.NotNull(collection[0]);
        Assert.Empty(collection[0].Path);
        Assert.Null(collection[1]);
        Assert.Contains(nullPlace, collection);
        Assert.Equal(1, collection.IndexOf(nullPlace));
        Assert.True(collection.Remove(nullPlace));
        Assert.NotNull(Assert.Single(collection));
    }

    [Fact]
    public void FileDialogCustomPlacesCollection_InheritedMutations_UpdateOrderAndMembership()
    {
        // Insert, indexer replacement, Remove, RemoveAt and Clear keep the remaining places in a
        // predictable order and report membership by instance.
        FileDialogCustomPlace first = new(@"C:\First");
        FileDialogCustomPlace second = new(@"C:\Second");
        FileDialogCustomPlace inserted = new(@"C:\Inserted");
        FileDialogCustomPlace replacement = new(@"C:\Replacement");
        FileDialogCustomPlace absent = new(@"C:\Replacement");
        FileDialogCustomPlace nullPlace = null!;
        FileDialogCustomPlacesCollection collection = [first, second];

        collection.Insert(0, inserted);
        Assert.Equal(new[] { inserted, first, second }, collection);
        Assert.Equal(1, collection.IndexOf(first));

        collection.Insert(collection.Count, nullPlace);
        Assert.Equal(new[] { inserted, first, second, nullPlace }, collection);

        collection[1] = replacement;
        Assert.Equal(new[] { inserted, replacement, second, nullPlace }, collection);
        Assert.DoesNotContain(first, collection);
        Assert.Equal(-1, collection.IndexOf(first));

        // A different instance with the same path as a stored place is not a member.
        Assert.Equal(replacement.Path, absent.Path);
        Assert.Equal(-1, collection.IndexOf(absent));
        Assert.False(collection.Remove(absent));
        Assert.Equal(new[] { inserted, replacement, second, nullPlace }, collection);
        Assert.True(collection.Remove(inserted));
        Assert.Equal(new[] { replacement, second, nullPlace }, collection);

        collection.RemoveAt(2);
        Assert.Equal(new[] { replacement, second }, collection);

        collection.Clear();
        Assert.Empty(collection);
        Assert.False(collection.Remove(second));
    }

    [Fact]
    public void FileDialogCustomPlacesCollection_InvalidIndex_ThrowsArgumentOutOfRangeException()
    {
        // Out-of-range indexes are rejected by the inherited collection without changing its contents.
        FileDialogCustomPlace place = new(@"C:\Only");
        FileDialogCustomPlacesCollection collection = [place];

        Assert.Throws<ArgumentOutOfRangeException>(() => collection[-1]);
        Assert.Throws<ArgumentOutOfRangeException>(() => collection[1]);
        Assert.Throws<ArgumentOutOfRangeException>(() => collection[1] = place);
        Assert.Throws<ArgumentOutOfRangeException>(() => collection.Insert(-1, place));
        Assert.Throws<ArgumentOutOfRangeException>(() => collection.Insert(2, place));
        Assert.Throws<ArgumentOutOfRangeException>(() => collection.RemoveAt(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => collection.RemoveAt(1));

        Assert.Same(place, Assert.Single(collection));
    }

    [Fact]
    public void FileDialogCustomPlacesCollection_IList_RejectsNonPlaceValues()
    {
        // Through the non-generic list interface, a null entry is accepted but a path string is not
        // converted into a place; it is rejected and the collection is left unchanged.
        FileDialogCustomPlacesCollection collection = [];
        System.Collections.IList list = collection;

        Assert.Equal(0, list.Add(null));
        Assert.Throws<ArgumentException>(() => list.Add(@"C:\Path"));
        Assert.Throws<ArgumentException>(() => list.Insert(0, Guid.Empty));
        Assert.Throws<ArgumentException>(() => list[0] = @"C:\Path");

        Assert.Null(Assert.Single(collection));
    }
}
