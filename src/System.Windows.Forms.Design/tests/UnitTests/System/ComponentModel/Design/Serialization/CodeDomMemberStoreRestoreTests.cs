// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.Runtime.Serialization;
using Moq;
using static System.ComponentModel.Design.Serialization.CodeDomComponentSerializationService;

namespace System.ComponentModel.Design.Serialization.Tests;

/// <summary>
///  Verifies that member stores restore selected state and report failures through the serialization service.
/// </summary>
public class CodeDomMemberStoreRestoreTests
{
    private const string OwnerName = "owner";
    private const string ReferenceName = "referenced";
    private const string StoredNote = "stored design note";
    private const int StoredValue = 17;
    private const int ExistingValue = 42;

    [StaTheory]
    [InlineData(false, true, 0)]
    [InlineData(true, true, 0)]
    [InlineData(true, false, ExistingValue)]
    public void MemberStore_Restore_AppliesOnlySelectedState(bool deserializeTo, bool applyDefaults, int expectedResettable)
    {
        // A member patch can restore a value and design metadata without touching unselected state.
        // Disabling defaults suppresses only the selected reset.
        using DesignSurface sourceSurface = new();
        sourceSurface.BeginLoad(typeof(MemberStoreRoot));
        Assert.True(sourceSurface.IsLoaded);
        StoredComponent source = new() { Value = StoredValue, DesignNote = StoredNote };
        sourceSurface.ComponentContainer.Add(source, OwnerName);
        CodeDomComponentSerializationService service = new(sourceSurface);
        using SerializationStore store = service.CreateStore();

        service.SerializeMember(store, source, GetProperty(source, nameof(StoredComponent.Value)));
        service.SerializeMemberAbsolute(store, source, GetProperty(source, nameof(StoredComponent.Resettable)));
        service.SerializeMember(store, source, GetProperty(source, nameof(StoredComponent.DesignNote)));
        store.Close();
        Assert.Empty(store.Errors);
        AssertMemberState(store);

        using Container targetContainer = new();
        StoredComponent target = new() { Resettable = ExistingValue, Unselected = ExistingValue, DesignNote = "old note" };
        targetContainer.Add(target, OwnerName);

        if (deserializeTo)
        {
            service.DeserializeTo(store, targetContainer, validateRecycledTypes: true, applyDefaults);
        }
        else
        {
            Assert.Same(target, Assert.Single(service.Deserialize(store, targetContainer).Cast<object>()));
        }

        Assert.Empty(store.Errors);
        Assert.Same(target, Assert.Single(targetContainer.Components.Cast<IComponent>()));
        Assert.Equal(StoredValue, target.Value);
        Assert.Equal(StoredNote, target.DesignNote);
        Assert.Equal(expectedResettable, target.Resettable);
        Assert.Equal(ExistingValue, target.Unselected);
    }

    [StaTheory]
    [InlineData(null, true)]
    [InlineData(typeof(StoredComponent), true)]
    [InlineData(typeof(DerivedComponent), false)]
    [InlineData(typeof(DerivedComponent), true)]
    public void DeserializeTo_ReferencedComponent_CreatesOrRecyclesAccordingToTypeValidation(
        Type? recycledType, bool validateRecycledTypes)
    {
        // The selected reference must resolve to the named component in the destination.
        // Construction may create it or recycle it; exact type checking rejects a derived instance.
        using Container sourceContainer = new();
        StoredComponent referenced = new() { Value = StoredValue };
        StoredComponent source = new() { Reference = referenced };
        sourceContainer.Add(referenced, ReferenceName);
        sourceContainer.Add(source, OwnerName);
        CodeDomComponentSerializationService service = new();
        using SerializationStore store = service.CreateStore();
        // Register the member first so a missing reference must be resolved on demand.
        service.SerializeMember(store, source, GetProperty(source, nameof(StoredComponent.Reference)));
        service.Serialize(store, referenced);
        store.Close();
        Assert.Empty(store.Errors);

        using Container targetContainer = new();
        StoredComponent target = new();
        targetContainer.Add(target, OwnerName);
        using StoredComponent? recycled = recycledType is null
            ? null
            : Assert.IsAssignableFrom<StoredComponent>(Activator.CreateInstance(recycledType));
        if (recycled is not null)
        {
            recycled.Value = ExistingValue;
            targetContainer.Add(recycled, ReferenceName);
        }

        service.DeserializeTo(store, targetContainer, validateRecycledTypes, applyDefaults: false);

        Assert.Equal(2, targetContainer.Components.Count);
        Assert.Same(target, targetContainer.Components[OwnerName]);
        var restored = Assert.IsAssignableFrom<StoredComponent>(targetContainer.Components[ReferenceName]);
        Assert.Same(restored, target.Reference);
        Assert.NotSame(referenced, restored);
        if (recycled is null)
        {
            Assert.IsType<StoredComponent>(restored);
        }
        else
        {
            Assert.Same(recycled, restored);
        }

        if (validateRecycledTypes && recycled is DerivedComponent)
        {
            Assert.IsType<ArgumentException>(Assert.Single(store.Errors.Cast<object>()));
            Assert.Equal(ExistingValue, restored.Value);
        }
        else
        {
            Assert.Empty(store.Errors);
            Assert.Equal(StoredValue, restored.Value);
        }
    }

