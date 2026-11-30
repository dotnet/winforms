// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel;
using System.Globalization;

using Moq;

namespace System.Windows.Forms.Tests;

public class ControlBindingsCollectionTests
{
    public static IEnumerable<object[]> Ctor_IBindableComponent_TestData()
    {
        Mock<IBindableComponent> mockBindableComponent = new(MockBehavior.Strict);
        mockBindableComponent.Setup(c => c.Dispose());
        yield return new object[] { mockBindableComponent.Object, null };

        Control control = new();
        yield return new object[] { control, control };
        yield return new object[] { null, null };
    }

    [WinFormsTheory]
    [MemberData(nameof(Ctor_IBindableComponent_TestData))]
    public void Ctor_IBindableComponent(IBindableComponent control, Control expectedControl)
    {
        ControlBindingsCollection collection = new(control);
        Assert.Same(control, collection.BindableComponent);
        Assert.Same(expectedControl, collection.Control);
        Assert.Equal(DataSourceUpdateMode.OnValidation, collection.DefaultDataSourceUpdateMode);
        Assert.Empty(collection);
    }

    [WinFormsTheory]
    [EnumData<DataSourceUpdateMode>]
    [InvalidEnumData<DataSourceUpdateMode>]
    public void DefaultDataSourceUpdateMode_Set_GetReturnsExpected(DataSourceUpdateMode value)
    {
        using Control control = new();
        ControlBindingsCollection collection = new(control)
        {
            DefaultDataSourceUpdateMode = value
        };
        Assert.Equal(value, collection.DefaultDataSourceUpdateMode);
    }

    public static IEnumerable<object[]> Add_Binding_TestData()
    {
        yield return new object[] { new Binding(null, new object(), "dataMember") };
        yield return new object[] { new Binding("", new object(), "dataMember") };
        yield return new object[] { new Binding(nameof(Control.Text), new object(), "dataMember") };
    }

    [WinFormsTheory]
    [MemberData(nameof(Add_Binding_TestData))]
    public void Add_Binding_Success(Binding binding)
    {
        using Control control = new();
        ControlBindingsCollection collection = new(control)
        {
            binding
        };
        Assert.Same(binding, Assert.Single(collection));
        Assert.Same(control, binding.BindableComponent);
    }

    [WinFormsFact]
    public void Add_DuplicateBinding_Success()
    {
        using Control control = new();
        ControlBindingsCollection collection = new(control);
        Binding binding1 = new("", 1, "dataMember");
        Binding binding2 = new(null, 1, "dataMember");
        Binding binding3 = new(nameof(Control.Text), 1, "dataMember");
        collection.Add(binding1);
        collection.Add(binding2);
        collection.Add(binding3);

        Binding binding4 = new(nameof(Control.Text), 1, "dataMember");
        collection.Add(binding4);
        Assert.Equal(4, collection.Count);
        Assert.Same(binding1, collection[0]);
        Assert.Same(binding2, collection[1]);
        Assert.Same(binding3, collection[2]);
        Assert.Same(binding4, collection[3]);
    }

    [WinFormsFact]
    public void Add_FormControl_Success()
    {
        using Form control = new();
        ControlBindingsCollection collection = new(control);
        Binding binding = new(nameof(Control.Text), 1, "dataMember");
        collection.Add(binding);
        Assert.Same(binding, Assert.Single(collection));
    }

    [WinFormsFact]
    public void Add_VisibleBindingOnInitiallyHiddenControl_UpdatesFromDataSource()
    {
        using Panel parent = new()
        {
            BindingContext = new BindingContext()
        };

        using Panel panel = new()
        {
            Visible = false
        };

        parent.Controls.Add(panel);

        VisibleBindingViewModel viewModel = new()
        {
            IsVisible = true
        };

        panel.DataBindings.Add(nameof(Control.Visible), viewModel, nameof(VisibleBindingViewModel.IsVisible));
        Assert.False(panel.Visible);

        parent.CreateControl();
        Assert.False(panel.Visible);

        viewModel.IsVisible = false;
        Assert.False(panel.Visible);

        viewModel.IsVisible = true;
        Assert.True(panel.Visible);
    }

