// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.Reflection;

namespace System.ComponentModel.Design.Tests;

/// <summary>
///  Tests command change notifications, selection-derived verbs and handler cleanup on disposal.
/// </summary>
public class MenuCommandServiceNotificationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AddCommand_RemoveCommand_RaiseMatchingNotifications(bool keepSibling)
    {
        // Adding and removing a command each send one notification naming that command,
        // whether or not another command keeps the command group alive.
        using ServiceContainer provider = new();
        using MenuCommandService service = new(provider);
        List<(object? Sender, MenuCommandsChangedType Type, MenuCommand? Command)> notifications = [];
        Guid group = Guid.NewGuid();
        MenuCommand sibling = new(null, new CommandID(group, 2));
        if (keepSibling)
        {
            service.AddCommand(sibling);
        }

        service.MenuCommandsChanged += (sender, e) => notifications.Add((sender, e.ChangeType, e.Command));
        MenuCommand command = new(null, new CommandID(group, 1));

        service.AddCommand(command);

        notifications.Should().Equal((service, MenuCommandsChangedType.CommandAdded, command));

        notifications.Clear();
        service.RemoveCommand(command);

        notifications.Should().Equal((service, MenuCommandsChangedType.CommandRemoved, command));
        service.FindCommand(command.CommandID!).Should().BeNull();
        service.FindCommand(sibling.CommandID!).Should().Be(keepSibling ? sibling : null);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RemoveCommand_UnregisteredCommand_RaisesNothing(bool sameGroup)
    {
        // Removing a command that was never added must not report a removal.
        using ServiceContainer provider = new();
        using MenuCommandService service = new(provider);
        MenuCommand registered = new(null, new CommandID(Guid.NewGuid(), 1));
        service.AddCommand(registered);
        int notifications = 0;
        service.MenuCommandsChanged += (_, _) => notifications++;
        MenuCommand unregistered = new(null, new CommandID(sameGroup ? registered.CommandID!.Guid : Guid.NewGuid(), 2));

        service.RemoveCommand(unregistered);

        notifications.Should().Be(0);
        service.FindCommand(registered.CommandID!).Should().BeSameAs(registered);
    }

    [Theory]
    [InlineData(nameof(MenuCommand.Enabled))]
    [InlineData(nameof(MenuCommand.Checked))]
    [InlineData(nameof(MenuCommand.Visible))]
    [InlineData(nameof(MenuCommand.Supported))]
    public void CommandStatusChange_RaisesCommandChangedUntilRemoved(string property)
    {
        // A status change on a registered command is forwarded once as a change notification
        // for that command; assigning the current value or changing a removed command is silent.
        using ServiceContainer provider = new();
        using MenuCommandService service = new(provider);
        MenuCommand command = new(null, new CommandID(Guid.NewGuid(), 1));
        service.AddCommand(command);
        List<(object? Sender, MenuCommandsChangedType Type, MenuCommand? Command)> notifications = [];
        service.MenuCommandsChanged += (sender, e) => notifications.Add((sender, e.ChangeType, e.Command));
        bool original = GetStatus(command, property);

        SetStatus(command, property, original);
        notifications.Should().BeEmpty();

        SetStatus(command, property, !original);
        notifications.Should().Equal((service, MenuCommandsChangedType.CommandChanged, command));

        notifications.Clear();
        service.RemoveCommand(command);
        notifications.Clear();
        SetStatus(command, property, original);

        notifications.Should().BeEmpty();
    }

    [Fact]
    public void AddVerb_RemoveVerb_RaiseMatchingNotificationsAndUpdateVerbs()
    {
        // Global verbs report addition and removal and are reflected in the current verb list.
        using ServiceContainer provider = new();
        using MenuCommandService service = new(provider);
        List<(object? Sender, MenuCommandsChangedType Type, MenuCommand? Command)> notifications = [];
        service.MenuCommandsChanged += (sender, e) => notifications.Add((sender, e.ChangeType, e.Command));
        DesignerVerb unknown = new("Unknown", (_, _) => { });

        // Removing before any global verb exists is silent.
        service.RemoveVerb(unknown);
        notifications.Should().BeEmpty();

        DesignerVerb verb = new("Global", (_, _) => { });
        service.AddVerb(verb);

        notifications.Should().Equal((service, MenuCommandsChangedType.CommandAdded, verb));
        AssertVerbs(service, verb);

        notifications.Clear();
        service.RemoveVerb(unknown);
        notifications.Should().BeEmpty();
        AssertVerbs(service, verb);

        service.RemoveVerb(verb);

        notifications.Should().Equal((service, MenuCommandsChangedType.CommandRemoved, verb));
        AssertVerbs(service);

        notifications.Clear();
        service.RemoveVerb(verb);
        notifications.Should().BeEmpty();
    }

    [Fact]
    public void AddVerb_RemoveVerb_Null_ThrowsWithoutNotification()
    {
        // Invalid verb arguments fail before any notification is sent.
        using ServiceContainer provider = new();
        using MenuCommandService service = new(provider);
        int notifications = 0;
        service.MenuCommandsChanged += (_, _) => notifications++;

        Assert.Throws<ArgumentNullException>("verb", () => service.AddVerb(null!));
        Assert.Throws<ArgumentNullException>("verb", () => service.RemoveVerb(null!));

        notifications.Should().Be(0);
    }

    [StaFact]
    public void Verbs_FollowSelectedDesignerAndNotifyOnSelectionChange()
    {
        // The verb list tracks the single selected designer: the root offers global verbs plus its
        // own, a child offers only its own, and multiple or empty selections offer none. Each selection
        // change after verbs were computed sends one change notification without a command.
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out ISelectionService selection);
        RootComponent root = (RootComponent)host.RootComponent;
        DesignerVerb rootVerb = new("Root", (_, _) => { });
        root.DesignerVerbs.Add(rootVerb);
        VerbComponent first = (VerbComponent)host.CreateComponent(typeof(VerbComponent), "first");
        DesignerVerb firstVerb = new("First", (_, _) => { });
        first.DesignerVerbs.Add(firstVerb);
        VerbComponent second = (VerbComponent)host.CreateComponent(typeof(VerbComponent), "second");
        DesignerVerb secondVerb = new("Second", (_, _) => { });
        second.DesignerVerbs.Add(secondVerb);
        using MenuCommandService service = new(surface);
        DesignerVerb globalVerb = new("Global", (_, _) => { });
        service.AddVerb(globalVerb);
        List<(object? Sender, MenuCommandsChangedType Type, MenuCommand? Command)> notifications = [];
        service.MenuCommandsChanged += (sender, e) => notifications.Add((sender, e.ChangeType, e.Command));

        selection.SetSelectedComponents(new object[] { root }, SelectionTypes.Replace);
        notifications.Should().Equal((service, MenuCommandsChangedType.CommandChanged, (MenuCommand?)null));
        AssertVerbs(service, globalVerb, rootVerb);

        notifications.Clear();
        selection.SetSelectedComponents(new object[] { first }, SelectionTypes.Replace);
        notifications.Should().Equal((service, MenuCommandsChangedType.CommandChanged, (MenuCommand?)null));
        AssertVerbs(service, firstVerb);
        service.FindCommand(StandardCommands.VerbFirst).Should().BeSameAs(firstVerb);

        notifications.Clear();
        selection.SetSelectedComponents(new object[] { second }, SelectionTypes.Replace);
        notifications.Should().Equal((service, MenuCommandsChangedType.CommandChanged, (MenuCommand?)null));
        AssertVerbs(service, secondVerb);

        notifications.Clear();
        selection.SetSelectedComponents(new object[] { first, second }, SelectionTypes.Replace);
        notifications.Should().Equal((service, MenuCommandsChangedType.CommandChanged, (MenuCommand?)null));
        AssertVerbs(service);

        notifications.Clear();
        selection.SetSelectedComponents(Array.Empty<object>(), SelectionTypes.Replace);
        selection.SelectionCount.Should().Be(0);
        notifications.Should().Equal((service, MenuCommandsChangedType.CommandChanged, (MenuCommand?)null));
        AssertVerbs(service);
        service.FindCommand(StandardCommands.VerbFirst).Should().BeNull();
    }

    [StaFact]
    public void SelectionChange_BeforeVerbsAreComputed_RaisesNothing()
    {
        // The service starts listening to selection lazily, and only reports a selection change
        // when it has a computed verb list to invalidate.
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out ISelectionService selection);
        VerbComponent first = (VerbComponent)host.CreateComponent(typeof(VerbComponent), "first");
        DesignerVerb firstVerb = new("First", (_, _) => { });
        first.DesignerVerbs.Add(firstVerb);
        using MenuCommandService service = new(surface);
        int notifications = 0;
        service.MenuCommandsChanged += (_, _) => notifications++;

        selection.SetSelectedComponents(new object[] { first }, SelectionTypes.Replace);
        notifications.Should().Be(0);

        AssertVerbs(service, firstVerb);
        selection.SetSelectedComponents(new object[] { host.RootComponent }, SelectionTypes.Replace);
        notifications.Should().Be(1);

        // The verb list is invalidated but not yet rebuilt, so a further change is silent.
        selection.SetSelectedComponents(new object[] { first }, SelectionTypes.Replace);
        notifications.Should().Be(1);
        AssertVerbs(service, firstVerb);
    }

    [Fact]
    public void SelectionService_SubscribedOnFirstVerbQueryAndReleasedOnDispose()
    {
        // The service subscribes to selection changes only once verbs are first needed, subscribes
        // once, reports an invalidating change, and unsubscribes when disposed.
        TrackingSelectionService selection = new();
        using ServiceContainer provider = new();
        provider.AddService(typeof(ISelectionService), selection);
        using MenuCommandService service = new(provider);
        int notifications = 0;
        service.MenuCommandsChanged += (_, _) => notifications++;

        selection.SelectionChangingHandlers.Should().Be(0);

        AssertVerbs(service);
        AssertVerbs(service);
        selection.SelectionChangingHandlers.Should().Be(1);

        selection.RaiseSelectionChanging();
        notifications.Should().Be(1);
        AssertVerbs(service);
        selection.SelectionChangingHandlers.Should().Be(1);

        service.Dispose();

        selection.SelectionChangingHandlers.Should().Be(0);
        selection.RaiseSelectionChanging();
        notifications.Should().Be(1);
    }

    [StaFact]
    public void Verbs_SelectedDesignerVerbsTakePrecedenceOverDuplicateNames()
    {
        // When a selected designer and a global verb share a name, ignoring case, only the
        // designer's verb is offered while distinct global verbs remain.
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out ISelectionService selection);
        RootComponent root = (RootComponent)host.RootComponent;
        DesignerVerb rootVerb = new("refresh", (_, _) => { });
        root.DesignerVerbs.Add(rootVerb);
        using MenuCommandService service = new(surface);
        DesignerVerb duplicateGlobal = new("Refresh", (_, _) => { });
        DesignerVerb otherGlobal = new("Other", (_, _) => { });
        service.AddVerb(duplicateGlobal);
        service.AddVerb(otherGlobal);

        selection.SetSelectedComponents(new object[] { root }, SelectionTypes.Replace);

        AssertVerbs(service, otherGlobal, rootVerb);
    }

    [StaFact]
    public void Verbs_IncludeDesignerActionVerbsForSelectedComponent()
    {
        // Designer actions marked as verbs are offered for the selected component, actions not marked
        // are omitted, and the designer's own verb wins over an action with the same name.
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out ISelectionService selection);
        VerbComponent first = (VerbComponent)host.CreateComponent(typeof(VerbComponent), "first");
        DesignerVerb firstVerb = new("First", (_, _) => { });
        first.DesignerVerbs.Add(firstVerb);
        VerbComponent second = (VerbComponent)host.CreateComponent(typeof(VerbComponent), "second");
        using DesignerActionService actionService = new(surface);
        VerbActionList actionList = new(first);
        actionService.Add(first, actionList);
        using MenuCommandService service = new(surface);

        selection.SetSelectedComponents(new object[] { first }, SelectionTypes.Replace);

        DesignerVerb[] verbs = [.. service.Verbs.Cast<DesignerVerb>()];
        verbs.Select(v => v.Text).Should().Equal("Action", "First");
        verbs[1].Should().BeSameAs(firstVerb);
        verbs[0].Invoke();
        actionList.Invocations.Should().Be(1);

        selection.SetSelectedComponents(new object[] { second }, SelectionTypes.Replace);
        AssertVerbs(service);
    }

    [StaFact]
    public void Verbs_DesignerActionVerbWithRelatedComponent_OfferedAndInvokedOnlyForOwner()
    {
        // An action verb whose item names a different, sited component as related is still offered and
        // invoked for the component that owns the action list, and selecting the related component offers nothing.
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out ISelectionService selection);
        VerbComponent owner = (VerbComponent)host.CreateComponent(typeof(VerbComponent), "owner");
        VerbComponent related = (VerbComponent)host.CreateComponent(typeof(VerbComponent), "related");
        using DesignerActionService actionService = new(surface);
        RelatedVerbActionList actionList = new(owner, related);
        actionService.Add(owner, actionList);
        using MenuCommandService service = new(surface);

        selection.SetSelectedComponents(new object[] { owner }, SelectionTypes.Replace);

        DesignerVerb verb = service.Verbs.Cast<DesignerVerb>().Should().ContainSingle().Subject;
        verb.Text.Should().Be("Related action");
        verb.Invoke();
        actionList.Invocations.Should().Equal(owner);
        actionList.VerbItem.RelatedComponent.Should().BeSameAs(related);
        actionList.VerbItem.IncludeAsDesignerVerb.Should().BeTrue();
        actionList.HiddenItem.RelatedComponent.Should().BeSameAs(related);

        selection.SetSelectedComponents(new object[] { related }, SelectionTypes.Replace);
        AssertVerbs(service);

        // The verb stays bound to the owner's action list after the selection moves away.
        verb.Invoke();
        actionList.Invocations.Should().Equal(owner, owner);
        actionList.VerbItem.RelatedComponent.Should().BeSameAs(related);
    }

    [StaFact]
    public void Verbs_DesignerActionVerbFailures_SurfaceWhenInvoked()
    {
        // Action verbs are listed without resolving their methods: a verb with no matching method reports the
        // missing method only when invoked, a throwing method's exception is wrapped, and the cached verbs stay put.
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out ISelectionService selection);
        VerbComponent first = (VerbComponent)host.CreateComponent(typeof(VerbComponent), "first");
        using DesignerActionService actionService = new(surface);
        FailingVerbActionList actionList = new(first);
        actionService.Add(first, actionList);
        using MenuCommandService service = new(surface);

        selection.SetSelectedComponents(new object[] { first }, SelectionTypes.Replace);

        DesignerVerbCollection cached = service.Verbs;
        DesignerVerb[] verbs = [.. cached.Cast<DesignerVerb>()];
        verbs.Select(v => v.Text).Should().Equal("Missing", "Throwing");

        Action invokeMissing = verbs[0].Invoke;
        invokeMissing.Should().Throw<InvalidOperationException>()
            .WithMessage(string.Format(SR.DesignerActionPanel_CouldNotFindMethod, FailingVerbActionList.MissingMethodName));

        Action invokeThrowing = verbs[1].Invoke;
        invokeThrowing.Should().Throw<TargetInvocationException>()
            .Which.InnerException.Should().BeSameAs(actionList.Failure);

        service.Verbs.Should().BeSameAs(cached);
    }

    [StaFact]
    public void Verbs_RootDesignerActionVerbsOverrideGlobalVerbsWithSameName()
    {
        // On the root, an action verb replaces a global verb with the same name, ignoring case, while
        // distinct global verbs remain ahead of it.
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out ISelectionService selection);
        IComponent root = host.RootComponent;
        using DesignerActionService actionService = new(surface);
        RootVerbActionList actionList = new(root);
        actionService.Add(root, actionList);
        using MenuCommandService service = new(surface);
        int globalInvocations = 0;
        DesignerVerb duplicateGlobal = new("Refresh", (_, _) => globalInvocations++);
        DesignerVerb otherGlobal = new("Other", (_, _) => { });
        service.AddVerb(duplicateGlobal);
        service.AddVerb(otherGlobal);

        selection.SetSelectedComponents(new object[] { root }, SelectionTypes.Replace);

        DesignerVerb[] verbs = [.. service.Verbs.Cast<DesignerVerb>()];
        verbs.Select(v => v.Text).Should().Equal("Other", "refresh");
        verbs[0].Should().BeSameAs(otherGlobal);
        verbs[1].Invoke();
        actionList.Invocations.Should().Be(1);
        globalInvocations.Should().Be(0);
    }

    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Verbs_InheritedReadOnlySelection_OffersNoVerbs(bool selectRoot)
    {
        // A read-only inherited component offers neither its designer's verbs nor, when it is
        // the root that would otherwise receive them, the global verbs.
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out ISelectionService selection, typeof(ReadOnlyRootComponent));
        ReadOnlyRootComponent root = (ReadOnlyRootComponent)host.RootComponent;
        root.DesignerVerbs.Add(new DesignerVerb("Root", (_, _) => { }));
        ReadOnlyVerbComponent child = (ReadOnlyVerbComponent)host.CreateComponent(typeof(ReadOnlyVerbComponent), "readOnly");
        child.DesignerVerbs.Add(new DesignerVerb("Hidden", (_, _) => { }));
        IComponent selected = selectRoot ? root : child;
        TypeDescriptor.GetAttributes(selected).Contains(InheritanceAttribute.InheritedReadOnly).Should().BeTrue();
        using MenuCommandService service = new(surface);
        service.AddVerb(new DesignerVerb("Global", (_, _) => { }));

        selection.SetSelectedComponents(new object[] { selected }, SelectionTypes.Replace);

        AssertVerbs(service);
    }

    [StaFact]
    public void Verbs_TypeRefreshOfVerbSource_RebuildsVerbs()
    {
        // Verbs are cached until the selected designer's component type is refreshed;
        // refreshing an unrelated type keeps the cached list.
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out ISelectionService selection);
        VerbComponent first = (VerbComponent)host.CreateComponent(typeof(VerbComponent), "first");
        DesignerVerb firstVerb = new("First", (_, _) => { });
        first.DesignerVerbs.Add(firstVerb);
        using MenuCommandService service = new(surface);
        selection.SetSelectedComponents(new object[] { first }, SelectionTypes.Replace);
        DesignerVerbCollection cached = service.Verbs;
        AssertVerbs(service, firstVerb);
        DesignerVerb addedVerb = new("Added", (_, _) => { });
        first.DesignerVerbs.Add(addedVerb);

        TypeDescriptor.GetProperties(typeof(UnrelatedComponent));
        int unrelatedRefreshes = 0;
        RefreshEventHandler onRefreshed = e =>
        {
            if (e.TypeChanged == typeof(UnrelatedComponent))
            {
                unrelatedRefreshes++;
            }
        };

        TypeDescriptor.Refreshed += onRefreshed;
        try
        {
            TypeDescriptor.Refresh(typeof(UnrelatedComponent));
        }
        finally
        {
            TypeDescriptor.Refreshed -= onRefreshed;
        }

        unrelatedRefreshes.Should().Be(1);
        service.Verbs.Should().BeSameAs(cached);

        TypeDescriptor.Refresh(first);

        service.Verbs.Should().NotBeSameAs(cached);
        AssertVerbs(service, firstVerb, addedVerb);
    }

    [StaFact]
    public void Dispose_DetachesCommandSelectionAndRefreshHandlers()
    {
        // After disposal, command status, selection and type refresh changes no longer reach the
        // service, registered commands are released, and disposing again is harmless.
        using DesignSurface surface = CreateSurface(out IDesignerHost host, out ISelectionService selection);
        VerbComponent first = (VerbComponent)host.CreateComponent(typeof(VerbComponent), "first");
        DesignerVerb firstVerb = new("First", (_, _) => { });
        first.DesignerVerbs.Add(firstVerb);
        using MenuCommandService service = new(surface);
        MenuCommand command = new(null, new CommandID(Guid.NewGuid(), 1));
        service.AddCommand(command);
        selection.SetSelectedComponents(new object[] { first }, SelectionTypes.Replace);
        DesignerVerbCollection cached = service.Verbs;
        int notifications = 0;
        service.MenuCommandsChanged += (_, _) => notifications++;

        service.Dispose();

        command.Enabled = !command.Enabled;
        selection.SetSelectedComponents(new object[] { host.RootComponent }, SelectionTypes.Replace);
        TypeDescriptor.Refresh(first);

        notifications.Should().Be(0);
        service.Verbs.Should().BeSameAs(cached);
        service.FindCommand(command.CommandID!).Should().BeNull();

        service.Dispose();
        notifications.Should().Be(0);
    }

    [Fact]
    public void Dispose_WithoutDesignerServices_DetachesCommandHandlers()
    {
        // Disposal detaches registered commands even when no selection service was ever used.
        using ServiceContainer provider = new();
        using MenuCommandService service = new(provider);
        MenuCommand first = new(null, new CommandID(Guid.NewGuid(), 1));
        MenuCommand second = new(null, new CommandID(first.CommandID!.Guid, 2));
        service.AddCommand(first);
        service.AddCommand(second);
        int notifications = 0;
        service.MenuCommandsChanged += (_, _) => notifications++;

        service.Dispose();
        first.Checked = !first.Checked;
        second.Visible = !second.Visible;

        notifications.Should().Be(0);
        service.FindCommand(first.CommandID).Should().BeNull();
        service.FindCommand(second.CommandID!).Should().BeNull();
    }

    private static DesignSurface CreateSurface(out IDesignerHost host, out ISelectionService selection, Type? rootType = null)
    {
        DesignSurface surface = new();
        surface.BeginLoad(rootType ?? typeof(RootComponent));
        surface.IsLoaded.Should().BeTrue();
        host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        selection = (ISelectionService)surface.GetService(typeof(ISelectionService))!;
        return surface;
    }

    private static void AssertVerbs(MenuCommandService service, params DesignerVerb[] expected)
    {
        DesignerVerbCollection verbs = service.Verbs;
        verbs.Count.Should().Be(expected.Length);
        for (int i = 0; i < expected.Length; i++)
        {
            verbs[i].Should().BeSameAs(expected[i]);
        }
    }

    private static bool GetStatus(MenuCommand command, string property) => property switch
    {
        nameof(MenuCommand.Enabled) => command.Enabled,
        nameof(MenuCommand.Checked) => command.Checked,
        nameof(MenuCommand.Visible) => command.Visible,
        nameof(MenuCommand.Supported) => command.Supported,
        _ => throw new ArgumentOutOfRangeException(nameof(property))
    };

    private static void SetStatus(MenuCommand command, string property, bool value)
    {
        switch (property)
        {
            case nameof(MenuCommand.Enabled):
                command.Enabled = value;
                break;
            case nameof(MenuCommand.Checked):
                command.Checked = value;
                break;
            case nameof(MenuCommand.Visible):
                command.Visible = value;
                break;
            case nameof(MenuCommand.Supported):
                command.Supported = value;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(property));
        }
    }

    /// <summary>
    ///  Provides a nonvisual root for the real designer host.
    /// </summary>
    [Designer(typeof(RootDesigner), typeof(IRootDesigner))]
    private class RootComponent : Component
    {
        internal List<DesignerVerb> DesignerVerbs { get; } = [];
    }

    /// <summary>
    ///  Avoids visual designer services and any system clipboard interaction.
    /// </summary>
    private class RootDesigner : ComponentDesigner, IRootDesigner
    {
        public ViewTechnology[] SupportedTechnologies => [ViewTechnology.Default];

        public object GetView(ViewTechnology technology) => throw new NotSupportedException();

        public override DesignerVerbCollection Verbs => new([.. ((RootComponent)Component).DesignerVerbs]);
    }

    [Designer(typeof(ReadOnlyRootDesigner), typeof(IRootDesigner))]
    private sealed class ReadOnlyRootComponent : RootComponent;

    /// <summary>
    ///  Marks the root as inherited read-only without a global type description provider.
    /// </summary>
    private sealed class ReadOnlyRootDesigner : RootDesigner
    {
        protected override void PostFilterAttributes(IDictionary attributes)
        {
            attributes[typeof(InheritanceAttribute)] = InheritanceAttribute.InheritedReadOnly;
            base.PostFilterAttributes(attributes);
        }
    }

    [Designer(typeof(VerbDesigner))]
    private sealed class VerbComponent : Component
    {
        internal List<DesignerVerb> DesignerVerbs { get; } = [];
    }

    private class VerbDesigner : ComponentDesigner
    {
        public override DesignerVerbCollection Verbs => Component is VerbComponent verbComponent
            ? new([.. verbComponent.DesignerVerbs])
            : new([.. ((ReadOnlyVerbComponent)Component).DesignerVerbs]);
    }

    [Designer(typeof(ReadOnlyVerbDesigner))]
    private sealed class ReadOnlyVerbComponent : Component
    {
        internal List<DesignerVerb> DesignerVerbs { get; } = [];
    }

    /// <summary>
    ///  Marks its component as inherited read-only without a global type description provider.
    /// </summary>
    private sealed class ReadOnlyVerbDesigner : VerbDesigner
    {
        protected override void PostFilterAttributes(IDictionary attributes)
        {
            attributes[typeof(InheritanceAttribute)] = InheritanceAttribute.InheritedReadOnly;
            base.PostFilterAttributes(attributes);
        }
    }

    private sealed class UnrelatedComponent : Component;

    /// <summary>
    ///  Counts selection-changing subscriptions and raises the event on demand.
    /// </summary>
    private sealed class TrackingSelectionService : ISelectionService
    {
        private EventHandler? _selectionChanging;

        public int SelectionChangingHandlers { get; private set; }

        public object? PrimarySelection => null;

        public int SelectionCount => 0;

        public event EventHandler? SelectionChanged
        {
            add { }
            remove { }
        }

        public event EventHandler? SelectionChanging
        {
            add
            {
                _selectionChanging += value;
                SelectionChangingHandlers++;
            }
            remove
            {
                _selectionChanging -= value;
                SelectionChangingHandlers--;
            }
        }

        public void RaiseSelectionChanging() => _selectionChanging?.Invoke(this, EventArgs.Empty);

        public bool GetComponentSelected(object component) => false;

        public ICollection GetSelectedComponents() => Array.Empty<object>();

        public void SetSelectedComponents(ICollection? components) { }

        public void SetSelectedComponents(ICollection? components, SelectionTypes selectionType) { }
    }

    private sealed class VerbActionList(IComponent component) : DesignerActionList(component)
    {
        public int Invocations { get; private set; }

        public void RunAction() => Invocations++;

        public override DesignerActionItemCollection GetSortedActionItems() =>
        [
            new DesignerActionMethodItem(this, nameof(RunAction), "Action", includeAsDesignerVerb: true),
            new DesignerActionMethodItem(this, nameof(RunAction), "Hidden", includeAsDesignerVerb: false),
            new DesignerActionMethodItem(this, nameof(RunAction), "first", includeAsDesignerVerb: true)
        ];
    }

    /// <summary>
    ///  Offers a verb and a non-verb action that both name a component other than the list's owner as related.
    /// </summary>
    private sealed class RelatedVerbActionList : DesignerActionList
    {
        public RelatedVerbActionList(IComponent owner, IComponent related) : base(owner)
        {
            VerbItem = new(this, nameof(RunAction), "Related action", includeAsDesignerVerb: true) { RelatedComponent = related };
            HiddenItem = new(this, nameof(RunAction), "Related hidden", includeAsDesignerVerb: false) { RelatedComponent = related };
        }

        public DesignerActionMethodItem VerbItem { get; }

        public DesignerActionMethodItem HiddenItem { get; }

        public List<IComponent?> Invocations { get; } = [];

        public void RunAction() => Invocations.Add(Component);

        public override DesignerActionItemCollection GetSortedActionItems() => [VerbItem, HiddenItem];
    }

    /// <summary>
    ///  Offers one verb with no matching method and one whose method throws.
    /// </summary>
    private sealed class FailingVerbActionList(IComponent component) : DesignerActionList(component)
    {
        public const string MissingMethodName = "NoSuchMethod";

        public Exception? Failure { get; private set; }

        public void Throw()
        {
            InvalidOperationException failure = new();
            Failure = failure;
            throw failure;
        }

        public override DesignerActionItemCollection GetSortedActionItems() =>
        [
            new DesignerActionMethodItem(this, MissingMethodName, "Missing", includeAsDesignerVerb: true),
            new DesignerActionMethodItem(this, nameof(Throw), "Throwing", includeAsDesignerVerb: true)
        ];
    }

    private sealed class RootVerbActionList(IComponent component) : DesignerActionList(component)
    {
        public int Invocations { get; private set; }

        public void RunAction() => Invocations++;

        public override DesignerActionItemCollection GetSortedActionItems() =>
        [
            new DesignerActionMethodItem(this, nameof(RunAction), "refresh", includeAsDesignerVerb: true)
        ];
    }
}
