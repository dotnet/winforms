// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Design.Tests;

public class EventHandlerServiceTests
{
    [WinFormsFact]
    public void ctor_should_set_FocusWindow()
    {
        // The service accepts an optional focus control without creating its handle.
        EventHandlerService service = new(null);
        Assert.Null(service.FocusWindow);

        using Control focusWindow = new();
        service = new EventHandlerService(focusWindow);
        Assert.Same(focusWindow, service.FocusWindow);
        Assert.False(focusWindow.IsHandleCreated);
    }

    [Fact]
    public void GetHandler_should_throw_if_handlerType_null()
    {
        // An empty stack still rejects a lookup without a requested type.
        EventHandlerService service = new(null);

        Assert.Throws<ArgumentNullException>("handlerType", () => service.GetHandler(null!));
    }

    [Fact]
    public void GetHandler_should_return_null_if_no_handlers()
    {
        EventHandlerService service = new(null);

        Assert.Null(service.GetHandler(typeof(object)));
    }

    [Fact]
    public void GetHandler_should_return_last_inserted_handler_of_type()
    {
        EventHandlerService service = new(null);
        service.PushHandler(new A());

        object second = new A();
        service.PushHandler(second);

        Assert.Same(second, service.GetHandler(typeof(A)));
    }

    [Fact]
    public void GetHandler_should_not_remove_from_handlers()
    {
        // Reading the same handler repeatedly leaves it active and does not notify listeners.
        EventHandlerService service = new(null);
        B handler = new();
        service.PushHandler(handler);
        int changes = 0;
        service.EventHandlerChanged += (_, _) => changes++;

        Assert.Same(handler, service.GetHandler(typeof(IInteractionHandler)));
        Assert.Same(handler, service.GetHandler(typeof(IInteractionHandler)));
        Assert.Same(handler, service.GetHandler(typeof(A)));
        Assert.Equal(0, changes);
    }

    [Theory]
    [InlineData(typeof(A))]
    [InlineData(typeof(IInteractionHandler))]
    public void GetHandler_should_return_derived_handler_if_found(Type handlerType)
    {
        // A newer incompatible handler must not hide the latest base-class or interface match.
        EventHandlerService service = new(null);
        service.PushHandler(new A());
        B latestMatch = new();
        service.PushHandler(latestMatch);
        service.PushHandler(new object());

        Assert.Same(latestMatch, service.GetHandler(handlerType));
    }

    [Fact]
    public void GetHandler_should_return_null_if_handler_type_not_found()
    {
        // An unmatched lookup does not interfere with a later compatible lookup.
        EventHandlerService service = new(null);
        A handler = new();
        service.PushHandler(handler);

        Assert.Null(service.GetHandler(typeof(B)));
        Assert.Same(handler, service.GetHandler(typeof(A)));
    }

    [Fact]
    public void PopHandler_should_throw_if_handler_null()
    {
        // A pop requires a handler even when the stack has no entries.
        EventHandlerService service = new(null);

        Assert.Throws<ArgumentNullException>("handler", () => service.PopHandler(null!));
    }

    [Fact]
    public void PopHandler_should_not_throw_if_stack_empty()
    {
        // Popping an empty stack is a silent no-op.
        EventHandlerService service = new(null);
        int changes = 0;
        service.EventHandlerChanged += (_, _) => changes++;

        service.PopHandler(new A());

        Assert.Null(service.GetHandler(typeof(A)));
        Assert.Equal(0, changes);
    }

    [Fact]
    public void PopHandler_should_not_pop_if_handler_not_found_on_stack()
    {
        // Popping a different instance of the same type leaves all registrations intact.
        EventHandlerService service = new(null);
        A older = new();
        object latest = new();
        service.PushHandler(older);
        service.PushHandler(latest);
        int changes = 0;
        service.EventHandlerChanged += (_, _) => changes++;

        service.PopHandler(new A());

        Assert.Same(older, service.GetHandler(typeof(A)));
        Assert.Same(latest, service.GetHandler(typeof(object)));
        Assert.Equal(0, changes);
    }

    [Fact]
    public void PopHandler_should_pop_if_handler_found_on_stack()
    {
        EventHandlerService service = new(null);
        A a = new();
        service.PushHandler(a);
        service.PopHandler(a);
        Assert.Null(service.GetHandler(typeof(A)));
    }

