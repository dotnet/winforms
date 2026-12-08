// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

namespace System.Windows.Forms.Tests;

// NB: doesn't require thread affinity
public class OSFeatureTests
{
    [Fact]
    public void OSFeature_Ctor_Default()
    {
        // Make sure it doesn't throw.
        new SubOSFeature();
    }

    [Fact]
    public void OSFeature_Feature_Get_ReturnsExpected()
    {
        OSFeature feature = OSFeature.Feature;
        Assert.NotNull(feature);
        Assert.Same(feature, OSFeature.Feature);
    }

    [Fact]
    public void OSFeature_LayeredWindows_Get_ReturnsExpected()
    {
        object feature = OSFeature.LayeredWindows;
        Assert.NotNull(feature);
        Assert.Same(feature, OSFeature.LayeredWindows);
    }

    [Fact]
    public void OSFeature_Themes_Get_ReturnsExpected()
    {
        object feature = OSFeature.Themes;
        Assert.NotNull(feature);
        Assert.Same(feature, OSFeature.Themes);
    }

    public static IEnumerable<TheoryDataRow<object, Version>> GetVersionPresent_TestData()
    {
        yield return new(OSFeature.LayeredWindows, new Version(0, 0, 0, 0));
        yield return new(OSFeature.Themes, new Version(0, 0, 0, 0));
        yield return new(new(), null);
        yield return new(null, null);
    }

    [Theory]
    [MemberData(nameof(GetVersionPresent_TestData))]
    public void OSFeature_GetVersionPresent_Invoke_ReturnsExpected(object feature, Version expected)
    {
        Assert.Equal(expected, OSFeature.Feature.GetVersionPresent(feature));

        // Call again to test caching.
        Assert.Equal(expected, OSFeature.Feature.GetVersionPresent(feature));
    }

    public static IEnumerable<TheoryDataRow<SystemParameter, bool>> IsPresent_TestData()
    {
        yield return new(SystemParameter.DropShadow, true);
        yield return new(SystemParameter.FlatMenu, true);
        yield return new(SystemParameter.FontSmoothingContrastMetric, true);
        yield return new(SystemParameter.FontSmoothingTypeMetric, true);
        yield return new(SystemParameter.MenuFadeEnabled, true);
        yield return new(SystemParameter.SelectionFade, true);
        yield return new(SystemParameter.ToolTipAnimationMetric, true);
        yield return new(SystemParameter.UIEffects, true);
        yield return new(SystemParameter.CaretWidthMetric, true);
        yield return new(SystemParameter.VerticalFocusThicknessMetric, true);
        yield return new(SystemParameter.HorizontalFocusThicknessMetric, true);
        yield return new(SystemParameter.DropShadow - 1, false);
        yield return new(SystemParameter.HorizontalFocusThicknessMetric + 1, false);
    }

    [Theory]
    [MemberData(nameof(IsPresent_TestData))]
    public void OSFeature_IsPresent_Invoke_ReturnsExpected(SystemParameter feature, bool expected)
    {
        Assert.Equal(expected, OSFeature.IsPresent(feature));
    }

    private class SubOSFeature : OSFeature
    {
        public SubOSFeature() : base()
        {
        }
    }
}
