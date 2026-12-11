// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;

namespace System.ComponentModel.Design.Serialization.Tests;

public class DesignerSerializationManagerProviderTests
{
    // A registered provider is handed the serializer discovered from [DesignerSerializer] metadata and can replace it.
    [Fact]
    public void GetSerializer_ProviderReturnsReplacement_OverridesMetadataSerializer()
    {
        DesignerSerializationManager manager = new();
        IDesignerSerializationManager iManager = manager;
        object replacement = new();
        RecordingProvider provider = new(current => replacement);
        iManager.AddSerializationProvider(provider);

        Assert.Same(replacement, manager.GetSerializer(typeof(ObjectWithMetadataSerializer), typeof(TestSerializerBase)));

        (object? current, Type? objectType, Type serializerType) = Assert.Single(provider.Calls);
        Assert.IsType<MetadataSerializer>(current);
        Assert.Same(typeof(ObjectWithMetadataSerializer), objectType);
        Assert.Same(typeof(TestSerializerBase), serializerType);
    }

    // A provider that declines (returns null) leaves the metadata serializer in place.
    [Fact]
    public void GetSerializer_ProviderReturnsNull_KeepsMetadataSerializer()
    {
        DesignerSerializationManager manager = new();
        IDesignerSerializationManager iManager = manager;
        RecordingProvider provider = new(current => null);
        iManager.AddSerializationProvider(provider);

        object? serializer = manager.GetSerializer(typeof(ObjectWithMetadataSerializer), typeof(TestSerializerBase));

        Assert.IsType<MetadataSerializer>(serializer);
        Assert.Same(serializer, Assert.Single(provider.Calls).Current);
    }

    // One provider builds on another provider's result. The same final serializer is reached whether the dependent
    // provider runs before its input exists (it sees the input on the next pass) or after it (same pass).
    [Theory]
    [BoolData]
    public void GetSerializer_ChainedProviders_ReachSameResultRegardlessOfOrder(bool finisherRunsFirst)
    {
        object wrapped = new();
        object finalSerializer = new();
        RecordingProvider? firstCalled = null;
        RecordingProvider? finisher = null;

        // Roles are assigned by actual call order so each row exercises its order regardless of set enumeration.
        object? Select(RecordingProvider self, object? current)
        {
            firstCalled ??= self;
            bool isFinisher = ReferenceEquals(self, firstCalled) == finisherRunsFirst;
            if (isFinisher)
            {
                finisher = self;
                return ReferenceEquals(current, wrapped) ? finalSerializer : null;
            }

            return current is MetadataSerializer ? wrapped : null;
        }

        DesignerSerializationManager manager = new();
        IDesignerSerializationManager iManager = manager;
        iManager.AddSerializationProvider(new RecordingProvider(Select));
        iManager.AddSerializationProvider(new RecordingProvider(Select));

        Assert.Same(finalSerializer, manager.GetSerializer(typeof(ObjectWithMetadataSerializer), typeof(TestSerializerBase)));
        Assert.NotNull(finisher);
        Assert.Equal(2, finisher.Calls.Count);
        if (finisherRunsFirst)
        {
            // The finisher misses the wrapped serializer on the first pass and completes the chain on the second.
            Assert.IsType<MetadataSerializer>(finisher.Calls[0].Current);
            Assert.Same(wrapped, finisher.Calls[1].Current);
        }
        else
        {
            // The finisher completes the chain in the first pass; the second pass only confirms the result.
            Assert.Same(wrapped, finisher.Calls[0].Current);
            Assert.Same(finalSerializer, finisher.Calls[1].Current);
        }
    }

