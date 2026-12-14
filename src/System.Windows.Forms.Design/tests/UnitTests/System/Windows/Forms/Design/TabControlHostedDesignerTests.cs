// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.ComponentModel.Design.Serialization;
using System.Drawing;
using System.Drawing.Design;
using Moq;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Tests the tab designers with real designer-host services.
/// </summary>
public class TabControlHostedDesignerTests
{
    [WinFormsFact]
    public void Parenting_RequiresTabPageAndRejectsPageAlreadyInTarget()
    {
        // A tab control accepts a page from another tab control, but not a button or an existing child.
        using DesignSurface surface = new(typeof(DesignerRoot));
        var (host, tabControl, designer) = CreateTabControl(surface);
        var otherTabControl = Assert.IsType<TabControl>(host.CreateComponent(typeof(TabControl)));
        var page = Assert.IsType<TabPage>(host.CreateComponent(typeof(TabPage)));
        var button = Assert.IsType<Button>(host.CreateComponent(typeof(Button)));
        var pageDesigner = Assert.IsType<TabPageDesigner>(host.GetDesigner(page));
        var buttonDesigner = Assert.IsAssignableFrom<ControlDesigner>(host.GetDesigner(button));

        otherTabControl.TabPages.Add(page);
        Assert.True(designer.CanParent(pageDesigner));
        Assert.False(designer.CanParent(buttonDesigner));
        Assert.True(pageDesigner.CanBeParentedTo(designer));
        Assert.False(pageDesigner.CanBeParentedTo(buttonDesigner));
        Assert.False(pageDesigner.CanBeParentedTo(null!));

        tabControl.TabPages.Add(page);
        Assert.Same(tabControl, page.Parent);
        Assert.False(designer.CanParent(pageDesigner));
    }

    [WinFormsFact]
    public void InitializeNewComponent_CreatesTwoHostedPagesAndSelectsFirst()
    {
        // A new design gets two separate, named pages in the host, with the first showing.
        using DesignSurface surface = new(typeof(DesignerRoot));
        var (host, tabControl, designer) = CreateTabControl(surface);

        designer.InitializeNewComponent(null);

        Assert.Equal(2, tabControl.TabCount);
        TabPage firstPage = tabControl.TabPages[0];
        TabPage secondPage = tabControl.TabPages[1];
        Assert.NotSame(firstPage, secondPage);
        Assert.Same(firstPage, tabControl.SelectedTab);
        AssertHostedPage(host, tabControl, firstPage);
        AssertHostedPage(host, tabControl, secondPage);
        Assert.NotEqual(firstPage.Text, secondPage.Text);
    }

    [WinFormsFact]
    public void Verbs_AddSelectsAppendedPageAndRemoveDestroysSelectedPage()
    {
        // The verbs add a last page, remove the selected page, and disable removal when empty.
        using DesignSurface surface = new(typeof(DesignerRoot));
        var (host, tabControl, designer) = CreateTabControl(surface);
        designer.InitializeNewComponent(null);
        TabPage firstPage = tabControl.TabPages[0];
        TabPage secondPage = tabControl.TabPages[1];
        DesignerVerbCollection verbs = designer.Verbs;
        var add = verbs.Cast<DesignerVerb>().Single(verb => verb.Text == SR.TabControlAdd);
        var remove = verbs.Cast<DesignerVerb>().Single(verb => verb.Text == SR.TabControlRemove);
        Assert.True(remove.Enabled);

        add.Invoke();

        Assert.Equal(3, tabControl.TabCount);
        Assert.Same(firstPage, tabControl.TabPages[0]);
        Assert.Same(secondPage, tabControl.TabPages[1]);
        TabPage addedPage = tabControl.TabPages[2];
        Assert.Same(addedPage, tabControl.SelectedTab);
        AssertHostedPage(host, tabControl, addedPage);

        tabControl.SelectedTab = secondPage;
        remove.Invoke();

        Assert.Equal(2, tabControl.TabCount);
        Assert.Same(firstPage, tabControl.TabPages[0]);
        Assert.Same(addedPage, tabControl.TabPages[1]);
        Assert.Same(firstPage, tabControl.SelectedTab);
        Assert.True(secondPage.IsDisposed);
        Assert.DoesNotContain(secondPage, host.Container.Components.Cast<IComponent>());
        Assert.True(remove.Enabled);

        remove.Invoke();
        Assert.Same(addedPage, Assert.Single(tabControl.TabPages.Cast<TabPage>()));
        Assert.Same(addedPage, tabControl.SelectedTab);

        remove.Invoke();
        Assert.Empty(tabControl.TabPages.Cast<TabPage>());
        Assert.Null(tabControl.SelectedTab);
        Assert.False(remove.Enabled);

        add.Invoke();
        Assert.Same(Assert.Single(tabControl.TabPages.Cast<TabPage>()), tabControl.SelectedTab);
        Assert.True(remove.Enabled);
    }

