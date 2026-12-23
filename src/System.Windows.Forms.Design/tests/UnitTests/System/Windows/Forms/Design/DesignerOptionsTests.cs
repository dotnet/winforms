// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Drawing;

namespace System.Windows.Forms.Design.Tests;

public class DesignerOptionsTests
{
    [Fact]
    public void DesignerOptions_Ctor_Default()
    {
        DesignerOptions options = new();
        Assert.True(options.EnableInSituEditing);
        Assert.Equal(new Size(8, 8), options.GridSize);
        Assert.True(options.ObjectBoundSmartTagAutoShow);
        Assert.True(options.ShowGrid);
        Assert.True(options.SnapToGrid);
        Assert.False(options.UseOptimizedCodeGeneration);
        Assert.False(options.UseSmartTags);
        Assert.False(options.UseSnapLines);
    }

    [Theory]
    [BoolData]
    public void DesignerOptions_EnableInSituEditing_Set_GetReturnsExpected(bool value)
    {
        DesignerOptions options = new()
        {
            EnableInSituEditing = value
        };
        Assert.Equal(value, options.EnableInSituEditing);

        // Set same.
        options.EnableInSituEditing = value;
        Assert.Equal(value, options.EnableInSituEditing);

        // Set different.
        options.EnableInSituEditing = !value;
        Assert.Equal(!value, options.EnableInSituEditing);
    }

    public static IEnumerable<TheoryDataRow<Size, Size>> GridSize_Set_TestData()
    {
        yield return new(new Size(0, 0), new Size(2, 2));
        yield return new(new Size(0, 2), new Size(2, 2));
        yield return new(new Size(2, 0), new Size(2, 2));
        yield return new(new Size(2, 2), new Size(2, 2));
        yield return new(new Size(200, 200), new Size(200, 200));
        yield return new(new Size(201, 200), new Size(200, 200));
        yield return new(new Size(200, 201), new Size(200, 200));
        yield return new(new Size(1, 1), new Size(2, 2));
        yield return new(new Size(3, 3), new Size(3, 3));
        yield return new(new Size(8, 8), new Size(8, 8));
        yield return new(new Size(199, 199), new Size(199, 199));
        yield return new(new Size(1, 50), new Size(2, 50));
        yield return new(new Size(50, 1), new Size(50, 2));
        yield return new(new Size(201, 50), new Size(200, 50));
        yield return new(new Size(50, 201), new Size(50, 200));
        yield return new(new Size(0, 201), new Size(2, 200));
        yield return new(new Size(201, 0), new Size(200, 2));
        yield return new(new Size(-1, -1), new Size(2, 2));
        yield return new(new Size(int.MinValue, int.MaxValue), new Size(2, 200));
        yield return new(new Size(int.MaxValue, int.MinValue), new Size(200, 2));
    }

    // Scenario: each grid dimension is clamped independently to the 2..200 range, so values just
    // outside a bound snap to it, values inside are kept, and the other dimension is unaffected.
    [Theory]
    [MemberData(nameof(GridSize_Set_TestData))]
    public void DesignerOptions_GridSize_Set_GetReturnsExpected(Size value, Size expected)
    {
        DesignerOptions options = new()
        {
            GridSize = value
        };
        Assert.Equal(expected, options.GridSize);

        // Set same.
        options.GridSize = value;
        Assert.Equal(expected, options.GridSize);
    }

    // Scenario: clamping depends only on the incoming value, so an out-of-range size replaces a
    // previously valid size with the clamped bounds and a later valid size is stored unchanged.
    [Fact]
    public void DesignerOptions_GridSize_SetAfterPreviousValue_ClampsIncomingValueOnly()
    {
        DesignerOptions options = new()
        {
            GridSize = new Size(50, 60)
        };
        Assert.Equal(new Size(50, 60), options.GridSize);

        options.GridSize = new Size(300, -5);
        Assert.Equal(new Size(200, 2), options.GridSize);

        options.GridSize = new Size(10, 20);
        Assert.Equal(new Size(10, 20), options.GridSize);
    }

