// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;

namespace System.Windows.Forms.Tests;

public class DataGridViewAdvancedBorderStyleTests
{
    // Scenario: A new standalone border style applies None uniformly to every side.
    [Fact]
    public void DataGridViewAdvancedBorderStyle_Ctor_Default()
    {
        DataGridViewAdvancedBorderStyle style = new();

        Assert.Equal(DataGridViewAdvancedCellBorderStyle.None, style.All);
        Assert.Equal(DataGridViewAdvancedCellBorderStyle.None, style.Left);
        Assert.Equal(DataGridViewAdvancedCellBorderStyle.None, style.Right);
        Assert.Equal(DataGridViewAdvancedCellBorderStyle.None, style.Top);
        Assert.Equal(DataGridViewAdvancedCellBorderStyle.None, style.Bottom);
    }

    // Scenario: Setting All to any concrete style is reflected by every side of a standalone style,
    // including the double and partial styles that only grid-owned styles may restrict.
    [Theory]
    [InlineData(DataGridViewAdvancedCellBorderStyle.None)]
    [InlineData(DataGridViewAdvancedCellBorderStyle.Single)]
    [InlineData(DataGridViewAdvancedCellBorderStyle.Inset)]
    [InlineData(DataGridViewAdvancedCellBorderStyle.InsetDouble)]
    [InlineData(DataGridViewAdvancedCellBorderStyle.Outset)]
    [InlineData(DataGridViewAdvancedCellBorderStyle.OutsetDouble)]
    [InlineData(DataGridViewAdvancedCellBorderStyle.OutsetPartial)]
    public void DataGridViewAdvancedBorderStyle_All_Set_AppliesToEverySide(DataGridViewAdvancedCellBorderStyle value)
    {
        DataGridViewAdvancedBorderStyle style = new()
        {
            All = value
        };

        Assert.Equal(value, style.All);
        Assert.Equal(value, style.Left);
        Assert.Equal(value, style.Right);
        Assert.Equal(value, style.Top);
        Assert.Equal(value, style.Bottom);
    }

    // Scenario: NotSet describes mixed sides and cannot be assigned to All or to any single side.
    [Fact]
    public void DataGridViewAdvancedBorderStyle_SetNotSet_ThrowsArgumentException()
    {
        DataGridViewAdvancedBorderStyle style = new()
        {
            All = DataGridViewAdvancedCellBorderStyle.Single
        };

        Assert.Throws<ArgumentException>(() => style.All = DataGridViewAdvancedCellBorderStyle.NotSet);
        Assert.Throws<ArgumentException>(() => style.Left = DataGridViewAdvancedCellBorderStyle.NotSet);
        Assert.Throws<ArgumentException>(() => style.Right = DataGridViewAdvancedCellBorderStyle.NotSet);
        Assert.Throws<ArgumentException>(() => style.Top = DataGridViewAdvancedCellBorderStyle.NotSet);
        Assert.Throws<ArgumentException>(() => style.Bottom = DataGridViewAdvancedCellBorderStyle.NotSet);

        Assert.Equal(DataGridViewAdvancedCellBorderStyle.Single, style.All);
    }

    // Scenario: Values outside the enumeration are rejected by All and every side without changing the style.
    [Theory]
    [InlineData((DataGridViewAdvancedCellBorderStyle)(-1))]
    [InlineData((DataGridViewAdvancedCellBorderStyle)8)]
    public void DataGridViewAdvancedBorderStyle_SetInvalidEnum_ThrowsInvalidEnumArgumentException(DataGridViewAdvancedCellBorderStyle value)
    {
        DataGridViewAdvancedBorderStyle style = new();

        Assert.Throws<InvalidEnumArgumentException>("value", () => style.All = value);
        Assert.Throws<InvalidEnumArgumentException>("value", () => style.Left = value);
        Assert.Throws<InvalidEnumArgumentException>("value", () => style.Right = value);
        Assert.Throws<InvalidEnumArgumentException>("value", () => style.Top = value);
        Assert.Throws<InvalidEnumArgumentException>("value", () => style.Bottom = value);

        Assert.Equal(DataGridViewAdvancedCellBorderStyle.None, style.All);
    }

    // Scenario: Changing one side of a uniform style switches All to NotSet and leaves the other sides
    // at the previous uniform value.
    [Fact]
    public void DataGridViewAdvancedBorderStyle_SetSingleSide_SwitchesAllToNotSet()
    {
        DataGridViewAdvancedBorderStyle style = new()
        {
            All = DataGridViewAdvancedCellBorderStyle.Single,
            Left = DataGridViewAdvancedCellBorderStyle.Inset
        };

        Assert.Equal(DataGridViewAdvancedCellBorderStyle.NotSet, style.All);
        Assert.Equal(DataGridViewAdvancedCellBorderStyle.Inset, style.Left);
        Assert.Equal(DataGridViewAdvancedCellBorderStyle.Single, style.Right);
        Assert.Equal(DataGridViewAdvancedCellBorderStyle.Single, style.Top);
        Assert.Equal(DataGridViewAdvancedCellBorderStyle.Single, style.Bottom);

        // Restoring uniformity through All brings the style back to a single value.
        style.All = DataGridViewAdvancedCellBorderStyle.Outset;
        Assert.Equal(DataGridViewAdvancedCellBorderStyle.Outset, style.All);
        Assert.Equal(DataGridViewAdvancedCellBorderStyle.Outset, style.Left);
    }

