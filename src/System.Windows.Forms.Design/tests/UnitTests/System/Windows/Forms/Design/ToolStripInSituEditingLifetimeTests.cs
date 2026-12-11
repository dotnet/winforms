// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.Windows.Forms.Design.Behavior;
using Moq;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Exercises keyboard editing on a ToolStrip hosted by a real designer surface.
/// </summary>
public sealed class ToolStripInSituEditingLifetimeTests
{
    [WinFormsTheory]
    [InlineData(Keys.Enter, "Refresh", true)]
    [InlineData(Keys.Enter, "", false)]
    [InlineData(Keys.Escape, "Discard me", false)]
    public void MenuItemEditor_CompletingEditClosesEditorAndRestoresSelection(Keys key, string text, bool commits)
    {
        // Enter renames the item and selects its child template; Escape and empty Enter preserve the original item and text.
        using EditingSurface surface = new();
        var item = surface.AddMenuItem();
        MenuCommand undo = new(null, StandardCommands.Undo);
        MenuCommand redo = new(null, StandardCommands.Redo);
        surface.Commands.AddCommand(undo);
        surface.Commands.AddCommand(redo);

        var (template, editor) = BeginEdit(surface);
        Assert.Equal("Original", editor.Text);
        editor.Text = text;
        Assert.Null(surface.Commands.FindCommand(StandardCommands.Undo));
        Assert.Null(surface.Commands.FindCommand(StandardCommands.Redo));

        // The Enter that opened the editor can still deliver a key-up to the text box.
        new TestAccessor<TextBox>(editor).Dynamic.OnKeyUp(new KeyEventArgs(Keys.Enter));
        Assert.True(template.Active);
        new TestAccessor<TextBox>(editor).Dynamic.OnKeyUp(new KeyEventArgs(key));

        Assert.True(editor.IsDisposed);
        Assert.False(template.Active);
        Assert.Null(surface.Keyboard.ActiveTemplateNode);
        Assert.Null(surface.EditorEvents.GetHandler(typeof(IMenuStatusHandler)));
        Assert.Same(undo, surface.Commands.FindCommand(StandardCommands.Undo));
        Assert.Same(redo, surface.Commands.FindCommand(StandardCommands.Redo));
        Assert.Same(item, Assert.Single(surface.Strip.Items.OfType<ToolStripMenuItem>()));
        Assert.False(item.DropDown.Visible);
        Assert.Equal(commits ? text : "Original", item.Text);
        if (commits)
        {
            Assert.Null(surface.Selection.PrimarySelection);
            Assert.Same(
                Assert.Single(item.DropDownItems.OfType<DesignerToolStripControlHost>()),
                surface.Keyboard.SelectedDesignerControl);
        }
        else
        {
            Assert.Same(item, surface.Selection.PrimarySelection);
            Assert.Null(surface.Keyboard.SelectedDesignerControl);
        }
    }

    [WinFormsFact]
    public void KeyboardCommands_NavigateSiblingItemsAndReselectAfterDelete()
    {
        // The arrows move between siblings, and the designer selects the surviving sibling after Delete.
        using EditingSurface surface = new();
        var first = surface.AddButton("firstButton");
        var second = surface.AddButton("secondButton");
        surface.Selection.SetSelectedComponents(new[] { first }, SelectionTypes.Replace);

        surface.Invoke(MenuCommands.KeyMoveRight);
        Assert.Same(second, surface.Selection.PrimarySelection);
        surface.Invoke(MenuCommands.KeyMoveLeft);
        Assert.Same(first, surface.Selection.PrimarySelection);

        surface.Invoke(StandardCommands.Delete);

        Assert.Null(surface.Host.Container.Components["firstButton"]);
        Assert.Same(second, Assert.Single(surface.Strip.Items.OfType<ToolStripButton>()));
        Assert.Same(second, surface.Selection.PrimarySelection);
        Assert.False(surface.Keyboard.CutOrDeleteInProgress);
    }

    [WinFormsFact]
    public void DestroyingLastStrip_ClosesActiveEditorAndRestoresHostCommands()
    {
        // Removing the edited item releases its editor; removing the final ToolStrip restores the host's commands.
        using EditingSurface surface = new();
        MenuCommand originalMove = new(null, MenuCommands.KeyMoveRight);
        MenuCommand originalUndo = new(null, StandardCommands.Undo);
        surface.Commands.AddCommand(originalMove);
        surface.Commands.AddCommand(originalUndo);
        var item = surface.AddMenuItem();
        var (template, editor) = BeginEdit(surface);
        ToolStrip editorStrip = template.EditorToolStrip;
        editor.Text = "Not committed";
        Assert.False(Assert.IsType<MenuCommand>(surface.Commands.FindCommand(MenuCommands.KeyMoveRight)).Enabled);

        surface.Host.DestroyComponent(item);

        Assert.True(editor.IsDisposed);
        Assert.True(editorStrip.IsDisposed);
        Assert.Null(surface.EditorEvents.GetHandler(typeof(IMenuStatusHandler)));
        Assert.Same(originalUndo, surface.Commands.FindCommand(StandardCommands.Undo));

        // Install the overrides without selecting the strip, so its removal cannot restore them through deselection.
        Assert.False(surface.Selection.GetComponentSelected(surface.Strip));
        surface.Keyboard.AddCommands();
        Assert.NotSame(originalMove, Assert.IsType<MenuCommand>(surface.Commands.FindCommand(MenuCommands.KeyMoveRight)));

        surface.Host.DestroyComponent(surface.Strip);

        Assert.Null(surface.GetService(typeof(ToolStripKeyboardHandlingService)));
        Assert.Same(originalMove, surface.Commands.FindCommand(MenuCommands.KeyMoveRight));
        Assert.Null(surface.Commands.FindCommand(MenuCommands.EditLabel));
        Assert.Empty(surface.Host.Container.Components.OfType<ToolStripItem>());
    }

