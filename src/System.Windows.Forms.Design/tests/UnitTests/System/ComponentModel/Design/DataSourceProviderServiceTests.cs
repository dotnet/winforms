// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Reflection;

namespace System.ComponentModel.Design.Tests;

public class DataSourceProviderServiceTests
{
    // Hosts such as Visual Studio publish their data source provider under a fixed service GUID, so the
    // abstract service type must keep the identifier that existing hosts register it with.
    [Fact]
    public void DataSourceProviderService_Guid_IsStableServiceIdentifier()
    {
        typeof(DataSourceProviderService).GUID.Should().Be(new Guid("ABE5C1F0-C96E-40c4-A22D-4A5CEC899BDC"));
    }

    // The data source types are extension points that only a host can implement: each is abstract with a
    // protected parameterless constructor, and every member a host supplies is abstract, with read-only
    // properties, so the framework never substitutes a default for the host's discovery or creation logic.
    [Theory]
    [InlineData(typeof(DataSourceProviderService), new[]
    {
        "get_SupportsAddNewDataSource", "get_SupportsConfigureDataSource", "GetDataSources", "InvokeAddNewDataSource",
        "InvokeConfigureDataSource", "AddDataSourceInstance", "NotifyDataSourceComponentAdded"
    })]
    [InlineData(typeof(DataSourceDescriptor), new[] { "get_Name", "get_Image", "get_TypeName", "get_IsDesignable" })]
    [InlineData(typeof(DataSourceGroup), new[] { "get_Name", "get_Image", "get_DataSources", "get_IsDefault" })]
    public void DataSourceExtensibilityType_HostImplementedMembers_AreAbstract(Type type, string[] expectedMembers)
    {
        type.IsAbstract.Should().BeTrue();
        type.IsPublic.Should().BeTrue();

        ConstructorInfo? constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, Type.EmptyTypes);
        constructor.Should().NotBeNull();
        constructor!.IsFamily.Should().BeTrue();

