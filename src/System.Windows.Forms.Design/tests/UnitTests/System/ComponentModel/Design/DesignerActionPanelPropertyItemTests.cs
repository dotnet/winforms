// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.Windows.Forms.Design;
using Moq;

namespace System.ComponentModel.Design.Tests;

/// <summary>
///  Verifies which object a smart-tag property item edits when the action panel binds it.
/// </summary>
public sealed class DesignerActionPanelPropertyItemTests
{
    [WinFormsFact]
    public void UpdateTasks_PropertyItem_EditsMemberOnActionListNotRelatedComponent()
    {
        // The related component is only association metadata; each line reads and writes the action list's own member,
        // not the same-named member on the list's component or on the related component. The editor is also chosen
        // from the action list's member: the component's same-named Enabled is read-only, yet the line is a check box.
        // Visible is writable on both components, so a stray write through a component's descriptor would show there.
        Mock<IUIService> uiService = CreateUIService();
        using TargetComponent target = new() { Enabled = true };
        using TargetComponent related = new() { Enabled = true };
        DesignerActionPropertyItem enabledItem = new(nameof(TargetActionList.Enabled), "Primary enabled") { RelatedComponent = related };
        DesignerActionPropertyItem visibleItem = new(nameof(TargetActionList.Visible), "Primary visible") { RelatedComponent = related };
        TargetActionList list = new(target, enabledItem, visibleItem);
        using DesignerActionPanel panel = new(new FakeServiceProvider(uiService.Object));

        panel.UpdateTasks([list], [], "Title", subtitle: null);

        GetCheckBoxTexts(panel).Should().BeEquivalentTo(["Primary enabled", "Primary visible"]);
        CheckBox enabled = GetCheckBox(panel, "Primary enabled");
        CheckBox visible = GetCheckBox(panel, "Primary visible");
        Assert.False(enabled.Checked);
        Assert.False(visible.Checked);

        enabled.Checked = true;

        Assert.True(list.Enabled);
        Assert.False(list.Visible);

        enabled.Checked = false;

        Assert.False(list.Enabled);
        Assert.True(target.Enabled);
        Assert.True(related.Enabled);

        visible.Checked = true;

        Assert.True(list.Visible);
        Assert.False(list.Enabled);
        Assert.False(target.Visible);
        Assert.False(related.Visible);

        visible.Checked = false;

        Assert.False(list.Visible);
        Assert.False(target.Visible);
        Assert.False(related.Visible);
        Assert.Same(related, enabledItem.RelatedComponent);
        Assert.Same(related, visibleItem.RelatedComponent);
    }

    [WinFormsTheory]
    [InlineData("Missing")]
    [InlineData("enabled")]
    [InlineData(nameof(TargetComponent.Locked))]
    [InlineData("")]
    public void UpdateTasks_PropertyItemWithUnknownMember_ThrowsWithoutCreatingLines(string memberName)
    {
        // Members are resolved only on the action list, case-sensitively; a member that exists only on the
        // list's component or related component is reported as a model failure instead of being edited there.
        Mock<IUIService> uiService = CreateUIService();
        using TargetComponent target = new();
        using TargetComponent related = new();
        DesignerActionPropertyItem item = new(memberName, "Unknown") { RelatedComponent = related };
        TargetActionList list = new(target, item);
        using DesignerActionPanel panel = new(new FakeServiceProvider(uiService.Object));

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => panel.UpdateTasks([list], [], "Title", subtitle: null));

