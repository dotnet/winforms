// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Windows.Forms.Design.Tests.Mocks;
using Moq;

namespace System.ComponentModel.Design.Tests;

/// <summary>
///  Tests the textual defaults and default actions of a component designer.
/// </summary>
public class ComponentDesignerDefaultsTests
{
    [StaTheory]
    [InlineData(null, "NewComponent", "NewComponent")]
    [InlineData("", "NewComponent", "NewComponent")]
    [InlineData("Existing text", "NewComponent", "Existing text")]
    [InlineData(" ", "NewComponent", " ")]
    [InlineData("", null, null)]
    [InlineData(null, "", "")]
    public void InitializeNewComponent_WithTextDefault_UsesSiteNameOnlyForEmptyText(
        string? initialText, string? siteName, string? expectedText)
    {
        // A new component takes its site's name as its default text only when no text was supplied.
        var site = MockSite.CreateMockSiteWithDesignerHost(designerHost: null);
        site.SetupGet(s => s.Name).Returns(siteName);
        using TextDefaultComponent component = new() { Site = site.Object, Text = initialText };
        using ComponentDesigner designer = new();
        designer.Initialize(component);
        Assert.Equal(initialText, component.Text);

        designer.InitializeNewComponent(defaultValues: null);

        Assert.Equal(expectedText, component.Text);
    }

    [StaFact]
    public void InitializeNewComponent_WithoutSite_LeavesDefaultTextUnchanged()
    {
        // An unsited component has no name to use as its textual default.
        using TextDefaultComponent component = new() { Text = string.Empty };
        using ComponentDesigner designer = new();
        designer.Initialize(component);

        designer.InitializeNewComponent(defaultValues: null);

        Assert.Empty(component.Text);
    }

    [StaFact]
    public void InitializeNewComponent_WithoutDefaultProperty_LeavesTextUnset()
    {
        // A property named Text is not filled in unless the component declares it the default.
        using TextComponent component = new() { Site = MockSite.CreateMockSiteWithDesignerHost(designerHost: null).Object };
        using ComponentDesigner designer = new();
        designer.Initialize(component);

        designer.InitializeNewComponent(defaultValues: null);

        Assert.Null(component.Text);
    }

    [StaFact]
    public void InitializeNewComponent_WithNonStringDefaultProperty_LeavesValueUnchanged()
    {
        // An object-typed default property is not textual, even if its current value is an empty string.
        using ObjectDefaultComponent component = new()
        {
            Site = MockSite.CreateMockSiteWithDesignerHost(designerHost: null).Object,
            Value = string.Empty
        };
        using ComponentDesigner designer = new();
        designer.Initialize(component);

        designer.InitializeNewComponent(defaultValues: null);

        Assert.Equal(string.Empty, component.Value);
    }

    [StaFact]
    public void InitializeNewComponent_WithTextualDefaultDisabled_LeavesTextUnset()
    {
        // A designer that opts out does not fill in the textual default automatically.
        using TextDefaultComponent component = new() { Site = MockSite.CreateMockSiteWithDesignerHost(designerHost: null).Object };
        using TextDefaultDisabledDesigner designer = new();
        designer.Initialize(component);
        Assert.False(designer.LegacyInitializationCalled);

        designer.InitializeNewComponent(defaultValues: null);

        Assert.True(designer.LegacyInitializationCalled);
        Assert.Null(component.Text);
    }

    [StaFact]
    public void InitializeNewComponent_WithTextSetByLegacyHook_PreservesText()
    {
        // Text supplied by the legacy initialization hook takes precedence over the site name.
        const string LegacyText = "Text from legacy initialization";
        using TextDefaultComponent component = new() { Site = MockSite.CreateMockSiteWithDesignerHost(designerHost: null).Object };
        Mock<ComponentDesigner> mockDesigner = new() { CallBase = true };
#pragma warning disable CS0618 // Exercise the obsolete hook still called by InitializeNewComponent.
        mockDesigner.Setup(d => d.InitializeNonDefault()).Callback(() =>
        {
            Assert.Null(component.Text);
            component.Text = LegacyText;
        });
#pragma warning restore CS0618
        using ComponentDesigner designer = mockDesigner.Object;
        designer.Initialize(component);
        Assert.Null(component.Text);

        designer.InitializeNewComponent(defaultValues: null);

        Assert.Equal(LegacyText, component.Text);
    }

    [StaFact]
    public void InitializeNewComponent_WithObsoleteDefaultsOverride_AppliesSiteNameWithoutCallingOverride()
    {
        // Automatic textual defaults do not dispatch through the obsolete explicit defaults method.
        const string SiteName = "NewComponent";
        var site = MockSite.CreateMockSiteWithDesignerHost(designerHost: null);
        site.SetupGet(s => s.Name).Returns(SiteName);
        using TextDefaultComponent component = new() { Site = site.Object };
        Mock<ComponentDesigner> mockDesigner = new() { CallBase = true };
#pragma warning disable CS0618 // Simulate a designer override that does not apply the old defaults.
        mockDesigner.Setup(d => d.OnSetComponentDefaults());
#pragma warning restore CS0618
        using ComponentDesigner designer = mockDesigner.Object;
        designer.Initialize(component);

        designer.InitializeNewComponent(defaultValues: null);

        Assert.Equal(SiteName, component.Text);
#pragma warning disable CS0618 // Verify automatic initialization does not dispatch through the obsolete entry point.
        mockDesigner.Verify(d => d.OnSetComponentDefaults(), Times.Never());
#pragma warning restore CS0618
    }

