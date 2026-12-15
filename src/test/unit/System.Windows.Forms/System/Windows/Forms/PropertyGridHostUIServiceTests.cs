// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.Windows.Forms.Design;
using System.Windows.Forms.PropertyGridInternal;
using Moq;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests for how the <see cref="PropertyGrid"/> routes component editor and modal dialog requests to the host's
///  <see cref="IUIService"/>, and how it behaves when no host UI service is available.
/// </summary>
public class PropertyGridHostUIServiceTests
{
    private static ToolStripButton GetPropertyPagesButton(PropertyGrid grid)
        => grid.TestAccessor.Dynamic._viewPropertyPagesButton;

    // The grid view resolves IUIService through its own site, which the PropertyGrid site setter does not assign.
    private static PropertyGridView GetGridView(PropertyGrid grid) => grid.Controls.OfType<PropertyGridView>().Single();

    private static ISite CreateGridSite(IUIService uiService)
    {
        Mock<ISite> site = new();
        site.Setup(s => s.GetService(typeof(IUIService))).Returns(uiService);
        return site.Object;
    }

    private static ISite CreateComponentSite(IComponentChangeService changeService)
    {
        Mock<ISite> site = new();
        site.Setup(s => s.GetService(typeof(IComponentChangeService))).Returns(changeService);
        return site.Object;
    }

    // A successful edit is reported exactly once with the grid's (component-only) arguments; an unsuccessful edit
    // must not be reported at all, with any arguments.
    private static void VerifyChangeNotifications(Mock<IComponentChangeService> changeService, object component, bool expected)
    {
        if (expected)
        {
            changeService.Verify(c => c.OnComponentChanging(component, null), Times.Once());
            changeService.Verify(c => c.OnComponentChanged(component, null, null, null), Times.Once());
        }

        changeService.Verify(
            c => c.OnComponentChanging(It.IsAny<object>(), It.IsAny<MemberDescriptor>()),
            Times.Exactly(expected ? 1 : 0));
        changeService.Verify(
            c => c.OnComponentChanged(It.IsAny<object>(), It.IsAny<MemberDescriptor>(), It.IsAny<object>(), It.IsAny<object>()),
            Times.Exactly(expected ? 1 : 0));
    }

