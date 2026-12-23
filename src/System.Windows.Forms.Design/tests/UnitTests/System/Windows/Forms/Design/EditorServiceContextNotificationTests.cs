// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing.Design;
using Moq;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Tests the editor service bridge without creating any controls or dialogs.
/// </summary>
public class EditorServiceContextNotificationTests
{
    // Scenario: An editor sees the designed component and exact edited property, and can resolve the same context as a service.
    [Fact]
    public void Context_ExposesDesignerComponentAndEditedProperty()
    {
        using Component component = new();
        using ComponentDesigner designer = new();
        designer.Initialize(component);
        PropertyDescriptor property = TypeDescriptor.GetProperties(component)[nameof(Component.Site)]!;

        ITypeDescriptorContext context = new EditorServiceContext(designer, property);

        Assert.Same(component, context.Instance);
        Assert.Same(property, context.PropertyDescriptor);
        Assert.Same(context, context.GetService(typeof(ITypeDescriptorContext)));
    }

    // Scenario: When an editor reports a change, the host is notified once with the exact component and member.
    [Fact]
    public void OnComponentChanged_ForwardsComponentAndProperty()
    {
        Mock<IComponentChangeService> changeService = new();
        using Component component = CreateSitedComponent(changeService.Object);
        using ComponentDesigner designer = new();
        designer.Initialize(component);
        PropertyDescriptor property = TypeDescriptor.GetProperties(component)[nameof(Component.Site)]!;
        ITypeDescriptorContext context = new EditorServiceContext(designer, property);

        context.OnComponentChanged();

        changeService.Verify(
            service => service.OnComponentChanged(
                component, It.Is<MemberDescriptor>(member => ReferenceEquals(member, property)), null, null),
            Times.Once());
        changeService.Verify(
            service => service.OnComponentChanged(
                It.IsAny<object>(), It.IsAny<MemberDescriptor>(), It.IsAny<object>(), It.IsAny<object>()),
            Times.Once());
    }

    // Scenario: A checkout failure other than cancellation reaches the editor instead of looking like a user veto.
    [Fact]
    public void OnComponentChanging_CheckoutFailure_Propagates()
    {
        Mock<IComponentChangeService> changeService = new();
        using Component component = CreateSitedComponent(changeService.Object);
        using ComponentDesigner designer = new();
        designer.Initialize(component);
        PropertyDescriptor property = TypeDescriptor.GetProperties(component)[nameof(Component.Site)]!;
        ITypeDescriptorContext context = new EditorServiceContext(designer, property);
        CheckoutException failure = new("Checkout failed.");
        changeService.Setup(service => service.OnComponentChanging(component, property)).Throws(failure);

        Assert.Same(failure, Assert.Throws<CheckoutException>(() => context.OnComponentChanging()));
    }

    // Scenario: An accepted edit hands the editor the bridge, writes the new value and notifies the host before and after the write.
    [Fact]
    public void EditValue_AcceptedEdit_WritesValueBetweenChangingAndChanged()
    {
        Mock<IComponentChangeService> changeService = new();
        using EditableComponent component = new() { Value = "original", ProposedValue = "edited" };
        component.Site = CreateSite(changeService.Object);
        using ComponentDesigner designer = new();
        List<string> calls = [];
        MemberDescriptor? changingMember = null;
        MemberDescriptor? changedMember = null;
        changeService
            .Setup(service => service.OnComponentChanging(component, It.Is<MemberDescriptor>(m => m.Name == nameof(EditableComponent.Value))))
            .Callback<object, MemberDescriptor?>((_, member) =>
            {
                changingMember = member;
                calls.Add($"changing:{component.Value}");
            });
        changeService
            .Setup(service => service.OnComponentChanged(
                component, It.Is<MemberDescriptor>(m => m.Name == nameof(EditableComponent.Value)), "original", "edited"))
            .Callback<object, MemberDescriptor?, object?, object?>((_, member, _, _) =>
            {
                changedMember = member;
                calls.Add($"changed:{component.Value}");
            });
        designer.Initialize(component);

        object? result = EditorServiceContext.EditValue(designer, component, nameof(EditableComponent.Value));

        Assert.Equal("edited", result);
        Assert.Equal("edited", component.Value);
        Assert.Equal(new[] { "changing:original", "changed:edited" }, calls);
        VerifySingleChangingCall(changeService);
        changeService.Verify(
            service => service.OnComponentChanged(
                It.IsAny<object>(), It.IsAny<MemberDescriptor>(), It.IsAny<object>(), It.IsAny<object>()),
            Times.Once());
        EditorServiceContext editorContext = Assert.IsType<EditorServiceContext>(component.EditorContext);
        Assert.Same(editorContext, component.EditorProvider);
        ITypeDescriptorContext typeDescriptorContext = editorContext;
        Assert.Same(component, typeDescriptorContext.Instance);
        Assert.NotNull(typeDescriptorContext.PropertyDescriptor);
        Assert.Same(typeDescriptorContext.PropertyDescriptor, changingMember);
        Assert.Same(typeDescriptorContext.PropertyDescriptor, changedMember);
    }

