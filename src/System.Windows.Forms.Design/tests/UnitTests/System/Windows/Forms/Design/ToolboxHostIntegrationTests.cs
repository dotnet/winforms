// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.ComponentModel.Design.Serialization;
using System.Drawing.Design;
using Moq;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Covers WinForms designers' interactions with a host-provided toolbox service.
/// </summary>
public class ToolboxHostIntegrationTests
{
    [WinFormsFact]
    public void DocumentDesigner_RegistersAndRemovesHostScopedCreators()
    {
        // A document registers creators for its own host and unregisters them when it closes.
        Dictionary<string, ToolboxItemCreatorCallback> creators = [];
        Mock<IToolboxService> toolbox = new(MockBehavior.Strict);
        using (DesignSurface surface = CreateDocumentSurface())
        {
            IDesignerHost host = Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
            toolbox.Setup(service => service.AddCreator(It.IsAny<ToolboxItemCreatorCallback>(), It.IsAny<string>(), host))
                .Callback<ToolboxItemCreatorCallback, string, IDesignerHost>((creator, format, _) => creators.Add(format, creator));
            toolbox.Setup(service => service.RemoveCreator(It.IsAny<string>(), host))
                .Callback<string, IDesignerHost>((format, _) => Assert.True(creators.Remove(format)));
            host.AddService(typeof(IToolboxService), toolbox.Object);
            surface.BeginLoad(typeof(ToolboxDocument));
            Assert.True(surface.IsLoaded);
            Assert.Equal(3, creators.Count);
            Assert.Contains("CLSID", creators.Keys);

            ToolboxItem item = new(typeof(Button));
            DataObject data = new();
            Assert.Null(creators[OleDragDropHandler.DataFormat](data, OleDragDropHandler.DataFormat));
            object payload = new();
            data.SetData(OleDragDropHandler.DataFormat, autoConvert: false, payload);
            ToolboxItem codeItem = creators[OleDragDropHandler.DataFormat](data, OleDragDropHandler.DataFormat);
            Mock<IDesignerSerializationService> serialization = new(MockBehavior.Strict);
            serialization.Setup(service => service.Deserialize(payload)).Returns(Array.Empty<IComponent>());
            host.AddService(typeof(IDesignerSerializationService), serialization.Object);

            Assert.Empty(codeItem.CreateComponents(host)!);
            serialization.Verify(service => service.Deserialize(payload), Times.Once);

            Mock<IDataObject> nestedSource = new(MockBehavior.Strict);
            nestedSource.Setup(value => value.GetData(OleDragDropHandler.NestedToolboxItemFormat, false)).Returns(item);
            DataObject nestedData = new(nestedSource.Object);
            Assert.Same(item, creators[OleDragDropHandler.NestedToolboxItemFormat](nestedData, OleDragDropHandler.NestedToolboxItemFormat));
            Assert.Same(item, creators[OleDragDropHandler.DataFormat](nestedData, OleDragDropHandler.DataFormat));
        }

        Assert.Empty(creators);
    }

    [WinFormsFact]
    public void DocumentDesigner_GetToolSupported_UsesDerivedDesignerDecision()
    {
        // The host can ask the root designer whether an item is supported before offering it.
        using DesignSurface surface = CreateDocumentSurface();
        surface.BeginLoad(typeof(ToolboxDocument));
        Assert.True(surface.IsLoaded);
        IDesignerHost host = Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
        IToolboxUser toolboxUser = Assert.IsAssignableFrom<IToolboxUser>(host.GetDesigner(host.RootComponent));

        Assert.True(toolboxUser.GetToolSupported(new ToolboxItem(typeof(Button))));
        Assert.False(toolboxUser.GetToolSupported(new ToolboxItem(typeof(Timer))));
    }

