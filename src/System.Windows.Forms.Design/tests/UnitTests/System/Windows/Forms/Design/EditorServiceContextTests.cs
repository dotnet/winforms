// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing.Design;
using Moq;

namespace System.Windows.Forms.Design.Tests;

public class EditorServiceContextTests : IDisposable
{
    private readonly TestComponent _component;
    private readonly TestComponentDesigner _designer;
    private readonly Mock<PropertyDescriptor> _mockPropertyDescriptor;
    private readonly Mock<UITypeEditor> _mockEditor;
    private readonly Mock<IContainer> _mockContainer;
    private readonly Mock<ISite> _mockSite;
    private readonly Mock<IComponentChangeService> _mockChangeService;
    private readonly Mock<IUIService> _mockUIService;
    private readonly Mock<Form> _mockDialog;

    public EditorServiceContextTests()
    {
        _component = new();
        _designer = new(_component);
        _mockPropertyDescriptor = new("Items", Array.Empty<Attribute>());
        _mockEditor = new();
        _mockContainer = new();
        _mockSite = new();
        _mockChangeService = new();
        _mockUIService = new();
        _mockDialog = new();

        // A disabled dialog makes any accidental local Form.ShowDialog call fail before a window is created.
        _mockDialog.Object.Enabled = false;
    }

    public void Dispose()
    {
        _designer.Dispose();
        _component.Dispose();
        _mockDialog.Object.Dispose();
    }

    [Fact]
    public void EditValue_ShouldUpdatePropertyValue_WhenEditorReturnsNewValue()
    {
        List<string> oldValue = new() { "Old" };
        List<string> newValue = new() { "New" };

        _mockPropertyDescriptor.Setup(p => p.GetValue(_component)).Returns(oldValue);
        _mockPropertyDescriptor.Setup(p => p.SetValue(_component, newValue));
        _mockPropertyDescriptor.Setup(p => p.PropertyType).Returns(typeof(List<string>));
        _mockPropertyDescriptor.Setup(p => p.Name).Returns("Items");
        _mockPropertyDescriptor.Setup(p => p.Attributes).Returns(new AttributeCollection(null));

        _mockEditor
            .Setup(e => e.EditValue(It.IsAny<ITypeDescriptorContext>(), It.IsAny<IServiceProvider>(), oldValue))
            .Returns(newValue);

        _mockPropertyDescriptor
            .Setup(p => p.GetEditor(typeof(UITypeEditor)))
            .Returns(_mockEditor.Object);

        TypeDescriptor.AddProvider(new TypeDescriptionProviderMock(_mockPropertyDescriptor.Object), _component);

        object? result = EditorServiceContext.EditValue(_designer, _component, "Items");

        result.Should().BeEquivalentTo(newValue);
        _mockPropertyDescriptor.Verify(p => p.SetValue(_component, newValue), Times.Once);
    }

    [Fact]
    public void EditValue_ShouldNotUpdatePropertyValue_WhenEditorReturnsSameValue()
    {
        List<string> list = new() { "Same" };
        _component.Items = list;

        _mockPropertyDescriptor.Setup(p => p.GetValue(_component)).Returns(list);
        _mockPropertyDescriptor.Setup(p => p.PropertyType).Returns(typeof(List<string>));
        _mockPropertyDescriptor.Setup(p => p.Name).Returns("Items");
        _mockPropertyDescriptor.Setup(p => p.Attributes).Returns(new AttributeCollection(null));

        _mockEditor
            .Setup(e => e.EditValue(It.IsAny<ITypeDescriptorContext>(), It.IsAny<IServiceProvider>(), list))
            .Returns(list);

        _mockPropertyDescriptor
            .Setup(p => p.GetEditor(typeof(UITypeEditor)))
            .Returns(_mockEditor.Object);

        TypeDescriptor.AddProvider(new TypeDescriptionProviderMock(_mockPropertyDescriptor.Object), _component);

        object? result = EditorServiceContext.EditValue(_designer, _component, "Items");

        result.Should().BeSameAs(list);
        _mockPropertyDescriptor.Verify(p => p.SetValue(It.IsAny<object>(), It.IsAny<object>()), Times.Never);
    }

    [Fact]
    public void Container_ShouldReturnNull_WhenComponentSiteIsNull()
    {
        EditorServiceContext context = new(_designer, _mockPropertyDescriptor.Object);

        using IContainer? container = ((ITypeDescriptorContext)context).Container;

        container.Should().BeNull();
    }

    [Fact]
    public void Container_ShouldReturnContainer_WhenComponentSiteHasContainer()
    {
        _mockSite.Setup(s => s.Container).Returns(_mockContainer.Object);
        _component.Site = _mockSite.Object;

        EditorServiceContext context = new(_designer, _mockPropertyDescriptor.Object);

        using IContainer? container = ((ITypeDescriptorContext)context).Container;

        container.Should().BeSameAs(_mockContainer.Object);
    }

    [Fact]
    public void OnComponentChanging_ShouldReturnTrue_WhenChangeServiceDoesNotThrow()
    {
        _mockSite.Setup(s => s.GetService(typeof(IComponentChangeService))).Returns(_mockChangeService.Object);
        _component.Site = _mockSite.Object;

        EditorServiceContext context = new(_designer, _mockPropertyDescriptor.Object);

        bool result = ((ITypeDescriptorContext)context).OnComponentChanging();

        result.Should().BeTrue();
        _mockChangeService.Verify(cs => cs.OnComponentChanging(_component, _mockPropertyDescriptor.Object), Times.Once);
    }

