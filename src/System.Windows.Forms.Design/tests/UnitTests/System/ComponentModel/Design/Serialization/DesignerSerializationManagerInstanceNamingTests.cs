// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.Runtime.Serialization;
using Moq;

namespace System.ComponentModel.Design.Serialization.Tests;

/// <summary>
///  Tests how <see cref="DesignerSerializationManager"/> creates, sites and names instances
///  and how name resolution and error reporting behave while deserializing.
/// </summary>
public class DesignerSerializationManagerInstanceNamingTests
{
    public static TheoryData<object?[]?, string, string?, int> CreateInstance_ConstructorArguments_TestData() => new()
    {
        { null, "()", null, 0 },
        { [], "()", null, 0 },
        { ["text"], "(string)", "text", 0 },
        { [5], "(string)", "5", 0 },
        { ["text", 2], "(string, int)", "text", 2 },
        { ["text", "3"], "(string, int)", "text", 3 },
        { ["text", 4L], "(string, int)", "text", 4 },
        { [null, "6"], "(string, int)", null, 6 }
    };

    // Scenario: a serializer supplies constructor arguments. The manager must pick the public constructor
    // matching the argument count, using exact matches first and IConvertible conversion as a fallback.
    [Theory]
    [MemberData(nameof(CreateInstance_ConstructorArguments_TestData))]
    public void DesignerSerializationManager_CreateInstance_ConstructorArguments_SelectsMatchingConstructor(
        object?[]? arguments,
        string expectedConstructor,
        string? expectedText,
        int expectedCount)
    {
        DesignerSerializationManager manager = new();
        IDesignerSerializationManager iManager = manager;
        using IDisposable session = manager.CreateSession();

        object instance = iManager.CreateInstance(typeof(MultiConstructorObject), arguments, "instance", addToContainer: false);

        MultiConstructorObject created = instance.Should().BeOfType<MultiConstructorObject>().Subject;
        created.Constructor.Should().Be(expectedConstructor);
        created.Text.Should().Be(expectedText);
        created.Count.Should().Be(expectedCount);
        iManager.GetName(created).Should().Be("instance");
        iManager.GetInstance("instance").Should().BeSameAs(created);
    }

    // Scenario: when constructors with the same number of parameters compete, an argument that exactly matches
    // one overload selects that overload rather than being converted to fit another.
    [Theory]
    [InlineData("5", "(string)")]
    [InlineData(5, "(int)")]
    public void DesignerSerializationManager_CreateInstance_SameArityConstructors_PrefersExactMatch(object argument, string expectedConstructor)
    {
        DesignerSerializationManager manager = new();
        IDesignerSerializationManager iManager = manager;
        using IDisposable session = manager.CreateSession();

        object instance = iManager.CreateInstance(typeof(SameArityObject), new object[] { argument }, "instance", addToContainer: false);

        instance.Should().BeOfType<SameArityObject>().Which.Constructor.Should().Be(expectedConstructor);
        ((SameArityObject)instance).Value.Should().Be(argument);
    }

    public static TheoryData<Type, object?[]?, string> CreateInstance_NoMatchingConstructor_TestData() => new()
    {
        { typeof(MultiConstructorObject), [new object()], "Object" },
        { typeof(MultiConstructorObject), ["text", new DateTime(2000, 1, 1)], "String, DateTime" },
        { typeof(MultiConstructorObject), [new object(), null], "Object, null" },
        { typeof(MultiConstructorObject), ["a", "b", "c"], "String, String, String" },
        { typeof(IntOnlyObject), null, string.Empty }
    };

