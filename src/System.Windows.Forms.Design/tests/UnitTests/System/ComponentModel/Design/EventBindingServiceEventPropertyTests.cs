// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;

namespace System.ComponentModel.Design.Tests;

public class EventBindingServiceEventPropertyTests
{
    private const string SourceName = "source1";

    // The binding service needs a service provider to find designer services.
    [Fact]
    public void Ctor_NullProvider_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("provider", () => new RecordingEventBindingService(null!));
    }

    // Converting a null event, or a null event collection, to properties is rejected.
    [Fact]
    public void GetEventProperty_GetEventProperties_NullArgument_ThrowsArgumentNullException()
    {
        IEventBindingService service = new RecordingEventBindingService(new ServiceContainer());

        Assert.Throws<ArgumentNullException>("e", () => service.GetEventProperty(null!));
        Assert.Throws<ArgumentNullException>("events", () => service.GetEventProperties(null!));
    }

    // An event becomes a property with the event's name, owning type, delegate type and read-only
    // state, and the service maps that property back to the original event. Ordinary properties and
    // null are not event properties.
    [Theory]
    [InlineData(nameof(EventSourceComponent.Click), typeof(EventHandler), false)]
    [InlineData(nameof(EventSourceComponent.Validating), typeof(CancelEventHandler), false)]
    [InlineData(nameof(EventSourceComponent.Locked), typeof(EventHandler), true)]
    public void GetEventProperty_ReturnsPropertyWrappingEvent(string eventName, Type eventType, bool isReadOnly)
    {
        IEventBindingService service = new RecordingEventBindingService(new ServiceContainer());
        EventDescriptor eventDescriptor = GetEvent(eventName);

        PropertyDescriptor property = service.GetEventProperty(eventDescriptor);

        Assert.Equal(eventName, property.Name);
        Assert.Same(typeof(EventSourceComponent), property.ComponentType);
        Assert.Same(eventType, property.PropertyType);
        Assert.Equal(isReadOnly, property.IsReadOnly);
        Assert.Same(eventDescriptor, service.GetEvent(property));
        Assert.Null(service.GetEvent(TypeDescriptor.GetProperties(typeof(EventSourceComponent))[nameof(Component.Site)]!));
        Assert.Null(service.GetEvent(null!));
    }

    // Converting a set of events yields one event property per event, in order, except events whose
    // handler has a constructed generic type argument, which the designer cannot bind. A generic
    // handler over a non-generic argument type is still converted. An empty set yields no properties.
    [Fact]
    public void GetEventProperties_SkipsEventsWithGenericHandlerArguments()
    {
        IEventBindingService service = new RecordingEventBindingService(new ServiceContainer());
        EventDescriptorCollection events = new(
        [
            GetEvent(nameof(EventSourceComponent.Click)),
            GetEvent(nameof(EventSourceComponent.GenericArgs)),
            GetEvent(nameof(EventSourceComponent.Closing)),
            GetEvent(nameof(EventSourceComponent.Locked)),
        ]);

        PropertyDescriptorCollection properties = service.GetEventProperties(events);

        Assert.Equal(
            [nameof(EventSourceComponent.Click), nameof(EventSourceComponent.Closing), nameof(EventSourceComponent.Locked)],
            properties.Cast<PropertyDescriptor>().Select(p => p.Name));
        Assert.All(properties.Cast<PropertyDescriptor>(), p => Assert.Same(events[p.Name], service.GetEvent(p)));
        Assert.Empty(service.GetEventProperties(EventDescriptorCollection.Empty));
    }

    // The event property's converter treats handler names as strings: empty text means "no
    // handler", missing values display as empty text, and non-string input is not convertible.
    [Fact]
    public void Converter_ConvertsHandlerNamesAsStrings()
    {
        IEventBindingService service = new RecordingEventBindingService(new ServiceContainer());
        TypeConverter converter = service.GetEventProperty(GetEvent(nameof(EventSourceComponent.Click))).Converter;

        Assert.True(converter.CanConvertFrom(typeof(string)));
        Assert.False(converter.CanConvertFrom(typeof(int)));
        Assert.True(converter.CanConvertTo(typeof(string)));
        Assert.Equal("button1_Click", converter.ConvertFrom("button1_Click"));
        Assert.Null(converter.ConvertFrom(string.Empty));
        Assert.Null(converter.ConvertFrom(null!));
        Assert.Throws<NotSupportedException>(() => converter.ConvertFrom(1));
        Assert.Equal("button1_Click", converter.ConvertTo("button1_Click", typeof(string)));
        Assert.Equal(string.Empty, converter.ConvertTo(null, typeof(string)));
        Assert.Throws<NotSupportedException>(() => converter.ConvertTo("button1_Click", typeof(int)));
    }

    // The converter offers the compatible handler methods from the event binding service available in
    // the editing context as a non-exclusive list, so new names can still be typed. Without a service
    // in the context the list is empty.
    [Fact]
    public void Converter_StandardValues_ComeFromContextEventBindingService()
    {
        RecordingEventBindingService service = new(new ServiceContainer()) { CompatibleMethods = ["OnClick", "HandleClick"] };
        EventDescriptor clickEvent = GetEvent(nameof(EventSourceComponent.Click));
        TypeConverter converter = ((IEventBindingService)service).GetEventProperty(clickEvent).Converter;
        ServiceContainer services = new();
        services.AddService<IEventBindingService>(service);
        TestTypeDescriptorContext context = new(services);

        Assert.True(converter.GetStandardValuesSupported(context));
        Assert.False(converter.GetStandardValuesExclusive(context));
        Assert.Equal(["OnClick", "HandleClick"], converter.GetStandardValues(context)!.Cast<string>());
        Assert.Same(clickEvent, Assert.Single(service.CompatibleMethodRequests));

        // The list follows the user's code, so it is requested again rather than cached.
        service.CompatibleMethods = ["Renamed_Click"];
        Assert.Equal(["Renamed_Click"], converter.GetStandardValues(context)!.Cast<string>());
        Assert.Equal(2, service.CompatibleMethodRequests.Count);

        Assert.Empty(converter.GetStandardValues(new TestTypeDescriptorContext(new ServiceContainer()))!);
        Assert.Empty(converter.GetStandardValues(null)!);
    }

    // Assigning a handler name to a sited component validates the name, opens a named designer
    // transaction, sends changing notifications for both the property and the event, uses the new
    // method, stores the name, sends changed notifications (the property one carrying old and new
    // names), raises the property's value-changed event and commits the transaction. Replacing the
    // name uses the new method before freeing the old one.
    [WinFormsFact]
    public void SetValue_NewName_ValidatesNotifiesAndUpdatesMethodHooks()
    {
        using TestDesign design = new();
        EventSourceComponent source = design.CreateSource(SourceName);
        PropertyDescriptor property = design.EventProperty(nameof(EventSourceComponent.Click));
        EventDescriptor clickEvent = ((IEventBindingService)design.Service).GetEvent(property)!;
        property.AddValueChanged(source, (sender, e) => design.Log.Add($"ValueChanged:{property.GetValue(sender)}"));
        string expectedDescription = string.Format(SR.EventBindingServiceSetValue, SourceName, "source1_Click");
        string? expectedBefore = null;
        string? expectedAfter = "source1_Click";
        design.ChangeService.ComponentChanging += (sender, e) =>
        {
            Assert.Same(source, e.Component);
            Assert.True(design.Host.InTransaction);
            Assert.Equal(expectedDescription, design.Host.TransactionDescription);
            Assert.Equal(expectedBefore, property.GetValue(source));
        };

        // Listeners notified of the change already see the new binding.
        design.ChangeService.ComponentChanged += (sender, e) => Assert.Equal(expectedAfter, property.GetValue(source));

        property.SetValue(source, "source1_Click");

        Assert.Equal("source1_Click", property.GetValue(source));
        Assert.Equal(
        [
            "Validate:source1_Click",
            "Changing:property",
            "Changing:event",
            "Use:Click:source1_Click",
            "Changed:event::",
            "Changed:property::source1_Click",
            "ValueChanged:source1_Click",
            "TransactionClosed:True",
        ], design.Log);
        Assert.Same(property, design.ChangingMembers[0]);
        Assert.Same(clickEvent, design.ChangingMembers[1]);
        AssertChanged(design.ChangedArgs[0], source, clickEvent, null, null);
        AssertChanged(design.ChangedArgs[1], source, property, null, "source1_Click");
        Assert.Equal([source], design.Service.HookComponents);
        Assert.False(design.Host.InTransaction);

        design.Log.Clear();
        expectedDescription = string.Format(SR.EventBindingServiceSetValue, SourceName, "OnClick");
        expectedBefore = "source1_Click";
        expectedAfter = "OnClick";
        property.SetValue(source, "OnClick");

        Assert.Equal("OnClick", property.GetValue(source));
        Assert.Equal(
        [
            "Validate:OnClick",
            "Changing:property",
            "Changing:event",
            "Use:Click:OnClick",
            "Free:Click:source1_Click",
            "Changed:event::",
            "Changed:property:source1_Click:OnClick",
            "ValueChanged:OnClick",
            "TransactionClosed:True",
        ], design.Log);
        AssertChanged(design.ChangedArgs[2], source, clickEvent, null, null);
        AssertChanged(design.ChangedArgs[3], source, property, "source1_Click", "OnClick");
        Assert.Equal([source, source, source], design.Service.HookComponents);
    }

    // If the service cannot use the replacement method, the failure reaches the caller and the old
    // handler is kept: it is not freed, no changed notification or value-changed event is raised and
    // the transaction closes without committing.
    [WinFormsFact]
    public void SetValue_UseMethodFails_KeepsExistingHandler()
    {
        using TestDesign design = new();
        EventSourceComponent source = design.CreateSource(SourceName);
        PropertyDescriptor property = design.EventProperty(nameof(EventSourceComponent.Click));
        property.SetValue(source, "source1_Click");
        property.AddValueChanged(source, (sender, e) => design.Log.Add("ValueChanged"));
        design.Log.Clear();
        design.ChangedArgs.Clear();
        design.Service.RejectedUseName = "OnClick";

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => property.SetValue(source, "OnClick"));

        Assert.Equal(RecordingEventBindingService.RejectedMessage, exception.Message);
        Assert.Equal("source1_Click", property.GetValue(source));
        Assert.Equal(
        [
            "Validate:OnClick",
            "Changing:property",
            "Changing:event",
            "Use:Click:OnClick",
            "TransactionClosed:False",
        ], design.Log);
        Assert.Empty(design.ChangedArgs);
        Assert.False(design.Host.InTransaction);
    }

    // Handler names are stored per component and per event: binding one event does not bind another
    // event on the same component or the same event on another component, and each event property
    // instance for the same event reads the shared binding.
    [WinFormsFact]
    public void SetValue_BindingsAreScopedToComponentAndEvent()
    {
        using TestDesign design = new();
        EventSourceComponent source = design.CreateSource(SourceName);
        EventSourceComponent other = design.CreateSource("source2");

        design.EventProperty(nameof(EventSourceComponent.Click)).SetValue(source, "source1_Click");

        Assert.Equal("source1_Click", design.EventProperty(nameof(EventSourceComponent.Click)).GetValue(source));
        Assert.Null(design.EventProperty(nameof(EventSourceComponent.Validating)).GetValue(source));
        Assert.Null(design.EventProperty(nameof(EventSourceComponent.Click)).GetValue(other));
    }

    // Assigning the name that is already bound is a no-op: the name is not revalidated and no
    // transaction, notification or method hook occurs.
    [WinFormsFact]
    public void SetValue_SameName_DoesNothing()
    {
        using TestDesign design = new();
        EventSourceComponent source = design.CreateSource(SourceName);
        PropertyDescriptor property = design.EventProperty(nameof(EventSourceComponent.Click));
        property.SetValue(source, "source1_Click");
        design.Log.Clear();

        property.SetValue(source, new string("source1_Click".AsSpan()));

        Assert.Equal("source1_Click", property.GetValue(source));
        Assert.Empty(design.Log);
    }

    // Clearing a binding with null, an empty name or ResetValue skips validation, frees the old
    // method and reports the removal. Once cleared, the property no longer needs resetting or
    // serializing, and clearing again is a no-op.
    [WinFormsTheory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("reset")]
    public void SetValue_ClearName_FreesMethodWithoutValidation(string? clearWith)
    {
        using TestDesign design = new();
        EventSourceComponent source = design.CreateSource(SourceName);
        PropertyDescriptor property = design.EventProperty(nameof(EventSourceComponent.Click));
        property.SetValue(source, "source1_Click");
        Assert.True(property.CanResetValue(source));
        Assert.True(property.ShouldSerializeValue(source));
        design.Log.Clear();

        Clear();

        Assert.Null(property.GetValue(source));
        Assert.False(property.CanResetValue(source));
        Assert.False(property.ShouldSerializeValue(source));
        Assert.Equal(
        [
            "Changing:property",
            "Changing:event",
            "Free:Click:source1_Click",
            "Changed:event::",
            "Changed:property:source1_Click:",
            "TransactionClosed:True",
        ], design.Log);
        AssertChanged(design.ChangedArgs[^1], source, property, "source1_Click", null);

        design.Log.Clear();
        Clear();
        Assert.Empty(design.Log);

        void Clear()
        {
            if (clearWith == "reset")
            {
                property.ResetValue(source);
            }
            else
            {
                property.SetValue(source, clearWith);
            }
        }
    }

    // A name rejected by the service's validation is reported to the caller before anything changes:
    // no transaction, notification or method hook occurs and the existing binding is kept.
    [WinFormsFact]
    public void SetValue_InvalidName_ThrowsWithoutChanging()
    {
        using TestDesign design = new();
        EventSourceComponent source = design.CreateSource(SourceName);
        PropertyDescriptor property = design.EventProperty(nameof(EventSourceComponent.Click));
        property.SetValue(source, "source1_Click");
        design.Log.Clear();
        design.Service.RejectedName = "1invalid";

        ArgumentException exception = Assert.Throws<ArgumentException>("methodName", () => property.SetValue(source, "1invalid"));

        Assert.StartsWith(RecordingEventBindingService.RejectedMessage, exception.Message);
        Assert.Equal("source1_Click", property.GetValue(source));
        Assert.Equal(["Validate:1invalid"], design.Log);
    }

    // Values that are not strings, such as numbers, arbitrary objects or delegates, are rejected with
    // a diagnostic naming the event, before validation or any change.
    [WinFormsTheory]
    [MemberData(nameof(NonStringValues))]
    public void SetValue_NonStringValue_ThrowsArgumentException(object value)
    {
        using TestDesign design = new();
        EventSourceComponent source = design.CreateSource(SourceName);
        PropertyDescriptor property = design.EventProperty(nameof(EventSourceComponent.Click));

        ArgumentException exception = Assert.Throws<ArgumentException>(() => property.SetValue(source, value));

        Assert.Equal(string.Format(SR.EventBindingServiceBadArgType, nameof(EventSourceComponent.Click), nameof(String)), exception.Message);
        Assert.Equal(SR.EventBindingServiceBadArgType, exception.HelpLink);
        Assert.Null(property.GetValue(source));
        Assert.Empty(design.Log);
    }

    public static TheoryData<object> NonStringValues() => new()
    {
        1,
        new object(),
        new EventHandler((sender, e) => { }),
        new[] { 'a' },
    };

    // A read-only event cannot have a handler assigned or cleared; the diagnostic names the event.
    [WinFormsTheory]
    [InlineData("source1_Locked")]
    [InlineData(null)]
    public void SetValue_ReadOnlyEvent_ThrowsInvalidOperationException(string? value)
    {
        using TestDesign design = new();
        EventSourceComponent source = design.CreateSource(SourceName);
        PropertyDescriptor property = design.EventProperty(nameof(EventSourceComponent.Locked));

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => property.SetValue(source, value));

        Assert.Equal(string.Format(SR.EventBindingServiceEventReadOnly, nameof(EventSourceComponent.Locked)), exception.Message);
        Assert.Equal(SR.EventBindingServiceEventReadOnly, exception.HelpLink);
        Assert.Null(property.GetValue(source));
        Assert.Empty(design.Log);
    }

    // When a changing listener cancels the checkout, for either the property or the event
    // notification, the change is abandoned silently: no method hook runs, the binding is unchanged
    // and the transaction is closed without committing. Any other checkout failure propagates to the
    // caller.
    [WinFormsTheory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public void SetValue_ChangingListenerRefusesCheckout_DoesNotChange(bool canceled, bool refuseEventNotification)
    {
        using TestDesign design = new();
        EventSourceComponent source = design.CreateSource(SourceName);
        PropertyDescriptor property = design.EventProperty(nameof(EventSourceComponent.Click));
        property.SetValue(source, "source1_Click");
        design.Log.Clear();
        CheckoutException refusal = canceled ? CheckoutException.Canceled : new CheckoutException("The file is locked.");
        design.ChangeService.ComponentChanging += (sender, e) =>
        {
            if ((e.Member is EventDescriptor) == refuseEventNotification)
            {
                throw refusal;
            }
        };

        if (canceled)
        {
            property.SetValue(source, "OnClick");
        }
        else
        {
            Assert.Same(refusal, Assert.Throws<CheckoutException>(() => property.SetValue(source, "OnClick")));
        }

        Assert.Equal("source1_Click", property.GetValue(source));
        string[] expectedLog = refuseEventNotification
            ? ["Validate:OnClick", "Changing:property", "Changing:event", "TransactionClosed:False"]
            : ["Validate:OnClick", "Changing:property", "TransactionClosed:False"];
        Assert.Equal(expectedLog, design.Log);
        Assert.False(design.Host.InTransaction);
    }

    // A component that is not sited itself, but that the reference service maps to a sited owner,
    // stores its handler name in the owner's site under its own key and reports notifications and
    // method hooks for itself. Without a mapping, reading yields no handler and writing fails.
    [WinFormsFact]
    public void SetValue_UnsitedComponent_UsesReferenceServiceOwnerSite()
    {
        using TestDesign design = new(addReferenceService: true);
        EventSourceComponent source = design.CreateSource(SourceName);
        EventSourceComponent child = source.Child;
        EventSourceComponent orphan = source.Orphan;
        PropertyDescriptor property = design.EventProperty(nameof(EventSourceComponent.Click));
        design.ReferenceOwners[child] = source;

        property.SetValue(child, "child_Click");

        Assert.Equal("child_Click", property.GetValue(child));
        Assert.Null(property.GetValue(source));
        Assert.Equal(["Use:Click:child_Click"], design.Log.Where(entry => entry.StartsWith("Use:", StringComparison.Ordinal)));
        Assert.Equal([child], design.Service.HookComponents);
        Assert.Equal(2, design.ChangedArgs.Count);
        Assert.All(design.ChangedArgs, args => Assert.Same(child, args.Component));
        Assert.Null(property.GetValue(orphan));
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => property.SetValue(orphan, "orphan_Click"));
        Assert.Equal(SR.EventBindingServiceNoSite, exception.HelpLink);

        property.ResetValue(child);

        Assert.Null(property.GetValue(child));
        Assert.Contains("Free:Click:child_Click", design.Log);
        Assert.Equal([child, child], design.Service.HookComponents);
    }

    // A site that only stores values, with no designer host or change service, still supports
    // binding, replacing and clearing a handler name: hooks run and the value-changed event is
    // raised, without any transaction or component notifications.
    [Fact]
    public void SetValue_SiteWithOnlyDictionaryService_BindsWithoutHostOrNotifications()
    {
        RecordingEventBindingService service = new(new ServiceContainer());
        PropertyDescriptor property = ((IEventBindingService)service).GetEventProperty(GetEvent(nameof(EventSourceComponent.Click)));
        using EventSourceComponent component = new() { Site = new DictionaryOnlySite() };
        property.AddValueChanged(component, (sender, e) => service.Log.Add($"ValueChanged:{property.GetValue(sender)}"));

        property.SetValue(component, "OnClick");
        Assert.Equal("OnClick", property.GetValue(component));
        property.SetValue(component, "HandleClick");
        Assert.Equal("HandleClick", property.GetValue(component));
        property.SetValue(component, null);

        Assert.Null(property.GetValue(component));
        Assert.Equal(
        [
            "Validate:OnClick",
            "Use:Click:OnClick",
            "ValueChanged:OnClick",
            "Validate:HandleClick",
            "Use:Click:HandleClick",
            "Free:Click:OnClick",
            "ValueChanged:HandleClick",
            "Free:Click:HandleClick",
            "ValueChanged:",
        ], service.Log);
    }

    // An unsited component with no reference service has nowhere to store a handler name: reading
    // yields no handler and assigning one fails. Reading requires a component.
    [Fact]
    public void GetValue_SetValue_UnsitedWithoutReferenceService()
    {
        RecordingEventBindingService service = new(new ServiceContainer());
        PropertyDescriptor property = ((IEventBindingService)service).GetEventProperty(GetEvent(nameof(EventSourceComponent.Click)));
        using EventSourceComponent component = new();

        Assert.Null(property.GetValue(component));
        Assert.Throws<ArgumentNullException>("component", () => property.GetValue(null));
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => property.SetValue(component, "OnClick"));
        Assert.Equal(SR.EventBindingServiceNoSite, exception.Message);
        Assert.Empty(service.Log);
    }

    // A site without a dictionary service cannot hold handler names: reading yields no handler and
    // assigning one fails with a diagnostic naming the missing service, before validation.
    [Fact]
    public void GetValue_SetValue_SiteWithoutDictionaryService()
    {
        RecordingEventBindingService service = new(new ServiceContainer());
        PropertyDescriptor property = ((IEventBindingService)service).GetEventProperty(GetEvent(nameof(EventSourceComponent.Click)));
        using EventSourceComponent component = new() { Site = new ServiceLessSite() };

        Assert.Null(property.GetValue(component));
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => property.SetValue(component, "OnClick"));
        Assert.Equal(string.Format(SR.EventBindingServiceMissingService, nameof(IDictionaryService)), exception.Message);
        Assert.Equal(SR.EventBindingServiceMissingService, exception.HelpLink);
        Assert.Empty(service.Log);
    }

    private static EventDescriptor GetEvent(string name) => TypeDescriptor.GetEvents(typeof(EventSourceComponent))[name]!;

    private static void AssertChanged(ComponentChangedEventArgs args, object component, MemberDescriptor member, string? oldValue, string? newValue)
    {
        Assert.Same(component, args.Component);
        Assert.Same(member, args.Member);
        Assert.Same(oldValue, args.OldValue);
        Assert.Same(newValue, args.NewValue);
    }

    // A design surface rooted in a plain component with a minimal root designer, so loading it never
    // installs menu commands that read the system clipboard. Change notifications, transactions and
    // the binding service's validation and method hooks are recorded in one ordered log.
    private sealed class TestDesign : IDisposable
    {
        private readonly DesignSurface _surface = new();
        private readonly ServiceContainer _provider;

        public TestDesign(bool addReferenceService = false)
        {
            _surface.BeginLoad(typeof(TestRootComponent));
            Assert.True(_surface.IsLoaded);
            Host = (IDesignerHost)_surface.GetService(typeof(IDesignerHost))!;
            ChangeService = (IComponentChangeService)_surface.GetService(typeof(IComponentChangeService))!;

            _provider = new(_surface);
            if (addReferenceService)
            {
                _provider.AddService<IReferenceService>(new OwnerReferenceService(ReferenceOwners));
            }

            Service = new RecordingEventBindingService(_provider, Log);

            ChangeService.ComponentChanging += (sender, e) =>
            {
                ChangingMembers.Add(e.Member);
                Log.Add($"Changing:{MemberKind(e.Member)}");
            };
            ChangeService.ComponentChanged += (sender, e) =>
            {
                ChangedArgs.Add(e);
                Log.Add($"Changed:{MemberKind(e.Member)}:{e.OldValue}:{e.NewValue}");
            };
            Host.TransactionClosed += (sender, e) => Log.Add($"TransactionClosed:{e.TransactionCommitted}");
        }

        public IDesignerHost Host { get; }

        public IComponentChangeService ChangeService { get; }

        public RecordingEventBindingService Service { get; }

        public List<string> Log { get; } = [];

        public List<MemberDescriptor?> ChangingMembers { get; } = [];

        public List<ComponentChangedEventArgs> ChangedArgs { get; } = [];

        public Dictionary<object, IComponent> ReferenceOwners { get; } = [];

        public EventSourceComponent CreateSource(string name) => (EventSourceComponent)Host.CreateComponent(typeof(EventSourceComponent), name);

        public PropertyDescriptor EventProperty(string eventName) => ((IEventBindingService)Service).GetEventProperty(GetEvent(eventName));

        private static string MemberKind(MemberDescriptor? member) => member switch
        {
            PropertyDescriptor => "property",
            EventDescriptor => "event",
            _ => "none",
        };

        public void Dispose()
        {
            _provider.Dispose();
            _surface.Dispose();
        }
    }

    // A concrete event binding service that records name validation and method use/free hooks and can
    // reject one specific name.
    private sealed class RecordingEventBindingService : EventBindingService
    {
        public const string RejectedMessage = "The handler name is not valid.";

        public RecordingEventBindingService(IServiceProvider provider, List<string>? log = null) : base(provider)
        {
            Log = log ?? [];
        }

        public List<string> Log { get; }

        public List<object?> HookComponents { get; } = [];

        public string? RejectedName { get; set; }

        public string? RejectedUseName { get; set; }

        public string[] CompatibleMethods { get; set; } = [];

        public List<EventDescriptor> CompatibleMethodRequests { get; } = [];

        protected override string CreateUniqueMethodName(IComponent component, EventDescriptor e) => throw new NotSupportedException();

        protected override ICollection GetCompatibleMethods(EventDescriptor e)
        {
            CompatibleMethodRequests.Add(e);
            return CompatibleMethods;
        }

        protected override bool ShowCode() => throw new NotSupportedException();

        protected override bool ShowCode(int lineNumber) => throw new NotSupportedException();

        protected override bool ShowCode(IComponent component, EventDescriptor e, string methodName) => throw new NotSupportedException();

        protected override void UseMethod(IComponent component, EventDescriptor e, string methodName)
        {
            HookComponents.Add(component);
            Log.Add($"Use:{e.Name}:{methodName}");
            if (methodName == RejectedUseName)
            {
                throw new InvalidOperationException(RejectedMessage);
            }
        }

        protected override void FreeMethod(IComponent component, EventDescriptor e, string methodName)
        {
            HookComponents.Add(component);
            Log.Add($"Free:{e.Name}:{methodName}");
        }

        protected override void ValidateMethodName(string methodName)
        {
            Log.Add($"Validate:{methodName}");
            if (methodName == RejectedName)
            {
                throw new ArgumentException(RejectedMessage, nameof(methodName));
            }
        }
    }

    // Maps unsited components to the sited components that own them.
    private sealed class OwnerReferenceService : IReferenceService
    {
        private readonly Dictionary<object, IComponent> _owners;

        public OwnerReferenceService(Dictionary<object, IComponent> owners) => _owners = owners;

        public IComponent? GetComponent(object reference) => _owners.TryGetValue(reference, out IComponent? owner) ? owner : null;

        public string? GetName(object reference) => throw new NotSupportedException();

        public object? GetReference(string name) => throw new NotSupportedException();

        public object[] GetReferences() => throw new NotSupportedException();

        public object[] GetReferences(Type baseType) => throw new NotSupportedException();
    }

    // A site that provides no services.
    private sealed class ServiceLessSite : ISite
    {
        public IComponent Component => null!;

        public IContainer? Container => null;

        public bool DesignMode => true;

        public string? Name { get; set; } = "serviceLess";

        public object? GetService(Type serviceType) => null;
    }

    // A site that only stores values, without a designer host or change service.
    private sealed class DictionaryOnlySite : ISite, IDictionaryService
    {
        private readonly Dictionary<object, object?> _values = [];

        public IComponent Component => null!;

        public IContainer? Container => null;

        public bool DesignMode => true;

        public string? Name { get; set; } = "dictionaryOnly";

        public object? GetService(Type serviceType) => serviceType == typeof(IDictionaryService) ? this : null;

        public object? GetKey(object? value) => throw new NotSupportedException();

        public object? GetValue(object key) => _values.TryGetValue(key, out object? value) ? value : null;

        public void SetValue(object key, object? value) => _values[key] = value;
    }

    private sealed class TestTypeDescriptorContext : ITypeDescriptorContext
    {
        private readonly IServiceProvider _services;

        public TestTypeDescriptorContext(IServiceProvider services) => _services = services;

        public IContainer? Container => null;

        public object? Instance => null;

        public PropertyDescriptor? PropertyDescriptor => null;

        public object? GetService(Type serviceType) => _services.GetService(serviceType);

        public void OnComponentChanged()
        {
        }

        public bool OnComponentChanging() => true;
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

    private sealed class GenericEventArgs<T> : EventArgs
    {
    }

    // Events whose handlers are never invoked; only their descriptors matter to these tests.
    private sealed class EventSourceComponent : Component
    {
        private EventSourceComponent? _child;
        private EventSourceComponent? _orphan;

        public event EventHandler? Click { add { } remove { } }

        public event CancelEventHandler? Validating { add { } remove { } }

        public event EventHandler<CancelEventArgs>? Closing { add { } remove { } }

        public event EventHandler<GenericEventArgs<int>>? GenericArgs { add { } remove { } }

        [ReadOnly(true)]
        public event EventHandler? Locked { add { } remove { } }

        // Unsited components owned by this one.
        [Browsable(false)]
        public EventSourceComponent Child => _child ??= new();

        [Browsable(false)]
        public EventSourceComponent Orphan => _orphan ??= new();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _child?.Dispose();
                _orphan?.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
