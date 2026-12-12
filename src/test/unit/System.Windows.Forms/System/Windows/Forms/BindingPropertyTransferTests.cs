// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests property binding attachment and directional value transfers.
/// </summary>
public class BindingPropertyTransferTests
{
    [WinFormsFact]
    public void Binding_AddToCreatedControl_AttachesAndPushesInitialValue()
    {
        // A binding added to a created control with a binding context becomes active,
        // is attached to the control and copies the source value into the control.
        using BindableControl control = CreateBoundControl();
        Person source = new() { Age = 42 };

        Binding binding = control.DataBindings.Add(nameof(BindableControl.Value), source, nameof(Person.Age));

        Assert.True(binding.IsBinding);
        Assert.Same(control, binding.BindableComponent);
        Assert.Same(control, binding.Control);
        Assert.Same(control.BindingContext![source], binding.BindingManagerBase);
        Assert.Equal(42, control.Value);
        Assert.Equal(42, source.Age);
    }

    [WinFormsFact]
    public void Binding_AddBeforeControlCreated_TransfersWhenControlIsCreated()
    {
        // A binding on a control without a handle stays inactive and does not touch the
        // control until the control is created, at which point the binding context inherited
        // from its parent activates it and the initial value flows in.
        using Control parent = new() { BindingContext = new BindingContext() };
        using BindableControl control = new();
        parent.Controls.Add(control);
        Person source = new() { Age = 7 };

        Binding binding = control.DataBindings.Add(nameof(BindableControl.Value), source, nameof(Person.Age));

        Assert.False(control.IsHandleCreated);
        Assert.False(control.Created);
        Assert.False(binding.IsBinding);
        Assert.Equal(0, control.Value);

        control.CreateControl();

        Assert.True(control.Created);
        Assert.True(binding.IsBinding);
        Assert.Equal(7, control.Value);
    }

    [WinFormsFact]
    public void Binding_AddWithoutBindingContext_DoesNotTransferUntilContextAssigned()
    {
        // A created control without a binding context cannot resolve a binding manager,
        // so the binding stays inactive until a context is assigned.
        using BindableControl control = new();
        control.CreateControl();
        Person source = new() { Age = 5 };

        Binding binding = control.DataBindings.Add(nameof(BindableControl.Value), source, nameof(Person.Age));

        Assert.False(binding.IsBinding);
        Assert.Null(binding.BindingManagerBase);
        Assert.Equal(0, control.Value);

        control.BindingContext = new BindingContext();

        Assert.True(binding.IsBinding);
        Assert.NotNull(binding.BindingManagerBase);
        Assert.Equal(5, control.Value);
    }

    [WinFormsTheory]
    [InlineData("value")]
    [InlineData("VALUE")]
    public void Binding_PropertyNameDifferentCase_BindsToMatchingProperty(string propertyName)
    {
        // Control property names are matched case-insensitively, and the binding keeps
        // the name it was given.
        using BindableControl control = CreateBoundControl();
        Person source = new() { Age = 3 };

        Binding binding = control.DataBindings.Add(propertyName, source, nameof(Person.Age));

        Assert.True(binding.IsBinding);
        Assert.Equal(propertyName, binding.PropertyName);
        Assert.Equal(3, control.Value);
    }

    [WinFormsFact]
    public void Binding_AddInvalidDataMember_ThrowsAndLeavesCollectionUnchanged()
    {
        // When the source does not expose the requested member, adding the binding to an
        // active control fails, the binding is not added and nothing is transferred.
        // Source-member validation currently leaves the owner and manager assigned.
        using BindableControl control = CreateBoundControl();
        Person source = new() { Age = 4 };
        Binding binding = new(nameof(BindableControl.Value), source, "NoSuchMember");

        Assert.Throws<ArgumentException>("dataMember", () => control.DataBindings.Add(binding));

        Assert.Empty(control.DataBindings);
        Assert.False(binding.IsBinding);
        Assert.Same(control, binding.BindableComponent);
        Assert.Same(control.BindingContext![source], binding.BindingManagerBase);
        Assert.Equal(0, control.Value);
    }