    // Scenario: no public constructor accepts the supplied arguments, even after conversion. The manager must
    // throw a SerializationException describing the type and argument types and must not reserve the name.
    [Theory]
    [MemberData(nameof(CreateInstance_NoMatchingConstructor_TestData))]
    public void DesignerSerializationManager_CreateInstance_NoMatchingConstructor_ThrowsSerializationException(
        Type type,
        object?[]? arguments,
        string expectedArgumentTypes)
    {
        DesignerSerializationManager manager = new();
        IDesignerSerializationManager iManager = manager;
        using IDisposable session = manager.CreateSession();

        Action action = () => iManager.CreateInstance(type, arguments, "instance", addToContainer: false);

        SerializationException exception = action.Should().Throw<SerializationException>().Which;
        exception.Message.Should().Be(string.Format(SR.SerializationManagerNoMatchingCtor, type.FullName, expectedArgumentTypes));
        exception.HelpLink.Should().Be(SR.SerializationManagerNoMatchingCtor);
        iManager.GetInstance("instance").Should().BeNull();

        // The name remains available for a later successful creation.
        object instance = iManager.CreateInstance(typeof(MultiConstructorObject), null, "instance", addToContainer: false);
        iManager.GetInstance("instance").Should().BeSameAs(instance);
    }

    // Scenario: creating a second object with a name already used in this session is a duplicate declaration
    // and must be rejected before any new object is constructed.
    [Fact]
    public void DesignerSerializationManager_CreateInstance_DuplicateName_ThrowsSerializationException()
    {
        CountingSerializationManager manager = new();
        IDesignerSerializationManager iManager = manager;
        using IDisposable session = manager.CreateSession();
        object first = iManager.CreateInstance(typeof(MultiConstructorObject), null, "duplicate", addToContainer: false);

        Action action = () => iManager.CreateInstance(typeof(MultiConstructorObject), null, "duplicate", addToContainer: false);

        SerializationException exception = action.Should().Throw<SerializationException>().Which;
        exception.Message.Should().Be(string.Format(SR.SerializationManagerDuplicateComponentDecl, "duplicate"));
        exception.HelpLink.Should().Be(SR.SerializationManagerDuplicateComponentDecl);
        manager.CreateCount.Should().Be(1);
        iManager.GetInstance("duplicate").Should().BeSameAs(first);
    }

    // Scenario: a name reserved through SetName cannot be reused by CreateInstance, and a name assigned by
    // CreateInstance cannot be reused or changed through SetName.
    [Fact]
    public void DesignerSerializationManager_CreateInstance_NameReuseWithSetName_Throws()
    {
        CountingSerializationManager manager = new();
        IDesignerSerializationManager iManager = manager;
        using IDisposable session = manager.CreateSession();
        object named = new();
        iManager.SetName(named, "reserved");

        Action createWithReservedName = () => iManager.CreateInstance(typeof(MultiConstructorObject), null, "reserved", addToContainer: false);
        createWithReservedName.Should().Throw<SerializationException>();
        manager.CreateCount.Should().Be(0);

        object created = iManager.CreateInstance(typeof(MultiConstructorObject), null, "created", addToContainer: false);

        Action reuseCreatedName = () => iManager.SetName(new object(), "created");
        reuseCreatedName.Should().Throw<ArgumentException>().WithParameterName("name");
        Action renameCreated = () => iManager.SetName(created, "renamed");
        renameCreated.Should().Throw<ArgumentException>().WithParameterName("instance");

        iManager.GetInstance("reserved").Should().BeSameAs(named);
        iManager.GetName(created).Should().Be("created");
        iManager.GetInstance("renamed").Should().BeNull();
    }

    // Scenario: the manager's name table is case-sensitive, so names differing only by case are distinct.
    [Fact]
    public void DesignerSerializationManager_CreateInstance_NamesDifferingByCase_AreDistinct()
    {
        DesignerSerializationManager manager = new();
        IDesignerSerializationManager iManager = manager;
        using IDisposable session = manager.CreateSession();

        object lower = iManager.CreateInstance(typeof(MultiConstructorObject), null, "name", addToContainer: false);
        object upper = iManager.CreateInstance(typeof(MultiConstructorObject), null, "Name", addToContainer: false);

        upper.Should().NotBeSameAs(lower);
        iManager.GetInstance("name").Should().BeSameAs(lower);
        iManager.GetInstance("Name").Should().BeSameAs(upper);
    }

    // Scenario: unnamed objects are created independently and are not recorded in the name table.
    [Fact]
    public void DesignerSerializationManager_CreateInstance_NullName_DoesNotRecordName()
    {
        DesignerSerializationManager manager = new();
        IDesignerSerializationManager iManager = manager;
        using IDisposable session = manager.CreateSession();

        object first = iManager.CreateInstance(typeof(MultiConstructorObject), null, null, addToContainer: false);
        object second = iManager.CreateInstance(typeof(MultiConstructorObject), null, null, addToContainer: false);

        second.Should().NotBeSameAs(first);
        iManager.GetName(first).Should().BeNull();
        iManager.GetName(second).Should().BeNull();
    }

