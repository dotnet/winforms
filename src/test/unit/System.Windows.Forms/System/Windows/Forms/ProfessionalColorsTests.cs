// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Drawing;

namespace System.Windows.Forms.Tests;

public class ProfessionalColorsTests
{
    public static IEnumerable<TheoryDataRow<Func<Color>>> Properties_TestData()
    {
        static Func<T> I<T>(Func<T> t) => t;

        yield return new(I(() => ProfessionalColors.ButtonCheckedGradientBegin));
        yield return new(I(() => ProfessionalColors.ButtonCheckedGradientEnd));
        yield return new(I(() => ProfessionalColors.ButtonCheckedGradientMiddle));
        yield return new(I(() => ProfessionalColors.ButtonCheckedHighlight));
        yield return new(I(() => ProfessionalColors.ButtonCheckedHighlightBorder));
        yield return new(I(() => ProfessionalColors.ButtonPressedBorder));
        yield return new(I(() => ProfessionalColors.ButtonPressedGradientBegin));
        yield return new(I(() => ProfessionalColors.ButtonPressedGradientEnd));
        yield return new(I(() => ProfessionalColors.ButtonPressedGradientMiddle));
        yield return new(I(() => ProfessionalColors.ButtonPressedHighlight));
        yield return new(I(() => ProfessionalColors.ButtonPressedHighlightBorder));
        yield return new(I(() => ProfessionalColors.ButtonSelectedBorder));
        yield return new(I(() => ProfessionalColors.ButtonSelectedGradientBegin));
        yield return new(I(() => ProfessionalColors.ButtonSelectedGradientEnd));
        yield return new(I(() => ProfessionalColors.ButtonSelectedGradientMiddle));
        yield return new(I(() => ProfessionalColors.ButtonSelectedHighlight));
        yield return new(I(() => ProfessionalColors.ButtonSelectedHighlightBorder));
        yield return new(I(() => ProfessionalColors.CheckBackground));
        yield return new(I(() => ProfessionalColors.CheckPressedBackground));
        yield return new(I(() => ProfessionalColors.CheckSelectedBackground));
        yield return new(I(() => ProfessionalColors.GripDark));
        yield return new(I(() => ProfessionalColors.GripLight));
        yield return new(I(() => ProfessionalColors.ImageMarginGradientBegin));
        yield return new(I(() => ProfessionalColors.ImageMarginGradientMiddle));
        yield return new(I(() => ProfessionalColors.ImageMarginRevealedGradientBegin));
        yield return new(I(() => ProfessionalColors.ImageMarginRevealedGradientEnd));
        yield return new(I(() => ProfessionalColors.ImageMarginRevealedGradientMiddle));
        yield return new(I(() => ProfessionalColors.MenuBorder));
        yield return new(I(() => ProfessionalColors.MenuItemBorder));
        yield return new(I(() => ProfessionalColors.MenuItemPressedGradientBegin));
        yield return new(I(() => ProfessionalColors.MenuItemPressedGradientEnd));
        yield return new(I(() => ProfessionalColors.MenuItemPressedGradientMiddle));
        yield return new(I(() => ProfessionalColors.MenuItemSelected));
        yield return new(I(() => ProfessionalColors.MenuItemSelectedGradientBegin));
        yield return new(I(() => ProfessionalColors.MenuItemSelectedGradientEnd));
        yield return new(I(() => ProfessionalColors.MenuStripGradientBegin));
        yield return new(I(() => ProfessionalColors.MenuStripGradientEnd));
        yield return new(I(() => ProfessionalColors.OverflowButtonGradientBegin));
        yield return new(I(() => ProfessionalColors.OverflowButtonGradientEnd));
        yield return new(I(() => ProfessionalColors.OverflowButtonGradientMiddle));
        yield return new(I(() => ProfessionalColors.RaftingContainerGradientBegin));
        yield return new(I(() => ProfessionalColors.RaftingContainerGradientEnd));
        yield return new(I(() => ProfessionalColors.SeparatorDark));
        yield return new(I(() => ProfessionalColors.SeparatorLight));
        yield return new(I(() => ProfessionalColors.StatusStripGradientBegin));
        yield return new(I(() => ProfessionalColors.StatusStripGradientEnd));
        yield return new(I(() => ProfessionalColors.ToolStripBorder));
        yield return new(I(() => ProfessionalColors.ToolStripContentPanelGradientBegin));
        yield return new(I(() => ProfessionalColors.ToolStripContentPanelGradientEnd));
        yield return new(I(() => ProfessionalColors.ToolStripDropDownBackground));
        yield return new(I(() => ProfessionalColors.ToolStripGradientBegin));
        yield return new(I(() => ProfessionalColors.ToolStripGradientEnd));
        yield return new(I(() => ProfessionalColors.ToolStripGradientMiddle));
        yield return new(I(() => ProfessionalColors.ToolStripPanelGradientBegin));
        yield return new(I(() => ProfessionalColors.ToolStripPanelGradientEnd));
    }

    [WinFormsTheory]
    [MemberData(nameof(Properties_TestData))]
    public void ProfessionalColors_Properties_Get_ReturnsExpected(Func<Color> factory)
    {
        Color result = factory();
        Assert.Equal(result, factory());
    }

    [WinFormsTheory]
    [MemberData(nameof(Properties_TestData))]
    public void ProfessionalColors_Properties_GetToolStripManagerVisualStylesEnabled_ReturnsExpected(Func<Color> factory)
    {
        bool oldValue = ToolStripManager.VisualStylesEnabled;
        try
        {
            ToolStripManager.VisualStylesEnabled = true;

            Color result = factory();
            Assert.Equal(result, factory());
        }
        finally
        {
            ToolStripManager.VisualStylesEnabled = oldValue;
        }
    }

    [WinFormsFact]
    public void ProfessionalColors_ImageMarginGradientEnd_Get_ReturnsExpected()
    {
        Assert.NotEqual(ProfessionalColors.ImageMarginGradientEnd, ProfessionalColors.ImageMarginGradientEnd);
    }
}
