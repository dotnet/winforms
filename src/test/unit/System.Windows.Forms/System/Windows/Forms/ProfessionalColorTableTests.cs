// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Collections;
using System.Drawing;
using System.Windows.Forms.VisualStyles;
using Microsoft.DotNet.RemoteExecutor;
using Microsoft.Win32;

namespace System.Windows.Forms.Tests;

public class ProfessionalColorTableTests
{
    [WinFormsFact]
    public void ProfessionalColorTable_Ctor_Default()
    {
        ProfessionalColorTable table = new();
        Assert.False(table.UseSystemColors);
    }

    public static IEnumerable<TheoryDataRow<Func<ProfessionalColorTable, Color>>> Properties_TestData()
    {
        // Helper function to avoid casting.
        static Func<ProfessionalColorTable, T> I<T>(Func<ProfessionalColorTable, T> t) => t;

        yield return new(I(t => t.ButtonCheckedGradientBegin));
        yield return new(I(t => t.ButtonCheckedGradientEnd));
        yield return new(I(t => t.ButtonCheckedGradientMiddle));
        yield return new(I(t => t.ButtonCheckedHighlight));
        yield return new(I(t => t.ButtonCheckedHighlightBorder));
        yield return new(I(t => t.ButtonPressedBorder));
        yield return new(I(t => t.ButtonPressedGradientBegin));
        yield return new(I(t => t.ButtonPressedGradientEnd));
        yield return new(I(t => t.ButtonPressedGradientMiddle));
        yield return new(I(t => t.ButtonPressedHighlight));
        yield return new(I(t => t.ButtonPressedHighlightBorder));
        yield return new(I(t => t.ButtonSelectedBorder));
        yield return new(I(t => t.ButtonSelectedGradientBegin));
        yield return new(I(t => t.ButtonSelectedGradientEnd));
        yield return new(I(t => t.ButtonSelectedGradientMiddle));
        yield return new(I(t => t.ButtonSelectedHighlight));
        yield return new(I(t => t.ButtonSelectedHighlightBorder));
        yield return new(I(t => t.CheckBackground));
        yield return new(I(t => t.CheckPressedBackground));
        yield return new(I(t => t.CheckSelectedBackground));
        yield return new(I(t => t.GripDark));
        yield return new(I(t => t.GripLight));
        yield return new(I(t => t.ImageMarginGradientBegin));
        yield return new(I(t => t.ImageMarginGradientMiddle));
        yield return new(I(t => t.ImageMarginRevealedGradientBegin));
        yield return new(I(t => t.ImageMarginRevealedGradientEnd));
        yield return new(I(t => t.ImageMarginRevealedGradientMiddle));
        yield return new(I(t => t.MenuBorder));
        yield return new(I(t => t.MenuItemBorder));
        yield return new(I(t => t.MenuItemPressedGradientBegin));
        yield return new(I(t => t.MenuItemPressedGradientEnd));
        yield return new(I(t => t.MenuItemPressedGradientMiddle));
        yield return new(I(t => t.MenuItemSelected));
        yield return new(I(t => t.MenuItemSelectedGradientBegin));
        yield return new(I(t => t.MenuItemSelectedGradientEnd));
        yield return new(I(t => t.MenuStripGradientBegin));
        yield return new(I(t => t.MenuStripGradientEnd));
        yield return new(I(t => t.OverflowButtonGradientBegin));
        yield return new(I(t => t.OverflowButtonGradientEnd));
        yield return new(I(t => t.OverflowButtonGradientMiddle));
        yield return new(I(t => t.RaftingContainerGradientBegin));
        yield return new(I(t => t.RaftingContainerGradientEnd));
        yield return new(I(t => t.SeparatorDark));
        yield return new(I(t => t.SeparatorLight));
        yield return new(I(t => t.StatusStripGradientBegin));
        yield return new(I(t => t.StatusStripGradientEnd));
        yield return new(I(t => t.ToolStripBorder));
        yield return new(I(t => t.ToolStripContentPanelGradientBegin));
        yield return new(I(t => t.ToolStripContentPanelGradientEnd));
        yield return new(I(t => t.ToolStripDropDownBackground));
        yield return new(I(t => t.ToolStripGradientBegin));
        yield return new(I(t => t.ToolStripGradientEnd));
        yield return new(I(t => t.ToolStripGradientMiddle));
        yield return new(I(t => t.ToolStripPanelGradientBegin));
        yield return new(I(t => t.ToolStripPanelGradientEnd));
    }