    [StaFact]
    public void OnSetComponentDefaults_WithTextualDefaultDisabled_StillAppliesSiteName()
    {
        // An explicit call to the older API still sets the default even when automatic assignment is disabled.
        const string SiteName = "NewComponent";
        var site = MockSite.CreateMockSiteWithDesignerHost(designerHost: null);
        site.SetupGet(s => s.Name).Returns(SiteName);
        using TextDefaultComponent component = new() { Site = site.Object };
        using TextDefaultDisabledDesigner designer = new();
        designer.Initialize(component);

#pragma warning disable CS0618 // Exercise the legacy explicit defaults entry point.
        designer.OnSetComponentDefaults();
#pragma warning restore CS0618

        Assert.Equal(SiteName, component.Text);
    }

    [StaTheory]
    [InlineData(null)]
    [InlineData("ExistingHandler")]
    public void DoDefaultAction_WithoutDesignerHost_ShowsCodeForDefaultEvent(string? existingHandler)
    {
        // Without a host, skip a selected component with no default event and navigate to the declared default event.
        // Create any missing handler before navigation, but leave a compatible handler alone.
        string expectedHandler = existingHandler ?? "component_Activated";
        using Component withoutDefaultEvent = new();
        using EventComponent component = new() { Handler = existingHandler };
        var defaultEvent = TypeDescriptor.GetEvents(component)[nameof(EventComponent.Activated)];
        Assert.NotNull(defaultEvent);

        var handlerProperty = TypeDescriptor.GetProperties(component)[nameof(EventComponent.Handler)];
        Assert.NotNull(handlerProperty);

        Mock<IEventBindingService> bindings = new(MockBehavior.Strict);
        bindings.Setup(s => s.GetEventProperty(defaultEvent)).Returns(handlerProperty);
        if (existingHandler is null)
        {
            bindings.Setup(s => s.CreateUniqueMethodName(component, defaultEvent)).Returns(expectedHandler);
        }
        else
        {
            bindings.Setup(s => s.GetCompatibleMethods(defaultEvent)).Returns(new[] { existingHandler });
        }

        bindings.Setup(s => s.ShowCode(component, defaultEvent))
            .Callback(() => Assert.Equal(expectedHandler, component.Handler))
            .Returns(true);

        Mock<ISelectionService> selection = new(MockBehavior.Strict);
        selection.Setup(s => s.GetSelectedComponents()).Returns(new IComponent[] { withoutDefaultEvent, component });

        var site = MockSite.CreateMockSiteWithDesignerHost(designerHost: null);
        site.Setup(s => s.GetService(typeof(IEventBindingService))).Returns(bindings.Object);
        site.Setup(s => s.GetService(typeof(ISelectionService))).Returns(selection.Object);
        component.Site = site.Object;
        using ComponentDesigner designer = new();
        designer.Initialize(component);
        int initialSetCount = component.HandlerSetCount;

        designer.DoDefaultAction();

        Assert.Equal(expectedHandler, component.Handler);
        Assert.Equal(initialSetCount + (existingHandler is null ? 1 : 0), component.HandlerSetCount);
        bindings.VerifyAll();
        bindings.Verify(s => s.ShowCode(component, defaultEvent), Times.Once());
    }

    /// <summary>
    ///  A component with text that is not designated as its default property.
    /// </summary>
    private class TextComponent : Component
    {
        public string? Text { get; set; }
    }

    /// <summary>
    ///  A component whose default property is textual.
    /// </summary>
    [DefaultProperty(nameof(Text))]
    private sealed class TextDefaultComponent : TextComponent;

    /// <summary>
    ///  A component whose default property is declared as an object.
    /// </summary>
    [DefaultProperty(nameof(Value))]
    private sealed class ObjectDefaultComponent : Component
    {
        public object? Value { get; set; }
    }

    /// <summary>
    ///  A designer that opts out of automatic textual defaults.
    /// </summary>
    private sealed class TextDefaultDisabledDesigner : ComponentDesigner
    {
        public bool LegacyInitializationCalled { get; private set; }

        /// <inheritdoc/>
        protected override bool SetTextualDefaultProperty => false;

        /// <inheritdoc/>
        [Obsolete]
        public override void InitializeNonDefault() => LegacyInitializationCalled = true;
    }

    /// <summary>
    ///  A component with a declared default event and a property to hold its handler name.
    /// </summary>
    [DefaultEvent(nameof(Activated))]
    private sealed class EventComponent : Component
    {
        public event EventHandler Aborted
        {
            add { }
            remove { }
        }

        public event EventHandler Activated
        {
            add { }
            remove { }
        }

        public string? Handler
        {
            get;
            set
            {
                field = value;
                HandlerSetCount++;
            }
        }

        public int HandlerSetCount { get; private set; }
    }
}