    [WinFormsFact]
    public void Add_VisibleBindingOnUncreatedDesignTimeControl_DoesNotActivateOrUpdateDataSource()
    {
        Mock<ISite> site = new();
        site.SetupGet(s => s.DesignMode).Returns(true);

        using Panel panel = new()
        {
            Visible = false,
            BindingContext = new BindingContext(),
            Site = site.Object
        };
        VisibleBindingViewModel viewModel = new() { IsVisible = false };
        Binding binding = new(
            nameof(Control.Visible),
            viewModel,
            nameof(VisibleBindingViewModel.IsVisible),
            formattingEnabled: true,
            DataSourceUpdateMode.OnPropertyChanged);
        List<BindingCompleteEventArgs> completed = [];
        binding.BindingComplete += (sender, e) => completed.Add(e);

        panel.DataBindings.Add(binding);
        bool bindingActiveBeforeChange = binding.IsBinding;
        bool createdBeforeChange = panel.Created;
        panel.Visible = true;

        Assert.False(createdBeforeChange);
        Assert.False(bindingActiveBeforeChange);
        Assert.False(panel.Created);
        Assert.False(binding.IsBinding);
        Assert.True(panel.Visible);
        Assert.False(viewModel.IsVisible);
        Assert.Empty(completed);
    }

    [WinFormsFact]
    public void Add_VisibleBindingOnUncreatedRuntimeControl_UpdatesDataSource()
    {
        using Panel panel = new()
        {
            Visible = false,
            BindingContext = new BindingContext()
        };
        VisibleBindingViewModel viewModel = new() { IsVisible = false };
        Binding binding = new(
            nameof(Control.Visible),
            viewModel,
            nameof(VisibleBindingViewModel.IsVisible),
            formattingEnabled: true,
            DataSourceUpdateMode.OnPropertyChanged);
        List<BindingCompleteEventArgs> completed = [];
        binding.BindingComplete += (sender, e) => completed.Add(e);

        panel.DataBindings.Add(binding);
        Assert.False(panel.Created);
        Assert.True(binding.IsBinding);
        completed.Clear();

        panel.Visible = true;

        Assert.False(panel.Created);
        Assert.True(viewModel.IsVisible);
        BindingCompleteEventArgs result = Assert.Single(completed);
        Assert.Equal(BindingCompleteContext.DataSourceUpdate, result.BindingCompleteContext);
        Assert.Equal(BindingCompleteState.Success, result.BindingCompleteState);
        Assert.Null(result.Exception);
    }

    [WinFormsTheory]
    [InlineData(DataSourceUpdateMode.OnPropertyChanged, true, true)]
    [InlineData(DataSourceUpdateMode.OnValidation, false, true)]
    [InlineData(DataSourceUpdateMode.Never, false, false)]
    public void Add_VisibleBindingWithControlUpdateModeNever_RespectsDataSourceUpdateMode(
        DataSourceUpdateMode updateMode,
        bool expectedAfterControlChange,
        bool expectedAfterValidation)
    {
        using SubPanel panel = new()
        {
            Visible = false,
            BindingContext = new BindingContext()
        };
        VisibleBindingViewModel viewModel = new() { IsVisible = true };
        Binding binding = new(
            nameof(Control.Visible),
            viewModel,
            nameof(VisibleBindingViewModel.IsVisible),
            formattingEnabled: true,
            updateMode)
        {
            ControlUpdateMode = ControlUpdateMode.Never
        };

        Assert.False(panel.Created);
        Assert.False(panel.Visible);
        Assert.True(viewModel.IsVisible);

        panel.DataBindings.Add(binding);

        Assert.True(binding.IsBinding);
        Assert.False(panel.Created);
        Assert.False(panel.Visible);
        Assert.True(viewModel.IsVisible);

        viewModel.IsVisible = false;
        Assert.False(panel.Visible);
        viewModel.IsVisible = true;
        Assert.False(panel.Visible);
        viewModel.IsVisible = false;
        Assert.False(panel.Visible);

        panel.Visible = true;
        Assert.True(panel.Visible);
        Assert.False(panel.Created);
        Assert.Equal(expectedAfterControlChange, viewModel.IsVisible);

        CancelEventArgs validationArgs = new();
        panel.OnValidating(validationArgs);
        Assert.False(validationArgs.Cancel);
        Assert.True(panel.Visible);
        Assert.Equal(expectedAfterValidation, viewModel.IsVisible);
    }

