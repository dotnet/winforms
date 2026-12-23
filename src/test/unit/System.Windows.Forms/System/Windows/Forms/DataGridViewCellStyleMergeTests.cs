// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Globalization;

namespace System.Windows.Forms.Tests;

public class DataGridViewCellStyleMergeTests
{
    [Fact]
    public void DataGridViewCellStyle_ApplyStyle_PartialSource_OverwritesOnlySpecifiedValues()
    {
        // Applying a style that sets only a few values must overwrite exactly those values and
        // leave every unspecified value of the target style untouched.
        using Font font = new(FontFamily.GenericSansSerif, 9);
        NumberFormatInfo formatProvider = new();
        DataGridViewCellStyle style = new()
        {
            Alignment = DataGridViewContentAlignment.BottomCenter,
            BackColor = Color.Red,
            DataSourceNullValue = "dbNull",
            Font = font,
            ForeColor = Color.Blue,
            Format = "C",
            FormatProvider = formatProvider,
            NullValue = "null",
            Padding = new Padding(1, 2, 3, 4),
            SelectionBackColor = Color.Green,
            SelectionForeColor = Color.Yellow,
            SortGlyphColor = Color.Orange,
            Tag = "tag",
            WrapMode = DataGridViewTriState.True
        };
        DataGridViewCellStyle source = new()
        {
            BackColor = Color.Black,
            Format = "N2",
            Padding = new Padding(5),
            SortGlyphColor = Color.Purple,
            WrapMode = DataGridViewTriState.False
        };

        style.ApplyStyle(source);

        style.BackColor.Should().Be(Color.Black);
        style.Format.Should().Be("N2");
        style.Padding.Should().Be(new Padding(5));
        style.SortGlyphColor.Should().Be(Color.Purple);
        style.WrapMode.Should().Be(DataGridViewTriState.False);

        style.Alignment.Should().Be(DataGridViewContentAlignment.BottomCenter);
        style.DataSourceNullValue.Should().Be("dbNull");
        style.Font.Should().BeSameAs(font);
        style.ForeColor.Should().Be(Color.Blue);
        style.FormatProvider.Should().BeSameAs(formatProvider);
        style.NullValue.Should().Be("null");
        style.SelectionBackColor.Should().Be(Color.Green);
        style.SelectionForeColor.Should().Be(Color.Yellow);
        style.Tag.Should().Be("tag");
        style.Scope.Should().Be(DataGridViewCellStyleScopes.None);

        // The source style itself is never modified by the merge.
        source.ForeColor.Should().Be(Color.Empty);
        source.NullValue.Should().Be(string.Empty);
    }

    [Fact]
    public void DataGridViewCellStyle_ApplyStyle_ExplicitNullValues_AreTreatedAsSpecified()
    {
        // Explicitly setting NullValue or DataSourceNullValue to null is a deliberate choice, unlike
        // leaving them at their defaults, so the merge must carry the null into the target style.
        DataGridViewCellStyle style = new()
        {
            DataSourceNullValue = "dbNull",
            NullValue = "null"
        };
        DataGridViewCellStyle source = new()
        {
            DataSourceNullValue = null,
            NullValue = null
        };

        source.IsNullValueDefault.Should().BeFalse();
        source.IsDataSourceNullValueDefault.Should().BeFalse();

        style.ApplyStyle(source);

        style.NullValue.Should().BeNull();
        style.DataSourceNullValue.Should().BeNull();
    }

    [Fact]
    public void DataGridViewCellStyle_ApplyStyle_DefaultSource_KeepsSortGlyphColor()
    {
        // An unspecified (empty) sort glyph color in the source must not clear the target's color.
        DataGridViewCellStyle style = new() { SortGlyphColor = Color.Orange };

        style.ApplyStyle(new DataGridViewCellStyle());

        style.SortGlyphColor.Should().Be(Color.Orange);
    }

    [Fact]
    public void DataGridViewCellStyle_Clone_CopiesSortGlyphColorIntoIndependentStyle()
    {
        // Cloning copies the sort glyph color, and changing it on the clone leaves the original intact.
        DataGridViewCellStyle source = new() { SortGlyphColor = Color.Orange };

        DataGridViewCellStyle clone = source.Clone();
        clone.SortGlyphColor.Should().Be(Color.Orange);
        clone.Should().Be(source);

        clone.SortGlyphColor = Color.Purple;
        source.SortGlyphColor.Should().Be(Color.Orange);
        clone.Should().NotBe(source);
    }

    [WinFormsFact]
    public void DataGridViewCellStyle_Clone_GridDefaultStyle_ReturnsDetachedStyleWithNoScope()
    {
        // A style cloned from a grid's default cell style keeps its values but is not tied to the
        // grid, so editing the clone does not change the grid's style.
        using DataGridView dataGridView = new();
        dataGridView.DefaultCellStyle.BackColor = Color.Red;
        DataGridViewCellStyle gridStyle = dataGridView.DefaultCellStyle;
        gridStyle.Scope.Should().Be(DataGridViewCellStyleScopes.DataGridView);

        DataGridViewCellStyle clone = gridStyle.Clone();

        clone.Scope.Should().Be(DataGridViewCellStyleScopes.None);
        clone.BackColor.Should().Be(Color.Red);
        ((DataGridView?)gridStyle.TestAccessor.Dynamic._dataGridView).Should().BeSameAs(dataGridView);
        ((DataGridView?)clone.TestAccessor.Dynamic._dataGridView).Should().BeNull();

        clone.BackColor = Color.Blue;
        dataGridView.DefaultCellStyle.BackColor.Should().Be(Color.Red);
    }
}