    // Scenario: Assigning a side the value it already has keeps the style uniform.
    [Fact]
    public void DataGridViewAdvancedBorderStyle_SetSideToCurrentValue_KeepsAll()
    {
        DataGridViewAdvancedBorderStyle style = new()
        {
            All = DataGridViewAdvancedCellBorderStyle.Single,
            Left = DataGridViewAdvancedCellBorderStyle.Single,
            Right = DataGridViewAdvancedCellBorderStyle.Single,
            Top = DataGridViewAdvancedCellBorderStyle.Single,
            Bottom = DataGridViewAdvancedCellBorderStyle.Single
        };

        Assert.Equal(DataGridViewAdvancedCellBorderStyle.Single, style.All);
    }

    // Scenario: When a uniform OutsetDouble style is split by changing one side, the right and bottom
    // sides that are not explicitly changed are demoted to Outset because a doubled outset border is
    // only drawn on the top/left edges; the edited side takes the new value.
    [Theory]
    [InlineData("Left", DataGridViewAdvancedCellBorderStyle.Single, DataGridViewAdvancedCellBorderStyle.Outset, DataGridViewAdvancedCellBorderStyle.OutsetDouble, DataGridViewAdvancedCellBorderStyle.Outset)]
    [InlineData("Right", DataGridViewAdvancedCellBorderStyle.OutsetDouble, DataGridViewAdvancedCellBorderStyle.Single, DataGridViewAdvancedCellBorderStyle.OutsetDouble, DataGridViewAdvancedCellBorderStyle.Outset)]
    [InlineData("Top", DataGridViewAdvancedCellBorderStyle.OutsetDouble, DataGridViewAdvancedCellBorderStyle.Outset, DataGridViewAdvancedCellBorderStyle.Single, DataGridViewAdvancedCellBorderStyle.Outset)]
    [InlineData("Bottom", DataGridViewAdvancedCellBorderStyle.OutsetDouble, DataGridViewAdvancedCellBorderStyle.Outset, DataGridViewAdvancedCellBorderStyle.OutsetDouble, DataGridViewAdvancedCellBorderStyle.Single)]
    public void DataGridViewAdvancedBorderStyle_SplitOutsetDouble_DemotesRightAndBottom(
        string side,
        DataGridViewAdvancedCellBorderStyle expectedLeft,
        DataGridViewAdvancedCellBorderStyle expectedRight,
        DataGridViewAdvancedCellBorderStyle expectedTop,
        DataGridViewAdvancedCellBorderStyle expectedBottom)
    {
        DataGridViewAdvancedBorderStyle style = new()
        {
            All = DataGridViewAdvancedCellBorderStyle.OutsetDouble
        };

        switch (side)
        {
            case "Left":
                style.Left = DataGridViewAdvancedCellBorderStyle.Single;
                break;
            case "Right":
                style.Right = DataGridViewAdvancedCellBorderStyle.Single;
                break;
            case "Top":
                style.Top = DataGridViewAdvancedCellBorderStyle.Single;
                break;
            case "Bottom":
                style.Bottom = DataGridViewAdvancedCellBorderStyle.Single;
                break;
        }

        Assert.Equal(DataGridViewAdvancedCellBorderStyle.NotSet, style.All);
        Assert.Equal(expectedLeft, style.Left);
        Assert.Equal(expectedRight, style.Right);
        Assert.Equal(expectedTop, style.Top);
        Assert.Equal(expectedBottom, style.Bottom);
    }

    // Scenario: Equality compares the uniform flag and every side, so a style built side-by-side is not
    // equal to a uniform style with the same side values, while matching styles share a hash code.
    [Fact]
    public void DataGridViewAdvancedBorderStyle_Equals_ComparesUniformityAndSides()
    {
        DataGridViewAdvancedBorderStyle uniform1 = new() { All = DataGridViewAdvancedCellBorderStyle.Single };
        DataGridViewAdvancedBorderStyle uniform2 = new() { All = DataGridViewAdvancedCellBorderStyle.Single };
        DataGridViewAdvancedBorderStyle mixed = new()
        {
            Left = DataGridViewAdvancedCellBorderStyle.Single,
            Right = DataGridViewAdvancedCellBorderStyle.Single,
            Top = DataGridViewAdvancedCellBorderStyle.Single,
            Bottom = DataGridViewAdvancedCellBorderStyle.Single
        };
        DataGridViewAdvancedBorderStyle different = new() { All = DataGridViewAdvancedCellBorderStyle.Inset };

        Assert.True(uniform1.Equals(uniform2));
        Assert.Equal(uniform1.GetHashCode(), uniform2.GetHashCode());
        Assert.False(uniform1.Equals(mixed));
        Assert.False(uniform1.Equals(different));
        Assert.False(uniform1.Equals(null));
        Assert.False(uniform1.Equals(DataGridViewAdvancedCellBorderStyle.Single));
    }

