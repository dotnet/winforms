// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.Reflection;
using Moq;

namespace System.Windows.Forms.Design.Tests;

public class DesignerExtendersTests
{
    [Fact]
    public void Dispose_RemovesExtenderProviders()
    {
        Mock<IExtenderProviderService> extenderServiceMock = new();
        DesignerExtenders designerExtenders = new(extenderServiceMock.Object);

        IExtenderProvider[] providers = designerExtenders.TestAccessor.Dynamic._providers;
        IExtenderProviderService extenderService = designerExtenders.TestAccessor.Dynamic._extenderService;

        providers.Should().NotBeNull();
        extenderService.Should().NotBeNull();

        designerExtenders.Dispose();
        extenderServiceMock.Verify(s => s.RemoveExtenderProvider(It.IsAny<IExtenderProvider>()), Times.Exactly(2));
        designerExtenders.Invoking(d => d.Dispose()).Should().NotThrow();

        providers = designerExtenders.TestAccessor.Dynamic._providers;
        extenderService = designerExtenders.TestAccessor.Dynamic._extenderService;

        providers.Should().BeNull();
        extenderService.Should().BeNull();
    }

    [WinFormsFact]
    public void NameProperty_SetValue_RenamesSiteWithChangeNotifications()
    {
        // Editing the design-only Name property renames the site and announces the edit as a component change
        // that brackets the rename, so undo and the property grid observe the old and new names.
        using InheritanceDesignSurface context = new();
        InheritanceTestComponent component = context.Add("oldName");
        List<string> events = context.RecordChanges();

        PropertyDescriptor name = GetNameProperty(component);
        name.IsReadOnly.Should().BeFalse();
        name.SerializationVisibility.Should().Be(DesignerSerializationVisibility.Hidden);
        name.Category.Should().Be("Design");
        name.Attributes[typeof(ParenthesizePropertyNameAttribute)].Should().Be(new ParenthesizePropertyNameAttribute(true));
        name.Attributes[typeof(MergablePropertyAttribute)].Should().Be(MergablePropertyAttribute.No);
        name.GetValue(component).Should().Be("oldName");

        name.SetValue(component, "newName");

        component.Site!.Name.Should().Be("newName");
        name.GetValue(component).Should().Be("newName");
        context.Host.Container.Components["newName"].Should().BeSameAs(component);
        context.Host.Container.Components["oldName"].Should().BeNull();
        events.Should().Equal(
            "Changing:oldName:Name",
            "Rename:newName:oldName->newName",
            "Changed:newName:Name:oldName->newName");
    }

    [WinFormsFact]
    public void NameProperty_CheckoutCanceled_LeavesNameUnchanged()
    {
        // When source control refuses the checkout, the rename is silently abandoned: the name stays and no
        // rename or completed change is announced.
        using InheritanceDesignSurface context = new();
        InheritanceTestComponent component = context.Add("oldName");
        List<string> events = context.RecordChanges();
        context.ChangeService.ComponentChanging += (sender, e) => throw CheckoutException.Canceled;

        PropertyDescriptor name = GetNameProperty(component);
        name.SetValue(component, "newName");

        component.Site!.Name.Should().Be("oldName");
        context.Host.Container.Components["oldName"].Should().BeSameAs(component);
        context.Host.Container.Components["newName"].Should().BeNull();
        events.Should().Equal("Changing:oldName:Name");
    }

    [WinFormsFact]
    public void NameProperty_CheckoutFailed_PropagatesAndLeavesNameUnchanged()
    {
        // A checkout failure other than cancellation surfaces to the caller and leaves the name unchanged.
        using InheritanceDesignSurface context = new();
        InheritanceTestComponent component = context.Add("oldName");
        List<string> events = context.RecordChanges();
        CheckoutException failure = new("Checkout failed.");
        context.ChangeService.ComponentChanging += (sender, e) => throw failure;

        PropertyDescriptor name = GetNameProperty(component);
        name.Invoking(n => n.SetValue(component, "newName")).Should().Throw<CheckoutException>().Which.Should().BeSameAs(failure);

        component.Site!.Name.Should().Be("oldName");
        context.Host.Container.Components["newName"].Should().BeNull();
        events.Should().Equal("Changing:oldName:Name");
    }

    [WinFormsTheory]
    [InlineData("otherName", typeof(InvalidOperationException))]
    [InlineData("invalid name", typeof(ArgumentException))]
    public void NameProperty_RejectedName_LeavesNameUnchanged(string newName, Type expectedException)
    {
        // Duplicate names and names rejected by the name creation service fail the edit after it has been
        // announced as changing, but the site keeps its name and no rename or completed change is raised.
        using InheritanceDesignSurface context = new();
        InheritanceTestComponent component = context.Add("oldName");
        context.Add("otherName");
        List<string> events = context.RecordChanges();

        PropertyDescriptor name = GetNameProperty(component);
        name.Invoking(n => n.SetValue(component, newName)).Should().Throw<TargetInvocationException>()
            .Which.InnerException.Should().BeOfType(expectedException);

        component.Site!.Name.Should().Be("oldName");
        context.Host.Container.Components["oldName"].Should().BeSameAs(component);
        context.Host.Container.Components["otherName"].Should().NotBeSameAs(component);
        events.Should().Equal("Changing:oldName:Name");
    }

