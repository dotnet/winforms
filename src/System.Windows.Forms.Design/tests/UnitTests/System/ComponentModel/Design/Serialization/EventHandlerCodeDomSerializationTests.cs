// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.CodeDom.Compiler;
using System.Collections;
using System.Reflection;
using Microsoft.CSharp;
using Microsoft.VisualBasic;

namespace System.ComponentModel.Design.Serialization.Tests;

public class EventHandlerCodeDomSerializationTests
{
    private const string SourceName = "source1";
    private const string OtherName = "source2";

    // A component whose Click event is bound to a handler in the designer host is written as a
    // "this.source1.Click += new EventHandler(this.handler)" attach statement whose delegate type
    // comes from the event and whose handler lives on the root object.
    [WinFormsFact]
    public void SerializeEvent_BoundHandler_EmitsAttachStatementFromHostBinding()
    {
        using TestDesign design = new();
        EventSourceComponent source = design.CreateSource(SourceName);
        design.Bind(source, nameof(EventSourceComponent.Click), "source1_Click");

        CodeStatementCollection statements = design.Serialize(source);

        Assert.Empty(design.Errors);
        CodeAttachEventStatement attach = Assert.IsType<CodeAttachEventStatement>(Assert.Single(statements));
        AssertAttach(attach, SourceName, nameof(EventSourceComponent.Click), typeof(EventHandler), "source1_Click");
        Assert.Same(typeof(EventHandler), attach.UserData[typeof(Delegate)]);
    }

    // Only events with a handler bound in the host produce statements, and each uses its own
    // delegate type. Unbound events, including the inherited Disposed event, produce nothing.
    [WinFormsFact]
    public void SerializeEvents_MixedBindings_EmitsOnlyBoundEvents()
    {
        using TestDesign design = new();
        EventSourceComponent source = design.CreateSource(SourceName);
        design.Bind(source, nameof(EventSourceComponent.Validating), "OnValidating");
        design.Bind(source, nameof(EventSourceComponent.Click), "OnClick");

        CodeStatementCollection statements = design.Serialize(source);

        Assert.Empty(design.Errors);
        Assert.Equal(2, statements.Count);
        Dictionary<string, CodeAttachEventStatement> byEvent = statements.Cast<CodeAttachEventStatement>().ToDictionary(s => s.Event.EventName);
        AssertAttach(byEvent[nameof(EventSourceComponent.Click)], SourceName, nameof(EventSourceComponent.Click), typeof(EventHandler), "OnClick");
        AssertAttach(byEvent[nameof(EventSourceComponent.Validating)], SourceName, nameof(EventSourceComponent.Validating), typeof(CancelEventHandler), "OnValidating");
    }

    // A component with no handlers bound produces no event statements and reports no errors.
    [WinFormsFact]
    public void SerializeEvents_NoBindings_EmitsNothing()
    {
        using TestDesign design = new();
        EventSourceComponent source = design.CreateSource(SourceName);

        CodeStatementCollection statements = design.Serialize(source);

        Assert.Empty(statements);
        Assert.Empty(design.Errors);
    }

    // Without an event binding service there is no way to know which handlers are bound, so
    // event serialization silently produces nothing instead of failing.
    [WinFormsFact]
    public void SerializeEvents_NoEventBindingService_EmitsNothingWithoutError()
    {
        using TestDesign design = new(addEventBindingService: false);
        EventSourceComponent source = design.CreateSource(SourceName);

        CodeStatementCollection statements = design.Serialize(source);

        Assert.Empty(statements);
        Assert.Empty(design.Errors);
    }

