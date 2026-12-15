// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Imaging;

namespace System.Drawing.Drawing2D.Tests;

public class HatchBrushTests
{
    // Each distinct style has a stable value and can be consumed by either constructor.
    [Theory]
    [InlineData(HatchStyle.Horizontal, 0)]
    [InlineData(HatchStyle.Vertical, 1)]
    [InlineData(HatchStyle.ForwardDiagonal, 2)]
    [InlineData(HatchStyle.BackwardDiagonal, 3)]
    [InlineData(HatchStyle.Cross, 4)]
    [InlineData(HatchStyle.DiagonalCross, 5)]
    [InlineData(HatchStyle.Percent05, 6)]
    [InlineData(HatchStyle.Percent10, 7)]
    [InlineData(HatchStyle.Percent20, 8)]
    [InlineData(HatchStyle.Percent25, 9)]
    [InlineData(HatchStyle.Percent30, 10)]
    [InlineData(HatchStyle.Percent40, 11)]
    [InlineData(HatchStyle.Percent50, 12)]
    [InlineData(HatchStyle.Percent60, 13)]
    [InlineData(HatchStyle.Percent70, 14)]
    [InlineData(HatchStyle.Percent75, 15)]
    [InlineData(HatchStyle.Percent80, 16)]
    [InlineData(HatchStyle.Percent90, 17)]
    [InlineData(HatchStyle.LightDownwardDiagonal, 18)]
    [InlineData(HatchStyle.LightUpwardDiagonal, 19)]
    [InlineData(HatchStyle.DarkDownwardDiagonal, 20)]
    [InlineData(HatchStyle.DarkUpwardDiagonal, 21)]
    [InlineData(HatchStyle.WideDownwardDiagonal, 22)]
    [InlineData(HatchStyle.WideUpwardDiagonal, 23)]
    [InlineData(HatchStyle.LightVertical, 24)]
    [InlineData(HatchStyle.LightHorizontal, 25)]
    [InlineData(HatchStyle.NarrowVertical, 26)]
    [InlineData(HatchStyle.NarrowHorizontal, 27)]
    [InlineData(HatchStyle.DarkVertical, 28)]
    [InlineData(HatchStyle.DarkHorizontal, 29)]
    [InlineData(HatchStyle.DashedDownwardDiagonal, 30)]
    [InlineData(HatchStyle.DashedUpwardDiagonal, 31)]
    [InlineData(HatchStyle.DashedHorizontal, 32)]
    [InlineData(HatchStyle.DashedVertical, 33)]
    [InlineData(HatchStyle.SmallConfetti, 34)]
    [InlineData(HatchStyle.LargeConfetti, 35)]
    [InlineData(HatchStyle.ZigZag, 36)]
    [InlineData(HatchStyle.Wave, 37)]
    [InlineData(HatchStyle.DiagonalBrick, 38)]
    [InlineData(HatchStyle.HorizontalBrick, 39)]
    [InlineData(HatchStyle.Weave, 40)]
    [InlineData(HatchStyle.Plaid, 41)]
    [InlineData(HatchStyle.Divot, 42)]
    [InlineData(HatchStyle.DottedGrid, 43)]
    [InlineData(HatchStyle.DottedDiamond, 44)]
    [InlineData(HatchStyle.Shingle, 45)]
    [InlineData(HatchStyle.Trellis, 46)]
    [InlineData(HatchStyle.Sphere, 47)]
    [InlineData(HatchStyle.SmallGrid, 48)]
    [InlineData(HatchStyle.SmallCheckerBoard, 49)]
    [InlineData(HatchStyle.LargeCheckerBoard, 50)]
    [InlineData(HatchStyle.OutlinedDiamond, 51)]
    [InlineData(HatchStyle.SolidDiamond, 52)]
    public void Ctor_DefinedHatchStyle_RoundTrips(HatchStyle hatchStyle, int expectedValue)
    {
        Assert.Equal(expectedValue, (int)hatchStyle);

        using HatchBrush defaultBackground = new(hatchStyle, Color.Red);
        using HatchBrush explicitBackground = new(hatchStyle, Color.Red, Color.Blue);

        Assert.Equal(hatchStyle, defaultBackground.HatchStyle);
        Assert.Equal(hatchStyle, explicitBackground.HatchStyle);
    }

    // The aliases retain their declared values, including Max which is not the largest style.
    [Fact]
    public void HatchStyle_Aliases_HaveDeclaredValues()
    {
        Assert.Equal(4, (int)HatchStyle.LargeGrid);
        Assert.Equal(0, (int)HatchStyle.Min);
        Assert.Equal(4, (int)HatchStyle.Max);
    }