    [WinFormsFact]
    public void Binding_AddInvalidPropertyName_LeavesCollectionAndControlUnchanged()
    {
        // A binding to a property that the control does not have is rejected, nothing is
        // transferred and the rejected binding is not attached.
        using BindableControl control = CreateBoundControl();
        Person source = new() { Age = 9 };
        Binding binding = new("NoSuchProperty", source, nameof(Person.Age));

        Assert.Throws<ArgumentException>("PropertyName", () => control.DataBindings.Add(binding));

        Assert.Empty(control.DataBindings);
        Assert.Null(binding.BindableComponent);
        Assert.False(binding.IsBinding);
        Assert.Equal(0, control.Value);
    }

    [WinFormsFact]
    public void Binding_AddToReadOnlyProperty_Throws()
    {
        // A read-only control property cannot receive values from the source, so binding
        // to it with the default control update policy is rejected.
        using BindableControl control = CreateBoundControl();
        Binding binding = new(nameof(BindableControl.ReadOnlyValue), new Person(), nameof(Person.Age));

        Assert.Throws<ArgumentException>("PropertyName", () => control.DataBindings.Add(binding));

        Assert.Empty(control.DataBindings);
        Assert.Null(binding.BindableComponent);
    }

    [WinFormsFact]
    public void Binding_AddToReadOnlyPropertyWithControlUpdateModeNever_PullsControlValue()
    {
        // With a never-update control policy, a read-only control property is a valid
        // binding target and its value initially flows into the source instead.
        using BindableControl control = CreateBoundControl();
        Person source = new() { Age = 1 };
        Binding binding = new(nameof(BindableControl.ReadOnlyValue), source, nameof(Person.Age))
        {
            ControlUpdateMode = ControlUpdateMode.Never
        };

        control.DataBindings.Add(binding);

        Assert.True(binding.IsBinding);
        Assert.Same(binding, Assert.Single(control.DataBindings));
        Assert.Equal(BindableControl.ReadOnlyValueConstant, source.Age);
    }

    [WinFormsFact]
    public void Binding_AddDuplicatePropertyToActiveControl_KeepsOriginalBindingActive()
    {
        // A second binding to an already bound control property is rejected without
        // detaching or disabling the original binding.
        using BindableControl control = CreateBoundControl();
        Person source = new() { Age = 10 };
        Person otherSource = new() { Age = 20 };
        Binding original = control.DataBindings.Add(nameof(BindableControl.Value), source, nameof(Person.Age));
        Binding duplicate = new(nameof(BindableControl.Value), otherSource, nameof(Person.Age));

        Assert.Throws<ArgumentException>("binding", () => control.DataBindings.Add(duplicate));

        Assert.Same(original, Assert.Single(control.DataBindings));
        Assert.Null(duplicate.BindableComponent);
        Assert.False(duplicate.IsBinding);
        Assert.True(original.IsBinding);
        Assert.Equal(10, control.Value);

        source.Age = 11;
        Assert.Equal(11, control.Value);

        otherSource.Age = 21;
        Assert.Equal(11, control.Value);
    }

    [WinFormsFact]
    public void Binding_AddPropertyNameDifferingOnlyByCase_IsNotTreatedAsDuplicate()
    {
        // The duplicate check compares property names case-sensitively while the control
        // property lookup ignores case, so a second binding spelled with different casing is
        // accepted and both bindings push their source changes into the same property.
        using BindableControl control = CreateBoundControl();
        Person first = new() { Age = 1 };
        Person second = new() { Age = 2 };
        Binding firstBinding = control.DataBindings.Add(nameof(BindableControl.Value), first, nameof(Person.Age));

        Binding secondBinding = control.DataBindings.Add("value", second, nameof(Person.Age));

        Assert.Equal(2, control.DataBindings.Count);
        Assert.True(firstBinding.IsBinding);
        Assert.True(secondBinding.IsBinding);
        Assert.Equal(2, control.Value);

        first.Age = 10;
        Assert.Equal(10, control.Value);

        second.Age = 20;
        Assert.Equal(20, control.Value);
    }