    [Fact]
    public void PopHandler_should_raise_changedEvent_if_handler_found_on_stack()
    {
        // Popping the active handler restores the previous one before notifying listeners.
        EventHandlerService service = new(null);
        A previous = new();
        B active = new();
        service.PushHandler(previous);
        service.PushHandler(active);
        Assert.Same(active, service.GetHandler(typeof(A)));

        int changes = 0;
        service.EventHandlerChanged += (sender, e) =>
        {
            changes++;
            Assert.Same(service, sender);
            Assert.Same(EventArgs.Empty, e);
            Assert.Same(previous, service.GetHandler(typeof(A)));
        };

        service.PopHandler(active);

        Assert.Equal(1, changes);
        Assert.Null(service.GetHandler(typeof(B)));
        Assert.Same(previous, service.GetHandler(typeof(A)));
    }

    [Fact]
    public void PopHandler_should_remove_non_top_handler_without_disturbing_others()
    {
        // Removing a buried match invalidates its cached lookup but leaves both neighbors in order.
        EventHandlerService service = new(null);
        A previous = new();
        B removed = new();
        object latest = new();
        service.PushHandler(previous);
        service.PushHandler(removed);
        service.PushHandler(latest);
        Assert.Same(removed, service.GetHandler(typeof(A)));
        int changes = 0;
        service.EventHandlerChanged += (_, _) => changes++;

        service.PopHandler(removed);

        Assert.Equal(1, changes);
        Assert.Same(previous, service.GetHandler(typeof(A)));
        Assert.Same(latest, service.GetHandler(typeof(object)));
        Assert.Null(service.GetHandler(typeof(B)));
    }

    [Fact]
    public void PopHandler_should_remove_only_the_latest_registration_of_same_instance()
    {
        // When the same handler was pushed twice, each pop removes only its newest registration.
        EventHandlerService service = new(null);
        B repeated = new();
        A intervening = new();
        service.PushHandler(repeated);
        service.PushHandler(intervening);
        service.PushHandler(repeated);
        Assert.Same(repeated, service.GetHandler(typeof(A)));

        service.PopHandler(repeated);

        Assert.Same(intervening, service.GetHandler(typeof(A)));
        Assert.Same(repeated, service.GetHandler(typeof(B)));

        service.PopHandler(repeated);

        Assert.Null(service.GetHandler(typeof(B)));
        Assert.Same(intervening, service.GetHandler(typeof(A)));
    }

    [Fact]
    public void PushHandler_should_throw_if_handler_null()
    {
        // A push rejects a null handler instead of adding an unusable registration.
        EventHandlerService service = new(null);

        Assert.Throws<ArgumentNullException>("handler", () => service.PushHandler(null!));
    }

    [Fact]
    public void PushHandler_should_set_handlerHead_to_new_handler()
    {
        EventHandlerService service = new(null);

        A a1 = new();
        service.PushHandler(a1);
        A a2 = new();
        service.PushHandler(a2);

        Assert.Same(a2, service.GetHandler(typeof(A)));
    }

    [Fact]
    public void PushHandler_should_raise_changedEvent_for_new_handler()
    {
        // A listener sees the newly pushed handler instead of a cached match, and can unsubscribe.
        EventHandlerService service = new(null);
        A previous = new();
        B active = new();
        service.PushHandler(previous);
        Assert.Same(previous, service.GetHandler(typeof(A)));
        int changes = 0;
        service.EventHandlerChanged += OnChanged;

        service.PushHandler(active);
        Assert.Equal(1, changes);

        service.EventHandlerChanged -= OnChanged;
        service.PushHandler(new A());
        Assert.Equal(1, changes);

        void OnChanged(object? sender, EventArgs e)
        {
            changes++;
            Assert.Same(service, sender);
            Assert.Same(EventArgs.Empty, e);
            Assert.Same(active, service.GetHandler(typeof(A)));
        }
    }

    /// <summary>
    ///  A common type used to look up handlers by interface.
    /// </summary>
    private interface IInteractionHandler { }

    /// <summary>
    ///  The base type for compatible test handlers.
    /// </summary>
    private class A : IInteractionHandler { }

    /// <summary>
    ///  A derived handler that can also be found by its base type.
    /// </summary>
    private class B : A { }
}