    [WinFormsTheory]
    [InlineData(InheritanceLevel.NotInherited, false)]
    [InlineData(InheritanceLevel.Inherited, true)]
    [InlineData(InheritanceLevel.InheritedReadOnly, true)]
    public void NameProperty_InheritedComponent_IsReadOnly(InheritanceLevel level, bool expectedReadOnly)
    {
        // Components inherited from a base designer keep the name the base class gave them, so their Name
        // property is read-only, while components added in this designer can be renamed.
        using InheritanceDesignSurface context = new();
        InheritanceTestComponent component = context.Add("component", new InheritanceAttribute(level));

        PropertyDescriptor name = GetNameProperty(component);

        name.IsReadOnly.Should().Be(expectedReadOnly);
        name.GetValue(component).Should().Be("component");
    }

    [WinFormsTheory]
    [InlineData(InheritanceLevel.NotInherited, false)]
    [InlineData(InheritanceLevel.Inherited, false)]
    [InlineData(InheritanceLevel.InheritedReadOnly, true)]
    public void NameProperty_Root_IsWritableUnlessPrivatelyInherited(InheritanceLevel level, bool expectedReadOnly)
    {
        // The root component can be renamed even though it is reported as inherited; only a privately
        // inherited root, whose designer locks every property, keeps its name.
        using InheritanceDesignSurface context = new(new InheritanceAttribute(level));
        IComponent root = context.Host.RootComponent;
        List<string> events = context.RecordChanges();

        PropertyDescriptor name = GetNameProperty(root);
        name.IsReadOnly.Should().Be(expectedReadOnly);
        if (expectedReadOnly)
        {
            return;
        }

        name.SetValue(root, "renamedRoot");

        root.Site!.Name.Should().Be("renamedRoot");
        events.Should().Equal(
            "Changing:root:Name",
            "Rename:renamedRoot:root->renamedRoot",
            "Changed:renamedRoot:Name:root->renamedRoot");
    }

    [WinFormsFact]
    public void NameProviders_WithoutSite_ReturnNullAndIgnoreRename()
    {
        // Without a site there is no name to read or change, so the providers report no name and a rename is
        // a harmless no-op rather than an exception.
        Mock<IExtenderProviderService> extenderServiceMock = new();
        List<IExtenderProvider> providers = [];
        extenderServiceMock
            .Setup(s => s.AddExtenderProvider(It.IsAny<IExtenderProvider>()))
            .Callback<IExtenderProvider>(providers.Add);
        DesignerExtenders designerExtenders = new(extenderServiceMock.Object);
        using Component component = new();

        try
        {
            providers.Should().HaveCount(2);
            providers[0].CanExtend(component).Should().BeTrue();
            providers[1].CanExtend(component).Should().BeFalse();

            foreach (IExtenderProvider provider in providers)
            {
                GetName(provider, component).Should().BeNull();
                SetName(provider, component, "newName");
                component.Site.Should().BeNull();
            }
        }
        finally
        {
            designerExtenders.Dispose();
        }
    }

    [WinFormsFact]
    public void NameProviders_WithoutDesignerHost_DoNotTreatComponentAsRoot()
    {
        // A site that does not offer a designer host has no root component, so the component is treated as an
        // ordinary non-inherited component and the missing host is not remembered for later queries.
        Mock<IExtenderProviderService> extenderServiceMock = new();
        List<IExtenderProvider> providers = [];
        extenderServiceMock
            .Setup(s => s.AddExtenderProvider(It.IsAny<IExtenderProvider>()))
            .Callback<IExtenderProvider>(providers.Add);
        DesignerExtenders designerExtenders = new(extenderServiceMock.Object);
        using Container container = new();
        using Component hostless = new();
        container.Add(hostless, "hostless");
        using InheritanceDesignSurface context = new(new InheritanceAttribute(InheritanceLevel.Inherited));
        IComponent root = context.Host.RootComponent;

        try
        {
            IExtenderProvider nameProvider = providers[0];
            IExtenderProvider inheritedNameProvider = providers[1];
            nameProvider.CanExtend(hostless).Should().BeTrue();
            inheritedNameProvider.CanExtend(hostless).Should().BeFalse();
            GetName(nameProvider, hostless).Should().Be("hostless");

            // The inherited root is still recognized once a site with a designer host is queried.
            nameProvider.CanExtend(root).Should().BeTrue();
            inheritedNameProvider.CanExtend(root).Should().BeFalse();
        }
        finally
        {
            designerExtenders.Dispose();
        }
    }

    private static string? GetName(IExtenderProvider provider, IComponent component)
        => (string?)provider.GetType().GetMethod("GetName")!.Invoke(provider, [component]);

    private static void SetName(IExtenderProvider provider, IComponent component, string name)
        => provider.GetType().GetMethod("SetName")!.Invoke(provider, [component, name]);

    private static PropertyDescriptor GetNameProperty(IComponent component)
    {
        PropertyDescriptor? name = TypeDescriptor.GetProperties(component)["Name"];
        name.Should().NotBeNull();
        return name!;
    }
}
