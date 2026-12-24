// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.Reflection;

namespace System.ComponentModel.Design.Tests;

public class EventBindingServiceShowCodeTests
{
    private const string ButtonName = "button1";

    // Asking the designer to show user code without a target goes straight to the host's
    // whole-document overload once, and the host's answer is returned unchanged.
    [WinFormsTheory]
    [BoolData]
    public void ShowCode_NoArguments_InvokesHostDocumentOverloadAndReturnsItsResult(bool hostResult)
    {
        using TestDesign design = new();
        design.Host.Result = hostResult;

        bool result = design.Service.ShowCode();

        result.Should().Be(hostResult);
        design.Host.Calls.Should().Equal("ShowCode()");
    }

    // A requested line number, including zero, negative and extreme values, is passed to the
    // host untouched: the base class does no validation and returns whatever the host decides.
    [WinFormsTheory]
    [InlineData(1, true)]
    [InlineData(42, false)]
    [InlineData(0, true)]
    [InlineData(-1, false)]
    [InlineData(int.MaxValue, true)]
    [InlineData(int.MinValue, false)]
    public void ShowCode_LineNumber_InvokesHostLineOverloadWithSameLine(int lineNumber, bool hostResult)
    {
        using TestDesign design = new();
        design.Host.Result = hostResult;

        bool result = design.Service.ShowCode(lineNumber);

        result.Should().Be(hostResult);
        design.Host.Calls.Should().Equal($"ShowCode({lineNumber})");
    }

    // The document and line overloads run synchronously, so a host failure while navigating reaches
    // the caller directly instead of being reported as an unsuccessful navigation.
    [WinFormsFact]
    public void ShowCode_DocumentOrLine_HostThrows_PropagatesException()
    {
        using TestDesign design = new();
        InvalidOperationException failure = new("editor unavailable");
        design.Host.Exception = failure;

        Action document = () => design.Service.ShowCode();
        Action line = () => design.Service.ShowCode(7);

        document.Should().Throw<InvalidOperationException>().Which.Should().BeSameAs(failure);
        line.Should().Throw<InvalidOperationException>().Which.Should().BeSameAs(failure);
        design.Host.Calls.Should().Equal("ShowCode()", "ShowCode(7)");
    }

    // Showing the handler for a bound event reports success immediately but defers navigation
    // until the application is idle, then calls the host once with the component, event and
    // bound method name. Later idle notifications do not navigate again.
    [WinFormsTheory]
    [BoolData]
    public void ShowCode_BoundEvent_DefersHostEventOverloadUntilIdle(bool hostResult)
    {
        using TestDesign design = new();
        design.Host.Result = hostResult;
        EventSource button = design.CreateComponent(ButtonName);
        EventDescriptor click = Event(button, nameof(EventSource.Click));
        design.Bind(button, click, "button1_Click");

        bool result = design.Service.ShowCode(button, click);

        result.Should().BeTrue();
        design.Host.Calls.Should().BeEmpty();
        design.PendingRequest.Should().Equal(button, click, "button1_Click");

        Application.RaiseIdle(EventArgs.Empty);

        design.Host.Calls.Should().Equal("ShowCode(button1, Click, button1_Click)");
        design.Host.LastComponent.Should().BeSameAs(button);
        design.Host.LastEvent.Should().BeSameAs(click);
        design.PendingRequest.Should().Equal(new object?[] { null, null, null });

        Application.RaiseIdle(EventArgs.Empty);

        design.Host.Calls.Should().ContainSingle();
    }

    // The handler name is captured when navigation is requested, so rebinding the event before
    // the application goes idle still navigates to the handler that was bound at request time.
    [WinFormsFact]
    public void ShowCode_BindingChangedBeforeIdle_NavigatesToMethodBoundAtRequest()
    {
        using TestDesign design = new();
        EventSource button = design.CreateComponent(ButtonName);
        EventDescriptor click = Event(button, nameof(EventSource.Click));
        design.Bind(button, click, "OriginalHandler");

        design.Service.ShowCode(button, click).Should().BeTrue();
        design.Bind(button, click, "ReplacementHandler");
        Application.RaiseIdle(EventArgs.Empty);

        design.Host.Calls.Should().Equal("ShowCode(button1, Click, OriginalHandler)");
    }

