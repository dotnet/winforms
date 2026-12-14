// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing;
using Moq;

namespace System.Windows.Forms.Design.Tests;

public class ToolStripDesignerUtilsTests : IDisposable
{
    private readonly ToolStrip _toolStrip;
    private readonly ToolStripButton _toolStripButton;

    public ToolStripDesignerUtilsTests()
    {
        _toolStrip = new();
        _toolStripButton = new();
    }

    public void Dispose()
    {
        _toolStrip.Dispose();
        _toolStripButton.Dispose();
    }

    [Fact]
    public void GetAdjustedBounds_AdjustsBoundsCorrectly()
    {
        Rectangle rectangle = new(10, 10, 100, 100);

        ToolStripDesignerUtils.GetAdjustedBounds(_toolStripButton, ref rectangle);

        rectangle.Should().Be(new Rectangle(11, 11, 98, 98));
    }

    [Fact]
    public void GetToolboxBitmap_ReturnsBitmap()
    {
        Type itemType = typeof(ToolStripButton);

        Bitmap bitmap = ToolStripDesignerUtils.GetToolboxBitmap(itemType);

        bitmap.Should().NotBeNull();
    }

    [Fact]
    public void GetToolboxDescription_ReturnsDescription()
    {
        Type itemType = typeof(ToolStripButton);

        string description = ToolStripDesignerUtils.GetToolboxDescription(itemType);

        description.Should().Be("Button");
    }

    [Fact]
    public void GetStandardItemTypes_ReturnsExpectedTypes()
    {
        Type[] types = ToolStripDesignerUtils.GetStandardItemTypes(_toolStrip);

        types.Should().Contain(new[] { typeof(ToolStripButton), typeof(ToolStripLabel) });
    }

    [Fact]
    public void GetCustomItemTypes_WithServiceProvider_ReturnsExpectedTypes()
    {
        Mock<IServiceProvider> serviceProvider = new();
        Mock<ITypeDiscoveryService> discoveryService = new();

        serviceProvider.Setup(sp => sp.GetService(typeof(ITypeDiscoveryService))).Returns(discoveryService.Object);
        discoveryService.Setup(ds => ds.GetTypes(It.IsAny<Type>(), It.IsAny<bool>())).Returns(new[] { typeof(Button), typeof(ToolStripLabel) });

        Type[] types = ToolStripDesignerUtils.GetCustomItemTypes(_toolStrip, serviceProvider.Object);

        types.Should().NotBeNull();
        types.Should().BeEmpty();
    }

    [Fact]
    public void GetCustomItemTypes_WithDiscoveryService_ReturnsExpectedTypes()
    {
        Mock<ITypeDiscoveryService> discoveryService = new();

        discoveryService.Setup(ds => ds.GetTypes(It.IsAny<Type>(), It.IsAny<bool>())).Returns(new[] { typeof(Button), typeof(ToolStripLabel) });

        Type[] types = ToolStripDesignerUtils.GetCustomItemTypes(_toolStrip, discoveryService.Object);

        types.Should().NotBeNull();
        types.Should().BeEmpty();
    }

    [Fact]
    public void GetCustomItemTypes_WithNullServiceProvider_ReturnsEmptyArray()
    {
        IServiceProvider? serviceProvider = null;
        Type[] types = ToolStripDesignerUtils.GetCustomItemTypes(_toolStrip, serviceProvider);

        types.Should().NotBeNull();
        types.Should().BeEmpty();
    }

    [Fact]
    public void GetCustomItemTypes_WithNullDiscoveryService_ReturnsEmptyArray()
    {
        ITypeDiscoveryService? discoveryService = null;
        Type[] types = ToolStripDesignerUtils.GetCustomItemTypes(_toolStrip, discoveryService);

        types.Should().NotBeNull();
        types.Should().BeEmpty();
    }

    // The designer's "add custom item" list offers only discovered public, concrete, non-generic item types
    // with a parameterless constructor whose ToolStripItemDesignerAvailability (declared or inherited)
    // includes the kind of strip being edited. Stock items the designer already lists are excluded.
    // Items resolve their strip through their owner, and drop-down items through their drop-down menu.
    [Theory]
    [InlineData(nameof(ToolStrip), new[] { typeof(ToolStripOnlyItem), typeof(AllStripsItem), typeof(InheritedButtonItem) })]
    [InlineData(nameof(MenuStrip), new[] { typeof(MenuAndStatusItem), typeof(AllStripsItem) })]
    [InlineData(nameof(StatusStrip), new[] { typeof(MenuAndStatusItem), typeof(AllStripsItem) })]
    [InlineData(nameof(ContextMenuStrip), new[] { typeof(AllStripsItem) })]
    [InlineData(nameof(ToolStripMenuItem), new[] { typeof(AllStripsItem) })]
    [InlineData(nameof(ToolStripButton), new[] { typeof(MenuAndStatusItem), typeof(AllStripsItem) })]
    public void GetCustomItemTypes_FiltersDiscoveredTypesByDesignerAvailability(string componentKind, Type[] expected)
    {
        (IComponent component, IDisposable owner) = CreateStripComponent(componentKind);
        using (owner)
        {
            Mock<ITypeDiscoveryService> discoveryService = new(MockBehavior.Strict);
            discoveryService
                .Setup(ds => ds.GetTypes(typeof(ToolStripItem), false))
                .Returns(new[]
                {
                    typeof(ToolStripOnlyItem),
                    typeof(MenuAndStatusItem),
                    typeof(AllStripsItem),
                    typeof(NoneItem),
                    typeof(UnattributedItem),
                    typeof(InheritedButtonItem),
                    typeof(AbstractAllStripsItem),
                    typeof(ParameterizedAllStripsItem),
                    typeof(GenericAllStripsItem<>),
                    typeof(PrivateAllStripsItem),
                    typeof(ToolStripButton),
                    typeof(ToolStripMenuItem),
                    typeof(ToolStripStatusLabel),
                    typeof(ToolStripSeparator)
                });

            Type[] types = ToolStripDesignerUtils.GetCustomItemTypes(component, discoveryService.Object);

            types.Should().BeEquivalentTo(expected);
            discoveryService.Verify(ds => ds.GetTypes(typeof(ToolStripItem), false), Times.Once());
        }
    }

