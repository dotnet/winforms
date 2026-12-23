// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;
using System.Numerics;

namespace System.Drawing.Tests;

#pragma warning disable SYSLIB0016 // Type or member is obsolete
public partial class Graphics_GetContextTests : DrawingTest
{
    [Fact]
    public void GetContextInfo_DefaultGraphics()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        object info = graphics.GetContextInfo();
        Assert.IsType<object[]>(info);
        object[] infoArray = (object[])info;
        Assert.Equal(2, infoArray.Length);
        Assert.IsType<Region>(infoArray[0]);
        Assert.IsType<Matrix>(infoArray[1]);
        using Region region = (Region)infoArray[0];
        using Matrix matrix = (Matrix)infoArray[1];
        Assert.True(region.IsInfinite(graphics));
        Assert.True(matrix.IsIdentity);
    }

    [Fact]
    public void GetContextInfo_Clipping()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Region initialClip = new(new Rectangle(1, 2, 9, 10));
        graphics.Clip = initialClip;

        object[] info = (object[])graphics.GetContextInfo();
        using Region region = (Region)info[0];
        using Matrix matrix = (Matrix)info[1];
        Assert.Equal(initialClip.GetBounds(graphics), region.GetBounds(graphics));
        Assert.True(matrix.IsIdentity);
    }

    [Fact]
    public void GetContextInfo_Transform()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Matrix initialTransform = new();
        initialTransform.Translate(1, 2);
        graphics.Transform = initialTransform;

        object[] info = (object[])graphics.GetContextInfo();
        using Region region = (Region)info[0];
        using Matrix matrix = (Matrix)info[1];
        Assert.True(region.IsInfinite(graphics));
        Assert.Equal(initialTransform, matrix);
    }

    [Fact]
    public void GetContextInfo_ClipAndTransform()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Matrix initialTransform = new();
        using Region initialClip = new(new Rectangle(1, 2, 9, 10));
        graphics.Clip = initialClip;
        initialTransform.Translate(1, 2);
        graphics.Transform = initialTransform;

        object[] info = (object[])graphics.GetContextInfo();
        using Region region = (Region)info[0];
        using Matrix matrix = (Matrix)info[1];
        Assert.Equal(new RectangleF(0, 0, 9, 10), region.GetBounds(graphics));
        Assert.Equal(initialTransform, matrix);
    }

    [Fact]
    public void GetContextInfo_TransformAndClip()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Matrix initialTransform = new();
        using Region initialClip = new(new Rectangle(1, 2, 9, 10));
        initialTransform.Translate(1, 2);
        graphics.Transform = initialTransform;
        graphics.Clip = initialClip;

        object[] info = (object[])graphics.GetContextInfo();
        using Region region = (Region)info[0];
        using Matrix matrix = (Matrix)info[1];
        Assert.Equal(new RectangleF(1, 2, 9, 10), region.GetBounds(graphics));
        Assert.Equal(initialTransform, matrix);
    }

    [Fact]
    public void GetContextInfo_ClipAndTransformSaveState()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Matrix initialTransform = new();
        using Region initialClip = new(new Rectangle(1, 2, 9, 10));
        graphics.Clip = initialClip;
        initialTransform.Translate(1, 2);
        graphics.Transform = initialTransform;

        GraphicsState state = graphics.Save();
        object[] info = (object[])graphics.GetContextInfo();

        using Region region = (Region)info[0];
        using Matrix matrix = (Matrix)info[1];
        initialTransform.Translate(1, 2);
        Assert.Equal(new RectangleF(0, 0, 8, 8), region.GetBounds(graphics));
        Assert.Equal(initialTransform, matrix);
    }

    [Fact]
    public void GetContextInfo_ClipAndTransformSaveAndRestoreState()
    {
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Matrix initialTransform = new();
        using Region initialClip = new(new Rectangle(1, 2, 9, 10));
        graphics.Clip = initialClip;
        initialTransform.Translate(1, 2);
        graphics.Transform = initialTransform;

        GraphicsState state = graphics.Save();
        object[] info = (object[])graphics.GetContextInfo();
        graphics.Restore(state);

        using Region region = (Region)info[0];
        using Matrix matrix = (Matrix)info[1];
        initialTransform.Translate(1, 2);
        Assert.Equal(new RectangleF(0, 0, 8, 8), region.GetBounds(graphics));
        Assert.Equal(initialTransform, matrix);
    }

    [Fact]
    public void GetContextInfo_NestedContainers_ReturnsCumulativeClipAndTranslation()
    {
        // Each container starts with an identity transform and an infinite clip, but the legacy context array
        // still combines every enclosing level: the matrix holds the sum of the translations and the region is
        // the intersection of all the clips, relative to that total offset. Ending each container steps the
        // combined context back out one level at a time.
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.PageUnit = GraphicsUnit.Pixel;
        graphics.TranslateTransform(1, 2);
        graphics.SetClip(new Rectangle(4, 0, 12, 12));

        GraphicsContainer outer = graphics.BeginContainer();
        graphics.TranslateTransform(2, 1);
        graphics.SetClip(new Rectangle(0, 0, 10, 10));

        GraphicsContainer inner = graphics.BeginContainer();
        graphics.TranslateTransform(1, 1);
        graphics.SetClip(new Rectangle(0, 0, 12, 5));

        // Device clips (5, 2, 12, 12), (3, 3, 10, 10) and (4, 4, 12, 5) intersect at (5, 4, 8, 5): the root clip
        // sets the left edge, the outer container the right edge and the inner container the top and bottom
        // edges. Relative to offset (4, 4) that is (1, 0, 8, 5).
        (Region clip, Matrix transform) = GetLegacyContextInfo(graphics);
        using (clip)
        using (transform)
        {
            clip.GetBounds(graphics).Should().BeApproximately(new RectangleF(1, 0, 8, 5), precision: 0.0001f);
            transform.MatrixElements.Should().Be(Matrix3x2.CreateTranslation(4, 4));
        }

        // Device clips (5, 2, 12, 12) and (3, 3, 10, 10) intersect at (5, 3, 8, 10), relative to offset (3, 3).
        graphics.EndContainer(inner);
        (clip, transform) = GetLegacyContextInfo(graphics);
        using (clip)
        using (transform)
        {
            clip.GetBounds(graphics).Should().BeApproximately(new RectangleF(2, 0, 8, 10), precision: 0.0001f);
            transform.MatrixElements.Should().Be(Matrix3x2.CreateTranslation(3, 3));
        }

        graphics.EndContainer(outer);
        (clip, transform) = GetLegacyContextInfo(graphics);
        using (clip)
        using (transform)
        {
            clip.GetBounds(graphics).Should().BeApproximately(new RectangleF(4, 0, 12, 12), precision: 0.0001f);
            transform.MatrixElements.Should().Be(Matrix3x2.CreateTranslation(1, 2));
        }
    }

    [Fact]
    public void GetContextInfo_NestedContainersWithoutClip_ReturnsNewInfiniteRegion()
    {
        // When no level has a clip, the legacy array still holds a region rather than null: a new infinite
        // region for each call, alongside the translation accumulated through every container.
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.PageUnit = GraphicsUnit.Pixel;
        graphics.TranslateTransform(1, 2);
        GraphicsContainer outer = graphics.BeginContainer();
        graphics.TranslateTransform(3, 4);
        GraphicsContainer inner = graphics.BeginContainer();
        graphics.TranslateTransform(5, 6);

        (Region firstClip, Matrix firstTransform) = GetLegacyContextInfo(graphics);
        (Region secondClip, Matrix secondTransform) = GetLegacyContextInfo(graphics);
        using (firstClip)
        using (firstTransform)
        using (secondClip)
        using (secondTransform)
        {
            firstClip.Should().NotBeSameAs(secondClip);
            firstClip.IsInfinite(graphics).Should().BeTrue();
            secondClip.IsInfinite(graphics).Should().BeTrue();
            firstTransform.MatrixElements.Should().Be(Matrix3x2.CreateTranslation(9, 12));
            secondTransform.MatrixElements.Should().Be(Matrix3x2.CreateTranslation(9, 12));
        }

        graphics.EndContainer(inner);
        graphics.EndContainer(outer);
        graphics.TransformElements.Should().Be(Matrix3x2.CreateTranslation(1, 2));
    }

    [Fact]
    public void GetContextInfo_NestedContainers_ReturnsIndependentlyOwnedSnapshots()
    {
        // Inside containers with no clip of their own, the combined clip is copied from the enclosing context.
        // Each call returns a new region and matrix owned by the caller: changing or disposing one snapshot
        // must not affect another snapshot, the Graphics, the enclosing clip or later queries, and a snapshot
        // keeps its values after the containers end.
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.PageUnit = GraphicsUnit.Pixel;
        graphics.TranslateTransform(1, 2);
        graphics.SetClip(new Rectangle(0, 0, 8, 8));
        GraphicsContainer outer = graphics.BeginContainer();
        graphics.TranslateTransform(3, 4);
        GraphicsContainer inner = graphics.BeginContainer();
        graphics.TranslateTransform(1, 1);

        // The device clip (1, 2, 8, 8) relative to the combined offset (5, 7) is (-4, -5, 8, 8).
        RectangleF expectedClipBounds = new(-4, -5, 8, 8);
        Matrix3x2 expectedTransform = Matrix3x2.CreateTranslation(5, 7);

        (Region firstClip, Matrix firstTransform) = GetLegacyContextInfo(graphics);
        (Region secondClip, Matrix secondTransform) = GetLegacyContextInfo(graphics);
        using (secondClip)
        using (secondTransform)
        {
            firstClip.Should().NotBeSameAs(secondClip);
            firstTransform.Should().NotBeSameAs(secondTransform);

            firstClip.MakeEmpty();
            firstTransform.Translate(10, 10);
            firstClip.Dispose();
            firstTransform.Dispose();

            secondClip.GetBounds(graphics).Should().BeApproximately(expectedClipBounds, precision: 0.0001f);
            secondTransform.MatrixElements.Should().Be(expectedTransform);
            graphics.TransformElements.Should().Be(Matrix3x2.CreateTranslation(1, 1));
            using (Region currentClip = graphics.Clip)
            {
                currentClip.IsInfinite(graphics).Should().BeTrue();
            }

            (Region thirdClip, Matrix thirdTransform) = GetLegacyContextInfo(graphics);
            using (thirdClip)
            using (thirdTransform)
            {
                thirdClip.GetBounds(graphics).Should().BeApproximately(expectedClipBounds, precision: 0.0001f);
                thirdTransform.MatrixElements.Should().Be(expectedTransform);
            }

            graphics.EndContainer(inner);
            graphics.EndContainer(outer);
            graphics.ClipBounds.Should().BeApproximately(new RectangleF(0, 0, 8, 8), precision: 0.0001f);
            graphics.TransformElements.Should().Be(Matrix3x2.CreateTranslation(1, 2));

            secondClip.GetBounds(graphics).Should().BeApproximately(expectedClipBounds, precision: 0.0001f);
            secondTransform.MatrixElements.Should().Be(expectedTransform);
        }
    }

    private static (Region Clip, Matrix Transform) GetLegacyContextInfo(Graphics graphics)
    {
        object[] info = graphics.GetContextInfo().Should().BeOfType<object[]>().Subject;
        info.Should().HaveCount(2);
        return (info[0].Should().BeOfType<Region>().Subject, info[1].Should().BeOfType<Matrix>().Subject);
    }
}
#pragma warning restore SYSLIB0016