    // Within a pass, only the last non-null provider result decides whether another pass runs. A later provider that
    // returns the serializer it was given ends the loop even though an earlier provider changed it in the same pass.
    [Fact]
    public void GetSerializer_LaterProviderConfirmsChangeInSamePass_EndsLoop()
    {
        object changed = new();
        object changedAgain = new();
        RecordingProvider? changer = null;

        // Whichever provider is consulted first becomes the changer, so the result does not depend on enumeration order.
        object? Select(RecordingProvider self, object? current)
        {
            changer ??= self;
            if (ReferenceEquals(self, changer))
            {
                return current is null ? changed : changedAgain;
            }

            return ReferenceEquals(current, changed) ? current : null;
        }

        RecordingProvider first = new(Select);
        RecordingProvider second = new(Select);
        DesignerSerializationManager manager = new();
        IDesignerSerializationManager iManager = manager;
        iManager.AddSerializationProvider(first);
        iManager.AddSerializationProvider(second);

        Assert.Same(changed, manager.GetSerializer(typeof(int), typeof(TestSerializerBase)));
        Assert.Single(first.Calls);
        Assert.Single(second.Calls);
    }

    // Providers that never agree on a serializer run for at most one pass per registered provider, so the loop terminates.
    [Fact]
    public void GetSerializer_ProvidersNeverReachSteadyState_LoopIsBoundedByProviderCount()
    {
        // Each provider fails on a third call so that a missing bound fails fast instead of looping forever.
        RecordingProvider first = new(current => new object(), maxCalls: 2);
        RecordingProvider second = new(current => new object(), maxCalls: 2);
        DesignerSerializationManager manager = new();
        IDesignerSerializationManager iManager = manager;
        iManager.AddSerializationProvider(first);
        iManager.AddSerializationProvider(second);

        object? serializer = manager.GetSerializer(typeof(int), typeof(TestSerializerBase));

        Assert.NotNull(serializer);
        Assert.Equal(2, first.Calls.Count);
        Assert.Equal(2, second.Calls.Count);
    }

    // Once a pass produces no change, provider consultation stops before the provider-count bound.
    [Fact]
    public void GetSerializer_ProvidersReachSteadyState_StopsEarly()
    {
        object stable = new();
        RecordingProvider supplier = new(current => stable);
        RecordingProvider decliner1 = new(current => null);
        RecordingProvider decliner2 = new(current => null);
        DesignerSerializationManager manager = new();
        IDesignerSerializationManager iManager = manager;
        iManager.AddSerializationProvider(supplier);
        iManager.AddSerializationProvider(decliner1);
        iManager.AddSerializationProvider(decliner2);

        Assert.Same(stable, manager.GetSerializer(typeof(int), typeof(TestSerializerBase)));

        // The first pass changes the serializer, the second confirms it, and the third pass never runs.
        Assert.Equal(2, supplier.Calls.Count);
        Assert.Equal(2, decliner1.Calls.Count);
        Assert.Equal(2, decliner2.Calls.Count);
    }

    // Registering the same provider twice keeps one registration, and a single removal fully unregisters it.
    [Fact]
    public void AddSerializationProvider_SameProviderTwice_RegisteredOnceAndRemovedOnce()
    {
        object serializer = new();
        RecordingProvider provider = new(current => serializer);
        DesignerSerializationManager manager = new();
        IDesignerSerializationManager iManager = manager;
        iManager.AddSerializationProvider(provider);
        iManager.AddSerializationProvider(provider);

        Assert.Same(serializer, manager.GetSerializer(typeof(int), typeof(TestSerializerBase)));
        Assert.Single(provider.Calls);

        iManager.RemoveSerializationProvider(provider);

        Assert.Null(manager.GetSerializer(typeof(int), typeof(TestSerializerBase)));
        Assert.Single(provider.Calls);
    }

    // Removing one provider leaves the remaining providers participating in serializer selection.
    [Fact]
    public void RemoveSerializationProvider_OneOfMany_OthersStillParticipate()
    {
        object removedSerializer = new();
        object remainingSerializer = new();
        RecordingProvider removed = new(current => removedSerializer);
        RecordingProvider remaining = new(current => current is null ? remainingSerializer : null);
        DesignerSerializationManager manager = new();
        IDesignerSerializationManager iManager = manager;
        iManager.AddSerializationProvider(removed);
        iManager.AddSerializationProvider(remaining);

        iManager.RemoveSerializationProvider(removed);

        Assert.Same(remainingSerializer, manager.GetSerializer(typeof(int), typeof(TestSerializerBase)));
        Assert.Empty(removed.Calls);
        Assert.Single(remaining.Calls);
    }