    [WinFormsTheory]
    [MemberData(nameof(Properties_TestData))]
    public void ProfessionalColorTable_Properties_Get_ReturnsExpected(Func<ProfessionalColorTable, Color> factory)
    {
        ProfessionalColorTable table = new();
        Color result = factory(table);
        Assert.Equal(result, factory(table));
    }

    [WinFormsTheory]
    [MemberData(nameof(Properties_TestData))]
    public void ProfessionalColorTable_Properties_GetUseSystemColors_ReturnsExpected(Func<ProfessionalColorTable, Color> factory)
    {
        ProfessionalColorTable table = new()
        {
            UseSystemColors = true
        };
        Color result = factory(table);
        Assert.Equal(result, factory(table));
    }

    [WinFormsTheory]
    [MemberData(nameof(Properties_TestData))]
    public void ProfessionalColorTable_Properties_GetToolStripManagerVisualStylesEnabled_ReturnsExpected(Func<ProfessionalColorTable, Color> factory)
    {
        // Scenario: repeated reads are stable with ToolStrip visual styles requested. Capture the requested flag
        // rather than the effective value so the process-wide setting is restored exactly.
        bool oldValue = (bool)typeof(ToolStripManager).TestAccessor.Dynamic.s_visualStylesEnabledIfPossible;
        try
        {
            ToolStripManager.VisualStylesEnabled = true;

            ProfessionalColorTable table = new();
            Color result = factory(table);
            Assert.Equal(result, factory(table));
        }
        finally
        {
            ToolStripManager.VisualStylesEnabled = oldValue;
        }
    }

    [WinFormsTheory]
    [BoolData]
    public void ProfessionalColorTable_ImageMarginGradientEnd_Get_ReturnsExpected(bool useSystemColors)
    {
        ProfessionalColorTable table = new()
        {
            UseSystemColors = useSystemColors
        };
        Assert.NotEqual(table.ImageMarginGradientEnd, table.ImageMarginGradientEnd);
    }

    [WinFormsTheory]
    [BoolData]
    public void ProfessionalColorTable_UseSystemColors_Set_GetReturnsExpected(bool value)
    {
        ProfessionalColorTable table = new()
        {
            UseSystemColors = value
        };
        Assert.Equal(value, table.UseSystemColors);

        // Set same.
        table.UseSystemColors = value;
        Assert.Equal(value, table.UseSystemColors);

        // Set different.
        table.UseSystemColors = !value;
        Assert.Equal(!value, table.UseSystemColors);
    }

    [WinFormsTheory]
    [BoolData]
    public void ProfessionalColorTable_UseSystemColors_SetWithKnownColor_GetReturnsExpected(bool value)
    {
        ProfessionalColorTable table = new()
        {
            UseSystemColors = !value
        };
        Color result = table.ButtonCheckedGradientBegin;
        Assert.Equal(result, table.ButtonCheckedGradientBegin);

        table.UseSystemColors = value;
        Assert.Equal(value, table.UseSystemColors);

        // Set same.
        table.UseSystemColors = value;
        Assert.Equal(value, table.UseSystemColors);

        // Set different.
        table.UseSystemColors = !value;
        Assert.Equal(!value, table.UseSystemColors);
    }