    // Scenario: defaults belong to each instance, so changing every option on one instance neither
    // alters the defaults of a newly created instance nor is reset by creating it.
    [Fact]
    public void DesignerOptions_Ctor_DefaultsAreNotSharedBetweenInstances()
    {
        DesignerOptions changed = new()
        {
            EnableInSituEditing = false,
            GridSize = new Size(20, 30),
            ObjectBoundSmartTagAutoShow = false,
            ShowGrid = false,
            SnapToGrid = false,
            UseOptimizedCodeGeneration = true,
            UseSmartTags = true,
            UseSnapLines = true
        };

        DesignerOptions options = new();
        Assert.True(options.EnableInSituEditing);
        Assert.Equal(new Size(8, 8), options.GridSize);
        Assert.True(options.ObjectBoundSmartTagAutoShow);
        Assert.True(options.ShowGrid);
        Assert.True(options.SnapToGrid);
        Assert.False(options.UseOptimizedCodeGeneration);
        Assert.False(options.UseSmartTags);
        Assert.False(options.UseSnapLines);

        Assert.Equal(new Size(20, 30), changed.GridSize);
        Assert.False(changed.EnableInSituEditing);
        Assert.False(changed.ObjectBoundSmartTagAutoShow);
        Assert.False(changed.ShowGrid);
        Assert.False(changed.SnapToGrid);
        Assert.True(changed.UseOptimizedCodeGeneration);
        Assert.True(changed.UseSmartTags);
        Assert.True(changed.UseSnapLines);
    }

    [Theory]
    [BoolData]
    public void DesignerOptions_ObjectBoundSmartTagAutoShow_Set_GetReturnsExpected(bool value)
    {
        DesignerOptions options = new()
        {
            ObjectBoundSmartTagAutoShow = value
        };
        Assert.Equal(value, options.ObjectBoundSmartTagAutoShow);

        // Set same.
        options.ObjectBoundSmartTagAutoShow = value;
        Assert.Equal(value, options.ObjectBoundSmartTagAutoShow);

        // Set different.
        options.ObjectBoundSmartTagAutoShow = !value;
        Assert.Equal(!value, options.ObjectBoundSmartTagAutoShow);
    }

    [Theory]
    [BoolData]
    public void DesignerOptions_ShowGrid_Set_GetReturnsExpected(bool value)
    {
        DesignerOptions options = new()
        {
            ShowGrid = value
        };
        Assert.Equal(value, options.ShowGrid);

        // Set same.
        options.ShowGrid = value;
        Assert.Equal(value, options.ShowGrid);

        // Set different.
        options.ShowGrid = !value;
        Assert.Equal(!value, options.ShowGrid);
    }

    [Theory]
    [BoolData]
    public void DesignerOptions_SnapToGrid_Set_GetReturnsExpected(bool value)
    {
        DesignerOptions options = new()
        {
            SnapToGrid = value
        };
        Assert.Equal(value, options.SnapToGrid);

        // Set same.
        options.SnapToGrid = value;
        Assert.Equal(value, options.SnapToGrid);

        // Set different.
        options.SnapToGrid = !value;
        Assert.Equal(!value, options.SnapToGrid);
    }

    [Theory]
    [BoolData]
    public void DesignerOptions_UseOptimizedCodeGeneration_Set_GetReturnsExpected(bool value)
    {
        DesignerOptions options = new()
        {
            UseOptimizedCodeGeneration = value
        };
        Assert.Equal(value, options.UseOptimizedCodeGeneration);

        // Set same.
        options.UseOptimizedCodeGeneration = value;
        Assert.Equal(value, options.UseOptimizedCodeGeneration);

        // Set different.
        options.UseOptimizedCodeGeneration = !value;
        Assert.Equal(!value, options.UseOptimizedCodeGeneration);
    }

    [Theory]
    [BoolData]
    public void DesignerOptions_UseSmartTags_Set_GetReturnsExpected(bool value)
    {
        DesignerOptions options = new()
        {
            UseSmartTags = value
        };
        Assert.Equal(value, options.UseSmartTags);

        // Set same.
        options.UseSmartTags = value;
        Assert.Equal(value, options.UseSmartTags);

        // Set different.
        options.UseSmartTags = !value;
        Assert.Equal(!value, options.UseSmartTags);
    }

    [Theory]
    [BoolData]
    public void DesignerOptions_UseSnapLines_Set_GetReturnsExpected(bool value)
    {
        DesignerOptions options = new()
        {
            UseSnapLines = value
        };
        Assert.Equal(value, options.UseSnapLines);

        // Set same.
        options.UseSnapLines = value;
        Assert.Equal(value, options.UseSnapLines);

        // Set different.
        options.UseSnapLines = !value;
        Assert.Equal(!value, options.UseSnapLines);
    }
}