    // Providers outlive sessions, while the metadata serializer they receive is cached only for the current session.
    [Fact]
    public void GetSerializer_ProviderAcrossSessions_SeesSessionCachedMetadataSerializerThenFreshOne()
    {
        RecordingProvider provider = new(current => null);
        DesignerSerializationManager manager = new();
        ((IDesignerSerializationManager)manager).AddSerializationProvider(provider);

        object? firstSessionSerializer;
        using (manager.CreateSession())
        {
            firstSessionSerializer = manager.GetSerializer(typeof(ObjectWithMetadataSerializer), typeof(TestSerializerBase));
            Assert.Same(firstSessionSerializer, manager.GetSerializer(typeof(ObjectWithMetadataSerializer), typeof(TestSerializerBase)));
        }

        object? secondSessionSerializer;
        using (manager.CreateSession())
        {
            secondSessionSerializer = manager.GetSerializer(typeof(ObjectWithMetadataSerializer), typeof(TestSerializerBase));
        }

        Assert.IsType<MetadataSerializer>(firstSessionSerializer);
        Assert.IsType<MetadataSerializer>(secondSessionSerializer);
        Assert.NotSame(firstSessionSerializer, secondSessionSerializer);
        Assert.Equal(3, provider.Calls.Count);
        Assert.Same(firstSessionSerializer, provider.Calls[0].Current);
        Assert.Same(firstSessionSerializer, provider.Calls[1].Current);
        Assert.Same(secondSessionSerializer, provider.Calls[2].Current);
    }

    // A provider's replacement is never stored in the session cache: after the provider is removed in the same
    // session, the next lookup returns the cached metadata serializer, not the removed provider's replacement.
    [Fact]
    public void GetSerializer_ProviderReplacementWithinSession_IsNotCached()
    {
        ReplacementSerializer replacement = new();
        RecordingProvider provider = new(current => replacement);
        DesignerSerializationManager manager = new();
        IDesignerSerializationManager iManager = manager;
        iManager.AddSerializationProvider(provider);

        using (manager.CreateSession())
        {
            Assert.Same(replacement, manager.GetSerializer(typeof(ObjectWithMetadataSerializer), typeof(TestSerializerBase)));
            object? metadataSerializer = Assert.Single(provider.Calls).Current;
            Assert.IsType<MetadataSerializer>(metadataSerializer);

            iManager.RemoveSerializationProvider(provider);

            Assert.Same(metadataSerializer, manager.GetSerializer(typeof(ObjectWithMetadataSerializer), typeof(TestSerializerBase)));
        }
    }

    // A [DefaultSerializationProvider] is instantiated once per manager and survives session disposal.
    [Fact]
    public void GetSerializer_DefaultSerializationProvider_CreatedOncePerManagerAcrossSessions()
    {
        DesignerSerializationManager manager = new();

        object? provider = manager.GetSerializer(typeof(int), typeof(SerializerWithDefaultProvider));
        Assert.IsType<SelfReturningDefaultProvider>(provider);

        using (manager.CreateSession())
        {
            Assert.Same(provider, manager.GetSerializer(typeof(int), typeof(SerializerWithDefaultProvider)));
        }

        Assert.Same(provider, manager.GetSerializer(null, typeof(SerializerWithDefaultProvider)));

        object? otherManagerProvider = new DesignerSerializationManager().GetSerializer(typeof(int), typeof(SerializerWithDefaultProvider));
        Assert.IsType<SelfReturningDefaultProvider>(otherManagerProvider);
        Assert.NotSame(provider, otherManagerProvider);
    }