    // Scenario: names belong to a session, so a name used in a disposed session can be used again in a new one.
    [Fact]
    public void DesignerSerializationManager_CreateInstance_NewSession_AllowsPreviousName()
    {
        DesignerSerializationManager manager = new();
        IDesignerSerializationManager iManager = manager;
        object first;
        using (manager.CreateSession())
        {
            first = iManager.CreateInstance(typeof(MultiConstructorObject), null, "name", addToContainer: false);
        }

        using IDisposable session = manager.CreateSession();
        object second = iManager.CreateInstance(typeof(MultiConstructorObject), null, "name", addToContainer: false);

        second.Should().NotBeSameAs(first);
        iManager.GetInstance("name").Should().BeSameAs(second);
        iManager.GetName(first).Should().BeNull();
    }

    // Scenario: creating an instance outside a session is invalid and must not reach the creation logic.
    [Fact]
    public void DesignerSerializationManager_CreateInstance_NoSession_ThrowsInvalidOperationException()
    {
        CountingSerializationManager manager = new();
        IDesignerSerializationManager iManager = manager;

        Action action = () => iManager.CreateInstance(typeof(MultiConstructorObject), null, "name", addToContainer: false);

        action.Should().Throw<InvalidOperationException>();
        manager.CreateCount.Should().Be(0);
    }

    // Scenario: the interface method delegates to the protected virtual CreateInstance with the original
    // arguments and records whatever object the override returns under the requested name.
    [Fact]
    public void DesignerSerializationManager_CreateInstance_Override_ReceivesArgumentsAndResultIsNamed()
    {
        object substitute = new();
        CountingSerializationManager manager = new() { Substitute = substitute };
        IDesignerSerializationManager iManager = manager;
        using IDisposable session = manager.CreateSession();
        object[] arguments = ["text"];

        object instance = iManager.CreateInstance(typeof(MultiConstructorObject), arguments, "name", addToContainer: true);

        instance.Should().BeSameAs(substitute);
        manager.CreateCount.Should().Be(1);
        manager.LastType.Should().Be(typeof(MultiConstructorObject));
        manager.LastArguments.Should().BeSameAs(arguments);
        manager.LastName.Should().Be("name");
        manager.LastAddToContainer.Should().BeTrue();
        iManager.GetName(substitute).Should().Be("name");
    }

    // Scenario: a component that should be sited in the host's container, with no constructor arguments or
    // only the container itself as an argument, is created through IDesignerHost.CreateComponent using the
    // requested name.
    [Theory]
    [InlineData(HostArguments.Null)]
    [InlineData(HostArguments.Empty)]
    [InlineData(HostArguments.Container)]
    public void DesignerSerializationManager_CreateInstance_HostContainer_CreatesThroughHost(HostArguments hostArguments)
    {
        using Container container = new();
        Mock<IDesignerHost> mockHost = CreateMockHost(container);
        using ServiceContainer services = new();
        services.AddService(typeof(IDesignerHost), mockHost.Object);
        DesignerSerializationManager manager = new(services);
        IDesignerSerializationManager iManager = manager;
        using IDisposable session = manager.CreateSession();
        object[]? arguments = hostArguments switch
        {
            HostArguments.Empty => [],
            HostArguments.Container => [container],
            _ => null
        };

        object instance = iManager.CreateInstance(typeof(SimpleComponent), arguments, "component1", addToContainer: true);

        SimpleComponent component = instance.Should().BeOfType<SimpleComponent>().Subject;
        mockHost.Verify(h => h.CreateComponent(typeof(SimpleComponent), "component1"), Times.Once());
        container.Components["component1"].Should().BeSameAs(component);
        component.Site!.Name.Should().Be("component1");
        iManager.GetName(component).Should().Be("component1");
        iManager.GetInstance("component1").Should().BeSameAs(component);

        // The name is recorded by the manager itself, not just looked up from the site.
        component.Site.Name = "renamed";
        iManager.GetName(component).Should().Be("component1");
        iManager.GetInstance("component1").Should().BeSameAs(component);
    }