    // When reading the handler name from the binding service fails, the event is skipped and a
    // serializer error naming the event and the underlying cause is reported. A reflection
    // TargetInvocationException is unwrapped so the real cause is shown.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SerializeEvent_HandlerLookupThrows_ReportsSerializerError(bool wrapInTargetInvocation)
    {
        InvalidOperationException cause = new("Handler metadata is unavailable.");
        Exception thrown = wrapInTargetInvocation ? new TargetInvocationException(cause) : cause;
        using TestDesign design = new(addEventBindingService: false);
        design.AddService(typeof(IEventBindingService), new ThrowingEventBindingService(thrown));
        EventSourceComponent source = design.CreateSource(SourceName);

        CodeStatementCollection statements = design.Serialize(source, nameof(EventSourceComponent.Click));

        Assert.Empty(statements);
        CodeDomSerializerException error = Assert.IsType<CodeDomSerializerException>(Assert.Single(design.Errors));
        Assert.Contains(nameof(EventSourceComponent.Click), error.Message);
        Assert.Contains(cause.Message, error.Message);
        Assert.DoesNotContain(nameof(TargetInvocationException), error.Message);
    }

    // The event member serializer validates its arguments and requires an event descriptor.
    [WinFormsFact]
    public void EventMemberSerializer_Serialize_InvalidArguments_Throws()
    {
        using TestDesign design = new();
        EventSourceComponent source = design.CreateSource(SourceName);
        EventDescriptor clickEvent = TypeDescriptor.GetEvents(source)[nameof(EventSourceComponent.Click)]!;
        PropertyDescriptor property = TypeDescriptor.GetProperties(source)[nameof(Component.Site)]!;
        EventMemberCodeDomSerializer serializer = EventMemberCodeDomSerializer.Default;
        IDesignerSerializationManager manager = design.Manager;

        Assert.Throws<ArgumentNullException>("manager", () => serializer.Serialize(null!, source, clickEvent, []));
        Assert.Throws<ArgumentNullException>("value", () => serializer.Serialize(manager, null!, clickEvent, []));
        Assert.Throws<ArgumentNullException>("descriptor", () => serializer.Serialize(manager, source, property, []));
        Assert.Throws<ArgumentNullException>("statements", () => serializer.Serialize(manager, source, clickEvent, null!));
        Assert.True(serializer.ShouldSerialize(manager, source, clickEvent));
    }

    // Generated designer code for a bound handler uses each language's event-attach syntax.
    [WinFormsFact]
    public void SerializeEvent_BoundHandler_GeneratesCSharpAndVisualBasicAttachCode()
    {
        using TestDesign design = new();
        EventSourceComponent source = design.CreateSource(SourceName);
        design.Bind(source, nameof(EventSourceComponent.Validating), "source1_Validating");

        CodeStatement attach = Assert.IsType<CodeAttachEventStatement>(Assert.Single(design.Serialize(source)));

        Assert.Equal(
            "this.source1.Validating += new System.ComponentModel.CancelEventHandler(this.source1_Validating);",
            GenerateCode(new CSharpCodeProvider(), attach));
        Assert.Equal(
            "AddHandler Me.source1.Validating, AddressOf Me.source1_Validating",
            GenerateCode(new VBCodeProvider(), attach));
    }

    // A delegate-create attach statement whose handler lives on the root restores the handler name
    // through the host's event binding service. This is a design-time binding only: no delegate is
    // subscribed to the component's runtime event.
    [WinFormsFact]
    public void DeserializeAttach_DelegateCreateOnRoot_RestoresBindingWithoutSubscribing()
    {
        using TestDesign design = new();
        EventSourceComponent source = design.CreateSource(SourceName);

        design.Deserialize(new CodeAttachEventStatement(
            EventRef(SourceName, nameof(EventSourceComponent.Click)),
            new CodeDelegateCreateExpression(new CodeTypeReference(typeof(EventHandler)), new CodeThisReferenceExpression(), "source1_Click")));

        Assert.Empty(design.Errors);
        Assert.Equal("source1_Click", design.GetBinding(source, nameof(EventSourceComponent.Click)));
        Assert.Equal(["Use:source1_Click"], design.Bindings.Calls);
        Assert.False(source.HasClickHandlers);
    }