    // HatchStyle is a selection of patterns, not a set of combinable flags.
    [Fact]
    public void HatchStyle_IsNotFlags()
    {
        Assert.False(Attribute.IsDefined(typeof(HatchStyle), typeof(FlagsAttribute)));
    }

    public static IEnumerable<TheoryDataRow<HatchStyle, Color>> Ctor_HatchStyle_ForeColor_TestData()
    {
        yield return new(HatchStyle.Horizontal, default);
        yield return new(HatchStyle.SolidDiamond, Color.PapayaWhip);
    }

    [Theory]
    [MemberData(nameof(Ctor_HatchStyle_ForeColor_TestData))]
    public void Ctor_HatchStyle_ForeColor(HatchStyle hatchStyle, Color foreColor)
    {
        using HatchBrush brush = new(hatchStyle, foreColor);
        Assert.Equal(hatchStyle, brush.HatchStyle);

        Assert.NotEqual(foreColor, brush.ForegroundColor);
        Assert.Equal(foreColor.ToArgb(), brush.ForegroundColor.ToArgb());

        Assert.Equal(Color.FromArgb(255, 0, 0, 0), brush.BackgroundColor);
    }

    public static IEnumerable<TheoryDataRow<HatchStyle, Color, Color>> Ctor_HatchStyle_ForeColor_BackColor_TestData()
    {
        yield return new(HatchStyle.Horizontal, default, default);
        yield return new(HatchStyle.SolidDiamond, Color.PapayaWhip, Color.Plum);
    }

    [Theory]
    [MemberData(nameof(Ctor_HatchStyle_ForeColor_BackColor_TestData))]
    public void Ctor_HatchStyle_ForeColor_BackColor(HatchStyle hatchStyle, Color foreColor, Color backColor)
    {
        using HatchBrush brush = new(hatchStyle, foreColor, backColor);
        Assert.Equal(hatchStyle, brush.HatchStyle);

        Assert.NotEqual(foreColor, brush.ForegroundColor);
        Assert.Equal(foreColor.ToArgb(), brush.ForegroundColor.ToArgb());

        Assert.NotEqual(backColor, brush.BackgroundColor);
        Assert.Equal(backColor.ToArgb(), brush.BackgroundColor.ToArgb());
    }

    [Theory]
    [InlineData(HatchStyle.Horizontal - 1)]
    [InlineData(HatchStyle.SolidDiamond + 1)]
    [InlineData((HatchStyle)int.MinValue)]
    [InlineData((HatchStyle)int.MaxValue)]
    public void Ctor_InvalidHatchStyle_ThrowsArgumentException(HatchStyle hatchStyle)
    {
        AssertExtensions.Throws<ArgumentException>("hatchstyle", null, () => new HatchBrush(hatchStyle, Color.Empty));
        AssertExtensions.Throws<ArgumentException>("hatchstyle", null, () => new HatchBrush(hatchStyle, Color.Empty, Color.Empty));
    }

    [Fact]
    public void Clone_Brush_ReturnsClone()
    {
        using HatchBrush brush = new(HatchStyle.DarkDownwardDiagonal, Color.Magenta, Color.Peru);
        HatchBrush clone = Assert.IsType<HatchBrush>(brush.Clone());

        Assert.NotSame(clone, brush);
        Assert.Equal(brush.HatchStyle, clone.HatchStyle);
        Assert.Equal(brush.ForegroundColor, clone.ForegroundColor);
        Assert.Equal(brush.BackgroundColor, clone.BackgroundColor);
    }

    [Fact]
    public void Clone_ImmutableColor_ReturnsMutableClone()
    {
        SolidBrush brush = Assert.IsType<SolidBrush>(Brushes.Bisque);
        SolidBrush clone = Assert.IsType<SolidBrush>(brush.Clone());

        clone.Color = SystemColors.AppWorkspace;
        Assert.Equal(SystemColors.AppWorkspace, clone.Color);
        Assert.Equal(Color.Bisque, brush.Color);
    }