    // Scenario: an unnamed component sited in the host's container is created through the host overload that
    // lets the host choose the name, and the manager does not record a name of its own.
    [Fact]
    public void DesignerSerializationManager_CreateInstance_HostContainerNullName_HostAssignsName()
    {
        using Container container = new();
        Mock<IDesignerHost> mockHost = CreateMockHost(container);
        using ServiceContainer services = new();
        services.AddService(typeof(IDesignerHost), mockHost.Object);
        DesignerSerializationManager manager = new(services);
        IDesignerSerializationManager iManager = manager;
        using IDisposable session = manager.CreateSession();

        object instance = iManager.CreateInstance(typeof(SimpleComponent), null, null, addToContainer: true);

        SimpleComponent component = instance.Should().BeOfType<SimpleComponent>().Subject;
        mockHost.Verify(h => h.CreateComponent(typeof(SimpleComponent)), Times.Once());
        mockHost.Verify(h => h.CreateComponent(It.IsAny<Type>(), It.IsAny<string>()), Times.Never());
        container.Components["hostName"].Should().BeSameAs(component);
        iManager.GetName(component).Should().Be("hostName");

        component.Site!.Name = "renamed";
        iManager.GetName(component).Should().Be("renamed");
        iManager.GetInstance("hostName").Should().BeNull();
    }

    // Scenario: without a designer host, an unnamed component is still added to the manager's container,
    // but without a name, and the manager records no name for it.
    [Fact]
    public void DesignerSerializationManager_CreateInstance_ContainerNullName_SitesWithoutName()
    {
        using Container container = new();
        DesignerSerializationManager manager = new()
        {
            Container = container
        };
        IDesignerSerializationManager iManager = manager;
        using IDisposable session = manager.CreateSession();

        object instance = iManager.CreateInstance(typeof(SimpleComponent), null, null, addToContainer: true);

        SimpleComponent component = instance.Should().BeOfType<SimpleComponent>().Subject;
        container.Components.Cast<IComponent>().Should().ContainSingle().Which.Should().BeSameAs(component);
        component.Site!.Container.Should().BeSameAs(container);
        component.Site.Name.Should().BeNull();
        iManager.GetName(component).Should().BeNull();
    }

    // Scenario: a component whose constructor needs other arguments cannot be created by the host. The manager
    // constructs it through reflection and then sites it in the container under the requested name.
    [Fact]
    public void DesignerSerializationManager_CreateInstance_HostContainerWithConstructorArguments_SitesInContainer()
    {
        using Container container = new();
        Mock<IDesignerHost> mockHost = CreateMockHost(container);
        using ServiceContainer services = new();
        services.AddService(typeof(IDesignerHost), mockHost.Object);
        DesignerSerializationManager manager = new(services);
        IDesignerSerializationManager iManager = manager;
        using IDisposable session = manager.CreateSession();

        object instance = iManager.CreateInstance(typeof(SimpleComponent), new object[] { "text" }, "component1", addToContainer: true);

        SimpleComponent component = instance.Should().BeOfType<SimpleComponent>().Subject;
        component.Text.Should().Be("text");
        mockHost.Verify(h => h.CreateComponent(It.IsAny<Type>(), It.IsAny<string>()), Times.Never());
        component.Site!.Container.Should().BeSameAs(container);
        component.Site.Name.Should().Be("component1");
        iManager.GetName(component).Should().Be("component1");
    }

