// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing;

namespace System.Windows.Forms.Design.Tests;

public class WindowsFormsDesignerOptionServiceTests
{
    [Fact]
    public void WindowsFormsDesignerOptionService_Ctor_Default()
    {
        WindowsFormsDesignerOptionService service = new();
        DesignerOptions options = service.CompatibilityOptions;
        Assert.True(options.EnableInSituEditing);
        Assert.Equal(new Size(8, 8), options.GridSize);
        Assert.True(options.ObjectBoundSmartTagAutoShow);
        Assert.True(options.ShowGrid);
        Assert.True(options.SnapToGrid);
        Assert.False(options.UseSmartTags);
        Assert.False(options.UseSnapLines);
        Assert.False(options.UseOptimizedCodeGeneration);
        Assert.Same(options, service.CompatibilityOptions);
    }

    // Scenario: repeated CompatibilityOptions access returns the same object, so changes made
    // through one access (including a clamped grid size) are visible through later accesses.
    [Fact]
    public void WindowsFormsDesignerOptionService_CompatibilityOptions_GetMultipleTimes_PreservesInstanceAndChanges()
    {
        WindowsFormsDesignerOptionService service = new();
        DesignerOptions options = service.CompatibilityOptions;

        options.GridSize = new Size(1, 500);
        options.UseSnapLines = true;
        options.ShowGrid = false;

        for (int i = 0; i < 3; i++)
        {
            DesignerOptions again = service.CompatibilityOptions;
            Assert.Same(options, again);
            Assert.Equal(new Size(2, 200), again.GridSize);
            Assert.True(again.UseSnapLines);
            Assert.False(again.ShowGrid);
        }
    }

    // Scenario: each service owns its own compatibility options, so changes on one service do not
    // leak into another service's defaults.
    [Fact]
    public void WindowsFormsDesignerOptionService_CompatibilityOptions_DifferentServices_ReturnsDistinctInstances()
    {
        WindowsFormsDesignerOptionService service1 = new();
        WindowsFormsDesignerOptionService service2 = new();

        DesignerOptions options1 = service1.CompatibilityOptions;
        options1.GridSize = new Size(16, 16);
        options1.SnapToGrid = false;

        DesignerOptions options2 = service2.CompatibilityOptions;
        Assert.NotSame(options1, options2);
        Assert.Same(options2, service2.CompatibilityOptions);
        Assert.Equal(new Size(8, 8), options2.GridSize);
        Assert.True(options2.SnapToGrid);
        Assert.Same(options1, service1.CompatibilityOptions);
    }

    [Fact]
    public void WindowsFormsDesignerOptionService_Options_Get_ReturnsExpected()
    {
        WindowsFormsDesignerOptionService service = new();
        Assert.Empty(service.Options.Name);
        DesignerOptionService.DesignerOptionCollection childCollection = Assert.IsType<DesignerOptionService.DesignerOptionCollection>(Assert.Single(service.Options));
        Assert.Equal("DesignerOptions", childCollection.Name);
        Assert.Same(service.Options, childCollection.Parent);
        Assert.Equal(new string[] { "EnableInSituEditing", "GridSize", "ObjectBoundSmartTagAutoShow", "ShowGrid", "SnapToGrid", "UseOptimizedCodeGeneration", "UseSmartTags", "UseSnapLines" }, childCollection.Properties.Sort().Cast<PropertyDescriptor>().Select(p => p.Name));
        Assert.Empty(childCollection);
    }

    [Fact]
    public void WindowsFormsDesignerOptionService_Options_GetNullDesignerOptions_ReturnsExpected()
    {
        NullCompatibilityOptions service = new();
        Assert.Empty(service.Options.Name);
        Assert.Empty(service.Options);
    }

    [Fact]
    public void WindowsFormsDesignerOptionService_PopulateOptionCollection_ValidOptionsFromSameClass_Success()
    {
        SubWindowsFormsDesignerOptionService service = new();
        service.PopulateOptionCollectionEntry(service.Options);
        Assert.Equal(1, service.PopulateOptionCollectionCallCount);

        // Should not retrieve again when accessing Options.
        DesignerOptionService.DesignerOptionCollection childCollection = Assert.IsType<DesignerOptionService.DesignerOptionCollection>(Assert.Single(service.Options));
        Assert.Equal(1, service.PopulateOptionCollectionCallCount);
        Assert.Equal("DesignerOptions", childCollection.Name);
        Assert.Same(service.Options, childCollection.Parent);
        Assert.Equal(new string[] { "EnableInSituEditing", "GridSize", "ObjectBoundSmartTagAutoShow", "ShowGrid", "SnapToGrid", "UseOptimizedCodeGeneration", "UseSmartTags", "UseSnapLines" }, childCollection.Properties.Sort().Cast<PropertyDescriptor>().Select(p => p.Name));
        Assert.Empty(childCollection);
    }