    [WinFormsTheory]
    [EnumData<UserPreferenceCategory>]
    public void ProfessionalColorTable_UserPreferenceChanged_InvalidatesCachedColorsOnlyForColorChanges(UserPreferenceCategory category)
    {
        // Scenario: a table caches its resolved palette until the professional colors' preference handler reports
        // a color change. The handler is invoked directly on a fresh thread, so no real system broadcast or
        // setting change is involved. The current scheme is refreshed first so only the category under test can
        // invalidate the cache, and colors resolved after the event still match the unchanged system palette.
        ProfessionalColorsTests.RunOnNewThread(() =>
        {
            ProfessionalColorsTests.RaiseUserPreferenceChanged(UserPreferenceCategory.General);
            ProfessionalColorTable table = new();
            Color before = table.ButtonSelectedHighlight;
            ICollection cacheBefore = (ICollection)table.TestAccessor.Dynamic._professionalRGB;
            Assert.NotEmpty(cacheBefore);

            ProfessionalColorsTests.RaiseUserPreferenceChanged(category);

            Assert.Equal(before, table.ButtonSelectedHighlight);
            ICollection cacheAfter = (ICollection)table.TestAccessor.Dynamic._professionalRGB;
            if (category == UserPreferenceCategory.Color)
            {
                Assert.NotSame(cacheBefore, cacheAfter);
                Assert.Empty(cacheBefore);
                Assert.NotEmpty(cacheAfter);
            }
            else
            {
                Assert.Same(cacheBefore, cacheAfter);
            }
        });
    }

    [WinFormsFact]
    public void ProfessionalColorTable_ColorSchemeOrFreshnessKeyChange_RebuildsCachedColors()
    {
        // Scenario: repeated reads reuse the cached palette, while a different thread-local color scheme or
        // freshness key makes the next read discard and rebuild it, after which the new state is cached again.
        // The thread-local state is replaced only on a fresh thread so other tests are unaffected.
        ProfessionalColorsTests.RunOnNewThread(() =>
        {
            ProfessionalColorsTests.RaiseUserPreferenceChanged(UserPreferenceCategory.General);
            dynamic colorsAccessor = typeof(ProfessionalColors).TestAccessor.Dynamic;
            ProfessionalColorTable table = new();
            dynamic tableAccessor = table.TestAccessor.Dynamic;

            Color expected = table.ToolStripGradientBegin;
            ICollection first = (ICollection)tableAccessor._professionalRGB;
            Assert.Equal(expected, table.ToolStripGradientBegin);
            Assert.Same(first, (ICollection)tableAccessor._professionalRGB);

            colorsAccessor.t_colorScheme = "TestSchemeChange";
            Assert.Equal(expected, table.ToolStripGradientBegin);
            ICollection second = (ICollection)tableAccessor._professionalRGB;
            Assert.NotSame(first, second);
            Assert.Empty(first);
            Assert.Equal(expected, table.ToolStripGradientBegin);
            Assert.Same(second, (ICollection)tableAccessor._professionalRGB);

            colorsAccessor.t_colorFreshnessKey = new object();
            Assert.Equal(expected, table.ToolStripGradientBegin);
            ICollection third = (ICollection)tableAccessor._professionalRGB;
            Assert.NotSame(second, third);
            Assert.Empty(second);
            Assert.Equal(expected, table.ToolStripGradientBegin);
            Assert.Same(third, (ICollection)tableAccessor._professionalRGB);
        });
    }

    [WinFormsFact]
    public void ProfessionalColorTable_DerivedOverrides_DoNotAffectStaticPalette()
    {
        // Scenario: a derived table's overrides flow through the properties and internal helpers that are defined
        // in terms of them, while non-overridden colors still come from the base palette and the shared static
        // palette keeps using its own default table.
        OverridingColorTable table = new();
        ProfessionalColorTable defaultTable = new();

        Assert.Equal(OverridingColorTable.s_border, table.ButtonPressedBorder);
        Assert.Equal(OverridingColorTable.s_border, table.ButtonSelectedHighlightBorder);
        Assert.Equal(OverridingColorTable.s_border, table.ComboBoxBorder);
        Assert.Equal(OverridingColorTable.s_border, table.TextBoxBorder);
        Assert.Equal(OverridingColorTable.s_pressedBegin, table.ButtonPressedGradientBegin);
        Assert.Equal(OverridingColorTable.s_pressedBegin, table.ComboBoxButtonPressedGradientBegin);

        Assert.Equal(defaultTable.ButtonSelectedBorder, table.ButtonSelectedBorder);
        Assert.Equal(defaultTable.ButtonPressedGradientEnd, table.ButtonPressedGradientEnd);
        Assert.NotEqual(OverridingColorTable.s_border, table.ButtonSelectedBorder);

        Assert.IsNotType<OverridingColorTable>(ProfessionalColors.ColorTable);
        Assert.Equal(ProfessionalColors.ColorTable.ButtonPressedBorder, ProfessionalColors.ButtonPressedBorder);
        Assert.Equal(ProfessionalColors.ButtonPressedBorder, ProfessionalColors.ButtonSelectedHighlightBorder);
        Assert.NotEqual(OverridingColorTable.s_border, ProfessionalColors.ButtonPressedBorder);
        Assert.NotEqual(OverridingColorTable.s_pressedBegin, ProfessionalColors.ButtonPressedGradientBegin);
    }

