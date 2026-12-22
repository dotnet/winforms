// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.InteropServices;

namespace System.Drawing.Imaging.Tests;

public partial class ImageAttributesTests
{
    private static readonly Color s_outputChannelGray = Color.FromArgb(255, 100, 100, 100);
    private static readonly Color s_cyanChannelOfGray = Color.FromArgb(255, 198, 198, 198);
    private static readonly Color s_blackChannelOfGray = Color.FromArgb(255, 108, 108, 108);

    private static Color DrawPixelWithAttributes(Color source, ImageAttributes imageAttr)
    {
        using Bitmap sourceBitmap = new(4, 4);
        sourceBitmap.SetPixel(0, 0, source);
        using Bitmap destinationBitmap = new(4, 4);
        using Graphics graphics = Graphics.FromImage(destinationBitmap);
        graphics.DrawImage(sourceBitmap, new Rectangle(0, 0, 4, 4), 0, 0, 4, 4, GraphicsUnit.Pixel, imageAttr);
        return destinationBitmap.GetPixel(0, 0);
    }

    private static bool CanOpenExclusively(string path)
    {
        try
        {
            using FileStream stream = new(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
    }

    public static IEnumerable<TheoryDataRow<ColorChannelFlag, Color, Color>> SetOutputChannel_SaturatedColors_TestData()
    {
        yield return new(ColorChannelFlag.ColorChannelC, Color.FromArgb(255, 0, 255, 255), Color.FromArgb(255, 39, 39, 39));
        yield return new(ColorChannelFlag.ColorChannelC, Color.FromArgb(255, 255, 0, 0), Color.FromArgb(255, 255, 255, 255));
        yield return new(ColorChannelFlag.ColorChannelM, Color.FromArgb(255, 255, 0, 255), Color.FromArgb(255, 0, 0, 0));
        yield return new(ColorChannelFlag.ColorChannelM, Color.FromArgb(255, 0, 255, 255), Color.FromArgb(255, 255, 255, 255));
        yield return new(ColorChannelFlag.ColorChannelY, Color.FromArgb(255, 255, 255, 0), Color.FromArgb(255, 5, 5, 5));
        yield return new(ColorChannelFlag.ColorChannelY, Color.FromArgb(255, 255, 0, 255), Color.FromArgb(255, 255, 255, 255));
        yield return new(ColorChannelFlag.ColorChannelK, Color.FromArgb(255, 0, 0, 0), Color.FromArgb(255, 0, 0, 0));
        yield return new(ColorChannelFlag.ColorChannelK, Color.FromArgb(255, 255, 255, 255), Color.FromArgb(255, 255, 255, 255));
        yield return new(ColorChannelFlag.ColorChannelC, Color.FromArgb(128, 100, 100, 100), Color.FromArgb(128, 197, 197, 197));
    }

    [Theory]
    [MemberData(nameof(SetOutputChannel_SaturatedColors_TestData))]
    public void SetOutputChannel_SaturatedColors_ExtractsSelectedInkChannel(ColorChannelFlag flag, Color source, Color expected)
    {
        // Each output channel renders the amount of its own CMYK ink as a gray level: a color made of that ink
        // renders dark, a color without it renders white, and the source alpha is preserved.
        using ImageAttributes imageAttr = new();
        imageAttr.SetOutputChannel(flag);

        Assert.Equal(expected, DrawPixelWithAttributes(source, imageAttr));
    }

    [Fact]
    public void SetOutputChannel_BitmapCategory_OverridesDefaultCategory()
    {
        // A channel set for the Bitmap category wins over the Default category for images, regardless of
        // the order of the calls, and the last channel set for a category replaces the previous one.
        using ImageAttributes imageAttr = new();
        imageAttr.SetOutputChannel(ColorChannelFlag.ColorChannelC);
        imageAttr.SetOutputChannel(ColorChannelFlag.ColorChannelK, ColorAdjustType.Bitmap);
        Assert.Equal(s_blackChannelOfGray, DrawPixelWithAttributes(s_outputChannelGray, imageAttr));

        imageAttr.SetOutputChannel(ColorChannelFlag.ColorChannelM);
        Assert.Equal(s_blackChannelOfGray, DrawPixelWithAttributes(s_outputChannelGray, imageAttr));

        imageAttr.SetOutputChannel(ColorChannelFlag.ColorChannelC, ColorAdjustType.Bitmap);
        Assert.Equal(s_cyanChannelOfGray, DrawPixelWithAttributes(s_outputChannelGray, imageAttr));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustTypeI_TestData))]
    public void SetOutputChannel_NonBitmapCategory_DoesNotAffectImages(ColorAdjustType type)
    {
        // Setting or clearing a channel for brushes, pens or text neither replaces the Default channel nor
        // clears the Bitmap channel used when drawing images.
        using ImageAttributes defaultAttr = new();
        defaultAttr.SetOutputChannel(ColorChannelFlag.ColorChannelC);
        defaultAttr.SetOutputChannel(ColorChannelFlag.ColorChannelK, type);
        Assert.Equal(s_cyanChannelOfGray, DrawPixelWithAttributes(s_outputChannelGray, defaultAttr));

        using ImageAttributes bitmapAttr = new();
        bitmapAttr.SetOutputChannel(ColorChannelFlag.ColorChannelC, ColorAdjustType.Bitmap);
        bitmapAttr.ClearOutputChannel(type);
        Assert.Equal(s_cyanChannelOfGray, DrawPixelWithAttributes(s_outputChannelGray, bitmapAttr));
    }

