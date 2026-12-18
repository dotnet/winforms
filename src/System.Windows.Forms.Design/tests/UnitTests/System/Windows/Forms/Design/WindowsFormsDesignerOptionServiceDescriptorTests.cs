// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing;

namespace System.Windows.Forms.Design.Tests;

public class WindowsFormsDesignerOptionServiceDescriptorTests
{
    private const string PageName = "DesignerOptions";

    public static TheoryData<string> BooleanOptionNames =>
    [
        nameof(DesignerOptions.EnableInSituEditing),
        nameof(DesignerOptions.ObjectBoundSmartTagAutoShow),
        nameof(DesignerOptions.ShowGrid),
        nameof(DesignerOptions.SnapToGrid),
        nameof(DesignerOptions.UseOptimizedCodeGeneration),
        nameof(DesignerOptions.UseSmartTags),
        nameof(DesignerOptions.UseSnapLines)
    ];

    [Fact]
    public void ChildDescriptors_GetValue_ReadsLiveCompatibilityOptions()
    {
        // Changes made directly on the compatibility options object must be visible through the
        // option tree's descriptors, regardless of the component passed to GetValue.
        WindowsFormsDesignerOptionService service = new();
        DesignerOptions options = service.CompatibilityOptions;
        PropertyDescriptorCollection properties = GetDesignerOptionsCollection(service).Properties;

        options.EnableInSituEditing = false;
        options.GridSize = new Size(16, 24);
        options.ObjectBoundSmartTagAutoShow = false;
        options.ShowGrid = false;
        options.SnapToGrid = false;
        options.UseOptimizedCodeGeneration = true;
        options.UseSmartTags = true;
        options.UseSnapLines = true;

        object unrelatedComponent = new();
        Assert.Equal(false, GetProperty(properties, nameof(DesignerOptions.EnableInSituEditing)).GetValue(unrelatedComponent));
        Assert.Equal(new Size(16, 24), GetProperty(properties, nameof(DesignerOptions.GridSize)).GetValue(unrelatedComponent));
        Assert.Equal(false, GetProperty(properties, nameof(DesignerOptions.ObjectBoundSmartTagAutoShow)).GetValue(null));
        Assert.Equal(false, GetProperty(properties, nameof(DesignerOptions.ShowGrid)).GetValue(null));
        Assert.Equal(false, GetProperty(properties, nameof(DesignerOptions.SnapToGrid)).GetValue(null));
        Assert.Equal(true, GetProperty(properties, nameof(DesignerOptions.UseOptimizedCodeGeneration)).GetValue(null));
        Assert.Equal(true, GetProperty(properties, nameof(DesignerOptions.UseSmartTags)).GetValue(null));
        Assert.Equal(true, GetProperty(properties, nameof(DesignerOptions.UseSnapLines)).GetValue(null));
    }

    [Theory]
    [MemberData(nameof(BooleanOptionNames))]
    public void ChildDescriptor_SetBooleanValue_UpdatesCompatibilityOptions(string propertyName)
    {
        // Editing a boolean option through its descriptor (as a property grid would) must write
        // to the same compatibility options instance, in both directions.
        WindowsFormsDesignerOptionService service = new();
        DesignerOptions options = service.CompatibilityOptions;
        PropertyDescriptor descriptor = GetProperty(GetDesignerOptionsCollection(service).Properties, propertyName);
        PropertyDescriptor realProperty = GetProperty(TypeDescriptor.GetProperties(typeof(DesignerOptions)), propertyName);
        bool original = (bool)realProperty.GetValue(options)!;

        descriptor.SetValue(new object(), !original);
        Assert.Equal(!original, realProperty.GetValue(options));
        Assert.Equal(!original, descriptor.GetValue(null));

        descriptor.SetValue(null, original);
        Assert.Equal(original, realProperty.GetValue(options));
        Assert.Equal(original, descriptor.GetValue(null));
    }

    [Fact]
    public void ChildDescriptor_SetGridSize_UpdatesCompatibilityOptions()
    {
        // The grid size descriptor converts edits into the compatibility options object.
        WindowsFormsDesignerOptionService service = new();
        PropertyDescriptor descriptor = GetProperty(GetDesignerOptionsCollection(service).Properties, nameof(DesignerOptions.GridSize));

        Assert.Equal(typeof(Size), descriptor.PropertyType);
        descriptor.SetValue(null, new Size(12, 20));

        Assert.Equal(new Size(12, 20), service.CompatibilityOptions.GridSize);
        Assert.Equal(new Size(12, 20), descriptor.GetValue(null));
    }

