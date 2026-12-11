// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.ComponentModel.Design.Tests;

/// <summary>
///  Tests the storage and fallback behavior of component designer shadow properties.
/// </summary>
public sealed class ComponentDesignerShadowPropertiesTests
{
    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShadowProperties_GetUnshadowedProperty_ReturnsCurrentComponentValue(bool hasUnrelatedShadow)
    {
        // Descriptor fallback reads the current value regardless of other stored shadows.
        using TestComponent component = new() { Value = "Runtime value" };
        using TestDesigner designer = new();
        designer.Initialize(component);
        const string propertyName = nameof(TestComponent.Value);

        if (hasUnrelatedShadow)
        {
            designer["DesignerOnlyValue"] = "Design value";
        }

        Assert.False(designer.Contains(propertyName));
        Assert.Equal("Runtime value", designer[propertyName]);

        component.Value = "Updated runtime value";

        Assert.Equal("Updated runtime value", designer[propertyName]);

        component.Value = null;

        Assert.Null(designer[propertyName]);
        Assert.False(designer.Contains(propertyName));
    }

    [StaTheory]
    [InlineData("Replacement shadow")]
    [InlineData(null)]
    public void ShadowProperties_SetComponentProperty_OverridesFallbackWithoutChangingComponent(string? shadowValue)
    {
        // A shadow takes precedence over a previously resolved descriptor, even if its value is null.
        using TestComponent component = new() { Value = "Runtime value" };
        using TestDesigner designer = new();
        designer.Initialize(component);
        const string propertyName = nameof(TestComponent.Value);
        Assert.Equal("Runtime value", designer[propertyName]);

        designer[propertyName] = "Initial shadow";

        Assert.True(designer.Contains(propertyName));
        Assert.Equal("Initial shadow", designer[propertyName]);
        Assert.Equal("Runtime value", component.Value);

        designer[propertyName] = shadowValue;

        Assert.True(designer.Contains(propertyName));
        Assert.Equal(shadowValue, designer[propertyName]);
        Assert.Equal("Runtime value", component.Value);
    }

    [StaFact]
    public void ShadowProperties_SetBeforeInitialize_KeepsEntriesIndependent()
    {
        // Designers can save multiple shadow values before a component is available.
        using TestComponent component = new() { Value = "Runtime value", Count = 42 };
        using TestDesigner designer = new();
        const string valueName = nameof(TestComponent.Value);
        const string countName = nameof(TestComponent.Count);

        designer[valueName] = "Initial shadow";
        designer[countName] = 1;

        Assert.Equal("Initial shadow", designer[valueName]);
        Assert.Equal(1, designer[countName]);

        designer.Initialize(component);

        Assert.Equal("Initial shadow", designer[valueName]);
        Assert.Equal(1, designer[countName]);

        designer[valueName] = "Replacement shadow";

        Assert.Equal("Replacement shadow", designer[valueName]);
        Assert.Equal(1, designer[countName]);
        Assert.Equal("Runtime value", component.Value);
        Assert.Equal(42, component.Count);
    }

    [StaTheory]
    [InlineData("Design value")]
    [InlineData(null)]
    public void ShadowProperties_MissingComponentProperty_CanBeStoredAsDesignerOnlyValue(string? shadowValue)
    {
        // An unknown name fails on read until it is explicitly stored, even as null.
        using TestComponent component = new();
        using TestDesigner designer = new();
        designer.Initialize(component);
        const string propertyName = "DesignerOnlyValue";

        Assert.False(designer.Contains(propertyName));
        Assert.Throws<ArgumentException>(nameof(propertyName), () => designer[propertyName]);
        Assert.False(designer.Contains(propertyName));

        designer[propertyName] = shadowValue;

        Assert.True(designer.Contains(propertyName));
        Assert.Equal(shadowValue, designer[propertyName]);

        const string otherPropertyName = "OtherDesignerOnlyValue";
        Assert.False(designer.Contains(otherPropertyName));
        Assert.Throws<ArgumentException>(() => designer[otherPropertyName]);
    }

    [StaFact]
    public void ShadowProperties_NullName_IsRejectedWhenCollectionHasEntries()
    {
        // A null name is not a valid key, even though a stored value can be null.
        using TestComponent component = new();
        using TestDesigner designer = new();
        designer.Initialize(component);
        designer[nameof(TestComponent.Value)] = "Design value";
        string? propertyName = null;

        Assert.Throws<ArgumentNullException>(nameof(propertyName), () => designer[propertyName!]);
        Assert.Throws<ArgumentNullException>(() => designer[propertyName!] = "Design value");
        Assert.Throws<ArgumentNullException>(() => designer.Contains(propertyName!));
    }

    /// <summary>
    ///  Provides a runtime property without a site or a native control.
    /// </summary>
    private sealed class TestComponent : Component
    {
        public int Count { get; set; }

        public string? Value { get; set; }
    }

    /// <summary>
    ///  Exposes the protected shadow collection operations to the tests.
    /// </summary>
    private sealed class TestDesigner : ComponentDesigner
    {
        public object? this[string propertyName]
        {
            get => ShadowProperties[propertyName];
            set => ShadowProperties[propertyName] = value;
        }

        public bool Contains(string propertyName)
            => ShadowProperties.Contains(propertyName);
    }
}
