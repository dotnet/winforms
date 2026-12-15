// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;

namespace System.Drawing.Imaging.Effects.Tests;

public unsafe class EffectLifetimeTests
{
    private const int Width = 6;
    private const int Height = 5;

    private static readonly Dictionary<string, Func<Effect>> s_effectFactories = new()
    {
        [nameof(BlackSaturationCurveEffect)] = () => new BlackSaturationCurveEffect(CurveChannel.All, 100),
        [nameof(BlurEffect)] = () => new BlurEffect(2.0f, expandEdge: false),
        [nameof(BrightnessContrastEffect)] = () => new BrightnessContrastEffect(60, 40),
        [nameof(ColorBalanceEffect)] = () => new ColorBalanceEffect(50, -40, 30),
        [nameof(ColorLookupTableEffect)] = CreateColorLookupTableEffect,
        [nameof(ColorMatrixEffect)] = () => new ColorMatrixEffect(new ColorMatrix { Matrix00 = 0.5f, Matrix11 = 0.25f }),
        [nameof(ContrastCurveEffect)] = () => new ContrastCurveEffect(CurveChannel.Red, 80),
        [nameof(DensityCurveEffect)] = () => new DensityCurveEffect(CurveChannel.All, 120),
        [nameof(ExposureCurveEffect)] = () => new ExposureCurveEffect(CurveChannel.Green, -150),
        [nameof(GrayScaleEffect)] = () => new GrayScaleEffect(),
        [nameof(HighlightCurveEffect)] = () => new HighlightCurveEffect(CurveChannel.All, 70),
        [nameof(InvertEffect)] = () => new InvertEffect(),
        [nameof(LevelsEffect)] = () => new LevelsEffect(60, 30, 20),
        [nameof(MidtoneCurveEffect)] = () => new MidtoneCurveEffect(CurveChannel.Blue, -60),
        [nameof(SepiaEffect)] = () => new SepiaEffect(),
        [nameof(ShadowCurveEffect)] = () => new ShadowCurveEffect(CurveChannel.All, 70),
        [nameof(SharpenEffect)] = () => new SharpenEffect(3.0f, 80.0f),
        [nameof(TintEffect)] = () => new TintEffect(120, 80),
        [nameof(VividEffect)] = () => new VividEffect(),
        [nameof(WhiteSaturationCurveEffect)] = () => new WhiteSaturationCurveEffect(CurveChannel.All, 120),
    };

    public static TheoryData<string> EffectNames => [.. s_effectFactories.Keys];

    // Every concrete effect owns one native effect from construction. The native effect survives repeated
    // ApplyEffect and Graphics.DrawImage calls unchanged, and every call produces exactly the same pixels as a fresh,
    // unused identical effect used only once, so neither call releases nor alters the native effect. The fixture is
    // checked to be visibly changed by each effect so that lost parameters cannot go unnoticed.
    [Theory]
    [MemberData(nameof(EffectNames))]
    public void Effect_RepeatedDrawing_RetainsNativeEffectAndParameters(string effectName)
    {
        using Bitmap source = CreateGradientBitmap();
        using Bitmap expectedApplied = CreateGradientBitmap();
        using (Effect reference = s_effectFactories[effectName]())
        {
            expectedApplied.ApplyEffect(reference);
        }

        using Bitmap expectedDrawn = new(Width, Height);
        using (Effect reference = s_effectFactories[effectName]())
        {
            DrawWithEffect(source, reference, expectedDrawn);
        }

        AssertDifferentPixels(source, expectedApplied);
        AssertDifferentPixels(source, expectedDrawn);

        using Effect effect = s_effectFactories[effectName]();
        nint nativeEffect = (nint)effect.NativeEffect;
        nativeEffect.Should().NotBe(0);

        for (int i = 0; i < 3; i++)
        {
            using Bitmap applied = CreateGradientBitmap();
            applied.ApplyEffect(effect);
            ((nint)effect.NativeEffect).Should().Be(nativeEffect);
            AssertSamePixels(expectedApplied, applied);

            using Bitmap drawn = new(Width, Height);
            DrawWithEffect(source, effect, drawn);
            ((nint)effect.NativeEffect).Should().Be(nativeEffect);
            AssertSamePixels(expectedDrawn, drawn);
        }
    }

