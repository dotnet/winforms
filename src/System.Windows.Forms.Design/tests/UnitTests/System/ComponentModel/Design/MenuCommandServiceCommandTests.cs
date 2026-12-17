// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.ComponentModel.Design.Tests;

/// <summary>
///  Tests registered command lookup and invocation without a designer host.
/// </summary>
public class MenuCommandServiceCommandTests
{
    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(0)]
    [InlineData(int.MaxValue)]
    public void AddCommand_FindCommand_MatchesGroupAndId(int id)
    {
        // Equivalent IDs find the original command, even when another group uses the same numeric ID.
        using ServiceContainer provider = new();
        using MenuCommandService service = new(provider);
        Guid group = Guid.NewGuid();
        MenuCommand first = new(null, new CommandID(group, id));
        MenuCommand otherGroup = new(null, new CommandID(Guid.NewGuid(), id));
        MenuCommand otherId = new(null, new CommandID(group, ~id));

        service.AddCommand(first);
        service.AddCommand(otherGroup);
        service.AddCommand(otherId);

        service.FindCommand(new CommandID(group, id)).Should().BeSameAs(first);
        service.FindCommand(new CommandID(otherGroup.CommandID!.Guid, id)).Should().BeSameAs(otherGroup);
        service.FindCommand(new CommandID(group, ~id)).Should().BeSameAs(otherId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AddCommand_DuplicateId_ThrowsAndPreservesOriginal(bool sameInstance)
    {
        // Rejecting either the same command or an equivalent ID must leave the original executable.
        using ServiceContainer provider = new();
        using MenuCommandService service = new(provider);
        CommandID id = new(Guid.NewGuid(), 1);
        int calls = 0;
        MenuCommand original = new((_, _) => calls++, id);
        MenuCommand duplicate = sameInstance
            ? original
            : new((_, _) => Assert.Fail("Duplicate executed."), new CommandID(id.Guid, id.ID));
        service.AddCommand(original);

        Assert.Throws<ArgumentException>(() => service.AddCommand(duplicate));

        service.FindCommand(new CommandID(id.Guid, id.ID)).Should().BeSameAs(original);
        service.GlobalInvoke(id).Should().BeTrue();
        calls.Should().Be(1);

        service.RemoveCommand(original);
        service.FindCommand(id).Should().BeNull();
        service.GlobalInvoke(id).Should().BeFalse();
        service.GlobalInvoke(id, new object()).Should().BeFalse();
        calls.Should().Be(1);
    }

    [Fact]
    public void AddCommand_Null_Throws()
    {
        // Invalid registration fails before changing the command collection.
        using ServiceContainer provider = new();
        using MenuCommandService service = new(provider);

        Assert.Throws<ArgumentNullException>("command", () => service.AddCommand(null!));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RemoveCommand_RemovesOnlyRegisteredInstance(bool keepSibling)
    {
        // Removal disables both invoke overloads while preserving other commands and allowing replacement.
        using ServiceContainer provider = new();
        using MenuCommandService service = new(provider);
        CommandID id = new(Guid.NewGuid(), 1);
        int removedCalls = 0;
        MenuCommand removed = new((_, _) => removedCalls++, id);
        int remainingCalls = 0;
        MenuCommand remaining = new((_, _) => remainingCalls++, new CommandID(id.Guid, 2));
        service.AddCommand(removed);
        if (keepSibling)
        {
            service.AddCommand(remaining);
        }

        service.RemoveCommand(removed);

        service.FindCommand(id).Should().BeNull();
        service.GlobalInvoke(id).Should().BeFalse();
        service.GlobalInvoke(id, new object()).Should().BeFalse();
        removedCalls.Should().Be(0);

        service.RemoveCommand(removed);

        service.FindCommand(id).Should().BeNull();
        service.GlobalInvoke(id).Should().BeFalse();
        service.GlobalInvoke(id, new object()).Should().BeFalse();
        removedCalls.Should().Be(0);
        if (keepSibling)
        {
            service.FindCommand(remaining.CommandID!).Should().BeSameAs(remaining);
            service.GlobalInvoke(remaining.CommandID!).Should().BeTrue();
            remainingCalls.Should().Be(1);
        }

        int replacementCalls = 0;
        MenuCommand replacement = new((_, _) => replacementCalls++, new CommandID(id.Guid, id.ID));
        service.AddCommand(replacement);
        service.FindCommand(id).Should().BeSameAs(replacement);
        service.GlobalInvoke(id).Should().BeTrue();
        replacementCalls.Should().Be(1);
        removedCalls.Should().Be(0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RemoveCommand_UnregisteredCommand_PreservesRegistration(bool sameGroup)
    {
        // An unregistered instance cannot remove an existing command, even with an equal CommandID.
        using ServiceContainer provider = new();
        using MenuCommandService service = new(provider);
        CommandID id = new(Guid.NewGuid(), 1);
        int calls = 0;
        MenuCommand registered = new((_, _) => calls++, id);
        service.AddCommand(registered);
        MenuCommand unregistered = new(null, new CommandID(sameGroup ? id.Guid : Guid.NewGuid(), id.ID));

        service.RemoveCommand(unregistered);

        service.FindCommand(id).Should().BeSameAs(registered);
        service.GlobalInvoke(id).Should().BeTrue();
        calls.Should().Be(1);
    }

    [Fact]
    public void RemoveCommand_Null_Throws()
    {
        // Null removal is rejected with the public parameter name.
        using ServiceContainer provider = new();
        using MenuCommandService service = new(provider);

        Assert.Throws<ArgumentNullException>("command", () => service.RemoveCommand(null!));
    }

    [Fact]
    public void FindCommand_NullId_Throws()
    {
        // A null ID is invalid rather than a missing registration.
        using ServiceContainer provider = new();
        using MenuCommandService service = new(provider);

        Assert.Throws<NullReferenceException>(() => service.FindCommand(null!));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GlobalInvoke_NullId_Throws(bool withArgument)
    {
        // Both overloads preserve lookup's null-ID failure instead of reporting absence.
        using ServiceContainer provider = new();
        using MenuCommandService service = new(provider);

        Assert.Throws<NullReferenceException>(() =>
            withArgument ? service.GlobalInvoke(null!, new object()) : service.GlobalInvoke(null!));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FindCommand_AndGlobalInvoke_MissingCommand_ReturnAbsence(bool sameGroup, bool withArgument)
    {
        // Neither an unknown group nor an unknown numeric ID may invoke a neighboring registration.
        using ServiceContainer provider = new();
        using MenuCommandService service = new(provider);
        CommandID id = new(Guid.NewGuid(), 1);
        int calls = 0;
        service.AddCommand(new MenuCommand((_, _) => calls++, id));
        CommandID missing = sameGroup ? new(id.Guid, 2) : new(Guid.NewGuid(), id.ID);

        service.FindCommand(missing).Should().BeNull();
        bool result = withArgument ? service.GlobalInvoke(missing, new object()) : service.GlobalInvoke(missing);

        result.Should().BeFalse();
        calls.Should().Be(0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GlobalInvoke_EmptyService_ReturnsFalse(bool withArgument)
    {
        // No registration means both overloads report absence rather than successful execution.
        using ServiceContainer provider = new();
        using MenuCommandService service = new(provider);
        CommandID id = new(Guid.NewGuid(), 1);

        service.FindCommand(id).Should().BeNull();
        bool result = withArgument ? service.GlobalInvoke(id, null!) : service.GlobalInvoke(id);

        result.Should().BeFalse();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GlobalInvoke_RegisteredCommand_ExecutesHandlerOnce(bool withArgument)
    {
        // Real MenuCommand handlers execute once with the registered command as sender.
        using ServiceContainer provider = new();
        using MenuCommandService service = new(provider);
        int calls = 0;
        object? sender = null;
        MenuCommand command = new((s, _) =>
        {
            calls++;
            sender = s;
        }, new CommandID(Guid.NewGuid(), 1));
        service.AddCommand(command);
        CommandID equivalentId = new(command.CommandID!.Guid, command.CommandID.ID);

        bool result = withArgument ? service.GlobalInvoke(equivalentId, new object()) : service.GlobalInvoke(equivalentId);

        result.Should().BeTrue();
        calls.Should().Be(1);
        sender.Should().BeSameAs(command);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GlobalInvoke_WithArgument_ForwardsOriginalArgument(bool nullArgument)
    {
        // The argument overload preserves object identity, including an explicit null argument.
        using ServiceContainer provider = new();
        using MenuCommandService service = new(provider);
        RecordingMenuCommand command = new(new CommandID(Guid.NewGuid(), 1));
        object? argument = nullArgument ? null : new object();
        service.AddCommand(command);

        service.GlobalInvoke(command.CommandID!, argument!).Should().BeTrue();

        command.ArgumentCalls.Should().Be(1);
        command.ParameterlessCalls.Should().Be(0);
        command.Argument.Should().BeSameAs(argument);
    }

    [Fact]
    public void GlobalInvoke_WithoutArgument_UsesParameterlessOverload()
    {
        // Parameterless invocation must not be substituted with Invoke(null).
        using ServiceContainer provider = new();
        using MenuCommandService service = new(provider);
        RecordingMenuCommand command = new(new CommandID(Guid.NewGuid(), 1));
        service.AddCommand(command);

        service.GlobalInvoke(command.CommandID!).Should().BeTrue();

        command.ParameterlessCalls.Should().Be(1);
        command.ArgumentCalls.Should().Be(0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GlobalInvoke_HandlerThrows_PropagatesException(bool withArgument)
    {
        // Failed handlers propagate their original exception and remain registered.
        using ServiceContainer provider = new();
        using MenuCommandService service = new(provider);
        InvalidOperationException expected = new("Command failed.");
        int calls = 0;
        MenuCommand command = new((_, _) =>
        {
            calls++;
            throw expected;
        }, new CommandID(Guid.NewGuid(), 1));
        service.AddCommand(command);

        InvalidOperationException actual = Assert.Throws<InvalidOperationException>(() =>
            withArgument ? service.GlobalInvoke(command.CommandID!, new object()) : service.GlobalInvoke(command.CommandID!));

        actual.Should().BeSameAs(expected);
        calls.Should().Be(1);
        service.FindCommand(command.CommandID!).Should().BeSameAs(command);
    }

    /// <summary>
    ///  Records which MenuCommand invocation overload the service selects.
    /// </summary>
    private sealed class RecordingMenuCommand(CommandID id) : MenuCommand(null, id)
    {
        public int ParameterlessCalls { get; private set; }

        public int ArgumentCalls { get; private set; }

        public object? Argument { get; private set; }

        public override void Invoke() => ParameterlessCalls++;

        public override void Invoke(object? arg)
        {
            ArgumentCalls++;
            Argument = arg;
        }
    }
}
