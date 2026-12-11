// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.ComponentModel;
using System.ComponentModel.Design;
using System.ComponentModel.Design.Serialization;
using System.Globalization;
using System.Resources;
using Moq;

namespace System.Windows.Forms.Design.Tests;

public class ControlCodeDomSerializerTests : IDisposable
{
    private readonly Mock<IDesignerSerializationManager> _managerMock;
    private readonly Mock<IDesignerHost> _hostMock;
    private readonly Mock<CodeDomSerializer> _serializerMock;
    private readonly ControlCodeDomSerializer _controlCodeDomSerializer;
    private readonly TestControl _testControl;
    private readonly CodeStatementCollection _codeStatementCollection;

    public ControlCodeDomSerializerTests()
    {
        _managerMock = new();
        _hostMock = new();
        _serializerMock = new();
        _controlCodeDomSerializer = new();
        _testControl = new();
        _codeStatementCollection = [];

        _managerMock.Setup(m => m.GetService(typeof(IDesignerHost))).Returns(_hostMock.Object);
        _managerMock.Setup(m => m.GetSerializer(typeof(Component), typeof(CodeDomSerializer))).Returns(_serializerMock.Object);
    }

    public void Dispose() => _testControl.Dispose();

    [Fact]
    public void Deserialize_SuspendsAndResumesLayout()
    {
        Mock<IContainer> mockContainer = new();
        _managerMock.Setup(m => m.GetService(typeof(IContainer))).Returns(mockContainer.Object);
        mockContainer.Setup(c => c.Components).Returns(new ComponentCollection([_testControl]));

        object codeObject = new();
        object expectedObjectGraphData = new();
        _serializerMock.Setup(s => s.Deserialize(_managerMock.Object, codeObject)).Returns(expectedObjectGraphData);

        _controlCodeDomSerializer.Deserialize(_managerMock.Object, codeObject).Should().Be(expectedObjectGraphData);
    }

    [Fact]
    public void Serialize_ShouldReturnSerializedObject()
    {
        _serializerMock.Setup(s => s.Serialize(_managerMock.Object, _testControl)).Returns(_codeStatementCollection);

        CodeStatementCollection? result = _controlCodeDomSerializer.Serialize(_managerMock.Object, _testControl) as CodeStatementCollection;

        result.Should().NotBeNull();
        result.Should().BeOfType<CodeStatementCollection>();
    }