        Assert.Equal(
            string.Format(SR.DesignerActionPanel_CouldNotFindProperty, memberName, typeof(TargetActionList).FullName),
            error.Message);
        Assert.Empty(panel.Controls);
        Assert.False(target.Locked);
        Assert.False(related.Locked);
        Assert.Same(related, item.RelatedComponent);
    }

    [WinFormsFact]
    public void UpdateTasks_PropertyItemWithNullMember_ThrowsWithoutCreatingLines()
    {
        // A null member name cannot be resolved against the action list, so no editor line is created.
        Mock<IUIService> uiService = CreateUIService();
        using TargetComponent target = new();
        using TargetComponent related = new();
        DesignerActionPropertyItem item = new(null!, "Null member") { RelatedComponent = related };
        TargetActionList list = new(target, item);
        using DesignerActionPanel panel = new(new FakeServiceProvider(uiService.Object));

        Assert.Throws<ArgumentNullException>(() => panel.UpdateTasks([list], [], "Title", subtitle: null));

        Assert.Empty(panel.Controls);
        Assert.Same(related, item.RelatedComponent);
    }

    [WinFormsFact]
    public void PropertyLine_SetterThrows_DoesNotEditOtherComponents()
    {
        // When the action list's setter rejects a value, the edit is attempted once on that member alone: the failure
        // does not escape the line, and the value is not written to the list's component or the related component.
        Mock<IUIService> uiService = CreateUIService();

        // The UI service only absorbs the failure report so that no modal message box is shown.
        uiService.Setup(service => service.ShowError(It.IsAny<string>()));
        using TargetComponent target = new();
        using TargetComponent related = new();
        DesignerActionPropertyItem item = new(nameof(TargetActionList.Failing), "Failing") { RelatedComponent = related };
        TargetActionList list = new(target, item);
        using DesignerActionPanel panel = new(new FakeServiceProvider(uiService.Object));
        panel.UpdateTasks([list], [], "Title", subtitle: null);

        GetCheckBox(panel, "Failing").Checked = true;

        Assert.True(Assert.Single(list.FailingWrites));
        Assert.False(target.Failing);
        Assert.False(related.Failing);
        Assert.False(list.Enabled);
        Assert.False(list.Visible);
        Assert.Same(related, item.RelatedComponent);
    }

    [WinFormsFact]
    public void UpdateTasks_ReusedLine_RebindsToNewListAndMember()
    {
        // When a refresh reuses an existing check box line, edits go to the new list's member,
        // not to the list or member the line was previously bound to.
        Mock<IUIService> uiService = CreateUIService();
        using TargetComponent firstTarget = new();
        using TargetComponent secondTarget = new();
        TargetActionList first = new(firstTarget, new DesignerActionPropertyItem(nameof(TargetActionList.Enabled), "First enabled"));
        TargetActionList second = new(secondTarget, new DesignerActionPropertyItem(nameof(TargetActionList.Visible), "Second visible"))
        {
            Visible = true
        };
        using DesignerActionPanel panel = new(new FakeServiceProvider(uiService.Object));
        panel.UpdateTasks([first], [], "Title", subtitle: null);
        CheckBox original = GetCheckBox(panel, "First enabled");
        Assert.False(original.Checked);

        panel.UpdateTasks([second], [], "Title", subtitle: null);

        CheckBox reused = GetCheckBox(panel, "Second visible");
        Assert.Same(original, reused);
        Assert.True(reused.Checked);

        reused.Checked = false;

        Assert.False(second.Visible);
        Assert.False(second.Enabled);
        Assert.False(first.Enabled);
        Assert.False(first.Visible);

        reused.Checked = true;

        Assert.True(second.Visible);
        Assert.False(first.Enabled);
        Assert.False(first.Visible);
    }

    [WinFormsFact]
    public void UpdateTasks_HostedRelatedComponent_AssociatedLinesEditTheirOwnList()
    {
        // In a hosted designer, the related component's associable items from its designer are shown alongside
        // the primary item. Lines with the same member name stay bound to their own action lists, never to
        // either component. The two lists start in opposite states so that a line reading the wrong list, or
        // either component for the primary line, shows the wrong initial check state.
        Mock<IUIService> uiService = CreateUIService();
        using TargetDesignSurface surface = new(uiService.Object);
        var primary = (TargetComponent)surface.Host.CreateComponent(typeof(TargetComponent), "primary");
        var related = (TargetComponent)surface.Host.CreateComponent(typeof(TargetComponent), "related");
        TargetActionList list = new(primary, "Primary", related) { Enabled = true };
        TargetActionList relatedList = Assert.IsType<TargetDesigner>(surface.Host.GetDesigner(related)).List;
        relatedList.Enabled = false;
        using DesignerActionPanel panel = new(surface);

        panel.UpdateTasks([list], [], "Title", subtitle: null);

        // Non-associable items from the related component's list are not shown.
        GetCheckBoxTexts(panel).Should().BeEquivalentTo(["Primary enabled", "Primary visible", "Designer enabled"]);
        Assert.True(GetCheckBox(panel, "Primary enabled").Checked);
        Assert.False(GetCheckBox(panel, "Designer enabled").Checked);

        // Check both lists after every edit. A stray write to the other list shows only when that list holds the
        // opposite value, so the sequence has each line write true and false while the other list differs.
        void Edit(string line, bool value, bool primaryList, bool designerList)
        {
            GetCheckBox(panel, line).Checked = value;
            Assert.Equal(primaryList, list.Enabled);
            Assert.Equal(designerList, relatedList.Enabled);
        }

        Edit("Primary enabled", false, primaryList: false, designerList: false);
        Edit("Designer enabled", true, primaryList: false, designerList: true);
        Edit("Primary enabled", true, primaryList: true, designerList: true);
        Edit("Designer enabled", false, primaryList: true, designerList: false);
        Edit("Designer enabled", true, primaryList: true, designerList: true);
        Edit("Primary enabled", false, primaryList: false, designerList: true);
        Edit("Designer enabled", false, primaryList: false, designerList: false);
        Edit("Primary enabled", true, primaryList: true, designerList: false);

        Assert.False(list.Visible);
        Assert.False(relatedList.Visible);
        Assert.False(primary.Enabled);
        Assert.False(related.Enabled);
        Assert.Same(related, list.EnabledItem.RelatedComponent);
    }

    private static Mock<IUIService> CreateUIService()
    {
        // Strict, so an unexpected error report fails the test instead of passing silently.
        Mock<IUIService> uiService = new(MockBehavior.Strict);
        uiService.SetupGet(service => service.Styles)
            .Returns(new Hashtable { ["DialogFont"] = Control.DefaultFont });

        return uiService;
    }

    private static IEnumerable<string> GetCheckBoxTexts(DesignerActionPanel panel)
        => panel.Controls.OfType<CheckBox>().Select(checkBox => checkBox.Text);

    private static CheckBox GetCheckBox(DesignerActionPanel panel, string text)
        => Assert.Single(panel.Controls.OfType<CheckBox>(), checkBox => checkBox.Text == text);

    /// <summary>
    ///  Supplies only the UI service so that errors are captured instead of shown in a message box.
    /// </summary>
    private sealed class FakeServiceProvider(IUIService uiService) : IServiceProvider
    {
        public object? GetService(Type serviceType) => serviceType == typeof(IUIService) ? uiService : null;
    }

    /// <summary>
    ///  Component whose members share names with its action list's members but have independent state.
    /// </summary>
    [Designer(typeof(TargetDesigner))]
    private sealed class TargetComponent : Component
    {
        // Read-only metadata here but not on the action list, so an editor chosen from the component's descriptor
        // would be a read-only text line instead of the action list's editable check box.
        [ReadOnly(true)]
        public bool Enabled { get; set; }

        public bool Visible { get; set; }

        public bool Locked { get; set; }

        public bool Failing { get; set; }
    }

    /// <summary>
    ///  Keeps its own member state, separate from its component, and can fail on write.
    /// </summary>
    private sealed class TargetActionList : DesignerActionList
    {
        private readonly DesignerActionItem[] _items;

        public TargetActionList(TargetComponent target, string label, IComponent? relatedComponent = null)
            : this(
                target,
                new DesignerActionPropertyItem(nameof(Enabled), $"{label} enabled")
                {
                    AllowAssociate = true,
                    RelatedComponent = relatedComponent
                },
                new DesignerActionPropertyItem(nameof(Visible), $"{label} visible"))
        {
        }

        public TargetActionList(TargetComponent target, params DesignerActionItem[] items)
            : base(target)
        {
            _items = items;
        }

        public DesignerActionPropertyItem EnabledItem => (DesignerActionPropertyItem)_items[0];

        public bool Enabled { get; set; }

        public bool Visible { get; set; }

        public List<bool> FailingWrites { get; } = [];

        public bool Failing
        {
            get => false;
            set
            {
                FailingWrites.Add(value);
                throw new InvalidOperationException("Rejected by test");
            }
        }

        public override DesignerActionItemCollection GetSortedActionItems()
        {
            DesignerActionItemCollection items = [];
            foreach (DesignerActionItem item in _items)
            {
                items.Add(item);
            }

            return items;
        }
    }

    /// <summary>
    ///  Supplies the action list that the panel discovers for a related component.
    /// </summary>
    private sealed class TargetDesigner : ComponentDesigner
    {
        private TargetActionList? _list;

        public TargetActionList List => _list ??= new((TargetComponent)Component, "Designer");

        public override DesignerActionListCollection ActionLists => [List];
    }

    /// <summary>
    ///  Serves as the nonvisual design-surface root.
    /// </summary>
    [Designer(typeof(RootDesigner), typeof(IRootDesigner))]
    private sealed class RootComponent : Component;

    /// <summary>
    ///  Supplies the root designer without creating a design view.
    /// </summary>
    private sealed class RootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    /// <summary>
    ///  Hosts components and their designers without a form designer, design view, or clipboard access.
    /// </summary>
    private sealed class TargetDesignSurface : DesignSurface
    {
        public TargetDesignSurface(IUIService uiService)
        {
            ServiceContainer.AddService(typeof(IUIService), uiService);
            BeginLoad(typeof(RootComponent));
            Assert.True(IsLoaded);
            Host = Assert.IsAssignableFrom<IDesignerHost>(GetService(typeof(IDesignerHost)));
        }

        public IDesignerHost Host { get; }
    }
}