    // Older designer code attaches handlers as "new EventHandler(this.handler)" object creations and
    // Visual Basic style code calls the add accessor directly. Both forms restore the same binding.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeserializeAttach_AlternativeListenerForms_RestoreBinding(bool useAddAccessor)
    {
        using TestDesign design = new();
        EventSourceComponent source = design.CreateSource(SourceName);
        CodeStatement statement = useAddAccessor
            ? new CodeExpressionStatement(new CodeMethodInvokeExpression(
                FieldRef(SourceName),
                "add_Click",
                new CodeDelegateCreateExpression(new CodeTypeReference(typeof(EventHandler)), new CodeThisReferenceExpression(), "source1_Click")))
            : new CodeAttachEventStatement(
                EventRef(SourceName, nameof(EventSourceComponent.Click)),
                new CodeObjectCreateExpression(
                    typeof(EventHandler),
                    new CodeMethodReferenceExpression(new CodeThisReferenceExpression(), "source1_Click")));

        design.Deserialize(statement);

        Assert.Empty(design.Errors);
        Assert.Equal("source1_Click", design.GetBinding(source, nameof(EventSourceComponent.Click)));
        Assert.False(source.HasClickHandlers);
    }

    // Only method references to handlers on the root object can be bound in the designer. A
    // delegate-create or object-create listener targeting another component is ignored, as is an
    // object-create listener rooted on the root object whose argument is not a method reference.
    [WinFormsTheory]
    [InlineData("DelegateCreateOnOtherComponent")]
    [InlineData("ObjectCreateOnOtherComponent")]
    [InlineData("ObjectCreateWithoutMethodReference")]
    public void DeserializeAttach_ListenerNotBindableOnRoot_DoesNotBind(string listenerShape)
    {
        using TestDesign design = new();
        EventSourceComponent source = design.CreateSource(SourceName);
        design.CreateSource(OtherName);
        CodeExpression listener = listenerShape switch
        {
            "DelegateCreateOnOtherComponent" => new CodeDelegateCreateExpression(new CodeTypeReference(typeof(EventHandler)), FieldRef(OtherName), "Handler"),
            "ObjectCreateOnOtherComponent" => new CodeObjectCreateExpression(typeof(EventHandler), new CodeMethodReferenceExpression(FieldRef(OtherName), "Handler")),
            _ => new CodeObjectCreateExpression(typeof(EventHandler), FieldRef(nameof(TestRootComponent.source1_Click))),
        };

        design.Deserialize(new CodeAttachEventStatement(EventRef(SourceName, nameof(EventSourceComponent.Click)), listener));

        Assert.Empty(design.Errors);
        Assert.Null(design.GetBinding(source, nameof(EventSourceComponent.Click)));
        Assert.Empty(design.Bindings.Calls);
    }

    // Attaching or removing a handler for an event the component does not have reports a
    // "no such event" serializer error naming the type and event.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeserializeEventStatement_UnknownEvent_ReportsError(bool remove)
    {
        using TestDesign design = new();
        design.CreateSource(SourceName);
        CodeEventReferenceExpression eventRef = EventRef(SourceName, "Missing");
        CodeDelegateCreateExpression listener = new(new CodeTypeReference(typeof(EventHandler)), new CodeThisReferenceExpression(), "source1_Missing");

        design.Deserialize(remove ? new CodeRemoveEventStatement(eventRef, listener) : new CodeAttachEventStatement(eventRef, listener));

        CodeDomSerializerException error = Assert.IsType<CodeDomSerializerException>(Assert.Single(design.Errors));
        Assert.Contains(typeof(EventSourceComponent).FullName!, error.Message);
        Assert.Contains("Missing", error.Message);
        Assert.Empty(design.Bindings.Calls);
    }

    // Without an event binding service the attach statement cannot be recorded; it is ignored
    // without error and without subscribing a runtime delegate.
    [WinFormsFact]
    public void DeserializeAttach_NoEventBindingService_IgnoresStatement()
    {
        using TestDesign design = new(addEventBindingService: false);
        EventSourceComponent source = design.CreateSource(SourceName);

        design.Deserialize(new CodeAttachEventStatement(
            EventRef(SourceName, nameof(EventSourceComponent.Click)),
            new CodeDelegateCreateExpression(new CodeTypeReference(typeof(EventHandler)), new CodeThisReferenceExpression(), "source1_Click")));

        Assert.Empty(design.Errors);
        Assert.False(source.HasClickHandlers);
    }