    [WinFormsFact]
    public void Add_VisibleBindingOnInitiallyHiddenControl_ResumeBinding_PushesCurrentDataSourceValue()
    {
        using Panel parent = new()
        {
            BindingContext = new BindingContext()
        };

        using Panel panel = new()
        {
            Visible = false
        };

        parent.Controls.Add(panel);

        VisibleBindingViewModel viewModel = new()
        {
            IsVisible = true
        };

        panel.DataBindings.Add(nameof(Control.Visible), viewModel, nameof(VisibleBindingViewModel.IsVisible));
        parent.CreateControl();
        Assert.False(panel.Visible);

        PropertyManager manager = Assert.IsType<PropertyManager>(parent.BindingContext[viewModel]);
        manager.SuspendBinding();
        manager.ResumeBinding();

        Assert.True(panel.Visible);
    }

    [WinFormsFact]
    public void Add_VisibleBindingOnInitiallyHiddenControl_FormCreateControl_PreservesLocalValue()
    {
        VisibleBindingViewModel viewModel = new()
        {
            IsVisible = true
        };

        using Form form = new();
        using Panel panel = new()
        {
            Visible = false
        };

        panel.DataBindings.Add(nameof(Control.Visible), viewModel, nameof(VisibleBindingViewModel.IsVisible));
        form.Controls.Add(panel);

        Assert.False(panel.Visible);
        form.CreateControl();
        Assert.False(panel.Visible);
    }

    [WinFormsFact]
    public void Add_VisibleBindingOnInitiallyHiddenControl_FormShow_PreservesLocalValue()
    {
        VisibleBindingViewModel viewModel = new()
        {
            IsVisible = true
        };

        using Form form = new()
        {
            ShowInTaskbar = false
        };

        using Panel panel = new()
        {
            Visible = false
        };

        panel.DataBindings.Add(nameof(Control.Visible), viewModel, nameof(VisibleBindingViewModel.IsVisible));
        form.Controls.Add(panel);

        Assert.False(panel.Visible);
        form.Show();
        Assert.False(panel.Visible);
    }

    [WinFormsFact]
    public void Add_ControlBindings_Success()
    {
        using SubControl control = new();
        ControlBindingsCollection collection = control.DataBindings;
        Binding binding1 = new(nameof(SubControl.Text), 1, "dataMember");
        Binding binding2 = new(nameof(SubControl.AccessibleRole), 1, "dataMember");
        Binding binding3 = new(null, 1, "dataMember");
        Binding binding4 = new("", 1, "dataMember");
        Binding binding5 = new(nameof(SubControl.text), 1, "dataMember");

        collection.Add(binding1);
        collection.Add(binding2);
        collection.Add(binding3);
        collection.Add(binding4);
        collection.Add(binding5);
        Assert.Equal(5, collection.Count);
        Assert.Same(binding1, collection[0]);
        Assert.Same(binding2, collection[1]);
        Assert.Same(binding3, collection[2]);
        Assert.Same(binding4, collection[3]);
        Assert.Same(binding5, collection[4]);
    }

    [WinFormsFact]
    public void Add_StringObjectString_Success()
    {
        using Control control = new();
        ControlBindingsCollection collection = new(control);
        Binding binding = collection.Add(nameof(Control.Text), 1, "dataMember");
        Assert.Same(binding, Assert.Single(collection));
        Assert.Same(control, binding.BindableComponent);
        Assert.Equal(nameof(Control.Text), binding.PropertyName);
        Assert.Equal(1, binding.DataSource);
        Assert.False(binding.FormattingEnabled);
        Assert.Equal(DataSourceUpdateMode.OnValidation, binding.DataSourceUpdateMode);
        Assert.Null(binding.NullValue);
        Assert.Empty(binding.FormatString);
        Assert.Null(binding.FormatInfo);
    }

    [WinFormsFact]
    public void Add_StringObjectStringBool_Success()
    {
        using Control control = new();
        ControlBindingsCollection collection = new(control);
        Binding binding = collection.Add(nameof(Control.Text), 1, "dataMember", true);
        Assert.Same(binding, Assert.Single(collection));
        Assert.Same(control, binding.BindableComponent);
        Assert.Equal(nameof(Control.Text), binding.PropertyName);
        Assert.Equal(1, binding.DataSource);
        Assert.True(binding.FormattingEnabled);
        Assert.Equal(DataSourceUpdateMode.OnValidation, binding.DataSourceUpdateMode);
        Assert.Null(binding.NullValue);
        Assert.Empty(binding.FormatString);
        Assert.Null(binding.FormatInfo);
    }

