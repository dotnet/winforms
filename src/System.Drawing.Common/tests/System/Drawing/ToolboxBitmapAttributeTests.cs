// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Imaging;

#pragma warning disable CA1050 // Declare types in namespaces
public class ClassWithNoNamespace { }
#pragma warning restore CA1050

namespace System.Drawing.Tests
{
    public class bitmap_173x183_indexed_8bit { }

    public class Icon_toolboxBitmapAttributeTest { }

    public class ToolboxBitmapAttributeTests
    {
        private static Size s_defaultSize = new(16, 16);

        private static void AssertDefaultSize(Image image)
        {
            Assert.Equal(s_defaultSize, image.Size);
        }

        public static IEnumerable<TheoryDataRow<string?, Size>> Ctor_FileName_TestData()
        {
            yield return new(null, new Size(0, 0));
            yield return new(Helpers.GetTestBitmapPath("bitmap_173x183_indexed_8bit.bmp"), new Size(173, 183));
            yield return new(Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico"), new Size(16, 16));
            yield return new(Helpers.GetTestBitmapPath("invalid.ico"), new Size(0, 0));

            // A file that does not exist falls back to the default component image.
            yield return new(Helpers.GetTestBitmapPath("does_not_exist.bmp"), new Size(0, 0));
        }

        [Theory]
        [MemberData(nameof(Ctor_FileName_TestData))]
        public void Ctor_FileName(string? fileName, Size size)
        {
            ToolboxBitmapAttribute attribute = new(fileName);

            using Image image = attribute.GetImage(null);
            if (size == Size.Empty)
            {
                AssertDefaultSize(image);
            }
            else
            {
                Assert.Equal(size, image.Size);
            }
        }

        [Theory]
        [InlineData(null, -1, -1)]
        [InlineData(typeof(ClassWithNoNamespace), -1, -1)]
        [InlineData(typeof(bitmap_173x183_indexed_8bit), 173, 183)]
        [InlineData(typeof(ToolboxBitmapAttributeTests), -1, -1)]
        public void Ctor_Type(Type? type, int width, int height)
        {
            ToolboxBitmapAttribute attribute = new(type);
            using Image image = attribute.GetImage(type);
            if (width == -1 && height == -1)
            {
                AssertDefaultSize(image);
            }
            else
            {
                Assert.Equal(new Size(width, height), image.Size);
            }
        }

        [Theory]
        [InlineData(null, null, -1, -1)]
        [InlineData(null, "invalid.ico", -1, -1)]
        [InlineData(typeof(ClassWithNoNamespace), null, -1, -1)]
        [InlineData(typeof(ToolboxBitmapAttributeTests), "", -1, -1)]
        [InlineData(typeof(ToolboxBitmapAttributeTests), null, -1, -1)]
        [InlineData(typeof(ToolboxBitmapAttributeTests), "invalid.ico", -1, -1)]
        [InlineData(typeof(ToolboxBitmapAttributeTests), "48x48_multiple_entries_4bit", 16, 16)]
        [InlineData(typeof(ToolboxBitmapAttributeTests), "48x48_multiple_entries_4bit.ico", 16, 16)]
        [InlineData(typeof(ToolboxBitmapAttributeTests), "empty.file", -1, -1)]
        [InlineData(typeof(ToolboxBitmapAttributeTests), "bitmap_173x183_indexed_8bit", 173, 183)]
        [InlineData(typeof(ToolboxBitmapAttributeTests), "bitmap_173x183_indexed_8bit.bmp", 173, 183)]
        public void Ctor_Type_String(Type? type, string? fileName, int width, int height)
        {
            ToolboxBitmapAttribute attribute = new(type, fileName);

            using Image image = attribute.GetImage(type, fileName, false);
            if (width == -1 && height == -1)
            {
                AssertDefaultSize(image);
            }
            else
            {
                Assert.Equal(new Size(width, height), image.Size);
            }
        }

        [Theory]
        [InlineData("bitmap_173x183_indexed_8bit.bmp", 173, 183)]
        [InlineData("48x48_multiple_entries_4bit.ico", 16, 16)]
        public void GetImage_TypeFileNameBool_ReturnsExpected(string fileName, int width, int height)
        {
            ToolboxBitmapAttribute attribute = new((string)null);
            using (Image image = attribute.GetImage(typeof(ToolboxBitmapAttributeTests), fileName, large: true))
            {
                Assert.Equal(new Size(32, 32), image.Size);
            }

            using (Image image = attribute.GetImage(typeof(ToolboxBitmapAttributeTests), fileName, large: false))
            {
                Assert.Equal(new Size(width, height), image.Size);
            }
        }

        [Fact]
        public void GetImage_NullComponent_ReturnsNull()
        {
            ToolboxBitmapAttribute attribute = new((string)null);
            Assert.Null(attribute.GetImage((object)null));
            Assert.Null(attribute.GetImage((object)null, true));
        }

        [Fact]
        public void GetImage_Component_ReturnsExpected()
        {
            ToolboxBitmapAttribute attribute = new((string)null);

            using Image smallImage = attribute.GetImage(new bitmap_173x183_indexed_8bit(), large: false);
            Assert.Equal(new Size(173, 183), smallImage.Size);

            using Image largeImage = attribute.GetImage(new bitmap_173x183_indexed_8bit(), large: true);
            Assert.Equal(new Size(32, 32), largeImage.Size);
        }

        [Fact]
        public void GetImage_Default_ReturnsExpected()
        {
            ToolboxBitmapAttribute attribute = ToolboxBitmapAttribute.Default;

            using (Image image = attribute.GetImage(typeof(ToolboxBitmapAttributeTests), "bitmap_173x183_indexed_8bit", large: true))
            {
                Assert.Equal(new Size(32, 32), image.Size);
            }

            using (Image image = attribute.GetImage(typeof(ToolboxBitmapAttributeTests), "bitmap_173x183_indexed_8bit", large: false))
            {
                Assert.Equal(new Size(173, 183), image.Size);
            }
        }

        [Theory]
        [InlineData(typeof(Icon_toolboxBitmapAttributeTest), 256, 256)]
        public void GetImage_NoExtension(Type type, int width, int height)
        {
            ToolboxBitmapAttribute attribute = new(type);
            using Image image = attribute.GetImage(type);
            if (width == -1 && height == -1)
            {
                AssertDefaultSize(image);
            }
            else
            {
                Assert.Equal(new Size(width, height), image.Size);
            }
        }

        public static IEnumerable<TheoryDataRow<ToolboxBitmapAttribute, object?, bool>> Equals_TestData()
        {
            yield return new(ToolboxBitmapAttribute.Default, ToolboxBitmapAttribute.Default, true);
            yield return new(ToolboxBitmapAttribute.Default, new ToolboxBitmapAttribute(typeof(ToolboxBitmapAttribute), "bitmap_173x183_indexed_8bit"), true);

            // An attribute whose file does not exist has no images, just like Default.
            yield return new(ToolboxBitmapAttribute.Default, new ToolboxBitmapAttribute(Helpers.GetTestBitmapPath("does_not_exist.bmp")), true);

            // Equality compares image instances, so an attribute equals itself but not another attribute that
            // loaded its own copy of the same resource, nor Default.
            ToolboxBitmapAttribute loaded = new(typeof(bitmap_173x183_indexed_8bit));
            yield return new(loaded, loaded, true);
            yield return new(loaded, new ToolboxBitmapAttribute(typeof(bitmap_173x183_indexed_8bit)), false);
            yield return new(loaded, ToolboxBitmapAttribute.Default, false);
            yield return new(ToolboxBitmapAttribute.Default, loaded, false);

            yield return new(ToolboxBitmapAttribute.Default, new(), false);
            yield return new(ToolboxBitmapAttribute.Default, null, false);
        }

        // Equal attributes must also report equal hash codes.
        [Theory]
        [MemberData(nameof(Equals_TestData))]
        public void Equals_Other_ReturnsExpected(ToolboxBitmapAttribute attribute, object? other, bool expected)
        {
            Assert.Equal(expected, attribute.Equals(other));
            Assert.Equal(attribute.GetHashCode(), attribute.GetHashCode());

            if (expected)
            {
                Assert.Equal(attribute.GetHashCode(), other!.GetHashCode());
            }
        }

        // Resources are looked up next to the given type. A null name uses the type's simple name, a name without
        // a recognized extension tries the raw name, then ".bmp", then ".ico". Small bitmaps keep their natural
        // size, large bitmaps are resized to 32x32, and icons select their 16x16 or 32x32 entry.
        [Theory]
        [InlineData(typeof(bitmap_173x183_indexed_8bit), null, false, 173, 183)]
        [InlineData(typeof(bitmap_173x183_indexed_8bit), null, true, 32, 32)]
        [InlineData(typeof(Icon_toolboxBitmapAttributeTest), null, false, 256, 256)]
        [InlineData(typeof(Icon_toolboxBitmapAttributeTest), null, true, 32, 32)]
        [InlineData(typeof(ToolboxBitmapAttributeTests), "bitmap_173x183_indexed_8bit", false, 173, 183)]
        [InlineData(typeof(ToolboxBitmapAttributeTests), "bitmap_173x183_indexed_8bit", true, 32, 32)]
        [InlineData(typeof(ToolboxBitmapAttributeTests), "bitmap_173x183_indexed_8bit.bmp", false, 173, 183)]
        [InlineData(typeof(ToolboxBitmapAttributeTests), "bitmap_173x183_indexed_8bit.bmp", true, 32, 32)]
        [InlineData(typeof(ToolboxBitmapAttributeTests), "48x48_multiple_entries_4bit", false, 16, 16)]
        [InlineData(typeof(ToolboxBitmapAttributeTests), "48x48_multiple_entries_4bit", true, 32, 32)]
        [InlineData(typeof(ToolboxBitmapAttributeTests), "48x48_multiple_entries_4bit.ico", false, 16, 16)]
        [InlineData(typeof(ToolboxBitmapAttributeTests), "48x48_multiple_entries_4bit.ico", true, 32, 32)]
        [InlineData(typeof(ToolboxBitmapAttribute), "DefaultComponent.bmp", false, 16, 16)]
        public void GetImageFromResource_ExistingResource_ReturnsExpectedSize(Type type, string? imageName, bool large, int width, int height)
        {
            using Image image = ToolboxBitmapAttribute.GetImageFromResource(type, imageName, large, scaled: false)!;

            Assert.Equal(new Size(width, height), image.Size);
        }

        // When several resources share a name stem, a name without a recognized extension prefers the raw name,
        // then ".bmp", then ".ico", moving on when a resource exists but cannot be decoded; an explicit extension
        // only looks for that exact resource.
        [Theory]
        [InlineData("toolbox_lookup_raw", 256, 256)]
        [InlineData("toolbox_lookup_raw.bmp", 173, 183)]
        [InlineData("toolbox_lookup_bmp", 173, 183)]
        [InlineData("toolbox_lookup_bmp.ico", 16, 16)]
        [InlineData("toolbox_lookup_undecodable", 173, 183)]
        public void GetImageFromResource_SharedNameStem_UsesLookupOrder(string imageName, int width, int height)
        {
            using Image image = ToolboxBitmapAttribute.GetImageFromResource(
                typeof(ToolboxBitmapAttributeTests), imageName, large: false, scaled: false)!;

            Assert.Equal(new Size(width, height), image.Size);
        }

        // Missing types, missing resources, resources with the wrong extension and resources that cannot be
        // decoded all return null instead of throwing.
        [Theory]
        [InlineData(null, null)]
        [InlineData(null, "bitmap_173x183_indexed_8bit.bmp")]
        [InlineData(typeof(ClassWithNoNamespace), null)]
        [InlineData(typeof(ToolboxBitmapAttributeTests), null)]
        [InlineData(typeof(ToolboxBitmapAttributeTests), "")]
        [InlineData(typeof(ToolboxBitmapAttributeTests), "missing")]
        [InlineData(typeof(ToolboxBitmapAttributeTests), "missing.bmp")]
        [InlineData(typeof(ToolboxBitmapAttributeTests), "missing.ico")]
        [InlineData(typeof(ToolboxBitmapAttributeTests), "48x48_multiple_entries_4bit.bmp")]
        [InlineData(typeof(ToolboxBitmapAttributeTests), "bitmap_173x183_indexed_8bit.ico")]
        [InlineData(typeof(ToolboxBitmapAttributeTests), "empty.file")]
        [InlineData(typeof(ToolboxBitmapAttributeTests), "invalid.ico")]
        [InlineData(typeof(ToolboxBitmapAttribute), "bitmap_173x183_indexed_8bit.bmp")]
        public void GetImageFromResource_MissingOrInvalidResource_ReturnsNull(Type? type, string? imageName)
        {
            Assert.Null(ToolboxBitmapAttribute.GetImageFromResource(type!, imageName, large: false));
            Assert.Null(ToolboxBitmapAttribute.GetImageFromResource(type!, imageName, large: true));
        }

        // A bitmap resource has every pixel matching its bottom-left colour made transparent, so the toolbox
        // shows the component without its background; all other pixels keep their original colour.
        [Fact]
        public void GetImageFromResource_Bitmap_MakesBottomLeftColorTransparent()
        {
            using Bitmap original = new(Helpers.GetTestBitmapPath("bitmap_173x183_indexed_8bit.bmp"));
            using Bitmap image = (Bitmap)ToolboxBitmapAttribute.GetImageFromResource(
                typeof(ToolboxBitmapAttributeTests), "bitmap_173x183_indexed_8bit.bmp", large: false, scaled: false)!;

            Assert.Equal(PixelFormat.Format32bppArgb, image.PixelFormat);
            AssertBackgroundIsTransparent(original, image);
        }

        // An icon resource already carries its own transparency, so it is returned exactly as the matching icon
        // entry renders, without its bottom-left colour being made transparent.
        [Fact]
        public void GetImageFromResource_Icon_KeepsIconPixels()
        {
            using Icon icon = new(Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico"), new Size(16, 16));
            using Bitmap expected = icon.ToBitmap();
            using Bitmap image = (Bitmap)ToolboxBitmapAttribute.GetImageFromResource(
                typeof(ToolboxBitmapAttributeTests), "48x48_multiple_entries_4bit.ico", large: false, scaled: false)!;

            AssertPixelsEqual(expected, image);
        }

        // An icon file provides both images: the 16x16 entry as the small image and the 32x32 entry as the large
        // image, whatever the casing of the ".ico" extension. Both are cached, so repeated requests return the
        // same instances.
        [Theory]
        [InlineData(".ico")]
        [InlineData(".ICO")]
        public void GetImage_IconFile_ReturnsCachedSmallAndLargeEntries(string extension)
        {
            string fixturePath = Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico");
            using Icon smallIcon = new(fixturePath, new Size(16, 16));
            using Icon largeIcon = new(fixturePath, new Size(32, 32));
            using Bitmap expectedSmall = smallIcon.ToBitmap();
            using Bitmap expectedLarge = largeIcon.ToBitmap();

            // Copy the fixture so the file on disk has exactly the extension being tested.
            string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}{extension}");
            File.Copy(fixturePath, path);
            try
            {
                ToolboxBitmapAttribute attribute = new(path);
                Type type = typeof(ToolboxBitmapAttributeTests);

                using Bitmap small = (Bitmap)attribute.GetImage(type, large: false)!;
                using Bitmap large = (Bitmap)attribute.GetImage(type, large: true)!;

                AssertPixelsEqual(expectedSmall, small);
                AssertPixelsEqual(expectedLarge, large);
                Assert.Same(small, attribute.GetImage(type, large: false));
                Assert.Same(large, attribute.GetImage(type, large: true));
            }
            finally
            {
                File.Delete(path);
            }
        }

        // The type-and-name constructor loads both images up front, so later requests return them even when the
        // type and name passed to GetImage would not resolve anything.
        [Fact]
        public void Ctor_TypeString_LoadsImagesAtConstruction()
        {
            string fixturePath = Helpers.GetTestBitmapPath("48x48_multiple_entries_4bit.ico");
            using Icon smallIcon = new(fixturePath, new Size(16, 16));
            using Icon largeIcon = new(fixturePath, new Size(32, 32));
            using Bitmap expectedSmall = smallIcon.ToBitmap();
            using Bitmap expectedLarge = largeIcon.ToBitmap();

            ToolboxBitmapAttribute attribute = new(typeof(ToolboxBitmapAttributeTests), "48x48_multiple_entries_4bit.ico");

            using Bitmap small = (Bitmap)attribute.GetImage(typeof(ClassWithNoNamespace), "missing.bmp", large: false)!;
            using Bitmap large = (Bitmap)attribute.GetImage(typeof(ClassWithNoNamespace), "missing.bmp", large: true)!;

            AssertPixelsEqual(expectedSmall, small);
            AssertPixelsEqual(expectedLarge, large);
        }

        // The type constructor loads the resource named after the type up front, so a later request for an
        // unrelated type still returns that resource instead of the default image.
        [Fact]
        public void Ctor_Type_LoadsImagesAtConstruction()
        {
            using Bitmap expected = (Bitmap)ToolboxBitmapAttribute.GetImageFromResource(
                typeof(bitmap_173x183_indexed_8bit), null, large: false, scaled: false)!;
            using Bitmap expectedLarge = (Bitmap)ToolboxBitmapAttribute.GetImageFromResource(
                typeof(bitmap_173x183_indexed_8bit), null, large: true, scaled: false)!;

            ToolboxBitmapAttribute attribute = new(typeof(bitmap_173x183_indexed_8bit));

            using Bitmap small = (Bitmap)attribute.GetImage(typeof(ClassWithNoNamespace), large: false)!;
            using Bitmap large = (Bitmap)attribute.GetImage(typeof(ClassWithNoNamespace), large: true)!;

            AssertPixelsEqual(expected, small);
            AssertPixelsEqual(expectedLarge, large);
        }

        // A bitmap file only provides the small image, which is returned unchanged. Asking for the large image
        // resizes the small image to 32x32, makes its background transparent and caches the result.
        [Fact]
        public void GetImage_BitmapFile_LargeImageIsCreatedFromSmallImage()
        {
            ToolboxBitmapAttribute attribute = new(Helpers.GetTestBitmapPath("bitmap_173x183_indexed_8bit.bmp"));
            Type type = typeof(ToolboxBitmapAttributeTests);

            using Bitmap small = (Bitmap)attribute.GetImage(type, large: false)!;
            using Bitmap large = (Bitmap)attribute.GetImage(type, large: true)!;
            using Bitmap resizedSmall = new(small, 32, 32);

            Assert.NotSame(small, large);
            Assert.Equal(255, small.GetPixel(0, small.Height - 1).A);
            AssertBackgroundIsTransparent(resizedSmall, large);
            Assert.Same(small, attribute.GetImage(type, large: false));
            Assert.Same(large, attribute.GetImage(type, large: true));
        }

        // GetImage(component) returns the large image, while GetImage(type) returns the small image.
        [Fact]
        public void GetImage_SingleArgumentOverloads_ReturnLargeForComponentAndSmallForType()
        {
            ToolboxBitmapAttribute attribute = new(Helpers.GetTestBitmapPath("bitmap_173x183_indexed_8bit.bmp"));
            Type type = typeof(bitmap_173x183_indexed_8bit);

            using Image fromComponent = attribute.GetImage(new bitmap_173x183_indexed_8bit())!;
            using Image fromType = attribute.GetImage(type)!;

            Assert.Same(attribute.GetImage(type, large: true), fromComponent);
            Assert.Same(attribute.GetImage(type, large: false), fromType);
            Assert.NotSame(fromComponent, fromType);
        }

        // The shared Default attribute never keeps the images it resolves, so each call loads a new image and
        // Default stays equal to an attribute without images.
        [Fact]
        public void GetImage_Default_DoesNotCacheImages()
        {
            ToolboxBitmapAttribute attribute = ToolboxBitmapAttribute.Default;
            Type type = typeof(bitmap_173x183_indexed_8bit);

            using Image first = attribute.GetImage(type, large: false)!;
            using Image second = attribute.GetImage(type, large: false)!;
            using Image firstLarge = attribute.GetImage(type, large: true)!;
            using Image secondLarge = attribute.GetImage(type, large: true)!;

            Assert.NotSame(first, second);
            Assert.NotSame(firstLarge, secondLarge);
            Assert.True(attribute.Equals(new ToolboxBitmapAttribute((string)null)));
        }

        // When no image can be resolved, each attribute receives its own copy of the built-in default component
        // image (with a transparent background), so disposing one copy cannot break another attribute. Once the
        // small copy is cached, the large image is created by resizing that small copy.
        [Fact]
        public void GetImage_MissingResource_ReturnsIndependentCopiesOfDefaultImage()
        {
            Type type = typeof(ToolboxBitmapAttributeTests);
            ToolboxBitmapAttribute first = new(type, "missing.bmp");
            ToolboxBitmapAttribute second = new(type, "missing.bmp");
            using Bitmap defaultImage = (Bitmap)ToolboxBitmapAttribute.GetImageFromResource(
                typeof(ToolboxBitmapAttribute), "DefaultComponent.bmp", large: false, scaled: false)!;

            Bitmap firstSmall = (Bitmap)first.GetImage(type, "missing.bmp", large: false)!;
            using Bitmap secondSmall = (Bitmap)second.GetImage(type, "missing.bmp", large: false)!;
            using Bitmap firstLarge = (Bitmap)first.GetImage(type, "missing.bmp", large: true)!;
            using Bitmap secondLarge = (Bitmap)second.GetImage(type, "missing.bmp", large: true)!;
            using Bitmap resizedDefault = new(defaultImage, 32, 32);

            Assert.NotSame(firstSmall, secondSmall);
            Assert.NotSame(firstLarge, secondLarge);
            AssertPixelsEqual(defaultImage, firstSmall);
            AssertBackgroundIsTransparent(resizedDefault, firstLarge);
            AssertPixelsEqual(firstLarge, secondLarge);

            firstSmall.Dispose();
            AssertPixelsEqual(defaultImage, secondSmall);

            using Image third = new ToolboxBitmapAttribute(type, "missing.bmp").GetImage(type, "missing.bmp", large: false)!;
            Assert.Equal(defaultImage.Size, third.Size);
        }

        // Asking for the large image first, when nothing is cached, returns a separate cached copy of the large
        // default component image: the 16x16 default resized to 32x32 with its background made transparent.
        // Attributes holding different large copies are no longer equal.
        [Fact]
        public void GetImage_MissingResourceLargeFirst_ReturnsIndependentCopiesOfLargeDefaultImage()
        {
            Type type = typeof(ToolboxBitmapAttributeTests);
            ToolboxBitmapAttribute first = new(type, "missing.bmp");
            ToolboxBitmapAttribute second = new(type, "missing.bmp");
            using Bitmap defaultImage = (Bitmap)ToolboxBitmapAttribute.GetImageFromResource(
                typeof(ToolboxBitmapAttribute), "DefaultComponent.bmp", large: false, scaled: false)!;
            using Bitmap resizedDefault = new(defaultImage, 32, 32);

            Assert.True(first.Equals(second));

            Bitmap firstLarge = (Bitmap)first.GetImage(type, "missing.bmp", large: true)!;
            using Bitmap secondLarge = (Bitmap)second.GetImage(type, "missing.bmp", large: true)!;

            Assert.NotSame(firstLarge, secondLarge);
            Assert.Same(firstLarge, first.GetImage(type, "missing.bmp", large: true));
            Assert.Same(secondLarge, second.GetImage(type, "missing.bmp", large: true));

            // Only the large images are cached, and they are different instances, so the attributes differ.
            Assert.False(first.Equals(second));

            AssertBackgroundIsTransparent(resizedDefault, firstLarge);
            AssertPixelsEqual(firstLarge, secondLarge);

            firstLarge.Dispose();
            AssertBackgroundIsTransparent(resizedDefault, secondLarge);
        }

        // Equality compares the cached images: an attribute whose resource is missing starts out equal to Default
        // with the same hash code, but no longer equals it once GetImage caches the fallback image.
        [Fact]
        public void Equals_MissingResource_ChangesOnceFallbackImageIsCached()
        {
            Type type = typeof(ToolboxBitmapAttributeTests);
            ToolboxBitmapAttribute attribute = new(type, "missing.bmp");

            Assert.True(attribute.Equals(ToolboxBitmapAttribute.Default));
            Assert.True(ToolboxBitmapAttribute.Default.Equals(attribute));
            Assert.Equal(ToolboxBitmapAttribute.Default.GetHashCode(), attribute.GetHashCode());

            using Image image = attribute.GetImage(type, "missing.bmp", large: false)!;

            Assert.False(attribute.Equals(ToolboxBitmapAttribute.Default));
            Assert.False(ToolboxBitmapAttribute.Default.Equals(attribute));
        }

        private static void AssertPixelsEqual(Bitmap expected, Bitmap actual)
        {
            Assert.Equal(expected.Size, actual.Size);
            for (int y = 0; y < expected.Height; y++)
            {
                for (int x = 0; x < expected.Width; x++)
                {
                    Assert.Equal(expected.GetPixel(x, y).ToArgb(), actual.GetPixel(x, y).ToArgb());
                }
            }
        }

        // Pixels of the reference that match its bottom-left colour must be fully transparent in the actual image;
        // every other pixel must be unchanged.
        private static void AssertBackgroundIsTransparent(Bitmap reference, Bitmap actual)
        {
            Assert.Equal(reference.Size, actual.Size);

            int background = reference.GetPixel(0, reference.Height - 1).ToArgb();
            int transparentPixels = 0;
            int keptPixels = 0;
            for (int y = 0; y < reference.Height; y++)
            {
                for (int x = 0; x < reference.Width; x++)
                {
                    int expected = reference.GetPixel(x, y).ToArgb();
                    Color pixel = actual.GetPixel(x, y);
                    if (expected == background)
                    {
                        Assert.Equal(0, pixel.A);
                        transparentPixels++;
                    }
                    else
                    {
                        Assert.Equal(expected, pixel.ToArgb());
                        keptPixels++;
                    }
                }
            }

            Assert.True(transparentPixels > 0);
            Assert.True(keptPixels > 0);
        }

        // Toolbox images are looked up on component classes, so the attribute must stay class-only,
        // single-use and inherited by derived components.
        [Fact]
        public void AttributeUsage_IsClassOnlySingleUseAndInherited()
        {
            AttributeUsageAttribute usage = (AttributeUsageAttribute)Attribute.GetCustomAttribute(typeof(ToolboxBitmapAttribute), typeof(AttributeUsageAttribute))!;

            Assert.Equal(AttributeTargets.Class, usage.ValidOn);
            Assert.False(usage.AllowMultiple);
            Assert.True(usage.Inherited);
        }
    }
}