    // Disposing any concrete effect clears its native effect, after which ApplyEffect rejects it with
    // ObjectDisposedException instead of passing a null native effect to GDI+ and leaves the bitmap untouched.
    // Graphics.DrawImage does not validate the effect: GDI+ receives no effect and draws the source unmodified, so
    // the disposed native effect is never used. Disposing again is a harmless no-op with the same results.
    [Theory]
    [MemberData(nameof(EffectNames))]
    public void Effect_DisposeRepeatedly_ClearsNativeEffectAndRejectsApply(string effectName)
    {
        Effect effect = s_effectFactories[effectName]();
        ((nint)effect.NativeEffect).Should().NotBe(0);

        for (int i = 0; i < 2; i++)
        {
            effect.Dispose();
            ((nint)effect.NativeEffect).Should().Be(0);

            using Bitmap bitmap = CreateGradientBitmap();
            using Bitmap original = CreateGradientBitmap();
            Action apply = () => bitmap.ApplyEffect(effect);
            Action applyArea = () => bitmap.ApplyEffect(effect, new Rectangle(1, 1, 2, 2));
            apply.Should().Throw<ObjectDisposedException>().Which.ObjectName.Should().Be(effect.GetType().FullName);
            applyArea.Should().Throw<ObjectDisposedException>();
            AssertSamePixels(original, bitmap);

            using Bitmap target = new(Width, Height);
            DrawWithEffect(bitmap, effect, target);

            AssertSamePixels(original, target);
            ((nint)effect.NativeEffect).Should().Be(0);
        }
    }

    // Dispose() hands the native effect to the protected Dispose(bool) override, where Effect deletes and clears it.
    // Only the first call sees a live native effect and clears it; a repeated Dispose() reaches the override with no
    // native effect left to delete. Finalization is suppressed by the first call, so after a single Dispose() or two,
    // the finalizer never runs for the disposed effect.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Dispose_ClearsNativeEffectOnceAndSuppressesFinalizer(int disposeCount)
    {
        List<DisposeRecord> log = [];
        WeakReference reference = CreateAndDispose(log, disposeCount);

        CollectUntilFinalized(reference);

        DisposeRecord first = new(Disposing: true, HadNativeEffect: true, HasNativeEffectAfter: false);
        DisposeRecord repeated = new(Disposing: true, HadNativeEffect: false, HasNativeEffectAfter: false);
        lock (log)
        {
            log.Should().Equal(disposeCount == 1 ? [first] : [first, repeated]);
        }
    }

    // An effect that is used for drawing but never disposed is cleaned up by its finalizer, which calls
    // Dispose(false) exactly once while the native effect is still live, so Effect deletes and clears it.
    [Fact]
    public void Finalize_UndisposedEffect_ClearsNativeEffectOnce()
    {
        List<DisposeRecord> log = [];
        WeakReference reference = CreateUseAndAbandon(log);

        CollectUntilFinalized(reference);

        lock (log)
        {
            log.Should().Equal(new DisposeRecord(Disposing: false, HadNativeEffect: true, HasNativeEffectAfter: false));
        }
    }