    // Scenario: when the manager's container is not the host's container, the host is bypassed and the
    // component is added to the manager's own container.
    [Fact]
    public void DesignerSerializationManager_CreateInstance_ContainerDiffersFromHost_SitesInManagerContainer()
    {
        using Container hostContainer = new();
        using Container managerContainer = new();
        Mock<IDesignerHost> mockHost = CreateMockHost(hostContainer);
        using ServiceContainer services = new();
        services.AddService(typeof(IDesignerHost), mockHost.Object);
        DesignerSerializationManager manager = new(services)
        {
            Container = managerContainer
        };
        IDesignerSerializationManager iManager = manager;
        using IDisposable session = manager.CreateSession();

        object instance = iManager.CreateInstance(typeof(SimpleComponent), null, "component1", addToContainer: true);

        SimpleComponent component = instance.Should().BeOfType<SimpleComponent>().Subject;
        mockHost.Verify(h => h.CreateComponent(It.IsAny<Type>(), It.IsAny<string>()), Times.Never());
        managerContainer.Components["component1"].Should().BeSameAs(component);
        hostContainer.Components.Count.Should().Be(0);
    }

    // Scenario: objects are only sited when siting is requested, a container exists and the object is a
    // component. In every other case the object is created unsited but still recorded under its name.
    [Theory]
    [InlineData(typeof(SimpleComponent), false, true)]
    [InlineData(typeof(SimpleComponent), true, false)]
    [InlineData(typeof(MultiConstructorObject), true, true)]
    public void DesignerSerializationManager_CreateInstance_SitingNotApplicable_DoesNotAddToContainer(
        Type type,
        bool addToContainer,
        bool hasContainer)
    {
        using Container container = new();
        DesignerSerializationManager manager = new();
        if (hasContainer)
        {
            manager.Container = container;
        }

        IDesignerSerializationManager iManager = manager;
        using IDisposable session = manager.CreateSession();

        object instance = iManager.CreateInstance(type, null, "instance", addToContainer);

        instance.Should().BeOfType(type);
        (instance as IComponent)?.Site.Should().BeNull();
        container.Components.Count.Should().Be(0);
        iManager.GetName(instance).Should().Be("instance");
        iManager.GetInstance("instance").Should().BeSameAs(instance);
    }

    // Scenario: when names are preserved and the container already holds a component with the same name
    // (compared case-insensitively), the container rejects the new component and the name is not recorded.
    [Theory]
    [InlineData("component1")]
    [InlineData("COMPONENT1")]
    public void DesignerSerializationManager_CreateInstance_NameUsedInContainer_ThrowsArgumentException(string name)
    {
        using Container container = new();
        using SimpleComponent existing = new();
        container.Add(existing, "component1");
        DesignerSerializationManager manager = new()
        {
            Container = container
        };
        IDesignerSerializationManager iManager = manager;
        using IDisposable session = manager.CreateSession();

        Action action = () => iManager.CreateInstance(typeof(SimpleComponent), null, name, addToContainer: true);

        action.Should().Throw<ArgumentException>();
        container.Components.Count.Should().Be(1);
        iManager.GetInstance(name).Should().BeSameAs(existing);
    }

    // Scenario: a ResolveName handler can demand-create an unresolved object through CreateInstance. Once
    // created, later lookups are served from the name table without raising ResolveName again.
    [Fact]
    public void DesignerSerializationManager_GetInstance_ResolveNameCreatesInstance_RecordsResolvedObject()
    {
        DesignerSerializationManager manager = new();
        IDesignerSerializationManager iManager = manager;
        using IDisposable session = manager.CreateSession();
        int callCount = 0;
        iManager.ResolveName += (sender, e) =>
        {
            callCount++;
            sender.Should().BeSameAs(manager);
            e.Value = iManager.CreateInstance(typeof(MultiConstructorObject), new object?[] { e.Name }, e.Name, addToContainer: false);
        };

        object? resolved = iManager.GetInstance("dependency");

        MultiConstructorObject created = resolved.Should().BeOfType<MultiConstructorObject>().Subject;
        created.Text.Should().Be("dependency");
        callCount.Should().Be(1);
        iManager.GetInstance("dependency").Should().BeSameAs(created);
        iManager.GetName(created).Should().Be("dependency");
        callCount.Should().Be(1);
    }