    [WinFormsFact]
    public void GetHitTest_PassesHeaderHitsOnlyWhenTabControlIsSelected()
    {
        // Only a selected tab control passes header hits through for switching; the page body does not.
        using DesignSurface surface = new(typeof(DesignerRoot));
        var (host, tabControl, designer) = CreateTabControl(surface);
        designer.InitializeNewComponent(null);
        var selection = Assert.IsAssignableFrom<ISelectionService>(surface.GetService(typeof(ISelectionService)));
        Rectangle secondTabRect = tabControl.GetTabRect(1);
        Assert.True(secondTabRect.Width > 0 && secondTabRect.Height > 0);
        Point header = tabControl.PointToScreen(GetCenter(secondTabRect));
        Point body = tabControl.PointToScreen(GetCenter(tabControl.DisplayRectangle));

        selection.SetSelectedComponents(new[] { host.RootComponent! }, SelectionTypes.Replace);
        Assert.False((bool)designer.TestAccessor.Dynamic.GetHitTest(header));

        selection.SetSelectedComponents(new[] { tabControl }, SelectionTypes.Replace);
        Assert.True((bool)designer.TestAccessor.Dynamic.GetHitTest(header));
        Assert.False((bool)designer.TestAccessor.Dynamic.GetHitTest(body));
    }

    [WinFormsFact]
    public void AccessibleHeader_SwitchesPageAndSelectsTabControlInDesigner()
    {
        // Switching via an accessible header shows its page and selects the tab control in the designer.
        using DesignSurface surface = new(typeof(DesignerRoot));
        var (host, tabControl, designer) = CreateTabControl(surface);
        designer.InitializeNewComponent(null);
        var selection = Assert.IsAssignableFrom<ISelectionService>(surface.GetService(typeof(ISelectionService)));
        selection.SetSelectedComponents(new[] { host.RootComponent! }, SelectionTypes.Replace);
        Assert.False(selection.GetComponentSelected(tabControl));

        AccessibleObject tabs = tabControl.AccessibilityObject;
        var secondHeader = Assert.IsAssignableFrom<AccessibleObject>(tabs.GetChild(2));
        Assert.Equal(tabControl.TabPages[1].Text, secondHeader.Name);
        Assert.Same(tabControl.TabPages[0], tabControl.SelectedTab);

        secondHeader.DoDefaultAction();

        Assert.Same(tabControl.TabPages[1], tabControl.SelectedTab);
        Assert.True(selection.GetComponentSelected(tabControl));
    }

    [WinFormsFact]
    public void CreateTool_WhenNoPageIsSelected_RejectsButtonTool()
    {
        // A button cannot be dropped directly on an empty tab control and leaves no component behind.
        using DesignSurface surface = new(typeof(DesignerRoot));
        var (host, tabControl, designer) = CreateTabControl(surface);
        ToolboxItem tool = new(typeof(Button));
        int componentCount = host.Container.Components.Count;
        bool creating = false;
        tool.ComponentsCreating += (_, _) => creating = true;

        var exception = Assert.Throws<ArgumentException>(() => { designer.TestAccessor.Dynamic.CreateTool(tool); });

        Assert.Equal(string.Format(SR.TabControlInvalidTabPageType, tool.DisplayName), exception.Message);
        Assert.False(creating);
        Assert.Empty(tabControl.TabPages.Cast<TabPage>());
        Assert.Equal(componentCount, host.Container.Components.Count);
    }

    private static (IDesignerHost Host, TabControl Control, TabControlDesigner Designer) CreateTabControl(DesignSurface surface)
    {
        var host = Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
        int nextName = 0;
        Mock<INameCreationService> names = new();
        names.Setup(service => service.CreateName(host.Container, It.IsAny<Type>()))
            .Returns((IContainer container, Type type) => $"{type.Name}{++nextName}");
        host.AddService(typeof(INameCreationService), names.Object);

        var tabControl = Assert.IsType<TabControl>(host.CreateComponent(typeof(TabControl)));
        var designer = Assert.IsType<TabControlDesigner>(host.GetDesigner(tabControl));
        tabControl.Visible = false;
        _ = tabControl.Handle;

        return (host, tabControl, designer);
    }

    private static void AssertHostedPage(IDesignerHost host, TabControl parent, TabPage page)
    {
        Assert.Same(parent, page.Parent);
        Assert.Same(host.Container, page.Site?.Container);
        Assert.IsType<TabPageDesigner>(host.GetDesigner(page));
        Assert.False(string.IsNullOrEmpty(page.Site?.Name));
        Assert.Equal(page.Site?.Name, page.Text);
    }

    private static Point GetCenter(Rectangle rectangle)
        => new(rectangle.Left + rectangle.Width / 2, rectangle.Top + rectangle.Height / 2);

    /// <summary>
    ///  Provides a nonvisual root so host activation does not install form-designer commands.
    /// </summary>
    [Designer(typeof(DesignerRootDesigner), typeof(IRootDesigner))]
    private sealed class DesignerRoot : Component
    {
    }

    /// <summary>
    ///  Supplies the root designer required by the design surface without creating a view.
    /// </summary>
    private sealed class DesignerRootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }
}