    [Fact]
    public void RootDescriptors_AggregateChildDescriptorsBoundToSameOptions()
    {
        // The root of the option tree surfaces the DesignerOptions page's descriptors, and an edit
        // made through a root descriptor is seen by the child descriptor and the options object.
        WindowsFormsDesignerOptionService service = new();
        PropertyDescriptorCollection rootProperties = service.Options.Properties;
        PropertyDescriptorCollection childProperties = GetDesignerOptionsCollection(service).Properties;

        Assert.Equal(
            childProperties.Cast<PropertyDescriptor>().Select(p => p.Name).Order(),
            rootProperties.Cast<PropertyDescriptor>().Select(p => p.Name).Order());

        GetProperty(rootProperties, nameof(DesignerOptions.SnapToGrid)).SetValue(null, false);
        GetProperty(rootProperties, nameof(DesignerOptions.GridSize)).SetValue(null, new Size(4, 6));

        Assert.False(service.CompatibilityOptions.SnapToGrid);
        Assert.Equal(new Size(4, 6), service.CompatibilityOptions.GridSize);
        Assert.Equal(false, GetProperty(childProperties, nameof(DesignerOptions.SnapToGrid)).GetValue(null));
        Assert.Equal(new Size(4, 6), GetProperty(childProperties, nameof(DesignerOptions.GridSize)).GetValue(null));
    }

    [Fact]
    public void IDesignerOptionService_GetAndSetOptionValue_UseCompatibilityOptions()
    {
        // Hosts query options by page and value name; those lookups must read and write the
        // compatibility options instance.
        WindowsFormsDesignerOptionService service = new();
        IDesignerOptionService optionService = service;

        service.CompatibilityOptions.UseSnapLines = true;
        Assert.Equal(true, optionService.GetOptionValue(PageName, nameof(DesignerOptions.UseSnapLines)));

        optionService.SetOptionValue(PageName, nameof(DesignerOptions.ShowGrid), false);
        optionService.SetOptionValue(PageName, nameof(DesignerOptions.GridSize), new Size(10, 14));

        Assert.False(service.CompatibilityOptions.ShowGrid);
        Assert.Equal(false, optionService.GetOptionValue(PageName, nameof(DesignerOptions.ShowGrid)));
        Assert.Equal(new Size(10, 14), service.CompatibilityOptions.GridSize);
        Assert.Equal(new Size(10, 14), optionService.GetOptionValue(PageName, nameof(DesignerOptions.GridSize)));
    }

    [Theory]
    [InlineData(PageName, "NoSuchOption")]
    [InlineData("NoSuchPage", nameof(DesignerOptions.ShowGrid))]
    public void IDesignerOptionService_UnknownOption_ReturnsNullAndSetIsIgnored(string pageName, string valueName)
    {
        // Requests for an option that is not in the tree are ignored rather than changing an
        // unrelated compatibility option.
        WindowsFormsDesignerOptionService service = new();
        IDesignerOptionService optionService = service;
        service.CompatibilityOptions.ShowGrid = true;

        Assert.Null(optionService.GetOptionValue(pageName, valueName));
        optionService.SetOptionValue(pageName, valueName, false);

        Assert.True(service.CompatibilityOptions.ShowGrid);
        Assert.Equal(true, optionService.GetOptionValue(PageName, nameof(DesignerOptions.ShowGrid)));
    }

    [Fact]
    public void OverriddenCompatibilityOptions_DescriptorsBindToOverrideInstance()
    {
        // A derived service that supplies its own options object gets descriptors for that object,
        // including properties declared by a derived options type.
        CustomOptionsService service = new();
        PropertyDescriptorCollection properties = GetDesignerOptionsCollection(service).Properties;

        GetProperty(properties, nameof(CustomDesignerOptions.CustomSetting)).SetValue(null, "updated");
        GetProperty(properties, nameof(DesignerOptions.UseSmartTags)).SetValue(null, true);

        Assert.Equal("updated", service.Custom.CustomSetting);
        Assert.True(service.Custom.UseSmartTags);
        Assert.Equal("updated", ((IDesignerOptionService)service).GetOptionValue(PageName, nameof(CustomDesignerOptions.CustomSetting)));
    }

    [Fact]
    public void ChildDescriptors_PreserveBrowsableMetadata()
    {
        // Wrapped descriptors keep the options type's metadata so property grids hide in-situ
        // editing while showing the other options.
        WindowsFormsDesignerOptionService service = new();
        PropertyDescriptorCollection properties = GetDesignerOptionsCollection(service).Properties;

        Assert.False(GetProperty(properties, nameof(DesignerOptions.EnableInSituEditing)).IsBrowsable);
        Assert.True(GetProperty(properties, nameof(DesignerOptions.GridSize)).IsBrowsable);
        Assert.True(GetProperty(properties, nameof(DesignerOptions.ShowGrid)).IsBrowsable);
        Assert.False(GetProperty(properties, nameof(DesignerOptions.ShowGrid)).IsReadOnly);
    }

    private static DesignerOptionService.DesignerOptionCollection GetDesignerOptionsCollection(DesignerOptionService service)
    {
        DesignerOptionService.DesignerOptionCollection? collection = service.Options[PageName];
        Assert.NotNull(collection);
        return collection;
    }

    private static PropertyDescriptor GetProperty(PropertyDescriptorCollection properties, string name)
    {
        PropertyDescriptor? descriptor = properties[name];
        Assert.NotNull(descriptor);
        return descriptor;
    }

    private sealed class CustomDesignerOptions : DesignerOptions
    {
        public string CustomSetting { get; set; } = "initial";
    }

    private sealed class CustomOptionsService : WindowsFormsDesignerOptionService
    {
        public CustomDesignerOptions Custom { get; } = new();

        public override DesignerOptions CompatibilityOptions => Custom;
    }
}
