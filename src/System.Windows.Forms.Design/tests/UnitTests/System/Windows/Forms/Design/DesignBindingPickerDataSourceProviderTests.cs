// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.Design;
using System.Drawing;

namespace System.Windows.Forms.Design.Tests;

public class DesignBindingPickerDataSourceProviderTests : IDisposable
{
    private readonly DesignBindingPicker _picker = new();
    private readonly List<Bitmap> _images = [];

    public void Dispose()
    {
        _picker.Dispose();
        foreach (Bitmap image in _images)
        {
            image.Dispose();
        }
    }

    // The binding picker offers the "Add Project Data Source" link only when it is listing data sources and the
    // host's provider reports that it supports adding one; otherwise the link panel is hidden.
    [WinFormsTheory]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(false, false, false)]
    public void DesignBindingPicker_Pick_AddNewLinkVisibility_FollowsProviderCapability(bool supportsAdd, bool showDataSources, bool expectedVisible)
    {
        TestDataSourceProviderService provider = new(supportsAdd);
        bool? addNewVisible = null;
        TestEditorService editorService = new(() => addNewVisible = AddNewPanel.Visible);

        _picker.Pick(null, new TestServiceProvider(editorService, provider), showDataSources, showDataMembers: false, selectListMembers: false, null, string.Empty, DesignBinding.Null);

        editorService.DropDownCount.Should().Be(1);
        addNewVisible.Should().Be(expectedVisible);
        provider.AddRequests.Should().BeEmpty();
    }

    // Without a data source provider from the host, the picker has nothing to add to, so the link stays hidden.
    [WinFormsFact]
    public void DesignBindingPicker_Pick_NoProvider_HidesAddNewLink()
    {
        bool? addNewVisible = null;
        TestEditorService editorService = new(() => addNewVisible = AddNewPanel.Visible);

        _picker.Pick(null, new TestServiceProvider(editorService, provider: null), showDataSources: true, showDataMembers: false, selectListMembers: false, null, string.Empty, DesignBinding.Null);

        editorService.DropDownCount.Should().Be(1);
        addNewVisible.Should().BeFalse();
    }

    // Activating the "Add Project Data Source" link launches the host's add wizard, owned by the picker and centered
    // on screen, only when the provider currently supports adding; when the wizard is cancelled (no group) or creates
    // no data sources, the picker keeps its existing tree and selection and stays open.
    [WinFormsTheory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void DesignBindingPicker_AddNewLinkClicked_InvokesAddWizardOnlyWhenSupported(bool supportsAdd, bool wizardCancelled)
    {
        TestDataSourceProviderService provider = new(supportsAdd)
        {
            AddResult = wizardCancelled ? null : new TestDataSourceGroup("New", CreateImage(), isDefault: false)
        };
        TreeNode? selectedBefore = null;
        TreeNode? selectedAfter = null;
        TestEditorService editorService = new(() =>
        {
            selectedBefore = (TreeNode?)_picker.TestAccessor.Dynamic._selectedNode;
            DesignBindingPicker.BindingPickerLink link = _picker.TestAccessor.Dynamic._addNewCtrl;
            link.TestAccessor.Dynamic.OnLinkClicked(new LinkLabelLinkClickedEventArgs(new LinkLabel.Link()));
            selectedAfter = (TreeNode?)_picker.TestAccessor.Dynamic._selectedNode;
        });

        DesignBinding? result = _picker.Pick(null, new TestServiceProvider(editorService, provider), showDataSources: true, showDataMembers: false, selectListMembers: false, null, string.Empty, DesignBinding.Null);

        if (supportsAdd)
        {
            provider.AddRequests.Should().ContainSingle();
            provider.AddRequests[0].Owner.Should().BeSameAs(_picker);
            provider.AddRequests[0].StartPosition.Should().Be(FormStartPosition.CenterScreen);
        }
        else
        {
            provider.AddRequests.Should().BeEmpty();
        }

        selectedBefore.Should().NotBeNull();
        selectedAfter.Should().BeSameAs(selectedBefore);
        editorService.CloseCount.Should().Be(0);
        result.Should().BeNull();
    }

    // Project data sources are listed under the "Project" node: descriptors from the host's default group appear
    // directly under it by name, while every other group gets its own node named after the group.
    [WinFormsFact]
    public void DesignBindingPicker_Pick_ListsDefaultGroupSourcesDirectlyUnderProjectNode()
    {
        TestDataSourceProviderService provider = new(supportsAdd: false);
        TestDataSourceGroup defaultGroup = new("Default", CreateImage(), isDefault: true);
        defaultGroup.DataSources.Add(new TestDataSourceDescriptor("Customers", CreateImage(), typeof(TestCustomer).AssemblyQualifiedName!, isDesignable: false));
        TestDataSourceGroup otherGroup = new("Remote services", CreateImage(), isDefault: false);
        otherGroup.DataSources.Add(new TestDataSourceDescriptor("Orders", CreateImage(), typeof(TestOrder).AssemblyQualifiedName!, isDesignable: false));
        provider.Groups.Add(otherGroup);
        provider.Groups.Add(defaultGroup);
        string[]? projectChildren = null;
        string[]? otherGroupChildren = null;
        bool projectAttachedToTree = false;
        TestEditorService editorService = new(() =>
        {
            TreeView tree = _picker.TestAccessor.Dynamic._treeViewCtrl;
            TreeNode projectNode = _picker.TestAccessor.Dynamic._projectNode;
            projectAttachedToTree = projectNode.TreeView == tree;
            projectChildren = [.. projectNode.Nodes.Cast<TreeNode>().Select(n => n.Text)];
            TreeNode? groupNode = projectNode.Nodes.Cast<TreeNode>().SingleOrDefault(n => n.Text == "Remote services");
            otherGroupChildren = groupNode is null ? null : [.. groupNode.Nodes.Cast<TreeNode>().Select(n => n.Text)];
        });

        _picker.Pick(null, new TestServiceProvider(editorService, provider), showDataSources: true, showDataMembers: false, selectListMembers: false, null, string.Empty, DesignBinding.Null);

        projectAttachedToTree.Should().BeTrue();
        projectChildren.Should().BeEquivalentTo(["Customers", "Remote services"]);
        otherGroupChildren.Should().Equal("Orders");
    }

    private Panel AddNewPanel => _picker.TestAccessor.Dynamic._addNewPanel;

    private Bitmap CreateImage()
    {
        Bitmap image = new(16, 16);
        _images.Add(image);
        return image;
    }

    private sealed class TestServiceProvider(IWindowsFormsEditorService editorService, DataSourceProviderService? provider) : IServiceProvider
    {
        public object? GetService(Type serviceType) =>
            serviceType == typeof(IWindowsFormsEditorService) ? editorService
            : serviceType == typeof(DataSourceProviderService) ? provider
            : null;
    }

    // Stands in for the property grid's drop-down host: instead of showing the picker, it runs the supplied
    // inspection while the picker is in its open state and then returns as if the drop-down had closed.
    private sealed class TestEditorService(Action onDropDown) : IWindowsFormsEditorService
    {
        public int DropDownCount { get; private set; }

        public int CloseCount { get; private set; }

        public void CloseDropDown() => CloseCount++;

        public void DropDownControl(Control? control)
        {
            DropDownCount++;
            onDropDown();
        }

        public DialogResult ShowDialog(Form dialog) => throw new NotSupportedException();
    }

    // A host provider that records add requests. It applies no gating of its own, so any gating observed in these
    // tests comes from the binding picker.
    private sealed class TestDataSourceProviderService(bool supportsAdd) : DataSourceProviderService
    {
        public DataSourceGroupCollection Groups { get; } = new();

        public DataSourceGroup? AddResult { get; init; }

        public List<(IWin32Window Owner, FormStartPosition StartPosition)> AddRequests { get; } = [];

        public override bool SupportsAddNewDataSource => supportsAdd;

        public override bool SupportsConfigureDataSource => false;

        public override DataSourceGroupCollection GetDataSources() => Groups;

        public override DataSourceGroup InvokeAddNewDataSource(IWin32Window parentWindow, FormStartPosition startPosition)
        {
            AddRequests.Add((parentWindow, startPosition));
            return AddResult!;
        }

        public override bool InvokeConfigureDataSource(IWin32Window parentWindow, FormStartPosition startPosition, DataSourceDescriptor dataSourceDescriptor) =>
            throw new NotSupportedException();

        public override object AddDataSourceInstance(IDesignerHost? host, DataSourceDescriptor dataSourceDescriptor) =>
            throw new NotSupportedException();

        public override void NotifyDataSourceComponentAdded(object dsc) => throw new NotSupportedException();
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

    public class TestCustomer
    {
        public string? Name { get; set; }
    }

    public class TestOrder
    {
        public int Id { get; set; }
    }
}