    // Scenario: failures during deserialization are reported as non-fatal errors. Errors are recorded in the
    // order reported and the session continues to create objects, including under a name whose creation failed.
    [Fact]
    public void DesignerSerializationManager_ReportError_DuringDeserialization_RecordsErrorsInOrder()
    {
        DesignerSerializationManager manager = new();
        IDesignerSerializationManager iManager = manager;
        using IDisposable session = manager.CreateSession();
        iManager.ResolveName += (sender, e) => iManager.ReportError($"Unresolved '{e.Name}'");

        object first = iManager.CreateInstance(typeof(MultiConstructorObject), null, "first", addToContainer: false);
        SerializationException? failure = null;
        try
        {
            iManager.CreateInstance(typeof(MultiConstructorObject), new object[] { new object() }, "second", addToContainer: false);
        }
        catch (SerializationException ex)
        {
            failure = ex;
            iManager.ReportError(ex);
        }

        iManager.GetInstance("missing").Should().BeNull();
        object second = iManager.CreateInstance(typeof(MultiConstructorObject), null, "second", addToContainer: false);

        failure.Should().NotBeNull();
        manager.Errors.Cast<object>().Should().Equal(failure, "Unresolved 'missing'");
        iManager.GetInstance("first").Should().BeSameAs(first);
        iManager.GetInstance("second").Should().BeSameAs(second);
    }

    private static Mock<IDesignerHost> CreateMockHost(Container container)
    {
        Mock<IDesignerHost> mockHost = new(MockBehavior.Strict);
        mockHost
            .Setup(h => h.Container)
            .Returns(container);
        mockHost
            .Setup(h => h.CreateComponent(It.IsAny<Type>(), It.IsAny<string>()))
            .Returns((Type type, string name) =>
            {
                var component = (IComponent)Activator.CreateInstance(type)!;
                container.Add(component, name);

                return component;
            });
        mockHost
            .Setup(h => h.CreateComponent(It.IsAny<Type>()))
            .Returns((Type type) =>
            {
                var component = (IComponent)Activator.CreateInstance(type)!;
                container.Add(component, "hostName");

                return component;
            });

        return mockHost;
    }

    /// <summary>
    ///  Describes the constructor arguments passed when creating a component through the designer host.
    /// </summary>
    public enum HostArguments
    {
        Null,
        Empty,
        Container
    }

    /// <summary>
    ///  Exposes several public constructors and records which one created the instance.
    /// </summary>
    private sealed class MultiConstructorObject
    {
        public MultiConstructorObject()
        {
            Constructor = "()";
        }

        public MultiConstructorObject(string? text)
        {
            Constructor = "(string)";
            Text = text;
        }

        public MultiConstructorObject(string? text, int count)
        {
            Constructor = "(string, int)";
            Text = text;
            Count = count;
        }

        public string Constructor { get; }

        public string? Text { get; }

        public int Count { get; }
    }

    /// <summary>
    ///  Exposes two single-parameter constructors whose parameter types are mutually convertible.
    /// </summary>
    private sealed class SameArityObject
    {
        public SameArityObject(string text)
        {
            Constructor = "(string)";
            Value = text;
        }

        public SameArityObject(int value)
        {
            Constructor = "(int)";
            Value = value;
        }

        public string Constructor { get; }

        public object Value { get; }
    }

    /// <summary>
    ///  Has no parameterless constructor.
    /// </summary>
    private sealed class IntOnlyObject
    {
        public IntOnlyObject(int value)
        {
            Value = value;
        }

        public int Value { get; }
    }

    /// <summary>
    ///  A component with a default and a text constructor.
    /// </summary>
    private sealed class SimpleComponent : Component
    {
        public SimpleComponent()
        {
        }

        public SimpleComponent(string text)
        {
            Text = text;
        }

        public string? Text { get; }
    }

    /// <summary>
    ///  Records calls to the protected creation method and can return a substitute instance.
    /// </summary>
    private sealed class CountingSerializationManager : DesignerSerializationManager
    {
        public object? Substitute { get; init; }

        public int CreateCount { get; private set; }

        public Type? LastType { get; private set; }

        public ICollection? LastArguments { get; private set; }

        public string? LastName { get; private set; }

        public bool LastAddToContainer { get; private set; }

        protected override object CreateInstance(Type type, ICollection? arguments, string? name, bool addToContainer)
        {
            CreateCount++;
            LastType = type;
            LastArguments = arguments;
            LastName = name;
            LastAddToContainer = addToContainer;

            return Substitute ?? base.CreateInstance(type, arguments, name, addToContainer);
        }
    }
}