    // An event with no handler bound has no user code to show, so the request fails at once and
    // nothing is queued for the host, even after the application goes idle.
    [WinFormsFact]
    public void ShowCode_UnboundEvent_ReturnsFalseWithoutCallingHost()
    {
        using TestDesign design = new();
        EventSource button = design.CreateComponent(ButtonName);
        EventDescriptor click = Event(button, nameof(EventSource.Click));
        design.Bind(button, Event(button, nameof(EventSource.Validating)), "button1_Validating");

        bool result = design.Service.ShowCode(button, click);
        Application.RaiseIdle(EventArgs.Empty);

        result.Should().BeFalse();
        design.Host.Calls.Should().BeEmpty();
    }

    // A rejected request for an unbound event while another navigation is waiting for idle leaves
    // the waiting navigation untouched, so the host still receives only the original request.
    [WinFormsFact]
    public void ShowCode_UnboundEventWhileNavigationPending_KeepsPendingNavigation()
    {
        using TestDesign design = new();
        EventSource button = design.CreateComponent(ButtonName);
        EventDescriptor click = Event(button, nameof(EventSource.Click));
        EventDescriptor validating = Event(button, nameof(EventSource.Validating));
        design.Bind(button, validating, "button1_Validating");

        design.Service.ShowCode(button, validating).Should().BeTrue();
        design.Service.ShowCode(button, click).Should().BeFalse();

        design.PendingRequest.Should().Equal(button, validating, "button1_Validating");
        Application.RaiseIdle(EventArgs.Empty);
        design.Host.Calls.Should().Equal("ShowCode(button1, Validating, button1_Validating)");
    }

    // A component that is not sited in the designer cannot have bound handlers, so asking to show
    // one of its events fails without reaching the host.
    [WinFormsFact]
    public void ShowCode_UnsitedComponent_ReturnsFalseWithoutCallingHost()
    {
        using TestDesign design = new();
        using EventSource unsited = new();

        bool result = design.Service.ShowCode(unsited, Event(unsited, nameof(EventSource.Click)));
        Application.RaiseIdle(EventArgs.Empty);

        result.Should().BeFalse();
        design.Host.Calls.Should().BeEmpty();
    }

    // A missing component or event is rejected with the parameter name before any lookup, and the
    // host is never asked to navigate.
    [WinFormsFact]
    public void ShowCode_NullComponentOrEvent_ThrowsArgumentNullException()
    {
        using TestDesign design = new();
        EventSource button = design.CreateComponent(ButtonName);
        EventDescriptor click = Event(button, nameof(EventSource.Click));
        design.Bind(button, click, "button1_Click");

        Action nullComponent = () => design.Service.ShowCode(null!, click);
        Action nullEvent = () => design.Service.ShowCode(button, null!);

        nullComponent.Should().Throw<ArgumentNullException>().WithParameterName("component");
        nullEvent.Should().Throw<ArgumentNullException>().WithParameterName("e");
        Application.RaiseIdle(EventArgs.Empty);
        design.Host.Calls.Should().BeEmpty();
    }

    // If the host fails while navigating at idle time, the failure surfaces from the idle
    // notification, the pending request is cleared, and a later request for a different event
    // navigates with its own arguments only.
    [WinFormsFact]
    public void ShowCode_HostThrowsAtIdle_ClearsPendingRequest()
    {
        using TestDesign design = new();
        EventSource button = design.CreateComponent(ButtonName);
        EventDescriptor click = Event(button, nameof(EventSource.Click));
        EventDescriptor validating = Event(button, nameof(EventSource.Validating));
        design.Bind(button, click, "button1_Click");
        design.Bind(button, validating, "button1_Validating");
        InvalidOperationException failure = new("editor unavailable");
        design.Host.Exception = failure;

        design.Service.ShowCode(button, click).Should().BeTrue();
        Action idle = () => Application.RaiseIdle(EventArgs.Empty);

        idle.Should().Throw<InvalidOperationException>().Which.Should().BeSameAs(failure);
        design.Host.Calls.Should().Equal("ShowCode(button1, Click, button1_Click)");
        design.PendingRequest.Should().Equal(new object?[] { null, null, null });

        design.Host.Exception = null;
        Application.RaiseIdle(EventArgs.Empty);
        design.Host.Calls.Should().ContainSingle();

        design.Service.ShowCode(button, validating).Should().BeTrue();
        Application.RaiseIdle(EventArgs.Empty);

        design.Host.Calls.Should().Equal(
            "ShowCode(button1, Click, button1_Click)",
            "ShowCode(button1, Validating, button1_Validating)");
        design.Host.LastEvent.Should().BeSameAs(validating);
    }