    [Fact]
    public void Clone_Disposed_ThrowsArgumentException()
    {
        HatchBrush brush = new(HatchStyle.DarkHorizontal, Color.PeachPuff, Color.Purple);
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, brush.Clone);
    }

    [Fact]
    public void HatchStyle_EmptyAndGetDisposed_ThrowsArgumentException()
    {
        HatchBrush brush = new(HatchStyle.DarkHorizontal, Color.PeachPuff, Color.Purple);
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => brush.HatchStyle);
    }

    [Fact]
    public void ForegroundColor_EmptyAndGetDisposed_ThrowsArgumentException()
    {
        HatchBrush brush = new(HatchStyle.DarkHorizontal, Color.PeachPuff, Color.Purple);
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => brush.ForegroundColor);
    }

    [Fact]
    public void BackgroundColor_EmptyAndGetDisposed_ThrowsArgumentException()
    {
        HatchBrush brush = new(HatchStyle.DarkHorizontal, Color.PeachPuff, Color.Purple);
        brush.Dispose();

        AssertExtensions.Throws<ArgumentException>(null, () => brush.BackgroundColor);
    }

    [Fact]
    public void Dispose_MultipleTimes_Success()
    {
        HatchBrush brush = new(HatchStyle.DarkHorizontal, Color.PeachPuff, Color.Purple);
        brush.Dispose();
        brush.Dispose();
    }

    private const int TileSize = 8;

    private const int LineCenterForeWeight = 232;
    private const int LineEdgeForeWeight = 64;

    private static readonly Color s_foreColor = Color.FromArgb(255, 200, 30, 40);
    private static readonly Color s_backColor = Color.FromArgb(255, 20, 60, 220);

    // Expected 8x8 GDI+ hatch tiles rendered with the rendering origin at (0, 0).
    // '#' is the foreground color and '.' is the background color. GDI+ antialiases the
    // diagonal line styles: '*' marks a line center pixel and '+' a line edge pixel, which
    // blend the two colors with the foreground weights below.
    private static readonly Dictionary<HatchStyle, string[]> s_expectedTiles = new()
    {
        [HatchStyle.Horizontal] =
        [
            "########",
            "........",
            "........",
            "........",
            "........",
            "........",
            "........",
            "........"
        ],
        [HatchStyle.Vertical] =
        [
            "#.......",
            "#.......",
            "#.......",
            "#.......",
            "#.......",
            "#.......",
            "#.......",
            "#......."
        ],
        [HatchStyle.ForwardDiagonal] =
        [
            "*+.....+",
            "+*+.....",
            ".+*+....",
            "..+*+...",
            "...+*+..",
            "....+*+.",
            ".....+*+",
            "+.....+*"
        ],
        [HatchStyle.BackwardDiagonal] =
        [
            "+.....+*",
            ".....+*+",
            "....+*+.",
            "...+*+..",
            "..+*+...",
            ".+*+....",
            "+*+.....",
            "*+.....+"
        ],
        [HatchStyle.Cross] =
        [
            "########",
            "#.......",
            "#.......",
            "#.......",
            "#.......",
            "#.......",
            "#.......",
            "#......."
        ],
        [HatchStyle.DiagonalCross] =
        [
            "*+....+*",
            "+*+..+*+",
            ".+*++*+.",
            "..+**+..",
            "..+**+..",
            ".+*++*+.",
            "+*+..+*+",
            "*+....+*"
        ],
        [HatchStyle.Percent05] =
        [
            "#.......",
            "........",
            "........",
            "........",
            "....#...",
            "........",
            "........",
            "........"
        ],
        [HatchStyle.Percent10] =
        [
            "#.......",
            "........",
            "....#...",
            "........",
            "#.......",
            "........",
            "....#...",
            "........"
        ],
        [HatchStyle.Percent20] =
        [
            "#...#...",
            "........",
            "..#...#.",
            "........",
            "#...#...",
            "........",
            "..#...#.",
            "........"
        ],
        [HatchStyle.Percent25] =
        [
            "#...#...",
            "..#...#.",
            "#...#...",
            "..#...#.",
            "#...#...",
            "..#...#.",
            "#...#...",
            "..#...#."
        ],
        [HatchStyle.Percent30] =
        [
            "#.#.#.#.",
            ".#...#..",
            "#.#.#.#.",
            "...#...#",
            "#.#.#.#.",
            ".#...#..",
            "#.#.#.#.",
            "...#...#"
        ],
        [HatchStyle.Percent40] =
        [
            "#.#.#.#.",
            ".#.#.#.#",
            "#.#.#.#.",
            ".#.#...#",
            "#.#.#.#.",
            ".#.#.#.#",
            "#.#.#.#.",
            "...#.#.#"
        ],
        [HatchStyle.Percent50] =
        [
            "#.#.#.#.",
            ".#.#.#.#",
            "#.#.#.#.",
            ".#.#.#.#",
            "#.#.#.#.",
            ".#.#.#.#",
            "#.#.#.#.",
            ".#.#.#.#"
        ],
        [HatchStyle.Percent60] =
        [
            "###.###.",
            ".#.#.#.#",
            "#.###.##",
            ".#.#.#.#",
            "###.###.",
            ".#.#.#.#",
            "#.###.##",
            ".#.#.#.#"
        ],
        [HatchStyle.Percent70] =
        [
            ".###.###",
            "##.###.#",
            ".###.###",
            "##.###.#",
            ".###.###",
            "##.###.#",
            ".###.###",
            "##.###.#"
        ],
        [HatchStyle.Percent75] =
        [
            ".###.###",
            "########",
            "##.###.#",
            "########",
            ".###.###",
            "########",
            "##.###.#",
            "########"
        ],
        [HatchStyle.Percent80] =
        [
            "###.####",
            "########",
            "#######.",
            "########",
            "###.####",
            "########",
            "#######.",
            "########"
        ],
        [HatchStyle.Percent90] =
        [
            "########",
            "########",
            "########",
            "####.###",
            "########",
            "########",
            "########",
            ".#######"
        ],
        [HatchStyle.LightDownwardDiagonal] =
        [
            "#...#...",
            ".#...#..",
            "..#...#.",
            "...#...#",
            "#...#...",
            ".#...#..",
            "..#...#.",
            "...#...#"
        ],
        [HatchStyle.LightUpwardDiagonal] =
        [
            "...#...#",
            "..#...#.",
            ".#...#..",
            "#...#...",
            "...#...#",
            "..#...#.",
            ".#...#..",
            "#...#..."
        ],
        [HatchStyle.DarkDownwardDiagonal] =
        [
            "##..##..",
            ".##..##.",
            "..##..##",
            "#..##..#",
            "##..##..",
            ".##..##.",
            "..##..##",
            "#..##..#"
        ],
        [HatchStyle.DarkUpwardDiagonal] =
        [
            "..##..##",
            ".##..##.",
            "##..##..",
            "#..##..#",
            "..##..##",
            ".##..##.",
            "##..##..",
            "#..##..#"
        ],
        [HatchStyle.WideDownwardDiagonal] =
        [
            "##.....#",
            "###.....",
            ".###....",
            "..###...",
            "...###..",
            "....###.",
            ".....###",
            "#.....##"
        ],
        [HatchStyle.WideUpwardDiagonal] =
        [
            "#.....##",
            ".....###",
            "....###.",
            "...###..",
            "..###...",
            ".###....",
            "###.....",
            "##.....#"
        ],
        [HatchStyle.LightVertical] =
        [
            "#...#...",
            "#...#...",
            "#...#...",
            "#...#...",
            "#...#...",
            "#...#...",
            "#...#...",
            "#...#..."
        ],
        [HatchStyle.LightHorizontal] =
        [
            "########",
            "........",
            "........",
            "........",
            "########",
            "........",
            "........",
            "........"
        ],
        [HatchStyle.NarrowVertical] =
        [
            ".#.#.#.#",
            ".#.#.#.#",
            ".#.#.#.#",
            ".#.#.#.#",
            ".#.#.#.#",
            ".#.#.#.#",
            ".#.#.#.#",
            ".#.#.#.#"
        ],
        [HatchStyle.NarrowHorizontal] =
        [
            "########",
            "........",
            "########",
            "........",
            "########",
            "........",
            "########",
            "........"
        ],
        [HatchStyle.DarkVertical] =
        [
            "##..##..",
            "##..##..",
            "##..##..",
            "##..##..",
            "##..##..",
            "##..##..",
            "##..##..",
            "##..##.."
        ],
        [HatchStyle.DarkHorizontal] =
        [
            "########",
            "########",
            "........",
            "........",
            "########",
            "########",
            "........",
            "........"
        ],
        [HatchStyle.DashedDownwardDiagonal] =
        [
            "........",
            "........",
            "#...#...",
            ".#...#..",
            "..#...#.",
            "...#...#",
            "........",
            "........"
        ],
        [HatchStyle.DashedUpwardDiagonal] =
        [
            "........",
            "........",
            "...#...#",
            "..#...#.",
            ".#...#..",
            "#...#...",
            "........",
            "........"
        ],
        [HatchStyle.DashedHorizontal] =
        [
            "####....",
            "........",
            "........",
            "........",
            "....####",
            "........",
            "........",
            "........"
        ],
        [HatchStyle.DashedVertical] =
        [
            "#.......",
            "#.......",
            "#.......",
            "#.......",
            "....#...",
            "....#...",
            "....#...",
            "....#..."
        ],
        [HatchStyle.SmallConfetti] =
        [
            "#.......",
            "....#...",
            ".#......",
            "......#.",
            "...#....",
            ".......#",
            "..#.....",
            ".....#.."
        ],
        [HatchStyle.LargeConfetti] =
        [
            "#.##...#",
            "..##....",
            "......##",
            "...##.##",
            "##.##...",
            "##......",
            "....##..",
            "#...##.#"
        ],
        [HatchStyle.ZigZag] =
        [
            "#......#",
            ".#....#.",
            "..#..#..",
            "...##...",
            "#......#",
            ".#....#.",
            "..#..#..",
            "...##..."
        ],
        [HatchStyle.Wave] =
        [
            "........",
            "...##...",
            "..#..#.#",
            "##......",
            "........",
            "...##...",
            "..#..#.#",
            "##......"
        ],
        [HatchStyle.DiagonalBrick] =
        [
            ".......#",
            "......#.",
            ".....#..",
            "....#...",
            "...##...",
            "..#..#..",
            ".#....#.",
            "#......#"
        ],
        [HatchStyle.HorizontalBrick] =
        [
            "########",
            "#.......",
            "#.......",
            "#.......",
            "########",
            "....#...",
            "....#...",
            "....#..."
        ],
        [HatchStyle.Weave] =
        [
            "#...#...",
            ".#.#.#..",
            "..#...#.",
            ".#...#.#",
            "#...#...",
            "...#.#..",
            "..#...#.",
            ".#.#...#"
        ],
        [HatchStyle.Plaid] =
        [
            "#.#.#.#.",
            ".#.#.#.#",
            "#.#.#.#.",
            ".#.#.#.#",
            "####....",
            "####....",
            "####....",
            "####...."
        ],
        [HatchStyle.Divot] =
        [
            "........",
            "...#....",
            "....#...",
            "...#....",
            "........",
            "#.......",
            ".......#",
            "#......."
        ],
        [HatchStyle.DottedGrid] =
        [
            "#.#.#.#.",
            "........",
            "#.......",
            "........",
            "#.......",
            "........",
            "#.......",
            "........"
        ],
        [HatchStyle.DottedDiamond] =
        [
            "#.......",
            "........",
            "..#...#.",
            "........",
            "....#...",
            "........",
            "..#...#.",
            "........"
        ],
        [HatchStyle.Shingle] =
        [
            "......##",
            "#....#..",
            ".#..#...",
            "..##....",
            "....##..",
            "......#.",
            ".......#",
            ".......#"
        ],
        [HatchStyle.Trellis] =
        [
            "########",
            ".##..##.",
            "########",
            "#..##..#",
            "########",
            ".##..##.",
            "########",
            "#..##..#"
        ],
        [HatchStyle.Sphere] =
        [
            ".###.###",
            "#...#..#",
            "#...####",
            "#...####",
            ".###.###",
            "#..##...",
            "#####...",
            "#####..."
        ],
        [HatchStyle.SmallGrid] =
        [
            "########",
            "#...#...",
            "#...#...",
            "#...#...",
            "########",
            "#...#...",
            "#...#...",
            "#...#..."
        ],
        [HatchStyle.SmallCheckerBoard] =
        [
            "#..##..#",
            ".##..##.",
            ".##..##.",
            "#..##..#",
            "#..##..#",
            ".##..##.",
            ".##..##.",
            "#..##..#"
        ],
        [HatchStyle.LargeCheckerBoard] =
        [
            "####....",
            "####....",
            "####....",
            "####....",
            "....####",
            "....####",
            "....####",
            "....####"
        ],
        [HatchStyle.OutlinedDiamond] =
        [
            "#.....#.",
            ".#...#..",
            "..#.#...",
            "...#....",
            "..#.#...",
            ".#...#..",
            "#.....#.",
            ".......#"
        ],
        [HatchStyle.SolidDiamond] =
        [
            "...#....",
            "..###...",
            ".#####..",
            "#######.",
            ".#####..",
            "..###...",
            "...#....",
            "........"
        ]
    };

    public static IEnumerable<TheoryDataRow<string>> HatchStyleNames_TestData()
    {
        foreach (string name in Enum.GetNames<HatchStyle>())
        {
            yield return new(name);
        }
    }

    [Theory]
    [MemberData(nameof(HatchStyleNames_TestData))]
    public void Ctor_EveryHatchStyle_RoundTripsStyleAndTranslucentColors(string hatchStyleName)
    {
        // Every named style, including the Min, Max and LargeGrid aliases, is accepted and
        // reported back as its underlying value; translucent colors keep their exact ARGB values.
        HatchStyle hatchStyle = Enum.Parse<HatchStyle>(hatchStyleName);
        Color foreColor = Color.FromArgb(128, 200, 30, 40);
        Color backColor = Color.FromArgb(0, 20, 60, 220);

        using HatchBrush brush = new(hatchStyle, foreColor, backColor);
        Assert.Equal(hatchStyle, brush.HatchStyle);
        Assert.Equal(foreColor.ToArgb(), brush.ForegroundColor.ToArgb());
        Assert.Equal(backColor.ToArgb(), brush.BackgroundColor.ToArgb());

        using HatchBrush defaultBackBrush = new(hatchStyle, foreColor);
        Assert.Equal(hatchStyle, defaultBackBrush.HatchStyle);
        Assert.Equal(foreColor.ToArgb(), defaultBackBrush.ForegroundColor.ToArgb());
        Assert.Equal(Color.Black.ToArgb(), defaultBackBrush.BackgroundColor.ToArgb());
    }

    [Fact]
    public void HatchStyle_Aliases_MapToExpectedStyles()
    {
        // The alias names must keep pointing at the styles that render their patterns.
        Assert.Equal(HatchStyle.Horizontal, HatchStyle.Min);
        Assert.Equal(HatchStyle.Cross, HatchStyle.LargeGrid);
        Assert.Equal(HatchStyle.LargeGrid, HatchStyle.Max);
        Assert.Equal(53, Enum.GetValues<HatchStyle>().Distinct().Count());
        Assert.Equal(Enum.GetValues<HatchStyle>().Distinct().Order(), s_expectedTiles.Keys.Order());
    }

    [Theory]
    [MemberData(nameof(HatchStyleNames_TestData))]
    public void FillRectangle_EveryHatchStyle_RendersExpectedTile(string hatchStyleName)
    {
        // Each style fills a surface with its documented 8x8 pattern, repeated across the
        // surface from a pinned rendering origin, using both constructor overloads.
        HatchStyle hatchStyle = Enum.Parse<HatchStyle>(hatchStyleName);
        string[] expectedTile = s_expectedTiles[hatchStyle];

        using HatchBrush brush = new(hatchStyle, s_foreColor, s_backColor);
        using Bitmap image = Render(brush, Point.Empty, TileSize * 2);
        VerifyTile(image, expectedTile, s_foreColor, s_backColor);

        using HatchBrush defaultBackBrush = new(hatchStyle, s_foreColor);
        using Bitmap defaultBackImage = Render(defaultBackBrush, Point.Empty, TileSize * 2);
        VerifyTile(defaultBackImage, expectedTile, s_foreColor, Color.Black);
    }

    [Theory]
    [MemberData(nameof(HatchStyleNames_TestData))]
    public void FillRectangle_RenderingOriginOffset_ShiftsPattern(string hatchStyleName)
    {
        // Moving the rendering origin translates the hatch pattern by the same offset
        // (modulo the tile size) rather than changing the pattern itself.
        HatchStyle hatchStyle = Enum.Parse<HatchStyle>(hatchStyleName);
        using HatchBrush brush = new(hatchStyle, s_foreColor, s_backColor);
        using Bitmap reference = Render(brush, Point.Empty, TileSize);

        foreach (Point origin in (Point[])[new(3, 5), new(-2, -7), new(TileSize, -TileSize)])
        {
            using Bitmap image = Render(brush, origin, TileSize * 2);
            for (int y = 0; y < image.Height; y++)
            {
                for (int x = 0; x < image.Width; x++)
                {
                    int expected = reference.GetPixel(Modulo(x - origin.X), Modulo(y - origin.Y)).ToArgb();
                    Assert.True(
                        expected == image.GetPixel(x, y).ToArgb(),
                        $"{hatchStyle} at origin {origin}: pixel ({x}, {y}) does not match the shifted pattern.");
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(HatchStyleNames_TestData))]
    public void FillRectangle_EveryHatchStyle_TranslucentColorsKeepPatternAlpha(string hatchStyleName)
    {
        // Every style keeps the alpha of its translucent foreground and background colors in the
        // rendered pattern; antialiased diagonal pixels blend the two alphas by their line weight.
        HatchStyle hatchStyle = Enum.Parse<HatchStyle>(hatchStyleName);
        Color foreColor = Color.FromArgb(128, s_foreColor);
        Color backColor = Color.FromArgb(64, s_backColor);
        string[] expectedTile = s_expectedTiles[hatchStyle];

        using HatchBrush brush = new(hatchStyle, foreColor, backColor);
        using Bitmap image = Render(brush, Point.Empty, TileSize * 2, CompositingMode.SourceCopy);

        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                Color actual = image.GetPixel(x, y);
                switch (expectedTile[y % TileSize][x % TileSize])
                {
                    case '#':
                        VerifyTranslucentColor(foreColor, actual, x, y);
                        break;
                    case '.':
                        VerifyTranslucentColor(backColor, actual, x, y);
                        break;
                    case '*':
                        VerifyTranslucentBlend(foreColor, backColor, LineCenterForeWeight, actual, x, y);
                        break;
                    default:
                        VerifyTranslucentBlend(foreColor, backColor, LineEdgeForeWeight, actual, x, y);
                        break;
                }
            }
        }

        static void VerifyTranslucentColor(Color expected, Color actual, int x, int y)
        {
            // Color channels only lose the precision of GDI+'s premultiplied intermediate format.
            int tolerance = (int)Math.Ceiling(255.0 / expected.A);
            Assert.True(expected.A == actual.A, $"Pixel ({x}, {y}) should have alpha {expected.A} but was {actual}.");
            Assert.InRange(actual.R, expected.R - tolerance, expected.R + tolerance);
            Assert.InRange(actual.G, expected.G - tolerance, expected.G + tolerance);
            Assert.InRange(actual.B, expected.B - tolerance, expected.B + tolerance);
        }

        static void VerifyTranslucentBlend(Color foreColor, Color backColor, int foreWeight, Color actual, int x, int y)
        {
            // GDI+ blends antialiased pixels in premultiplied ARGB, so the stored color is the
            // weighted premultiplied average divided by the blended alpha.
            double alpha = (foreColor.A * foreWeight + backColor.A * (255.0 - foreWeight)) / 255.0;
            Assert.True(Math.Abs(actual.A - alpha) <= 2, $"Pixel ({x}, {y}) should have alpha near {alpha:F1} but was {actual}.");

            int tolerance = (int)Math.Ceiling(255.0 / alpha) + 2;
            Assert.InRange(actual.R, Expected(foreColor.R, backColor.R) - tolerance, Expected(foreColor.R, backColor.R) + tolerance);
            Assert.InRange(actual.G, Expected(foreColor.G, backColor.G) - tolerance, Expected(foreColor.G, backColor.G) + tolerance);
            Assert.InRange(actual.B, Expected(foreColor.B, backColor.B) - tolerance, Expected(foreColor.B, backColor.B) + tolerance);

            int Expected(int foreValue, int backValue)
                => (int)Math.Round((foreValue * foreColor.A * foreWeight + backValue * backColor.A * (255.0 - foreWeight)) / 255.0 / alpha);
        }
    }

    public static IEnumerable<TheoryDataRow<int, int>> TranslucentColors_TestData()
    {
        yield return new(255, 128);
        yield return new(128, 64);
        yield return new(64, 192);
        yield return new(0, 255);
        yield return new(255, 0);
        yield return new(0, 0);
    }

    [Theory]
    [MemberData(nameof(TranslucentColors_TestData))]
    public void FillRectangle_TranslucentColors_SourceCopyKeepsAlpha(int foreAlpha, int backAlpha)
    {
        // Copying translucent hatch colors onto a surface keeps each color's alpha; color
        // channels only lose the precision of GDI+'s premultiplied intermediate format.
        Color foreColor = Color.FromArgb(foreAlpha, s_foreColor);
        Color backColor = Color.FromArgb(backAlpha, s_backColor);
        using HatchBrush brush = new(HatchStyle.Horizontal, foreColor, backColor);
        using Bitmap image = Render(brush, Point.Empty, TileSize, CompositingMode.SourceCopy, Color.White);

        for (int x = 0; x < TileSize; x++)
        {
            VerifyCopiedColor(foreColor, image.GetPixel(x, 0));
            for (int y = 1; y < TileSize; y++)
            {
                VerifyCopiedColor(backColor, image.GetPixel(x, y));
            }
        }

        static void VerifyCopiedColor(Color expected, Color actual)
        {
            Assert.Equal(expected.A, actual.A);
            if (expected.A == 0)
            {
                Assert.Equal(0, actual.ToArgb());
                return;
            }

            int tolerance = (int)Math.Ceiling(255.0 / expected.A);
            Assert.InRange(actual.R, expected.R - tolerance, expected.R + tolerance);
            Assert.InRange(actual.G, expected.G - tolerance, expected.G + tolerance);
            Assert.InRange(actual.B, expected.B - tolerance, expected.B + tolerance);
        }
    }

    [Theory]
    [MemberData(nameof(TranslucentColors_TestData))]
    public void FillRectangle_TranslucentColors_BlendsOverOpaqueSurface(int foreAlpha, int backAlpha)
    {
        // Drawing translucent hatch colors over an opaque white surface alpha-blends each
        // pattern pixel with the surface; fully transparent colors leave the surface unchanged.
        Color foreColor = Color.FromArgb(foreAlpha, s_foreColor);
        Color backColor = Color.FromArgb(backAlpha, s_backColor);
        using HatchBrush brush = new(HatchStyle.Horizontal, foreColor, backColor);
        using Bitmap image = Render(brush, Point.Empty, TileSize, CompositingMode.SourceOver, Color.White);

        for (int x = 0; x < TileSize; x++)
        {
            VerifyBlendedColor(foreColor, image.GetPixel(x, 0));
            for (int y = 1; y < TileSize; y++)
            {
                VerifyBlendedColor(backColor, image.GetPixel(x, y));
            }
        }

        static void VerifyBlendedColor(Color source, Color actual)
        {
            Assert.Equal(255, actual.A);
            Assert.InRange(actual.R, BlendOverWhite(source.R, source.A) - 1, BlendOverWhite(source.R, source.A) + 1);
            Assert.InRange(actual.G, BlendOverWhite(source.G, source.A) - 1, BlendOverWhite(source.G, source.A) + 1);
            Assert.InRange(actual.B, BlendOverWhite(source.B, source.A) - 1, BlendOverWhite(source.B, source.A) + 1);
        }

        static int BlendOverWhite(int channel, int alpha) => (int)Math.Round((channel * alpha + 255.0 * (255 - alpha)) / 255.0);
    }

    [Theory]
    [MemberData(nameof(HatchStyleNames_TestData))]
    public void Clone_EveryHatchStyle_SurvivesDisposingOriginal(string hatchStyleName)
    {
        // A clone owns its own native brush: it keeps the style, colors and rendered pattern
        // after the original brush is disposed.
        HatchStyle hatchStyle = Enum.Parse<HatchStyle>(hatchStyleName);
        HatchBrush brush = new(hatchStyle, s_foreColor, s_backColor);
        using HatchBrush clone = Assert.IsType<HatchBrush>(brush.Clone());
        brush.Dispose();

        Assert.Equal(hatchStyle, clone.HatchStyle);
        Assert.Equal(s_foreColor.ToArgb(), clone.ForegroundColor.ToArgb());
        Assert.Equal(s_backColor.ToArgb(), clone.BackgroundColor.ToArgb());

        using Bitmap image = Render(clone, Point.Empty, TileSize * 2);
        VerifyTile(image, s_expectedTiles[hatchStyle], s_foreColor, s_backColor);
    }

    [Fact]
    public void FillRectangle_DisposedBrush_ThrowsArgumentException()
    {
        // Filling with a disposed hatch brush fails instead of painting the surface.
        HatchBrush brush = new(HatchStyle.Cross, s_foreColor, s_backColor);
        brush.Dispose();

        using Bitmap image = new(TileSize, TileSize, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(image);
        AssertExtensions.Throws<ArgumentException>(null, () => graphics.FillRectangle(brush, 0, 0, TileSize, TileSize));
        Assert.Equal(0, image.GetPixel(0, 0).ToArgb());
    }

    private static Bitmap Render(
        Brush brush,
        Point renderingOrigin,
        int size,
        CompositingMode compositingMode = CompositingMode.SourceOver,
        Color? clearColor = null)
    {
        Bitmap image = new(size, size, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(image);
        if (clearColor is { } color)
        {
            graphics.Clear(color);
        }

        graphics.CompositingMode = compositingMode;
        graphics.RenderingOrigin = renderingOrigin;
        graphics.FillRectangle(brush, 0, 0, size, size);
        return image;
    }

    private static void VerifyTile(Bitmap image, string[] expectedTile, Color foreColor, Color backColor)
    {
        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                Color actual = image.GetPixel(x, y);
                char expected = expectedTile[y % TileSize][x % TileSize];
                switch (expected)
                {
                    case '#':
                        Assert.True(foreColor.ToArgb() == actual.ToArgb(), $"Pixel ({x}, {y}) should be the foreground color but was {actual}.");
                        break;
                    case '.':
                        Assert.True(backColor.ToArgb() == actual.ToArgb(), $"Pixel ({x}, {y}) should be the background color but was {actual}.");
                        break;
                    case '*':
                        VerifyOpaqueBlend(actual, foreColor, backColor, LineCenterForeWeight, x, y);
                        break;
                    default:
                        Assert.Equal('+', expected);
                        VerifyOpaqueBlend(actual, foreColor, backColor, LineEdgeForeWeight, x, y);
                        break;
                }
            }
        }
    }

    private static void VerifyOpaqueBlend(Color actual, Color foreColor, Color backColor, int foreWeight, int x, int y)
    {
        // Antialiased pixels may differ from the exact weighted average by GDI+ rounding.
        const int Tolerance = 3;
        Assert.True(actual.A == 255, $"Pixel ({x}, {y}) should be opaque but was {actual}.");
        Assert.InRange(actual.R, Blend(foreColor.R, backColor.R, foreWeight) - Tolerance, Blend(foreColor.R, backColor.R, foreWeight) + Tolerance);
        Assert.InRange(actual.G, Blend(foreColor.G, backColor.G, foreWeight) - Tolerance, Blend(foreColor.G, backColor.G, foreWeight) + Tolerance);
        Assert.InRange(actual.B, Blend(foreColor.B, backColor.B, foreWeight) - Tolerance, Blend(foreColor.B, backColor.B, foreWeight) + Tolerance);
    }

    private static int Blend(int foreValue, int backValue, int foreWeight)
        => (int)Math.Round((foreValue * foreWeight + backValue * (255.0 - foreWeight)) / 255.0);

    private static int Modulo(int value) => ((value % TileSize) + TileSize) % TileSize;
}