    [Fact]
    public void ClearOutputChannel_UnsetBitmapCategory_KeepsDefaultChannel()
    {
        // Clearing the channel of a Bitmap category that was never adjusted leaves the Default channel in effect.
        using ImageAttributes imageAttr = new();
        imageAttr.SetOutputChannel(ColorChannelFlag.ColorChannelC);
        imageAttr.ClearOutputChannel(ColorAdjustType.Bitmap);

        Assert.Equal(s_cyanChannelOfGray, DrawPixelWithAttributes(s_outputChannelGray, imageAttr));
    }

    [Fact]
    public void SetOutputChannel_InvalidArguments_KeepsPreviousChannel()
    {
        // Rejected channel flags or adjustment types leave the previously configured channel unchanged.
        using ImageAttributes imageAttr = new();
        imageAttr.SetOutputChannel(ColorChannelFlag.ColorChannelC);

        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetOutputChannel(ColorChannelFlag.ColorChannelLast));
        AssertExtensions.Throws<ArgumentException>(null, () => imageAttr.SetOutputChannel(ColorChannelFlag.ColorChannelK, ColorAdjustType.Any));

        Assert.Equal(s_cyanChannelOfGray, DrawPixelWithAttributes(s_outputChannelGray, imageAttr));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustType_TestData))]
    public void ClearOutputChannelColorProfile_Type_DisablesOutputChannel(ColorAdjustType type)
    {
        // Matching .NET Framework, clearing the output channel color profile also turns off channel extraction
        // for that category, so images render unchanged without a separate ClearOutputChannel call.
        using ImageAttributes imageAttr = new();
        imageAttr.SetOutputChannel(ColorChannelFlag.ColorChannelC, type);
        imageAttr.SetOutputChannelColorProfile(Helpers.GetTestColorProfilePath("RSWOP.icm"), type);

        if (type == ColorAdjustType.Default)
        {
            imageAttr.ClearOutputChannelColorProfile();
        }
        else
        {
            imageAttr.ClearOutputChannelColorProfile(type);
        }

        Assert.Equal(s_outputChannelGray, DrawPixelWithAttributes(s_outputChannelGray, imageAttr));
    }

    [Fact]
    public void ClearOutputChannelColorProfile_DefaultCategory_KeepsBitmapChannel()
    {
        // The parameterless overload only affects the Default category, so a Bitmap channel stays in effect.
        using ImageAttributes imageAttr = new();
        imageAttr.SetOutputChannel(ColorChannelFlag.ColorChannelC, ColorAdjustType.Bitmap);
        imageAttr.ClearOutputChannelColorProfile();

        Assert.Equal(s_cyanChannelOfGray, DrawPixelWithAttributes(s_outputChannelGray, imageAttr));
    }

    public static IEnumerable<TheoryDataRow<ColorChannelFlag, ColorAdjustType, Color>> SetOutputChannelColorProfile_Type_TestData()
    {
        yield return new(ColorChannelFlag.ColorChannelC, ColorAdjustType.Default, s_cyanChannelOfGray);
        yield return new(ColorChannelFlag.ColorChannelK, ColorAdjustType.Default, s_blackChannelOfGray);
        yield return new(ColorChannelFlag.ColorChannelC, ColorAdjustType.Bitmap, s_cyanChannelOfGray);
        yield return new(ColorChannelFlag.ColorChannelK, ColorAdjustType.Bitmap, s_blackChannelOfGray);
    }

    [Theory]
    [MemberData(nameof(SetOutputChannelColorProfile_Type_TestData))]
    public void SetOutputChannelColorProfile_Type_ExtractsChannelForImages(ColorChannelFlag flag, ColorAdjustType type, Color expected)
    {
        // A profile set for the category that applies to images is used for channel extraction, whether the
        // profile is set before or after the channel, and setting the channel keeps the loaded profile.
        using TempFile profile = TempFile.Create(File.ReadAllBytes(Helpers.GetTestColorProfilePath("RSWOP.icm")));

        using (ImageAttributes channelFirst = new())
        {
            channelFirst.SetOutputChannel(flag, type);
            channelFirst.SetOutputChannelColorProfile(profile.Path, type);
            Assert.Equal(expected, DrawPixelWithAttributes(s_outputChannelGray, channelFirst));
            Assert.False(CanOpenExclusively(profile.Path));
        }

        using ImageAttributes profileFirst = new();
        profileFirst.SetOutputChannelColorProfile(profile.Path, type);
        profileFirst.SetOutputChannel(flag, type);
        Assert.Equal(expected, DrawPixelWithAttributes(s_outputChannelGray, profileFirst));
        Assert.False(CanOpenExclusively(profile.Path));
    }

    [Fact]
    public void SetOutputChannelColorProfile_ProfileOnly_DoesNotChangeOutput()
    {
        // A profile without an output channel leaves images unchanged. A Bitmap-category profile also makes the
        // Bitmap category take over from the Default channel for images.
        string profilePath = Helpers.GetTestColorProfilePath("RSWOP.icm");

        using ImageAttributes profileOnly = new();
        profileOnly.SetOutputChannelColorProfile(profilePath);
        Assert.Equal(s_outputChannelGray, DrawPixelWithAttributes(s_outputChannelGray, profileOnly));

        using ImageAttributes bitmapProfile = new();
        bitmapProfile.SetOutputChannel(ColorChannelFlag.ColorChannelC);
        bitmapProfile.SetOutputChannelColorProfile(profilePath, ColorAdjustType.Bitmap);
        Assert.Equal(s_outputChannelGray, DrawPixelWithAttributes(s_outputChannelGray, bitmapProfile));
    }

    [Theory]
    [MemberData(nameof(ColorAdjustTypeI_TestData))]
    public void SetOutputChannelColorProfile_NonBitmapCategory_DoesNotAffectImages(ColorAdjustType type)
    {
        // Setting, failing to set or clearing a profile for brushes, pens or text leaves the Bitmap channel and
        // the Bitmap profile used for images intact.
        using TempFile bitmapProfile = TempFile.Create(File.ReadAllBytes(Helpers.GetTestColorProfilePath("RSWOP.icm")));
        string otherProfilePath = Helpers.GetTestColorProfilePath("RSWOP.icm");
        string missingPath = Path.Join(Path.GetTempPath(), $"{Guid.NewGuid():N}.icm");

        using ImageAttributes imageAttr = new();
        imageAttr.SetOutputChannel(ColorChannelFlag.ColorChannelC, ColorAdjustType.Bitmap);
        imageAttr.SetOutputChannelColorProfile(bitmapProfile.Path, ColorAdjustType.Bitmap);
        imageAttr.SetOutputChannelColorProfile(otherProfilePath, type);
        Assert.Throws<ExternalException>(() => imageAttr.SetOutputChannelColorProfile(missingPath, type));
        imageAttr.ClearOutputChannelColorProfile(type);

        Assert.Equal(s_cyanChannelOfGray, DrawPixelWithAttributes(s_outputChannelGray, imageAttr));
        Assert.False(CanOpenExclusively(bitmapProfile.Path));
    }

    public static IEnumerable<TheoryDataRow<string>> SetOutputChannelColorProfile_InvalidProfileFile_TestData()
    {
        yield return new("missing");
        yield return new("empty");
        yield return new("garbage");
        yield return new("truncated");
        yield return new("directory");
        yield return new("bitmap");
    }

    [Theory]
    [MemberData(nameof(SetOutputChannelColorProfile_InvalidProfileFile_TestData))]
    public void SetOutputChannelColorProfile_InvalidProfileFile_ThrowsExternalExceptionWithoutHoldingFile(string kind)
    {
        // Paths that do not name a readable ICC profile fail in GDI+ for every overload. A failed load does not
        // keep the bad file open and does not disturb channel extraction when no profile was loaded before.
        using TempFile? tempFile = kind switch
        {
            "empty" => TempFile.Create([]),
            "garbage" => TempFile.Create([1, 2, 3, 4, 5, 6, 7, 8]),
            "truncated" => TempFile.Create(File.ReadAllBytes(Helpers.GetTestColorProfilePath("RSWOP.icm")).AsSpan(0, 200).ToArray()),
            _ => null
        };

        string path = kind switch
        {
            "missing" => Path.Join(Path.GetTempPath(), $"{Guid.NewGuid():N}.icm"),
            "directory" => Path.GetDirectoryName(Helpers.GetTestColorProfilePath("RSWOP.icm"))!,
            "bitmap" => Helpers.GetTestBitmapPath("almogaver1bit.bmp"),
            _ => tempFile!.Path
        };

        using ImageAttributes imageAttr = new();
        imageAttr.SetOutputChannel(ColorChannelFlag.ColorChannelC);
        Assert.Throws<ExternalException>(() => imageAttr.SetOutputChannelColorProfile(path));
        Assert.Throws<ExternalException>(() => imageAttr.SetOutputChannelColorProfile(path, ColorAdjustType.Default));
        Assert.Equal(s_cyanChannelOfGray, DrawPixelWithAttributes(s_outputChannelGray, imageAttr));

        using ImageAttributes bitmapAttr = new();
        bitmapAttr.SetOutputChannel(ColorChannelFlag.ColorChannelC, ColorAdjustType.Bitmap);
        Assert.Throws<ExternalException>(() => bitmapAttr.SetOutputChannelColorProfile(path, ColorAdjustType.Bitmap));
        Assert.Equal(s_cyanChannelOfGray, DrawPixelWithAttributes(s_outputChannelGray, bitmapAttr));

        if (tempFile is not null)
        {
            Assert.True(CanOpenExclusively(tempFile.Path));
        }
    }

    [Fact]
    public void SetOutputChannelColorProfile_AfterFailedLoad_ReleasesPreviousProfileAndAcceptsValidProfile()
    {
        // A failed load discards the previously loaded profile file, and loading a valid profile again restores
        // the expected channel output.
        using TempFile profile = TempFile.Create(File.ReadAllBytes(Helpers.GetTestColorProfilePath("RSWOP.icm")));
        string missingPath = Path.Join(Path.GetTempPath(), $"{Guid.NewGuid():N}.icm");

        using ImageAttributes imageAttr = new();
        imageAttr.SetOutputChannel(ColorChannelFlag.ColorChannelC);
        imageAttr.SetOutputChannelColorProfile(profile.Path);
        Assert.False(CanOpenExclusively(profile.Path));

        Assert.Throws<ExternalException>(() => imageAttr.SetOutputChannelColorProfile(missingPath));
        Assert.True(CanOpenExclusively(profile.Path));

        imageAttr.SetOutputChannelColorProfile(profile.Path);
        Assert.False(CanOpenExclusively(profile.Path));
        Assert.Equal(s_cyanChannelOfGray, DrawPixelWithAttributes(s_outputChannelGray, imageAttr));
    }

    [Fact]
    public void SetOutputChannelColorProfile_ProfileFile_ReleasedWhenReplacedOrDisposed()
    {
        // GDI+ keeps a loaded profile file open while it is in use. Replacing the profile in the same category or
        // disposing the attributes releases the file, so profiles do not leak file handles.
        using TempFile profile = TempFile.Create(File.ReadAllBytes(Helpers.GetTestColorProfilePath("RSWOP.icm")));
        string repositoryProfilePath = Helpers.GetTestColorProfilePath("RSWOP.icm");

        using (ImageAttributes replaced = new())
        {
            replaced.SetOutputChannelColorProfile(profile.Path, ColorAdjustType.Brush);
            Assert.False(CanOpenExclusively(profile.Path));

            replaced.SetOutputChannelColorProfile(repositoryProfilePath, ColorAdjustType.Brush);
            Assert.True(CanOpenExclusively(profile.Path));
        }

        using ImageAttributes disposed = new();
        disposed.SetOutputChannel(ColorChannelFlag.ColorChannelC);
        disposed.SetOutputChannelColorProfile(profile.Path);
        Assert.Equal(s_cyanChannelOfGray, DrawPixelWithAttributes(s_outputChannelGray, disposed));
        Assert.False(CanOpenExclusively(profile.Path));

        disposed.Dispose();
        Assert.True(CanOpenExclusively(profile.Path));
    }
}
