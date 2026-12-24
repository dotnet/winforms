// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing;
using System.Windows.Forms.PropertyGridInternal;
using Moq;

namespace System.Windows.Forms.Tests;

#if NET11_0_OR_GREATER
public class KioskModeManagerTests
{
    [WinFormsFact]
    public void KioskModeManager_Ctor_Default()
    {
        using SubKioskModeManager manager = new();

        Assert.False(manager.AlwaysOn);
        Assert.Null(manager.Container);
        Assert.Null(manager.ContainerControl);
        Assert.False(manager.DesignMode);
        Assert.True(manager.EscapeExitsFullScreen);
        Assert.False(manager.FullScreen);
        Assert.Equal(0, manager.MousePointerAutoHideDelay);
        Assert.Null(manager.Site);
        Assert.Equal(Keys.F11, manager.ToggleFullScreenKeys);
        Assert.False(manager.TopMostInFullScreen);
    }

    [WinFormsFact]
    public void KioskModeManager_Ctor_IContainer()
    {
        // A plain runtime container sites the component without a designer host,
        // so no container control can be inferred from the site.
        using Container container = new();
        using KioskModeManager manager = new(container);

        Assert.Same(container, manager.Container);
        Assert.NotNull(manager.Site);
        Assert.Null(manager.ContainerControl);
    }

