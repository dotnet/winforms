// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing;
using System.Drawing.Design;
using Moq;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Covers the document designers supplied by Form and UserControl in a designer host.
/// </summary>
public class RootDocumentDesignSurfaceTests
{
    [WinFormsTheory]
    [InlineData(typeof(Form), typeof(FormDocumentDesigner))]
    [InlineData(typeof(UserControl), typeof(UserControlDocumentDesigner))]
    public void RootDesigner_ProvidesHostedViewOnlyForSupportedTechnologies(Type rootType, Type designerType)
    {
        // Each attributed root provides its hosted frame for both supported view requests.
        using DesignSurface surface = CreateSurface(out _);
        IDesignerHost host = LoadRoot(surface, rootType);
        IDesigner? rootDesigner = host.GetDesigner(host.RootComponent!);
        Assert.IsType(designerType, rootDesigner);
        var designer = Assert.IsAssignableFrom<IRootDesigner>(rootDesigner);
        const ViewTechnology PassthroughView = (ViewTechnology)0;
        const ViewTechnology WindowsFormsView = (ViewTechnology)1;

        Assert.Equal<ViewTechnology>([ViewTechnology.Default, WindowsFormsView], designer.SupportedTechnologies);
        var frame = Assert.IsType<DesignerFrame>(surface.View);
        Assert.Same(frame, designer.GetView(ViewTechnology.Default));
        Assert.Same(frame, designer.GetView(WindowsFormsView));
        Assert.Throws<ArgumentException>("technology", () => designer.GetView(PassthroughView));
        Assert.Throws<ArgumentException>("technology", () => designer.GetView((ViewTechnology)42));
    }

    [WinFormsTheory]
    [InlineData(typeof(Form))]
    [InlineData(typeof(UserControl))]
    public void RootDesigner_FiltersChildPropertiesAndRestrictsResizeEdges(Type rootType)
    {
        // A document root hides child-only properties and can only be resized at its bottom and right edges.
        using DesignSurface surface = CreateSurface(out _);
        IDesignerHost host = LoadRoot(surface, rootType);
        var designer = Assert.IsAssignableFrom<DocumentDesigner>(host.GetDesigner(host.RootComponent!));
        PropertyDescriptorCollection properties = TypeDescriptor.GetProperties(host.RootComponent!);

        foreach (string propertyName in new[]
        {
            nameof(Control.Anchor), nameof(Control.Dock), nameof(Control.TabIndex), nameof(Control.TabStop), nameof(Control.Visible)
        })
        {
            PropertyDescriptor property = properties[propertyName]!;
            Assert.False(property.IsBrowsable);
            Assert.Equal(DesignerSerializationVisibility.Hidden, property.SerializationVisibility);
        }

        Assert.Equal(SelectionRules.Visible | SelectionRules.BottomSizeable | SelectionRules.RightSizeable, designer.SelectionRules);
        properties["Locked"]!.SetValue(host.RootComponent, true);
        Assert.Equal(SelectionRules.Visible | SelectionRules.Locked, designer.SelectionRules);
    }

    [WinFormsFact]
    public void FormDesigner_WindowStateIsShadowedWhileEditing()
    {
        // Setting the design-time window state does not maximize the live editing surface.
        using DesignSurface surface = CreateSurface(out _);
        var form = Assert.IsType<Form>(LoadRoot(surface, typeof(Form)).RootComponent);
        PropertyDescriptor windowState = TypeDescriptor.GetProperties(form)[nameof(Form.WindowState)]!;

        windowState.SetValue(form, FormWindowState.Maximized);

        Assert.Equal(FormWindowState.Maximized, windowState.GetValue(form));
        Assert.Equal(FormWindowState.Normal, form.WindowState);
    }

    [WinFormsFact]
    public void UserControlDesigner_SizeEditsClientArea()
    {
        // Design-time Size describes the client area even when a border makes the outer size larger.
        using DesignSurface surface = CreateSurface(out _);
        var control = Assert.IsType<UserControl>(LoadRoot(surface, typeof(UserControl)).RootComponent);
        control.BorderStyle = BorderStyle.FixedSingle;
        PropertyDescriptor size = TypeDescriptor.GetProperties(control)[nameof(Control.Size)]!;
        Size clientSize = new(150, 90);

        size.SetValue(control, clientSize);

        Assert.Equal(clientSize, control.ClientSize);
        Assert.Equal(clientSize, size.GetValue(control));
        Assert.NotEqual(clientSize, control.Size);
    }

    [WinFormsTheory]
    [InlineData(typeof(Form))]
    [InlineData(typeof(UserControl))]
    public void RootDesigner_RegistersTrayUntilLastNonvisualComponentIsRemoved(Type rootType)
    {
        // The host creates one tray on demand, keeps it for the remaining components, and releases it when empty.
        using DesignSurface surface = CreateSurface(out _);
        IDesignerHost host = LoadRoot(surface, rootType);
        Assert.Null(host.GetService(typeof(ComponentTray)));

        IComponent first = host.CreateComponent(typeof(Timer));
        var tray = Assert.IsType<ComponentTray>(host.GetService(typeof(ComponentTray)));
        IComponent second = host.CreateComponent(typeof(Timer));
        Assert.Same(tray, host.GetService(typeof(ComponentTray)));
        Assert.True(tray.IsTrayComponent(first));
        Assert.True(tray.IsTrayComponent(second));

        host.DestroyComponent(first);
        Assert.False(tray.IsDisposed);
        Assert.Same(tray, host.GetService(typeof(ComponentTray)));
        Assert.Equal(1, tray.ComponentCount);
        Assert.True(tray.IsTrayComponent(second));

        host.DestroyComponent(second);
        Assert.True(tray.IsDisposed);
        Assert.Null(host.GetService(typeof(ComponentTray)));
    }