    // Removing an auto-registered default provider is permanent for that manager; it is not re-created on later lookups.
    [Fact]
    public void RemoveSerializationProvider_DefaultSerializationProvider_IsNotRecreated()
    {
        DesignerSerializationManager manager = new();
        IDesignerSerializationManager iManager = manager;
        IDesignerSerializationProvider provider = Assert.IsType<SelfReturningDefaultProvider>(
            manager.GetSerializer(typeof(int), typeof(SerializerWithDefaultProvider)));

        iManager.RemoveSerializationProvider(provider);

        Assert.Null(manager.GetSerializer(typeof(int), typeof(SerializerWithDefaultProvider)));
        using (manager.CreateSession())
        {
            Assert.Null(manager.GetSerializer(typeof(int), typeof(SerializerWithDefaultProvider)));
        }
    }

    // Serializer and default-provider type names in metadata resolve through the host's ITypeResolutionService.
    [Fact]
    public void GetSerializer_MetadataTypeNames_ResolveThroughHostTypeResolutionService()
    {
        NameMapTypeResolutionService resolver = new(
            ("Contoso.Design.SerializerBase", typeof(TestSerializerBase)),
            ("Contoso.Design.HostSerializer", typeof(HostResolvedSerializer)),
            ("Contoso.Design.DefaultProvider", typeof(SelfReturningDefaultProvider)));
        ServiceContainer host = new();
        host.AddService(typeof(ITypeResolutionService), resolver);
        DesignerSerializationManager manager = new(host);

        Assert.IsType<HostResolvedSerializer>(manager.GetSerializer(typeof(ObjectWithHostNamedSerializer), typeof(TestSerializerBase)));
        Assert.IsType<SelfReturningDefaultProvider>(manager.GetSerializer(typeof(int), typeof(SerializerWithHostNamedDefaultProvider)));
        Assert.Contains("Contoso.Design.SerializerBase", resolver.RequestedNames);
        Assert.Contains("Contoso.Design.HostSerializer", resolver.RequestedNames);
        Assert.Contains("Contoso.Design.DefaultProvider", resolver.RequestedNames);

        // Without the host service the same names cannot be resolved.
        DesignerSerializationManager hostless = new();
        Assert.Null(hostless.GetSerializer(typeof(ObjectWithHostNamedSerializer), typeof(TestSerializerBase)));
        Assert.Null(hostless.GetSerializer(typeof(int), typeof(SerializerWithHostNamedDefaultProvider)));
    }

    // The host's type resolver is looked up once; a resolver registered later is never consulted, even across sessions.
    [Fact]
    public void GetRuntimeType_ResolverAddedAfterFirstLookup_IsNotUsed()
    {
        ServiceContainer host = new();
        DesignerSerializationManager manager = new(host);
        Assert.Null(manager.GetRuntimeType("Contoso.Widget"));

        NameMapTypeResolutionService resolver = new(("Contoso.Widget", typeof(HostResolvedSerializer)));
        host.AddService(typeof(ITypeResolutionService), resolver);

        Assert.Null(manager.GetRuntimeType("Contoso.Widget"));
        using (manager.CreateSession())
        {
            Assert.Null(((IDesignerSerializationManager)manager).GetType("Contoso.Widget"));
        }

        Assert.Empty(resolver.RequestedNames);
        Assert.Same(typeof(HostResolvedSerializer), new DesignerSerializationManager(host).GetRuntimeType("Contoso.Widget"));
    }

    // Once found, the host's resolver keeps being used even after the host removes the service.
    [Fact]
    public void GetRuntimeType_ResolverRemovedAfterFirstLookup_IsStillUsed()
    {
        NameMapTypeResolutionService resolver = new(("Contoso.Widget", typeof(HostResolvedSerializer)));
        ServiceContainer host = new();
        host.AddService(typeof(ITypeResolutionService), resolver);
        DesignerSerializationManager manager = new(host);
        Assert.Same(typeof(HostResolvedSerializer), manager.GetRuntimeType("Contoso.Widget"));

        host.RemoveService(typeof(ITypeResolutionService));

        Assert.Same(typeof(HostResolvedSerializer), manager.GetRuntimeType("Contoso.Widget"));
        Assert.Equal(new[] { "Contoso.Widget", "Contoso.Widget" }, resolver.RequestedNames);
    }