        MethodInfo[] declaredMembers = type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);
        foreach (string memberName in expectedMembers)
        {
            declaredMembers.Should().Contain(m => m.Name == memberName && m.IsAbstract, because: memberName);
            if (memberName.StartsWith("get_", StringComparison.Ordinal))
            {
                type.GetProperty(memberName[4..])!.CanWrite.Should().BeFalse(because: memberName);
            }
        }
    }

    // A host hands the design surface a parent service provider that publishes its data source provider under
    // the abstract service type. The designer host and every component sited on the surface resolve that same
    // provider, and its capability flags are read through the base type.
    [WinFormsFact]
    public void DataSourceProviderService_PublishedByHost_ResolvesForDesignerHostAndSitedComponents()
    {
        TestDataSourceProviderService provider = new(supportsAdd: true, supportsConfigure: false);
        using DesignSurface surface = CreateLoadedSurface(provider, out IDesignerHost host);
        IComponent component = host.CreateComponent(typeof(TestDataComponent), "dataComponent1");

        object? hostService = host.GetService(typeof(DataSourceProviderService));
        object? siteService = component.Site!.GetService(typeof(DataSourceProviderService));

        hostService.Should().BeSameAs(provider);
        siteService.Should().BeSameAs(provider);
        DataSourceProviderService service = (DataSourceProviderService)siteService!;
        service.SupportsAddNewDataSource.Should().BeTrue();
        service.SupportsConfigureDataSource.Should().BeFalse();
    }

    // Discovery: a caller consuming only the abstract types finds the default group and each descriptor's display
    // name, image, assembly-qualified type name and designability, as supplied by the host.
    [WinFormsFact]
    public void DataSourceProviderService_GetDataSources_ExposesDefaultGroupAndDescriptorMetadata()
    {
        using Bitmap projectImage = new(16, 16);
        using Bitmap otherImage = new(16, 16);
        using Bitmap componentImage = new(16, 16);
        using Bitmap objectImage = new(16, 16);
        TestDataSourceProviderService provider = new(supportsAdd: false, supportsConfigure: false);
        provider.AddGroup("Other", otherImage, isDefault: false);
        TestDataSourceGroup project = provider.AddGroup("Project", projectImage, isDefault: true);
        project.DataSources.Add(new TestDataSourceDescriptor("Customers", componentImage, typeof(TestDataComponent).AssemblyQualifiedName!, isDesignable: true));
        project.DataSources.Add(new TestDataSourceDescriptor("Order", objectImage, typeof(TestOrder).AssemblyQualifiedName!, isDesignable: false));

        DataSourceGroup[] groups = [.. ((DataSourceProviderService)provider).GetDataSources().Cast<DataSourceGroup>()];

        DataSourceGroup defaultGroup = groups.Should().ContainSingle(g => g.IsDefault).Subject;
        defaultGroup.Name.Should().Be("Project");
        defaultGroup.Image.Should().BeSameAs(projectImage);
        DataSourceGroup otherGroup = groups.Should().ContainSingle(g => !g.IsDefault).Subject;
        otherGroup.Name.Should().Be("Other");
        otherGroup.Image.Should().BeSameAs(otherImage);
        otherGroup.DataSources.Count.Should().Be(0);

        DataSourceDescriptor[] descriptors = [.. defaultGroup.DataSources.Cast<DataSourceDescriptor>()];
        DataSourceDescriptor designable = descriptors.Should().ContainSingle(d => d.Name == "Customers").Subject;
        designable.Image.Should().BeSameAs(componentImage);
        designable.IsDesignable.Should().BeTrue();
        Type.GetType(designable.TypeName, throwOnError: true).Should().Be(typeof(TestDataComponent));

        DataSourceDescriptor nonDesignable = descriptors.Should().ContainSingle(d => d.Name == "Order").Subject;
        nonDesignable.Image.Should().BeSameAs(objectImage);
        nonDesignable.IsDesignable.Should().BeFalse();
        Type.GetType(nonDesignable.TypeName, throwOnError: true).Should().Be(typeof(TestOrder));
    }

    // Creation: for a designable descriptor the provider asks the designer host to create the component, so the
    // instance it returns is sited in the host's container in design mode and announced through component change
    // events before the host reports it back to the provider.
    [WinFormsFact]
    public void DataSourceProviderService_AddDataSourceInstance_ReturnsComponentCreatedByHost()
    {
        using Bitmap image = new(16, 16);
        TestDataSourceProviderService provider = new(supportsAdd: false, supportsConfigure: false);
        TestDataSourceDescriptor descriptor = new("Customers", image, typeof(TestDataComponent).AssemblyQualifiedName!, isDesignable: true);
        using DesignSurface surface = CreateLoadedSurface(provider, out IDesignerHost host);
        IComponentChangeService changeService = (IComponentChangeService)host.GetService(typeof(IComponentChangeService))!;
        List<IComponent> added = [];
        changeService.ComponentAdded += (sender, e) => added.Add(e.Component!);
        DataSourceProviderService service = provider;

        object instance = service.AddDataSourceInstance(host, descriptor);

        TestDataComponent component = instance.Should().BeOfType<TestDataComponent>().Subject;
        component.Site.Should().NotBeNull();
        component.Site!.Container.Should().BeSameAs(host.Container);
        component.Site.DesignMode.Should().BeTrue();
        host.Container.Components.Cast<IComponent>().Should().Contain(component);
        added.Should().Equal(component);

        service.NotifyDataSourceComponentAdded(component);

        provider.NotifiedComponents.Should().Equal(component);
    }

    // Adding a data source: the call made through the abstract service reaches the host's wizard with the caller's
    // owner window and start position, and the group the wizard returns is handed back unchanged.
    [WinFormsTheory]
    [InlineData(FormStartPosition.CenterScreen)]
    [InlineData(FormStartPosition.CenterParent)]
    public void DataSourceProviderService_InvokeAddNewDataSource_ForwardsOwnerAndReturnsHostGroup(FormStartPosition startPosition)
    {
        using Bitmap image = new(16, 16);
        TestDataSourceProviderService provider = new(supportsAdd: true, supportsConfigure: false);
        TestDataSourceGroup newSources = new("New", image, isDefault: false);
        provider.AddResult = newSources;
        TestWindow owner = new();

        DataSourceGroup result = ((DataSourceProviderService)provider).InvokeAddNewDataSource(owner, startPosition);

        result.Should().BeSameAs(newSources);
        provider.AddRequests.Should().Equal((owner, startPosition));
    }

    // Configuring a data source: the call made through the abstract service reaches the host's configuration UI
    // with the owner window, start position and chosen descriptor, and the host's answer about whether the
    // source changed is returned to the caller.
    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void DataSourceProviderService_InvokeConfigureDataSource_ForwardsDescriptorAndReturnsHostResult(bool changed)
    {
        using Bitmap image = new(16, 16);
        TestDataSourceProviderService provider = new(supportsAdd: false, supportsConfigure: true) { ConfigureResult = changed };
        TestDataSourceDescriptor descriptor = new("Customers", image, typeof(TestDataComponent).AssemblyQualifiedName!, isDesignable: true);
        TestWindow owner = new();

        bool result = ((DataSourceProviderService)provider).InvokeConfigureDataSource(owner, FormStartPosition.CenterParent, descriptor);

        result.Should().Be(changed);
        provider.ConfigureRequests.Should().Equal((owner, FormStartPosition.CenterParent, (DataSourceDescriptor)descriptor));
    }

    private static DesignSurface CreateLoadedSurface(DataSourceProviderService provider, out IDesignerHost host)
    {
        DesignSurface surface = new(new HostServiceProvider(provider));
        try
        {
            surface.BeginLoad(typeof(TestRootComponent));
            surface.IsLoaded.Should().BeTrue(because: string.Join(Environment.NewLine, surface.LoadErrors.Cast<object>()));
            host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
            return surface;
        }
        catch
        {
            surface.Dispose();
            throw;
        }
    }

    // The host's own service provider; it does not own the data source provider it publishes.
    private sealed class HostServiceProvider(DataSourceProviderService provider) : IServiceProvider
    {
        public object? GetService(Type serviceType) => serviceType == typeof(DataSourceProviderService) ? provider : null;
    }

    // A host-style provider that keeps its groups, creates designable sources through the designer host, and records
    // the requests its wizards would otherwise handle, without any database or Visual Studio UI.
    private sealed class TestDataSourceProviderService(bool supportsAdd, bool supportsConfigure) : DataSourceProviderService
    {
        private readonly DataSourceGroupCollection _groups = new();

        public DataSourceGroup? AddResult { get; set; }

        public bool ConfigureResult { get; init; }

        public List<(IWin32Window Owner, FormStartPosition StartPosition)> AddRequests { get; } = [];

        public List<(IWin32Window Owner, FormStartPosition StartPosition, DataSourceDescriptor Descriptor)> ConfigureRequests { get; } = [];

        public List<object> NotifiedComponents { get; } = [];

        public override bool SupportsAddNewDataSource => supportsAdd;

        public override bool SupportsConfigureDataSource => supportsConfigure;

        public TestDataSourceGroup AddGroup(string name, Bitmap image, bool isDefault)
        {
            TestDataSourceGroup group = new(name, image, isDefault);
            _groups.Add(group);
            return group;
        }

        public override DataSourceGroupCollection GetDataSources() => _groups;

        public override DataSourceGroup InvokeAddNewDataSource(IWin32Window parentWindow, FormStartPosition startPosition)
        {
            AddRequests.Add((parentWindow, startPosition));
            return AddResult!;
        }

        public override bool InvokeConfigureDataSource(IWin32Window parentWindow, FormStartPosition startPosition, DataSourceDescriptor dataSourceDescriptor)
        {
            ConfigureRequests.Add((parentWindow, startPosition, dataSourceDescriptor));
            return ConfigureResult;
        }

        public override object AddDataSourceInstance(IDesignerHost host, DataSourceDescriptor dataSourceDescriptor) =>
            host.CreateComponent(Type.GetType(dataSourceDescriptor.TypeName, throwOnError: true)!);

        public override void NotifyDataSourceComponentAdded(object dsc) => NotifiedComponents.Add(dsc);
    }

    private sealed class TestDataSourceGroup(string name, Bitmap image, bool isDefault) : DataSourceGroup
    {
        public override string Name => name;

        public override Bitmap Image => image;

        public override DataSourceDescriptorCollection DataSources { get; } = new();

        public override bool IsDefault => isDefault;
    }

    private sealed class TestDataSourceDescriptor(string name, Bitmap image, string typeName, bool isDesignable) : DataSourceDescriptor
    {
        public override string Name => name;

        public override Bitmap Image => image;

        public override string TypeName => typeName;

        public override bool IsDesignable => isDesignable;
    }

    private sealed class TestWindow : IWin32Window
    {
        public IntPtr Handle => IntPtr.Zero;
    }

    private sealed class TestOrder
    {
        public int Id { get; set; }
    }

    private sealed class TestDataComponent : Component
    {
    }

    // A designable root with a minimal root designer. Unlike the Form designer, it installs no menu commands,
    // so loading the surface never queries the system clipboard.
    [Designer(typeof(TestRootDesigner), typeof(IRootDesigner))]
    private sealed class TestRootComponent : Component
    {
    }

    private sealed class TestRootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }
}
