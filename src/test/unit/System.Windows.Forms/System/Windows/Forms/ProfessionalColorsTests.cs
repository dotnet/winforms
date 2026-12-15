// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Drawing;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Windows.Forms.VisualStyles;
using Microsoft.Win32;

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
        // Scenario: repeated reads are stable with ToolStrip visual styles requested. Capture the requested flag
        // rather than the effective value so the process-wide setting is restored exactly.
        bool oldValue = (bool)typeof(ToolStripManager).TestAccessor.Dynamic.s_visualStylesEnabledIfPossible;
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

    internal static readonly string[] s_colorPropertyNames = typeof(ProfessionalColorTable)
        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(p => p.PropertyType == typeof(Color))
        .Select(p => p.Name)
        .Order(StringComparer.Ordinal)
        .ToArray();

    public static TheoryData<string> ColorPropertyNames_TestData() => new(s_colorPropertyNames);

    private static Color GetStaticColor(string name) =>
        (Color)typeof(ProfessionalColors).GetProperty(name, BindingFlags.Public | BindingFlags.Static).GetValue(null);

    internal static Color GetTableColor(ProfessionalColorTable table, string name) =>
        (Color)typeof(ProfessionalColorTable).GetProperty(name, BindingFlags.Public | BindingFlags.Instance).GetValue(table);

    [WinFormsFact]
    public void ProfessionalColors_StaticColorProperties_MatchProfessionalColorTableProperties()
    {
        // Scenario: every public color on the professional table has a static counterpart with the same name
        // (and vice versa), so the per-property forwarding tests below cover the whole static palette,
        // including StatusStripBorder which the older getter lists omit.
        string[] staticNames = typeof(ProfessionalColors)
            .GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Where(p => p.PropertyType == typeof(Color))
            .Select(p => p.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(s_colorPropertyNames, staticNames);
        Assert.Contains(nameof(ProfessionalColors.StatusStripBorder), staticNames);
    }

    [WinFormsTheory]
    [MemberData(nameof(ColorPropertyNames_TestData))]
    public void ProfessionalColors_Property_Get_ForwardsToCurrentThreadColorTable(string propertyName)
    {
        // Scenario: a static color is read through whichever table is installed for the current thread.
        // Swapping in two different overriding tables must change the result each time, which an
        // independent cache of literal colors could not do. A fresh thread keeps the swap isolated.
        RunOnNewThread(() =>
        {
            dynamic accessor = typeof(ProfessionalColors).TestAccessor.Dynamic;

            MarkerColorTable first = new(seed: 1);
            accessor.t_professionalColorTable = first;
            Assert.Same(first, ProfessionalColors.ColorTable);
            Assert.Equal(first.ExpectedColor(propertyName), GetStaticColor(propertyName));

            MarkerColorTable second = new(seed: 2);
            accessor.t_professionalColorTable = second;
            Assert.Same(second, ProfessionalColors.ColorTable);
            Assert.Equal(second.ExpectedColor(propertyName), GetStaticColor(propertyName));
            Assert.NotEqual(first.ExpectedColor(propertyName), GetStaticColor(propertyName));
        });
    }

    [WinFormsTheory]
    [MemberData(nameof(ColorPropertyNames_TestData))]
    public void ProfessionalColors_Property_GetRepeatedly_AgreesWithDefaultColorTable(string propertyName)
    {
        // Scenario: with the default palette, repeated static reads agree with the current thread's table under
        // whatever theme the machine has, without assuming specific RGB values. The table is read once first
        // because ImageMarginGradientEnd intentionally switches source after its first read.
        ProfessionalColorTable table = ProfessionalColors.ColorTable;
        Assert.Same(table, ProfessionalColors.ColorTable);
        GetTableColor(table, propertyName);

        Color expected = GetTableColor(table, propertyName);
        Assert.Equal(expected, GetStaticColor(propertyName));
        Assert.Equal(expected, GetStaticColor(propertyName));
        Assert.Equal(expected, GetTableColor(table, propertyName));
    }

    [WinFormsFact]
    public void ProfessionalColors_ColorTable_InitializesSeparatelyPerThread()
    {
        // Scenario: the default table, scheme and freshness state are thread-local. A second thread lazily creates
        // and caches its own table, its static colors come from that table and agree with this thread's palette,
        // and a color preference change or scheme handled on that thread does not touch this thread's state.
        ProfessionalColorTable mainTable = ProfessionalColors.ColorTable;
        Assert.Same(mainTable, ProfessionalColors.ColorTable);
        object mainFreshnessKey = ProfessionalColors.ColorFreshnessKey;
        string mainScheme = ProfessionalColors.ColorScheme;
        Dictionary<string, Color> mainColors = [];
        foreach (string name in s_colorPropertyNames)
        {
            GetTableColor(mainTable, name);
            mainColors[name] = GetTableColor(mainTable, name);
        }

        ProfessionalColorTable workerTable = null;
        RunOnNewThread(() =>
        {
            workerTable = ProfessionalColors.ColorTable;
            Assert.NotNull(workerTable);
            Assert.Same(workerTable, ProfessionalColors.ColorTable);

            foreach (string name in s_colorPropertyNames)
            {
                GetTableColor(workerTable, name);
                Color workerColor = GetTableColor(workerTable, name);
                Assert.Equal(workerColor, GetStaticColor(name));
                Assert.Equal(mainColors[name], workerColor);
            }

            object workerFreshnessKey = ProfessionalColors.ColorFreshnessKey;
            RaiseUserPreferenceChanged(UserPreferenceCategory.Color);
            Assert.NotNull(ProfessionalColors.ColorFreshnessKey);
            Assert.NotSame(workerFreshnessKey, ProfessionalColors.ColorFreshnessKey);
            Assert.NotSame(mainFreshnessKey, ProfessionalColors.ColorFreshnessKey);

            typeof(ProfessionalColors).TestAccessor.Dynamic.t_colorScheme = "WorkerThreadTestScheme";
            Assert.Equal("WorkerThreadTestScheme", ProfessionalColors.ColorScheme);
        });

        Assert.NotSame(mainTable, workerTable);
        Assert.Same(mainTable, ProfessionalColors.ColorTable);
        Assert.Same(mainFreshnessKey, ProfessionalColors.ColorFreshnessKey);
        Assert.Equal(mainScheme, ProfessionalColors.ColorScheme);
    }

    [WinFormsTheory]
    [EnumData<UserPreferenceCategory>]
    public void ProfessionalColors_UserPreferenceChanged_RefreshesSchemeAndColorFreshnessKey(UserPreferenceCategory category)
    {
        // Scenario: the professional colors' preference handler, invoked directly on a fresh thread so no real
        // system broadcast or setting change is needed, always re-reads the current color scheme and only
        // replaces the freshness key for color changes.
        RunOnNewThread(() =>
        {
            dynamic accessor = typeof(ProfessionalColors).TestAccessor.Dynamic;
            object staleKey = new();
            accessor.t_colorScheme = "StaleTestScheme";
            accessor.t_colorFreshnessKey = staleKey;

            RaiseUserPreferenceChanged(category);

            string expectedScheme = VisualStyleRenderer.IsSupported ? VisualStyleInformation.ColorScheme : null;
            Assert.Equal(expectedScheme, ProfessionalColors.ColorScheme);
            if (category == UserPreferenceCategory.Color)
            {
                Assert.NotNull(ProfessionalColors.ColorFreshnessKey);
                Assert.NotSame(staleKey, ProfessionalColors.ColorFreshnessKey);
            }
            else
            {
                Assert.Same(staleKey, ProfessionalColors.ColorFreshnessKey);
            }
        });
    }

    internal static void RaiseUserPreferenceChanged(UserPreferenceCategory category) =>
        typeof(ProfessionalColors).TestAccessor.Dynamic.OnUserPreferenceChanged(null, new UserPreferenceChangedEventArgs(category));

    internal static void RunOnNewThread(Action action)
    {
        ExceptionDispatchInfo failure = null;
        Thread thread = new(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                failure = ExceptionDispatchInfo.Capture(ex);
            }
        });

        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromMinutes(1)));
        failure?.Throw();
    }

    private sealed class MarkerColorTable : ProfessionalColorTable
    {
        private readonly int _seed;

        public MarkerColorTable(int seed) => _seed = seed;

        public Color ExpectedColor(string name)
        {
            int index = Array.IndexOf(s_colorPropertyNames, name);
            Assert.True(index >= 0, $"Unknown color property {name}.");
            return Color.FromArgb(1, _seed, 0, index + 1);
        }

        private Color Marker([CallerMemberName] string name = null) => ExpectedColor(name);

        public override Color ButtonCheckedGradientBegin => Marker();
        public override Color ButtonCheckedGradientEnd => Marker();
        public override Color ButtonCheckedGradientMiddle => Marker();
        public override Color ButtonCheckedHighlight => Marker();
        public override Color ButtonCheckedHighlightBorder => Marker();
        public override Color ButtonPressedBorder => Marker();
        public override Color ButtonPressedGradientBegin => Marker();
        public override Color ButtonPressedGradientEnd => Marker();
        public override Color ButtonPressedGradientMiddle => Marker();
        public override Color ButtonPressedHighlight => Marker();
        public override Color ButtonPressedHighlightBorder => Marker();
        public override Color ButtonSelectedBorder => Marker();
        public override Color ButtonSelectedGradientBegin => Marker();
        public override Color ButtonSelectedGradientEnd => Marker();
        public override Color ButtonSelectedGradientMiddle => Marker();
        public override Color ButtonSelectedHighlight => Marker();
        public override Color ButtonSelectedHighlightBorder => Marker();
        public override Color CheckBackground => Marker();
        public override Color CheckPressedBackground => Marker();
        public override Color CheckSelectedBackground => Marker();
        public override Color GripDark => Marker();
        public override Color GripLight => Marker();
        public override Color ImageMarginGradientBegin => Marker();
        public override Color ImageMarginGradientEnd => Marker();
        public override Color ImageMarginGradientMiddle => Marker();
        public override Color ImageMarginRevealedGradientBegin => Marker();
        public override Color ImageMarginRevealedGradientEnd => Marker();
        public override Color ImageMarginRevealedGradientMiddle => Marker();
        public override Color MenuBorder => Marker();
        public override Color MenuItemBorder => Marker();
        public override Color MenuItemPressedGradientBegin => Marker();
        public override Color MenuItemPressedGradientEnd => Marker();
        public override Color MenuItemPressedGradientMiddle => Marker();
        public override Color MenuItemSelected => Marker();
        public override Color MenuItemSelectedGradientBegin => Marker();
        public override Color MenuItemSelectedGradientEnd => Marker();
        public override Color MenuStripGradientBegin => Marker();
        public override Color MenuStripGradientEnd => Marker();
        public override Color OverflowButtonGradientBegin => Marker();
        public override Color OverflowButtonGradientEnd => Marker();
        public override Color OverflowButtonGradientMiddle => Marker();
        public override Color RaftingContainerGradientBegin => Marker();
        public override Color RaftingContainerGradientEnd => Marker();
        public override Color SeparatorDark => Marker();
        public override Color SeparatorLight => Marker();
        public override Color StatusStripBorder => Marker();
        public override Color StatusStripGradientBegin => Marker();
        public override Color StatusStripGradientEnd => Marker();
        public override Color ToolStripBorder => Marker();
        public override Color ToolStripContentPanelGradientBegin => Marker();
        public override Color ToolStripContentPanelGradientEnd => Marker();
        public override Color ToolStripDropDownBackground => Marker();
        public override Color ToolStripGradientBegin => Marker();
        public override Color ToolStripGradientEnd => Marker();
        public override Color ToolStripGradientMiddle => Marker();
        public override Color ToolStripPanelGradientBegin => Marker();
        public override Color ToolStripPanelGradientEnd => Marker();
    }
}