    [WinFormsTheory]
    [InlineData(typeof(Form))]
    [InlineData(typeof(UserControl))]
    public void RootDesigner_TabOrderPreventsToolPlacementUntilClosed(Type rootType)
    {
        // Tab order installs its handler and blocks toolbox placement; closing it restores normal placement.
        Dictionary<CommandID, MenuCommand> commands;
        using (DesignSurface surface = CreateSurface(out commands))
        {
            IDesignerHost host = LoadRoot(surface, rootType);
            var root = Assert.IsAssignableFrom<Control>(host.RootComponent);
            var toolboxUser = Assert.IsAssignableFrom<IToolboxUser>(host.GetDesigner(root));
            MenuCommand tabOrder = commands[StandardCommands.TabOrder];
            ToolboxItem buttonTool = new(typeof(Button));
            Assert.True(toolboxUser.GetToolSupported(buttonTool));
            var existing = Assert.IsType<TextBox>(host.CreateComponent(typeof(TextBox)));
            root.Controls.Add(existing);

            // Route tab-order handler registration away from the event source that refreshes Paste status.
            TabOrder? registeredOverlay = null;
            Mock<IEventHandlerService> handlers = new();
            handlers.Setup(service => service.PushHandler(It.IsAny<object>()))
                .Callback<object>(handler => registeredOverlay = Assert.IsType<TabOrder>(handler));
            host.RemoveService(typeof(IEventHandlerService));
            host.AddService(typeof(IEventHandlerService), handlers.Object);

            tabOrder.Invoke();
            Assert.True(tabOrder.Checked);
            TabOrder overlay = Assert.IsType<TabOrder>(registeredOverlay);
            Assert.Contains(MenuCommands.KeyTabOrderSelect, commands.Keys);
            toolboxUser.ToolPicked(buttonTool);
            Assert.Equal(2, host.Container.Components.Count);
            Assert.Same(existing, Assert.Single(root.Controls));

            tabOrder.Invoke();
            Assert.False(tabOrder.Checked);
            Assert.True(overlay.IsDisposed);
            handlers.Verify(service => service.PopHandler(overlay), Times.Once);
            Assert.DoesNotContain(MenuCommands.KeyTabOrderSelect, commands.Keys);
            toolboxUser.ToolPicked(buttonTool);
            var button = Assert.Single(root.Controls.OfType<Button>());
            Assert.Equal(2, root.Controls.Count);
            Assert.Same(host.Container, button.Site!.Container);
        }

        Assert.Empty(commands);
    }

    private static DesignSurface CreateSurface(out Dictionary<CommandID, MenuCommand> commands)
    {
        DesignSurface surface = new();
        var services = (IServiceContainer)surface.GetService(typeof(IServiceContainer))!;
        var host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;

        // Neither activation nor selection changes should make the designer query the system clipboard.
        Mock<ISelectionService> selection = new();
        selection.SetupGet(service => service.PrimarySelection).Returns(() => host.RootComponent);
        selection.Setup(service => service.GetSelectedComponents()).Returns(Array.Empty<IComponent>());
        services.RemoveService(typeof(ISelectionService));
        services.AddService(typeof(ISelectionService), selection.Object);
        services.AddService(typeof(IDesignerEventService), Mock.Of<IDesignerEventService>());

        // Track registrations without querying clipboard command status.
        Dictionary<CommandID, MenuCommand> registeredCommands = [];
        Mock<IMenuCommandService> menu = new();
        menu.Setup(service => service.AddCommand(It.IsAny<MenuCommand>()))
            .Callback<MenuCommand>(command => registeredCommands.Add(Assert.IsType<CommandID>(command.CommandID), command));
        menu.Setup(service => service.RemoveCommand(It.IsAny<MenuCommand>()))
            .Callback<MenuCommand>(command => registeredCommands.Remove(Assert.IsType<CommandID>(command.CommandID)));
        menu.Setup(service => service.FindCommand(It.IsAny<CommandID>()))
            .Returns<CommandID>(id => registeredCommands.GetValueOrDefault(id));
        services.AddService(typeof(IMenuCommandService), menu.Object);
        commands = registeredCommands;

        Mock<IUIService> ui = new(MockBehavior.Strict);
        ui.SetupGet(service => service.Styles).Returns(new Hashtable());
        services.AddService(typeof(IUIService), ui.Object);

        return surface;
    }

    private static IDesignerHost LoadRoot(DesignSurface surface, Type rootType)
    {
        surface.BeginLoad(rootType);
        Assert.True(surface.IsLoaded, string.Join(Environment.NewLine, surface.LoadErrors.Cast<object>()));
        return Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
    }
}