    [WinFormsFact]
    public void Binding_AddDifferentPropertiesFromSameSource_BindsEachProperty()
    {
        // Distinct control properties may be bound to members of the same source and each
        // receives its own member value.
        using BindableControl control = CreateBoundControl();
        Person source = new() { Age = 30, Name = "Ada" };

        Binding valueBinding = control.DataBindings.Add(nameof(BindableControl.Value), source, nameof(Person.Age));
        Binding textBinding = control.DataBindings.Add(nameof(Control.Text), source, nameof(Person.Name));

        Assert.Equal(2, control.DataBindings.Count);
        Assert.Same(valueBinding.BindingManagerBase, textBinding.BindingManagerBase);
        Assert.Equal(30, control.Value);
        Assert.Equal("Ada", control.Text);
    }

    [WinFormsTheory]
    [InlineData(DataSourceUpdateMode.OnPropertyChanged, 99, 99)]
    [InlineData(DataSourceUpdateMode.OnValidation, 1, 99)]
    [InlineData(DataSourceUpdateMode.Never, 1, 1)]
    public void Binding_ControlValueChanged_UpdatesSourceAccordingToDataSourceUpdateMode(
        DataSourceUpdateMode updateMode,
        int expectedAfterChange,
        int expectedAfterValidation)
    {
        // The data source update policy decides whether a control change is written
        // immediately, only when the control validates, or never, without disabling
        // subsequent source-to-control transfers.
        using BindableControl control = CreateBoundControl();
        Person source = new() { Age = 1 };
        control.DataBindings.Add(nameof(BindableControl.Value), source, nameof(Person.Age), formattingEnabled: false, updateMode);

        control.Value = 99;
        Assert.Equal(expectedAfterChange, source.Age);

        CancelEventArgs validatingArgs = new();
        control.RaiseValidating(validatingArgs);
        Assert.Equal(expectedAfterValidation, source.Age);
        Assert.False(validatingArgs.Cancel);
        Assert.Equal(99, control.Value);

        source.Age = 17;
        Assert.Equal(17, control.Value);
    }

    [WinFormsFact]
    public void Binding_DefaultDataSourceUpdateMode_AppliesToBindingsAddedThroughCollection()
    {
        // Bindings created by the collection inherit its default source update policy.
        using BindableControl control = CreateBoundControl();
        control.DataBindings.DefaultDataSourceUpdateMode = DataSourceUpdateMode.OnPropertyChanged;
        Person source = new() { Age = 1 };

        Binding binding = control.DataBindings.Add(nameof(BindableControl.Value), source, nameof(Person.Age));

        Assert.Equal(DataSourceUpdateMode.OnPropertyChanged, binding.DataSourceUpdateMode);
        control.Value = 12;
        Assert.Equal(12, source.Age);
    }

    [WinFormsFact]
    public void Binding_ControlUpdateModeOnPropertyChanged_PushesSourceChangesToControl()
    {
        // By default every change raised by the source member is pushed into the control.
        using BindableControl control = CreateBoundControl();
        Person source = new() { Age = 1 };
        Binding binding = control.DataBindings.Add(nameof(BindableControl.Value), source, nameof(Person.Age));

        Assert.Equal(ControlUpdateMode.OnPropertyChanged, binding.ControlUpdateMode);

        source.Age = 2;
        Assert.Equal(2, control.Value);

        source.Age = 3;
        Assert.Equal(3, control.Value);
    }