    [WinFormsFact]
    public void KioskModeManager_Ctor_NullContainer_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("container", () => new KioskModeManager(null));
    }

    [WinFormsFact]
    public void KioskModeManager_ContainerControl_Set_GetReturnsExpected()
    {
        using Form form = new();
        using KioskModeManager manager = new()
        {
            ContainerControl = form
        };

        Assert.Same(form, manager.ContainerControl);

        manager.ContainerControl = form;
        Assert.Same(form, manager.ContainerControl);

        manager.ContainerControl = null;
        Assert.Null(manager.ContainerControl);
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void KioskModeManager_ContainerControl_PropertyGrid_ShowsUnsitedControl(bool isForm)
    {
        using Container container = new();
        using ContainerControl control = isForm ? new Form() : new UserControl();
        control.Name = "Form1";
        using KioskModeManager manager = new(container) { ContainerControl = control };
        using PropertyGrid grid = new() { PropertySort = PropertySort.Alphabetical, SelectedObject = manager };
        PropertyGridView view = grid.Controls.OfType<PropertyGridView>().Single();
        PropertyDescriptorGridEntry entry = view.TopLevelGridEntries
            .OfType<PropertyDescriptorGridEntry>()
            .Single(e => e.PropertyName == nameof(KioskModeManager.ContainerControl));

        Assert.Equal("Form1", entry.GetPropertyTextValue());
        Assert.Equal([null, control], entry.GetPropertyValueList());
        Assert.Same(control, entry.ConvertTextToValue("Form1"));
        string noneText = entry.GetPropertyTextValue(null);

        entry.SetPropertyTextValue("Form1");
        Assert.Same(control, manager.ContainerControl);
        entry.SetPropertyTextValue(noneText);
        Assert.Null(manager.ContainerControl);
        Assert.Equal([null, control], entry.GetPropertyValueList());
        Assert.Same(control, entry.ConvertTextToValue("Form1"));

        entry.SetPropertyTextValue("Form1");
        Assert.Same(control, manager.ContainerControl);
    }

    [WinFormsFact]
    public void KioskModeManager_ContainerControl_PropertyGrid_MultipleManagersShareUnsitedForm()
    {
        using Form form = new() { Name = "Form1" };
        using KioskModeManager firstManager = new() { ContainerControl = form };
        using KioskModeManager secondManager = new() { ContainerControl = form };
        using PropertyGrid grid = new()
        {
            PropertySort = PropertySort.Alphabetical,
            SelectedObjects = [firstManager, secondManager]
        };
        PropertyGridView view = grid.Controls.OfType<PropertyGridView>().Single();
        GridEntry entry = view.TopLevelGridEntries
            .Single(e => e.PropertyName == nameof(KioskModeManager.ContainerControl));

        Assert.Equal("Form1", entry.GetPropertyTextValue());
        Assert.Equal([null, form], entry.GetPropertyValueList());
        Assert.Same(form, entry.ConvertTextToValue("Form1"));

        entry.SetPropertyTextValue(entry.GetPropertyTextValue(null));
        Assert.Null(firstManager.ContainerControl);
        Assert.Null(secondManager.ContainerControl);
        Assert.Equal([null, form], entry.GetPropertyValueList());
        Assert.Same(form, entry.ConvertTextToValue("Form1"));

        entry.SetPropertyTextValue("Form1");
        Assert.Same(form, firstManager.ContainerControl);
        Assert.Same(form, secondManager.ContainerControl);
        Assert.Equal("Form1", entry.GetPropertyTextValue());
    }

    [WinFormsFact]
    public void KioskModeManager_ContainerControl_PropertyGrid_ListsFormControlsAndRefreshesProperties()
    {
        using Form form = new() { Name = "Form1" };
        using Panel panel = new();
        using UserControl nested = new() { Name = "userControl1" };
        using KioskModeManager manager = new() { ContainerControl = form };
        using PropertyGrid grid = new()
        {
            Name = "propertyGrid1",
            PropertySort = PropertySort.Alphabetical,
            SelectedObject = manager
        };
        form.Controls.Add(grid);
        form.Controls.Add(panel);
        panel.Controls.Add(nested);
        PropertyGridView view = grid.Controls.OfType<PropertyGridView>().Single();
        PropertyDescriptorGridEntry entry = view.TopLevelGridEntries
            .OfType<PropertyDescriptorGridEntry>()
            .Single(e => e.PropertyName == nameof(KioskModeManager.ContainerControl));

        object[] values = entry.GetPropertyValueList();
        Assert.Equal(4, values.Length);
        Assert.Contains(form, values);
        Assert.Contains(grid, values);
        Assert.Contains(nested, values);

        entry.Expanded = true;
        Assert.Contains(entry.GridItems.Cast<GridItem>(), item => item.Label == nameof(Form.AcceptButton));
        entry.SetPropertyTextValue("propertyGrid1");
        Assert.Same(grid, manager.ContainerControl);
        Assert.Contains(entry.GridItems.Cast<GridItem>(), item => item.Label == nameof(PropertyGrid.PropertySort));
        Assert.DoesNotContain(entry.GridItems.Cast<GridItem>(), item => item.Label == nameof(Form.AcceptButton));

        entry.SetPropertyTextValue(entry.GetPropertyTextValue(null));
        Assert.Null(manager.ContainerControl);
        Assert.Empty(entry.GridItems.Cast<GridItem>());
        Assert.Contains(form, entry.GetPropertyValueList());
        Assert.Contains(nested, entry.GetPropertyValueList());
        entry.SetPropertyTextValue("userControl1");
        Assert.Same(nested, manager.ContainerControl);
        entry.Expanded = true;
        Assert.Contains(entry.GridItems.Cast<GridItem>(), item => item.Label == nameof(UserControl.AutoValidate));
        Assert.DoesNotContain(entry.GridItems.Cast<GridItem>(), item => item.Label == nameof(PropertyGrid.PropertySort));
    }

    [WinFormsFact]
    public void KioskModeManager_ContainerControl_PropertyGrid_ExcludesAmbiguousAndRemovedControls()
    {
        using Form form = new() { Name = "Form1" };
        using UserControl first = new() { Name = "duplicate" };
        using UserControl second = new() { Name = "DUPLICATE" };
        using KioskModeManager manager = new();
        using PropertyGrid grid = new() { Name = "propertyGrid1", SelectedObject = manager, PropertySort = PropertySort.Alphabetical };
        form.Controls.Add(grid);
        form.Controls.Add(first);
        form.Controls.Add(second);
        PropertyGridView view = grid.Controls.OfType<PropertyGridView>().Single();
        PropertyDescriptorGridEntry entry = view.TopLevelGridEntries
            .OfType<PropertyDescriptorGridEntry>()
            .Single(e => e.PropertyName == nameof(KioskModeManager.ContainerControl));

        Assert.Contains(form, entry.GetPropertyValueList());
        Assert.DoesNotContain(first, entry.GetPropertyValueList());
        Assert.DoesNotContain(second, entry.GetPropertyValueList());
        Assert.Null(entry.ConvertTextToValue("duplicate"));

        second.Name = "unique";
        entry.SetPropertyTextValue("unique");
        Assert.Same(second, manager.ContainerControl);
        entry.SetPropertyTextValue(entry.GetPropertyTextValue(null));
        form.Controls.Remove(second);
        Assert.DoesNotContain(second, entry.GetPropertyValueList());
        Assert.Null(entry.ConvertTextToValue("unique"));
    }

    [WinFormsFact]
    public void KioskModeManager_ContainerControl_PropertyGrid_NoneNameIsNotSelectableAsControl()
    {
        using Form control = new();
        using KioskModeManager manager = new() { ContainerControl = control };
        using PropertyGrid grid = new() { PropertySort = PropertySort.Alphabetical, SelectedObject = manager };
        PropertyGridView view = grid.Controls.OfType<PropertyGridView>().Single();
        PropertyDescriptorGridEntry entry = view.TopLevelGridEntries
            .OfType<PropertyDescriptorGridEntry>()
            .Single(e => e.PropertyName == nameof(KioskModeManager.ContainerControl));

        Assert.Single(entry.GetPropertyValueList());
        control.Name = entry.GetPropertyTextValue(null);
        Assert.Single(entry.GetPropertyValueList());
        Assert.Null(entry.ConvertTextToValue(control.Name));
    }

    [WinFormsFact]
    public void KioskModeManager_ContainerControl_PropertyGrid_ReselectsControlOnSeparateForm()
    {
        using Form targetForm = new() { Name = "targetForm" };
        using UserControl target = new() { Name = "target" };
        using UserControl sibling = new() { Name = "sibling" };
        using Form inspector = new() { Name = "inspector" };
        using KioskModeManager manager = new();
        using PropertyGrid grid = new() { Name = "grid", SelectedObject = manager, PropertySort = PropertySort.Alphabetical };
        targetForm.Controls.Add(target);
        targetForm.Controls.Add(sibling);
        inspector.Controls.Add(grid);
        manager.ContainerControl = target;
        PropertyGridView view = grid.Controls.OfType<PropertyGridView>().Single();
        PropertyDescriptorGridEntry entry = view.TopLevelGridEntries
            .OfType<PropertyDescriptorGridEntry>()
            .Single(e => e.PropertyName == nameof(KioskModeManager.ContainerControl));

        entry.SetPropertyTextValue(entry.GetPropertyTextValue(null));
        Assert.Null(manager.ContainerControl);
        Assert.Contains(target, entry.GetPropertyValueList());
        Assert.Contains(sibling, entry.GetPropertyValueList());
        Assert.Contains(inspector, entry.GetPropertyValueList());
        Assert.Same(target, entry.ConvertTextToValue("target"));

        entry.SetPropertyTextValue("target");
        Assert.Same(target, manager.ContainerControl);
        entry.SetPropertyTextValue(entry.GetPropertyTextValue(null));
        targetForm.Controls.Remove(target);
        Assert.DoesNotContain(target, entry.GetPropertyValueList());
        Assert.Null(entry.ConvertTextToValue("target"));
        entry.SetPropertyTextValue("sibling");
        Assert.Same(sibling, manager.ContainerControl);
        targetForm.Controls.Remove(sibling);
        entry.SetPropertyTextValue(entry.GetPropertyTextValue(null));
        Assert.DoesNotContain(sibling, entry.GetPropertyValueList());
        Assert.Null(entry.ConvertTextToValue("sibling"));

        manager.ContainerControl = target;
        targetForm.Controls.Add(target);
        targetForm.Controls.Remove(target);
        entry.SetPropertyTextValue(entry.GetPropertyTextValue(null));
        Assert.DoesNotContain(target, entry.GetPropertyValueList());
        Assert.Null(entry.ConvertTextToValue("target"));

        using Panel panel = new();
        panel.Controls.Add(target);
        targetForm.Controls.Add(panel);
        manager.ContainerControl = target;
        targetForm.Controls.Remove(panel);
        entry.SetPropertyTextValue(entry.GetPropertyTextValue(null));
        Assert.DoesNotContain(target, entry.GetPropertyValueList());
        Assert.Null(entry.ConvertTextToValue("target"));
    }

    [WinFormsFact]
    public void KioskModeManager_ContainerControl_PropertyGrid_PreservesSitedReferences()
    {
        using Container container = new();
        using Form current = new() { Name = "Form1" };
        using Form other = new() { Name = "OtherControlName" };
        container.Add(other, "Form1");
        using KioskModeManager manager = new(container) { ContainerControl = current };
        using PropertyGrid grid = new() { PropertySort = PropertySort.Alphabetical, SelectedObject = manager };
        PropertyGridView view = grid.Controls.OfType<PropertyGridView>().Single();
        PropertyDescriptorGridEntry entry = view.TopLevelGridEntries
            .OfType<PropertyDescriptorGridEntry>()
            .Single(e => e.PropertyName == nameof(KioskModeManager.ContainerControl));

        Assert.Equal(string.Empty, entry.GetPropertyTextValue());
        Assert.DoesNotContain(current, entry.GetPropertyValueList());
        Assert.Contains(other, entry.GetPropertyValueList());
        Assert.Same(other, entry.ConvertTextToValue("Form1"));

        manager.ContainerControl = other;
        Assert.Equal("Form1", entry.GetPropertyTextValue());
        Assert.Same(other, entry.ConvertTextToValue("Form1"));
    }

    [WinFormsFact]
    public void KioskModeManager_ContainerControl_Converter_PreservesReferenceService()
    {
        using Form current = new() { Name = "Form1" };
        using Form other = new();
        using KioskModeManager manager = new() { ContainerControl = current };
        Mock<IReferenceService> references = new();
        references.Setup(r => r.GetName(current)).Returns("designerName");
        references.Setup(r => r.GetReference("designerName")).Returns(current);
        references.Setup(r => r.GetReferences(typeof(ContainerControl))).Returns([current, other]);
        Mock<ITypeDescriptorContext> context = new();
        context.Setup(c => c.Instance).Returns(manager);
        context.Setup(c => c.GetService(typeof(IReferenceService))).Returns(references.Object);
        TypeConverter converter = TypeDescriptor.GetProperties(manager)[nameof(KioskModeManager.ContainerControl)].Converter;

        Assert.Equal("designerName", converter.ConvertToString(context.Object, current));
        Assert.Same(current, converter.ConvertFromString(context.Object, "designerName"));
        TypeConverter.StandardValuesCollection values = converter.GetStandardValues(context.Object);
        Assert.Equal(3, values.Count);
        Assert.Contains(current, values.Cast<object>());
        Assert.Contains(other, values.Cast<object>());
    }

    [WinFormsTheory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public void KioskModeManager_ContainerControl_Converter_DesignerUsesOnlyReferences(int designerContext, bool multipleManagers)
    {
        using Form root = new() { Name = "root" };
        using UserControl privateChild = new() { Name = "privateChild" };
        root.Controls.Add(privateChild);
        using KioskModeManager manager = new() { ContainerControl = root };
        using KioskModeManager runtimeManager = new() { ContainerControl = root };
        Mock<IDesignerHost> host = new();
        Mock<ISite> site = new();
        site.Setup(s => s.DesignMode).Returns(designerContext == 0);
        if (designerContext == 1)
        {
            site.Setup(s => s.GetService(typeof(IDesignerHost))).Returns(host.Object);
        }

        manager.Site = site.Object;
        Mock<IReferenceService> references = new();
        references.Setup(r => r.GetName(root)).Returns("designerRoot");
        references.Setup(r => r.GetReference("designerRoot")).Returns(root);
        references.Setup(r => r.GetReferences(typeof(ContainerControl))).Returns([root]);
        Mock<ITypeDescriptorContext> context = new();
        context.Setup(c => c.Instance).Returns(multipleManagers ? new object[] { runtimeManager, manager } : manager);
        context.Setup(c => c.GetService(typeof(IReferenceService))).Returns(references.Object);
        if (designerContext == 2)
        {
            context.Setup(c => c.GetService(typeof(IDesignerHost))).Returns(host.Object);
        }

        TypeConverter converter = TypeDescriptor.GetProperties(manager)[nameof(KioskModeManager.ContainerControl)].Converter;
        Assert.Equal("designerRoot", converter.ConvertToString(context.Object, root));
        Assert.Same(root, converter.ConvertFromString(context.Object, "designerRoot"));
        Assert.Equal(string.Empty, converter.ConvertToString(context.Object, privateChild));
        Assert.Null(converter.ConvertFromString(context.Object, "privateChild"));
        object[] values = converter.GetStandardValues(context.Object).Cast<object>().ToArray();
        Assert.Equal(2, values.Length);
        Assert.Contains(root, values);
        Assert.Contains(null, values);
    }

    [WinFormsFact]
    public void KioskModeManager_ContainerControl_Converter_LargeTreeRespectsAmbiguityAndReferences()
    {
        using Form root = new() { Name = "root" };
        using KioskModeManager manager = new() { ContainerControl = root };
        for (int i = 0; i < 100; i++)
        {
            root.Controls.Add(new UserControl { Name = $"control{i}" });
        }

        using UserControl duplicate = new() { Name = "CONTROL0" };
        using UserControl referenced = new() { Name = "control1" };
        root.Controls.Add(duplicate);
        Mock<IReferenceService> references = new();
        references.Setup(r => r.GetReference("control1")).Returns(referenced);
        references.Setup(r => r.GetReferences(typeof(ContainerControl))).Returns([referenced]);
        Mock<ITypeDescriptorContext> context = new();
        context.Setup(c => c.Instance).Returns(manager);
        context.Setup(c => c.GetService(typeof(IReferenceService))).Returns(references.Object);
        TypeConverter converter = TypeDescriptor.GetProperties(manager)[nameof(KioskModeManager.ContainerControl)].Converter;

        object[] values = converter.GetStandardValues(context.Object).Cast<object>().ToArray();
        Assert.Equal(101, values.Length);
        Assert.Contains(referenced, values);
        Assert.DoesNotContain(duplicate, values);
        Assert.DoesNotContain(root.Controls[0], values);
        Assert.DoesNotContain(root.Controls[1], values);
        Assert.Null(converter.ConvertFromString(context.Object, "control0"));
        Assert.Same(referenced, converter.ConvertFromString(context.Object, "control1"));
        Assert.Same(root.Controls[99], converter.ConvertFromString(context.Object, "CONTROL99"));
    }

    [WinFormsFact]
    public void KioskModeManager_ContainerControl_SetWithHandler_CallsContainerControlChanged()
    {
        using Form form = new();
        using KioskModeManager manager = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(manager, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };

        manager.ContainerControlChanged += handler;
        manager.ContainerControl = form;
        Assert.Equal(1, callCount);

        manager.ContainerControl = form;
        Assert.Equal(1, callCount);

        manager.ContainerControl = null;
        Assert.Equal(2, callCount);

        manager.ContainerControlChanged -= handler;
        manager.ContainerControl = form;
        Assert.Equal(2, callCount);
    }

    [WinFormsTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3000)]
    public void KioskModeManager_MousePointerAutoHideDelay_Set_GetReturnsExpected(int value)
    {
        using KioskModeManager manager = new()
        {
            MousePointerAutoHideDelay = value
        };

        Assert.Equal(value, manager.MousePointerAutoHideDelay);

        manager.MousePointerAutoHideDelay = value;
        Assert.Equal(value, manager.MousePointerAutoHideDelay);
    }

    [WinFormsTheory]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void KioskModeManager_MousePointerAutoHideDelay_SetNegative_ThrowsArgumentOutOfRangeException(int value)
    {
        // A negative delay is rejected and the previously configured delay is kept.
        using KioskModeManager manager = new()
        {
            MousePointerAutoHideDelay = 500
        };

        Assert.Throws<ArgumentOutOfRangeException>("value", () => manager.MousePointerAutoHideDelay = value);
        Assert.Equal(500, manager.MousePointerAutoHideDelay);
    }

    [WinFormsFact]
    public void KioskModeManager_MousePointerAutoHideDelay_SetPositiveWhenNotFullScreen_StartsTimerOnlyInFullScreen()
    {
        // A positive delay configured before fullscreen does not start the hide timer
        // until the form actually enters fullscreen mode.
        using Form form = new();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            MousePointerAutoHideDelay = 1000
        };

        Assert.Null((object)manager.TestAccessor.Dynamic._mousePointerAutoHideTimer);

        manager.FullScreen = true;
        Timer timer = manager.TestAccessor.Dynamic._mousePointerAutoHideTimer;

        Assert.True(timer.Enabled);
        Assert.Equal(1000, timer.Interval);
    }

    [WinFormsFact]
    public void KioskModeManager_FullScreen_WithZeroMousePointerAutoHideDelay_DoesNotStartTimer()
    {
        // The default delay of zero disables pointer hiding, so fullscreen creates no timer.
        using Form form = new();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            FullScreen = true
        };

        Assert.True(manager.FullScreen);
        Assert.Null((object)manager.TestAccessor.Dynamic._mousePointerAutoHideTimer);
    }

    [WinFormsFact]
    public void KioskModeManager_MousePointerAutoHideTimerTick_InFullScreen_HidesPointerAndStopsTimer()
    {
        // When the hide timer raises its Tick event in fullscreen, the pointer is hidden
        // and the timer stops until mouse activity restarts it.
        using Form form = new();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            MousePointerAutoHideDelay = 1000,
            FullScreen = true
        };
        Timer timer = manager.TestAccessor.Dynamic._mousePointerAutoHideTimer;
        Assert.True(timer.Enabled);

        timer.TestAccessor.Dynamic.OnTick(EventArgs.Empty);

        Assert.True(manager.TestAccessor.Dynamic._isCursorHidden);
        Assert.False(timer.Enabled);
    }

    [WinFormsTheory]
    [InlineData("FullScreen", true)]
    [InlineData("FullScreen", false)]
    [InlineData("ToggleFullScreen", true)]
    [InlineData("ToggleFullScreen", false)]
    [InlineData("Escape", true)]
    [InlineData("Escape", false)]
    public void KioskModeManager_ExitFullScreen_ShowsPointerAndStopsTimer(string exitPath, bool hidePointer)
    {
        // Leaving fullscreen by any route stops a running hide timer or shows a pointer
        // hidden by the component, and ignores a stale timer tick that was already queued.
        using Form form = new();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            MousePointerAutoHideDelay = 1000,
            FullScreen = true
        };
        Timer timer = manager.TestAccessor.Dynamic._mousePointerAutoHideTimer;
        HideMousePointerOrAssertTimerRunning(manager, timer, hidePointer);

        switch (exitPath)
        {
            case "FullScreen":
                manager.FullScreen = false;
                break;
            case "ToggleFullScreen":
                manager.ToggleFullScreen();
                break;
            case "Escape":
                Message message = Message.Create(form.Handle, (int)PInvokeCore.WM_KEYDOWN, (nint)Keys.Escape, 0);
                WithModifierKeysReleased(() => manager.TestAccessor.Dynamic.ProcessMessage(message));
                break;
        }

        Assert.False(manager.FullScreen);
        Assert.False(manager.TestAccessor.Dynamic._isCursorHidden);
        Assert.False(timer.Enabled);

        manager.TestAccessor.Dynamic.OnMousePointerAutoHideTimerTick(null, EventArgs.Empty);
        Assert.False(manager.TestAccessor.Dynamic._isCursorHidden);
    }

    [WinFormsTheory]
    [BoolData]
    public void KioskModeManager_ContainerControl_SetNullInFullScreen_ShowsPointerAndStopsTimer(bool hidePointer)
    {
        // Detaching the component from its fullscreen form stops a running hide timer or
        // shows a pointer hidden by the component.
        using Form form = new();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            MousePointerAutoHideDelay = 1000,
            FullScreen = true
        };
        Timer timer = manager.TestAccessor.Dynamic._mousePointerAutoHideTimer;
        HideMousePointerOrAssertTimerRunning(manager, timer, hidePointer);

        manager.ContainerControl = null;

        Assert.False(manager.FullScreen);
        Assert.False(manager.TestAccessor.Dynamic._isCursorHidden);
        Assert.False(timer.Enabled);
    }

    [WinFormsTheory]
    [BoolData]
    public void KioskModeManager_DisposeInFullScreen_ShowsPointerAndDisposesTimer(bool hidePointer)
    {
        // Disposing the component in fullscreen shows a pointer hidden by the component,
        // and stops, disposes and releases the hide timer.
        using Form form = new();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            MousePointerAutoHideDelay = 1000,
            FullScreen = true
        };
        Timer timer = manager.TestAccessor.Dynamic._mousePointerAutoHideTimer;
        int disposedCallCount = 0;
        timer.Disposed += (sender, e) => disposedCallCount++;
        HideMousePointerOrAssertTimerRunning(manager, timer, hidePointer);

        manager.Dispose();

        Assert.False(manager.TestAccessor.Dynamic._isCursorHidden);
        Assert.Null((object)manager.TestAccessor.Dynamic._mousePointerAutoHideTimer);
        Assert.False(timer.Enabled);
        Assert.Equal(1, disposedCallCount);
    }

    [WinFormsFact]
    public void KioskModeManager_FullScreen_WithMousePointerAutoHideDelay_StartsTimer()
    {
        using Form form = new();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            MousePointerAutoHideDelay = 3000,
            FullScreen = true
        };

        Timer timer = manager.TestAccessor.Dynamic._mousePointerAutoHideTimer;

        Assert.True(timer.Enabled);
        Assert.Equal(3000, timer.Interval);
    }

    [WinFormsFact]
    public void KioskModeManager_MousePointerAutoHideDelay_SetWhileFullScreen_UpdatesTimer()
    {
        using Form form = new();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            MousePointerAutoHideDelay = 1000,
            FullScreen = true
        };

        manager.MousePointerAutoHideDelay = 2500;
        Timer timer = manager.TestAccessor.Dynamic._mousePointerAutoHideTimer;

        Assert.True(timer.Enabled);
        Assert.Equal(2500, timer.Interval);
    }

    [WinFormsFact]
    public void KioskModeManager_MousePointerAutoHideDelay_SetZero_ShowsPointerAndStopsTimer()
    {
        using Form form = new();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            MousePointerAutoHideDelay = 1000,
            FullScreen = true
        };
        manager.TestAccessor.Dynamic.OnMousePointerAutoHideTimerTick(null, EventArgs.Empty);

        manager.MousePointerAutoHideDelay = 0;
        Timer timer = manager.TestAccessor.Dynamic._mousePointerAutoHideTimer;

        Assert.False(manager.TestAccessor.Dynamic._isCursorHidden);
        Assert.False(timer.Enabled);
    }

    [WinFormsTheory]
    [BoolData]
    public void KioskModeManager_MousePointerAutoHideTimerTick_WhenInactive_DoesNotHidePointer(
        bool fullScreen)
    {
        using Form form = new();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            MousePointerAutoHideDelay = fullScreen ? 0 : 1000,
            FullScreen = fullScreen
        };

        manager.TestAccessor.Dynamic.OnMousePointerAutoHideTimerTick(null, EventArgs.Empty);

        Assert.False(manager.TestAccessor.Dynamic._isCursorHidden);
    }

    [WinFormsTheory]
    [InlineData(Keys.F11)]
    [InlineData(Keys.None)]
    [InlineData(Keys.Alt | Keys.Enter)]
    [InlineData(Keys.Control | Keys.Shift | Keys.F)]
    public void KioskModeManager_ToggleFullScreenKeys_Set_GetReturnsExpected(Keys value)
    {
        using KioskModeManager manager = new()
        {
            ToggleFullScreenKeys = value
        };

        Assert.Equal(value, manager.ToggleFullScreenKeys);

        manager.ToggleFullScreenKeys = value;
        Assert.Equal(value, manager.ToggleFullScreenKeys);
    }

    [WinFormsTheory]
    [BoolData]
    public void KioskModeManager_AlwaysOn_Set_GetReturnsExpected(bool value)
    {
        using KioskModeManager manager = new()
        {
            AlwaysOn = value
        };

        Assert.Equal(value, manager.AlwaysOn);

        manager.AlwaysOn = value;
        Assert.Equal(value, manager.AlwaysOn);

        manager.AlwaysOn = !value;
        Assert.Equal(!value, manager.AlwaysOn);
    }

    [WinFormsTheory]
    [InlineData(Keys.Alt | Keys.Enter)]
    [InlineData(Keys.Control | Keys.Shift | Keys.F)]
    public void KioskModeManager_ProcessKeyboardActivity_MatchingKeyCombination_TogglesFullScreen(Keys keys)
    {
        using Form form = new();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            ToggleFullScreenKeys = keys
        };

        manager.TestAccessor.Dynamic.ProcessKeyboardActivity(keys, false);
        Assert.True(manager.FullScreen);

        manager.TestAccessor.Dynamic.ProcessKeyboardActivity(keys & Keys.KeyCode, false);
        Assert.True(manager.FullScreen);

        manager.TestAccessor.Dynamic.ProcessKeyboardActivity(keys, false);
        Assert.False(manager.FullScreen);
    }

    [WinFormsFact]
    public void KioskModeManager_ProcessKeyboardActivity_KeysNone_DoesNotToggleFullScreen()
    {
        using Form form = new();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            ToggleFullScreenKeys = Keys.None
        };

        manager.TestAccessor.Dynamic.ProcessKeyboardActivity(Keys.None, false);

        Assert.False(manager.FullScreen);
    }

    [WinFormsFact]
    public void KioskModeManager_ToggleFullScreen_Form_RestoresExpected()
    {
        using Form form = new()
        {
            Bounds = new Rectangle(10, 20, 300, 200),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            WindowState = FormWindowState.Normal,
            TopMost = false
        };

        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            TopMostInFullScreen = true
        };
        Rectangle screenBounds = Screen.FromRectangle(form.Bounds).Bounds;

        manager.ToggleFullScreen();

        Assert.True(manager.FullScreen);
        Assert.Equal(FormBorderStyle.None, form.FormBorderStyle);
        Assert.True(form.TopMost);
        Assert.Equal(FormWindowState.Normal, form.WindowState);
        Assert.Equal(screenBounds, form.Bounds);

        manager.ToggleFullScreen();

        Assert.False(manager.FullScreen);
        Assert.Equal(FormBorderStyle.FixedDialog, form.FormBorderStyle);
        Assert.False(form.TopMost);
        Assert.Equal(FormWindowState.Normal, form.WindowState);
        Assert.Equal(new Rectangle(10, 20, 300, 200), form.Bounds);
    }

    [WinFormsFact]
    public void KioskModeManager_FullScreen_CoversCompleteScreenBounds()
    {
        using Form form = new()
        {
            Bounds = new Rectangle(10, 20, 300, 200)
        };
        using KioskModeManager manager = new()
        {
            ContainerControl = form
        };
        Rectangle screenBounds = Screen.FromRectangle(form.Bounds).Bounds;

        manager.FullScreen = true;

        Assert.Equal(FormWindowState.Normal, form.WindowState);
        Assert.Equal(screenBounds, form.Bounds);
    }

    [WinFormsFact]
    public void KioskModeManager_FullScreen_MinimizedForm_UsesRestoreMonitor()
    {
        using Form form = new()
        {
            Bounds = new Rectangle(10, 20, 300, 200),
            StartPosition = FormStartPosition.Manual
        };
        form.Show();
        form.WindowState = FormWindowState.Minimized;
        Rectangle restoreBounds = form.RestoreBounds;
        Rectangle screenBounds = Screen.FromRectangle(
            restoreBounds).Bounds;
        using KioskModeManager manager = new()
        {
            ContainerControl = form
        };

        manager.FullScreen = true;

        Assert.Equal(screenBounds, form.Bounds);
    }

    [WinFormsFact]
    public void KioskModeManager_FullScreen_RefreshBounds_ReappliesScreenBounds()
    {
        using Form form = new()
        {
            Bounds = new Rectangle(10, 20, 300, 200)
        };
        Rectangle screenBounds = Screen.FromRectangle(
            form.Bounds).Bounds;
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            FullScreen = true
        };
        form.Bounds = new Rectangle(
            screenBounds.X + 10,
            screenBounds.Y + 10,
            300,
            200);

        manager.TestAccessor.Dynamic.RefreshFullScreenBounds();

        Assert.Equal(screenBounds, form.Bounds);
    }

    [WinFormsFact]
    public void KioskModeManager_FullScreen_StatusStripDropDown_RemainsAttached()
    {
        using Form form = new()
        {
            Bounds = new Rectangle(10, 20, 300, 200)
        };
        using StatusStrip statusStrip = new();
        using ToolStripDropDownButton dropDownButton = new("Options");
        dropDownButton.DropDownItems.Add("First");
        statusStrip.Items.Add(dropDownButton);
        form.Controls.Add(statusStrip);
        using KioskModeManager manager = new()
        {
            ContainerControl = form
        };

        form.Show();
        manager.FullScreen = true;
        dropDownButton.ShowDropDown();

        Rectangle itemScreenBounds = statusStrip.RectangleToScreen(dropDownButton.Bounds);
        Assert.InRange(
            Math.Abs(dropDownButton.DropDown.Bounds.Bottom - itemScreenBounds.Top),
            0,
            1);
    }

    [WinFormsFact]
    public void KioskModeManager_ToggleFullScreen_UserControlContainer_UsesParentForm()
    {
        using Form form = new();
        using UserControl userControl = new();
        form.Controls.Add(userControl);
        using KioskModeManager manager = new()
        {
            ContainerControl = userControl
        };

        manager.ToggleFullScreen();

        Assert.True(manager.FullScreen);
        Assert.Equal(FormBorderStyle.None, form.FormBorderStyle);
    }

    [WinFormsFact]
    public void KioskModeManager_ToggleFullScreen_UserControlContainerParentedAfterSet_UsesParentForm()
    {
        using Form form = new();
        using UserControl userControl = new();
        using KioskModeManager manager = new()
        {
            ContainerControl = userControl
        };

        form.Controls.Add(userControl);
        manager.ToggleFullScreen();

        Assert.True(manager.FullScreen);
        Assert.Equal(FormBorderStyle.None, form.FormBorderStyle);
    }

    [WinFormsFact]
    public void KioskModeManager_FullScreen_SetBeforeUserControlIsParented_EntersWhenParented()
    {
        using Form form = new();
        using UserControl userControl = new();
        using KioskModeManager manager = new()
        {
            ContainerControl = userControl,
            FullScreen = true
        };

        form.Controls.Add(userControl);

        Assert.True(manager.FullScreen);
        Assert.Equal(FormBorderStyle.None, form.FormBorderStyle);
    }

    [WinFormsFact]
    public void KioskModeManager_FullScreen_UserControlReparented_TransfersToNewForm()
    {
        using Form firstForm = new()
        {
            FormBorderStyle = FormBorderStyle.FixedDialog
        };
        using Form secondForm = new();
        using UserControl userControl = new();
        firstForm.Controls.Add(userControl);
        using KioskModeManager manager = new()
        {
            ContainerControl = userControl,
            FullScreen = true
        };

        secondForm.Controls.Add(userControl);

        Assert.True(manager.FullScreen);
        Assert.Equal(FormBorderStyle.FixedDialog, firstForm.FormBorderStyle);
        Assert.Equal(FormBorderStyle.None, secondForm.FormBorderStyle);
    }

    [WinFormsFact]
    public void KioskModeManager_FullScreen_AncestorReparented_TransfersToNewForm()
    {
        using Form firstForm = new()
        {
            FormBorderStyle = FormBorderStyle.FixedDialog
        };
        using Form secondForm = new();
        using Panel panel = new();
        using UserControl userControl = new();
        panel.Controls.Add(userControl);
        firstForm.Controls.Add(panel);
        using KioskModeManager manager = new()
        {
            ContainerControl = userControl,
            FullScreen = true
        };

        secondForm.Controls.Add(panel);

        Assert.True(manager.FullScreen);
        Assert.Equal(FormBorderStyle.FixedDialog, firstForm.FormBorderStyle);
        Assert.Equal(FormBorderStyle.None, secondForm.FormBorderStyle);
    }

    [WinFormsFact]
    public void KioskModeManager_FullScreen_SetBeforeAncestorIsParented_EntersWhenParented()
    {
        using Form form = new();
        using Panel panel = new();
        using UserControl userControl = new();
        panel.Controls.Add(userControl);
        using KioskModeManager manager = new()
        {
            ContainerControl = userControl,
            FullScreen = true
        };

        form.Controls.Add(panel);

        Assert.True(manager.FullScreen);
        Assert.Equal(FormBorderStyle.None, form.FormBorderStyle);
    }

    [WinFormsFact]
    public void KioskModeManager_ContainerControl_SetWhileFullScreen_RestoresPreviousForm()
    {
        using Form form = new()
        {
            Bounds = new Rectangle(10, 20, 300, 200),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            WindowState = FormWindowState.Normal
        };

        using KioskModeManager manager = new()
        {
            ContainerControl = form
        };

        manager.ToggleFullScreen();
        Assert.True(manager.FullScreen);

        manager.ContainerControl = null;

        Assert.False(manager.FullScreen);
        Assert.Equal(FormBorderStyle.FixedDialog, form.FormBorderStyle);
        Assert.Equal(FormWindowState.Normal, form.WindowState);
        Assert.Equal(new Rectangle(10, 20, 300, 200), form.Bounds);
    }

    [WinFormsFact]
    public void KioskModeManager_ContainerControl_Set_DoesNotChangeFormKeyPreview()
    {
        using Form form = new()
        {
            KeyPreview = false
        };

        using KioskModeManager manager = new()
        {
            ContainerControl = form
        };

        Assert.False(form.KeyPreview);
    }

    [WinFormsFact]
    public void KioskModeManager_FullScreen_SetTrueThenFalse_EntersAndExitsFullScreen()
    {
        using Form form = new()
        {
            Bounds = new Rectangle(10, 20, 300, 200),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            WindowState = FormWindowState.Normal
        };

        using KioskModeManager manager = new()
        {
            ContainerControl = form
        };

        manager.FullScreen = true;

        Assert.True(manager.FullScreen);
        Assert.Equal(FormBorderStyle.None, form.FormBorderStyle);

        manager.FullScreen = false;

        Assert.False(manager.FullScreen);
        Assert.Equal(FormBorderStyle.FixedDialog, form.FormBorderStyle);
        Assert.Equal(FormWindowState.Normal, form.WindowState);
        Assert.Equal(new Rectangle(10, 20, 300, 200), form.Bounds);
    }

    [WinFormsFact]
    public void KioskModeManager_FullScreen_TopMostDisabled_OverridesAndRestoresFormTopMost()
    {
        using Form form = new()
        {
            TopMost = true
        };
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            TopMostInFullScreen = false
        };

        manager.FullScreen = true;

        Assert.False(form.TopMost);

        manager.FullScreen = false;

        Assert.True(form.TopMost);
    }

    [WinFormsFact]
    public void KioskModeManager_FullScreen_SetWithHandler_CallsFullScreenChanged()
    {
        using Form form = new();
        using KioskModeManager manager = new()
        {
            ContainerControl = form
        };

        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(manager, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };

        manager.FullScreenChanged += handler;

        manager.FullScreen = true;
        Assert.Equal(1, callCount);

        manager.FullScreen = true;
        Assert.Equal(1, callCount);

        manager.FullScreen = false;
        Assert.Equal(2, callCount);

        manager.FullScreenChanged -= handler;
        manager.FullScreen = true;
        Assert.Equal(2, callCount);
    }

    [WinFormsTheory]
    [NewAndDefaultData<EventArgs>]
    public void KioskModeManager_OnContainerControlChanged_Invoke_CallsContainerControlChanged(EventArgs eventArgs)
    {
        using SubKioskModeManager manager = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(manager, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        manager.ContainerControlChanged += handler;
        manager.OnContainerControlChanged(eventArgs);
        Assert.Equal(1, callCount);

        manager.ContainerControlChanged -= handler;
        manager.OnContainerControlChanged(eventArgs);
        Assert.Equal(1, callCount);
    }

    [WinFormsTheory]
    [NewAndDefaultData<EventArgs>]
    public void KioskModeManager_OnFullScreenChanged_Invoke_CallsFullScreenChanged(EventArgs eventArgs)
    {
        using SubKioskModeManager manager = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(manager, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        manager.FullScreenChanged += handler;
        manager.OnFullScreenChanged(eventArgs);
        Assert.Equal(1, callCount);

        manager.FullScreenChanged -= handler;
        manager.OnFullScreenChanged(eventArgs);
        Assert.Equal(1, callCount);
    }

    [WinFormsTheory]
    [InlineData(typeof(Form))]
    [InlineData(typeof(UserControl))]
    [InlineData(typeof(ContainerControl))]
    public void KioskModeManager_Site_Set_AssignsRootComponentAsContainerControl(Type rootType)
    {
        // Any designer root that is a ContainerControl, including composite controls that
        // are not forms, is inferred as the container control and reported once.
        using ContainerControl root = (ContainerControl)Activator.CreateInstance(rootType);
        Mock<IDesignerHost> host = new();
        host.Setup(h => h.RootComponent).Returns(root);

        Mock<ISite> site = new();
        site.Setup(s => s.GetService(typeof(IDesignerHost))).Returns(host.Object);

        using KioskModeManager manager = new();
        int callCount = 0;
        manager.ContainerControlChanged += (sender, e) => callCount++;
        manager.Site = site.Object;

        Assert.Same(root, manager.ContainerControl);
        Assert.Equal(1, callCount);
    }

    [WinFormsFact]
    public void KioskModeManager_Site_Set_DoesNotOverwriteExplicitContainerControl()
    {
        using Form explicitForm = new();
        using Form rootForm = new();
        Mock<IDesignerHost> host = new();
        host.Setup(h => h.RootComponent).Returns(rootForm);

        Mock<ISite> site = new();
        site.Setup(s => s.GetService(typeof(IDesignerHost))).Returns(host.Object);

        using KioskModeManager manager = new()
        {
            ContainerControl = explicitForm
        };

        manager.Site = site.Object;

        Assert.Same(explicitForm, manager.ContainerControl);
    }

    [WinFormsFact]
    public void KioskModeManager_Site_SetWithExplicitNull_DoesNotAssignRootComponent()
    {
        using Form form = new();
        Mock<IDesignerHost> host = new();
        host.Setup(h => h.RootComponent).Returns(form);

        Mock<ISite> site = new();
        site.Setup(s => s.GetService(typeof(IDesignerHost))).Returns(host.Object);

        using KioskModeManager manager = new()
        {
            ContainerControl = null
        };

        manager.Site = site.Object;

        Assert.Null(manager.ContainerControl);
    }

    [WinFormsFact]
    public void KioskModeManager_Site_SetWithoutExplicitContainerControl_UpdatesResolvedRootComponent()
    {
        // Re-siting an inferred manager follows the new designer root and reports each
        // change through ContainerControlChanged.
        using Form firstForm = new();
        using Form secondForm = new();

        Mock<IDesignerHost> firstHost = new();
        firstHost.Setup(h => h.RootComponent).Returns(firstForm);
        Mock<IDesignerHost> secondHost = new();
        secondHost.Setup(h => h.RootComponent).Returns(secondForm);

        Mock<ISite> firstSite = new();
        firstSite.Setup(s => s.GetService(typeof(IDesignerHost))).Returns(firstHost.Object);
        Mock<ISite> secondSite = new();
        secondSite.Setup(s => s.GetService(typeof(IDesignerHost))).Returns(secondHost.Object);

        using KioskModeManager manager = new();
        int callCount = 0;
        manager.ContainerControlChanged += (sender, e) => callCount++;
        manager.Site = firstSite.Object;
        Assert.Same(firstForm, manager.ContainerControl);
        Assert.Equal(1, callCount);

        manager.Site = secondSite.Object;
        Assert.Same(secondForm, manager.ContainerControl);
        Assert.Equal(2, callCount);
    }

    [WinFormsTheory]
    [BoolData]
    public void KioskModeManager_Site_SetInDesignModeWithUserControlRoot_DefersUntilRuntimeInitialization(bool parentBeforeEndInit)
    {
        // A manager dropped on a user control at design time infers the user control and
        // keeps a fullscreen request without touching the hosting form; once the designer
        // site is gone, the request is applied to the hosting form, either at runtime
        // EndInit or when the user control is parented after EndInit.
        using Form form = new()
        {
            FormBorderStyle = FormBorderStyle.FixedDialog
        };
        using UserControl userControl = new();
        using KioskModeManager manager = new();
        ISupportInitialize supportInitialize = manager;
        int callCount = 0;
        manager.FullScreenChanged += (sender, e) => callCount++;

        manager.Site = CreateDesignerSite(userControl, designMode: true);

        Assert.Same(userControl, manager.ContainerControl);

        manager.FullScreen = true;
        if (parentBeforeEndInit)
        {
            form.Controls.Add(userControl);
        }

        Assert.True(manager.FullScreen);
        Assert.Equal(0, callCount);
        Assert.Equal(FormBorderStyle.FixedDialog, form.FormBorderStyle);

        manager.Site = null;

        Assert.True(manager.FullScreen);
        Assert.Equal(0, callCount);
        Assert.Equal(FormBorderStyle.FixedDialog, form.FormBorderStyle);

        supportInitialize.BeginInit();

        Assert.Equal(0, callCount);
        Assert.Equal(FormBorderStyle.FixedDialog, form.FormBorderStyle);

        supportInitialize.EndInit();

        if (!parentBeforeEndInit)
        {
            Assert.True(manager.FullScreen);
            Assert.Equal(0, callCount);
            Assert.Equal(FormBorderStyle.FixedDialog, form.FormBorderStyle);

            form.Controls.Add(userControl);
        }

        Assert.True(manager.FullScreen);
        Assert.Equal(1, callCount);
        Assert.Same(userControl, manager.ContainerControl);
        Assert.Equal(FormBorderStyle.None, form.FormBorderStyle);
    }

    [WinFormsTheory]
    [InlineData(null)]
    [InlineData(typeof(Component))]
    [InlineData(typeof(Control))]
    [InlineData(typeof(Panel))]
    public void KioskModeManager_Site_SetWithNonContainerControlRoot_DoesNotInferContainerControl(Type rootType)
    {
        // Only a designer root that is a ContainerControl can be inferred; other roots
        // leave the property unset, do not replace a previously inferred value, and raise
        // no change notification.
        using IComponent root = rootType is null ? null : (IComponent)Activator.CreateInstance(rootType);
        using Form inferredForm = new();
        using KioskModeManager manager = new();
        int callCount = 0;
        manager.ContainerControlChanged += (sender, e) => callCount++;

        manager.Site = CreateDesignerSite(root);

        Assert.Null(manager.ContainerControl);
        Assert.Equal(0, callCount);

        manager.Site = CreateDesignerSite(inferredForm);

        Assert.Same(inferredForm, manager.ContainerControl);
        Assert.Equal(1, callCount);

        manager.Site = CreateDesignerSite(root);

        Assert.Same(inferredForm, manager.ContainerControl);
        Assert.Equal(1, callCount);
    }

    [WinFormsFact]
    public void KioskModeManager_Site_SetInferred_RaisesChangedAndAllowsExplicitOverride()
    {
        // An inferred container raises ContainerControlChanged but does not count as an
        // explicit choice, so a later explicit assignment wins and survives re-siting.
        using Form rootForm = new();
        using Form explicitForm = new();
        using Form otherRootForm = new();
        using KioskModeManager manager = new();
        int callCount = 0;
        manager.ContainerControlChanged += (sender, e) =>
        {
            Assert.Same(manager, sender);
            callCount++;
        };

        manager.Site = CreateDesignerSite(rootForm);

        Assert.Same(rootForm, manager.ContainerControl);
        Assert.Equal(1, callCount);

        manager.ContainerControl = explicitForm;

        Assert.Same(explicitForm, manager.ContainerControl);
        Assert.Equal(2, callCount);

        manager.Site = CreateDesignerSite(otherRootForm);

        Assert.Same(explicitForm, manager.ContainerControl);
        Assert.Equal(2, callCount);
    }

    [WinFormsFact]
    public void KioskModeManager_ContainerControl_SetExplicitlyToInferredValue_StopsLaterInference()
    {
        // Explicitly assigning the value that was already inferred raises no change
        // notification but still marks it explicit, so a new designer root is ignored.
        using Form rootForm = new();
        using Form otherRootForm = new();
        using KioskModeManager manager = new();
        manager.Site = CreateDesignerSite(rootForm);
        int callCount = 0;
        manager.ContainerControlChanged += (sender, e) => callCount++;

        manager.ContainerControl = rootForm;

        Assert.Equal(0, callCount);

        manager.Site = CreateDesignerSite(otherRootForm);

        Assert.Same(rootForm, manager.ContainerControl);
        Assert.Equal(0, callCount);
    }

    [WinFormsFact]
    public void KioskModeManager_ContainerControl_SetNullAfterInference_StopsLaterInference()
    {
        // Explicitly clearing an inferred container control is an explicit choice, so a
        // later designer root is not inferred again.
        using Form rootForm = new();
        using Form otherRootForm = new();
        using KioskModeManager manager = new();
        manager.Site = CreateDesignerSite(rootForm, designMode: true);
        int callCount = 0;
        manager.ContainerControlChanged += (sender, e) => callCount++;

        manager.ContainerControl = null;

        Assert.Null(manager.ContainerControl);
        Assert.Equal(1, callCount);

        manager.Site = CreateDesignerSite(otherRootForm, designMode: true);

        Assert.Null(manager.ContainerControl);
        Assert.Equal(1, callCount);
    }

    [WinFormsFact]
    public void KioskModeManager_Site_SetNull_KeepsInferredContainerControl()
    {
        // Removing the site does not clear a container control inferred from it.
        using Form rootForm = new();
        using KioskModeManager manager = new();
        manager.Site = CreateDesignerSite(rootForm);
        int callCount = 0;
        manager.ContainerControlChanged += (sender, e) => callCount++;

        manager.Site = null;

        Assert.Null(manager.Site);
        Assert.Same(rootForm, manager.ContainerControl);
        Assert.Equal(0, callCount);
    }

    [WinFormsFact]
    public void KioskModeManager_FullScreen_SetInDesignMode_DefersWithoutChangingForm()
    {
        // In the designer the request is remembered, including across BeginInit/EndInit,
        // but the design surface form is never modified and no transition is reported.
        using Form form = new()
        {
            Bounds = new Rectangle(10, 20, 300, 200),
            FormBorderStyle = FormBorderStyle.FixedDialog
        };
        using SubKioskModeManager manager = new();
        manager.Site = CreateDesignerSite(form, designMode: true);
        ISupportInitialize supportInitialize = manager;
        int callCount = 0;
        manager.FullScreenChanged += (sender, e) => callCount++;

        Assert.True(manager.DesignMode);
        Assert.Same(form, manager.ContainerControl);

        manager.FullScreen = true;

        Assert.True(manager.FullScreen);
        Assert.Equal(FormBorderStyle.FixedDialog, form.FormBorderStyle);
        Assert.Equal(new Rectangle(10, 20, 300, 200), form.Bounds);

        supportInitialize.BeginInit();
        supportInitialize.EndInit();

        Assert.True(manager.FullScreen);
        Assert.Equal(FormBorderStyle.FixedDialog, form.FormBorderStyle);
        Assert.Equal(new Rectangle(10, 20, 300, 200), form.Bounds);
        Assert.Null((object)manager.TestAccessor.Dynamic._messageFilter);
        Assert.Equal(0, callCount);

        manager.ToggleFullScreen();

        Assert.False(manager.FullScreen);
        Assert.Equal(FormBorderStyle.FixedDialog, form.FormBorderStyle);
        Assert.Equal(0, callCount);
    }

    [WinFormsFact]
    public void KioskModeManager_ContainerControl_SetAfterFullScreenRequested_EntersFullScreen()
    {
        // A fullscreen request made before any target exists is kept, and assigning a
        // form afterwards applies it to that form.
        using Form form = new()
        {
            Bounds = new Rectangle(10, 20, 300, 200),
            FormBorderStyle = FormBorderStyle.FixedDialog
        };
        Rectangle screenBounds = Screen.FromRectangle(form.Bounds).Bounds;
        using KioskModeManager manager = new()
        {
            FullScreen = true
        };

        Assert.True(manager.FullScreen);

        manager.ContainerControl = form;

        Assert.True(manager.FullScreen);
        Assert.Equal(FormBorderStyle.None, form.FormBorderStyle);
        Assert.Equal(screenBounds, form.Bounds);
    }

    [WinFormsFact]
    public void KioskModeManager_ContainerControl_ReplaceUnresolvedUserControlWhilePending_EntersAssignedForm()
    {
        // Replacing a user control that has no form yet keeps the pending request and
        // applies it to the newly assigned form exactly once.
        using Form form = new()
        {
            FormBorderStyle = FormBorderStyle.FixedDialog
        };
        using UserControl userControl = new();
        using KioskModeManager manager = new()
        {
            ContainerControl = userControl,
            FullScreen = true
        };
        int callCount = 0;
        manager.FullScreenChanged += (sender, e) => callCount++;

        Assert.True(manager.FullScreen);

        manager.ContainerControl = form;

        Assert.True(manager.FullScreen);
        Assert.Equal(1, callCount);
        Assert.Same(form, manager.ContainerControl);
        Assert.Equal(FormBorderStyle.None, form.FormBorderStyle);
    }

    [WinFormsFact]
    public void KioskModeManager_ContainerControl_SetNullWhileFullScreenPending_CancelsRequest()
    {
        // Clearing the container control cancels a request that is still waiting for a
        // form, so parenting the former user control later does not go fullscreen.
        using Form form = new()
        {
            FormBorderStyle = FormBorderStyle.FixedDialog
        };
        using UserControl userControl = new();
        using KioskModeManager manager = new()
        {
            ContainerControl = userControl,
            FullScreen = true
        };

        Assert.True(manager.FullScreen);

        manager.ContainerControl = null;

        Assert.False(manager.FullScreen);

        form.Controls.Add(userControl);

        Assert.False(manager.FullScreen);
        Assert.Equal(FormBorderStyle.FixedDialog, form.FormBorderStyle);
    }

    [WinFormsFact]
    public void KioskModeManager_FullScreen_UserControlRemovedFromForm_RestoresFormAndKeepsRequest()
    {
        // When the user control leaves its form, that form is restored while the request
        // stays pending and is applied to the next form that hosts the user control.
        using Form firstForm = new()
        {
            Bounds = new Rectangle(10, 20, 300, 200),
            FormBorderStyle = FormBorderStyle.FixedDialog
        };
        using Form secondForm = new()
        {
            FormBorderStyle = FormBorderStyle.Sizable
        };
        using UserControl userControl = new();
        firstForm.Controls.Add(userControl);
        using KioskModeManager manager = new()
        {
            ContainerControl = userControl,
            FullScreen = true
        };
        Assert.Equal(FormBorderStyle.None, firstForm.FormBorderStyle);
        int callCount = 0;
        manager.FullScreenChanged += (sender, e) => callCount++;

        firstForm.Controls.Remove(userControl);

        Assert.True(manager.FullScreen);
        Assert.Equal(1, callCount);
        Assert.Equal(FormBorderStyle.FixedDialog, firstForm.FormBorderStyle);
        Assert.Equal(new Rectangle(10, 20, 300, 200), firstForm.Bounds);

        secondForm.Controls.Add(userControl);

        Assert.True(manager.FullScreen);
        Assert.Equal(2, callCount);
        Assert.Equal(FormBorderStyle.FixedDialog, firstForm.FormBorderStyle);
        Assert.Equal(FormBorderStyle.None, secondForm.FormBorderStyle);
    }

    [WinFormsTheory]
    [BoolData]
    public void KioskModeManager_BeginInit_FullScreenSet_DoesNotEnterUntilEndInit(bool requestBeforeContainerControl)
    {
        // During initialization the request is reported as pending without touching the
        // form or raising FullScreenChanged, whether it is made before or after the
        // container control is assigned; EndInit commits it once.
        using Form form = new()
        {
            Bounds = new Rectangle(10, 20, 300, 200),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            WindowState = FormWindowState.Normal
        };

        using KioskModeManager manager = new();
        ISupportInitialize supportInitialize = manager;
        Rectangle screenBounds = Screen.FromRectangle(form.Bounds).Bounds;
        int callCount = 0;
        manager.FullScreenChanged += (sender, e) => callCount++;

        supportInitialize.BeginInit();
        if (requestBeforeContainerControl)
        {
            manager.FullScreen = true;
            manager.ContainerControl = form;
        }
        else
        {
            manager.ContainerControl = form;
            manager.FullScreen = true;
        }

        Assert.True(manager.FullScreen);
        Assert.Equal(0, callCount);
        Assert.Equal(FormBorderStyle.FixedDialog, form.FormBorderStyle);
        Assert.Equal(FormWindowState.Normal, form.WindowState);
        Assert.Equal(new Rectangle(10, 20, 300, 200), form.Bounds);

        supportInitialize.EndInit();

        Assert.True(manager.FullScreen);
        Assert.Equal(1, callCount);
        Assert.Equal(FormBorderStyle.None, form.FormBorderStyle);
        Assert.Equal(FormWindowState.Normal, form.WindowState);
        Assert.Equal(screenBounds, form.Bounds);
    }

    [WinFormsFact]
    public void KioskModeManager_EndInit_WithoutFullScreenRequest_AttachesWithoutEnteringFullScreen()
    {
        // Assigning the container during initialization defers input monitoring until
        // EndInit, and EndInit alone never makes the form fullscreen.
        using Form form = new()
        {
            FormBorderStyle = FormBorderStyle.FixedDialog
        };
        using KioskModeManager manager = new();
        ISupportInitialize supportInitialize = manager;
        Message keyDownMessage = Message.Create(form.Handle, (int)PInvokeCore.WM_KEYDOWN, (nint)Keys.F11, 0);

        supportInitialize.BeginInit();
        manager.ContainerControl = form;
        WithModifierKeysReleased(() => Application.FilterMessage(ref keyDownMessage));

        Assert.Same(form, manager.ContainerControl);
        Assert.False(manager.FullScreen);

        supportInitialize.EndInit();

        Assert.False(manager.FullScreen);
        Assert.Equal(FormBorderStyle.FixedDialog, form.FormBorderStyle);

        WithModifierKeysReleased(() => Application.FilterMessage(ref keyDownMessage));

        Assert.True(manager.FullScreen);
        Assert.Equal(FormBorderStyle.None, form.FormBorderStyle);
    }

    [WinFormsFact]
    public void KioskModeManager_FullScreen_SetFalseDuringInit_CancelsRequest()
    {
        // A request withdrawn before EndInit is discarded rather than applied, and
        // initialization never forces the form to create its native window.
        using Form form = new()
        {
            FormBorderStyle = FormBorderStyle.FixedDialog
        };
        using KioskModeManager manager = new();
        ISupportInitialize supportInitialize = manager;
        int callCount = 0;
        manager.FullScreenChanged += (sender, e) => callCount++;

        supportInitialize.BeginInit();
        manager.ContainerControl = form;
        manager.FullScreen = true;
        manager.FullScreen = false;

        Assert.False(manager.FullScreen);
        Assert.False(form.IsHandleCreated);

        supportInitialize.EndInit();

        Assert.False(manager.FullScreen);
        Assert.Equal(0, callCount);
        Assert.Equal(FormBorderStyle.FixedDialog, form.FormBorderStyle);
        Assert.False(form.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(typeof(UserControl), false)]
    [InlineData(typeof(UserControl), true)]
    [InlineData(typeof(ContainerControl), false)]
    [InlineData(typeof(ContainerControl), true)]
    public void KioskModeManager_EndInit_FullScreenRequestedWithoutForm_EntersWhenContainerIsParented(
        Type containerType,
        bool requestBeforeContainerControl)
    {
        // If EndInit runs before a composite container has a form, the request stays
        // pending, whether it was made before or after the container was assigned, and
        // is committed once the container is added to a form.
        using Form form = new()
        {
            FormBorderStyle = FormBorderStyle.FixedDialog
        };
        using ContainerControl container = (ContainerControl)Activator.CreateInstance(containerType);
        using KioskModeManager manager = new();
        ISupportInitialize supportInitialize = manager;
        int callCount = 0;
        manager.FullScreenChanged += (sender, e) => callCount++;

        supportInitialize.BeginInit();
        if (requestBeforeContainerControl)
        {
            manager.FullScreen = true;
            manager.ContainerControl = container;
        }
        else
        {
            manager.ContainerControl = container;
            manager.FullScreen = true;
        }

        supportInitialize.EndInit();

        Assert.True(manager.FullScreen);
        Assert.Equal(0, callCount);
        Assert.Equal(FormBorderStyle.FixedDialog, form.FormBorderStyle);

        form.Controls.Add(container);

        Assert.True(manager.FullScreen);
        Assert.Equal(1, callCount);
        Assert.Equal(FormBorderStyle.None, form.FormBorderStyle);
    }

    [WinFormsFact]
    public void KioskModeManager_DisposeWhileFullScreen_RestoresExpected()
    {
        using Form form = new()
        {
            Bounds = new Rectangle(10, 20, 300, 200),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            WindowState = FormWindowState.Normal,
            TopMost = false
        };

        KioskModeManager manager = new()
        {
            ContainerControl = form,
            TopMostInFullScreen = true,
            FullScreen = true
        };
        manager.Dispose();

        Assert.Equal(FormBorderStyle.FixedDialog, form.FormBorderStyle);
        Assert.Equal(FormWindowState.Normal, form.WindowState);
        Assert.Equal(new Rectangle(10, 20, 300, 200), form.Bounds);
        Assert.False(form.TopMost);
    }

    [WinFormsFact]
    public void KioskModeManager_ProcessMessage_KeyDownThenKeyUp_TogglesOnce()
    {
        using Form form = new();
        using KioskModeManager manager = new()
        {
            ContainerControl = form
        };

        Message keyDownMessage = Message.Create(form.Handle, (int)PInvokeCore.WM_KEYDOWN, (nint)Keys.F11, 0);
        Message keyUpMessage = Message.Create(form.Handle, (int)PInvokeCore.WM_KEYUP, (nint)Keys.F11, 0);

        manager.TestAccessor.Dynamic.ProcessMessage(keyDownMessage);
        Assert.True(manager.FullScreen);

        manager.TestAccessor.Dynamic.ProcessMessage(keyUpMessage);
        Assert.True(manager.FullScreen);
    }

    [WinFormsFact]
    public void KioskModeManager_ProcessMessage_RepeatedKeyDown_DoesNotToggleAgain()
    {
        using Form form = new();
        using KioskModeManager manager = new()
        {
            ContainerControl = form
        };

        Message keyDownMessage = Message.Create(form.Handle, (int)PInvokeCore.WM_KEYDOWN, (nint)Keys.F11, 0);
        Message repeatedKeyDownMessage = Message.Create(
            form.Handle,
            (int)PInvokeCore.WM_KEYDOWN,
            (nint)Keys.F11,
            1 << 30);

        manager.TestAccessor.Dynamic.ProcessMessage(keyDownMessage);
        manager.TestAccessor.Dynamic.ProcessMessage(repeatedKeyDownMessage);

        Assert.True(manager.FullScreen);
    }

    [WinFormsFact]
    public void KioskModeManager_ProcessMessage_MouseMove_ShowsHiddenMousePointer()
    {
        using Form form = new();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            MousePointerAutoHideDelay = 1,
            FullScreen = true
        };

        manager.TestAccessor.Dynamic.OnMousePointerAutoHideTimerTick(null, EventArgs.Empty);
        Assert.True(manager.TestAccessor.Dynamic._isCursorHidden);

        Message message = Message.Create(form.Handle, (int)PInvokeCore.WM_MOUSEMOVE, 0, 0);
        manager.TestAccessor.Dynamic.ProcessMessage(message);
        Timer timer = manager.TestAccessor.Dynamic._mousePointerAutoHideTimer;

        Assert.False(manager.TestAccessor.Dynamic._isCursorHidden);
        Assert.True(timer.Enabled);
        Assert.Equal(1, timer.Interval);
    }

    [WinFormsTheory]
    [InlineData((int)PInvokeCore.WM_MOUSEFIRST)]
    [InlineData((int)PInvokeCore.WM_LBUTTONDOWN)]
    [InlineData((int)PInvokeCore.WM_MOUSEWHEEL)]
    [InlineData((int)PInvokeCore.WM_MOUSELAST)]
    public void KioskModeManager_ProcessMessage_MouseActivity_ShowsPointerAndRestartsTimer(int msg)
    {
        // Every mouse message from the managed form shows a hidden pointer and restarts
        // the hide timer. While the countdown is already running, mouse activity rearms
        // the native timer so hiding is postponed.
        using Form form = new();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            MousePointerAutoHideDelay = 1000,
            FullScreen = true
        };
        manager.TestAccessor.Dynamic.OnMousePointerAutoHideTimerTick(null, EventArgs.Empty);
        Timer timer = manager.TestAccessor.Dynamic._mousePointerAutoHideTimer;
        Assert.True(manager.TestAccessor.Dynamic._isCursorHidden);
        Assert.False(timer.Enabled);

        Message message = Message.Create(form.Handle, msg, 0, 0);
        manager.TestAccessor.Dynamic.ProcessMessage(message);

        Assert.False(manager.TestAccessor.Dynamic._isCursorHidden);
        Assert.True(timer.Enabled);
        Assert.Equal(1000, timer.Interval);

        nuint timerId = GetNativeTimerId(timer);
        manager.TestAccessor.Dynamic.ProcessMessage(message);

        Assert.False(manager.TestAccessor.Dynamic._isCursorHidden);
        Assert.True(timer.Enabled);
        Assert.NotEqual(timerId, GetNativeTimerId(timer));
    }

    [WinFormsTheory]
    [InlineData((int)PInvokeCore.WM_MOUSEFIRST - 1)]
    [InlineData((int)PInvokeCore.WM_MOUSELAST + 1)]
    [InlineData((int)PInvokeCore.WM_KEYUP)]
    public void KioskModeManager_ProcessMessage_NonMouseMessage_KeepsPointerHidden(int msg)
    {
        // Messages outside the mouse message range are not mouse activity, so the pointer
        // stays hidden and the hide timer is not restarted.
        using Form form = new();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            MousePointerAutoHideDelay = 1000,
            FullScreen = true
        };
        manager.TestAccessor.Dynamic.OnMousePointerAutoHideTimerTick(null, EventArgs.Empty);
        Timer timer = manager.TestAccessor.Dynamic._mousePointerAutoHideTimer;

        Message message = Message.Create(form.Handle, msg, 0, 0);
        manager.TestAccessor.Dynamic.ProcessMessage(message);

        Assert.True(manager.TestAccessor.Dynamic._isCursorHidden);
        Assert.False(timer.Enabled);
        Assert.True(manager.FullScreen);
    }

    [WinFormsFact]
    public void KioskModeManager_ProcessMessage_MouseMoveFromChildControl_ShowsPointerAndRestartsTimer()
    {
        // Mouse activity over a child control of the managed form counts as activity in
        // the form, so the hidden pointer is shown and the hide timer restarts.
        using Form form = new();
        using Button button = new();
        form.Controls.Add(button);
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            MousePointerAutoHideDelay = 1000,
            FullScreen = true
        };
        manager.TestAccessor.Dynamic.OnMousePointerAutoHideTimerTick(null, EventArgs.Empty);
        Timer timer = manager.TestAccessor.Dynamic._mousePointerAutoHideTimer;
        Assert.True(manager.TestAccessor.Dynamic._isCursorHidden);
        Assert.NotEqual(IntPtr.Zero, form.Handle);
        Assert.True(PInvoke.IsChild(form, button));

        Message message = Message.Create(button.Handle, (int)PInvokeCore.WM_MOUSEMOVE, 0, 0);
        manager.TestAccessor.Dynamic.ProcessMessage(message);

        Assert.False(manager.TestAccessor.Dynamic._isCursorHidden);
        Assert.True(timer.Enabled);
    }

    [WinFormsFact]
    public void KioskModeManager_ProcessMessage_MouseMoveFromUnrelatedWindow_KeepsPointerHidden()
    {
        // Mouse activity in a window outside the managed form does not show the pointer
        // or restart the hide timer.
        using Form form = new();
        using Form otherForm = new();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            MousePointerAutoHideDelay = 1000,
            FullScreen = true
        };
        manager.TestAccessor.Dynamic.OnMousePointerAutoHideTimerTick(null, EventArgs.Empty);
        Timer timer = manager.TestAccessor.Dynamic._mousePointerAutoHideTimer;

        Message message = Message.Create(otherForm.Handle, (int)PInvokeCore.WM_MOUSEMOVE, 0, 0);
        manager.TestAccessor.Dynamic.ProcessMessage(message);

        Assert.True(manager.TestAccessor.Dynamic._isCursorHidden);
        Assert.False(timer.Enabled);
    }

    [WinFormsFact]
    public void KioskModeManager_ProcessMessage_MouseMoveWhenNotFullScreen_DoesNotStartTimer()
    {
        // Outside fullscreen, mouse activity does not start pointer hiding even when a
        // positive delay is configured.
        using Form form = new();
        using KioskModeManager manager = new()
        {
            ContainerControl = form,
            MousePointerAutoHideDelay = 1000
        };

        Message message = Message.Create(form.Handle, (int)PInvokeCore.WM_MOUSEMOVE, 0, 0);
        manager.TestAccessor.Dynamic.ProcessMessage(message);

        Assert.False(manager.FullScreen);
        Assert.False(manager.TestAccessor.Dynamic._isCursorHidden);
        Assert.Null((object)manager.TestAccessor.Dynamic._mousePointerAutoHideTimer);
    }

    private static void HideMousePointerOrAssertTimerRunning(KioskModeManager manager, Timer timer, bool hidePointer)
    {
        if (hidePointer)
        {
            manager.TestAccessor.Dynamic.OnMousePointerAutoHideTimerTick(null, EventArgs.Empty);
            Assert.True(manager.TestAccessor.Dynamic._isCursorHidden);
        }
        else
        {
            Assert.True(timer.Enabled);
            Assert.False(manager.TestAccessor.Dynamic._isCursorHidden);
        }
    }

    private static nuint GetNativeTimerId(Timer timer)
    {
        // Each SetTimer call uses a new identifier, so a changed identifier shows the
        // native countdown was restarted.
        object timerWindow = timer.TestAccessor.Dynamic._timerWindow;
        return timerWindow.TestAccessor.Dynamic._timerID;
    }

    private static unsafe void WithModifierKeysReleased(Action callback)
    {
        // Synthetic key messages are combined with the thread's live modifier state, so
        // clear Shift, Ctrl and Alt for this thread while the message is processed.
        byte[] original = new byte[256];
        byte[] released = new byte[256];
        fixed (byte* originalState = original)
        fixed (byte* releasedState = released)
        {
            Assert.True(PInvoke.GetKeyboardState(originalState));
            original.CopyTo(released, 0);
            foreach (Keys key in (ReadOnlySpan<Keys>)[Keys.ShiftKey, Keys.LShiftKey, Keys.RShiftKey, Keys.ControlKey, Keys.LControlKey, Keys.RControlKey, Keys.Menu, Keys.LMenu, Keys.RMenu])
            {
                released[(int)key] = 0;
            }

            Assert.True(PInvoke.SetKeyboardState(releasedState));
            try
            {
                Assert.Equal(Keys.None, Control.ModifierKeys);
                callback();
            }
            finally
            {
                PInvoke.SetKeyboardState(originalState);
            }
        }
    }

    private static ISite CreateDesignerSite(IComponent rootComponent, bool designMode = false)
    {
        Mock<IDesignerHost> host = new();
        host.Setup(h => h.RootComponent).Returns(rootComponent);

        Mock<ISite> site = new();
        site.Setup(s => s.GetService(typeof(IDesignerHost))).Returns(host.Object);
        site.Setup(s => s.DesignMode).Returns(designMode);
        return site.Object;
    }

    private class SubKioskModeManager : KioskModeManager
    {
        public new bool DesignMode => base.DesignMode;

        public new void OnContainerControlChanged(EventArgs e)
            => base.OnContainerControlChanged(e);

        public new void OnFullScreenChanged(EventArgs e)
            => base.OnFullScreenChanged(e);
    }
}
#endif
