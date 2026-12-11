// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Design.Behavior.Tests;

/// <summary>
///  Covers snap-line offset updates and filter compatibility.
/// </summary>
public class SnapLineCompatibilityTests
{
    [Theory]
    [InlineData(SnapLineType.Horizontal, SnapLinePriority.High, true)]
    [InlineData(SnapLineType.Vertical, SnapLinePriority.Always, false)]
    public void SnapLine_AdjustOffset_PreservesMetadata(SnapLineType type, SnapLinePriority priority, bool horizontal)
    {
        // Moving the line repeatedly across its origin does not change its axis, filter, or priority.
        const string Filter = "alignment";
        SnapLine line = new(type, offset: -4, Filter, priority);

        line.AdjustOffset(4);
        Assert.Equal(0, line.Offset);

        line.AdjustOffset(6);
        Assert.Equal(6, line.Offset);

        line.AdjustOffset(0);
        Assert.Equal(6, line.Offset);

        Assert.Equal(type, line.SnapLineType);
        Assert.Equal(horizontal, line.IsHorizontal);
        Assert.Equal(!horizontal, line.IsVertical);
        Assert.Equal(Filter, line.Filter);
        Assert.Equal(priority, line.Priority);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("alignment", "alignment")]
    [InlineData(SnapLine.MarginLeft, SnapLine.MarginRight)]
    [InlineData(SnapLine.MarginLeft, SnapLine.PaddingLeft)]
    public void SnapLine_ShouldSnap_UnlikeAxesRejectCompatibleFilters(string? firstFilter, string? secondFilter)
    {
        // Different axes cannot snap, even if the filters match or both are missing.
        SnapLine vertical = new(SnapLineType.Vertical, offset: 0, firstFilter);
        SnapLine otherVertical = new(SnapLineType.Vertical, offset: 0, secondFilter);
        SnapLine horizontal = new(SnapLineType.Horizontal, offset: 0, secondFilter);

        Assert.True(SnapLine.ShouldSnap(vertical, otherVertical));
        Assert.True(SnapLine.ShouldSnap(otherVertical, vertical));
        Assert.False(SnapLine.ShouldSnap(vertical, horizontal));
        Assert.False(SnapLine.ShouldSnap(horizontal, vertical));
    }

    [Theory]
    [InlineData(SnapLineType.Vertical, SnapLine.PaddingLeft, SnapLine.PaddingLeft)]
    [InlineData(SnapLineType.Vertical, SnapLine.PaddingLeft, SnapLine.PaddingRight)]
    [InlineData(SnapLineType.Horizontal, SnapLine.PaddingTop, SnapLine.PaddingTop)]
    [InlineData(SnapLineType.Horizontal, SnapLine.PaddingTop, SnapLine.PaddingBottom)]
    public void SnapLine_ShouldSnap_PaddingDoesNotMatchPadding(SnapLineType type, string firstFilter, string secondFilter)
    {
        // Padding lines only accept matching margins, not padding from the same or opposite edge.
        SnapLine first = new(type, offset: 0, firstFilter);
        SnapLine second = new(type, offset: 0, secondFilter);

        Assert.False(SnapLine.ShouldSnap(first, second));
        Assert.False(SnapLine.ShouldSnap(second, first));
    }

    [Theory]
    [InlineData("", "", true)]
    [InlineData("", null, false)]
    [InlineData("alignment", "Alignment", false)]
    [InlineData("CustomMargin", "CustomMargin", false)]
    [InlineData("CustomPadding", "CustomPadding", false)]
    public void SnapLine_ShouldSnap_CustomFilterBoundaries(string firstFilter, string? secondFilter, bool expected)
    {
        // Ordinary filter matching is case-sensitive, distinguishes empty from missing, and reserves margin/padding substrings.
        SnapLine first = new(SnapLineType.Baseline, offset: -2, firstFilter, SnapLinePriority.High);
        SnapLine second = new(SnapLineType.Baseline, offset: 3, secondFilter, SnapLinePriority.Always);

        Assert.Equal(expected, SnapLine.ShouldSnap(first, second));
        Assert.Equal(expected, SnapLine.ShouldSnap(second, first));
    }
}
