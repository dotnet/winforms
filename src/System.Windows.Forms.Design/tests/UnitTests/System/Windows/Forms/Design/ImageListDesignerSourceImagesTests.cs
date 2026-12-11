// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing;
using System.Runtime.Serialization;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Tests the source images and smart tags of a hosted ImageList designer.
/// </summary>
public sealed class ImageListDesignerSourceImagesTests
{
    [StaFact]
    public void SmartTags_RebuildingImages_PreservesSourcesAndSerializedImageData()
    {
        // Lower the color depth and shrink the images, restoring each setting in the same design session.
        Size originalSize = new(16, 16);
        Size reducedSize = new(1, 1);
        Color firstColor = Color.FromArgb(43, 107, 191);
        Color secondColor = Color.FromArgb(211, 121, 51);
        Point accent = new(originalSize.Width - 1, originalSize.Height - 1);
        using Bitmap first = CreateSource(firstColor, secondColor);
        using Bitmap second = CreateSource(secondColor, firstColor);
        using DesignSurface surface = new(typeof(RootComponent));
        Assert.True(surface.IsLoaded);
        IDesignerHost host = Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
        var imageList = Assert.IsType<ImageList>(host.CreateComponent(typeof(ImageList)));
        var designer = Assert.IsType<ImageListDesigner>(host.GetDesigner(imageList));
        var actions = Assert.IsType<ImageListActionList>(Assert.Single(designer.ActionLists.Cast<DesignerActionList>()));
        PropertyDescriptorCollection properties = TypeDescriptor.GetProperties(imageList);
        PropertyDescriptor imagesProperty = properties[nameof(ImageList.Images)]!;
        PropertyDescriptor streamProperty = properties[nameof(ImageList.ImageStream)]!;
        Assert.Null(streamProperty.GetValue(imageList));

        var originals = Assert.IsType<ImageListDesigner.OriginalImageCollection>(imagesProperty.GetValue(imageList));
        ImageListImage keyed = new(first, "source");
        ImageListImage unkeyed = new(second);
        originals.AddRange([keyed, unkeyed]);
        originals.SetKeyName(0, "renamed");

        byte[] initialData = SerializeImages();
        AssertSourcesAndKeys();

        IComponentChangeService changes = Assert.IsAssignableFrom<IComponentChangeService>(
            surface.GetService(typeof(IComponentChangeService)));
        List<(string Phase, string? Name, object? OldValue, object? NewValue, object? ObservedValue)> notifications = [];
        changes.ComponentChanging += (_, e) =>
        {
            if (ReferenceEquals(e.Component, imageList))
            {
                Assert.Equal(2, imageList.Images.Count);
                notifications.Add(("Changing", e.Member?.Name, null, null, (e.Member as PropertyDescriptor)?.GetValue(imageList)));
            }
        };
        changes.ComponentChanged += (_, e) =>
        {
            if (ReferenceEquals(e.Component, imageList))
            {
                Assert.Equal(2, imageList.Images.Count);
                notifications.Add(("Changed", e.Member?.Name, e.OldValue, e.NewValue, (e.Member as PropertyDescriptor)?.GetValue(imageList)));
            }
        };

        actions.ColorDepth = ColorDepth.Depth16Bit;
        Assert.Equal(ColorDepth.Depth16Bit, imageList.ColorDepth);
        using (var reducedDepth = Assert.IsType<Bitmap>(imageList.Images[0]))
        {
            Assert.Equal(originalSize, reducedDepth.Size);
            Assert.NotEqual(firstColor.ToArgb(), reducedDepth.GetPixel(0, 0).ToArgb());
        }

        Assert.False(initialData.AsSpan().SequenceEqual(SerializeImages()));
        AssertSourcesAndKeys();

        actions.ColorDepth = ColorDepth.Depth32Bit;
        Assert.Equal(ColorDepth.Depth32Bit, imageList.ColorDepth);
        AssertRestoredImages();

        actions.ImageSize = reducedSize;
        Assert.Equal(reducedSize, imageList.ImageSize);
        using (var reduced = Assert.IsType<Bitmap>(imageList.Images[0]))
        {
            Assert.Equal(reducedSize, reduced.Size);
        }

        Assert.False(initialData.AsSpan().SequenceEqual(SerializeImages()));
        AssertSourcesAndKeys();

        actions.ImageSize = originalSize;
        Assert.Equal(originalSize, imageList.ImageSize);
        AssertRestoredImages();

        Assert.Equal(
            [
                ("Changing", nameof(ImageList.ColorDepth), null, null, ColorDepth.Depth32Bit),
                ("Changed", nameof(ImageList.ColorDepth), ColorDepth.Depth32Bit, ColorDepth.Depth16Bit, ColorDepth.Depth16Bit),
                ("Changing", nameof(ImageList.ColorDepth), null, null, ColorDepth.Depth16Bit),
                ("Changed", nameof(ImageList.ColorDepth), ColorDepth.Depth16Bit, ColorDepth.Depth32Bit, ColorDepth.Depth32Bit),
                ("Changing", nameof(ImageList.ImageSize), null, null, originalSize),
                ("Changed", nameof(ImageList.ImageSize), originalSize, reducedSize, reducedSize),
                ("Changing", nameof(ImageList.ImageSize), null, null, reducedSize),
                ("Changed", nameof(ImageList.ImageSize), reducedSize, originalSize, originalSize)
            ],
            notifications);

        Bitmap CreateSource(Color background, Color foreground)
        {
            Bitmap bitmap = new(originalSize.Width, originalSize.Height);
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                graphics.Clear(background);
            }

            bitmap.SetPixel(accent.X, accent.Y, foreground);

            return bitmap;
        }

