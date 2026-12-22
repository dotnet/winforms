// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel;
using System.Drawing;
using Moq;

namespace System.Windows.Forms.Design.Tests;

public class DesignerFrameTests
{
    private readonly Mock<ISite> _mockSite = new();

    private class TestDesignerFrame : DesignerFrame
    {
        public TestDesignerFrame(ISite site) : base(site) { }

        public void TestSetSite(ISite site)
        {
            Site = site;
        }

        public new bool ProcessDialogKey(Keys keyData)
        {
            return base.ProcessDialogKey(keyData);
        }
    }

    private void SetupMocks()
    {
        Mock<IUIService> mockUIService = new();
        mockUIService.Setup(ui => ui.Styles["ArtboardBackground"]).Returns(Color.Red);
        _mockSite.Setup(site => site.GetService(typeof(IUIService))).Returns(mockUIService.Object);
    }

    [Fact]
    public void DesignerFrame_Constructor_SetsTextBackColorAndControls()
    {
        SetupMocks();

        DesignerFrame designerFrame = new(_mockSite.Object);
        try
        {
            designerFrame.Text.Should().Be("DesignerFrame");
            designerFrame.BackColor.Should().Be(Color.Red);

            designerFrame.Controls.Cast<Control>().Should().HaveCount(1);
        }
        finally
        {
            designerFrame.Dispose();
        }
    }

    [Fact]
    public void DesignerFrame_Initialize_SetsDesignerProperties()
    {
        Control control = new();
        DesignerFrame designerFrame = new(_mockSite.Object);
        try
        {
            designerFrame.Initialize(control);

            List<Control> controls = designerFrame.Controls.Cast<Control>().ToList();
            Control? designerRegion = controls.FirstOrDefault(c => c is ScrollableControl);

            designerRegion.Should().NotBeNull();

            Control? containedControl = designerRegion?.Controls.Cast<Control>().FirstOrDefault();
            containedControl.Should().Be(control);

            control.Visible.Should().BeTrue();
            control.Enabled.Should().BeTrue();

            designerFrame.Controls.Cast<Control>().Should().NotContain(control);
        }
        finally
        {
            control.Dispose();
            designerFrame.Dispose();
        }
    }

    [Fact]
    public void DesignerFrame_ProcessDialogKey_ReturnsExpectedResult()
    {
        TestDesignerFrame designerFrame = new(_mockSite.Object);
        try
        {
            bool result = designerFrame.ProcessDialogKey(Keys.Enter);

            result.Should().BeFalse();
        }
        finally
        {
            designerFrame.Dispose();
        }
    }

    [Fact]
    public void DesignerFrame_Constructor_SetsSitePropertyUsingTestSetSite()
    {
        TestDesignerFrame designerFrame = new(_mockSite.Object);
        try
        {
            designerFrame.TestSetSite(_mockSite.Object);

            designerFrame.Site.Should().Be(_mockSite.Object);
        }
        finally
        {
            designerFrame.Dispose();
        }
    }

    [Fact]
    public void DesignerFrame_AddControl_AddsControlToFrame()
    {
        Control control = new();
        DesignerFrame designerFrame = new(_mockSite.Object);
        try
        {
            designerFrame.Controls.Add(control);

            designerFrame.Controls.Cast<Control>().Should().Contain(control);
        }
        finally
        {
            control.Dispose();
            designerFrame.Dispose();
        }
    }

    [Fact]
    public void DesignerFrame_Resize_TriggersExpectedBehavior()
    {
        DesignerFrame designerFrame = new(_mockSite.Object);
        bool resizeEventTriggered = false;

        try
        {
            designerFrame.Resize += (sender, args) => resizeEventTriggered = true;
            designerFrame.Width = 500;

            resizeEventTriggered.Should().BeTrue();
            designerFrame.Width.Should().Be(500);
        }
        finally
        {
            designerFrame.Dispose();
        }
    }

    private static List<ThemedScrollbarWindow> GetThemedScrollbarWindows(DesignerFrame designerFrame) =>
        ((IContainsThemedScrollbarWindows)designerFrame).ThemedScrollbarWindows().Cast<ThemedScrollbarWindow>().ToList();

    [WinFormsFact]
    public void DesignerFrame_ThemedScrollbarWindows_DesignerRegionOnly_ReturnsOnlyTopLevelForRegionHandle()
    {
        // A host asks the frame which windows to theme. Without a component tray, only the scrollable designer
        // region is reported: it is themed itself, but the designed controls inside it must keep their own look.
        using Control view = new();
        using DesignerFrame designerFrame = new(_mockSite.Object);
        designerFrame.Initialize(view);
        Control designerRegion = designerFrame.Controls[0];
        designerRegion.IsHandleCreated.Should().BeFalse();

        List<ThemedScrollbarWindow> windows = GetThemedScrollbarWindows(designerFrame);

        designerRegion.IsHandleCreated.Should().BeTrue();
        windows.Should().ContainSingle();
        windows[0].Handle.Should().Be(designerRegion.Handle);
        windows[0].Handle.Should().NotBe(IntPtr.Zero);
        windows[0].Mode.Should().Be(ThemedScrollbarMode.OnlyTopLevel);
        windows.Select(w => w.Handle).Should().NotContain(view.Handle);
    }