    // A remove statement for a handler on the root clears the binding through the host and frees
    // the previously used handler method. Like attaching, this is design-time only: a runtime
    // subscription of the same handler is left in place.
    [WinFormsFact]
    public void DeserializeRemove_HandlerOnRoot_ClearsBinding()
    {
        using TestDesign design = new();
        EventSourceComponent source = design.CreateSource(SourceName);
        design.Bind(source, nameof(EventSourceComponent.Click), "source1_Click");
        source.Click += ((TestRootComponent)design.Root).source1_Click;
        design.Bindings.Calls.Clear();

        design.Deserialize(new CodeRemoveEventStatement(
            EventRef(SourceName, nameof(EventSourceComponent.Click)),
            new CodeDelegateCreateExpression(new CodeTypeReference(typeof(EventHandler)), new CodeThisReferenceExpression(), "source1_Click")));

        Assert.Empty(design.Errors);
        Assert.Null(design.GetBinding(source, nameof(EventSourceComponent.Click)));
        Assert.Equal(["Free:source1_Click"], design.Bindings.Calls);
        Assert.True(source.HasClickHandlers);
    }

    // A remove statement that cannot be applied leaves both the existing designer binding and any
    // runtime subscription of the same handler untouched: a handler that is not on the root, an
    // object-create listener (only delegate-create listeners are recognized for removal), or a
    // host without an event binding service.
    [WinFormsTheory]
    [InlineData("HandlerNotOnRoot")]
    [InlineData("ObjectCreateListener")]
    [InlineData("NoEventBindingService")]
    public void DeserializeRemove_NotApplicable_KeepsBinding(string removeShape)
    {
        using TestDesign design = new(addEventBindingService: removeShape != "NoEventBindingService");
        EventSourceComponent source = design.CreateSource(SourceName);
        EventSourceComponent other = design.CreateSource(OtherName);
        design.Bind(source, nameof(EventSourceComponent.Click), "source1_Click");
        source.Click += removeShape == "HandlerNotOnRoot"
            ? other.source1_Click
            : ((TestRootComponent)design.Root).source1_Click;
        design.Bindings.Calls.Clear();
        CodeExpression listener = removeShape switch
        {
            "HandlerNotOnRoot" => new CodeDelegateCreateExpression(new CodeTypeReference(typeof(EventHandler)), FieldRef(OtherName), "source1_Click"),
            "ObjectCreateListener" => new CodeObjectCreateExpression(
                typeof(EventHandler),
                new CodeMethodReferenceExpression(new CodeThisReferenceExpression(), "source1_Click")),
            _ => new CodeDelegateCreateExpression(new CodeTypeReference(typeof(EventHandler)), new CodeThisReferenceExpression(), "source1_Click"),
        };

        design.Deserialize(new CodeRemoveEventStatement(EventRef(SourceName, nameof(EventSourceComponent.Click)), listener));

        Assert.Empty(design.Errors);
        Assert.Equal("source1_Click", design.GetBinding(source, nameof(EventSourceComponent.Click)));
        Assert.Empty(design.Bindings.Calls);
        Assert.True(source.HasClickHandlers);
    }

    // When the host cannot record the handler, the failure is reported as a deserialization error
    // carrying the binding service's diagnostic and no binding is stored on the targeted component:
    // a read-only event, a target that is not sited in the host, and a handler name the binding
    // service rejects.
    [WinFormsTheory]
    [InlineData(nameof(EventSourceComponent.Locked), false, false)]
    [InlineData(nameof(EventSourceComponent.Click), true, false)]
    [InlineData(nameof(EventSourceComponent.Click), false, true)]
    public void DeserializeAttach_HostCannotRecordHandler_ReportsError(string eventName, bool unsitedTarget, bool rejectName)
    {
        using TestDesign design = new();
        EventSourceComponent source = design.CreateSource(SourceName);
        EventSourceComponent target = unsitedTarget ? source.Detached : source;
        design.Bindings.RejectMethodNames = rejectName;
        CodeExpression targetExpression = unsitedTarget
            ? new CodePropertyReferenceExpression(FieldRef(SourceName), nameof(EventSourceComponent.Detached))
            : FieldRef(SourceName);

        design.Deserialize(new CodeAttachEventStatement(
            new CodeEventReferenceExpression(targetExpression, eventName),
            new CodeDelegateCreateExpression(new CodeTypeReference(typeof(EventHandler)), new CodeThisReferenceExpression(), nameof(TestRootComponent.source1_Click))));

        Exception error = Assert.Single(design.Errors.Cast<Exception>());
        if (rejectName)
        {
            ArgumentException rejected = Assert.IsType<ArgumentException>(error);
            Assert.Equal("methodName", rejected.ParamName);
            Assert.StartsWith(TestEventBindingService.RejectedNameMessage(nameof(TestRootComponent.source1_Click)), rejected.Message);
        }
        else
        {
            Assert.IsType<InvalidOperationException>(error);
            Assert.Equal(unsitedTarget ? SR.EventBindingServiceNoSite : SR.EventBindingServiceEventReadOnly, error.HelpLink);
        }

        Assert.Null(design.GetBinding(target, eventName));
        Assert.Null(design.GetBinding(source, eventName));
        Assert.Empty(design.Bindings.Calls);
        Assert.False(target.HasHandlers(eventName));
    }

