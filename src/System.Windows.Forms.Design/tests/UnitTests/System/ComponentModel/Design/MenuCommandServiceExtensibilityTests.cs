// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Windows.Forms.Design;

namespace System.ComponentModel.Design.Tests;

public class MenuCommandServiceExtensibilityTests
{
    private static readonly Guid s_customGroup = new("8f4f2c0e-5d1a-4f0b-9a52-6c1de0b0a1c3");

    private static CommandID GetMenuId(int menuKind) => menuKind switch
    {
        0 => MenuCommands.SelectionMenu,
        1 => MenuCommands.ComponentTrayMenu,
        _ => new CommandID(s_customGroup, 0x4242)
    };

    // A host that shows its own context menu gets exactly the menu ID and screen
    // coordinates it was asked for, whether callers use the interface or the class.
    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, -5, 7)]
    [InlineData(2, int.MinValue, int.MaxValue)]
    public void ShowContextMenu_Override_ReceivesOriginalIdAndCoordinates(int menuKind, int x, int y)
    {
        using ServiceContainer provider = new();
        using ContextMenuHostService service = new(provider);
        CommandID menuId = GetMenuId(menuKind);

        ((IMenuCommandService)service).ShowContextMenu(menuId, x, y);
        service.ShowContextMenu(menuId, x, y);

        Assert.Equal(2, service.Requests.Count);
        foreach ((CommandID id, int requestX, int requestY) in service.Requests)
        {
            Assert.Same(menuId, id);
            Assert.Equal(x, requestX);
            Assert.Equal(y, requestY);
        }
    }

    // The base service has no menu UI: showing a context menu does not run a command
    // registered under the same ID, raise change notifications or alter the verbs.
    [Fact]
    public void ShowContextMenu_BaseService_DoesNotInvokeOrNotify()
    {
        using ServiceContainer provider = new();
        using MenuCommandService service = new(provider);
        CommandID menuId = MenuCommands.SelectionMenu;
        int invoked = 0;
        MenuCommand command = new((sender, e) => invoked++, menuId);
        DesignerVerb verb = new("Verb", (sender, e) => invoked++);
        service.AddCommand(command);
        service.AddVerb(verb);
        int notifications = 0;
        service.MenuCommandsChanged += (sender, e) => notifications++;

        ((IMenuCommandService)service).ShowContextMenu(menuId, 10, 20);
        service.ShowContextMenu(new CommandID(s_customGroup, 1), -1, -1);

        Assert.Equal(0, invoked);
        Assert.Equal(0, notifications);
        Assert.Same(command, service.FindCommand(menuId));
        Assert.Same(verb, Assert.Single(service.Verbs.Cast<DesignerVerb>()));
    }

    // The base implementation performs no validation, so a null menu ID is ignored rather than rejected.
    [Fact]
    public void ShowContextMenu_BaseService_NullMenuId_DoesNotThrow()
    {
        using ServiceContainer provider = new();
        using MenuCommandService service = new(provider);

        ((IMenuCommandService)service).ShowContextMenu(null!, 0, 0);
    }

    // A component designer asking for its context menu routes the selection menu ID
    // and the original coordinates to the host's menu command service override.
    [WinFormsTheory]
    [InlineData(0, 0)]
    [InlineData(-12, 34)]
    [InlineData(int.MinValue, int.MaxValue)]
    public void ComponentDesigner_ShowContextMenu_RoutesSelectionMenuToHostOverride(int x, int y)
    {
        using ServiceContainer provider = new();
        using ContextMenuHostService service = new(provider);
        provider.AddService(typeof(IMenuCommandService), service);
        using DesignSurface surface = new(provider);
        IDesignerHost host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        host.CreateComponent(typeof(RootComponent), "root");
        Component component = (Component)host.CreateComponent(typeof(Component), "child");
        ComponentDesigner designer = Assert.IsAssignableFrom<ComponentDesigner>(host.GetDesigner(component));

        designer.ShowContextMenu(x, y);

        (CommandID id, int requestX, int requestY) = Assert.Single(service.Requests);
        Assert.Same(MenuCommands.SelectionMenu, id);
        Assert.Equal(x, requestX);
        Assert.Equal(y, requestY);
    }

    // Without a menu command service on the surface, a designer's context menu request is silently ignored.
    [WinFormsFact]
    public void ComponentDesigner_ShowContextMenu_WithoutMenuService_DoesNothing()
    {
        using DesignSurface surface = new();
        IDesignerHost host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        host.CreateComponent(typeof(RootComponent), "root");
        Component component = (Component)host.CreateComponent(typeof(Component), "child");
        ComponentDesigner designer = Assert.IsAssignableFrom<ComponentDesigner>(host.GetDesigner(component));

        Assert.Null(surface.GetService(typeof(IMenuCommandService)));
        designer.ShowContextMenu(1, 2);
    }

    // A host that re-implements the interface lookup controls which command GlobalInvoke runs:
    // it receives the caller's original ID and may supply a command the base registry does not hold.
    [Theory]
    [BoolData]
    public void GlobalInvoke_ReimplementedLookup_InvokesCommandSuppliedByHost(bool withArgument)
    {
        using ServiceContainer provider = new();
        using CustomLookupService service = new(provider);
        CommandID commandId = new(s_customGroup, 7);
        object argument = new();
        List<(bool WithArgument, object? Argument)> invocations = [];
        HostCommand hostCommand = new(commandId, invocations);
        service.Lookup = id => hostCommand;

        bool result = withArgument ? service.GlobalInvoke(commandId, argument) : service.GlobalInvoke(commandId);

        Assert.True(result);
        Assert.Same(commandId, Assert.Single(service.LookupRequests));
        (bool invokedWithArgument, object? invokedArgument) = Assert.Single(invocations);
        Assert.Equal(withArgument, invokedWithArgument);
        Assert.Same(withArgument ? argument : null, invokedArgument);
        Assert.Null(service.FindCommand(commandId));
    }

    // A re-implemented lookup can hide a registered command from GlobalInvoke, while the
    // non-virtual public FindCommand overload still searches only the base registry.
    [Theory]
    [BoolData]
    public void GlobalInvoke_ReimplementedLookup_CanHideRegisteredCommand(bool withArgument)
    {
        using ServiceContainer provider = new();
        using CustomLookupService service = new(provider);
        CommandID commandId = new(s_customGroup, 8);
        int invoked = 0;
        MenuCommand registered = new((sender, e) => invoked++, commandId);
        service.AddCommand(registered);
        service.LookupRequests.Clear();
        service.Lookup = id => null;

        bool result = withArgument ? service.GlobalInvoke(commandId, new object()) : service.GlobalInvoke(commandId);

        Assert.False(result);
        Assert.Equal(0, invoked);
        Assert.Same(commandId, Assert.Single(service.LookupRequests));
        Assert.Null(((IMenuCommandService)service).FindCommand(commandId));
        Assert.Same(registered, service.FindCommand(commandId));
    }

    // A custom lookup can map an alias ID onto a registered command by calling the protected
    // GUID/ID lookup, which is reachable from derived hosts but is not itself overridable.
    [Fact]
    public void GlobalInvoke_ReimplementedLookup_CanAliasThroughProtectedLookup()
    {
        using ServiceContainer provider = new();
        using CustomLookupService service = new(provider);
        CommandID realId = new(s_customGroup, 9);
        CommandID aliasId = new(s_customGroup, 900);
        int invoked = 0;
        MenuCommand registered = new((sender, e) => invoked++, realId);
        service.AddCommand(registered);
        service.Lookup = id => id.Equals(aliasId) ? service.BaseFindCommand(realId.Guid, realId.ID) : null;

        Assert.Same(registered, ((IMenuCommandService)service).FindCommand(aliasId));
        Assert.True(service.GlobalInvoke(aliasId));

        Assert.Equal(1, invoked);
        Assert.Null(service.FindCommand(aliasId));
        Assert.False(service.GlobalInvoke(new CommandID(s_customGroup, 901)));
        Assert.Equal(1, invoked);
    }

    // AddCommand checks for duplicates only through the interface lookup: a host lookup that reports
    // a command rejects an ID the base registry lacks, and one that reports none accepts an ID the
    // base registry already holds.
    [Theory]
    [BoolData]
    public void AddCommand_ReimplementedLookup_DecidesDuplicates(bool lookupReportsExisting)
    {
        using ServiceContainer provider = new();
        using CustomLookupService service = new(provider);
        CommandID commandId = new(s_customGroup, 10);
        MenuCommand existing = new((sender, e) => { }, commandId);
        MenuCommand command = new((sender, e) => { }, commandId);
        if (lookupReportsExisting)
        {
            service.Lookup = id => existing;
        }
        else
        {
            service.AddCommand(existing);
            Assert.Same(existing, service.FindCommand(commandId));
            service.LookupRequests.Clear();
        }

        List<MenuCommandsChangedEventArgs> notifications = [];
        service.MenuCommandsChanged += (sender, e) => notifications.Add(e);

        if (lookupReportsExisting)
        {
            Assert.Throws<ArgumentException>(() => service.AddCommand(command));
            Assert.Empty(notifications);
            Assert.Null(service.FindCommand(commandId));
        }
        else
        {
            service.AddCommand(command);
            MenuCommandsChangedEventArgs added = Assert.Single(notifications);
            Assert.Equal(MenuCommandsChangedType.CommandAdded, added.ChangeType);
            Assert.Same(command, added.Command);
            service.RemoveCommand(existing);
            Assert.Same(command, service.FindCommand(commandId));
        }

        Assert.Same(commandId, Assert.Single(service.LookupRequests));
    }

    private sealed class ContextMenuHostService : MenuCommandService
    {
        public ContextMenuHostService(IServiceProvider provider) : base(provider)
        {
        }

        public List<(CommandID Id, int X, int Y)> Requests { get; } = [];

        public override void ShowContextMenu(CommandID menuID, int x, int y) => Requests.Add((menuID, x, y));
    }

    private sealed class CustomLookupService : MenuCommandService, IMenuCommandService
    {
        public CustomLookupService(IServiceProvider provider) : base(provider)
        {
        }

        public Func<CommandID, MenuCommand?> Lookup { get; set; } = id => null;

        public List<CommandID> LookupRequests { get; } = [];

        public MenuCommand? BaseFindCommand(Guid guid, int id) => FindCommand(guid, id);

        MenuCommand? IMenuCommandService.FindCommand(CommandID commandID)
        {
            LookupRequests.Add(commandID);
            return Lookup(commandID);
        }
    }

    private sealed class HostCommand : MenuCommand
    {
        private readonly List<(bool WithArgument, object? Argument)> _invocations;

        public HostCommand(CommandID id, List<(bool WithArgument, object? Argument)> invocations)
            : base((sender, e) => { }, id)
            => _invocations = invocations;

        public override void Invoke() => _invocations.Add((false, null));

        public override void Invoke(object arg) => _invocations.Add((true, arg));
    }

    private sealed class RootDesigner : ComponentDesigner, IRootDesigner
    {
        public ViewTechnology[] SupportedTechnologies => [];

        public object GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    [Designer(typeof(RootDesigner), typeof(IRootDesigner))]
    private sealed class RootComponent : Component
    {
    }
}