    private static EventDescriptor Event(object component, string name) => TypeDescriptor.GetEvents(component)[name]!;

    // A design surface rooted in a plain component with a minimal root designer (so the system
    // clipboard is never queried), whose services include a code-navigation host built on
    // EventBindingService. Tests resolve the service through the designer host like a designer would.
    private sealed class TestDesign : IDisposable
    {
        private static readonly MethodInfo s_showCodeIdle = typeof(EventBindingService).GetMethod("ShowCodeIdle", BindingFlags.Instance | BindingFlags.NonPublic)!;
        private static readonly FieldInfo s_pendingComponent = PendingField("_showCodeComponent");
        private static readonly FieldInfo s_pendingEvent = PendingField("_showCodeEventDescriptor");
        private static readonly FieldInfo s_pendingMethodName = PendingField("_showCodeMethodName");

        private readonly DesignSurface _surface = new();
        private readonly IDesignerHost _designerHost;

        public TestDesign()
        {
            _surface.BeginLoad(typeof(TestRootComponent));
            _surface.IsLoaded.Should().BeTrue();
            _designerHost = (IDesignerHost)_surface.GetService(typeof(IDesignerHost))!;
            Host = new NavigatingEventBindingService(_surface);
            IServiceContainer container = (IServiceContainer)_surface.GetService(typeof(IServiceContainer))!;
            container.AddService(typeof(IEventBindingService), Host);
            Service = (IEventBindingService)_designerHost.GetService(typeof(IEventBindingService))!;
            Service.Should().BeSameAs(Host);
        }

        public NavigatingEventBindingService Host { get; }

        public IEventBindingService Service { get; }

        public EventSource CreateComponent(string name) => (EventSource)_designerHost.CreateComponent(typeof(EventSource), name);

        public void Bind(IComponent component, EventDescriptor e, string methodName)
            => Service.GetEventProperty(e).SetValue(component, methodName);

        // The component, event and method name the service holds for a navigation waiting for idle.
        public object?[] PendingRequest =>
        [
            s_pendingComponent.GetValue(Host),
            s_pendingEvent.GetValue(Host),
            s_pendingMethodName.GetValue(Host)
        ];

        public void Dispose()
        {
            // Drop any navigation still queued by a failed test so it cannot run during later tests
            // that share this UI thread. Removing a handler that is not subscribed does nothing.
            Application.Idle -= (EventHandler)Delegate.CreateDelegate(typeof(EventHandler), Host, s_showCodeIdle);
            _surface.Dispose();
        }

        private static FieldInfo PendingField(string name) => typeof(EventBindingService).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!;
    }

    // A minimal code-navigation host: it records each protected ShowCode overload it receives and
    // answers with a configurable result or failure.
    private sealed class NavigatingEventBindingService : EventBindingService
    {
        public NavigatingEventBindingService(IServiceProvider provider) : base(provider)
        {
        }

        public List<string> Calls { get; } = [];

        public bool Result { get; set; } = true;

        public Exception? Exception { get; set; }

        public IComponent? LastComponent { get; private set; }

        public EventDescriptor? LastEvent { get; private set; }

        protected override string CreateUniqueMethodName(IComponent component, EventDescriptor e) => $"{component.Site!.Name}_{e.Name}";

        protected override ICollection GetCompatibleMethods(EventDescriptor e) => Array.Empty<string>();

        protected override bool ShowCode() => Record("ShowCode()");

        protected override bool ShowCode(int lineNumber) => Record($"ShowCode({lineNumber})");

        protected override bool ShowCode(IComponent component, EventDescriptor e, string methodName)
        {
            LastComponent = component;
            LastEvent = e;
            return Record($"ShowCode({component.Site!.Name}, {e.Name}, {methodName})");
        }

        private bool Record(string call)
        {
            Calls.Add(call);
            return Exception is null ? Result : throw Exception;
        }
    }

    [Designer(typeof(TestRootDesigner), typeof(IRootDesigner))]
    private sealed class TestRootComponent : Component
    {
    }

    private sealed class TestRootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    private sealed class EventSource : Component
    {
        public event EventHandler? Click { add { } remove { } }

        public event CancelEventHandler? Validating { add { } remove { } }
    }
}