    // Event bindings survive a round trip: statements serialized from one design surface restore the
    // same handler names on equivalent components in a fresh surface, without runtime subscriptions.
    [WinFormsFact]
    public void SerializeThenDeserialize_BoundHandlers_RoundTripThroughHost()
    {
        CodeStatementCollection statements;
        using (TestDesign original = new())
        {
            EventSourceComponent source = original.CreateSource(SourceName);
            original.Bind(source, nameof(EventSourceComponent.Click), "source1_Click");
            original.Bind(source, nameof(EventSourceComponent.Validating), "source1_Validating");
            statements = original.Serialize(source);
        }

        using TestDesign restored = new();
        EventSourceComponent restoredSource = restored.CreateSource(SourceName);

        foreach (CodeStatement statement in statements)
        {
            restored.Deserialize(statement);
        }

        Assert.Empty(restored.Errors);
        Assert.Equal("source1_Click", restored.GetBinding(restoredSource, nameof(EventSourceComponent.Click)));
        Assert.Equal("source1_Validating", restored.GetBinding(restoredSource, nameof(EventSourceComponent.Validating)));
        Assert.Null(restored.GetBinding(restoredSource, nameof(EventSourceComponent.Locked)));
        Assert.False(restoredSource.HasClickHandlers);
        Assert.False(restoredSource.HasValidatingHandlers);
    }

    private static void AssertAttach(CodeAttachEventStatement attach, string componentName, string eventName, Type delegateType, string methodName)
    {
        CodeFieldReferenceExpression target = Assert.IsType<CodeFieldReferenceExpression>(attach.Event.TargetObject);
        Assert.Equal(componentName, target.FieldName);
        Assert.IsType<CodeThisReferenceExpression>(target.TargetObject);
        Assert.Equal(eventName, attach.Event.EventName);

        CodeDelegateCreateExpression listener = Assert.IsType<CodeDelegateCreateExpression>(attach.Listener);
        Assert.Equal(delegateType.FullName, listener.DelegateType.BaseType);
        Assert.IsType<CodeThisReferenceExpression>(listener.TargetObject);
        Assert.Equal(methodName, listener.MethodName);
    }

    private static CodeFieldReferenceExpression FieldRef(string name) => new(new CodeThisReferenceExpression(), name);

    private static CodeEventReferenceExpression EventRef(string componentName, string eventName) => new(FieldRef(componentName), eventName);

    private static string GenerateCode(CodeDomProvider provider, CodeStatement statement)
    {
        using (provider)
        {
            using StringWriter writer = new();
            provider.GenerateCodeFromStatement(statement, writer, new CodeGeneratorOptions());
            return writer.ToString().Trim();
        }
    }

    // A design surface rooted in a plain component, with a real host, an event binding service that
    // stores handler names in the host's per-component dictionary, and an open serialization session.
    private sealed class TestDesign : IDisposable
    {
        private readonly DesignSurface _surface = new();
        private readonly IDisposable _session;
        private readonly IDesignerHost _host;
        private readonly EventStatementSerializer _serializer = new();