    // When parameter validation fails after the native effect was created, the constructor throws and the partially
    // constructed effect is unreachable; its finalizer still calls Dispose(false) exactly once with the native effect
    // live, so Effect deletes and clears it.
    [Fact]
    public void Finalize_ConstructorRejectsParameters_ClearsNativeEffectOnce()
    {
        List<DisposeRecord> log = [];
        ConstructWithInvalidRadius(log);

        for (int i = 0; i < 10 && LogCount(log) == 0; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        lock (log)
        {
            log.Should().Equal(new DisposeRecord(Disposing: false, HadNativeEffect: true, HasNativeEffectAfter: false));
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CreateAndDispose(List<DisposeRecord> log, int disposeCount)
    {
        TrackingBlurEffect effect = new(log, 1.0f);
        using (Bitmap bitmap = CreateGradientBitmap())
        {
            bitmap.ApplyEffect(effect);
        }

        for (int i = 0; i < disposeCount; i++)
        {
            effect.Dispose();
        }

        return new WeakReference(effect);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference CreateUseAndAbandon(List<DisposeRecord> log)
    {
        TrackingBlurEffect effect = new(log, 1.0f);
        using Bitmap bitmap = CreateGradientBitmap();
        using Bitmap target = new(Width, Height);
        using Graphics graphics = Graphics.FromImage(target);
        bitmap.ApplyEffect(effect);
        graphics.DrawImage(bitmap, effect);

        lock (log)
        {
            log.Should().BeEmpty();
        }

        return new WeakReference(effect);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ConstructWithInvalidRadius(List<DisposeRecord> log)
    {
        Action action = () => _ = new TrackingBlurEffect(log, -1.0f);
        action.Should().Throw<ArgumentException>();
    }

    private static int LogCount(List<DisposeRecord> log)
    {
        lock (log)
        {
            return log.Count;
        }
    }

    private static void CollectUntilFinalized(WeakReference reference)
    {
        for (int i = 0; i < 10 && reference.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        reference.IsAlive.Should().BeFalse();

        // A short weak reference is cleared before the finalizer runs, so wait for it explicitly.
        GC.WaitForPendingFinalizers();
    }

    private static void DrawWithEffect(Bitmap source, Effect effect, Bitmap target)
    {
        using Graphics graphics = Graphics.FromImage(target);
        graphics.CompositingMode = CompositingMode.SourceCopy;
        graphics.DrawImage(source, effect);
    }

    private static ColorLookupTableEffect CreateColorLookupTableEffect()
    {
        byte[] table = new byte[256];
        for (int i = 0; i < table.Length; i++)
        {
            table[i] = (byte)(255 - i);
        }

        return new ColorLookupTableEffect(table, table, table, table);
    }

    private static Bitmap CreateGradientBitmap()
    {
        Bitmap bitmap = new(Width, Height);
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                bitmap.SetPixel(x, y, Color.FromArgb(255, 40 * x, 50 * y, 200 - (20 * x)));
            }
        }

        return bitmap;
    }

    private static void AssertSamePixels(Bitmap expected, Bitmap actual)
    {
        actual.Size.Should().Be(expected.Size);
        for (int y = 0; y < expected.Height; y++)
        {
            for (int x = 0; x < expected.Width; x++)
            {
                actual.GetPixel(x, y).ToArgb().Should().Be(expected.GetPixel(x, y).ToArgb(), $"pixel ({x}, {y})");
            }
        }
    }

    private static void AssertDifferentPixels(Bitmap original, Bitmap changed)
    {
        bool anyDifferent = false;
        for (int y = 0; y < original.Height && !anyDifferent; y++)
        {
            for (int x = 0; x < original.Width && !anyDifferent; x++)
            {
                anyDifferent = original.GetPixel(x, y).ToArgb() != changed.GetPixel(x, y).ToArgb();
            }
        }

        anyDifferent.Should().BeTrue("the effect must visibly change the fixture");
    }

    private readonly record struct DisposeRecord(bool Disposing, bool HadNativeEffect, bool HasNativeEffectAfter);

    // Field initializers run before the base constructor, so the log is available even when that constructor throws.
    private sealed class TrackingBlurEffect(List<DisposeRecord> log, float radius) : BlurEffect(radius, expandEdge: false)
    {
        private readonly List<DisposeRecord> _log = log;

        protected override void Dispose(bool disposing)
        {
            bool hadNativeEffect = NativeEffect is not null;
            base.Dispose(disposing);
            lock (_log)
            {
                _log.Add(new DisposeRecord(disposing, hadNativeEffect, NativeEffect is not null));
            }
        }
    }
}
