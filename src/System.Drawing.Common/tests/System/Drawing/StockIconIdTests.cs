// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Tests;

/// <summary>
///  Tests the managed stock icon identifier declaration.
/// </summary>
public class StockIconIdTests
{
    // Values are published by Windows as SHSTOCKICONID in shellapi.h.
    // https://learn.microsoft.com/windows/win32/api/shellapi/ne-shellapi-shstockiconid
    private static readonly (string Name, int Value)[] s_expectedValues =
    [
        ("DocumentNoAssociation", 0),
        ("DocumentWithAssociation", 1),
        ("Application", 2),
        ("Folder", 3),
        ("FolderOpen", 4),
        ("Drive525", 5),
        ("Drive35", 6),
        ("DriveRemovable", 7),
        ("DriveFixed", 8),
        ("DriveNet", 9),
        ("DriveNetDisabled", 10),
        ("DriveCD", 11),
        ("DriveRam", 12),
        ("World", 13),
        ("Server", 15),
        ("Printer", 16),
        ("MyNetwork", 17),
        ("Find", 22),
        ("Help", 23),
        ("Share", 28),
        ("Link", 29),
        ("SlowFile", 30),
        ("Recycler", 31),
        ("RecyclerFull", 32),
        ("MediaCDAudio", 40),
        ("Lock", 47),
        ("AutoList", 49),
        ("PrinterNet", 50),
        ("ServerShare", 51),
        ("PrinterFax", 52),
        ("PrinterFaxNet", 53),
        ("PrinterFile", 54),
        ("Stack", 55),
        ("MediaSVCD", 56),
        ("StuffedFolder", 57),
        ("DriveUnknown", 58),
        ("DriveDVD", 59),
        ("MediaDVD", 60),
        ("MediaDVDRAM", 61),
        ("MediaDVDRW", 62),
        ("MediaDVDR", 63),
        ("MediaDVDROM", 64),
        ("MediaCDAudioPlus", 65),
        ("MediaCDRW", 66),
        ("MediaCDR", 67),
        ("MediaCDBurn", 68),
        ("MediaBlankCD", 69),
        ("MediaCDROM", 70),
        ("AudioFiles", 71),
        ("ImageFiles", 72),
        ("VideoFiles", 73),
        ("MixedFiles", 74),
        ("FolderBack", 75),
        ("FolderFront", 76),
        ("Shield", 77),
        ("Warning", 78),
        ("Info", 79),
        ("Error", 80),
        ("Key", 81),
        ("Software", 82),
        ("Rename", 83),
        ("Delete", 84),
        ("MediaAudioDVD", 85),
        ("MediaMovieDVD", 86),
        ("MediaEnhancedCD", 87),
        ("MediaEnhancedDVD", 88),
        ("MediaHDDVD", 89),
        ("MediaBluRay", 90),
        ("MediaVCD", 91),
        ("MediaDVDPlusR", 92),
        ("MediaDVDPlusRW", 93),
        ("DesktopPC", 94),
        ("MobilePC", 95),
        ("Users", 96),
        ("MediaSmartMedia", 97),
        ("MediaCompactFlash", 98),
        ("DeviceCellPhone", 99),
        ("DeviceCamera", 100),
        ("DeviceVideoCamera", 101),
        ("DeviceAudioPlayer", 102),
        ("NetworkConnect", 103),
        ("Internet", 104),
        ("ZipFile", 105),
        ("Settings", 106),
        ("DriveHDDVD", 132),
        ("DriveBD", 133),
        ("MediaHDDVDROM", 134),
        ("MediaHDDVDR", 135),
        ("MediaHDDVDRAM", 136),
        ("MediaBDROM", 137),
        ("MediaBDR", 138),
        ("MediaBDRE", 139),
        ("ClusteredDrive", 140),
    ];

    public static TheoryData<string, int> Values
    {
        get
        {
            TheoryData<string, int> values = [];
            foreach ((string name, int value) in s_expectedValues)
            {
                values.Add(name, value);
            }

            return values;
        }
    }

    // Each declared name must retain its published Windows numeric identifier.
    [Theory]
    [MemberData(nameof(Values))]
    public void StockIconId_HasExpectedValue(string name, int expected)
    {
        StockIconId value = Enum.Parse<StockIconId>(name);
        Assert.Equal(expected, (int)value);
    }

    // Added, removed, and aliased names must not silently change the declaration.
    [Fact]
    public void StockIconId_HasExpectedNames()
    {
        string[] expected = s_expectedValues.Select(entry => entry.Name).OrderBy(name => name, StringComparer.Ordinal).ToArray();
        string[] actual = Enum.GetNames<StockIconId>().OrderBy(name => name, StringComparer.Ordinal).ToArray();
        Assert.Equal(expected, actual);
    }

    // Stock icon identifiers are int-backed values, not combinable flags.
    [Fact]
    public void StockIconId_IsIntBackedAndNotFlags()
    {
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(typeof(StockIconId)));
        Assert.False(Attribute.IsDefined(typeof(StockIconId), typeof(FlagsAttribute)));
    }
}