    public static TheoryData<string, string[], bool> GetType_NestedNameFallback_TestData() => new()
    {
        // Exact name known to the host: one lookup.
        { "Contoso.Outer+Inner+Leaf", ["Contoso.Outer+Inner+Leaf"], true },

        // Dotted nested name: each trailing dot is converted to '+' until the host recognizes it.
        { "Contoso.Outer.Inner+Leaf", ["Contoso.Outer.Inner+Leaf", "Contoso.Outer+Inner+Leaf"], true },
        { "Contoso.Outer.Inner.Leaf", ["Contoso.Outer.Inner.Leaf", "Contoso.Outer.Inner+Leaf", "Contoso.Outer+Inner+Leaf"], true },

        // Unknown name: every candidate is tried until no dots remain.
        { "Fabrikam.Outer.Inner", ["Fabrikam.Outer.Inner", "Fabrikam.Outer+Inner", "Fabrikam+Outer+Inner"], false },

        // A trailing dot stops the fallback immediately.
        { "Contoso.Outer.", ["Contoso.Outer."], false },
    };

    // IDesignerSerializationManager.GetType resolves dotted nested type names through the host by retrying with '+'.
    [Theory]
    [MemberData(nameof(GetType_NestedNameFallback_TestData))]
    public void IDesignerSerializationManagerGetType_NestedName_FallsBackThroughHost(string typeName, string[] expectedRequests, bool resolves)
    {
        NameMapTypeResolutionService resolver = new(("Contoso.Outer+Inner+Leaf", typeof(HostResolvedSerializer)));
        ServiceContainer host = new();
        host.AddService(typeof(ITypeResolutionService), resolver);
        DesignerSerializationManager manager = new(host);
        using IDisposable session = manager.CreateSession();

        Type? type = ((IDesignerSerializationManager)manager).GetType(typeName);

        Assert.Same(resolves ? typeof(HostResolvedSerializer) : null, type);
        Assert.Equal(expectedRequests, resolver.RequestedNames);
    }

    // When the host reports a resolved type as unsupported, the nested-name fallback continues to the next candidate.
    [Fact]
    public void IDesignerSerializationManagerGetType_UnsupportedType_ContinuesNestedFallback()
    {
        NameMapTypeResolutionService resolver = new(
            ("Contoso.Outer.Inner", typeof(UnsupportedType)),
            ("Contoso.Outer+Inner", typeof(HostResolvedSerializer)));
        ServiceContainer host = new();
        host.AddService(typeof(ITypeResolutionService), resolver);
        host.AddService(typeof(TypeDescriptionProviderService), new RejectingTypeDescriptionProviderService(typeof(UnsupportedType)));
        DesignerSerializationManager manager = new(host);
        using IDisposable session = manager.CreateSession();

        Assert.Same(typeof(HostResolvedSerializer), ((IDesignerSerializationManager)manager).GetType("Contoso.Outer.Inner"));
        Assert.Equal(new[] { "Contoso.Outer.Inner", "Contoso.Outer+Inner" }, resolver.RequestedNames);
    }

