// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel;
using System.Reflection;

namespace System.Drawing.Design.Tests;

/// <summary>
///  Tests the metadata and mutation rules of a toolbox item.
/// </summary>
public class ToolboxItemMetadataTests
{
    [Theory]
    [InlineData(typeof(AttributedComponent), ToolboxItemFilterType.Allow)]
    [InlineData(typeof(ExplicitlyFilteredComponent), ToolboxItemFilterType.Require)]
    public void ToolboxItem_Ctor_Type_InitializesMetadataAndFilters(Type type, ToolboxItemFilterType expectedFilterType)
    {
        // A typed toolbox item derives its metadata and adds a full-name filter only when it is missing.
        ToolboxItem item = new(type);

        Assert.Equal(type.FullName, item.TypeName);
        Assert.Equal(type.Name, item.DisplayName);
        Assert.Equal(type.Assembly.FullName, item.AssemblyName?.FullName);
        Assert.Equal(type.Assembly.GetCustomAttribute<AssemblyCompanyAttribute>()!.Company, item.Company);
        Assert.Equal("Component description", item.Description);

        AssemblyName[] dependencies = Assert.IsType<AssemblyName[]>(item.DependentAssemblies);
        Assert.Single(dependencies, name => name.FullName == type.Assembly.FullName);
        Assert.Single(dependencies, name => name.Name == typeof(Component).Assembly.GetName().Name);

        Assert.Equal(2, item.Filter.Count);
        IEnumerable<ToolboxItemFilterAttribute> filters = item.Filter.Cast<ToolboxItemFilterAttribute>();
        Assert.Equal(expectedFilterType, Assert.Single(filters, filter => filter.FilterString == type.FullName).FilterType);
        Assert.Equal(ToolboxItemFilterType.Prevent, Assert.Single(filters, filter => filter.FilterString == "Other").FilterType);
    }

    [Fact]
    public void ToolboxItem_Properties_FilterAssignment_FiltersAndCopiesSource()
    {
        // Editing the source collection after assignment cannot change the accepted toolbox filters.
        ToolboxItem item = new();
        ToolboxItemFilterAttribute first = new("First", ToolboxItemFilterType.Require);
        ToolboxItemFilterAttribute second = new("Second", ToolboxItemFilterType.Prevent);
        ArrayList source = [first, null, "Not a filter", second];

        item.Properties.Add(nameof(ToolboxItem.Filter), source);
        source.Clear();
        source.Add(new ToolboxItemFilterAttribute("Replacement"));

        Assert.Collection(item.Filter.Cast<ToolboxItemFilterAttribute>(),
            filter => Assert.Same(first, filter),
            filter => Assert.Same(second, filter));
    }

    [Fact]
    public void ToolboxItem_Properties_AssemblyNameRead_ReturnsIsolatedCopies()
    {
        // Mutating assembly names returned by either indexed read path leaves the stored identity intact.
        ToolboxItem item = new()
        {
            AssemblyName = new AssemblyName("Original, Version=1.2.3.4")
        };
        AssemblyName propertyCopy = Assert.IsType<AssemblyName>(item.AssemblyName);
        AssemblyName dictionaryCopy = Assert.IsType<AssemblyName>(item.Properties[nameof(ToolboxItem.AssemblyName)]);

        propertyCopy.Name = "Property edit";
        dictionaryCopy.Version = new Version(9, 0);

        Assert.Equal("Original, Version=1.2.3.4", item.AssemblyName?.FullName);
        Assert.Equal("1.2.3.4", item.Version);
    }

    [Fact]
    public void ToolboxItem_Properties_RemoveAndClear_RestoreStableDefaults()
    {
        // Removing metadata restores defaults without adding entries or creating a new properties dictionary.
        ToolboxItem item = new();
        IDictionary properties = item.Properties;
        ICollection defaultFilter = item.Filter;
        item.Filter = new[] { new ToolboxItemFilterAttribute("Custom") };
        Assert.NotEmpty(item.Filter);

        properties.Remove(nameof(ToolboxItem.Filter));

        Assert.Same(defaultFilter, item.Filter);
        Assert.Empty(item.Filter);
        Assert.Empty(properties);

        item.DisplayName = "Custom name";
        item.TypeName = "Custom type";
        item.IsTransient = true;
        item.Filter = new[] { new ToolboxItemFilterAttribute("Custom") };
        properties.Clear();

        Assert.Same(properties, item.Properties);
        Assert.Empty(item.DisplayName);
        Assert.Empty(item.TypeName);
        Assert.False(item.IsTransient);
        Assert.Same(defaultFilter, item.Filter);
        Assert.Empty(properties);
    }

    [Fact]
    public void ToolboxItem_Lock_PreventsWritesThroughRetainedProperties()
    {
        // Locking preserves readable metadata but blocks all writes through an already obtained property bag.
        ToolboxItem item = new() { DisplayName = "Original" };
        IDictionary properties = item.Properties;

        item.Lock();

        Assert.True(properties.IsReadOnly);
        Assert.True(properties.IsFixedSize);
        Assert.Throws<InvalidOperationException>(() => item.DisplayName = "Changed");
        Assert.Throws<InvalidOperationException>(() => properties[nameof(ToolboxItem.DisplayName)] = "Changed");
        Assert.Throws<InvalidOperationException>(() => properties.Add(nameof(ToolboxItem.TypeName), "New type"));
        Assert.Throws<InvalidOperationException>(() => properties.Remove(nameof(ToolboxItem.DisplayName)));
        Assert.Throws<InvalidOperationException>(properties.Clear);
        Assert.Equal("Original", item.DisplayName);
        Assert.Equal("Original", properties[nameof(ToolboxItem.DisplayName)]);
        Assert.Single(properties);
    }

    /// <summary>
    ///  Supplies metadata without an explicit full-name filter.
    /// </summary>
    [Description("Component description")]
    [ToolboxItemFilter("Other", ToolboxItemFilterType.Prevent)]
    private class AttributedComponent : Component
    {
    }

    /// <summary>
    ///  Supplies an explicit full-name filter in addition to inherited metadata.
    /// </summary>
    [ToolboxItemFilter("System.Drawing.Design.Tests.ToolboxItemMetadataTests+ExplicitlyFilteredComponent", ToolboxItemFilterType.Require)]
    private sealed class ExplicitlyFilteredComponent : AttributedComponent
    {
    }
}
