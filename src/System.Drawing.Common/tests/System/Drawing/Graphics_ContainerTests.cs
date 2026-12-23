// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;
using System.Reflection;

namespace System.Drawing.Tests;

public class Graphics_ContainerTests
{
    [Fact]
    public void BeginContainer_EachOverload_ReturnsOpaqueTokenThatEndsItsOwnLevel()
    {
        // GraphicsContainer is an opaque token produced only by BeginContainer: callers cannot construct
        // one, it exposes no members of its own and it does not own a disposable resource. The token from
        // each overload identifies its own nesting level, so ending the tokens innermost first brings back
        // the settings of each enclosing level in turn.
        Type containerType = typeof(GraphicsContainer);
        containerType.IsSealed.Should().BeTrue();
        containerType.BaseType.Should().Be(typeof(MarshalByRefObject));
        containerType.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            .Should().OnlyContain(constructor => constructor.IsAssembly);
        containerType.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Should().BeEmpty();
        typeof(IDisposable).IsAssignableFrom(containerType).Should().BeFalse();

        using Bitmap bitmap = new(4, 4);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.PageUnit = GraphicsUnit.Pixel;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        GraphicsContainer first = graphics.BeginContainer();
        graphics.TranslateTransform(1, 1);
        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;

        GraphicsContainer second = graphics.BeginContainer(new Rectangle(0, 0, 4, 4), new Rectangle(0, 0, 4, 4), GraphicsUnit.Pixel);
        graphics.TranslateTransform(2, 2);
        graphics.CompositingMode = CompositingMode.SourceCopy;

        GraphicsContainer third = graphics.BeginContainer(new RectangleF(0, 0, 4, 4), new RectangleF(0, 0, 4, 4), GraphicsUnit.Pixel);
        graphics.TranslateTransform(3, 3);
        graphics.PixelOffsetMode = PixelOffsetMode.Half;

        graphics.EndContainer(third);
        graphics.TransformElements.Should().Be(Matrix3x2.CreateTranslation(2, 2));
        graphics.CompositingMode.Should().Be(CompositingMode.SourceCopy);
        graphics.PixelOffsetMode.Should().Be(PixelOffsetMode.Default);

        graphics.EndContainer(second);
        graphics.TransformElements.Should().Be(Matrix3x2.CreateTranslation(1, 1));
        graphics.InterpolationMode.Should().Be(InterpolationMode.NearestNeighbor);
        graphics.CompositingMode.Should().Be(CompositingMode.SourceOver);

        graphics.EndContainer(first);
        graphics.TransformElements.Should().Be(Matrix3x2.Identity);
        graphics.InterpolationMode.Should().Be(InterpolationMode.Bilinear);
        graphics.SmoothingMode.Should().Be(SmoothingMode.AntiAlias);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BeginContainer_SourceRectangle_IsMappedOntoDestinationRectangle(bool useFloatRectangles)
    {
        // The origin of a 4x4 source rectangle is mapped onto the destination rectangle at (2, 2) scaled to
        // 8x8, so filling the 2x2 square at the source origin paints device pixels (2, 2) through (5, 5).
        // The floating-point overload uses the fractional source origin (10.5, 10.5); truncating it would
        // shift the painted square by one device pixel. The container still reports an identity world
        // transform, and ending it removes the mapping.
        using Bitmap bitmap = new(12, 12, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.PageUnit = GraphicsUnit.Pixel;
        float sourceOrigin = useFloatRectangles ? 10.5f : 10;

        GraphicsContainer container = useFloatRectangles
            ? graphics.BeginContainer(new RectangleF(2, 2, 8, 8), new RectangleF(sourceOrigin, sourceOrigin, 4, 4), GraphicsUnit.Pixel)
            : graphics.BeginContainer(new Rectangle(2, 2, 8, 8), new Rectangle(10, 10, 4, 4), GraphicsUnit.Pixel);

        graphics.TransformElements.Should().Be(Matrix3x2.Identity);
        graphics.FillRectangle(Brushes.Red, sourceOrigin, sourceOrigin, 2, 2);

        bitmap.GetPixel(2, 2).ToArgb().Should().Be(Color.Red.ToArgb());
        bitmap.GetPixel(5, 5).ToArgb().Should().Be(Color.Red.ToArgb());
        bitmap.GetPixel(1, 1).ToArgb().Should().Be(Color.Empty.ToArgb());
        bitmap.GetPixel(6, 6).ToArgb().Should().Be(Color.Empty.ToArgb());
        bitmap.GetPixel(10, 10).ToArgb().Should().Be(Color.Empty.ToArgb());

        graphics.EndContainer(container);
        graphics.FillRectangle(Brushes.Blue, 10, 10, 2, 2);

        bitmap.GetPixel(10, 10).ToArgb().Should().Be(Color.Blue.ToArgb());
        bitmap.GetPixel(11, 11).ToArgb().Should().Be(Color.Blue.ToArgb());
        bitmap.GetPixel(5, 5).ToArgb().Should().Be(Color.Red.ToArgb());
    }

    [Fact]
    public void BeginContainer_OuterTransformAndClip_StillApplyToDrawingInsideContainer()
    {
        // A container starts with an identity transform and an infinite clip, but these are relative to
        // the enclosing state: the outer translation still moves drawing and the outer clip still limits
        // it. Ending the container brings back the outer transform and clip.
        using Bitmap bitmap = new(12, 12, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.PageUnit = GraphicsUnit.Pixel;
        graphics.TranslateTransform(2, 2);
        graphics.SetClip(new Rectangle(0, 0, 6, 6));

        GraphicsContainer container = graphics.BeginContainer();
        graphics.TransformElements.Should().Be(Matrix3x2.Identity);
        using (Region clip = graphics.Clip)
        {
            clip.IsInfinite(graphics).Should().BeTrue();
        }

        // Only device pixels (2, 2) through (7, 7) are painted: the outer clip translated by the outer offset.
        graphics.FillRectangle(Brushes.Red, -100, -100, 200, 200);
        bitmap.GetPixel(2, 2).ToArgb().Should().Be(Color.Red.ToArgb());
        bitmap.GetPixel(7, 7).ToArgb().Should().Be(Color.Red.ToArgb());
        bitmap.GetPixel(1, 1).ToArgb().Should().Be(Color.Empty.ToArgb());
        bitmap.GetPixel(8, 8).ToArgb().Should().Be(Color.Empty.ToArgb());

        // Drawing at the container origin lands at the outer offset.
        graphics.FillRectangle(Brushes.Blue, 0, 0, 1, 1);
        bitmap.GetPixel(2, 2).ToArgb().Should().Be(Color.Blue.ToArgb());
        bitmap.GetPixel(3, 3).ToArgb().Should().Be(Color.Red.ToArgb());

        graphics.EndContainer(container);
        graphics.TransformElements.Should().Be(Matrix3x2.CreateTranslation(2, 2));
        graphics.ClipBounds.Should().BeApproximately(new RectangleF(0, 0, 6, 6), precision: 0.0001f);
    }

    [Fact]
    public void EndContainer_NestedContainers_RestoresEachLevelInReverseOrder()
    {
        // Each nested container starts from a clean state whose origin is the enclosing level's origin,
        // so translations accumulate for drawing. Ending the containers innermost first brings back the
        // settings of each enclosing level.
        using Bitmap bitmap = new(12, 12, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.PageUnit = GraphicsUnit.Pixel;
        graphics.TranslateTransform(1, 1);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        GraphicsContainer outer = graphics.BeginContainer();
        graphics.SmoothingMode.Should().Be(SmoothingMode.None);
        graphics.TranslateTransform(2, 2);
        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;

        GraphicsContainer inner = graphics.BeginContainer();
        graphics.TransformElements.Should().Be(Matrix3x2.Identity);
        graphics.InterpolationMode.Should().Be(InterpolationMode.Bilinear);
        graphics.TranslateTransform(3, 3);
        graphics.CompositingMode = CompositingMode.SourceCopy;

        // Drawing at the innermost origin lands at device (1 + 2 + 3, 1 + 2 + 3).
        graphics.FillRectangle(Brushes.Red, 0, 0, 1, 1);
        bitmap.GetPixel(6, 6).ToArgb().Should().Be(Color.Red.ToArgb());
        bitmap.GetPixel(5, 5).ToArgb().Should().Be(Color.Empty.ToArgb());
        bitmap.GetPixel(7, 7).ToArgb().Should().Be(Color.Empty.ToArgb());

        graphics.EndContainer(inner);
        graphics.TransformElements.Should().Be(Matrix3x2.CreateTranslation(2, 2));
        graphics.InterpolationMode.Should().Be(InterpolationMode.NearestNeighbor);
        graphics.CompositingMode.Should().Be(CompositingMode.SourceOver);
        graphics.SmoothingMode.Should().Be(SmoothingMode.None);

        graphics.EndContainer(outer);
        graphics.TransformElements.Should().Be(Matrix3x2.CreateTranslation(1, 1));
        graphics.InterpolationMode.Should().Be(InterpolationMode.Bilinear);
        graphics.SmoothingMode.Should().Be(SmoothingMode.AntiAlias);
    }

    [Fact]
    public void EndContainer_OuterContainer_DiscardsNestedContainersAndStatesSoTheyAreIgnored()
    {
        // Ending an outer container also ends every container begun and every state saved inside it.
        // Those discarded tokens are then ignored, and new containers keep working.
        using Bitmap bitmap = new(4, 4);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.PageUnit = GraphicsUnit.Pixel;

        GraphicsContainer outer = graphics.BeginContainer();
        graphics.TranslateTransform(1, 1);
        GraphicsState savedInside = graphics.Save();
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        GraphicsContainer inner = graphics.BeginContainer();
        graphics.SetClip(new Rectangle(0, 0, 2, 2));

        graphics.EndContainer(outer);
        graphics.TransformElements.Should().Be(Matrix3x2.Identity);
        graphics.SmoothingMode.Should().Be(SmoothingMode.None);
        using (Region clip = graphics.Clip)
        {
            clip.IsInfinite(graphics).Should().BeTrue();
        }

        // The context records of the discarded state and container are gone too, so no offset remains.
        graphics.GetContextInfo(out PointF offset, out Region? contextClip);
        offset.Should().BeApproximately(PointF.Empty, precision: 0.0001f);
        contextClip.Should().BeNull();

        graphics.RotateTransform(90);
        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        Matrix3x2 checkpointTransform = graphics.TransformElements;
        GraphicsContainer replacement = graphics.BeginContainer();
        graphics.TranslateTransform(3, 3);
        graphics.CompositingMode = CompositingMode.SourceCopy;

        graphics.EndContainer(inner);
        graphics.Restore(savedInside);
        graphics.TransformElements.Should().Be(Matrix3x2.CreateTranslation(3, 3));
        graphics.CompositingMode.Should().Be(CompositingMode.SourceCopy);

        // The ignored tokens did not disturb the container begun after them.
        graphics.EndContainer(replacement);
        graphics.TransformElements.Should().Be(checkpointTransform);
        graphics.InterpolationMode.Should().Be(InterpolationMode.NearestNeighbor);
        graphics.CompositingMode.Should().Be(CompositingMode.SourceOver);
    }

    [Fact]
    public void Restore_StateSavedBeforeContainer_AlsoEndsTheContainer()
    {
        // A state saved before a container was begun sits below the container on the stack. Restoring it
        // from inside the container ends the container as well, so ending the container afterwards is
        // ignored.
        using Bitmap bitmap = new(4, 4);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.PageUnit = GraphicsUnit.Pixel;
        graphics.TranslateTransform(1, 2);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        GraphicsState state = graphics.Save();
        graphics.TranslateTransform(3, 4);
        GraphicsContainer container = graphics.BeginContainer();
        graphics.TranslateTransform(5, 6);
        graphics.SmoothingMode = SmoothingMode.HighSpeed;

        graphics.Restore(state);
        graphics.TransformElements.Should().Be(Matrix3x2.CreateTranslation(1, 2));
        graphics.SmoothingMode.Should().Be(SmoothingMode.AntiAlias);

        // The container's context record is discarded with it, so only the restored translation remains.
        graphics.GetContextInfo(out PointF offset);
        offset.Should().BeApproximately(new PointF(1, 2), precision: 0.0001f);

        graphics.ScaleTransform(2, 2);
        graphics.EndContainer(container);
        graphics.TransformElements.Should().Be(new Matrix3x2(2, 0, 0, 2, 1, 2));
        graphics.SmoothingMode.Should().Be(SmoothingMode.AntiAlias);
    }

    [Fact]
    public void Restore_StateSavedInsideContainer_RestoresContainerRelativeSettings()
    {
        // States saved inside a container capture the container-relative settings: restoring one keeps the
        // container open, and ending the container afterwards still brings back the outer settings.
        using Bitmap bitmap = new(4, 4);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.PageUnit = GraphicsUnit.Pixel;
        graphics.TranslateTransform(1, 1);

        GraphicsContainer container = graphics.BeginContainer();
        graphics.TranslateTransform(2, 2);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        GraphicsState state = graphics.Save();
        graphics.TranslateTransform(4, 4);
        graphics.SmoothingMode = SmoothingMode.HighSpeed;

        graphics.Restore(state);
        graphics.TransformElements.Should().Be(Matrix3x2.CreateTranslation(2, 2));
        graphics.SmoothingMode.Should().Be(SmoothingMode.AntiAlias);

        graphics.EndContainer(container);
        graphics.TransformElements.Should().Be(Matrix3x2.CreateTranslation(1, 1));
        graphics.SmoothingMode.Should().Be(SmoothingMode.None);
    }

    [Fact]
    public void EndContainer_SameContainerTwice_SecondEndIsIgnored()
    {
        // A container token is consumed by ending it; ending it again leaves later changes in place.
        using Bitmap bitmap = new(4, 4);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.PageUnit = GraphicsUnit.Pixel;

        GraphicsContainer container = graphics.BeginContainer();
        graphics.TranslateTransform(4, 5);
        graphics.EndContainer(container);
        graphics.TransformElements.Should().Be(Matrix3x2.Identity);

        graphics.TranslateTransform(6, 7);
        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        graphics.EndContainer(container);

        graphics.TransformElements.Should().Be(Matrix3x2.CreateTranslation(6, 7));
        graphics.InterpolationMode.Should().Be(InterpolationMode.NearestNeighbor);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EndContainer_ContainerFromAnotherGraphics_IsIgnored(bool targetHasContainer)
    {
        // A container begun on one Graphics is not valid on another. Ending it there changes nothing,
        // whether or not the target has containers of its own, and both objects keep their stacks,
        // including the record of the target's own container that contributes its outer offset.
        using Bitmap sourceBitmap = new(4, 4);
        using Graphics source = Graphics.FromImage(sourceBitmap);
        using Bitmap targetBitmap = new(4, 4);
        using Graphics target = Graphics.FromImage(targetBitmap);
        source.PageUnit = GraphicsUnit.Pixel;
        target.PageUnit = GraphicsUnit.Pixel;
        target.TranslateTransform(5, 6);

        GraphicsContainer sourceContainer = source.BeginContainer();
        GraphicsContainer targetContainer = targetHasContainer ? target.BeginContainer() : null;

        target.TranslateTransform(2, 3);
        target.SmoothingMode = SmoothingMode.AntiAlias;
        Matrix3x2 targetTransform = target.TransformElements;

        target.EndContainer(sourceContainer);
        target.TransformElements.Should().Be(targetTransform);
        target.SmoothingMode.Should().Be(SmoothingMode.AntiAlias);
        target.GetContextInfo(out PointF targetOffset);
        targetOffset.Should().BeApproximately(new PointF(7, 9), precision: 0.0001f);

        if (targetHasContainer)
        {
            target.EndContainer(targetContainer);
            target.TransformElements.Should().Be(Matrix3x2.CreateTranslation(5, 6));
            target.SmoothingMode.Should().Be(SmoothingMode.None);
        }

        source.TranslateTransform(8, 9);
        source.CompositingMode = CompositingMode.SourceCopy;
        source.EndContainer(sourceContainer);
        source.TransformElements.Should().Be(Matrix3x2.Identity);
        source.CompositingMode.Should().Be(CompositingMode.SourceOver);
    }

    [Fact]
    public void GetContextInfo_InsideContainer_CombinesOuterAndContainerOffsetAndClip()
    {
        // Inside a container, the context offset is the outer translation plus the container translation,
        // and the clip is the intersection of the outer and container clips expressed relative to that
        // offset. Ending the container returns to the outer offset and clip.
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.PageUnit = GraphicsUnit.Pixel;
        graphics.TranslateTransform(1, 2);
        graphics.SetClip(new Rectangle(0, 0, 8, 8));

        GraphicsContainer container = graphics.BeginContainer();
        graphics.TranslateTransform(3, 4);
        graphics.SetClip(new Rectangle(0, 0, 10, 10));

        graphics.GetContextInfo(out PointF offset, out Region? clip);
        offset.Should().BeApproximately(new PointF(4, 6), precision: 0.0001f);
        clip.Should().NotBeNull();

        // Device clips (1, 2, 8, 8) and (4, 6, 10, 10) intersect at (4, 6, 5, 4), relative to offset (4, 6).
        using (clip)
        {
            clip!.GetBounds(graphics).Should().BeApproximately(new RectangleF(0, 0, 5, 4), precision: 0.0001f);
        }

        graphics.EndContainer(container);
        graphics.GetContextInfo(out offset, out clip);
        offset.Should().BeApproximately(new PointF(1, 2), precision: 0.0001f);
        using (clip)
        {
            clip!.GetBounds(graphics).Should().BeApproximately(new RectangleF(0, 0, 8, 8), precision: 0.0001f);
        }
    }

    [Fact]
    public void GetContextInfo_SavedStatesInsideContainer_DoNotHideTheContainerOffsetAndClip()
    {
        // Consecutive states saved inside a container are folded together when the context is combined:
        // only the newest one counts, so a narrow clip that was reset before the second save no longer
        // applies. The container below them must still contribute the outer offset and clip. Restoring
        // the first saved state brings its clip back, and ending the container steps back to the outer
        // context.
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.PageUnit = GraphicsUnit.Pixel;
        graphics.TranslateTransform(1, 2);
        graphics.SetClip(new Rectangle(0, 0, 8, 8));

        GraphicsContainer container = graphics.BeginContainer();
        graphics.SetClip(new Rectangle(0, 0, 2, 2));
        GraphicsState firstState = graphics.Save();
        graphics.ResetClip();
        graphics.Save();
        graphics.TranslateTransform(3, 4);
        graphics.SetClip(new Rectangle(0, 0, 10, 10));

        // Device clips (1, 2, 8, 8) and (4, 6, 10, 10) intersect at (4, 6, 5, 4), relative to offset (4, 6).
        graphics.GetContextInfo(out PointF offset, out Region? clip);
        offset.Should().BeApproximately(new PointF(4, 6), precision: 0.0001f);
        using (clip)
        {
            clip!.GetBounds(graphics).Should().BeApproximately(new RectangleF(0, 0, 5, 4), precision: 0.0001f);
        }

        graphics.Restore(firstState);
        graphics.GetContextInfo(out offset, out clip);
        offset.Should().BeApproximately(new PointF(1, 2), precision: 0.0001f);
        using (clip)
        {
            clip!.GetBounds(graphics).Should().BeApproximately(new RectangleF(0, 0, 2, 2), precision: 0.0001f);
        }

        graphics.EndContainer(container);
        graphics.GetContextInfo(out offset, out clip);
        offset.Should().BeApproximately(new PointF(1, 2), precision: 0.0001f);
        using (clip)
        {
            clip!.GetBounds(graphics).Should().BeApproximately(new RectangleF(0, 0, 8, 8), precision: 0.0001f);
        }
    }

    [Fact]
    public void GetContextInfo_InfiniteClipInsideContainer_ReturnsClipOwnedByTheCaller()
    {
        // Inside a container with no clip of its own, the combined clip comes only from the enclosing
        // context, shifted by the container translation. The caller owns the returned region, so disposing
        // it, as device context helpers do after applying it, must not affect the next query, and
        // repeated queries must not keep shifting the enclosing clip.
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.PageUnit = GraphicsUnit.Pixel;
        graphics.TranslateTransform(1, 2);
        graphics.SetClip(new Rectangle(0, 0, 8, 8));
        GraphicsContainer container = graphics.BeginContainer();
        graphics.TranslateTransform(3, 4);

        // The device clip (1, 2, 8, 8) relative to the combined offset (4, 6) is (-3, -4, 8, 8).
        graphics.GetContextInfo(out PointF offset, out Region? clip);
        offset.Should().BeApproximately(new PointF(4, 6), precision: 0.0001f);
        clip!.GetBounds(graphics).Should().BeApproximately(new RectangleF(-3, -4, 8, 8), precision: 0.0001f);
        clip.Dispose();

        graphics.GetContextInfo(out offset, out clip);
        offset.Should().BeApproximately(new PointF(4, 6), precision: 0.0001f);
        using (clip)
        {
            clip!.GetBounds(graphics).Should().BeApproximately(new RectangleF(-3, -4, 8, 8), precision: 0.0001f);
        }

        graphics.EndContainer(container);
        graphics.ClipBounds.Should().BeApproximately(new RectangleF(0, 0, 8, 8), precision: 0.0001f);
    }

    [Fact]
    public void BeginContainer_DisposedGraphics_ThrowsArgumentException()
    {
        // Once the Graphics is disposed, no overload can begin a container on it.
        using Bitmap bitmap = new(4, 4);
        Graphics graphics = Graphics.FromImage(bitmap);
        graphics.Dispose();

        Action begin = () => graphics.BeginContainer();
        Action beginRectangle = () => graphics.BeginContainer(new Rectangle(0, 0, 4, 4), new Rectangle(0, 0, 4, 4), GraphicsUnit.Pixel);
        Action beginRectangleF = () => graphics.BeginContainer(new RectangleF(0, 0, 4, 4), new RectangleF(0, 0, 4, 4), GraphicsUnit.Pixel);

        begin.Should().Throw<ArgumentException>();
        beginRectangle.Should().Throw<ArgumentException>();
        beginRectangleF.Should().Throw<ArgumentException>();
    }
}
