// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Drawing;
using System.Drawing.Design;
using Moq;

namespace System.Windows.Forms.Design.Tests;

public class ImageIndexEditorTests
{
    private readonly ImageIndexEditor _editor = new();
    private ITypeDescriptorContext? _context = new Mock<ITypeDescriptorContext>().Object;

    [Theory]
    [BoolData]
    public void GetPaintValueSupported_WhenContextIsNullOrNot_ReturnsTrue(bool hasContext)
    {
        _context = hasContext ? _context : null;

        bool result = _editor.GetPaintValueSupported(_context);

        result.Should().BeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Text")]
    [InlineData(1)]
    public void PaintValue_WithStringOrIntOrNull_DoesNotThrow(object? value)
    {
        using Bitmap bitmap = new(10, 10);
        using var graphics = Graphics.FromImage(bitmap);
        PaintValueEventArgs paintValueEventArgs = new(_context, value, graphics, new Rectangle(0, 0, 10, 10));

        Action action = () => _editor.PaintValue(paintValueEventArgs);

        action.Should().NotThrow();
    }

    // The image index editor follows a property's RelatedImageList path to find the ImageList it indexes:
    // a direct path resolves on the same instance, a dotted path walks to the owning object.
    [Fact]
    public void GetImageListProperty_FollowsRelatedImageListPath()
    {
        using ImageList imageList = new();
        using TreeView treeView = new() { ImageList = imageList };
        object? instance = treeView;

        PropertyDescriptor? property = ImageIndexEditor.GetImageListProperty(TypeDescriptor.GetProperties(treeView)[nameof(TreeView.ImageIndex)]!, ref instance);

        property.Should().NotBeNull();
        property!.Name.Should().Be(nameof(TreeView.ImageList));
        instance.Should().BeSameAs(treeView);
        property.GetValue(instance).Should().BeSameAs(imageList);

        using ToolStrip toolStrip = new() { ImageList = imageList };
        ToolStripButton button = new();
        toolStrip.Items.Add(button);
        instance = button;

        property = ImageIndexEditor.GetImageListProperty(TypeDescriptor.GetProperties(button)[nameof(ToolStripItem.ImageIndex)]!, ref instance);

        property.Should().NotBeNull();
        property!.Name.Should().Be(nameof(ToolStrip.ImageList));
        instance.Should().BeSameAs(toolStrip);
        property.GetValue(instance).Should().BeSameAs(imageList);
    }

    // The path's final segment is the property named by the metadata, not a fixed "ImageList" name.
    [Fact]
    public void GetImageListProperty_CustomPropertyName_ResolvesNamedImageList()
    {
        using ImageList imageList = new();
        ImageListMetadataHost host = new() { Images = imageList };
        object? instance = host;

        PropertyDescriptor? property = ImageIndexEditor.GetImageListProperty(TypeDescriptor.GetProperties(host)[nameof(ImageListMetadataHost.ValidPath)]!, ref instance);

        property.Should().NotBeNull();
        property!.Name.Should().Be(nameof(ImageListMetadataHost.Images));
        instance.Should().BeSameAs(host);
        property.GetValue(instance).Should().BeSameAs(imageList);
    }

    // Without a resolvable image list (no attribute, a null path, or a path that does not end at an
    // ImageList) the editor finds no image list and leaves the instance unchanged.
    [Theory]
    [InlineData(nameof(ImageListMetadataHost.NoAttribute))]
    [InlineData(nameof(ImageListMetadataHost.NullPath))]
    [InlineData(nameof(ImageListMetadataHost.NonImageListPath))]
    public void GetImageListProperty_WithoutResolvableImageList_ReturnsNull(string propertyName)
    {
        using ImageList imageList = new();
        ImageListMetadataHost host = new() { Images = imageList };
        object? instance = host;

        PropertyDescriptor? property = ImageIndexEditor.GetImageListProperty(TypeDescriptor.GetProperties(host)[propertyName]!, ref instance);

        property.Should().BeNull();
        instance.Should().BeSameAs(host);
    }

    // Multi-selection is not supported: the editor returns before reading the property's metadata.
    [Fact]
    public void GetImageListProperty_MultiSelection_ReturnsNullWithoutReadingMetadata()
    {
        Mock<PropertyDescriptor> property = new(MockBehavior.Strict, nameof(ImageListMetadataHost.ValidPath), Array.Empty<Attribute>());
        object[] selection = [new ImageListMetadataHost(), new ImageListMetadataHost()];
        object? instance = selection;

        ImageIndexEditor.GetImageListProperty(property.Object, ref instance).Should().BeNull();

        instance.Should().BeSameAs(selection);
    }

    public class ImageListMetadataHost
    {
        public ImageList? Images { get; set; }

        public string Label { get; set; } = string.Empty;

        public int NoAttribute { get; set; }

        [RelatedImageList(null)]
        public int NullPath { get; set; }

        [RelatedImageList(nameof(Label))]
        public int NonImageListPath { get; set; }

        [RelatedImageList(nameof(Images))]
        public int ValidPath { get; set; }
    }
}