    // Scenario: Two non-uniform styles that differ on exactly one side are not equal, so every side
    // takes part in the comparison.
    [Theory]
    [InlineData("Left")]
    [InlineData("Right")]
    [InlineData("Top")]
    [InlineData("Bottom")]
    public void DataGridViewAdvancedBorderStyle_Equals_DifferentSingleSide_ReturnsFalse(string side)
    {
        static DataGridViewAdvancedBorderStyle CreateMixed() => new()
        {
            Left = DataGridViewAdvancedCellBorderStyle.Single,
            Right = DataGridViewAdvancedCellBorderStyle.Inset,
            Top = DataGridViewAdvancedCellBorderStyle.Outset,
            Bottom = DataGridViewAdvancedCellBorderStyle.None
        };

        DataGridViewAdvancedBorderStyle style1 = CreateMixed();
        DataGridViewAdvancedBorderStyle style2 = CreateMixed();
        Assert.True(style1.Equals(style2));

        switch (side)
        {
            case "Left":
                style2.Left = DataGridViewAdvancedCellBorderStyle.OutsetPartial;
                break;
            case "Right":
                style2.Right = DataGridViewAdvancedCellBorderStyle.OutsetPartial;
                break;
            case "Top":
                style2.Top = DataGridViewAdvancedCellBorderStyle.OutsetPartial;
                break;
            case "Bottom":
                style2.Bottom = DataGridViewAdvancedCellBorderStyle.OutsetPartial;
                break;
        }

        Assert.Equal(DataGridViewAdvancedCellBorderStyle.NotSet, style2.All);
        Assert.False(style1.Equals(style2));
        Assert.False(style2.Equals(style1));
    }

    // Scenario: ToString describes the uniform value and each side.
    [Fact]
    public void DataGridViewAdvancedBorderStyle_ToString_DescribesSides()
    {
        DataGridViewAdvancedBorderStyle style = new()
        {
            All = DataGridViewAdvancedCellBorderStyle.Single,
            Top = DataGridViewAdvancedCellBorderStyle.Inset
        };

        Assert.Equal(
            "DataGridViewAdvancedBorderStyle { All=NotSet, Left=Single, Right=Single, Top=Inset, Bottom=Single }",
            style.ToString());
    }

    // Scenario: A clone has the same sides as the source and can be changed independently.
    [Fact]
    public void DataGridViewAdvancedBorderStyle_Clone_ReturnsIndependentCopy()
    {
        DataGridViewAdvancedBorderStyle source = new()
        {
            All = DataGridViewAdvancedCellBorderStyle.Outset,
            Bottom = DataGridViewAdvancedCellBorderStyle.Inset
        };

        DataGridViewAdvancedBorderStyle clone = (DataGridViewAdvancedBorderStyle)((ICloneable)source).Clone();

        Assert.NotSame(source, clone);
        Assert.Equal(source, clone);

        clone.Top = DataGridViewAdvancedCellBorderStyle.Single;

        Assert.Equal(DataGridViewAdvancedCellBorderStyle.Single, clone.Top);
        Assert.Equal(DataGridViewAdvancedCellBorderStyle.Outset, source.Top);
        Assert.NotEqual(source, clone);
    }

    // Scenario: Cloning a grid's cell border style keeps the grid's validation rules (banned uniform
    // styles and direction-dependent double sides) without notifying the grid of the clone's changes.
    [WinFormsFact]
    public void DataGridViewAdvancedBorderStyle_CloneOfGridCellStyle_KeepsValidationWithoutNotifyingGrid()
    {
        using DataGridView dataGridView = new();
        int callCount = 0;
        dataGridView.CellBorderStyleChanged += (sender, e) => callCount++;

        DataGridViewAdvancedBorderStyle clone = (DataGridViewAdvancedBorderStyle)((ICloneable)dataGridView.AdvancedCellBorderStyle).Clone();

        Assert.Throws<ArgumentException>(() => clone.All = DataGridViewAdvancedCellBorderStyle.OutsetDouble);
        Assert.Throws<ArgumentException>(() => clone.Right = DataGridViewAdvancedCellBorderStyle.InsetDouble);

        clone.All = DataGridViewAdvancedCellBorderStyle.Inset;

        Assert.Equal(DataGridViewAdvancedCellBorderStyle.Inset, clone.All);
        Assert.Equal(DataGridViewCellBorderStyle.Single, dataGridView.CellBorderStyle);
        Assert.Equal(0, callCount);
    }
}