        public TestDesign(bool addEventBindingService = true)
        {
            _surface.BeginLoad(typeof(TestRootComponent));
            Assert.True(_surface.IsLoaded);
            _host = (IDesignerHost)_surface.GetService(typeof(IDesignerHost))!;
            Bindings = new TestEventBindingService(_surface);

            if (addEventBindingService)
            {
                AddService(typeof(IEventBindingService), Bindings);
            }

            Manager = new DesignerSerializationManager(_surface);
            _session = Manager.CreateSession();
            ((IDesignerSerializationManager)Manager).Context.Push(new RootContext(new CodeThisReferenceExpression(), _host.RootComponent));

            // Root serialization requests a CodeDomSerializer first, which registers the default CodeDOM
            // serialization provider that supplies member serializers for events.
            Assert.NotNull(Manager.GetSerializer(typeof(TestRootComponent), typeof(CodeDomSerializer)));
        }

        public DesignerSerializationManager Manager { get; }

        public TestEventBindingService Bindings { get; }

        public IComponent Root => _host.RootComponent;

        public IList Errors => Manager.Errors;

        public void AddService(Type serviceType, object service)
        {
            IServiceContainer container = (IServiceContainer)_surface.GetService(typeof(IServiceContainer))!;
            container.RemoveService(serviceType);
            container.AddService(serviceType, service);
        }

        public EventSourceComponent CreateSource(string name) => (EventSourceComponent)_host.CreateComponent(typeof(EventSourceComponent), name);

        public void Bind(EventSourceComponent source, string eventName, string methodName)
            => EventProperty(source, eventName).SetValue(source, methodName);

        public string? GetBinding(EventSourceComponent source, string eventName)
            => (string?)EventProperty(source, eventName).GetValue(source);

        public CodeStatementCollection Serialize(EventSourceComponent source, string? eventName = null)
        {
            CodeStatementCollection statements = [];
            _serializer.SerializeEventsOf(Manager, statements, source, FieldRef(source.Site!.Name!), eventName);
            return statements;
        }

        public void Deserialize(CodeStatement statement) => _serializer.DeserializeStatementOf(Manager, statement);

        private PropertyDescriptor EventProperty(EventSourceComponent source, string eventName)
            => ((IEventBindingService)Bindings).GetEventProperty(TypeDescriptor.GetEvents(source)[eventName]!);

        public void Dispose()
        {
            _session.Dispose();
            _surface.Dispose();
        }
    }

    // Exposes the protected event serialization and statement deserialization helpers that component
    // serializers use while generating and interpreting designer code.
    private sealed class EventStatementSerializer : CodeDomSerializer
    {
        public void SerializeEventsOf(IDesignerSerializationManager manager, CodeStatementCollection statements, object value, CodeExpression expression, string? eventName)
        {
            SetExpression(manager, value, expression);
            if (eventName is null)
            {
                SerializeEvents(manager, statements, value, null);
            }
            else
            {
                SerializeEvent(manager, statements, value, TypeDescriptor.GetEvents(value)[eventName]!);
            }
        }

        public void DeserializeStatementOf(IDesignerSerializationManager manager, CodeStatement statement)
            => DeserializeStatement(manager, statement);
    }

    // An event binding service that records which handler methods are used and freed.
    private sealed class TestEventBindingService : EventBindingService
    {
        public TestEventBindingService(IServiceProvider provider) : base(provider)
        {
        }

        public List<string> Calls { get; } = [];

        public bool RejectMethodNames { get; set; }

        protected override string CreateUniqueMethodName(IComponent component, EventDescriptor e) => $"{component.Site!.Name}_{e.Name}";

        protected override ICollection GetCompatibleMethods(EventDescriptor e) => Array.Empty<string>();

        protected override bool ShowCode() => false;

        protected override bool ShowCode(int lineNumber) => false;

        protected override bool ShowCode(IComponent component, EventDescriptor e, string methodName) => false;

        protected override void UseMethod(IComponent component, EventDescriptor e, string methodName) => Calls.Add($"Use:{methodName}");

        protected override void FreeMethod(IComponent component, EventDescriptor e, string methodName) => Calls.Add($"Free:{methodName}");