    [WinFormsFact]
    public void Binding_ControlUpdateModeNever_PullsInitialValueAndIgnoresSourceChanges()
    {
        // When the control is never updated, the initial transfer writes the control value to
        // the source and later source changes are not pushed into the control, while control
        // changes can still update the source on validation.
        using BindableControl control = CreateBoundControl();
        control.Value = 50;
        Person source = new() { Age = 1 };
        Binding binding = new(nameof(BindableControl.Value), source, nameof(Person.Age))
        {
            ControlUpdateMode = ControlUpdateMode.Never
        };

        control.DataBindings.Add(binding);

        Assert.True(binding.IsBinding);
        Assert.Equal(50, source.Age);
        Assert.Equal(50, control.Value);

        source.Age = 60;
        Assert.Equal(50, control.Value);

        control.Value = 70;
        Assert.Equal(60, source.Age);
        CancelEventArgs validatingArgs = new();
        control.RaiseValidating(validatingArgs);
        Assert.Equal(70, source.Age);
        Assert.False(validatingArgs.Cancel);
        Assert.Equal(70, control.Value);
    }

    [WinFormsFact]
    public void Binding_ControlUpdateModeChangedToOnPropertyChanged_RefreshesControl()
    {
        // Switching an active binding back to update the control immediately refreshes the
        // control from the current source value. With both directions disabled, the initial
        // transfer still copies the control value into the source.
        using BindableControl control = CreateBoundControl();
        control.Value = 5;
        Person source = new() { Age = 1 };
        Binding binding = new(nameof(BindableControl.Value), source, nameof(Person.Age))
        {
            ControlUpdateMode = ControlUpdateMode.Never,
            DataSourceUpdateMode = DataSourceUpdateMode.Never
        };
        control.DataBindings.Add(binding);
        Assert.Equal(5, source.Age);

        source.Age = 77;
        Assert.Equal(5, control.Value);

        binding.ControlUpdateMode = ControlUpdateMode.OnPropertyChanged;

        Assert.Equal(77, control.Value);
    }

    [WinFormsFact]
    public void Binding_RemovedFromCollection_StopsTransferringValues()
    {
        // Once removed, a binding is detached from the control and its binding manager, and
        // changes no longer flow in either direction.
        using BindableControl control = CreateBoundControl();
        Person source = new() { Age = 1 };
        Binding binding = control.DataBindings.Add(nameof(BindableControl.Value), source, nameof(Person.Age), formattingEnabled: false, DataSourceUpdateMode.OnPropertyChanged);
        BindingManagerBase manager = binding.BindingManagerBase!;
        Assert.Contains(binding, manager.Bindings.Cast<Binding>());

        control.DataBindings.Remove(binding);

        Assert.Empty(control.DataBindings);
        Assert.DoesNotContain(binding, manager.Bindings.Cast<Binding>());
        Assert.Null(binding.BindingManagerBase);
        Assert.False(binding.IsBinding);
        Assert.Null(binding.BindableComponent);

        source.Age = 2;
        Assert.Equal(1, control.Value);

        control.Value = 3;
        Assert.Equal(2, source.Age);
    }

    private static BindableControl CreateBoundControl()
    {
        BindableControl control = new() { BindingContext = new BindingContext() };
        control.CreateControl();
        return control;
    }

    /// <summary>
    ///  Exposes writable and read-only binding targets and validation without moving focus.
    /// </summary>
    private class BindableControl : Control
    {
        public const int ReadOnlyValueConstant = 123;

        private int _value;

        public event EventHandler? ValueChanged;

        public int Value
        {
            get => _value;
            set
            {
                if (_value != value)
                {
                    _value = value;
                    ValueChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        public int ReadOnlyValue => ReadOnlyValueConstant;

        public void RaiseValidating(CancelEventArgs e) => OnValidating(e);
    }

    /// <summary>
    ///  Notifies bindings when a source property changes.
    /// </summary>
    private class Person : INotifyPropertyChanged
    {
        private int _age;
        private string? _name;

        public event PropertyChangedEventHandler? PropertyChanged;

        public int Age
        {
            get => _age;
            set
            {
                if (_age != value)
                {
                    _age = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Age)));
                }
            }
        }

        public string? Name
        {
            get => _name;
            set
            {
                if (_name != value)
                {
                    _name = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
                }
            }
        }
    }
}