    // Scenario: When the host provides IUIService, its CanShowComponentEditor answer alone decides whether the property
    // pages button is enabled, whether or not the selected object declares a component editor of its own.
    [WinFormsTheory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void PropertyGrid_SelectedObject_HostUIService_UsesCanShowComponentEditor(bool hasEditor, bool hostAnswer)
    {
        object selected = hasEditor ? new ComponentWithFormsEditor() : new PlainComponent();
        Mock<IUIService> uiService = new();
        uiService.Setup(s => s.CanShowComponentEditor(selected)).Returns(hostAnswer);

        using PropertyGrid grid = new() { Site = CreateGridSite(uiService.Object) };
        grid.SelectedObject = selected;

        GetPropertyPagesButton(grid).Enabled.Should().Be(hostAnswer);
        uiService.Verify(s => s.CanShowComponentEditor(selected), Times.Once());
        uiService.Verify(s => s.CanShowComponentEditor(It.Is<object>(o => o != selected)), Times.Never());
    }

    // Scenario: Without a host IUIService, the property pages button is enabled only when the selected object
    // declares a component editor through TypeDescriptor.
    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void PropertyGrid_SelectedObject_NoUIService_UsesTypeDescriptorEditor(bool hasEditor)
    {
        object selected = hasEditor ? new ComponentWithFormsEditor() : new PlainComponent();

        using PropertyGrid grid = new();
        grid.SelectedObject = selected;

        GetPropertyPagesButton(grid).Enabled.Should().Be(hasEditor);
    }

    // Scenario: Component editors only apply to a single selected object. Moving from an enabled single selection to
    // several objects (or to no selection) disables the button without consulting the host again.
    [WinFormsFact]
    public void PropertyGrid_SelectedObjects_MultipleOrNone_DisablesButtonWithoutQueryingHost()
    {
        PlainComponent first = new();
        PlainComponent second = new();
        Mock<IUIService> uiService = new();
        uiService.Setup(s => s.CanShowComponentEditor(It.IsAny<object>())).Returns(true);

        using PropertyGrid grid = new() { Site = CreateGridSite(uiService.Object) };
        grid.SelectedObject = first;
        GetPropertyPagesButton(grid).Enabled.Should().BeTrue();

        grid.SelectedObjects = [first, second];
        GetPropertyPagesButton(grid).Enabled.Should().BeFalse();

        grid.SelectedObject = second;
        GetPropertyPagesButton(grid).Enabled.Should().BeTrue();

        grid.SelectedObjects = [];
        GetPropertyPagesButton(grid).Enabled.Should().BeFalse();

        uiService.Verify(s => s.CanShowComponentEditor(first), Times.Once());
        uiService.Verify(s => s.CanShowComponentEditor(second), Times.Once());
        uiService.Verify(s => s.CanShowComponentEditor(It.IsAny<object>()), Times.Exactly(2));
    }

    // Scenario: A failure inside the host's CanShowComponentEditor callback is not swallowed; it surfaces to the code
    // that changed the selection.
    [WinFormsFact]
    public void PropertyGrid_SelectedObject_HostCanShowComponentEditorThrows_PropagatesException()
    {
        PlainComponent selected = new();
        InvalidOperationException failure = new("host failure");
        Mock<IUIService> uiService = new();
        uiService.Setup(s => s.CanShowComponentEditor(selected)).Throws(failure);

        using PropertyGrid grid = new() { Site = CreateGridSite(uiService.Object) };

        Action action = () => grid.SelectedObject = selected;

        action.Should().Throw<InvalidOperationException>().Which.Should().BeSameAs(failure);
    }

    // Scenario: Clicking the property pages button asks the host to show the component editor for the selected object,
    // owned by the grid, instead of running the object's own editor locally. Only a successful edit is reported to the
    // component's change service.
    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void PropertyGrid_PropertyPagesClick_HostUIService_RoutesShowComponentEditor(bool hostResult)
    {
        Mock<IComponentChangeService> changeService = new();
        ComponentWithFormsEditor selected = new() { Site = CreateComponentSite(changeService.Object) };
        Mock<IUIService> uiService = new();
        uiService.Setup(s => s.CanShowComponentEditor(selected)).Returns(true);

        using PropertyGrid grid = new() { Site = CreateGridSite(uiService.Object) };
        uiService.Setup(s => s.ShowComponentEditor(selected, grid)).Returns(hostResult);
        grid.SelectedObject = selected;

        GetPropertyPagesButton(grid).PerformClick();

        uiService.Verify(s => s.ShowComponentEditor(selected, grid), Times.Once());
        uiService.Verify(s => s.ShowComponentEditor(It.IsAny<object>(), It.IsAny<IWin32Window>()), Times.Once());
        uiService.Verify(s => s.ShowError(It.IsAny<Exception>(), It.IsAny<string>()), Times.Never());
        selected.EditCount.Should().Be(0);
        VerifyChangeNotifications(changeService, selected, expected: hostResult);
    }

    // Scenario: If the component change is cancelled by checkout, the grid stops after OnComponentChanging and does not
    // report the change as completed.
    [WinFormsFact]
    public void PropertyGrid_PropertyPagesClick_ChangeCanceled_DoesNotRaiseComponentChanged()
    {
        Mock<IComponentChangeService> changeService = new();
        changeService
            .Setup(c => c.OnComponentChanging(It.IsAny<object>(), It.IsAny<MemberDescriptor>()))
            .Throws(CheckoutException.Canceled);
        PlainComponent selected = new() { Site = CreateComponentSite(changeService.Object) };
        Mock<IUIService> uiService = new();
        uiService.Setup(s => s.CanShowComponentEditor(selected)).Returns(true);

        using PropertyGrid grid = new() { Site = CreateGridSite(uiService.Object) };
        uiService.Setup(s => s.ShowComponentEditor(selected, grid)).Returns(true);
        grid.SelectedObject = selected;

        GetPropertyPagesButton(grid).PerformClick();

        changeService.Verify(c => c.OnComponentChanging(selected, null), Times.Once());
        changeService.Verify(
            c => c.OnComponentChanged(It.IsAny<object>(), It.IsAny<MemberDescriptor>(), It.IsAny<object>(), It.IsAny<object>()),
            Times.Never());
        uiService.Verify(s => s.ShowError(It.IsAny<Exception>(), It.IsAny<string>()), Times.Never());
    }

    // Scenario: When the host's ShowComponentEditor callback fails, the grid reports the original exception through the
    // host's ShowError with the property page failure message instead of throwing or notifying a change.
    [WinFormsFact]
    public void PropertyGrid_PropertyPagesClick_HostShowComponentEditorThrows_RoutesToShowError()
    {
        Mock<IComponentChangeService> changeService = new();
        PlainComponent selected = new() { Site = CreateComponentSite(changeService.Object) };
        InvalidOperationException failure = new("host failure");
        Mock<IUIService> uiService = new();
        uiService.Setup(s => s.CanShowComponentEditor(selected)).Returns(true);

        using PropertyGrid grid = new() { Site = CreateGridSite(uiService.Object) };
        uiService.Setup(s => s.ShowComponentEditor(selected, grid)).Throws(failure);
        grid.SelectedObject = selected;

        GetPropertyPagesButton(grid).PerformClick();

        uiService.Verify(s => s.ShowError(failure, SR.ErrorPropertyPageFailed), Times.Once());
        uiService.Verify(s => s.ShowError(It.IsAny<Exception>(), It.IsAny<string>()), Times.Once());
        uiService.Verify(s => s.ShowError(It.IsAny<Exception>()), Times.Never());
        uiService.Verify(s => s.ShowError(It.IsAny<string>()), Times.Never());
        changeService.Verify(c => c.OnComponentChanging(It.IsAny<object>(), It.IsAny<MemberDescriptor>()), Times.Never());
        changeService.Verify(
            c => c.OnComponentChanged(It.IsAny<object>(), It.IsAny<MemberDescriptor>(), It.IsAny<object>(), It.IsAny<object>()),
            Times.Never());
    }

    // Scenario: Without a host IUIService, the grid invokes a Windows Forms component editor directly, passing itself as
    // the owner, and reports a successful edit to the component's change service.
    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void PropertyGrid_PropertyPagesClick_NoUIService_InvokesWindowsFormsComponentEditor(bool editorResult)
    {
        Mock<IComponentChangeService> changeService = new();
        ComponentWithFormsEditor selected = new()
        {
            Site = CreateComponentSite(changeService.Object),
            EditorResult = editorResult
        };

        using PropertyGrid grid = new();
        grid.SelectedObject = selected;

        GetPropertyPagesButton(grid).PerformClick();

        selected.EditCount.Should().Be(1);
        selected.LastOwner.Should().BeSameAs(grid);
        selected.LastContext.Should().BeNull();
        VerifyChangeNotifications(changeService, selected, expected: editorResult);
    }

    // Scenario: Without a host IUIService, a plain (non Windows Forms) component editor is invoked through its
    // owner-less EditComponent overload.
    [WinFormsFact]
    public void PropertyGrid_PropertyPagesClick_NoUIService_InvokesPlainComponentEditor()
    {
        ComponentWithPlainEditor selected = new();

        using PropertyGrid grid = new();
        grid.SelectedObject = selected;

        GetPropertyPagesButton(grid).Enabled.Should().BeTrue();

        GetPropertyPagesButton(grid).PerformClick();

        selected.EditCount.Should().Be(1);
    }

    // Scenario: The grid view's editor service hands modal editor dialogs to the host's IUIService and returns the
    // host's DialogResult unchanged. The dialog is disabled so an accidental local ShowDialog would fail instead of
    // opening a window.
    [WinFormsTheory]
    [InlineData(DialogResult.OK)]
    [InlineData(DialogResult.Cancel)]
    [InlineData(DialogResult.None)]
    public void PropertyGridView_ShowDialog_HostUIService_ReturnsHostResult(DialogResult hostResult)
    {
        using PropertyGrid grid = new();
        PropertyGridView gridView = GetGridView(grid);
        using Form dialog = new() { Enabled = false };
        Mock<IUIService> uiService = new();
        uiService.Setup(s => s.ShowDialog(dialog)).Returns(hostResult);
        gridView.Site = CreateGridSite(uiService.Object);

        DialogResult result = gridView.ShowDialog(dialog);

        result.Should().Be(hostResult);
        uiService.Verify(s => s.ShowDialog(dialog), Times.Once());
        uiService.Verify(s => s.ShowDialog(It.IsAny<Form>()), Times.Once());
        dialog.IsHandleCreated.Should().BeFalse();
    }

    // Scenario: A failure inside the host's ShowDialog callback propagates to the editor that requested the dialog;
    // the grid view does not fall back to showing the dialog itself.
    [WinFormsFact]
    public void PropertyGridView_ShowDialog_HostShowDialogThrows_Propagates()
    {
        using PropertyGrid grid = new();
        PropertyGridView gridView = GetGridView(grid);
        using Form dialog = new() { Enabled = false };
        InvalidOperationException failure = new("host failure");
        Mock<IUIService> uiService = new();
        uiService.Setup(s => s.ShowDialog(dialog)).Throws(failure);
        gridView.Site = CreateGridSite(uiService.Object);

        Action action = () => gridView.ShowDialog(dialog);

        action.Should().Throw<InvalidOperationException>().Which.Should().BeSameAs(failure);
        dialog.IsHandleCreated.Should().BeFalse();
    }

    // Scenario: Without a host IUIService, the grid view shows the dialog itself. A disabled dialog is rejected by
    // Form.ShowDialog before any window is created, which proves the local fallback was taken.
    [WinFormsFact]
    public void PropertyGridView_ShowDialog_NoUIService_FallsBackToFormShowDialog()
    {
        using PropertyGrid grid = new();
        PropertyGridView gridView = GetGridView(grid);
        using Form dialog = new() { Enabled = false };
        string disabledDialogMessage = Assert.Throws<InvalidOperationException>(() => dialog.ShowDialog()).Message;

        Action action = () => gridView.ShowDialog(dialog);

        action.Should().Throw<InvalidOperationException>().Which.Message.Should().Be(disabledDialogMessage);
        dialog.IsHandleCreated.Should().BeFalse();
    }

    private class PlainComponent : Component
    {
    }

    // Recording properties are hidden so the grid shows no property entries for these fixtures.
    [Editor(typeof(RecordingFormsComponentEditor), typeof(ComponentEditor))]
    private class ComponentWithFormsEditor : Component
    {
        [Browsable(false)]
        public bool EditorResult { get; set; } = true;

        [Browsable(false)]
        public int EditCount { get; set; }

        [Browsable(false)]
        public IWin32Window? LastOwner { get; set; }

        [Browsable(false)]
        public ITypeDescriptorContext? LastContext { get; set; }
    }

    [Editor(typeof(RecordingPlainComponentEditor), typeof(ComponentEditor))]
    private class ComponentWithPlainEditor : Component
    {
        [Browsable(false)]
        public int EditCount { get; set; }
    }

    private class RecordingFormsComponentEditor : WindowsFormsComponentEditor
    {
        public override bool EditComponent(ITypeDescriptorContext? context, object component, IWin32Window? owner)
        {
            ComponentWithFormsEditor target = (ComponentWithFormsEditor)component;
            target.EditCount++;
            target.LastContext = context;
            target.LastOwner = owner;

            return target.EditorResult;
        }
    }

    private class RecordingPlainComponentEditor : ComponentEditor
    {
        public override bool EditComponent(ITypeDescriptorContext? context, object component)
        {
            ((ComponentWithPlainEditor)component).EditCount++;
            return false;
        }
    }
}
