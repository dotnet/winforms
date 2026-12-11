// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.Reflection;
using System.Windows.Forms.Design.Tests.Mocks;
using Moq;

namespace System.ComponentModel.Design.Tests;

/// <summary>
///  Tests the boundary between the unsupported base existing-component initialization and the obsolete
///  legacy initialization hooks of <see cref="ComponentDesigner"/>.
/// </summary>
public class ComponentDesignerExistingComponentTests
{
    public static IEnumerable<TheoryDataRow<Hashtable?, bool>> DefaultValues_TestData()
    {
        foreach (bool throughInterface in new[] { false, true })
        {
            yield return new(null, throughInterface);
            yield return new(new Hashtable(), throughInterface);
            yield return new(new Hashtable { ["Text"] = "Suggested", ["Other"] = 42 }, throughInterface);
        }
    }

    [StaTheory]
    [MemberData(nameof(DefaultValues_TestData))]
    public void InitializeExistingComponent_InitializedDesigner_ThrowsWithoutTouchingComponentOrServices(
        Hashtable? defaultValues, bool throughInterface)
    {
        // The base designer does not support existing-component initialization. Whether called directly or through
        // IComponentInitializer (as designer infrastructure does), a fully initialized, sited designer must fail
        // before applying defaults, running the legacy hook, contacting services or detaching the component.
        Hashtable? originalValues = defaultValues is null ? null : new Hashtable(defaultValues);
        Mock<IComponentChangeService> changeService = new();
        Mock<ISite> site = CreateSite(changeService);
        using TextDefaultComponent component = new() { Site = site.Object, Text = string.Empty };
        using LegacyHookDesigner designer = new();
        designer.Initialize(component);
        site.Invocations.Clear();
        changeService.Invocations.Clear();

        NotImplementedException exception = Assert.Throws<NotImplementedException>(() =>
        {
            if (throughInterface)
            {
                ((IComponentInitializer)designer).InitializeExistingComponent(defaultValues);
            }
            else
            {
                designer.InitializeExistingComponent(defaultValues);
            }
        });

        Assert.Equal(SR.NotImplementedByDesign, exception.Message);
        Assert.Equal(string.Empty, component.Text);
        Assert.Same(site.Object, component.Site);
        Assert.Equal(0, designer.LegacyHookCallCount);
        Assert.Same(component, designer.Component);
        Assert.Empty(site.Invocations);
        Assert.Empty(changeService.Invocations);
        if (originalValues is not null)
        {
            Assert.Equal(originalValues.Count, defaultValues!.Count);
            foreach (DictionaryEntry entry in originalValues)
            {
                Assert.Equal(entry.Value, defaultValues[entry.Key]);
            }
        }
    }

#pragma warning disable CS0618 // Exercise the obsolete legacy hook.
    [StaFact]
    public void InitializeNonDefault_SitedComponentWithEmptyText_LeavesComponentAndServicesUntouched()
    {
        // The obsolete base hook is an empty compatibility stub: unlike the textual-default path it does not
        // fill an empty default property from the site name, and repeated calls remain harmless.
        Mock<IComponentChangeService> changeService = new();
        Mock<ISite> site = CreateSite(changeService);
        using TextDefaultComponent component = new() { Site = site.Object, Text = string.Empty };
        using ComponentDesigner designer = new();
        designer.Initialize(component);
        site.Invocations.Clear();
        changeService.Invocations.Clear();

        designer.InitializeNonDefault();
        designer.InitializeNonDefault();

        Assert.Equal(string.Empty, component.Text);
        Assert.Same(site.Object, component.Site);
        Assert.Same(component, designer.Component);
        Assert.Empty(site.Invocations);
        Assert.Empty(changeService.Invocations);
    }
#pragma warning restore CS0618

    [Theory]
    [InlineData(nameof(ComponentDesigner.InitializeNonDefault),
        "This method has been deprecated. Use InitializeExistingComponent instead.  https://go.microsoft.com/fwlink/?linkid=14202")]
    [InlineData(nameof(ComponentDesigner.OnSetComponentDefaults),
        "This method has been deprecated. Use InitializeNewComponent instead.  https://go.microsoft.com/fwlink/?linkid=14202")]
    public void LegacyInitializationHook_IsObsoleteWarningPointingToReplacement(string methodName, string expectedMessage)
    {
        // The legacy hooks stay overridable for compatibility but warn callers toward their replacement API.
        MethodInfo method = typeof(ComponentDesigner).GetMethod(methodName, Type.EmptyTypes)!;
        ObsoleteAttribute? obsolete = method.GetCustomAttribute<ObsoleteAttribute>();

        Assert.True(method.IsPublic);
        Assert.True(method.IsVirtual);
        Assert.Equal(typeof(void), method.ReturnType);
        Assert.NotNull(obsolete);
        Assert.Equal(expectedMessage, obsolete.Message);
        Assert.False(obsolete.IsError);
        Assert.Null(obsolete.DiagnosticId);
    }

    [Theory]
    [InlineData(nameof(ComponentDesigner.InitializeExistingComponent))]
    [InlineData(nameof(ComponentDesigner.InitializeNewComponent))]
    public void ReplacementInitializer_IsNotObsoleteAndAcceptsNullableDefaultValues(string methodName)
    {
        // The replacement entry points named by the obsolete messages are not themselves obsolete and accept
        // an optional (nullable) dictionary of default values.
        MethodInfo method = typeof(ComponentDesigner).GetMethod(methodName, [typeof(IDictionary)])!;
        ParameterInfo parameter = Assert.Single(method.GetParameters());

        Assert.True(method.IsPublic);
        Assert.True(method.IsVirtual);
        Assert.Null(method.GetCustomAttribute<ObsoleteAttribute>());
        Assert.Equal("defaultValues", parameter.Name);
        Assert.Equal(NullabilityState.Nullable, new NullabilityInfoContext().Create(parameter).WriteState);
    }

    private static Mock<ISite> CreateSite(Mock<IComponentChangeService> changeService)
    {
        Mock<ISite> site = MockSite.CreateMockSiteWithDesignerHost(designerHost: null);
        site.Setup(s => s.GetService(typeof(IComponentChangeService))).Returns(changeService.Object);
        return site;
    }

    private sealed class LegacyHookDesigner : ComponentDesigner
    {
        public int LegacyHookCallCount { get; private set; }

        [Obsolete("Test override of an obsolete hook.")]
        public override void InitializeNonDefault() => LegacyHookCallCount++;
    }

    [DefaultProperty(nameof(Text))]
    private sealed class TextDefaultComponent : Component
    {
        public string? Text { get; set; }
    }
}