    // A localizable design records each component's name and type in the invariant resources. When the designer
    // loader supplies a multi-target helper, the root, its child controls and its non-visual components are recorded
    // with the helper's target framework type names. Without a loader helper, including when a helper is only
    // registered with the design surface's services, the runtime assembly-qualified names are recorded.
    [WinFormsTheory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void Serialize_LocalizableDesign_WritesHierarchyTypeNamesFromLoaderMultitargetHelper(bool loaderProvidesHelper, bool surfaceProvidesHelper)
    {
        TargetFrameworkNameService loaderHelper = new();
        TargetFrameworkNameService surfaceHelper = new();
        RecordingResourceService resources = new();
        using ServiceContainer services = new();
        services.AddService(typeof(IResourceService), resources);
        if (surfaceProvidesHelper)
        {
            services.AddService(typeof(IMultitargetHelperService), surfaceHelper);
        }

        using DesignSurface surface = new(services);
        surface.BeginLoad(new HelperProvidingLoader(loaderProvidesHelper ? loaderHelper : null));
        Assert.True(surface.IsLoaded);
        IDesignerHost host = Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
        LocalizableRoot root = Assert.IsType<LocalizableRoot>(host.RootComponent);
        HierarchyChild child = Assert.IsType<HierarchyChild>(host.CreateComponent(typeof(HierarchyChild), "child"));
        root.Controls.Add(child);
        host.CreateComponent(typeof(NonVisualComponent), "nonVisual");

        SerializeInSession(surface, root, child);

        Func<Type, string?> typeName = loaderProvidesHelper ? TargetFrameworkNameService.GetTargetName : t => t.AssemblyQualifiedName;
        RecordingResourceWriter writer = Assert.Single(resources.Writers);
        writer.Closed.Should().BeTrue();
        resources.RequestedCultures.Should().Equal(CultureInfo.InvariantCulture);
        writer.Resources.Should().BeEquivalentTo(new Dictionary<string, object?>
        {
            [">>nonVisual.Name"] = "nonVisual",
            [">>nonVisual.Type"] = typeName(typeof(NonVisualComponent)),
            [">>$this.Name"] = "root",
            [">>$this.Type"] = typeName(typeof(LocalizableRoot)),
            [">>child.Name"] = "child",
            [">>child.Type"] = typeName(typeof(HierarchyChild)),
            [">>child.Parent"] = "$this",
            [">>child.ZOrder"] = 0
        });

        loaderHelper.RequestedTypes.Should().Equal(
            loaderProvidesHelper ? [typeof(NonVisualComponent), typeof(LocalizableRoot), typeof(HierarchyChild)] : []);
        surfaceHelper.RequestedTypes.Should().BeEmpty();
    }

    // A design that is not localizable writes no hierarchy metadata, so neither the resource writer nor the
    // loader's multi-target helper is consulted.
    [WinFormsFact]
    public void Serialize_NonLocalizableDesign_WritesNoHierarchyTypeNames()
    {
        TargetFrameworkNameService loaderHelper = new();
        RecordingResourceService resources = new();
        using ServiceContainer services = new();
        services.AddService(typeof(IResourceService), resources);
        using DesignSurface surface = new(services);
        surface.BeginLoad(new HelperProvidingLoader(loaderHelper));
        Assert.True(surface.IsLoaded);
        IDesignerHost host = Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
        LocalizableRoot root = Assert.IsType<LocalizableRoot>(host.RootComponent);
        root.Localizable = false;
        HierarchyChild child = Assert.IsType<HierarchyChild>(host.CreateComponent(typeof(HierarchyChild), "child"));
        root.Controls.Add(child);
        host.CreateComponent(typeof(NonVisualComponent), "nonVisual");

        SerializeInSession(surface, root, child);

        resources.Writers.Should().BeEmpty();
        resources.RequestedCultures.Should().BeEmpty();
        loaderHelper.RequestedTypes.Should().BeEmpty();
    }

    private static void SerializeInSession(DesignSurface surface, params Control[] controls)
    {
        ControlCodeDomSerializer serializer = new();
        DesignerSerializationManager manager = new(surface);
        ((IDesignerSerializationManager)manager).AddSerializationProvider(new EmptyComponentSerializerProvider());
        using (manager.CreateSession())
        {
            foreach (Control control in controls)
            {
                serializer.Serialize(manager, control).Should().BeNull();
            }

            Assert.Empty(manager.Errors);
        }
    }

    /// <summary>
    ///  Completes a load with a localizable root and exposes an optional multi-target helper as a loader service.
    /// </summary>
    private sealed class HelperProvidingLoader(IMultitargetHelperService? helper) : DesignerLoader, IServiceProvider
    {
        public override void BeginLoad(IDesignerLoaderHost host)
        {
            host.CreateComponent(typeof(LocalizableRoot), "root");
            host.EndLoad(nameof(LocalizableRoot), successful: true, errorCollection: null);
        }

        public override void Dispose()
        {
        }

        public object? GetService(Type serviceType) => serviceType == typeof(IMultitargetHelperService) ? helper : null;
    }

    /// <summary>
    ///  Maps runtime types to deterministic .NET Framework assembly-qualified names and records each request.
    /// </summary>
    private sealed class TargetFrameworkNameService : IMultitargetHelperService
    {
        public List<Type> RequestedTypes { get; } = [];

        public static string GetTargetName(Type type)
            => $"{type.FullName}, TargetFrameworkAssembly, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089";

        public string GetAssemblyQualifiedName(Type type)
        {
            RequestedTypes.Add(type);
            return GetTargetName(type);
        }
    }

    /// <summary>
    ///  Supplies resource writers that keep every resource in memory.
    /// </summary>
    private sealed class RecordingResourceService : IResourceService
    {
        public List<CultureInfo> RequestedCultures { get; } = [];

        public List<RecordingResourceWriter> Writers { get; } = [];

        public IResourceReader? GetResourceReader(CultureInfo info) => null;

        public IResourceWriter GetResourceWriter(CultureInfo info)
        {
            RequestedCultures.Add(info);
            RecordingResourceWriter writer = new();
            Writers.Add(writer);
            return writer;
        }
    }

    /// <summary>
    ///  Records resources by name and fails if a name is written twice.
    /// </summary>
    private sealed class RecordingResourceWriter : IResourceWriter
    {
        public Dictionary<string, object?> Resources { get; } = [];

        public bool Closed { get; private set; }

        public void AddResource(string name, string? value) => Resources.Add(name, value);

        public void AddResource(string name, object? value) => Resources.Add(name, value);

        public void AddResource(string name, byte[]? value) => Resources.Add(name, value);

        public void Close() => Closed = true;

        public void Dispose() => Close();

        public void Generate()
        {
        }
    }

    /// <summary>
    ///  Replaces the component serializer so only the control hierarchy metadata is produced.
    /// </summary>
    private sealed class EmptyComponentSerializerProvider : IDesignerSerializationProvider
    {
        public object? GetSerializer(IDesignerSerializationManager manager, object? currentSerializer, Type? objectType, Type serializerType)
            => objectType == typeof(Component) && serializerType == typeof(CodeDomSerializer) ? EmptyComponentSerializer.Instance : null;
    }

    private sealed class EmptyComponentSerializer : CodeDomSerializer
    {
        public static EmptyComponentSerializer Instance { get; } = new();

        public override object? Serialize(IDesignerSerializationManager manager, object value) => null;
    }

    private sealed class HierarchyRootDesigner : ComponentDesigner, IRootDesigner
    {
        public ViewTechnology[] SupportedTechnologies => [ViewTechnology.Default];

        public object GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    [Designer(typeof(HierarchyRootDesigner), typeof(IRootDesigner))]
    private sealed class LocalizableRoot : Control
    {
        public bool Localizable { get; set; } = true;
    }

    [Designer(typeof(ComponentDesigner))]
    private sealed class HierarchyChild : Control
    {
    }

    [Designer(typeof(ComponentDesigner))]
    private sealed class NonVisualComponent : Component
    {
    }

    public class TestControl : Control
    {
        public bool SuspendLayoutCalled { get; private set; }
        public bool ResumeLayoutCalled { get; private set; }

        public new void SuspendLayout()
        {
            SuspendLayoutCalled = true;
            base.SuspendLayout();
        }

        public new void ResumeLayout(bool performLayout)
        {
            ResumeLayoutCalled = true;
            base.ResumeLayout(performLayout);
        }
    }
}