    [WinFormsFact]
    public void Add_StringObjectStringBoolDataSourceUpdateMode_Success()
    {
        using Control control = new();
        ControlBindingsCollection collection = new(control);
        Binding binding = collection.Add(nameof(Control.Text), 1, "dataMember", true, DataSourceUpdateMode.OnPropertyChanged);
        Assert.Same(binding, Assert.Single(collection));
        Assert.Same(control, binding.BindableComponent);
        Assert.Equal(nameof(Control.Text), binding.PropertyName);
        Assert.Equal(1, binding.DataSource);
        Assert.True(binding.FormattingEnabled);
        Assert.Equal(DataSourceUpdateMode.OnPropertyChanged, binding.DataSourceUpdateMode);
        Assert.Null(binding.NullValue);
        Assert.Empty(binding.FormatString);
        Assert.Null(binding.FormatInfo);
    }

    [WinFormsFact]
    public void Add_StringObjectStringBoolDataSourceUpdateModeObject_Success()
    {
        using Control control = new();
        ControlBindingsCollection collection = new(control);
        Binding binding = collection.Add(nameof(Control.Text), 1, "dataMember", true, DataSourceUpdateMode.OnPropertyChanged, "null");
        Assert.Same(binding, Assert.Single(collection));
        Assert.Same(control, binding.BindableComponent);
        Assert.Equal(nameof(Control.Text), binding.PropertyName);
        Assert.Equal(1, binding.DataSource);
        Assert.True(binding.FormattingEnabled);
        Assert.Equal(DataSourceUpdateMode.OnPropertyChanged, binding.DataSourceUpdateMode);
        Assert.Equal("null", binding.NullValue);
        Assert.Empty(binding.FormatString);
        Assert.Null(binding.FormatInfo);
    }

    [WinFormsFact]
    public void Add_StringObjectStringBoolDataSourceUpdateModeObjectString_Success()
    {
        using Control control = new();
        ControlBindingsCollection collection = new(control);
        Binding binding = collection.Add(nameof(Control.Text), 1, "dataMember", true, DataSourceUpdateMode.OnPropertyChanged, "null", "formatString");
        Assert.Same(binding, Assert.Single(collection));
        Assert.Same(control, binding.BindableComponent);
        Assert.Equal(nameof(Control.Text), binding.PropertyName);
        Assert.Equal(1, binding.DataSource);
        Assert.True(binding.FormattingEnabled);
        Assert.Equal(DataSourceUpdateMode.OnPropertyChanged, binding.DataSourceUpdateMode);
        Assert.Equal("null", binding.NullValue);
        Assert.Equal("formatString", binding.FormatString);
        Assert.Null(binding.FormatInfo);
    }

    [WinFormsFact]
    public void Add_StringObjectStringBoolDataSourceUpdateModeObjectStringIFormatProvider_Success()
    {
        using Control control = new();
        ControlBindingsCollection collection = new(control);
        Binding binding = collection.Add(nameof(Control.Text), 1, "dataMember", true, DataSourceUpdateMode.OnPropertyChanged, "null", "formatString", CultureInfo.CurrentCulture);
        Assert.Same(binding, Assert.Single(collection));
        Assert.Same(control, binding.BindableComponent);
        Assert.Equal(nameof(Control.Text), binding.PropertyName);
        Assert.Equal(1, binding.DataSource);
        Assert.True(binding.FormattingEnabled);
        Assert.Equal(DataSourceUpdateMode.OnPropertyChanged, binding.DataSourceUpdateMode);
        Assert.Equal("null", binding.NullValue);
        Assert.Equal("formatString", binding.FormatString);
        Assert.Equal(CultureInfo.CurrentCulture, binding.FormatInfo);
    }

    [WinFormsFact]
    public void Add_NullDataSource_ThrowsArgumentNullException()
    {
        using Control control = new();
        ControlBindingsCollection collection = new(control);
        Assert.Throws<ArgumentNullException>("dataSource", () => collection.Add("propertyName", null, "dataMember"));
        Assert.Throws<ArgumentNullException>("dataSource", () => collection.Add("propertyName", null, "dataMember", true));
        Assert.Throws<ArgumentNullException>("dataSource", () => collection.Add("propertyName", null, "dataMember", true, DataSourceUpdateMode.OnPropertyChanged));
        Assert.Throws<ArgumentNullException>("dataSource", () => collection.Add("propertyName", null, "dataMember", true, DataSourceUpdateMode.OnPropertyChanged, "null"));
        Assert.Throws<ArgumentNullException>("dataSource", () => collection.Add("propertyName", null, "dataMember", true, DataSourceUpdateMode.OnPropertyChanged, "null", "formatString"));
        Assert.Throws<ArgumentNullException>("dataSource", () => collection.Add("propertyName", null, "dataMember", true, DataSourceUpdateMode.OnPropertyChanged, "null", "formatString", CultureInfo.CurrentCulture));
    }