    [WinFormsTheory]
    [BoolData]
    public void ProfessionalColorTable_UseSystemColors_HighContrast_SelectsSystemColorsOrBlendedColors(bool highContrast)
    {
        // Scenario: with system colors, high contrast resolves contrast-sensitive colors directly to the system
        // colors, while normal contrast blends two system colors, so every channel lies between those inputs.
        // The high contrast and color depth answers are forced through the process-local display information
        // cache, so no system setting changes and no machine-specific RGB values are assumed.
        dynamic displayInformation = typeof(DisplayInformation).TestAccessor.Dynamic;
        bool oldHighContrast = displayInformation.s_highContrast;
        bool oldLowRes = displayInformation.s_lowRes;
        bool oldHighContrastSettingValid = displayInformation.s_highContrastSettingValid;
        bool oldLowResSettingValid = displayInformation.s_lowResSettingValid;
        short oldBitsPerPixel = displayInformation.s_bitsPerPixel;
        bool retried = false;
        try
        {
            ProfessionalColorTable table = null;
            Color[] blendInputs = null;
            for (int attempt = 0; attempt < 5 && table is null; attempt++)
            {
                retried |= attempt > 0;
                displayInformation.s_highContrast = highContrast;
                displayInformation.s_highContrastSettingValid = true;
                displayInformation.s_lowRes = false;
                displayInformation.s_lowResSettingValid = true;

                Color[] inputsBefore = SnapshotBlendInputs();
                ProfessionalColorTable candidate = new()
                {
                    UseSystemColors = true
                };

                // The first read resolves and caches the whole palette. A real preference notification during that
                // read makes the display information getters re-read the actual settings into the cache, so accept
                // the table only if the cache still holds the forced answers and the system colors did not change.
                _ = candidate.ToolStripGradientEnd;
                if ((bool)displayInformation.s_highContrastSettingValid
                    && (bool)displayInformation.s_lowResSettingValid
                    && (bool)displayInformation.s_highContrast == highContrast
                    && !(bool)displayInformation.s_lowRes
                    && inputsBefore.SequenceEqual(SnapshotBlendInputs()))
                {
                    table = candidate;
                    blendInputs = inputsBefore;
                }
            }

            Assert.NotNull(table);
            Assert.Equal(SystemColors.ButtonFace, table.ToolStripGradientEnd);
            Assert.Equal(SystemColors.ButtonFace, table.MenuStripGradientBegin);
            Assert.Equal(SystemColors.Window, table.MenuItemSelected);
            Assert.Equal(SystemColors.Window, table.GripLight);
            Assert.Equal(SystemColors.Highlight, table.CheckBackground);
            Assert.Equal(SystemColors.Highlight, table.ButtonPressedBorder);
            Assert.Equal(SystemColors.Highlight, table.MenuItemBorder);
            Assert.Equal(SystemColors.ButtonHighlight, table.SeparatorLight);
            Assert.Equal(SystemColors.ButtonShadow, table.OverflowButtonGradientEnd);

            // High contrast colors are the named system colors; blends are checked against the values captured
            // while the accepted table was built.
            Color buttonFace = SystemColors.ButtonFace;
            Color buttonShadow = SystemColors.ButtonShadow;
            Color controlText = SystemColors.ControlText;
            Color highlight = SystemColors.Highlight;
            Color window = SystemColors.Window;
            (Color faceValue, Color shadowValue, Color textValue, Color highlightValue, Color windowValue) =
                (blendInputs[0], blendInputs[1], blendInputs[2], blendInputs[3], blendInputs[4]);
            (string Name, Color Actual, Color HighContrast, Color BlendFrom, Color BlendTo)[] contrastSensitive =
            [
                (nameof(table.ToolStripGradientBegin), table.ToolStripGradientBegin, buttonFace, faceValue, windowValue),
                (nameof(table.ToolStripGradientMiddle), table.ToolStripGradientMiddle, buttonFace, faceValue, windowValue),
                (nameof(table.ImageMarginGradientBegin), table.ImageMarginGradientBegin, buttonFace, faceValue, windowValue),
                (nameof(table.MenuItemPressedGradientBegin), table.MenuItemPressedGradientBegin, buttonFace, faceValue, windowValue),
                (nameof(table.MenuItemPressedGradientEnd), table.MenuItemPressedGradientEnd, buttonFace, faceValue, windowValue),
                (nameof(table.ToolStripBorder), table.ToolStripBorder, buttonFace, windowValue, faceValue),
                (nameof(table.MenuStripGradientEnd), table.MenuStripGradientEnd, buttonFace, faceValue, windowValue),
                (nameof(table.StatusStripGradientEnd), table.StatusStripGradientEnd, buttonFace, faceValue, windowValue),
                (nameof(table.ButtonSelectedGradientBegin), table.ButtonSelectedGradientBegin, highlight, highlightValue, windowValue),
                (nameof(table.MenuItemSelectedGradientEnd), table.MenuItemSelectedGradientEnd, highlight, highlightValue, windowValue),
                (nameof(table.ButtonPressedGradientMiddle), table.ButtonPressedGradientMiddle, highlight, highlightValue, windowValue),
                (nameof(table.ToolStripDropDownBackground), table.ToolStripDropDownBackground, window, faceValue, windowValue),
                (nameof(table.GripDark), table.GripDark, controlText, shadowValue, windowValue),
                (nameof(table.MenuBorder), table.MenuBorder, controlText, textValue, shadowValue),
                (nameof(table.SeparatorDark), table.SeparatorDark, buttonShadow, shadowValue, windowValue),
                (nameof(table.OverflowButtonGradientBegin), table.OverflowButtonGradientBegin, buttonShadow, faceValue, windowValue),
                (nameof(table.ImageMarginRevealedGradientEnd), table.ImageMarginRevealedGradientEnd, buttonShadow, faceValue, windowValue),
                (nameof(table.MenuItemPressedGradientMiddle), table.MenuItemPressedGradientMiddle, buttonShadow, faceValue, windowValue),
                (nameof(table.CheckSelectedBackground), table.CheckSelectedBackground, SystemColors.ControlLight, highlightValue, windowValue)
            ];

            foreach ((string name, Color actual, Color highContrastColor, Color blendFrom, Color blendTo) in contrastSensitive)
            {
                if (highContrast)
                {
                    Assert.True(highContrastColor == actual, $"{name}: expected {highContrastColor}, got {actual}.");
                }
                else
                {
                    Assert.False(actual.IsKnownColor, $"{name}: expected a blended color, got {actual}.");
                    Assert.True(actual.A == 255, $"{name}: expected an opaque color, got {actual}.");
                    AssertChannelBetween(name, nameof(Color.R), actual.R, blendFrom.R, blendTo.R);
                    AssertChannelBetween(name, nameof(Color.G), actual.G, blendFrom.G, blendTo.G);
                    AssertChannelBetween(name, nameof(Color.B), actual.B, blendFrom.B, blendTo.B);

                    // Every blend gives each input at least a tenth of the weight, so inputs that differ by 10 or more
                    // in some channel cannot round to either input.
                    if (Math.Abs(blendFrom.R - blendTo.R) >= 10
                        || Math.Abs(blendFrom.G - blendTo.G) >= 10
                        || Math.Abs(blendFrom.B - blendTo.B) >= 10)
                    {
                        Assert.True(actual.ToArgb() != blendFrom.ToArgb(), $"{name}: expected a blend, got the first input {actual}.");
                        Assert.True(actual.ToArgb() != blendTo.ToArgb(), $"{name}: expected a blend, got the second input {actual}.");
                    }
                }
            }
        }
        finally
        {
            // Restore the display information cache exactly as it was when the run was undisturbed: the first attempt
            // was accepted, the forced answers are still cached, the color depth cache is unchanged and the cached
            // high contrast answer still matches the real setting. Otherwise a real settings notification may have
            // arrived, so leave both answers invalid and drop any color depth cached during the test, which makes
            // the next reads query the real settings.
            bool undisturbed = !retried
                && (bool)displayInformation.s_highContrastSettingValid
                && (bool)displayInformation.s_lowResSettingValid
                && (bool)displayInformation.s_highContrast == highContrast
                && !(bool)displayInformation.s_lowRes
                && (short)displayInformation.s_bitsPerPixel == oldBitsPerPixel;
            bool currentHighContrast = SystemInformation.HighContrast;
            displayInformation.s_highContrast = oldHighContrast;
            displayInformation.s_lowRes = oldLowRes;
            if (!undisturbed)
            {
                displayInformation.s_bitsPerPixel = (short)0;
            }

            displayInformation.s_highContrastSettingValid = undisturbed
                && oldHighContrastSettingValid
                && oldHighContrast == currentHighContrast;
            displayInformation.s_lowResSettingValid = undisturbed && oldLowResSettingValid;
        }

        static Color[] SnapshotBlendInputs() =>
        [
            Color.FromArgb(SystemColors.ButtonFace.ToArgb()),
            Color.FromArgb(SystemColors.ButtonShadow.ToArgb()),
            Color.FromArgb(SystemColors.ControlText.ToArgb()),
            Color.FromArgb(SystemColors.Highlight.ToArgb()),
            Color.FromArgb(SystemColors.Window.ToArgb())
        ];

        static void AssertChannelBetween(string name, string channel, byte actual, byte from, byte to) =>
            Assert.True(
                actual >= Math.Min(from, to) && actual <= Math.Max(from, to),
                $"{name}.{channel}: expected a value between {from} and {to}, got {actual}.");
    }

