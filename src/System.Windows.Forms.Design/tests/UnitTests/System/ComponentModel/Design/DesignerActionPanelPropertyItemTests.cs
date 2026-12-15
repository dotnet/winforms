// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.Reflection;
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
        // The related component is only association metadata; the line reads and writes the action list's own member,
        // not the same-named member on the list's component or on the related component.
        Mock<IUIService> uiService = CreateUIService();
        using TargetComponent target = new() { Enabled = true };
        using TargetComponent related = new() { Enabled = true };
        TargetActionList list = new(target, "Primary", related);
        using DesignerActionPanel panel = new(new FakeServiceProvider(uiService.Object));

        panel.UpdateTasks([list], [], "Title", subtitle: null);

        GetCheckBoxTexts(panel).Should().BeEquivalentTo(["Primary enabled", "Primary visible"]);
        CheckBox enabled = GetCheckBox(panel, "Primary enabled");
        Assert.False(enabled.Checked);

        enabled.Checked = true;

        Assert.True(list.Enabled);
        Assert.False(list.Visible);

        enabled.Checked = false;

        Assert.False(list.Enabled);
        Assert.True(target.Enabled);
        Assert.True(related.Enabled);
        Assert.False(target.Visible);
        Assert.False(related.Visible);
        Assert.Same(related, list.EnabledItem.RelatedComponent);
        uiService.Verify(service => service.ShowError(It.IsAny<string>()), Times.Never);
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
    public void PropertyLine_SetterThrows_ReportsUnwrappedErrorWithoutEditingOtherComponents()
    {
        // A failing setter is reported through the UI service with the inner exception's message,
        // and nothing is written to the list's component or the related component instead.
        Mock<IUIService> uiService = CreateUIService();
        List<string> errors = [];
        uiService.Setup(service => service.ShowError(It.IsAny<string>())).Callback<string>(errors.Add);
        using TargetComponent target = new();
        using TargetComponent related = new();
        DesignerActionPropertyItem item = new(nameof(TargetActionList.Failing), "Failing") { RelatedComponent = related };
        TargetActionList list = new(target, item);
        using DesignerActionPanel panel = new(new FakeServiceProvider(uiService.Object));
        panel.UpdateTasks([list], [], "Title", subtitle: null);

        GetCheckBox(panel, "Failing").Checked = true;

        Assert.Equal(
            string.Format(SR.DesignerActionPanel_ErrorSettingValue, true, nameof(TargetActionList.Failing), TargetActionList.FailureMessage),
            Assert.Single(errors));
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
        uiService.Verify(service => service.ShowError(It.IsAny<string>()), Times.Never);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void UpdateTasks_HostedRelatedComponent_AssociatedLinesEditTheirOwnList(bool registerActionService)
    {
        // In a hosted designer, the related component's associable items are shown alongside the primary item.
        // They come from the related component's designer and, when the action service is available, from lists
        // registered with that service. Lines with the same member name stay bound to their own action lists,
        // never to either component.
        Mock<IUIService> uiService = CreateUIService();
        using TargetDesignSurface surface = new(uiService.Object);
        var primary = (TargetComponent)surface.Host.CreateComponent(typeof(TargetComponent), "primary");
        var related = (TargetComponent)surface.Host.CreateComponent(typeof(TargetComponent), "related");
        primary.Enabled = true;
        related.Enabled = true;
        TargetActionList list = new(primary, "Primary", related);
        TargetActionList relatedList = Assert.IsType<TargetDesigner>(surface.Host.GetDesigner(related)).List;
        TargetActionList serviceList = new(related, "Service");
        using DesignerActionService? actionService = registerActionService ? new(surface) : null;
        actionService?.Add(related, serviceList);
        using DesignerActionPanel panel = new(surface);

        panel.UpdateTasks([list], [], "Title", subtitle: null);

        // Non-associable items from the related component's lists are not shown.
        List<string> expectedTexts = ["Primary enabled", "Primary visible", "Designer enabled"];
        if (registerActionService)
        {
            expectedTexts.Add("Service enabled");
        }

        GetCheckBoxTexts(panel).Should().BeEquivalentTo(expectedTexts);

        // Turn each line on, then off, checking all three lists after every edit so a stray write to another
        // list is caught whether that list is currently on or off.
        void AssertEnabled(bool primaryList, bool designerList, bool registeredList)
        {
            Assert.Equal(primaryList, list.Enabled);
            Assert.Equal(designerList, relatedList.Enabled);
            Assert.Equal(registeredList, serviceList.Enabled);
        }

        GetCheckBox(panel, "Designer enabled").Checked = true;
        AssertEnabled(primaryList: false, designerList: true, registeredList: false);

        GetCheckBox(panel, "Primary enabled").Checked = true;
        AssertEnabled(primaryList: true, designerList: true, registeredList: false);

        if (registerActionService)
        {
            GetCheckBox(panel, "Service enabled").Checked = true;
            AssertEnabled(primaryList: true, designerList: true, registeredList: true);

            GetCheckBox(panel, "Service enabled").Checked = false;
            AssertEnabled(primaryList: true, designerList: true, registeredList: false);
        }

        GetCheckBox(panel, "Primary enabled").Checked = false;
        AssertEnabled(primaryList: false, designerList: true, registeredList: false);

        GetCheckBox(panel, "Designer enabled").Checked = false;
        AssertEnabled(primaryList: false, designerList: false, registeredList: false);

        Assert.False(list.Visible);
        Assert.False(relatedList.Visible);
        Assert.False(serviceList.Visible);
        Assert.True(primary.Enabled);
        Assert.True(related.Enabled);
        Assert.Same(related, list.EnabledItem.RelatedComponent);
        uiService.Verify(service => service.ShowError(It.IsAny<string>()), Times.Never);
    }

    private static Mock<IUIService> CreateUIService()
    {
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
        public const string FailureMessage = "Rejected by test";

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

        public bool Failing
        {
            get => false;

            // Wrap explicitly: the property descriptor already unwraps the reflection-generated wrapper,
            // so only this extra layer reaches the panel's own unwrapping.
            set => throw new TargetInvocationException(new InvalidOperationException(FailureMessage));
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