    [WinFormsFact]
    public void Add_InvalidBinding_ThrowsArgumentException()
    {
        using Control control = new();
        ControlBindingsCollection collection = new(control);
        Assert.Throws<ArgumentException>("PropertyName", () => collection.Add(new Binding("NoSuchProperty", new object(), "dataMember")));
        Assert.Throws<ArgumentException>("PropertyName", () => collection.Add("NoSuchProperty", new object(), "dataMember"));
        Assert.Throws<ArgumentException>("PropertyName", () => collection.Add("NoSuchProperty", new object(), "dataMember", true));
        Assert.Throws<ArgumentException>("PropertyName", () => collection.Add("NoSuchProperty", new object(), "dataMember", true, DataSourceUpdateMode.OnPropertyChanged));
        Assert.Throws<ArgumentException>("PropertyName", () => collection.Add("NoSuchProperty", new object(), "dataMember", true, DataSourceUpdateMode.OnPropertyChanged, "null"));
        Assert.Throws<ArgumentException>("PropertyName", () => collection.Add("NoSuchProperty", new object(), "dataMember", true, DataSourceUpdateMode.OnPropertyChanged, "null", "formatString"));
        Assert.Throws<ArgumentException>("PropertyName", () => collection.Add("NoSuchProperty", new object(), "dataMember", true, DataSourceUpdateMode.OnPropertyChanged, "null", "formatString", CultureInfo.CurrentCulture));
    }

    [WinFormsFact]
    public void Add_DuplicateBinding_ThrowsArgumentException()
    {
        using Control control = new();
        ControlBindingsCollection collection = control.DataBindings;
        Binding binding = new(nameof(Control.Text), new object(), "dataMember");
        collection.Add(binding);

        Assert.Throws<ArgumentException>("binding", () => collection.Add(new Binding(nameof(Control.Text), new object(), "dataMember")));
        Assert.Throws<ArgumentException>("binding", () => collection.Add(nameof(Control.Text), new object(), "dataMember"));
        Assert.Throws<ArgumentException>("binding", () => collection.Add(nameof(Control.Text), new object(), "dataMember", true));
        Assert.Throws<ArgumentException>("binding", () => collection.Add(nameof(Control.Text), new object(), "dataMember", true, DataSourceUpdateMode.OnPropertyChanged));
        Assert.Throws<ArgumentException>("binding", () => collection.Add(nameof(Control.Text), new object(), "dataMember", true, DataSourceUpdateMode.OnPropertyChanged, "null"));
        Assert.Throws<ArgumentException>("binding", () => collection.Add(nameof(Control.Text), new object(), "dataMember", true, DataSourceUpdateMode.OnPropertyChanged, "null", "formatString"));
        Assert.Throws<ArgumentException>("binding", () => collection.Add(nameof(Control.Text), new object(), "dataMember", true, DataSourceUpdateMode.OnPropertyChanged, "null", "formatString", CultureInfo.CurrentCulture));
    }

    [WinFormsFact]
    public void Add_NullDataBinding_ThrowsArgumentNullException()
    {
        using Control control = new();
        ControlBindingsCollection collection = new(control);
        Assert.Throws<ArgumentNullException>("dataBinding", () => collection.Add(null));
    }

    [WinFormsFact]
    public void Add_AddAlreadyInSameManager_ThrowsArgumentException()
    {
        using Control control = new();
        ControlBindingsCollection collection = new(control);
        Binding binding = new(null, new object(), "member");

        collection.Add(binding);
        Assert.Throws<ArgumentException>("dataBinding", () => collection.Add(binding));
    }

    [WinFormsFact]
    public void Add_AlreadyInDifferentManager_ThrowsArgumentException()
    {
        using Control control1 = new();
        using Control control2 = new();
        ControlBindingsCollection collection1 = new(control1);
        ControlBindingsCollection collection2 = new(control2);
        Binding binding = new(null, new object(), "member");

        collection1.Add(binding);
        Assert.Throws<ArgumentException>("dataBinding", () => collection2.Add(binding));
    }