        void AssertSourcesAndKeys()
        {
            Assert.Same(originals, imagesProperty.GetValue(imageList));
            Assert.Equal(2, originals.Count);
            Assert.Same(keyed, originals[0]);
            Assert.Same(unkeyed, originals[1]);
            Assert.Same(first, originals[0].Image);
            Assert.Same(second, originals[1].Image);
            Assert.Equal("renamed", originals[0].Name);
            Assert.Empty(originals[1].Name);
            Assert.Equal(new[] { "renamed", string.Empty }, imageList.Images.Keys.Cast<string>());
        }

        void AssertRestoredImages()
        {
            AssertSourcesAndKeys();
            using var restoredFirst = Assert.IsType<Bitmap>(imageList.Images[0]);
            using var restoredSecond = Assert.IsType<Bitmap>(imageList.Images[1]);
            Assert.Equal(originalSize, restoredFirst.Size);
            Assert.Equal(originalSize, restoredSecond.Size);
            Assert.Equal(firstColor.ToArgb(), restoredFirst.GetPixel(0, 0).ToArgb());
            Assert.Equal(secondColor.ToArgb(), restoredFirst.GetPixel(accent.X, accent.Y).ToArgb());
            Assert.Equal(secondColor.ToArgb(), restoredSecond.GetPixel(0, 0).ToArgb());
            Assert.Equal(firstColor.ToArgb(), restoredSecond.GetPixel(accent.X, accent.Y).ToArgb());
            Assert.Equal(initialData, SerializeImages());
        }

        byte[] SerializeImages()
        {
            using var streamer = Assert.IsType<ImageListStreamer>(streamProperty.GetValue(imageList));
            SerializationInfo info = new(typeof(ImageListStreamer), new FormatterConverter());
            streamer.GetObjectData(info, default);
            byte[] data = Assert.IsType<byte[]>(info.GetValue("Data", typeof(byte[])));
            Assert.NotEmpty(data);

            return data;
        }
    }

    /// <summary>
    ///  Provides a nonvisual root so loading the designer does not activate a document designer.
    /// </summary>
    [Designer(typeof(RootDesigner), typeof(IRootDesigner))]
    private sealed class RootComponent : Component;

    /// <summary>
    ///  Hosts the component without creating a design view.
    /// </summary>
    private sealed class RootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }
}