    [WinFormsFact]
    public void DesignerFrame_ThemedScrollbarWindows_WithSplitWindow_ThemesSplitterAndTrayCompletely()
    {
        // When a tray pane is added, the host must theme the splitter and the whole tray (including its children),
        // while still theming only the top-level window of the designer region. Each entry must carry the handle
        // of the exact child window it describes, in the frame's child order.
        using Control tray = new() { Height = 10 };
        using Control trayChild = new();
        tray.Controls.Add(trayChild);
        using Control view = new();
        using DesignerFrame designerFrame = new(_mockSite.Object);
        designerFrame.Initialize(view);
        ((ISplitWindowService)designerFrame).AddSplitWindow(tray);
        Control[] children = designerFrame.Controls.Cast<Control>().ToArray();
        children.Should().HaveCount(3);
        Control designerRegion = children[0];
        Control splitter = children[1];
        splitter.Should().BeOfType<Splitter>();
        children[2].Should().BeSameAs(tray);

        // Create the whole window tree up front (without showing it) so an implementation that walked native
        // descendants would see the nested windows.
        designerFrame.CreateControl();
        designerFrame.IsHandleCreated.Should().BeTrue();
        view.IsHandleCreated.Should().BeTrue();
        trayChild.IsHandleCreated.Should().BeTrue();
        nint viewHandle = view.Handle;
        nint trayChildHandle = trayChild.Handle;

        List<ThemedScrollbarWindow> windows = GetThemedScrollbarWindows(designerFrame);

        windows.Select(w => w.Handle).Should().Equal(designerRegion.Handle, splitter.Handle, tray.Handle);
        windows.Select(w => w.Mode).Should().Equal(
            ThemedScrollbarMode.OnlyTopLevel,
            ThemedScrollbarMode.All,
            ThemedScrollbarMode.All);
        windows.Select(w => w.Handle).Should().NotContain([viewHandle, trayChildHandle]);
        windows.Select(w => w.Handle).Should().OnlyHaveUniqueItems();
    }

    [WinFormsFact]
    public void DesignerFrame_ThemedScrollbarWindows_AfterSplitWindowRemoved_ReturnsOnlyDesignerRegion()
    {
        // Removing the tray pane must drop both the tray and its splitter from the windows reported to the host,
        // and repeated queries return fresh lists that describe the same, still-valid region window.
        using Control tray = new();
        using DesignerFrame designerFrame = new(_mockSite.Object);
        ISplitWindowService splitWindowService = designerFrame;
        splitWindowService.AddSplitWindow(tray);

        // The removed splitter is no longer owned by the frame, so dispose it explicitly.
        using Control splitter = designerFrame.Controls[1];
        GetThemedScrollbarWindows(designerFrame).Should().HaveCount(3);
        nint splitterHandle = splitter.Handle;
        nint trayHandle = tray.Handle;

        splitWindowService.RemoveSplitWindow(tray);
        IEnumerable first = ((IContainsThemedScrollbarWindows)designerFrame).ThemedScrollbarWindows();
        IEnumerable second = ((IContainsThemedScrollbarWindows)designerFrame).ThemedScrollbarWindows();

        first.Should().NotBeSameAs(second);
        List<ThemedScrollbarWindow> windows = first.Cast<ThemedScrollbarWindow>().ToList();
        windows.Should().Equal(second.Cast<ThemedScrollbarWindow>());
        windows.Should().ContainSingle();
        windows[0].Handle.Should().Be(designerFrame.Controls[0].Handle);
        windows[0].Mode.Should().Be(ThemedScrollbarMode.OnlyTopLevel);
        windows.Select(w => w.Handle).Should().NotContain([splitterHandle, trayHandle]);
    }

    [WinFormsFact]
    public void DesignerFrame_ThemedScrollbarWindows_OtherScrollableChild_IsThemedCompletely()
    {
        // Only the frame's own designer region is limited to top-level theming, wherever it sits in the child
        // order. Any other direct child window, even another scrollable control placed first, is reported for
        // full theming, and no child is ever reported as unthemed.
        using ScrollableControl otherScrollable = new();
        using DesignerFrame designerFrame = new(_mockSite.Object);
        Control designerRegion = designerFrame.Controls[0];
        designerFrame.Controls.Add(otherScrollable);
        designerFrame.Controls.SetChildIndex(otherScrollable, 0);
        designerFrame.Controls[1].Should().BeSameAs(designerRegion);

        List<ThemedScrollbarWindow> windows = GetThemedScrollbarWindows(designerFrame);

        windows.Should().HaveCount(2);
        windows[0].Handle.Should().Be(otherScrollable.Handle);
        windows[0].Mode.Should().Be(ThemedScrollbarMode.All);
        windows[1].Handle.Should().Be(designerRegion.Handle);
        windows[1].Mode.Should().Be(ThemedScrollbarMode.OnlyTopLevel);
        windows.Select(w => w.Mode).Should().NotContain(ThemedScrollbarMode.None);
    }

    [Fact]
    public void Designer_ProcessDialogKey()
    {
        TestDesignerFrame designerFrame = new(_mockSite.Object);
        try
        {
            bool result = designerFrame.ProcessDialogKey(Keys.Enter);

            result.Should().BeFalse();
        }
        finally
        {
            designerFrame.Dispose();
        }
    }
}
