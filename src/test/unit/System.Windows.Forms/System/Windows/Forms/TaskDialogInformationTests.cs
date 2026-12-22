// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the managed configuration and events for task dialog information.
/// </summary>
public class TaskDialogInformationTests
{
    [Fact]
    public void Expander_ConfigureBeforeBinding_RetainsPositionStateAndButtonText()
    {
        // Configure the expander before showing the page, then restore its defaults.
        TaskDialogExpander expander = new();
        int eventCount = 0;
        expander.ExpandedChanged += (_, _) => eventCount++;

        Assert.Equal(TaskDialogExpanderPosition.AfterText, expander.Position);
        Assert.False(expander.Expanded);
        Assert.Null(expander.ExpandedButtonText);
        Assert.Null(expander.CollapsedButtonText);

        expander.Position = TaskDialogExpanderPosition.AfterFootnote;
        expander.Expanded = true;
        expander.ExpandedButtonText = "Hide details";
        expander.CollapsedButtonText = "Show details";

        Assert.Equal(TaskDialogExpanderPosition.AfterFootnote, expander.Position);
        Assert.True(expander.Expanded);
        Assert.Equal("Hide details", expander.ExpandedButtonText);
        Assert.Equal("Show details", expander.CollapsedButtonText);

        expander.Position = TaskDialogExpanderPosition.AfterText;
        expander.Expanded = false;
        expander.ExpandedButtonText = null;
        expander.CollapsedButtonText = string.Empty;

        Assert.Equal(TaskDialogExpanderPosition.AfterText, expander.Position);
        Assert.False(expander.Expanded);
        Assert.Null(expander.ExpandedButtonText);
        Assert.Equal(string.Empty, expander.CollapsedButtonText);
        Assert.Equal(0, eventCount);
    }

    [Theory]
    [InlineData((TaskDialogExpanderPosition)(-1))]
    [InlineData((TaskDialogExpanderPosition)2)]
    public void Expander_PositionUndefined_RejectsValueAndRetainsPosition(TaskDialogExpanderPosition position)
    {
        // Reject values just outside the defined range without changing the configured position.
        TaskDialogExpander expander = new() { Position = TaskDialogExpanderPosition.AfterFootnote };

        Assert.Throws<InvalidEnumArgumentException>("value", () => expander.Position = position);
        Assert.Equal(TaskDialogExpanderPosition.AfterFootnote, expander.Position);
    }

    [Fact]
    public void Expander_ManagedExpandoNotification_UpdatesStateBeforeRaisingEvent()
    {
        // Deliver both toggle directions to the managed handler without a native notification.
        TaskDialogExpander expander = new("Details");
        List<bool> observedStates = [];
        expander.ExpandedChanged += (sender, args) =>
        {
            Assert.Same(expander, sender);
            Assert.Same(EventArgs.Empty, args);
            observedStates.Add(expander.Expanded);
        };

        expander.HandleExpandoButtonClicked(expanded: true);
        expander.HandleExpandoButtonClicked(expanded: false);

        Assert.Equal(new[] { true, false }, observedStates);
        Assert.False(expander.Expanded);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("\0Hidden", false)]
    [InlineData("Updated\0Suffix", true)]
    [InlineData("Updated", true)]
    public void ExpanderAndFootnote_TextUpdated_ControlsCreationEligibility(string? text, bool isCreatable)
    {
        // Preserve the managed text while using its first character to determine creation eligibility.
        const string InitialText = "Initial details";
        TaskDialogExpander expander = new(InitialText);
        TaskDialogFootnote footnote = new(InitialText);
        Assert.Equal(InitialText, expander.Text);
        Assert.Equal(InitialText, footnote.Text);
        Assert.True(expander.IsCreatable);
        Assert.True(footnote.IsCreatable);

        expander.Text = text;
        footnote.Text = text;

        Assert.Equal(text, expander.Text);
        Assert.Equal(text, footnote.Text);
        Assert.Equal(isCreatable, expander.IsCreatable);
        Assert.Equal(isCreatable, footnote.IsCreatable);
        if (text is not null)
        {
            Assert.Equal(text, expander.ToString());
            Assert.Equal(text, footnote.ToString());
        }

        expander.Text = InitialText;
        footnote.Text = InitialText;
        Assert.True(expander.IsCreatable);
        Assert.True(footnote.IsCreatable);
    }

    [Fact]
    public void Footnote_IconBeforeBinding_CanReplaceAndClearIcon()
    {
        // Replace a standard icon with a zero-handle wrapper before binding, then remove the icon.
        using TaskDialogIcon emptyHandleIcon = new(IntPtr.Zero);
        TaskDialogFootnote footnote = new("Details");
        Assert.Null(footnote.Icon);

        footnote.Icon = TaskDialogIcon.Warning;
        Assert.Same(TaskDialogIcon.Warning, footnote.Icon);

        footnote.Icon = emptyHandleIcon;
        Assert.Same(emptyHandleIcon, footnote.Icon);

        footnote.Icon = null;
        Assert.Null(footnote.Icon);
        Assert.Equal("Details", footnote.Text);
    }

    [Fact]
    public unsafe void Footnote_IconMapping_DistinguishesStandardHandleAndUnspecified()
    {
        // Compare managed footer representations without loading, allocating, or dereferencing an icon.
        using TaskDialogIcon emptyHandleIcon = new(IntPtr.Zero);
        var (standardIcon, standardIsFromHandle) = TaskDialogPage.GetFooterIconValue(TaskDialogIcon.Warning);
        var (standardNone, standardNoneIsFromHandle) = TaskDialogPage.GetFooterIconValue(TaskDialogIcon.None);
        var (handleIcon, handleIsFromHandle) = TaskDialogPage.GetFooterIconValue(emptyHandleIcon);
        var (unspecifiedIcon, unspecifiedIsFromHandle) = TaskDialogPage.GetFooterIconValue(null);

        Assert.Equal<bool?>(false, standardIsFromHandle);
        Assert.Equal((nuint)(ushort)TaskDialogStandardIcon.Warning, (nuint)(char*)standardIcon.pszFooterIcon);
        Assert.Throws<InvalidOperationException>(() => TaskDialogIcon.Warning.IconHandle);
        Assert.Equal<bool?>(false, standardNoneIsFromHandle);
        Assert.Equal(IntPtr.Zero, (IntPtr)(char*)standardNone.pszFooterIcon);
        Assert.Equal<bool?>(true, handleIsFromHandle);
        Assert.Equal(IntPtr.Zero, emptyHandleIcon.IconHandle);
        Assert.True(handleIcon.hFooterIcon.IsNull);
        Assert.Null(unspecifiedIsFromHandle);
        Assert.True(unspecifiedIcon.hFooterIcon.IsNull);
    }

    [Theory]
    [InlineData("Href 3")]
    [InlineData("Href 4")]
    public void Page_OnLinkClicked_ForwardsManagedPayload(string href)
    {
        // Forward the sample's footnote and expander payloads through the managed page event.
        TaskDialogPage page = new();
        TaskDialogLinkClickedEventArgs args = new(href);
        var raised = Assert.Raises<TaskDialogLinkClickedEventArgs>(
            handler => page.LinkClicked += handler,
            handler => page.LinkClicked -= handler,
            () => page.OnLinkClicked(args));

        Assert.Same(page, raised.Sender);
        Assert.Same(args, raised.Arguments);
        Assert.Equal(href, raised.Arguments.LinkHref);
    }
}