    [WinFormsTheory]
    [InlineData(typeof(Component), false, true)]
    [InlineData(typeof(Timer), false, false)]
    [InlineData(null, false, false)]
    [InlineData(typeof(Component), true, true)]
    public void CreateTool_NotifiesToolboxOnlyWhenUsedItemMatchesHostSelection(
        Type? selectedType, bool cancelCreation, bool expectedNotification)
    {
        // A placement attempt resets the matching toolbox selection, even if creation is canceled.
        using DesignSurface surface = new(typeof(ToolboxComponent));
        Assert.True(surface.IsLoaded);
        IDesignerHost host = Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
        Mock<IToolboxService> toolbox = new(MockBehavior.Strict);
        ToolboxItem? selectedTool = selectedType is null ? null : new ToolboxItem(selectedType);
        toolbox.Setup(service => service.GetSelectedToolboxItem(host)).Returns(selectedTool!);
        toolbox.Setup(service => service.SelectedToolboxItemUsed());
        host.AddService(typeof(IToolboxService), toolbox.Object);

        ToolboxItem tool = new(typeof(Component));
        if (cancelCreation)
        {
            tool.ComponentsCreating += (_, _) => throw CheckoutException.Canceled;
        }

        OleDragDropHandler handler = new(
            Mock.Of<SelectionUIHandler>(), host, Mock.Of<IOleDragClient>());
        IComponent[] created = handler.CreateTool(
            tool, parent: null, x: 0, y: 0, width: 0, height: 0, hasLocation: false, hasSize: false);

        if (cancelCreation)
        {
            Assert.Empty(created);
            Assert.Same(host.RootComponent, Assert.Single(host.Container.Components.Cast<IComponent>()));
        }
        else
        {
            IComponent component = Assert.IsType<Component>(Assert.Single(created));
            Assert.Same(host.Container, component.Site!.Container);
        }

        toolbox.Verify(service => service.GetSelectedToolboxItem(host), Times.Once);
        toolbox.Verify(service => service.SelectedToolboxItemUsed(), expectedNotification ? Times.Once() : Times.Never());
    }

    private static DesignSurface CreateDocumentSurface()
    {
        DesignSurface surface = new();
        var services = (IServiceContainer)surface.GetService(typeof(IServiceContainer))!;
        IDesignerHost host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;

        // Suppress notifications that would make CommandSet check the system clipboard.
        Mock<ISelectionService> selection = new();
        selection.SetupGet(service => service.PrimarySelection).Returns(() => host.RootComponent);
        selection.Setup(service => service.GetSelectedComponents()).Returns(Array.Empty<IComponent>());
        services.RemoveService(typeof(ISelectionService));
        services.AddService(typeof(ISelectionService), selection.Object);
        services.AddService(typeof(IDesignerEventService), Mock.Of<IDesignerEventService>());

        // Let CommandSet clean up its cached status handlers without evaluating them.
        services.AddService(typeof(IMenuCommandService), Mock.Of<IMenuCommandService>());

        return surface;
    }

    /// <summary>
    ///  The document root used to exercise DocumentDesigner without a Form.
    /// </summary>
    [Designer(typeof(FilteringDocumentDesigner), typeof(IRootDesigner))]
    private sealed class ToolboxDocument : UserControl;

    /// <summary>
    ///  A document designer that supports button tools only.
    /// </summary>
    private sealed class FilteringDocumentDesigner : DocumentDesigner
    {
        /// <inheritdoc/>
        protected override bool GetToolSupported(ToolboxItem tool)
            => tool.GetType(null) == typeof(Button);
    }

    /// <summary>
    ///  The nonvisual root used to exercise tool placement without a document command set.
    /// </summary>
    [Designer(typeof(ToolboxRootDesigner), typeof(IRootDesigner))]
    private sealed class ToolboxComponent : Component;

    /// <summary>
    ///  The minimal designer for the nonvisual toolbox test root.
    /// </summary>
    private sealed class ToolboxRootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology)
            => throw new NotSupportedException();
    }
}