    [WinFormsFact]
    public void ProfessionalColorTable_VisualStylesEnabled_SelectsSystemOrThemedPalette()
    {
        // Scenario: with ToolStrip visual styles off a default table resolves the same palette as an explicit system
        // colors table. With them on, the palette depends on the active theme, which is only observed: the Aero
        // theme uses system colors except for the menu hover and checked backgrounds, recognized legacy themes use
        // their own palette, and unrecognized themes fall back to system colors.
        bool oldValue = (bool)typeof(ToolStripManager).TestAccessor.Dynamic.s_visualStylesEnabledIfPossible;
        try
        {
            ToolStripManager.VisualStylesEnabled = false;
            Assert.False(ToolStripManager.VisualStylesEnabled);
            ProfessionalColorTable systemTable = new()
            {
                UseSystemColors = true
            };

            AssertSamePalette(systemTable, new ProfessionalColorTable(), except: []);

            ToolStripManager.VisualStylesEnabled = true;
            Assert.Equal(Application.RenderWithVisualStyles, ToolStripManager.VisualStylesEnabled);
            ProfessionalColorTable themedTable = new();
            if (!Application.RenderWithVisualStyles)
            {
                AssertSamePalette(systemTable, themedTable, except: []);
                return;
            }

            string themeFileName = Path.GetFileName(VisualStyleInformation.ThemeFilename);
            string colorScheme = VisualStyleInformation.ColorScheme;
            bool isLegacyThemePalette =
                (string.Equals(themeFileName, "luna.msstyles", StringComparison.OrdinalIgnoreCase)
                    && colorScheme is "NormalColor" or "HomeStead" or "Metallic")
                || (string.Equals(themeFileName, "royale.msstyles", StringComparison.OrdinalIgnoreCase)
                    && colorScheme is "NormalColor" or "Royale");

            if (string.Equals(themeFileName, "aero.msstyles", StringComparison.OrdinalIgnoreCase))
            {
                AssertSamePalette(systemTable, themedTable, except: [nameof(themedTable.MenuItemSelected), nameof(themedTable.CheckBackground)]);
                Assert.Equal(themedTable.ButtonSelectedHighlight, themedTable.MenuItemSelected);
                Assert.Equal(themedTable.MenuItemSelected, themedTable.CheckBackground);
                Assert.NotEqual(systemTable.MenuItemSelected, themedTable.MenuItemSelected);
            }
            else if (isLegacyThemePalette)
            {
                Assert.False(themedTable.MenuItemSelected.IsKnownColor);
                Assert.NotEqual(systemTable.MenuItemSelected, themedTable.MenuItemSelected);
            }
            else
            {
                AssertSamePalette(systemTable, themedTable, except: []);
            }
        }
        finally
        {
            ToolStripManager.VisualStylesEnabled = oldValue;
        }

        static void AssertSamePalette(ProfessionalColorTable expected, ProfessionalColorTable actual, string[] except)
        {
            foreach (string name in ProfessionalColorsTests.s_colorPropertyNames)
            {
                // ImageMarginGradientEnd intentionally switches source after the first read, so read each table once first.
                ProfessionalColorsTests.GetTableColor(expected, name);
                ProfessionalColorsTests.GetTableColor(actual, name);
                if (except.Contains(name))
                {
                    continue;
                }

                Color expectedColor = ProfessionalColorsTests.GetTableColor(expected, name);
                Color actualColor = ProfessionalColorsTests.GetTableColor(actual, name);
                Assert.True(expectedColor == actualColor, $"{name}: expected {expectedColor}, got {actualColor}.");
            }
        }
    }

