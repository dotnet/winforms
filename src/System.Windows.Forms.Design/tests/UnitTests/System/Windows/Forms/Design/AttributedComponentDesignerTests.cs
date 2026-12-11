// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Tests the design-time metadata and selection of attributed components in a real host.
/// </summary>
public class AttributedComponentDesignerTests
{
    [WinFormsTheory]
    [InlineData(typeof(SaveFileDialog), typeof(SaveFileDialogDesigner), nameof(SaveFileDialog.FileName), "")]
    [InlineData(typeof(SaveFileDialog), typeof(SaveFileDialogDesigner), nameof(SaveFileDialog.FileName), "report.txt")]
    [InlineData(typeof(FolderBrowserDialog), typeof(FolderBrowserDialogDesigner), nameof(FolderBrowserDialog.SelectedPath), "")]
    [InlineData(typeof(FolderBrowserDialog), typeof(FolderBrowserDialogDesigner), nameof(FolderBrowserDialog.SelectedPath), @"C:\Reports")]
    public void PathDialog_InitializeNewComponentPreservesDefaultProperty(
        Type dialogType,
        Type designerType,
        string propertyName,
        string initialValue)
    {
        // Adding a named dialog must not use its site name as a path or overwrite a configured path.
        using DesignSurface surface = new(typeof(TestRootComponent));
        IDesignerHost host = GetHost(surface);
        const string SiteName = "dialog1";
        IComponent dialog = host.CreateComponent(dialogType, SiteName);
        Assert.Equal(SiteName, dialog.Site!.Name);
        var designer = Assert.IsAssignableFrom<IComponentInitializer>(host.GetDesigner(dialog));
        Assert.IsType(designerType, designer);

        var property = Assert.IsAssignableFrom<PropertyDescriptor>(TypeDescriptor.GetDefaultProperty(dialog));
        Assert.Equal(propertyName, property.Name);
        Assert.Equal(string.Empty, property.GetValue(dialog));
        if (initialValue.Length > 0)
        {
            property.SetValue(dialog, initialValue);
        }

        designer.InitializeNewComponent(defaultValues: null);
        SelectComponent(host, dialog);

        Assert.Equal(initialValue, property.GetValue(dialog));
        Assert.Equal(initialValue.Length > 0, property.ShouldSerializeValue(dialog));
    }

    [WinFormsFact]
    public void PropertyGrid_HostFiltersScrollingPropertiesWithoutSelectingRuntimeObjects()
    {
        // The designer removes unsupported scrolling properties without affecting the runtime grid selection.
        using DesignSurface surface = new(typeof(TestRootComponent));
        IDesignerHost host = GetHost(surface);
        var grid = (PropertyGrid)host.CreateComponent(typeof(PropertyGrid), "propertyGrid1");
        Assert.IsType<PropertyGridDesigner>(host.GetDesigner(grid));

        var hostedProperties = TypeDescriptor.GetProperties(grid);
        var runtimeProperties = TypeDescriptor.GetProperties(typeof(PropertyGrid));
        string[] scrollingProperties =
        [
            nameof(PropertyGrid.AutoScroll),
            nameof(PropertyGrid.AutoScrollMargin),
            nameof(PropertyGrid.AutoScrollMinSize),
            nameof(PropertyGrid.DockPadding)
        ];

        foreach (string name in scrollingProperties)
        {
            runtimeProperties[name].Should().NotBeNull("the runtime property {0} exists", name);
            hostedProperties[name].Should().BeNull("the designer filters out {0}", name);
        }

        var helpVisible = Assert.IsAssignableFrom<PropertyDescriptor>(hostedProperties[nameof(PropertyGrid.HelpVisible)]);
        Assert.True(helpVisible.IsBrowsable);
        Assert.False(helpVisible.IsReadOnly);

        SelectComponent(host, grid);

        Assert.Empty(grid.SelectedObjects);
        Assert.False(grid.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(DockStyle.Left, SelectionRules.RightSizeable)]
    [InlineData(DockStyle.Right, SelectionRules.LeftSizeable)]
    [InlineData(DockStyle.Top, SelectionRules.BottomSizeable)]
    [InlineData(DockStyle.Bottom, SelectionRules.TopSizeable)]
    public void Splitter_HostSelectionAllowsResizeOnFreeEdge(DockStyle dock, SelectionRules resizeRule)
    {
        // A selected splitter can resize only along its free edge, without dragging or creating a window.
        using DesignSurface surface = new(typeof(TestRootComponent));
        IDesignerHost host = GetHost(surface);
        var splitter = (Splitter)host.CreateComponent(typeof(Splitter), "splitter1");
        var designer = Assert.IsType<SplitterDesigner>(host.GetDesigner(splitter));
        splitter.Dock = dock;

        SelectComponent(host, splitter);

        Assert.Equal(SelectionRules.Visible | resizeRule, designer.SelectionRules);
        Assert.False(splitter.IsHandleCreated);
    }

    [WinFormsFact]
    public void PrintPreviewDialog_HostProvidesNonvisualSelectionWithoutOpeningPreview()
    {
        // The preview dialog is selectable as a component, not opened as a visual design document.
        using DesignSurface surface = new(typeof(TestRootComponent));
        IDesignerHost host = GetHost(surface);
        var preview = (PrintPreviewDialog)host.CreateComponent(typeof(PrintPreviewDialog), "printPreviewDialog1");
        Assert.IsType<ComponentDesigner>(host.GetDesigner(preview));

        var property = Assert.IsAssignableFrom<PropertyDescriptor>(TypeDescriptor.GetDefaultProperty(preview));
        Assert.Equal(nameof(PrintPreviewDialog.Document), property.Name);
        Assert.True(property.IsBrowsable);

        SelectComponent(host, preview);

        Assert.Null(property.GetValue(preview));
        Assert.False(property.ShouldSerializeValue(preview));
        Assert.False(preview.Visible);
        Assert.False(preview.IsHandleCreated);
    }

    private static IDesignerHost GetHost(DesignSurface surface)
    {
        Assert.True(surface.IsLoaded);

        return Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
    }

    private static void SelectComponent(IDesignerHost host, IComponent component)
    {
        var selection = Assert.IsAssignableFrom<ISelectionService>(host.GetService(typeof(ISelectionService)));
        selection.SetSelectedComponents(new[] { component }, SelectionTypes.Replace);
        Assert.Same(component, selection.PrimarySelection);
    }

    /// <summary>
    ///  Supplies a nonvisual root so loading never creates the clipboard-aware document command set.
    /// </summary>
    [Designer(typeof(TestRootDesigner), typeof(IRootDesigner))]
    private sealed class TestRootComponent : Component;

    /// <summary>
    ///  Provides the root designer required by the host; these tests never retrieve its view.
    /// </summary>
    private sealed class TestRootDesigner : ComponentDesigner, IRootDesigner
    {
        public ViewTechnology[] SupportedTechnologies => [ViewTechnology.Default];

        public object GetView(ViewTechnology technology)
            => throw new NotSupportedException();
    }
}