        protected override void ValidateMethodName(string methodName)
        {
            if (RejectMethodNames)
            {
                throw new ArgumentException(RejectedNameMessage(methodName), nameof(methodName));
            }
        }

        public static string RejectedNameMessage(string methodName) => $"'{methodName}' is not a valid handler name.";
    }

    // An event binding service whose event properties fail when the bound handler name is read.
    private sealed class ThrowingEventBindingService : IEventBindingService
    {
        private readonly Exception _exception;

        public ThrowingEventBindingService(Exception exception) => _exception = exception;

        public PropertyDescriptor GetEventProperty(EventDescriptor e) => new ThrowingEventProperty(e, _exception);

        public string CreateUniqueMethodName(IComponent component, EventDescriptor e) => throw new NotSupportedException();

        public ICollection GetCompatibleMethods(EventDescriptor e) => throw new NotSupportedException();

        public EventDescriptor? GetEvent(PropertyDescriptor property) => throw new NotSupportedException();

        public PropertyDescriptorCollection GetEventProperties(EventDescriptorCollection events) => throw new NotSupportedException();

        public bool ShowCode() => throw new NotSupportedException();

        public bool ShowCode(int lineNumber) => throw new NotSupportedException();

        public bool ShowCode(IComponent component, EventDescriptor e) => throw new NotSupportedException();

        private sealed class ThrowingEventProperty : PropertyDescriptor
        {
            private readonly EventDescriptor _event;
            private readonly Exception _exception;

            public ThrowingEventProperty(EventDescriptor e, Exception exception) : base(e, null)
            {
                _event = e;
                _exception = exception;
            }

            public override Type ComponentType => _event.ComponentType;

            public override bool IsReadOnly => false;

            public override Type PropertyType => _event.EventType;

            public override bool CanResetValue(object component) => false;

            public override object? GetValue(object? component) => throw _exception;

            public override void ResetValue(object component) => throw new NotSupportedException();

            public override void SetValue(object? component, object? value) => throw new NotSupportedException();

            public override bool ShouldSerializeValue(object component) => false;
        }
    }

    // A plain designable root with a minimal root designer that installs no menu commands, so
    // creating the design surface never queries the system clipboard. It declares real handlers
    // compatible with the bound events so tests can prove binding never subscribes them at runtime.
    [Designer(typeof(TestRootDesigner), typeof(IRootDesigner))]
    private sealed class TestRootComponent : Component
    {
#pragma warning disable IDE1006, CA1707 // Designer-generated handler naming.
        public void source1_Click(object? sender, EventArgs e)
        {
        }

        public void source1_Validating(object? sender, CancelEventArgs e)
        {
        }
#pragma warning restore IDE1006, CA1707
    }

    private sealed class TestRootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    private sealed class EventSourceComponent : Component
    {
        private EventSourceComponent? _detached;

        public event EventHandler? Click;

        public event CancelEventHandler? Validating;

        [ReadOnly(true)]
        public event EventHandler? Locked;

        // A component owned by this one that is never sited in the design host.
        [Browsable(false)]
        public EventSourceComponent Detached => _detached ??= new();

        public bool HasClickHandlers => Click is not null;

#pragma warning disable IDE1006, CA1707 // Designer-generated handler naming.
        // A handler with the same name as the root's, so a non-root listener can name a real method.
        public void source1_Click(object? sender, EventArgs e)
        {
        }
#pragma warning restore IDE1006, CA1707
        public bool HasValidatingHandlers => Validating is not null;

        public bool HasHandlers(string eventName) => eventName switch
        {
            nameof(Click) => Click is not null,
            nameof(Validating) => Validating is not null,
            nameof(Locked) => Locked is not null,
            _ => throw new ArgumentOutOfRangeException(nameof(eventName)),
        };

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _detached?.Dispose();
            }

            base.Dispose(disposing);
        }

        public void RaiseAll()
        {
            Click?.Invoke(this, EventArgs.Empty);
            Validating?.Invoke(this, new CancelEventArgs());
            Locked?.Invoke(this, EventArgs.Empty);
        }
    }
}