    [WinFormsTheory(Skip = "Deadlocks under x86, see: https://github.com/dotnet/winforms/issues/3254, RemoteExecute crash with AbandonedMutexException,see: https://github.com/dotnet/arcade/issues/5325")]
    [ActiveIssue("https://github.com/dotnet/winforms/issues/3254")]
    [ActiveIssue("https://github.com/dotnet/arcade/issues/5325")]
    [InlineData(UserPreferenceCategory.Color)]
    [InlineData(UserPreferenceCategory.Accessibility)]
    [InlineData(UserPreferenceCategory.Desktop)]
    [InlineData(UserPreferenceCategory.Icon)]
    [InlineData(UserPreferenceCategory.Mouse)]
    [InlineData(UserPreferenceCategory.Keyboard)]
    [InlineData(UserPreferenceCategory.Menu)]
    [InlineData(UserPreferenceCategory.Power)]
    [InlineData(UserPreferenceCategory.Screensaver)]
    [InlineData(UserPreferenceCategory.Window)]
    public void ProfessionalColorTable_ChangeUserPreferences_GetColor_ReturnsExpected(UserPreferenceCategory category)
    {
        using RemoteInvokeHandle invokerHandle = RemoteExecutor.Invoke(() =>
        {
            // Simulate a SystemEvents.UserPreferenceChanged event.
            ProfessionalColorTable table = new();
            Color color = table.ButtonSelectedHighlight;
            SystemEventsHelper.SendMessageOnUserPreferenceChanged(category);
            Assert.Equal(color, table.ButtonSelectedHighlight);
        });

        // verify the remote process succeeded
        Assert.Equal(RemoteExecutor.SuccessExitCode, invokerHandle.ExitCode);
    }

    private sealed class OverridingColorTable : ProfessionalColorTable
    {
        public static readonly Color s_border = Color.FromArgb(1, 2, 3, 4);
        public static readonly Color s_pressedBegin = Color.FromArgb(1, 5, 6, 7);

        public override Color ButtonPressedBorder => s_border;
        public override Color ButtonPressedGradientBegin => s_pressedBegin;
    }
}