    // Wrapped descriptors forward ShouldSerialize, CanReset and Reset to the provider's own methods and ignore the component argument.
    [Fact]
    public void Properties_WrappedDescriptor_ForwardsShouldSerializeAndResetToTarget()
    {
        ResettablePropertyProvider target = new();
        DesignerSerializationManager manager = new() { PropertyProvider = target };
        PropertyDescriptor property = ((IDesignerSerializationManager)manager).Properties[nameof(ResettablePropertyProvider.Label)]!;

        Assert.Same(typeof(ResettablePropertyProvider), property.ComponentType);
        Assert.False(property.ShouldSerializeValue(null!));
        Assert.False(property.CanResetValue(null!));

        property.SetValue(null, "changed");
        Assert.Equal("changed", target.Label);
        Assert.Equal("changed", property.GetValue(null));
        Assert.True(property.ShouldSerializeValue(manager));
        Assert.True(property.CanResetValue(manager));

        property.ResetValue(manager);
        Assert.Equal(ResettablePropertyProvider.DefaultLabel, target.Label);
        Assert.Equal(1, target.ResetCount);
        Assert.False(property.ShouldSerializeValue(manager));
    }

    // Every public property of the provider is exposed, including read-only ones, with forwarded metadata.
    [Fact]
    public void Properties_MultipleProviderProperties_AllWrappedWithForwardedMetadata()
    {
        ResettablePropertyProvider target = new();
        DesignerSerializationManager manager = new() { PropertyProvider = target };
        PropertyDescriptorCollection properties = ((IDesignerSerializationManager)manager).Properties;
        PropertyDescriptorCollection expected = TypeDescriptor.GetProperties(target);

        Assert.Equal(
            expected.Cast<PropertyDescriptor>().Select(p => p.Name).Order(),
            properties.Cast<PropertyDescriptor>().Select(p => p.Name).Order());

        PropertyDescriptor readOnly = properties[nameof(ResettablePropertyProvider.Version)]!;
        Assert.True(readOnly.IsReadOnly);
        Assert.Same(typeof(int), readOnly.PropertyType);
        Assert.Equal(7, readOnly.GetValue(null));
        Assert.True(readOnly.IsLocalizable);
        Assert.Equal("Versioning", readOnly.Category);
    }

    // Replacing the provider with another instance of the same type re-targets new descriptors; old ones keep their original target.
    [Fact]
    public void Properties_ProviderReplacedWithSameTypeInstance_NewDescriptorsTargetNewInstance()
    {
        ResettablePropertyProvider first = new();
        ResettablePropertyProvider second = new();
        DesignerSerializationManager manager = new() { PropertyProvider = first };
        IDesignerSerializationManager iManager = manager;
        PropertyDescriptor firstProperty = iManager.Properties[nameof(ResettablePropertyProvider.Label)]!;

        manager.PropertyProvider = second;
        PropertyDescriptor secondProperty = iManager.Properties[nameof(ResettablePropertyProvider.Label)]!;
        secondProperty.SetValue(null, "second");
        firstProperty.SetValue(null, "first");

        Assert.NotSame(firstProperty, secondProperty);
        Assert.Equal("first", first.Label);
        Assert.Equal("second", second.Label);
    }

    // Clearing the provider yields an empty descriptor collection, and the collection is not tied to session lifetime.
    [Fact]
    public void Properties_ProviderClearedAndSessionsCycled_CollectionLifetimeFollowsProviderOnly()
    {
        DesignerSerializationManager manager = new() { PropertyProvider = new ResettablePropertyProvider() };
        IDesignerSerializationManager iManager = manager;
        PropertyDescriptorCollection properties = iManager.Properties;
        Assert.NotEmpty(properties);

        using (manager.CreateSession())
        {
            Assert.Same(properties, iManager.Properties);
        }

        Assert.Same(properties, iManager.Properties);

        manager.PropertyProvider = null;
        Assert.Empty(iManager.Properties);
    }

    private sealed class RecordingProvider : IDesignerSerializationProvider
    {
        private readonly Func<RecordingProvider, object?, object?> _select;
        private readonly int _maxCalls;

        public RecordingProvider(Func<object?, object?> select, int maxCalls = int.MaxValue)
            : this((_, current) => select(current), maxCalls)
        {
        }

        public RecordingProvider(Func<RecordingProvider, object?, object?> select, int maxCalls = int.MaxValue)
        {
            _select = select;
            _maxCalls = maxCalls;
        }

