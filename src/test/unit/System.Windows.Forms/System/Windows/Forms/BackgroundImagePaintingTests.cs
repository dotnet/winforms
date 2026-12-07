// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using Moq;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Verifies design-time and runtime painting of container background images.
/// </summary>
public class BackgroundImagePaintingTests
{
    public static IEnumerable<TheoryDataRow<FlatStyle?, VisualStylesMode, ImageLayout, bool>> Paint_TestData()
    {
        FlatStyle?[] flatStyles = [null, FlatStyle.Standard, FlatStyle.Popup, FlatStyle.Flat];
        foreach (FlatStyle? flatStyle in flatStyles)
        {
            foreach (VisualStylesMode mode in new[] { VisualStylesMode.Classic, VisualStylesMode.Net11 })
            {
                foreach (ImageLayout layout in Enum.GetValues<ImageLayout>())
                {
                    yield return new TheoryDataRow<FlatStyle?, VisualStylesMode, ImageLayout, bool>(flatStyle, mode, layout, false);
                    yield return new TheoryDataRow<FlatStyle?, VisualStylesMode, ImageLayout, bool>(flatStyle, mode, layout, true);
                }
            }
        }
    }

    [WinFormsTheory]
    [MemberData(nameof(Paint_TestData))]
    public void BackgroundImage_Paint_UsesBuffer(
        FlatStyle? flatStyle,
        VisualStylesMode mode,
        ImageLayout layout,
        bool layoutFirst)
    {
        using Control control = flatStyle is { } style
            ? new GroupBox { FlatStyle = style }
            : new Panel();
        using Bitmap background = new(8, 8, PixelFormat.Format24bppRgb);
        Mock<ISite> site = new();
        site.Setup(s => s.DesignMode).Returns(true);
        control.Site = site.Object;
        control.VisualStylesMode = mode;

        if (layoutFirst)
        {
            control.BackgroundImageLayout = layout;
        }

        control.BackgroundImage = background;
        if (!layoutFirst)
        {
            control.BackgroundImageLayout = layout;
        }

        Assert.False(control.IsHandleCreated);
        Assert.NotEqual(IntPtr.Zero, control.Handle);

        using Bitmap target = new(control.Width, control.Height);
        using Graphics graphics = Graphics.FromImage(target);
        graphics.Clear(Color.Magenta);
        IntPtr eraseHdc = graphics.GetHdc();
        try
        {
            PInvokeCore.SendMessage(control, PInvokeCore.WM_ERASEBKGND, (WPARAM)eraseHdc);
        }
        finally
        {
            graphics.ReleaseHdc(eraseHdc);
        }

        Assert.Equal(Color.Magenta.ToArgb(), target.GetPixel(0, 0).ToArgb());

        IntPtr targetHdc = graphics.GetHdc();
        List<IntPtr> paintHdcs = [];
        control.Paint += (_, e) =>
        {
            IntPtr paintHdc = e.Graphics.GetHdc();
            try
            {
                paintHdcs.Add(paintHdc);
            }
            finally
            {
                e.Graphics.ReleaseHdc(paintHdc);
            }
        };

        try
        {
            PInvokeCore.SendMessage(control, PInvokeCore.WM_PAINT, (WPARAM)targetHdc);
            control.Size += new Size(10, 10);
            PInvokeCore.SendMessage(control, PInvokeCore.WM_PAINT, (WPARAM)targetHdc);
        }
        finally
        {
            graphics.ReleaseHdc(targetHdc);
        }

        Assert.Equal(2, paintHdcs.Count);
        Assert.All(paintHdcs, paintHdc => Assert.NotEqual(targetHdc, paintHdc));
        Assert.NotEqual(Color.Magenta.ToArgb(), target.GetPixel(target.Width / 2, target.Height / 2).ToArgb());
    }

    [WinFormsTheory]
    [InlineData(null, false)]
    [InlineData(null, true)]
    [InlineData(FlatStyle.Standard, false)]
    [InlineData(FlatStyle.Standard, true)]
    [InlineData(FlatStyle.Popup, false)]
    [InlineData(FlatStyle.Popup, true)]
    [InlineData(FlatStyle.Flat, false)]
    [InlineData(FlatStyle.Flat, true)]
    public void BackgroundImage_Paint_AtRuntimeDoesNotEnableBuffering(FlatStyle? flatStyle, bool hasSite)
    {
        using Control control = flatStyle is { } style
            ? new GroupBox { FlatStyle = style }
            : new Panel();
        if (hasSite)
        {
            Mock<ISite> site = new();
            site.Setup(s => s.DesignMode).Returns(false);
            control.Site = site.Object;
        }

        using Bitmap background = new(8, 8, PixelFormat.Format24bppRgb);
        control.BackgroundImage = background;
        Assert.NotEqual(IntPtr.Zero, control.Handle);

        using Bitmap target = new(control.Width, control.Height);
        using Graphics graphics = Graphics.FromImage(target);
        IntPtr targetHdc = graphics.GetHdc();
        IntPtr paintHdc = IntPtr.Zero;
        int paintCount = 0;
        control.Paint += (_, e) =>
        {
            paintCount++;
            paintHdc = e.Graphics.GetHdc();
            e.Graphics.ReleaseHdc(paintHdc);
        };

        try
        {
            PInvokeCore.SendMessage(control, PInvokeCore.WM_PAINT, (WPARAM)targetHdc);
        }
        finally
        {
            graphics.ReleaseHdc(targetHdc);
        }

        Assert.Equal(1, paintCount);
        Assert.Equal(targetHdc, paintHdc);
    }
}