    [Fact]
    public void OnComponentChanging_ShouldReturnFalse_WhenChangeServiceThrowsCheckoutExceptionCanceled()
    {
        _mockChangeService
            .Setup(cs => cs.OnComponentChanging(It.IsAny<object>(), It.IsAny<PropertyDescriptor>()))
            .Throws(CheckoutException.Canceled);

        _mockSite.Setup(s => s.GetService(typeof(IComponentChangeService))).Returns(_mockChangeService.Object);
        _component.Site = _mockSite.Object;

        EditorServiceContext context = new(_designer, _mockPropertyDescriptor.Object);

        bool result = ((ITypeDescriptorContext)context).OnComponentChanging();

        result.Should().BeFalse();
        _mockChangeService.Verify(cs => cs.OnComponentChanging(_component, _mockPropertyDescriptor.Object), Times.Once);
    }

    // Scenario: When the component's site provides IUIService, ShowDialog hands the exact dialog to the host and returns
    // whatever DialogResult the host reports, without showing the dialog itself.
    [Theory]
    [InlineData(DialogResult.OK)]
    [InlineData(DialogResult.Cancel)]
    [InlineData(DialogResult.None)]
    [InlineData(DialogResult.Abort)]
    public void ShowDialog_ShouldUseIUIService_WhenAvailable(DialogResult hostResult)
    {
        _mockSite.Setup(s => s.GetService(typeof(IUIService))).Returns(_mockUIService.Object);
        _component.Site = _mockSite.Object;

        EditorServiceContext context = new(_designer, _mockPropertyDescriptor.Object);

        _mockUIService.Setup(s => s.ShowDialog(_mockDialog.Object)).Returns(hostResult);

        DialogResult result = ((IWindowsFormsEditorService)context).ShowDialog(_mockDialog.Object);

        result.Should().Be(hostResult);
        _mockUIService.Verify(s => s.ShowDialog(_mockDialog.Object), Times.Once);
        _mockUIService.Verify(s => s.ShowDialog(It.IsAny<Form>()), Times.Once);
        _mockDialog.Object.IsHandleCreated.Should().BeFalse();
        _mockDialog.Object.Visible.Should().BeFalse();
    }

    // Scenario: A failure inside the host's ShowDialog callback propagates to the editor that requested the dialog;
    // the context does not fall back to showing the dialog itself.
    [Fact]
    public void ShowDialog_HostShowDialogThrows_PropagatesWithoutShowingDialog()
    {
        InvalidOperationException failure = new("host failure");
        _mockSite.Setup(s => s.GetService(typeof(IUIService))).Returns(_mockUIService.Object);
        _component.Site = _mockSite.Object;
        _mockUIService.Setup(s => s.ShowDialog(_mockDialog.Object)).Throws(failure);

        EditorServiceContext context = new(_designer, _mockPropertyDescriptor.Object);

        Action action = () => ((IWindowsFormsEditorService)context).ShowDialog(_mockDialog.Object);

        action.Should().Throw<InvalidOperationException>().Which.Should().BeSameAs(failure);
        _mockDialog.Object.IsHandleCreated.Should().BeFalse();
    }

    // Scenario: Without a host IUIService, ShowDialog shows the dialog itself. The disabled dialog is rejected by
    // Form.ShowDialog before any window is created, which proves the local fallback was taken.
    [Fact]
    public void ShowDialog_NoUIService_FallsBackToFormShowDialog()
    {
        _mockSite.Setup(s => s.GetService(typeof(IUIService))).Returns((object?)null);
        _component.Site = _mockSite.Object;

        EditorServiceContext context = new(_designer, _mockPropertyDescriptor.Object);
        string disabledDialogMessage = Assert.Throws<InvalidOperationException>(() => _mockDialog.Object.ShowDialog()).Message;

        Action action = () => ((IWindowsFormsEditorService)context).ShowDialog(_mockDialog.Object);

        action.Should().Throw<InvalidOperationException>().Which.Message.Should().Be(disabledDialogMessage);
        _mockSite.Verify(s => s.GetService(typeof(IUIService)), Times.Once);
        _mockDialog.Object.IsHandleCreated.Should().BeFalse();
    }

    // Scenario: Requests for IUIService made through the context are answered by the component's site, so editors that
    // query the context directly see the same host service that ShowDialog uses.
    [Fact]
    public void GetService_IUIService_ReturnsSiteService()
    {
        _mockSite.Setup(s => s.GetService(typeof(IUIService))).Returns(_mockUIService.Object);
        _component.Site = _mockSite.Object;

        EditorServiceContext context = new(_designer, _mockPropertyDescriptor.Object);

        ((IServiceProvider)context).GetService(typeof(IUIService)).Should().BeSameAs(_mockUIService.Object);
        ((IServiceProvider)context).GetService(typeof(IWindowsFormsEditorService)).Should().BeSameAs(context);
    }

    private class TestComponent : Component
    {
        public List<string> Items { get; set; } = new();
    }

    private class TestComponentDesigner : ComponentDesigner
    {
        public TestComponentDesigner(IComponent component) => Initialize(component);
    }

    private class TypeDescriptionProviderMock : TypeDescriptionProvider
    {
        private readonly PropertyDescriptor _property;

        public TypeDescriptionProviderMock(PropertyDescriptor property) => _property = property;

        public override ICustomTypeDescriptor? GetTypeDescriptor(Type objectType, object? instance) => new TypeDescriptorStub(_property);

        private class TypeDescriptorStub : CustomTypeDescriptor
        {
            private readonly PropertyDescriptor _property;

            public TypeDescriptorStub(PropertyDescriptor property) => _property = property;

            public override PropertyDescriptorCollection GetProperties() => new PropertyDescriptorCollection([_property]);

            public override PropertyDescriptorCollection GetProperties(Attribute[]? attributes) => GetProperties();
        }
    }
}
