// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Numerics;
using System.Reflection;

namespace System.Drawing.Tests;

public class Graphics_SaveRestoreTests
{
    // A finite clip that covers a whole 16x16 bitmap. Tests that inspect GetContextInfo keep the current
    // clip finite so that the returned region is a new one owned by the caller.
    private static readonly Rectangle s_fullClip = new(0, 0, 16, 16);

    [Fact]
    public void Restore_NestedStates_RestoresTransformClipAndRenderingSettingsInReverseOrder()
    {
        // Three nested checkpoints, each followed by real changes to the transform, clip and rendering
        // settings. Restoring them innermost first must bring back exactly the settings captured at each
        // checkpoint, including the infinite clip and identity transform of the starting state.
        using Bitmap bitmap = new(16, 16, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.PageUnit = GraphicsUnit.Pixel;

        DrawingState initial = DrawingState.Capture(graphics);
        initial.Transform.Should().Be(Matrix3x2.Identity);
        initial.ClipIsInfinite.Should().BeTrue();
        GraphicsState initialState = graphics.Save();

        graphics.TransformElements = new Matrix3x2(2, 0, 0, 2, 5, 5);
        graphics.SetClip(new Rectangle(0, 0, 4, 4));
        graphics.ClipBounds.Should().BeApproximately(new RectangleF(0, 0, 4, 4), precision: 0.0001f);
        graphics.CompositingMode = CompositingMode.SourceCopy;
        graphics.CompositingQuality = CompositingQuality.HighQuality;
        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        graphics.PixelOffsetMode = PixelOffsetMode.Half;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        graphics.TextContrast = 0;
        graphics.RenderingOrigin = new Point(3, 4);
        DrawingState first = DrawingState.Capture(graphics);
        first.Transform.Should().Be(new Matrix3x2(2, 0, 0, 2, 5, 5));
        first.ClipIsInfinite.Should().BeFalse();
        GraphicsState firstState = graphics.Save();

        graphics.RotateTransform(90);
        graphics.SetClip(new Rectangle(1, -3, 2, 2));
        graphics.CompositingMode = CompositingMode.SourceOver;
        graphics.CompositingQuality = CompositingQuality.HighSpeed;
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.PixelOffsetMode = PixelOffsetMode.None;
        graphics.SmoothingMode = SmoothingMode.HighSpeed;
        graphics.TextRenderingHint = TextRenderingHint.SingleBitPerPixel;
        graphics.TextContrast = 12;
        graphics.RenderingOrigin = new Point(-2, 7);
        graphics.PageScale = 2;
        DrawingState second = DrawingState.Capture(graphics);
        second.Should().NotBe(first);
        second.PageScale.Should().Be(2);
        second.ClipIsInfinite.Should().BeFalse();
        GraphicsState secondState = graphics.Save();

        graphics.ResetTransform();
        graphics.ResetClip();
        graphics.CompositingQuality = CompositingQuality.GammaCorrected;
        graphics.InterpolationMode = InterpolationMode.Bilinear;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.SmoothingMode = SmoothingMode.None;
        graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        graphics.TextContrast = 6;
        graphics.RenderingOrigin = new Point(9, 9);
        graphics.PageScale = 0.5f;
        DrawingState third = DrawingState.Capture(graphics);
        third.Should().NotBe(second);

        graphics.Restore(secondState);
        DrawingState.Capture(graphics).Should().Be(second);

        graphics.Restore(firstState);
        DrawingState.Capture(graphics).Should().Be(first);

        // The restored transform and clip also govern drawing: only the device rectangle (5, 5, 8, 8),
        // which is the clip (0, 0, 4, 4) scaled by 2 and offset by 5, is painted.
        graphics.FillRectangle(Brushes.Red, -100, -100, 200, 200);
        bitmap.GetPixel(9, 9).ToArgb().Should().Be(Color.Red.ToArgb());
        bitmap.GetPixel(2, 2).ToArgb().Should().Be(Color.Empty.ToArgb());
        bitmap.GetPixel(14, 14).ToArgb().Should().Be(Color.Empty.ToArgb());

        graphics.Restore(initialState);
        DrawingState.Capture(graphics).Should().Be(initial);

        graphics.FillRectangle(Brushes.Blue, 0, 0, 16, 16);
        bitmap.GetPixel(2, 2).ToArgb().Should().Be(Color.Blue.ToArgb());
        bitmap.GetPixel(14, 14).ToArgb().Should().Be(Color.Blue.ToArgb());
    }

    [Fact]
    public void Save_AfterRestoringInnerState_NewStateNestsInsideOuterState()
    {
        // Saves form a stack: after the inner state is restored, a new save is pushed in its place and
        // can be restored on its own, and the outer state still restores the original settings.
        using Bitmap bitmap = new(4, 4);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.PageUnit = GraphicsUnit.Pixel;

        GraphicsState outerState = graphics.Save();
        graphics.TranslateTransform(1, 2);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        GraphicsState innerState = graphics.Save();
        graphics.TranslateTransform(10, 20);
        graphics.SmoothingMode = SmoothingMode.HighSpeed;

        graphics.Restore(innerState);
        graphics.TransformElements.Should().Be(Matrix3x2.CreateTranslation(1, 2));
        graphics.SmoothingMode.Should().Be(SmoothingMode.AntiAlias);

        graphics.ScaleTransform(3, 3);
        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        GraphicsState replacementState = graphics.Save();
        graphics.ResetTransform();
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;

        graphics.Restore(replacementState);
        graphics.TransformElements.Should().Be(new Matrix3x2(3, 0, 0, 3, 1, 2));
        graphics.InterpolationMode.Should().Be(InterpolationMode.NearestNeighbor);
        graphics.SmoothingMode.Should().Be(SmoothingMode.AntiAlias);

        graphics.Restore(outerState);
        graphics.TransformElements.Should().Be(Matrix3x2.Identity);
        graphics.InterpolationMode.Should().Be(InterpolationMode.Bilinear);
        graphics.SmoothingMode.Should().Be(SmoothingMode.None);
    }

    [Fact]
    public void Restore_OuterState_DiscardsNestedStatesSoTheyAreIgnored()
    {
        // Restoring an outer state also discards every state saved after it. Those discarded tokens are
        // then ignored, and the stack keeps working for new saves.
        using Bitmap bitmap = new(4, 4);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.PageUnit = GraphicsUnit.Pixel;

        GraphicsState outerState = graphics.Save();
        graphics.TranslateTransform(1, 1);
        graphics.SetClip(new Rectangle(0, 0, 2, 2));
        GraphicsState middleState = graphics.Save();
        graphics.TranslateTransform(1, 1);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        GraphicsState innerState = graphics.Save();
        graphics.SmoothingMode = SmoothingMode.HighSpeed;

        graphics.Restore(outerState);
        graphics.TransformElements.Should().Be(Matrix3x2.Identity);
        graphics.SmoothingMode.Should().Be(SmoothingMode.None);
        using (Region clip = graphics.Clip)
        {
            clip.IsInfinite(graphics).Should().BeTrue();
        }

        graphics.RotateTransform(90);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        DrawingState checkpoint = DrawingState.Capture(graphics);
        GraphicsState newState = graphics.Save();

        graphics.TranslateTransform(3, 3);
        graphics.SetClip(new Rectangle(0, 0, 1, 1));
        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        DrawingState current = DrawingState.Capture(graphics);
        current.Should().NotBe(checkpoint);

        graphics.Restore(middleState);
        DrawingState.Capture(graphics).Should().Be(current);

        graphics.Restore(innerState);
        DrawingState.Capture(graphics).Should().Be(current);

        // The ignored tokens did not disturb the live state saved after them.
        graphics.Restore(newState);
        DrawingState.Capture(graphics).Should().Be(checkpoint);
    }

    [Fact]
    public void Restore_SameStateTwice_SecondRestoreIsIgnored()
    {
        // A state token is consumed by restoring it; restoring it again leaves later changes in place.
        using Bitmap bitmap = new(4, 4);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.PageUnit = GraphicsUnit.Pixel;

        GraphicsState state = graphics.Save();
        graphics.TranslateTransform(4, 5);
        graphics.Restore(state);
        graphics.TransformElements.Should().Be(Matrix3x2.Identity);

        graphics.TranslateTransform(6, 7);
        graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        graphics.Restore(state);

        graphics.TransformElements.Should().Be(Matrix3x2.CreateTranslation(6, 7));
        graphics.InterpolationMode.Should().Be(InterpolationMode.NearestNeighbor);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Restore_StateFromAnotherGraphics_IsIgnored(bool targetHasSavedState)
    {
        // A state saved on one Graphics is not valid on another. Restoring it there changes nothing,
        // whether or not the target has saved states of its own, and both objects keep their stacks.
        using Bitmap sourceBitmap = new(4, 4);
        using Graphics source = Graphics.FromImage(sourceBitmap);
        using Bitmap targetBitmap = new(4, 4);
        using Graphics target = Graphics.FromImage(targetBitmap);
        source.PageUnit = GraphicsUnit.Pixel;
        target.PageUnit = GraphicsUnit.Pixel;

        GraphicsState sourceState = source.Save();
        GraphicsState targetState = targetHasSavedState ? target.Save() : null;

        target.TranslateTransform(2, 3);
        target.SetClip(new Rectangle(1, 1, 2, 2));
        target.SmoothingMode = SmoothingMode.AntiAlias;
        DrawingState targetChanged = DrawingState.Capture(target);

        target.Restore(sourceState);
        DrawingState.Capture(target).Should().Be(targetChanged);

        if (targetHasSavedState)
        {
            target.Restore(targetState);
            target.TransformElements.Should().Be(Matrix3x2.Identity);
            target.SmoothingMode.Should().Be(SmoothingMode.None);
        }

        source.TranslateTransform(8, 9);
        source.CompositingMode = CompositingMode.SourceCopy;
        source.Restore(sourceState);
        source.TransformElements.Should().Be(Matrix3x2.Identity);
        source.CompositingMode.Should().Be(CompositingMode.SourceOver);
    }

    [Theory]
    [InlineData(PixelOffsetMode.Default, PixelOffsetMode.Half)]
    [InlineData(PixelOffsetMode.HighSpeed, PixelOffsetMode.HighQuality)]
    [InlineData(PixelOffsetMode.HighQuality, PixelOffsetMode.None)]
    [InlineData(PixelOffsetMode.None, PixelOffsetMode.HighSpeed)]
    [InlineData(PixelOffsetMode.Half, PixelOffsetMode.Default)]
    public void Restore_PixelOffsetMode_RestoresSavedMode(PixelOffsetMode savedMode, PixelOffsetMode changedMode)
    {
        // Every settable pixel offset mode is captured by Save and brought back by Restore, and a rejected
        // Invalid assignment made after saving does not disturb either the live or the restored mode.
        using Bitmap bitmap = new(4, 4);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.PixelOffsetMode = savedMode;
        GraphicsState state = graphics.Save();

        graphics.PixelOffsetMode = changedMode;
        Action setInvalid = () => graphics.PixelOffsetMode = PixelOffsetMode.Invalid;
        setInvalid.Should().ThrowExactly<ArgumentException>();
        graphics.PixelOffsetMode.Should().Be(changedMode);

        graphics.Restore(state);
        graphics.PixelOffsetMode.Should().Be(savedMode);
    }

    [Fact]
    public void SaveAndRestore_DisposedGraphics_ThrowsArgumentException()
    {
        // Once the Graphics is disposed, neither saving nor restoring a previously saved state is valid.
        using Bitmap bitmap = new(4, 4);
        Graphics graphics = Graphics.FromImage(bitmap);
        GraphicsState state = graphics.Save();
        graphics.Dispose();

        Action save = () => graphics.Save();
        Action restore = () => graphics.Restore(state);

        save.Should().Throw<ArgumentException>();
        restore.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Restore_RemovesContextInfoForThatStateAndLaterStatesOnly()
    {
        // Besides the native state, each save records the clip that GetContextInfo combines with the
        // current clip (the most recent record is used). Restoring a state removes its record and every
        // later one, while tokens that are not on the stack (from another Graphics or already restored)
        // leave the records in place.
        using Bitmap otherBitmap = new(4, 4);
        using Graphics other = Graphics.FromImage(otherBitmap);
        GraphicsState foreignState = other.Save();

        using Bitmap bitmap = new(16, 16);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.PageUnit = GraphicsUnit.Pixel;

        graphics.SetClip(new Rectangle(0, 0, 8, 8));
        GraphicsState outerState = graphics.Save();
        graphics.SetClip(new Rectangle(2, 2, 8, 8));
        GraphicsState innerState = graphics.Save();
        graphics.SetClip(s_fullClip);
        ContextClipBounds(graphics).Should().BeApproximately(new RectangleF(2, 2, 8, 8), precision: 0.0001f);

        graphics.Restore(foreignState);
        graphics.ClipBounds.Should().BeApproximately((RectangleF)s_fullClip, precision: 0.0001f);
        ContextClipBounds(graphics).Should().BeApproximately(new RectangleF(2, 2, 8, 8), precision: 0.0001f);

        graphics.Restore(innerState);
        graphics.ClipBounds.Should().BeApproximately(new RectangleF(2, 2, 8, 8), precision: 0.0001f);
        graphics.SetClip(s_fullClip);
        ContextClipBounds(graphics).Should().BeApproximately(new RectangleF(0, 0, 8, 8), precision: 0.0001f);

        graphics.Restore(innerState);
        ContextClipBounds(graphics).Should().BeApproximately(new RectangleF(0, 0, 8, 8), precision: 0.0001f);

        graphics.Restore(outerState);
        graphics.ClipBounds.Should().BeApproximately(new RectangleF(0, 0, 8, 8), precision: 0.0001f);
        graphics.SetClip(s_fullClip);
        ContextClipBounds(graphics).Should().BeApproximately((RectangleF)s_fullClip, precision: 0.0001f);
    }

    [Fact]
    public void Restore_OuterState_RemovesNestedContextInfo()
    {
        // Restoring an outer state directly also removes its own GetContextInfo record and those of the
        // nested saves, and a discarded nested token restored afterwards neither changes the state nor
        // brings them back. Every save records a finite clip so that any record left behind would show.
        using Bitmap bitmap = new(16, 16);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.PageUnit = GraphicsUnit.Pixel;

        graphics.SetClip(new Rectangle(1, 1, 14, 14));
        GraphicsState outerState = graphics.Save();
        graphics.SetClip(new Rectangle(0, 0, 8, 8));
        GraphicsState middleState = graphics.Save();
        graphics.SetClip(new Rectangle(2, 2, 8, 8));
        graphics.Save();
        graphics.SetClip(s_fullClip);
        ContextClipBounds(graphics).Should().BeApproximately(new RectangleF(2, 2, 8, 8), precision: 0.0001f);

        graphics.Restore(outerState);
        graphics.ClipBounds.Should().BeApproximately(new RectangleF(1, 1, 14, 14), precision: 0.0001f);
        graphics.SetClip(s_fullClip);
        ContextClipBounds(graphics).Should().BeApproximately((RectangleF)s_fullClip, precision: 0.0001f);

        graphics.SetClip(new Rectangle(4, 4, 8, 8));
        graphics.Restore(middleState);
        graphics.ClipBounds.Should().BeApproximately(new RectangleF(4, 4, 8, 8), precision: 0.0001f);
        ContextClipBounds(graphics).Should().BeApproximately(new RectangleF(4, 4, 8, 8), precision: 0.0001f);
    }

    [Fact]
    public void SaveAndRestore_WhileHdcIsAcquired_ThrowsAndKeepsSavedState()
    {
        // While its device context is handed out the Graphics is busy, so Save and Restore both fail. Neither
        // failure changes the native state or the saved-state records, and the failed restore does not
        // consume the token: once the device context is released, the same token still restores the state.
        using Bitmap bitmap = new(16, 16);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.PageUnit = GraphicsUnit.Pixel;

        graphics.SetClip(new Rectangle(0, 0, 8, 8));
        GraphicsState state = graphics.Save();
        graphics.SetClip(new Rectangle(2, 2, 8, 8));
        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        IntPtr hdc = graphics.GetHdc();
        try
        {
            Action save = () => graphics.Save();
            Action restore = () => graphics.Restore(state);

            save.Should().Throw<InvalidOperationException>();
            restore.Should().Throw<InvalidOperationException>();
        }
        finally
        {
            graphics.ReleaseHdc(hdc);
        }

        graphics.ClipBounds.Should().BeApproximately(new RectangleF(2, 2, 8, 8), precision: 0.0001f);
        graphics.SmoothingMode.Should().Be(SmoothingMode.AntiAlias);
        ContextClipBounds(graphics).Should().BeApproximately(new RectangleF(2, 2, 6, 6), precision: 0.0001f);

        graphics.Restore(state);
        graphics.ClipBounds.Should().BeApproximately(new RectangleF(0, 0, 8, 8), precision: 0.0001f);
        graphics.SmoothingMode.Should().Be(SmoothingMode.None);
        graphics.SetClip(s_fullClip);
        ContextClipBounds(graphics).Should().BeApproximately((RectangleF)s_fullClip, precision: 0.0001f);
    }

    [Fact]
    public void Save_ReturnsDistinctOpaqueStateTokens()
    {
        // GraphicsState is an opaque, sealed MarshalByRefObject token produced only by Save: callers cannot
        // construct one, it exposes no members of its own and it does not own a disposable resource. Each
        // save returns a new token.
        Type stateType = typeof(GraphicsState);
        stateType.IsSealed.Should().BeTrue();
        stateType.BaseType.Should().Be(typeof(MarshalByRefObject));
        stateType.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Should().BeEmpty();
        typeof(IDisposable).IsAssignableFrom(stateType).Should().BeFalse();

        using Bitmap bitmap = new(4, 4);
        using Graphics graphics = Graphics.FromImage(bitmap);
        GraphicsState first = graphics.Save();
        GraphicsState second = graphics.Save();

        first.Should().NotBeNull();
        second.Should().NotBeNull();
        second.Should().NotBeSameAs(first);
    }

    private static RectangleF ContextClipBounds(Graphics graphics)
    {
        graphics.GetContextInfo(out PointF offset, out Region? clip);
        offset.IsEmpty.Should().BeTrue();
        clip.Should().NotBeNull();
        using (clip)
        {
            return clip!.GetBounds(graphics);
        }
    }

    private readonly record struct DrawingState(
        Matrix3x2 Transform,
        RectangleF ClipBounds,
        bool ClipIsInfinite,
        CompositingMode CompositingMode,
        CompositingQuality CompositingQuality,
        InterpolationMode InterpolationMode,
        PixelOffsetMode PixelOffsetMode,
        SmoothingMode SmoothingMode,
        TextRenderingHint TextRenderingHint,
        int TextContrast,
        Point RenderingOrigin,
        float PageScale,
        GraphicsUnit PageUnit)
    {
        public static DrawingState Capture(Graphics graphics)
        {
            using Region clip = graphics.Clip;
            return new(
                graphics.TransformElements,
                graphics.ClipBounds,
                clip.IsInfinite(graphics),
                graphics.CompositingMode,
                graphics.CompositingQuality,
                graphics.InterpolationMode,
                graphics.PixelOffsetMode,
                graphics.SmoothingMode,
                graphics.TextRenderingHint,
                graphics.TextContrast,
                graphics.RenderingOrigin,
                graphics.PageScale,
                graphics.PageUnit);
        }
    }
}