    private static (IComponent Component, IDisposable Owner) CreateStripComponent(string componentKind)
    {
        switch (componentKind)
        {
            case nameof(ToolStrip):
                ToolStrip toolStrip = new();
                return (toolStrip, toolStrip);
            case nameof(MenuStrip):
                MenuStrip menuStrip = new();
                return (menuStrip, menuStrip);
            case nameof(StatusStrip):
                StatusStrip statusStrip = new();
                return (statusStrip, statusStrip);
            case nameof(ContextMenuStrip):
                ContextMenuStrip contextMenuStrip = new();
                return (contextMenuStrip, contextMenuStrip);
            case nameof(ToolStripMenuItem):
                ToolStripMenuItem menuItem = new();
                return (menuItem, menuItem);
            case nameof(ToolStripButton):
                StatusStrip owner = new();
                ToolStripButton button = new();
                owner.Items.Add(button);
                return (button, owner);
            default:
                throw new ArgumentOutOfRangeException(nameof(componentKind));
        }
    }

    [Fact]
    public void GetStandardItemMenuItems_ReturnsExpectedItems()
    {
        EventHandler onClick = (sender, e) => { };

        ToolStripItem[] items = ToolStripDesignerUtils.GetStandardItemMenuItems(_toolStrip, onClick, false);

        items.Should().NotBeNull();
    }

    [Fact]
    public void GetCustomItemMenuItems_ReturnsExpectedItems()
    {
        EventHandler onClick = (sender, e) => { };
        Mock<IServiceProvider> mockServiceProvider = new();

        ToolStripItem[] items = ToolStripDesignerUtils.GetCustomItemMenuItems(_toolStrip, onClick, false, mockServiceProvider.Object);

        items.Should().NotBeNull();
    }

    [Fact]
    public void GetNewItemDropDown_ReturnsExpectedDropDown()
    {
        EventHandler onClick = (sender, e) => { };
        Mock<IServiceProvider> mockServiceProvider = new();

        ToolStripDropDown dropDown = ToolStripDesignerUtils.GetNewItemDropDown(_toolStrip, _toolStripButton, onClick, false, mockServiceProvider.Object, true);

        dropDown.Should().NotBeNull();
    }

    [Fact]
    public void InvalidateSelection_InvokesInvalidate()
    {
        ArrayList originalSelComps = [_toolStripButton];
        using ToolStripButton nextSelection = new();
        Mock<IServiceProvider> mockServiceProvider = new();

        Action act = () => ToolStripDesignerUtils.InvalidateSelection(originalSelComps, nextSelection, mockServiceProvider.Object, false);

        act.Should().NotThrow();
    }

    [ToolStripItemDesignerAvailability(ToolStripItemDesignerAvailability.ToolStrip)]
    public class ToolStripOnlyItem : ToolStripItem
    {
    }

    [ToolStripItemDesignerAvailability(ToolStripItemDesignerAvailability.MenuStrip | ToolStripItemDesignerAvailability.StatusStrip)]
    public class MenuAndStatusItem : ToolStripItem
    {
    }

    [ToolStripItemDesignerAvailability(ToolStripItemDesignerAvailability.All)]
    public class AllStripsItem : ToolStripItem
    {
    }

    [ToolStripItemDesignerAvailability(ToolStripItemDesignerAvailability.None)]
    public class NoneItem : ToolStripItem
    {
    }

    public class UnattributedItem : ToolStripItem
    {
    }

    public class InheritedButtonItem : ToolStripButton
    {
    }

    [ToolStripItemDesignerAvailability(ToolStripItemDesignerAvailability.All)]
    public abstract class AbstractAllStripsItem : ToolStripItem
    {
    }

    [ToolStripItemDesignerAvailability(ToolStripItemDesignerAvailability.All)]
    public class ParameterizedAllStripsItem : ToolStripItem
    {
        public ParameterizedAllStripsItem(string text) : base(text, image: null, onClick: null)
        {
        }
    }

    [ToolStripItemDesignerAvailability(ToolStripItemDesignerAvailability.All)]
    public class GenericAllStripsItem<T> : ToolStripItem
    {
    }

    [ToolStripItemDesignerAvailability(ToolStripItemDesignerAvailability.All)]
    private class PrivateAllStripsItem : ToolStripItem
    {
    }
}