    [WinFormsFact]
    public void DisposingSurface_ClosesActiveEditorAndRemovesHandler()
    {
        // Unloading the document while editing disposes the text box and releases the editor's command handler.
        TextBox editor;
        ToolStrip editorStrip;
        EventHandlerService editorEvents;
        using (EditingSurface surface = new())
        {
            surface.AddMenuItem();
            var (template, textBox) = BeginEdit(surface);
            editor = textBox;
            editorStrip = template.EditorToolStrip;
            editorEvents = surface.EditorEvents;
        }

        Assert.True(editor.IsDisposed);
        Assert.True(editorStrip.IsDisposed);
        Assert.Null(editorEvents.GetHandler(typeof(IMenuStatusHandler)));
    }

    private static (ToolStripTemplateNode Template, TextBox Editor) BeginEdit(EditingSurface surface)
    {
        surface.Invoke(MenuCommands.KeyDefaultAction);
        var template = Assert.IsType<ToolStripTemplateNode>(surface.Keyboard.ActiveTemplateNode);
        Assert.Same(template, surface.EditorEvents.GetHandler(typeof(IMenuStatusHandler)));
        var editor = Assert.Single(template.EditorToolStrip.Items.OfType<ToolStripControlHost>());

        return (template, Assert.IsAssignableFrom<TextBox>(editor.Control));
    }

    /// <summary>
    ///  Hosts the strip without a document designer, native input, or clipboard-backed commands.
    /// </summary>
    private sealed class EditingSurface : DesignSurface
    {
        private readonly DesignerFrame _frame;

        public EditingSurface()
        {
            Host = Assert.IsAssignableFrom<IDesignerHost>(GetService(typeof(IDesignerHost)));
            Selection = new SelectionService(Host);
            Commands = new MenuCommandService(Host);
            ServiceContainer.RemoveService(typeof(ISelectionService));
            ServiceContainer.AddService(typeof(ISelectionService), Selection);
            ServiceContainer.AddService(typeof(IDesignerEventService), Mock.Of<IDesignerEventService>());
            ServiceContainer.AddService(typeof(IMenuCommandService), Commands);
            ServiceContainer.AddService(typeof(IEventHandlerService), EditorEvents);

            BeginLoad(typeof(EditingRoot));
            var root = Assert.IsType<EditingRoot>(Host.RootComponent);
            _frame = new DesignerFrame(root.Site!);
            var behavior = new BehaviorService(root.Site!, _frame);
            ServiceContainer.AddService(typeof(BehaviorService), behavior);
            ServiceContainer.AddService(typeof(SelectionManager), new SelectionManager(root.Site!, behavior));

            Commands.AddCommand(new MenuCommand(
                (_, _) =>
                {
                    Assert.True(Keyboard.CutOrDeleteInProgress);
                    Host.DestroyComponent(Assert.IsAssignableFrom<ToolStripItem>(Selection.PrimarySelection));
                },
                StandardCommands.Delete));

            Strip = (ToolStrip)Host.CreateComponent(typeof(ToolStrip));
            Strip.CanOverflow = false;
            root.Controls.Add(Strip);
            _ = Strip.Handle;
            Designer = Assert.IsType<ToolStripDesigner>(Host.GetDesigner(Strip));
        }

        public IDesignerHost Host { get; }
        public ISelectionService Selection { get; }
        public MenuCommandService Commands { get; }
        public EventHandlerService EditorEvents { get; } = new(null);
        public ToolStrip Strip { get; }
        private ToolStripDesigner Designer { get; }
        public ToolStripKeyboardHandlingService Keyboard
            => Assert.IsType<ToolStripKeyboardHandlingService>(GetService(typeof(ToolStripKeyboardHandlingService)));

        public ToolStripButton AddButton(string name)
        {
            var button = (ToolStripButton)Host.CreateComponent(typeof(ToolStripButton), name);
            button.Text = name;
            Strip.Items.Insert(Strip.Items.IndexOf(Designer.EditorNode), button);

            return button;
        }

        public ToolStripMenuItem AddMenuItem()
        {
            var item = (ToolStripMenuItem)Host.CreateComponent(typeof(ToolStripMenuItem));
            item.Text = "Original";
            item.DropDown.Opening += (_, e) => e.Cancel = true;
            Strip.Items.Insert(Strip.Items.IndexOf(Designer.EditorNode), item);
            Selection.SetSelectedComponents(new[] { item }, SelectionTypes.Replace);
            Assert.False(item.DropDown.Visible);

            return item;
        }

        public void Invoke(CommandID command)
            => Assert.IsType<MenuCommand>(Commands.FindCommand(command)).Invoke();

        /// <inheritdoc />
        protected override void Dispose(bool disposing)
        {
            try
            {
                base.Dispose(disposing);
            }
            finally
            {
                if (disposing)
                {
                    Commands?.Dispose();
                    _frame?.Dispose();
                }
            }
        }
    }

    /// <summary>
    ///  Supplies the Control root required by the editor without activating a Form designer.
    /// </summary>
    [Designer(typeof(EditingRootDesigner), typeof(IRootDesigner))]
    private sealed class EditingRoot : Panel;

    /// <summary>
    ///  Provides the unshown designer view without installing document services.
    /// </summary>
    private sealed class EditingRootDesigner : ComponentDesigner, IRootDesigner
    {
        public ViewTechnology[] SupportedTechnologies => [ViewTechnology.Default];

        public object GetView(ViewTechnology technology) => Component;
    }
}
