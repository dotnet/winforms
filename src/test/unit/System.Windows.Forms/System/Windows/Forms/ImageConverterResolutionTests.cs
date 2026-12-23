// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Drawing;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Exercises image-list resolution through ordinary property descriptors without creating controls.
/// </summary>
public class ImageConverterResolutionTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void GetStandardValues_RelatedImageList_SelectsDeclaredList(bool useKeys, bool nested)
    {
        // A related descriptor must select its direct or dotted list, not the first image-list property.
        using Bitmap bitmap = new(16, 16);
        using ImageList decoy = new();
        using ImageList images = new();
        decoy.Images.Add("decoy", bitmap);
        images.Images.Add("first", bitmap);
        images.Images.Add("second", bitmap);
        ImageOwner owner = new() { Decoy = decoy, Images = images };
        object instance = nested ? new RelatedChild { Parent = owner, Decoy = decoy } : owner;
        string propertyName = nested ? nameof(RelatedChild.Index) : nameof(ImageOwner.Index);
        DescriptorContext context = new(instance, TypeDescriptor.GetProperties(instance)[propertyName]);
        TypeConverter converter = CreateTreeConverter(useKeys);

        converter.GetStandardValues(context)!.Cast<object>().Should().Equal(ExpectedValues(useKeys));
        decoy.HandleCreated.Should().BeFalse();
        images.HandleCreated.Should().BeFalse();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void GetStandardValues_ParentChain_FindsList(bool useKeys, bool wrongRelatedType)
    {
        // Missing metadata and a non-image terminal descriptor both fall back to the Parent chain.
        using Bitmap bitmap = new(16, 16);
        using ImageList images = new();
        images.Images.Add("first", bitmap);
        images.Images.Add("second", bitmap);
        ImageOwner owner = new() { Decoy = images, Images = images };
        ParentChild child = new() { Parent = new ParentChild { Parent = owner } };
        PropertyDescriptor? property = wrongRelatedType
            ? TypeDescriptor.GetProperties(child)[nameof(ParentChild.Index)]
            : null;
        DescriptorContext context = new(child, property);
        TypeConverter converter = CreateTreeConverter(useKeys);

        converter.GetStandardValues(context)!.Cast<object>().Should().Equal(ExpectedValues(useKeys));
        images.HandleCreated.Should().BeFalse();
    }

    public static IEnumerable<TheoryDataRow<bool, object?>> MissingTreeListData()
    {
        foreach (bool useKeys in new[] { false, true })
        {
            yield return new(useKeys, null);
            yield return new(useKeys, new object());
            yield return new(useKeys, new ParentChild());
            yield return new(useKeys, new ImageOwner());
            yield return new(useKeys, Array.Empty<object>());
            yield return new(useKeys, new object[] { new ImageOwner(), new ImageOwner() });
        }
    }

    [Theory]
    [MemberData(nameof(MissingTreeListData))]
    public void GetStandardValues_WithoutQualifyingTreeList_ReturnsSentinels(bool useKeys, object? instance)
    {
        // Null instances, terminated parent chains and multi-selection must not supply image entries.
        TypeConverter converter = CreateTreeConverter(useKeys);
        DescriptorContext context = new(instance);

        converter.GetStandardValues(context)!.Cast<object>().Should().Equal(
            useKeys ? new object[] { string.Empty } : new object[] { -1, -2 });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GetStandardValues_TreeListReplacement_UsesCurrentList(bool useKeys)
    {
        // Reusing a converter/context must re-resolve the list and preserve previously returned snapshots.
        using Bitmap bitmap = new(16, 16);
        using ImageList decoy = new();
        using ImageList first = new();
        using ImageList replacement = new();
        decoy.Images.Add("decoy", bitmap);
        replacement.Images.Add("replacement", bitmap);
        ImageOwner owner = new() { Decoy = decoy, Images = first };
        DescriptorContext context = new(owner, TypeDescriptor.GetProperties(owner)[nameof(ImageOwner.Index)]);
        TypeConverter converter = CreateTreeConverter(useKeys);

        converter.GetStandardValues(context)!.Cast<object>().Should().Equal(
            useKeys ? new object[] { string.Empty } : new object[] { -1, -2 });
        first.Images.Add("first", bitmap);
        first.Images.Add("second", bitmap);
        TypeConverter.StandardValuesCollection original = converter.GetStandardValues(context)!;
        original.Cast<object>().Should().Equal(ExpectedValues(useKeys));

        first.Images.Clear();
        converter.GetStandardValues(context)!.Cast<object>().Should().Equal(
            useKeys ? new object[] { string.Empty } : new object[] { -1, -2 });
        owner.Images = replacement;
        converter.GetStandardValues(context)!.Cast<object>().Should().Equal(
            useKeys ? new object[] { "replacement", string.Empty } : new object[] { 0, -1, -2 });

        replacement.Images.Add("added", bitmap);
        converter.GetStandardValues(context)!.Cast<object>().Should().Equal(
            useKeys ? new object[] { "replacement", "added", string.Empty } : new object[] { 0, 1, -1, -2 });

        owner.Images = null;
        converter.GetStandardValues(context)!.Cast<object>().Should().Equal(
            useKeys ? new object[] { string.Empty } : new object[] { -1, -2 });
        original.Cast<object>().Should().Equal(ExpectedValues(useKeys));
        decoy.HandleCreated.Should().BeFalse();
        first.HandleCreated.Should().BeFalse();
        replacement.HandleCreated.Should().BeFalse();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GetStandardValues_MultipleTreeOwners_DoesNotUseTheirLists(bool useKeys)
    {
        // Even populated owners with valid related-list metadata are not merged for multi-selection.
        using Bitmap bitmap = new(16, 16);
        using ImageList images = new();
        images.Images.Add("first", bitmap);
        ImageOwner owner = new() { Images = images };
        DescriptorContext context = new(
            new object[] { owner, owner },
            TypeDescriptor.GetProperties(owner)[nameof(ImageOwner.Index)]);

        CreateTreeConverter(useKeys).GetStandardValues(context)!.Cast<object>().Should().Equal(
            useKeys ? new object[] { string.Empty } : new object[] { -1, -2 });
        images.HandleCreated.Should().BeFalse();
    }

    [Fact]
    public void GetStandardValues_UnnamedImage_PreservesSlotBeforeDefaultKey()
    {
        // An unnamed image keeps its null slot; it is distinct from the trailing empty default choice.
        using Bitmap bitmap = new(16, 16);
        using ImageList images = new();
        images.Images.Add("first", bitmap);
        images.Images.Add(bitmap);
        images.Images.Add("second", bitmap);
        ImageOwner owner = new() { Images = images };
        DescriptorContext context = new(owner, TypeDescriptor.GetProperties(owner)[nameof(ImageOwner.Index)]);
        TreeViewImageKeyConverter converter = new();

        converter.GetStandardValues(context).Cast<object?>().Should().Equal(new object?[] { "first", null, "second", string.Empty });
        images.HandleCreated.Should().BeFalse();
    }

    public static IEnumerable<TheoryDataRow<object?>> MissingStateListData()
    {
        yield return new((object?)null);
        yield return new(new object());
        yield return new(new StateItem());
        yield return new(new StateItem { ListView = new object() });
        yield return new(new StateItem { ListView = new StateOwner() });
        yield return new(Array.Empty<object>());
        yield return new(new object[] { new StateItem(), new StateItem() });
    }

    [Theory]
    [MemberData(nameof(MissingStateListData))]
    public void GetStandardValues_WithoutQualifyingStateList_ReturnsEmpty(object? instance)
    {
        // Missing ListView/StateImageList descriptors and multi-selection do not introduce a none sentinel.
        ListViewItemStateImageIndexConverter converter = new();

        converter.GetStandardValues(new DescriptorContext(instance)).Cast<object>().Should().BeEmpty();
    }

    [Fact]
    public void GetStandardValues_StateListReplacement_IgnoresOtherLists()
    {
        // Only ListView.StateImageList supplies indices, and replacement/removal must be visible immediately.
        using Bitmap bitmap = new(16, 16);
        using ImageList other = new();
        using ImageList first = new();
        using ImageList replacement = new();
        other.Images.Add(bitmap);
        replacement.Images.Add(bitmap);
        StateOwner owner = new() { ImageList = other };
        StateItem item = new() { ListView = owner };
        DescriptorContext context = new(item);
        ListViewItemStateImageIndexConverter converter = new();

        converter.GetStandardValues(context).Cast<object>().Should().BeEmpty();
        owner.StateImageList = first;
        converter.GetStandardValues(context).Cast<object>().Should().BeEmpty();
        first.Images.Add(bitmap);
        first.Images.Add(bitmap);
        converter.GetStandardValues(new DescriptorContext(new object[] { item, item })).Cast<object>().Should().BeEmpty();
        converter.GetStandardValues(new DescriptorContext(owner)).Cast<object>().Should().BeEmpty();
        TypeConverter.StandardValuesCollection original = converter.GetStandardValues(context);
        original.Cast<int>().Should().Equal(0, 1);

        first.Images.Clear();
        converter.GetStandardValues(context).Cast<object>().Should().BeEmpty();
        owner.StateImageList = replacement;
        converter.GetStandardValues(context).Cast<int>().Should().Equal(0);
        replacement.Images.Add(bitmap);
        converter.GetStandardValues(context).Cast<int>().Should().Equal(0, 1);
        owner.StateImageList = null;
        converter.GetStandardValues(context).Cast<object>().Should().BeEmpty();
        original.Cast<int>().Should().Equal(0, 1);
        other.HandleCreated.Should().BeFalse();
        first.HandleCreated.Should().BeFalse();
        replacement.HandleCreated.Should().BeFalse();
    }

    private static TypeConverter CreateTreeConverter(bool useKeys)
        => useKeys ? new TreeViewImageKeyConverter() : new TreeViewImageIndexConverter();

    private static object[] ExpectedValues(bool useKeys)
        => useKeys ? ["first", "second", string.Empty] : [0, 1, -1, -2];

    /// <summary>
    ///  Supplies an instance and optional related-property metadata to the converters.
    /// </summary>
    private sealed class DescriptorContext(object? instance, PropertyDescriptor? property = null) : ITypeDescriptorContext
    {
        public object? Instance => instance;
        public PropertyDescriptor? PropertyDescriptor => property;
        public IContainer? Container => null;
        public object? GetService(Type serviceType) => null;
        public bool OnComponentChanging() => false;
        public void OnComponentChanged() { }
    }

    /// <summary>
    ///  Exposes competing image lists so attribute-based resolution is distinguishable from fallback.
    /// </summary>
    private sealed class ImageOwner
    {
        public ImageList? Decoy { get; set; }
        public ImageList? Images { get; set; }

        [RelatedImageList(nameof(Images))]
        public int Index { get; set; }
    }

    /// <summary>
    ///  Exposes dotted related-list metadata alongside an unrelated local image list.
    /// </summary>
    private sealed class RelatedChild
    {
        public ImageOwner? Parent { get; set; }
        public ImageList? Decoy { get; set; }

        [RelatedImageList("Parent.Images")]
        public int Index { get; set; }
    }

    /// <summary>
    ///  Provides a parent chain and a non-image terminal descriptor for fallback discovery.
    /// </summary>
    private sealed class ParentChild
    {
        public object? Parent { get; set; }
        public string Name => "not an image list";

        [RelatedImageList(nameof(Name))]
        public int Index { get; set; }
    }

    /// <summary>
    ///  Models only the owning-list descriptor read by the state-image converter.
    /// </summary>
    private sealed class StateItem
    {
        public object? ListView { get; set; }
    }

    /// <summary>
    ///  Distinguishes the state image list from other image-list properties.
    /// </summary>
    private sealed class StateOwner
    {
        public ImageList? ImageList { get; set; }
        public ImageList? StateImageList { get; set; }
    }
}
