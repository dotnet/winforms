// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.ComponentModel.Design.Serialization;
using System.Drawing;
using System.Windows.Forms.Design.Behavior;
using Moq;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Exercises registered editing commands against a live designer selection and undo engine.
/// </summary>
public class DesignerEditingCommandTests
{
    public static TheoryData<int, int, int> AlignmentCommands => new()
    {
        { StandardCommands.AlignLeft.ID, 60, 17 },
        { StandardCommands.AlignTop.ID, 13, 80 },
        { StandardCommands.AlignRight.ID, 96, 17 },
        { StandardCommands.AlignBottom.ID, 13, 106 },
        { StandardCommands.AlignHorizontalCenters.ID, 13, 93 },
        { StandardCommands.AlignVerticalCenters.ID, 78, 17 },
    };

    [WinFormsTheory]
    [MemberData(nameof(AlignmentCommands))]
    public void AlignByPrimary_MovesOnlyEditableTargetsAndUndoes(int commandId, int x, int y)
    {
        // Align to the primary control without moving a locked selection or an unselected sibling.
        using CommandSurface surface = new();
        Button primary = surface.AddButton("primary", new(60, 80, 56, 42));
        Button target = surface.AddButton("target", new(13, 17, 20, 16));
        Button locked = surface.AddButton("locked", new(25, 30, 30, 24));
        Button unselected = surface.AddButton("unselected", new(33, 40, 24, 20));
        TypeDescriptor.GetProperties(locked)["Locked"]!.SetValue(locked, true);
        surface.Select(primary, target, locked);
        Assert.Same(primary, surface.Selection.PrimarySelection);
        using RecordingUndoEngine undo = new(surface);

        surface.Invoke(DesignerCommand(commandId));

        Assert.Equal(new Rectangle(x, y, 20, 16), target.Bounds);
        Assert.Equal(new Rectangle(60, 80, 56, 42), primary.Bounds);
        Assert.Equal(new Rectangle(25, 30, 30, 24), locked.Bounds);
        Assert.Equal(new Rectangle(33, 40, 24, 20), unselected.Bounds);
        undo.UndoSingleChange();
        Assert.Equal(new Rectangle(13, 17, 20, 16), target.Bounds);
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void CenterSelection_PreservesRelativeOffsetsAndUndoes(bool horizontal)
    {
        // Center the selected group on one axis without changing the controls' relative positions.
        using CommandSurface surface = new();
        Button first = surface.AddButton("first", new(20, 30, 12, 16));
        Button second = surface.AddButton("second", new(56, 72, 16, 20));
        surface.Select(first, second);
        using RecordingUndoEngine undo = new(surface);

        surface.Invoke(horizontal ? StandardCommands.CenterHorizontally : StandardCommands.CenterVertically);

        Assert.Equal(horizontal ? new(94, 30, 12, 16) : new Rectangle(20, 69, 12, 16), first.Bounds);
        Assert.Equal(horizontal ? new(130, 72, 16, 20) : new Rectangle(56, 111, 16, 20), second.Bounds);
        undo.UndoSingleChange();
        Assert.Equal(new Rectangle(20, 30, 12, 16), first.Bounds);
        Assert.Equal(new Rectangle(56, 72, 16, 20), second.Bounds);
    }

    public static TheoryData<int, int, int> SizingCommands => new()
    {
        { StandardCommands.SizeToControl.ID, 56, 42 },
        { StandardCommands.SizeToControlWidth.ID, 56, 16 },
        { StandardCommands.SizeToControlHeight.ID, 20, 42 },
    };

    [WinFormsTheory]
    [MemberData(nameof(SizingCommands))]
    public void SizeToPrimary_ChangesOnlyRequestedDimensionsAndUndoes(int commandId, int width, int height)
    {
        // Match the requested dimensions of the primary control, leaving the locked control alone.
        using CommandSurface surface = new();
        Button primary = surface.AddButton("primary", new(60, 80, 56, 42));
        Button target = surface.AddButton("target", new(13, 17, 20, 16));
        Button locked = surface.AddButton("locked", new(25, 30, 30, 24));
        TypeDescriptor.GetProperties(locked)["Locked"]!.SetValue(locked, true);
        surface.Select(primary, target, locked);
        using RecordingUndoEngine undo = new(surface);

        surface.Invoke(DesignerCommand(commandId));

        Assert.Equal(new Rectangle(13, 17, width, height), target.Bounds);
        Assert.Equal(new Rectangle(60, 80, 56, 42), primary.Bounds);
        Assert.Equal(new Rectangle(25, 30, 30, 24), locked.Bounds);
        undo.UndoSingleChange();
        Assert.Equal(new Rectangle(13, 17, 20, 16), target.Bounds);
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void GridCommands_SnapBoundsOnAnEightPixelGridAndUndo(bool resize)
    {
        // Grid alignment rounds the position; grid sizing rounds size and snaps the origin down.
        using CommandSurface surface = new();
        Button button = surface.AddButton("button", new(13, 17, 20, 19));
        surface.Select(button);
        using RecordingUndoEngine undo = new(surface);

        surface.Invoke(resize ? StandardCommands.SizeToGrid : StandardCommands.AlignToGrid);

        Assert.Equal(resize ? new(8, 16, 24, 16) : new Rectangle(16, 16, 20, 19), button.Bounds);
        undo.UndoSingleChange();
        Assert.Equal(new Rectangle(13, 17, 20, 19), button.Bounds);
    }

    public static TheoryData<int, bool, int, int, int> SpacingCommands => new()
    {
        { StandardCommands.HorizSpaceConcatenate.ID, true, 20, 32, 48 },
        { StandardCommands.HorizSpaceDecrease.ID, true, 28, 56, 110 },
        { StandardCommands.HorizSpaceIncrease.ID, true, 12, 56, 126 },
        { StandardCommands.HorizSpaceMakeEqual.ID, true, 20, 67, 118 },
        { StandardCommands.VertSpaceConcatenate.ID, false, 74, 54, 30 },
        { StandardCommands.VertSpaceDecrease.ID, false, 122, 72, 38 },
        { StandardCommands.VertSpaceIncrease.ID, false, 138, 72, 22 },
        { StandardCommands.VertSpaceMakeEqual.ID, false, 130, 82, 30 },
    };

    [WinFormsTheory]
    [MemberData(nameof(SpacingCommands))]
    public void SpaceSelection_SortsByGeometryAndUndoes(int commandId, bool horizontal, int first, int middle, int last)
    {
        // The horizontal and vertical orders are reversed; neither matches the selection order.
        using CommandSurface surface = new();
        Button left = surface.AddButton("left", new(20, 130, 12, 16));
        Button center = surface.AddButton("center", new(56, 72, 16, 20));
        Button right = surface.AddButton("right", new(118, 30, 20, 24));
        surface.Select(center, right, left);
        Assert.Same(center, surface.Selection.PrimarySelection);
        using RecordingUndoEngine undo = new(surface);

        surface.Invoke(DesignerCommand(commandId));

        Assert.Equal(horizontal ? new(first, 130, 12, 16) : new Rectangle(20, first, 12, 16), left.Bounds);
        Assert.Equal(horizontal ? new(middle, 72, 16, 20) : new Rectangle(56, middle, 16, 20), center.Bounds);
        Assert.Equal(horizontal ? new(last, 30, 20, 24) : new Rectangle(118, last, 20, 24), right.Bounds);
        undo.UndoSingleChange();
        Assert.Equal(new Rectangle(20, 130, 12, 16), left.Bounds);
        Assert.Equal(new Rectangle(56, 72, 16, 20), center.Bounds);
        Assert.Equal(new Rectangle(118, 30, 20, 24), right.Bounds);
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ZOrder_MovesSelectionAsAnOrderedGroupAndUndoes(bool bringToFront)
    {
        // Move nonadjacent controls without reversing either group, regardless of selection order.
        using CommandSurface surface = new();
        Button first = surface.AddButton("first", new(10, 10, 40, 40));
        Button second = surface.AddButton("second", new(20, 20, 40, 40));
        Button third = surface.AddButton("third", new(30, 30, 40, 40));
        Button fourth = surface.AddButton("fourth", new(40, 40, 40, 40));
        surface.Select(first, third);
        using RecordingUndoEngine undo = new(surface);

        surface.Invoke(bringToFront ? StandardCommands.BringToFront : StandardCommands.SendToBack);

        Control[] expected = bringToFront ? [first, third, second, fourth] : [second, fourth, first, third];
        Assert.Equal(expected, surface.Root.Controls.Cast<Control>());
        undo.UndoSingleChange();
        Assert.Equal([first, second, third, fourth], surface.Root.Controls.Cast<Control>());
    }

    [WinFormsFact]
    public void BringToFront_CanceledCheckoutLeavesOrderAndUndoUnchanged()
    {
        // A canceled checkout must not reorder the children or add an undo entry.
        using CommandSurface surface = new();
        Button first = surface.AddButton("first", new(10, 10, 40, 40));
        Button second = surface.AddButton("second", new(20, 20, 40, 40));
        surface.Select(second);
        IComponentChangeService changes = surface.GetRequiredService<IComponentChangeService>();
        bool checkoutRequested = false;
        using RecordingUndoEngine undo = new(surface);
        changes.ComponentChanging += CancelCheckout;
        try
        {
            surface.Invoke(StandardCommands.BringToFront);
        }
        finally
        {
            changes.ComponentChanging -= CancelCheckout;
        }

        Assert.True(checkoutRequested);
        Assert.Equal([first, second], surface.Root.Controls.Cast<Control>());
        Assert.Equal(0, undo.ChangeCount);

        void CancelCheckout(object? sender, ComponentChangingEventArgs e)
        {
            if (ReferenceEquals(e.Component, surface.Root) && e.Member?.Name == nameof(Control.Controls))
            {
                checkoutRequested = true;
                throw CheckoutException.Canceled;
            }
        }
    }

    [WinFormsFact]
    public void Delete_RemovesSelectedControlsAndUndoRestoresTheirSites()
    {
        // Delete the selected controls, then undo and recover their names, parents, and bounds.
        using CommandSurface surface = new();
        Rectangle firstBounds = new(12, 16, 40, 34);
        Rectangle secondBounds = new(24, 28, 52, 48);
        Button first = surface.AddButton("first", firstBounds);
        Button second = surface.AddButton("second", secondBounds);
        Button survivor = surface.AddButton("survivor", new(44, 60, 32, 24));
        surface.Select(first, second);
        using RecordingUndoEngine undo = new(surface);

        surface.Invoke(StandardCommands.Delete);

        Assert.Null(surface.ComponentContainer.Components["first"]);
        Assert.Null(surface.ComponentContainer.Components["second"]);
        Assert.Same(survivor, Assert.Single(surface.Root.Controls.Cast<Control>()));
        undo.UndoSingleChange();
        Button restoredFirst = Assert.IsType<Button>(surface.ComponentContainer.Components["first"]);
        Button restoredSecond = Assert.IsType<Button>(surface.ComponentContainer.Components["second"]);
        Assert.Same(surface.Root, restoredFirst.Parent);
        Assert.Same(surface.Root, restoredSecond.Parent);
        Assert.Equal(firstBounds, restoredFirst.Bounds);
        Assert.Equal(secondBounds, restoredSecond.Bounds);
        Assert.Same(survivor, surface.ComponentContainer.Components["survivor"]);
    }

    [WinFormsFact]
    public void Status_RejectsUnsuitableSelectionsAndRecoversForEditableControls()
    {
        // Status must follow selection changes, including inherited controls and nested selections.
        using CommandSurface surface = new();
        Button editable = surface.AddButton("editable", new(15, 20, 40, 34));
        Button inherited = surface.AddButton<InheritedButton>("inherited", new(25, 30, 30, 24));
        var panel = (Panel)surface.Host.CreateComponent(typeof(Panel), "panel");
        surface.Root.Controls.Add(panel);
        Button nested = surface.AddButton("nested", new(5, 6, 30, 24));
        panel.Controls.Add(nested);
        var nonControl = surface.Host.CreateComponent(typeof(Component), "nonControl");

        surface.Select(surface.Root);
        Assert.False(surface.Command(StandardCommands.Delete).Enabled);
        Assert.False(surface.Command(StandardCommands.BringToFront).Enabled);
        surface.Select(editable);
        Assert.False(surface.Command(StandardCommands.AlignLeft).Enabled);
        Assert.False(surface.Command(StandardCommands.SizeToControl).Enabled);
        surface.Select(editable, nonControl);
        Assert.False(surface.Command(StandardCommands.AlignLeft).Enabled);
        Assert.False(surface.Command(StandardCommands.SizeToControl).Enabled);
        surface.Select(panel, nested);
        Assert.False(surface.Command(StandardCommands.HorizSpaceMakeEqual).Enabled);
        surface.Select(inherited);
        Assert.Equal(InheritanceAttribute.InheritedReadOnly, TypeDescriptor.GetAttributes(inherited)[typeof(InheritanceAttribute)]);
        Assert.False(surface.Command(StandardCommands.Delete).Enabled);
        Assert.False(surface.Command(StandardCommands.BringToFront).Enabled);
        Assert.False(surface.Command(StandardCommands.SendToBack).Enabled);
        surface.Select(editable, nested);
        Assert.True(surface.Command(StandardCommands.AlignLeft).Enabled);
        Assert.True(surface.Command(StandardCommands.SizeToControl).Enabled);
        Assert.True(surface.Command(StandardCommands.Delete).Enabled);
        Assert.True(surface.Command(StandardCommands.BringToFront).Enabled);
    }

    [WinFormsFact]
    public void TabOrder_RegistersAssignmentCommandAndTabIndexChangeIsUndoable()
    {
        // Navigate by tab index rather than child order or selection, then assign and undo the first index.
        using CommandSurface surface = new();
        surface.Select(surface.Root);
        Assert.False(surface.Command(StandardCommands.TabOrder).Enabled);
        Button first = surface.AddButton("first", new(20, 30, 36, 24));
        Button second = surface.AddButton("second", new(60, 30, 36, 24));
        first.TabIndex = 5;
        second.TabIndex = 3;
        surface.Select(first);
        using RecordingUndoEngine undo = new(surface);

        surface.Invoke(StandardCommands.TabOrder);

        Assert.True(surface.Command(StandardCommands.TabOrder).Checked);
        Assert.Same(surface.Root, surface.Selection.PrimarySelection);
        TabOrder overlay = Assert.IsType<TabOrder>(surface.TabOverlay);
        surface.Root.PaintOverlay(overlay);
        surface.Invoke(MenuCommands.KeyMoveDown);
        surface.Invoke(MenuCommands.KeyTabOrderSelect);
        Assert.Equal(5, first.TabIndex);
        Assert.Equal(0, second.TabIndex);

        surface.Invoke(MenuCommands.KeyCancel);
        Assert.False(surface.Command(StandardCommands.TabOrder).Checked);
        Assert.Null(surface.Menu.FindCommand(MenuCommands.KeyTabOrderSelect));
        Assert.True(overlay.IsDisposed);
        undo.UndoSingleChange();
        Assert.Equal(5, first.TabIndex);
        Assert.Equal(3, second.TabIndex);
    }

    private static CommandID DesignerCommand(int id)
        => new(StandardCommands.AlignLeft.Guid, id);

    /// <summary>
    ///  Hosts the real command set without loading a document designer or showing an overlay.
    /// </summary>
    private sealed class CommandSurface : DesignSurface
    {
        private readonly DesignerFrame _frame;
        private readonly BehaviorService _behavior;
        private readonly ControlCommandSet _commands;

        public CommandSurface()
        {
            ServiceContainer.AddService<IEventHandlerService>(new ClipboardFreeEventHandlers());
            ServiceContainer.AddService<ComponentSerializationService>(new CodeDomComponentSerializationService(this));
            ServiceContainer.AddService<IMenuCommandService>(new MenuCommandService(this));
            WindowsFormsDesignerOptionService options = new();
            options.CompatibilityOptions.UseSnapLines = false;
            options.CompatibilityOptions.GridSize = new(8, 8);
            ServiceContainer.AddService<DesignerOptionService>(options);
            Mock<IInheritanceService> inheritance = new();
            inheritance.Setup(service => service.GetInheritanceAttribute(It.IsAny<IComponent>()))
                .Returns((IComponent component) => component is InheritedButton
                    ? InheritanceAttribute.InheritedReadOnly
                    : InheritanceAttribute.NotInherited);
            ServiceContainer.AddService(inheritance.Object);
            Mock<IOverlayService> overlays = new();
            overlays.Setup(service => service.PushOverlay(It.IsAny<Control>()))
                .Callback<Control>(overlay => TabOverlay = overlay as TabOrder);
            ServiceContainer.AddService(overlays.Object);

            BeginLoad(typeof(EditingRoot));
            Assert.True(IsLoaded);
            Root = Assert.IsType<EditingRoot>(Host.RootComponent);
            Root.Site!.Name = "root";
            Root.ClientSize = new(240, 200);
            _frame = new(Root.Site!);
            _behavior = new(Root.Site!, _frame);
            ServiceContainer.AddService(_behavior);
            _commands = new(Root.Site!);
        }

        public EditingRoot Root { get; }
        public IDesignerHost Host => this.GetRequiredService<IDesignerHost>();
        public ISelectionService Selection => this.GetRequiredService<ISelectionService>();
        public IMenuCommandService Menu => this.GetRequiredService<IMenuCommandService>();
        public TabOrder? TabOverlay { get; private set; }

        public Button AddButton(string name, Rectangle bounds)
            => AddButton<Button>(name, bounds);

        public TButton AddButton<TButton>(string name, Rectangle bounds) where TButton : Button
        {
            var button = (TButton)Host.CreateComponent(typeof(TButton), name);
            Root.Controls.Add(button);
            button.Bounds = bounds;
            return button;
        }

        public void Select(params IComponent[] components)
            => Selection.SetSelectedComponents(components, SelectionTypes.Replace);

        public MenuCommand Command(CommandID id)
            => Assert.IsAssignableFrom<MenuCommand>(Menu.FindCommand(id));

        public void Invoke(CommandID id)
        {
            Assert.True(Command(id).Enabled);
            Assert.True(Menu.GlobalInvoke(id));
        }

        /// <inheritdoc/>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _commands.Dispose();
                ServiceContainer.RemoveService<BehaviorService>();
                _behavior.Dispose();
                _frame.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    /// <summary>
    ///  Keeps clipboard status isolated through activation, selection, and modal handler changes.
    /// </summary>
    private sealed class ClipboardFreeEventHandlers : IEventHandlerService, IMenuStatusHandler
    {
        private readonly EventHandlerService _handlers = new(null);
        private IMenuStatusHandler? ActiveMenuHandler
            => (IMenuStatusHandler?)_handlers.GetHandler(typeof(IMenuStatusHandler));

        public Control? FocusWindow => _handlers.FocusWindow;

        public event EventHandler? EventHandlerChanged
        {
            add => _handlers.EventHandlerChanged += value;
            remove => _handlers.EventHandlerChanged -= value;
        }

        public object? GetHandler(Type handlerType)
            => handlerType == typeof(IMenuStatusHandler) ? this : _handlers.GetHandler(handlerType);

        public void PushHandler(object handler) => _handlers.PushHandler(handler);

        public void PopHandler(object handler) => _handlers.PopHandler(handler);

        public bool OverrideStatus(MenuCommand command)
        {
            if (command.CommandID == StandardCommands.Paste)
            {
                command.Enabled = false;
                return true;
            }

            return ActiveMenuHandler?.OverrideStatus(command) ?? false;
        }

        public bool OverrideInvoke(MenuCommand command)
            => command.CommandID == StandardCommands.Copy
                || command.CommandID == StandardCommands.Cut
                || command.CommandID == StandardCommands.Paste
                || ActiveMenuHandler?.OverrideInvoke(command) == true;
    }

    /// <summary>
    ///  Provides a control tree without using the document designer's activation or view setup.
    /// </summary>
    [Designer(typeof(EditingRootDesigner), typeof(IRootDesigner))]
    private sealed class EditingRoot : Panel
    {
        public void PaintOverlay(Control overlay)
        {
            using Bitmap bitmap = new(Width, Height);
            using Graphics graphics = Graphics.FromImage(bitmap);
            using PaintEventArgs args = new(graphics, ClientRectangle);
            InvokePaint(overlay, args);
        }
    }

    /// <summary>
    ///  Supplies the regular parent-control design properties to an unshown root.
    /// </summary>
    private sealed class EditingRootDesigner : ParentControlDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology)
            => throw new NotSupportedException();
    }

    /// <summary>
    ///  Distinguishes the privately inherited control in the fixture's inheritance service.
    /// </summary>
    private sealed class InheritedButton : Button;

    /// <summary>
    ///  Records committed undo units from the standard designer undo engine.
    /// </summary>
    private sealed class RecordingUndoEngine(IServiceProvider provider) : UndoEngine(provider)
    {
        private readonly List<UndoUnit> _changes = [];

        public int ChangeCount => _changes.Count;

        /// <inheritdoc/>
        protected override void AddUndoUnit(UndoUnit unit) => _changes.Add(unit);

        public void UndoSingleChange() => Assert.Single(_changes).Undo();
    }
}