        public List<(object? Current, Type? ObjectType, Type SerializerType)> Calls { get; } = [];

        public object? GetSerializer(IDesignerSerializationManager manager, object? currentSerializer, Type? objectType, Type serializerType)
        {
            if (Calls.Count >= _maxCalls)
            {
                throw new InvalidOperationException($"Provider was called more than {_maxCalls} times.");
            }

            Calls.Add((currentSerializer, objectType, serializerType));
            return _select(this, currentSerializer);
        }
    }

    private sealed class NameMapTypeResolutionService : ITypeResolutionService
    {
        private readonly Dictionary<string, Type> _types;

        public NameMapTypeResolutionService(params (string Name, Type Type)[] types)
            => _types = types.ToDictionary(t => t.Name, t => t.Type);

        public List<string> RequestedNames { get; } = [];

        public Type? GetType(string name)
        {
            RequestedNames.Add(name);
            return _types.TryGetValue(name, out Type? type) ? type : null;
        }

        public Type? GetType(string name, bool throwOnError) => GetType(name);

        public Type? GetType(string name, bool throwOnError, bool ignoreCase) => GetType(name);

        public Assembly? GetAssembly(AssemblyName name) => null;

        public Assembly? GetAssembly(AssemblyName name, bool throwOnError) => null;

        public string? GetPathOfAssembly(AssemblyName name) => null;

        public void ReferenceAssembly(AssemblyName name)
        {
        }
    }

    private sealed class RejectingTypeDescriptionProviderService : TypeDescriptionProviderService
    {
        private readonly Type _rejected;

        public RejectingTypeDescriptionProviderService(Type rejected) => _rejected = rejected;

        public override TypeDescriptionProvider GetProvider(object instance) => new SupportProvider(_rejected);

        public override TypeDescriptionProvider GetProvider(Type type) => new SupportProvider(_rejected);

        private sealed class SupportProvider : TypeDescriptionProvider
        {
            private readonly Type _rejected;

            public SupportProvider(Type rejected) => _rejected = rejected;

            public override bool IsSupportedType(Type type) => type != _rejected;
        }
    }

    private sealed class SelfReturningDefaultProvider : IDesignerSerializationProvider
    {
        public object? GetSerializer(IDesignerSerializationManager manager, object? currentSerializer, Type? objectType, Type serializerType)
            => serializerType == typeof(SerializerWithDefaultProvider) || serializerType == typeof(SerializerWithHostNamedDefaultProvider)
                ? this
                : null;
    }

    private class TestSerializerBase
    {
    }

    private sealed class MetadataSerializer : TestSerializerBase
    {
    }

    private sealed class ReplacementSerializer : TestSerializerBase
    {
    }

    private sealed class HostResolvedSerializer : TestSerializerBase
    {
    }

    private sealed class UnsupportedType
    {
    }

    [DesignerSerializer(typeof(MetadataSerializer), typeof(TestSerializerBase))]
    private sealed class ObjectWithMetadataSerializer
    {
    }

    [DesignerSerializer("Contoso.Design.HostSerializer", "Contoso.Design.SerializerBase")]
    private sealed class ObjectWithHostNamedSerializer
    {
    }

    [DefaultSerializationProvider(typeof(SelfReturningDefaultProvider))]
    private sealed class SerializerWithDefaultProvider
    {
    }

    [DefaultSerializationProvider("Contoso.Design.DefaultProvider")]
    private sealed class SerializerWithHostNamedDefaultProvider
    {
    }

    private sealed class ResettablePropertyProvider
    {
        public const string DefaultLabel = "default";

        public string Label { get; set; } = DefaultLabel;

        [Category("Versioning")]
        [Localizable(true)]
        public int Version { get; } = 7;

        public int ResetCount { get; private set; }

        private bool ShouldSerializeLabel() => Label != DefaultLabel;

        private void ResetLabel()
        {
            Label = DefaultLabel;
            ResetCount++;
        }
    }
}