    [StaFact]
    public void DeserializeTo_MissingSelectedProperty_ReportsErrorAndRestoresOtherProperty()
    {
        // The new target type no longer has one selected property, but the other can still be restored.
        using Container sourceContainer = new();
        StoredComponent source = new() { Value = StoredValue, Unselected = StoredValue };
        sourceContainer.Add(source, OwnerName);
        CodeDomComponentSerializationService service = new();
        using SerializationStore store = service.CreateStore();
        service.SerializeMember(store, source, GetProperty(source, nameof(StoredComponent.Value)));
        service.SerializeMember(store, source, GetProperty(source, nameof(StoredComponent.Unselected)));
        store.Close();
        Assert.Empty(store.Errors);

        using Container targetContainer = new();
        MissingMemberComponent target = new() { Unselected = ExistingValue };
        targetContainer.Add(target, OwnerName);

        service.DeserializeTo(store, targetContainer, validateRecycledTypes: false, applyDefaults: false);

        var error = Assert.IsType<CodeDomSerializerException>(Assert.Single(store.Errors.Cast<object>()));
        Assert.Equal(SR.SerializerNoSuchProperty, error.HelpLink);
        Assert.Equal(
            string.Format(SR.SerializerNoSuchProperty, typeof(MissingMemberComponent).FullName, nameof(StoredComponent.Value)),
            error.Message);
        Assert.Same(target, Assert.Single(targetContainer.Components.Cast<IComponent>()));
        Assert.Equal(StoredValue, target.Unselected);
    }

    [StaFact]
    public void Deserialize_WithoutContainer_ReturnsNewComponentWithoutErrors()
    {
        // Restoring a component without a destination container creates an unsited instance.
        using StoredComponent source = new() { Value = StoredValue };
        CodeDomComponentSerializationService service = new();
        using SerializationStore store = service.CreateStore();
        service.Serialize(store, source);
        store.Close();
        Assert.Empty(store.Errors);

        using var restored = Assert.IsType<StoredComponent>(Assert.Single(service.Deserialize(store).Cast<object>()));

        Assert.Empty(store.Errors);
        Assert.NotSame(source, restored);
        Assert.Null(restored.Site);
        Assert.Equal(StoredValue, restored.Value);
    }

    [StaFact]
    public void Deserialize_ForeignStore_RejectsAllRestoreOverloads()
    {
        // Restore cannot consume a store from another serialization implementation.
        CodeDomComponentSerializationService service = new();
        using SerializationStore foreignStore = Mock.Of<SerializationStore>();
        using Container container = new();

        Assert.Throws<InvalidOperationException>(() => service.Deserialize(foreignStore));
        Assert.Throws<InvalidOperationException>(() => service.Deserialize(foreignStore, container));
        Assert.Throws<InvalidOperationException>(
            () => service.DeserializeTo(foreignStore, container, validateRecycledTypes: true, applyDefaults: true));
        Assert.Empty(container.Components);
    }

    private static PropertyDescriptor GetProperty(Component component, string name)
        => Assert.IsAssignableFrom<PropertyDescriptor>(TypeDescriptor.GetProperties(component)[name]);

    private static void AssertMemberState(SerializationStore store)
    {
        SerializationInfo info = new(store.GetType(), new FormatterConverter());
        Assert.IsAssignableFrom<ISerializable>(store).GetObjectData(info, default);
        var states = Assert.IsType<Dictionary<string, CodeDomComponentSerializationState>>(
            info.GetValue("State", typeof(Dictionary<string, CodeDomComponentSerializationState>)));
        var (name, state) = Assert.Single(states);
        Assert.Equal(OwnerName, name);

        var statements = Assert.IsType<CodeStatementCollection>(state.Code);
        var assignment = Assert.IsType<CodeAssignStatement>(Assert.Single(statements.Cast<CodeStatement>()));
        var property = Assert.IsType<CodePropertyReferenceExpression>(assignment.Left);
        Assert.Equal(OwnerName, Assert.IsType<CodeVariableReferenceExpression>(property.TargetObject).VariableName);
        Assert.Equal(nameof(StoredComponent.Value), property.PropertyName);
        Assert.Equal(StoredValue, Assert.IsType<int>(Assert.IsType<CodePrimitiveExpression>(assignment.Right).Value));

        Assert.NotNull(state.Properties);
        Assert.Equal(nameof(StoredComponent.Resettable), Assert.Single(state.Properties));
        Assert.NotNull(state.Resources);
        Assert.Equal(
            new KeyValuePair<string, object?>(nameof(StoredComponent.DesignNote), StoredNote),
            Assert.Single(state.Resources));
    }

    /// <summary>
    ///  Supplies ordinary, default-valued, design-only, and reference properties for member serialization.
    /// </summary>
    public class StoredComponent : Component
    {
        [DefaultValue(0)]
        public int Value { get; set; }

        [DefaultValue(0)]
        public int Resettable { get; set; }

        [DefaultValue(0)]
        public int Unselected { get; set; }

        [DesignOnly(true)]
        [DefaultValue(null)]
        public string? DesignNote { get; set; }

        [DefaultValue(null)]
        public StoredComponent? Reference { get; set; }
    }

    /// <summary>
    ///  Is assignable to the serialized type without matching it exactly.
    /// </summary>
    public sealed class DerivedComponent : StoredComponent;

    /// <summary>
    ///  Represents a replacement that lacks one of the stored properties.
    /// </summary>
    private sealed class MissingMemberComponent : Component
    {
        public int Unselected { get; set; }
    }

    /// <summary>
    ///  Provides the source container through a nonvisual designer host.
    /// </summary>
    [Designer(typeof(MemberStoreRootDesigner), typeof(IRootDesigner))]
    private sealed class MemberStoreRoot : Component;

    /// <summary>
    ///  Loads the source component without a visual design surface.
    /// </summary>
    private sealed class MemberStoreRootDesigner : ComponentDesigner, IRootDesigner
    {
        public ViewTechnology[] SupportedTechnologies => [ViewTechnology.Default];

        public object GetView(ViewTechnology technology) => throw new NotSupportedException();
    }
}