    [Fact]
    public void WindowsFormsDesignerOptionService_PopulateOptionCollection_ValidOptionsFromOtherClass_Success()
    {
        SubWindowsFormsDesignerOptionService service = new();
        SubWindowsFormsDesignerOptionService otherService = new();
        service.PopulateOptionCollectionEntry(otherService.Options);
        Assert.Equal(1, service.PopulateOptionCollectionCallCount);

        // Should retrieve again when accessing Options.
        DesignerOptionService.DesignerOptionCollection childCollection = Assert.IsType<DesignerOptionService.DesignerOptionCollection>(Assert.Single(service.Options));
        Assert.Equal(2, service.PopulateOptionCollectionCallCount);
        Assert.Equal("DesignerOptions", childCollection.Name);
        Assert.Same(service.Options, childCollection.Parent);
        Assert.Equal(new string[] { "EnableInSituEditing", "GridSize", "ObjectBoundSmartTagAutoShow", "ShowGrid", "SnapToGrid", "UseOptimizedCodeGeneration", "UseSmartTags", "UseSnapLines" }, childCollection.Properties.Sort().Cast<PropertyDescriptor>().Select(p => p.Name));
        Assert.Empty(childCollection);

        DesignerOptionService.DesignerOptionCollection otherChildCollection = Assert.IsType<DesignerOptionService.DesignerOptionCollection>(Assert.Single(service.Options));
        Assert.Equal(0, otherService.PopulateOptionCollectionCallCount);
        Assert.Equal("DesignerOptions", otherChildCollection.Name);
        Assert.Same(service.Options, otherChildCollection.Parent);
        Assert.Equal(new string[] { "EnableInSituEditing", "GridSize", "ObjectBoundSmartTagAutoShow", "ShowGrid", "SnapToGrid", "UseOptimizedCodeGeneration", "UseSmartTags", "UseSnapLines" }, childCollection.Properties.Sort().Cast<PropertyDescriptor>().Select(p => p.Name));
        Assert.Empty(otherChildCollection);
    }

    [Fact]
    public void WindowsFormsDesignerOptionService_PopulateOptionCollection_NullOptions_Success()
    {
        SubWindowsFormsDesignerOptionService service = new();
        service.PopulateOptionCollectionEntry(null);
        Assert.Equal(1, service.PopulateOptionCollectionCallCount);

        // Should retrieve again when accessing Options.
        DesignerOptionService.DesignerOptionCollection childCollection = Assert.IsType<DesignerOptionService.DesignerOptionCollection>(Assert.Single(service.Options));
        Assert.Equal(2, service.PopulateOptionCollectionCallCount);
        Assert.Equal("DesignerOptions", childCollection.Name);
        Assert.Same(service.Options, childCollection.Parent);
        Assert.Equal(new string[] { "EnableInSituEditing", "GridSize", "ObjectBoundSmartTagAutoShow", "ShowGrid", "SnapToGrid", "UseOptimizedCodeGeneration", "UseSmartTags", "UseSnapLines" }, childCollection.Properties.Sort().Cast<PropertyDescriptor>().Select(p => p.Name));
        Assert.Empty(childCollection);
        Assert.Equal(3, service.PopulateOptionCollectionCallCount);
    }

    private class SubWindowsFormsDesignerOptionService : WindowsFormsDesignerOptionService
    {
        public int PopulateOptionCollectionCallCount { get; set; }

        public void PopulateOptionCollectionEntry(DesignerOptionCollection options)
        {
            PopulateOptionCollection(options);
        }

        protected override void PopulateOptionCollection(DesignerOptionCollection options)
        {
            PopulateOptionCollectionCallCount++;
            base.PopulateOptionCollection(options);
        }
    }

    private class NullCompatibilityOptions : WindowsFormsDesignerOptionService
    {
        public override DesignerOptions CompatibilityOptions => null;
    }
}