    // Scenario: When the host cancels checkout, the property write is vetoed end to end: the component keeps its value and no change is reported.
    [Fact]
    public void EditValue_CheckoutCanceled_DoesNotMutateComponent()
    {
        Mock<IComponentChangeService> changeService = new();
        using EditableComponent component = new() { Value = "original", ProposedValue = "edited" };
        component.Site = CreateSite(changeService.Object);
        using ComponentDesigner designer = new();
        designer.Initialize(component);
        changeService
            .Setup(service => service.OnComponentChanging(component, It.Is<MemberDescriptor>(m => m.Name == nameof(EditableComponent.Value))))
            .Throws(CheckoutException.Canceled);
        int setCountBeforeEdit = component.ValueSetCount;

        object? result = EditorServiceContext.EditValue(designer, component, nameof(EditableComponent.Value));

        Assert.Equal("edited", result);
        Assert.Equal("original", component.Value);
        Assert.Equal(setCountBeforeEdit, component.ValueSetCount);
        changeService.Verify(
            service => service.OnComponentChanging(component, It.Is<MemberDescriptor>(m => m.Name == nameof(EditableComponent.Value))),
            Times.Once());
        VerifySingleChangingCall(changeService);
        VerifyNoChangedCall(changeService);
    }

    // Scenario: When checkout fails for a reason other than cancellation during an edit, the bridge absorbs the failure and leaves the component unchanged.
    [Fact]
    public void EditValue_CheckoutFailure_IsAbsorbedAndDoesNotMutateComponent()
    {
        Mock<IComponentChangeService> changeService = new();
        using EditableComponent component = new() { Value = "original", ProposedValue = "edited" };
        component.Site = CreateSite(changeService.Object);
        using ComponentDesigner designer = new();
        designer.Initialize(component);
        changeService
            .Setup(service => service.OnComponentChanging(component, It.Is<MemberDescriptor>(m => m.Name == nameof(EditableComponent.Value))))
            .Throws(new CheckoutException("Checkout failed."));
        int setCountBeforeEdit = component.ValueSetCount;

        object? result = EditorServiceContext.EditValue(designer, component, nameof(EditableComponent.Value));

        Assert.Equal("edited", result);
        Assert.Equal("original", component.Value);
        Assert.Equal(setCountBeforeEdit, component.ValueSetCount);
        changeService.Verify(
            service => service.OnComponentChanging(component, It.Is<MemberDescriptor>(m => m.Name == nameof(EditableComponent.Value))),
            Times.Once());
        VerifySingleChangingCall(changeService);
        VerifyNoChangedCall(changeService);
    }

    private static void VerifySingleChangingCall(Mock<IComponentChangeService> changeService)
        => changeService.Verify(
            service => service.OnComponentChanging(It.IsAny<object>(), It.IsAny<MemberDescriptor>()),
            Times.Once());

    private static void VerifyNoChangedCall(Mock<IComponentChangeService> changeService)
        => changeService.Verify(
            service => service.OnComponentChanged(
                It.IsAny<object>(), It.IsAny<MemberDescriptor>(), It.IsAny<object>(), It.IsAny<object>()),
            Times.Never());

    private static Component CreateSitedComponent(IComponentChangeService changeService)
        => new() { Site = CreateSite(changeService) };

    private static ISite CreateSite(IComponentChangeService changeService)
    {
        Mock<ISite> site = new();
        site.Setup(service => service.GetService(typeof(IComponentChangeService))).Returns(changeService);

        return site.Object;
    }

    private sealed class EditableComponent : Component
    {
        private string? _value;

        [Editor(typeof(ProposingEditor), typeof(UITypeEditor))]
        public string? Value
        {
            get => _value;
            set
            {
                _value = value;
                ValueSetCount++;
            }
        }

        [Browsable(false)]
        public string? ProposedValue { get; set; }

        [Browsable(false)]
        public int ValueSetCount { get; private set; }

        [Browsable(false)]
        public ITypeDescriptorContext? EditorContext { get; set; }

        [Browsable(false)]
        public IServiceProvider? EditorProvider { get; set; }
    }

    // Records what the bridge passes to the editor and proposes a replacement value without showing UI.
    private sealed class ProposingEditor : UITypeEditor
    {
        public override object? EditValue(ITypeDescriptorContext? context, IServiceProvider provider, object? value)
        {
            EditableComponent component = (EditableComponent)context!.Instance!;
            component.EditorContext = context;
            component.EditorProvider = provider;
            return component.ProposedValue;
        }
    }
}