    [WinFormsFact]
    public void Clear_Invoke_Success()
    {
        using Control control = new();
        ControlBindingsCollection collection = new(control);
        Binding binding = new(null, new object(), "member");

        collection.Add(binding);
        Assert.Same(binding, Assert.Single(collection));
        Assert.Same(control, binding.BindableComponent);

        collection.Clear();
        Assert.Empty(collection);
        Assert.Null(binding.BindableComponent);

        // Clear again.
        collection.Clear();
        Assert.Empty(collection);
    }

    [WinFormsFact]
    public void Remove_Invoke_Success()
    {
        using Control control = new();
        ControlBindingsCollection collection = new(control);
        Binding binding = new(null, new object(), "member");

        collection.Add(binding);
        Assert.Same(binding, Assert.Single(collection));
        Assert.Same(control, binding.BindableComponent);

        collection.Remove(binding);
        Assert.Empty(collection);
        Assert.Null(binding.BindableComponent);
    }

    [WinFormsFact]
    public void Remove_NullDataBinding_ThrowsArgumentNullException()
    {
        using Control control = new();
        ControlBindingsCollection collection = new(control);
        Binding binding = new(null, new object(), "member");
        collection.Add(binding);

        Assert.Throws<ArgumentNullException>("dataBinding", () => collection.Remove(null));
        Assert.Same(binding, Assert.Single(collection));
    }

    [WinFormsFact]
    public void Remove_NoSuchDataBinding_ThrowsArgumentException()
    {
        using Control control = new();
        ControlBindingsCollection collection = new(control);
        Binding binding1 = new(null, new object(), "member");
        Binding binding2 = new(null, new object(), "member");
        collection.Add(binding1);

        Assert.Throws<ArgumentException>("dataBinding", () => collection.Remove(binding2));
        Assert.Same(binding1, Assert.Single(collection));
    }

    [WinFormsFact]
    public void Remove_DataBindingFromOtherCollection_ThrowsArgumentException()
    {
        using Control control1 = new();
        using Control control2 = new();
        ControlBindingsCollection collection1 = new(control1);
        ControlBindingsCollection collection2 = new(control2);
        Binding binding1 = new(null, new object(), "member");
        Binding binding2 = new(null, new object(), "member");
        collection1.Add(binding1);
        collection2.Add(binding2);

        Assert.Throws<ArgumentException>("dataBinding", () => collection2.Remove(binding1));
        Assert.Same(binding1, Assert.Single(collection1));
        Assert.Same(binding2, Assert.Single(collection2));
    }

    [WinFormsFact]
    public void RemoveAt_Invoke_Success()
    {
        using Control control = new();
        ControlBindingsCollection collection = new(control);
        Binding binding = new(null, new object(), "member");

        collection.Add(binding);
        Assert.Same(binding, Assert.Single(collection));
        Assert.Same(control, binding.BindableComponent);

        collection.RemoveAt(0);
        Assert.Empty(collection);
        Assert.Null(binding.BindableComponent);
    }

    [WinFormsTheory]
    [InlineData("text")]
    [InlineData("TEXT")]
    public void Item_PropertyNameExists_ReturnsExpected(string propertyName)
    {
        using Control control = new();
        ControlBindingsCollection collection = new(control);
        Binding binding = new(nameof(Control.Text), new object(), "member");
        collection.Add(binding);
        Assert.Same(binding, collection[propertyName]);
    }

    [WinFormsTheory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("NoSuchProperty")]
    public void Item_NoSuchPropertyName_ReturnsNull(string propertyName)
    {
        using Control control = new();
        ControlBindingsCollection collection = new(control);
        Binding binding = new(nameof(Control.Text), new object(), "member");
        collection.Add(binding);
        Assert.Null(collection[propertyName]);
    }

    private class SubControl : Control
    {
        public string text { get; set; }
    }

    /// <summary>
    ///  Exposes validation for binding tests.
    /// </summary>
    private sealed class SubPanel : Panel
    {
        public new void OnValidating(CancelEventArgs e) => base.OnValidating(e);
    }

    private sealed class VisibleBindingViewModel : INotifyPropertyChanged
    {
        private bool _isVisible;

        public event PropertyChangedEventHandler PropertyChanged;

        public bool IsVisible
        {
            get => _isVisible;
            set
            {
                if (_isVisible == value)
                {
                    return;
                }

                _isVisible = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsVisible)));
            }
        }
    }
}
