// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms.Metafiles;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests rendering behavior for system and custom ToolStrip renderers.
/// </summary>
public class ToolStripRendererRenderingTests
{
    // Scenario: The system renderer selects the renderer appropriate for the current display settings.
    [WinFormsFact]
    public void SystemRenderer_CurrentDisplayMode_SelectsExpectedOverride()
    {
        ToolStripSystemRenderer renderer = new();

        if (DisplayInformation.HighContrast)
        {
            Assert.Same(renderer.HighContrastRenderer, renderer.RendererOverride);
        }
        else if (Application.IsDarkModeEnabled)
        {
            Assert.Same(renderer.DarkModeRenderer, renderer.RendererOverride);
        }
        else
        {
            Assert.Null(renderer.RendererOverride);
        }
    }

    // Scenario: Disabled menu text remains disabled-colored when selected or pressed in dark rendering.
    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void SystemRenderer_DarkMenuText_DisabledStateTakesPrecedence(bool selected, bool pressed)
    {
        Color disabledNormal = CaptureDarkMenuText(enabled: false, selected: false, pressed: false);
        Color disabledState = CaptureDarkMenuText(enabled: false, selected, pressed);
        Color enabledState = CaptureDarkMenuText(enabled: true, selected, pressed);

        Assert.Equal(disabledNormal.ToArgb(), disabledState.ToArgb());
        Assert.NotEqual(enabledState.ToArgb(), disabledState.ToArgb());
        Assert.False(ControlPaint.IsDark(disabledState));
        Assert.False(ControlPaint.IsDark(enabledState));
    }

    // Scenario: Light and high-contrast menu text uses the current system colors for each item state.
    [WinFormsTheory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    public void SystemRenderer_MenuText_UsesSystemPalette(bool highContrast, bool selected, bool disabled)
    {
        using ToolStripMenuItem item = new("Menu") { Enabled = !disabled };
        if (selected)
        {
            item.Select();
        }

        Assert.Equal(selected, item.Selected);
        Color requested = selected ? SystemColors.HighlightText : SystemColors.MenuText;
        Color expected = disabled
            ? SystemColors.GrayText
            : selected
                ? SystemColors.HighlightText
                : highContrast ? SystemColors.ControlText : SystemColors.MenuText;

        Color actual = CaptureTextColor(new SystemRendererVariant(highContrast: highContrast), item, requested);

        Assert.Equal(expected.ToArgb(), actual.ToArgb());
    }

    // Scenario: A pressed, unselected menu item uses highlight text only with high-contrast rendering.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SystemRenderer_PressedMenuText_UsesHighContrastHighlight(bool highContrast)
    {
        using ToolStrip owner = new();
        using ToolStripMenuItem item = new("Menu");
        owner.Items.Add(item);
        item.Push(true);

        Assert.True(item.Pressed);
        Assert.False(item.Selected);
        Color requested = GetDistinctColor(SystemColors.HighlightText);
        Color expected = highContrast ? SystemColors.HighlightText : requested;
        Color actual = CaptureTextColor(new SystemRendererVariant(highContrast: highContrast), item, requested);

        Assert.Equal(expected.ToArgb(), actual.ToArgb());
    }

    // Scenario: Checked buttons and top-level menu items use highlight text in high-contrast rendering.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SystemRenderer_HighContrastCheckedText_UsesHighlightColor(bool menuItem)
    {
        using ToolStrip owner = new();
        using ToolStripItem item = menuItem
            ? new ToolStripMenuItem("Menu") { Checked = true }
            : new ToolStripButton("Button") { Checked = true };
        owner.Items.Add(item);

        Assert.False(item.IsOnDropDown);
        Assert.False(item.Selected);
        Color requested = GetDistinctColor(SystemColors.HighlightText);
        Color light = CaptureTextColor(new SystemRendererVariant(), item, requested, explicitColor: true);
        Color highContrast = CaptureTextColor(
            new SystemRendererVariant(highContrast: true), item, requested, explicitColor: true);

        Assert.Equal(requested.ToArgb(), light.ToArgb());
        Assert.Equal(SystemColors.HighlightText.ToArgb(), highContrast.ToArgb());
        Assert.NotEqual(light.ToArgb(), highContrast.ToArgb());
    }

    // Scenario: An explicitly supplied text color is retained for enabled items but not disabled items.
    [WinFormsTheory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public void SystemRenderer_ExplicitMenuTextColor_RespectsItemState(bool highContrast, bool selected, bool disabled)
    {
        using ToolStripMenuItem item = new("Menu") { Enabled = !disabled };
        if (selected)
        {
            item.Select();
        }

        Assert.Equal(selected, item.Selected);
        Color customColor = Color.Goldenrod;
        Color expected = disabled ? SystemColors.GrayText : customColor;
        Color actual = CaptureTextColor(
            new SystemRendererVariant(highContrast: highContrast),
            item,
            customColor,
            explicitColor: true);

        Assert.Equal(expected.ToArgb(), actual.ToArgb());
    }

    // Scenario: Dark rendering preserves a custom normal text color but prioritizes selected and disabled states.
    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void SystemRenderer_DarkMenuText_CustomColorRespectsItemState(bool selected, bool disabled)
    {
        using ToolStripMenuItem item = new("Menu") { Enabled = !disabled };
        if (selected)
        {
            item.Select();
        }

        Assert.Equal(selected, item.Selected);
        Color customColor = Color.Goldenrod;
        Color expected = disabled
            ? CaptureDarkMenuText(enabled: false, selected: false, pressed: false)
            : selected
                ? CaptureDarkMenuText(enabled: true, selected: true, pressed: false)
                : customColor;
        Color actual = CaptureTextColor(new SystemRendererVariant(dark: true), item, customColor, explicitColor: true);

        Assert.Equal(expected.ToArgb(), actual.ToArgb());
    }

    // Scenario: Rendering enabled and disabled images and checks leaves the caller's image and graphics usable.
    [WinFormsTheory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    public void SystemRenderer_ImagesAndChecks_BorrowCallerResources(bool dark, bool highContrast, bool disabled)
    {
        SystemRendererVariant renderer = new(dark, highContrast);
        using Bitmap image = new(12, 12);
        using (Graphics imageGraphics = Graphics.FromImage(image))
        {
            imageGraphics.Clear(Color.Red);
        }

        using Bitmap destination = new(32, 16);
        using Graphics graphics = Graphics.FromImage(destination);
        graphics.Clear(Color.White);
        using ToolStripMenuItem item = new() { Enabled = !disabled, Image = image };

        renderer.DrawItemImage(new ToolStripItemImageRenderEventArgs(graphics, item, image, new Rectangle(0, 0, 12, 12)));
        renderer.DrawItemCheck(new ToolStripItemImageRenderEventArgs(graphics, item, image, new Rectangle(16, 0, 12, 12)));

        Assert.NotEqual(Color.White.ToArgb(), destination.GetPixel(6, 6).ToArgb());
        Assert.NotEqual(Color.White.ToArgb(), destination.GetPixel(22, 6).ToArgb());
        item.Dispose();
        Assert.Equal(Color.Red.ToArgb(), image.GetPixel(6, 6).ToArgb());
        graphics.FillRectangle(Brushes.Blue, 0, 0, 1, 1);
        Assert.Equal(Color.Blue.ToArgb(), destination.GetPixel(0, 0).ToArgb());
    }

    // Scenario: High-contrast rendering preserves the palette of disabled indexed images and check marks.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SystemRenderer_HighContrastDisabledIndexedImage_PreservesPalette(bool check)
    {
        SystemRendererVariant renderer = new(highContrast: true);
        using Bitmap image = new(12, 12, PixelFormat.Format8bppIndexed);
        ColorPalette palette = image.Palette;
        palette.Entries[0] = Color.Red;
        image.Palette = palette;
        Assert.Equal(Color.Red.ToArgb(), image.GetPixel(6, 6).ToArgb());

        using Bitmap destination = new(12, 12);
        using Graphics graphics = Graphics.FromImage(destination);
        graphics.Clear(Color.Transparent);
        using ToolStripMenuItem item = new()
        {
            Enabled = false,
            Image = image,
            ImageScaling = ToolStripItemImageScaling.None
        };
        ToolStripItemImageRenderEventArgs args = new(graphics, item, image, new Rectangle(0, 0, 12, 12));

        if (check)
        {
            renderer.DrawItemCheck(args);
        }
        else
        {
            renderer.DrawItemImage(args);
        }

        Assert.Equal(Color.Red.ToArgb(), destination.GetPixel(6, 6).ToArgb());
        item.Dispose();
        Assert.Equal(Color.Red.ToArgb(), image.GetPixel(6, 6).ToArgb());
        graphics.FillRectangle(Brushes.Blue, 0, 0, 1, 1);
        Assert.Equal(Color.Blue.ToArgb(), destination.GetPixel(0, 0).ToArgb());
    }

    // Scenario: A missing image or check mark leaves the destination unchanged and graphics usable.
    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void SystemRenderer_NullImages_DoNotPaint(bool dark, bool highContrast)
    {
        SystemRendererVariant renderer = new(dark, highContrast);
        using Bitmap destination = new(12, 12);
        using Graphics graphics = Graphics.FromImage(destination);
        graphics.Clear(Color.White);
        using ToolStripMenuItem item = new();
        ToolStripItemImageRenderEventArgs args = new(graphics, item, image: null, new Rectangle(0, 0, 12, 12));

        renderer.DrawItemImage(args);
        renderer.DrawItemCheck(args);

        for (int y = 0; y < destination.Height; y++)
        {
            for (int x = 0; x < destination.Width; x++)
            {
                Assert.Equal(Color.White.ToArgb(), destination.GetPixel(x, y).ToArgb());
            }
        }

        graphics.FillRectangle(Brushes.Blue, 0, 0, 1, 1);
        Assert.Equal(Color.Blue.ToArgb(), destination.GetPixel(0, 0).ToArgb());
    }

    // Scenario: Each renderer variant paints selected popup text over a custom contrasting background.
    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void SystemRenderer_Popup_PaintsSelectedMenuText(bool dark, bool highContrast)
    {
        AssertPopupPaintsSelectedMenuText(new SystemRendererVariant(dark, highContrast), darkBackground: dark);
    }

    // Scenario: The current system renderer paints the selected background and selected menu text.
    [WinFormsFact]
    public void SystemRenderer_Popup_CurrentDisplayMode_PaintsSelectedMenuText()
    {
        AssertPopupPaintsSelectedMenuText(new ToolStripSystemRenderer(), verifySystemBackground: true);
    }

    // Scenario: A custom renderer override paints the strip while its events receive strip and popup parts.
    [WinFormsFact]
    public void CustomRenderer_StripAndPopup_PaintExpectedPartsAndBorrowResources()
    {
        CustomRenderer renderer = new();
        List<(ToolStrip Strip, Rectangle Bounds)> backgrounds = [];
        List<(ToolStrip Strip, Rectangle Bounds)> borders = [];
        List<(ToolStrip Strip, Rectangle Bounds)> grips = [];
        List<ToolStripItem> buttonBackgrounds = [];
        List<ToolStripItem> menuBackgrounds = [];
        List<(ToolStripItem Item, string? Text, Rectangle Bounds, Font? Font, Color Color, bool Enabled, bool Selected)> texts = [];
        List<(ToolStripItem Item, Rectangle Bounds, Image? Image)> images = [];
        List<(ToolStripItem Item, Rectangle Bounds, Image? Image)> checks = [];
        List<(ToolStripItem? Item, Rectangle Bounds, ArrowDirection Direction)> arrows = [];
        List<(ToolStripItem Item, bool Vertical)> separators = [];

        renderer.RenderToolStripBackground += (_, e) => backgrounds.Add((e.ToolStrip, e.AffectedBounds));
        renderer.RenderToolStripBorder += (_, e) => borders.Add((e.ToolStrip, e.AffectedBounds));
        renderer.RenderGrip += (_, e) => grips.Add((e.ToolStrip, e.GripBounds));
        renderer.RenderButtonBackground += (_, e) => buttonBackgrounds.Add(e.Item);
        renderer.RenderMenuItemBackground += (_, e) => menuBackgrounds.Add(e.Item);
        renderer.RenderItemText += (_, e) =>
            texts.Add((e.Item, e.Text, e.TextRectangle, e.TextFont, e.TextColor, e.Item.Enabled, e.Item.Selected));
        renderer.RenderItemImage += (_, e) => images.Add((e.Item, e.ImageRectangle, e.Image));
        renderer.RenderItemCheck += (_, e) => checks.Add((e.Item, e.ImageRectangle, e.Image));
        renderer.RenderArrow += (_, e) => arrows.Add((e.Item, e.ArrowRectangle, e.Direction));
        renderer.RenderSeparator += (_, e) => separators.Add((e.Item, e.Vertical));

        using Bitmap image = new(8, 8);
        image.SetPixel(0, 0, Color.Red);
        using Font font = new(FontFamily.GenericSansSerif, 12);
        using ToolStrip strip = new()
        {
            AutoSize = false,
            BackColor = Color.White,
            GripStyle = ToolStripGripStyle.Visible,
            Renderer = renderer,
            Size = new Size(320, 48)
        };
        ToolStripButton button = new("Button", image)
        {
            Font = font,
            ForeColor = Color.DarkGreen,
            ImageScaling = ToolStripItemImageScaling.None
        };
        strip.Items.Add(button);
        strip.PerformLayout();

        using Bitmap stripBitmap = new(strip.Width, strip.Height);
        strip.DrawToBitmap(stripBitmap, new Rectangle(Point.Empty, strip.Size));

        Assert.Contains(backgrounds, call => ReferenceEquals(call.Strip, strip) && call.Bounds == strip.ClientRectangle);
        Assert.Contains(borders, call => ReferenceEquals(call.Strip, strip) && call.Bounds == strip.ClientRectangle);
        Assert.Contains(grips, call => ReferenceEquals(call.Strip, strip) && call.Bounds == strip.GripRectangle && HasArea(call.Bounds));
        Assert.Contains(buttonBackgrounds, item => ReferenceEquals(item, button));
        Assert.Contains(texts, call =>
            ReferenceEquals(call.Item, button) && call.Text == button.Text && ReferenceEquals(call.Font, font)
            && call.Color == button.ForeColor && FitsItem(button, call.Bounds));
        Assert.Contains(images, call => ReferenceEquals(call.Item, button) && ReferenceEquals(call.Image, image) && FitsItem(button, call.Bounds));
        Assert.Equal(Color.CornflowerBlue.ToArgb(), stripBitmap.GetPixel(strip.Width - 10, strip.Height / 2).ToArgb());

        using ToolStripDropDownMenu popup = new()
        {
            AutoClose = false,
            Renderer = renderer,
            ShowCheckMargin = true,
            ShowImageMargin = true,
            RightToLeft = RightToLeft.No,
            Font = font
        };
        ToolStripMenuItem picture = new("Picture") { Image = image };
        ToolStripMenuItem check = new("Checked") { Checked = true };
        ToolStripMenuItem submenu = new("Submenu");
        submenu.DropDownItems.Add("Child");
        ToolStripMenuItem disabled = new("Disabled") { Enabled = false };
        ToolStripSeparator separator = new();
        popup.Items.AddRange([picture, check, submenu, disabled, separator]);

        popup.Show(Point.Empty);
        try
        {
            Assert.True(popup.Visible);
            disabled.Select();
            Assert.True(disabled.Selected);
            using Bitmap popupBitmap = new(popup.Width, popup.Height);
            popup.DrawToBitmap(popupBitmap, new Rectangle(Point.Empty, popup.Size));

            Assert.Contains(backgrounds, call => ReferenceEquals(call.Strip, popup) && call.Bounds == popup.ClientRectangle);
            Assert.Contains(borders, call => ReferenceEquals(call.Strip, popup) && call.Bounds == popup.ClientRectangle);
            Assert.Contains(menuBackgrounds, item => ReferenceEquals(item, disabled));
            Assert.Contains(texts, call =>
                ReferenceEquals(call.Item, disabled) && call.Text == disabled.Text
                && !call.Enabled && call.Selected && FitsItem(disabled, call.Bounds));
            Assert.Contains(images, call =>
                ReferenceEquals(call.Item, picture) && ReferenceEquals(call.Image, image) && FitsItem(picture, call.Bounds));
            Assert.Contains(checks, call =>
                ReferenceEquals(call.Item, check) && ReferenceEquals(call.Image, check.CheckedImage) && FitsItem(check, call.Bounds));
            Assert.Contains(arrows, call =>
                ReferenceEquals(call.Item, submenu) && call.Direction == ArrowDirection.Right && FitsItem(submenu, call.Bounds));
            Assert.Contains(separators, call => ReferenceEquals(call.Item, separator) && !call.Vertical);
        }
        finally
        {
            popup.Close();
        }

        popup.Dispose();
        strip.Dispose();
        using Bitmap destination = new(16, 16);
        using Graphics graphics = Graphics.FromImage(destination);
        graphics.DrawImage(image, Point.Empty);
        Assert.Equal(Color.Red.ToArgb(), image.GetPixel(0, 0).ToArgb());
        Assert.True(graphics.MeasureString("Text", font).Width > 0);
    }

    // Scenario: Manager rendering follows the thread's renderer while an explicitly rendered strip stays isolated.
    [WinFormsFact]
    public void ToolStrip_RendererScope_FollowsManagerUnlessExplicit()
    {
        ToolStripRenderer previous = ToolStripManager.Renderer;
        CustomRenderer firstManager = new();
        CustomRenderer secondManager = new();
        CustomRenderer local = new();
        List<ToolStripItem> firstCalls = [];
        List<ToolStripItem> secondCalls = [];
        List<ToolStripItem> localCalls = [];
        firstManager.RenderItemText += (_, e) => firstCalls.Add(e.Item);
        secondManager.RenderItemText += (_, e) => secondCalls.Add(e.Item);
        local.RenderItemText += (_, e) => localCalls.Add(e.Item);

        try
        {
            ToolStripManager.Renderer = firstManager;
            using ToolStrip managedStrip = new() { AutoSize = false, Size = new Size(180, 40) };
            using ToolStrip localStrip = new() { AutoSize = false, Size = new Size(180, 40), Renderer = local };
            ToolStripButton managedItem = new("Manager");
            ToolStripButton localItem = new("Local");
            managedStrip.Items.Add(managedItem);
            localStrip.Items.Add(localItem);

            Assert.Equal(ToolStripRenderMode.ManagerRenderMode, managedStrip.RenderMode);
            Assert.Same(firstManager, managedStrip.Renderer);
            Assert.Equal(ToolStripRenderMode.Custom, localStrip.RenderMode);
            Assert.Same(local, localStrip.Renderer);
            PaintStrip(managedStrip);
            PaintStrip(localStrip);
            Assert.Contains(managedItem, firstCalls);
            Assert.DoesNotContain(localItem, firstCalls);
            Assert.Contains(localItem, localCalls);
            Assert.DoesNotContain(managedItem, localCalls);

            int firstCallCount = firstCalls.Count;
            ToolStripManager.Renderer = secondManager;
            Assert.Same(secondManager, managedStrip.Renderer);
            Assert.Same(local, localStrip.Renderer);
            PaintStrip(managedStrip);
            PaintStrip(localStrip);
            Assert.Contains(managedItem, secondCalls);
            Assert.DoesNotContain(localItem, secondCalls);
            Assert.Equal(firstCallCount, firstCalls.Count);
            Assert.DoesNotContain(managedItem, localCalls);

            localStrip.RenderMode = ToolStripRenderMode.System;
            Assert.IsType<ToolStripSystemRenderer>(localStrip.Renderer);
            Assert.Same(secondManager, managedStrip.Renderer);
            localStrip.Renderer = null;
            Assert.Equal(ToolStripRenderMode.ManagerRenderMode, localStrip.RenderMode);
            Assert.Same(secondManager, localStrip.Renderer);
            PaintStrip(localStrip);
            Assert.Contains(localItem, secondCalls);
        }
        finally
        {
            ToolStripManager.Renderer = previous;
        }
    }

    private static void AssertPopupPaintsSelectedMenuText(
        ToolStripRenderer renderer,
        bool verifySystemBackground = false,
        bool darkBackground = false)
    {
        using Font font = new(FontFamily.GenericSansSerif, 16, FontStyle.Bold);
        using ToolStripDropDownMenu popup = new()
        {
            AutoClose = false,
            Renderer = renderer,
            ShowImageMargin = false,
            Font = font
        };
        ToolStripMenuItem enabledItem = new("Enabled sample");
        ToolStripMenuItem disabledItem = new("Disabled sample") { Enabled = false };
        popup.Items.AddRange([enabledItem, disabledItem]);

        List<(ToolStripItem Item, string? Text, Rectangle Bounds, Color TextColor, bool Selected)> textCalls = [];
        renderer.RenderItemText += (_, e) =>
            textCalls.Add((e.Item, e.Text, e.TextRectangle, e.TextColor, e.Item.Selected));

        popup.Show(Point.Empty);
        try
        {
            Assert.True(popup.Visible);
            Assert.True(popup.IsHandleCreated);
            Assert.True(PInvoke.IsWindowVisible((HWND)popup.Handle));

            if (verifySystemBackground)
            {
                foreach (ToolStripMenuItem item in new[] { enabledItem, disabledItem })
                {
                    item.Select();
                    Assert.True(item.Selected);
                    using Bitmap bitmap = new(popup.Width, popup.Height);
                    popup.DrawToBitmap(bitmap, new Rectangle(Point.Empty, popup.Size));

                    Color background = bitmap.GetPixel(item.Bounds.Right - 5, item.Bounds.Top + item.Height / 2);
                    Color textColor = CaptureTextColor(renderer, item, SystemColors.HighlightText);
                    Color systemTextColor = item.Enabled ? SystemColors.HighlightText : SystemColors.GrayText;
                    if (item.Enabled)
                    {
                        Assert.Equal(SystemColors.Highlight.ToArgb(), background.ToArgb());
                    }

                    // Identical system colors are a palette choice, not a renderer regression.
                    Assert.True(
                        background.ToArgb() != textColor.ToArgb() || background.ToArgb() == systemTextColor.ToArgb(),
                        "The renderer made selected text indistinguishable from its background.");
                }
            }

            Color customBackground = Color.Black;

            // Avoid combining a forced variant's text with a different host theme's highlight.
            renderer.RenderMenuItemBackground += (_, e) =>
            {
                if (e.Item.Selected)
                {
                    using var brush = customBackground.GetCachedSolidBrushScope();
                    e.Graphics.FillRectangle(brush, new Rectangle(Point.Empty, e.Item.Size));
                }
            };

            foreach (ToolStripMenuItem item in new[] { enabledItem, disabledItem })
            {
                item.Select();
                Assert.True(item.Selected);
                Color expectedTextColor = CaptureTextColor(renderer, item, SystemColors.HighlightText);
                customBackground = !darkBackground && ControlPaint.IsDark(expectedTextColor) ? Color.White : Color.Black;
                textCalls.Clear();

                using Bitmap bitmap = new(popup.Width, popup.Height);
                popup.DrawToBitmap(bitmap, new Rectangle(Point.Empty, popup.Size));

                var matchingCalls = textCalls
                    .Where(call => ReferenceEquals(call.Item, item) && call.Text == item.Text && call.Selected)
                    .ToArray();
                Assert.NotEmpty(matchingCalls);
                var call = matchingCalls[^1];
                Color textColor = CaptureTextColor(renderer, item, call.TextColor);
                Rectangle textBounds = call.Bounds;
                textBounds.Offset(item.Bounds.Location);
                textBounds.Intersect(new Rectangle(Point.Empty, bitmap.Size));

                Assert.True(textBounds.Width > 0 && textBounds.Height > 0);
                Color background = bitmap.GetPixel(item.Bounds.Right - 5, item.Bounds.Top + item.Height / 2);
                Assert.Equal(customBackground.ToArgb(), background.ToArgb());
                Assert.NotEqual(background.ToArgb(), textColor.ToArgb());
                Assert.NotEqual(ControlPaint.IsDark(background), ControlPaint.IsDark(textColor));
                Assert.True(ContainsColor(bitmap, textBounds, textColor), "The popup did not paint the expected text color.");
            }
        }
        finally
        {
            popup.Close();
        }
    }

    private static Color CaptureDarkMenuText(bool enabled, bool selected, bool pressed)
    {
        using ToolStrip owner = new();
        ToolStripMenuItem item = new("Menu");
        owner.Items.Add(item);

        if (pressed)
        {
            item.Push(true);
        }

        if (!enabled)
        {
            owner.Enabled = false;
        }

        if (selected)
        {
            item.Select();
        }

        Assert.Equal(enabled, item.Enabled);
        Assert.Equal(selected, item.Selected);
        Assert.Equal(pressed, item.Pressed);
        return CaptureTextColor(new SystemRendererVariant(dark: true), item, SystemColors.MenuText);
    }

    private static Color GetDistinctColor(Color color)
        => color.ToArgb() == Color.Goldenrod.ToArgb() ? Color.Teal : Color.Goldenrod;

    private static Color CaptureTextColor(
        ToolStripRenderer renderer,
        ToolStripItem item,
        Color requested,
        bool explicitColor = false)
    {
        using EmfScope emf = new();
        DeviceContextState state = new(emf);
        using (Graphics graphics = Graphics.FromHdc((IntPtr)emf.HDC))
        {
            ToolStripItemTextRenderEventArgs args = new(
                graphics,
                item,
                "Menu",
                new Rectangle(0, 0, 180, 40),
                requested,
                item.Font,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            if (explicitColor)
            {
                args.TextColor = requested;
            }

            renderer.DrawItemText(args);
        }

        Color? textColor = null;
        int textRecords = 0;
        emf.EnumerateWithState((ref EmfRecord record, DeviceContextState current) =>
        {
            if (record.Type == ENHANCED_METAFILE_RECORD_TYPE.EMR_EXTTEXTOUTW)
            {
                textColor = current.TextColor;
                textRecords++;
            }

            return true;
        }, state);

        Assert.Equal(1, textRecords);
        Assert.NotNull(textColor);
        return textColor.Value;
    }

    private static bool ContainsColor(Bitmap bitmap, Rectangle bounds, Color color)
    {
        for (int y = bounds.Top; y < bounds.Bottom; y++)
        {
            for (int x = bounds.Left; x < bounds.Right; x++)
            {
                if (bitmap.GetPixel(x, y).ToArgb() == color.ToArgb())
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool HasArea(Rectangle bounds) => bounds.Width > 0 && bounds.Height > 0;

    private static bool FitsItem(ToolStripItem item, Rectangle bounds)
        => HasArea(bounds) && new Rectangle(Point.Empty, item.Size).Contains(bounds);

    private static void PaintStrip(ToolStrip strip)
    {
        strip.PerformLayout();
        using Bitmap bitmap = new(strip.Width, strip.Height);
        strip.DrawToBitmap(bitmap, new Rectangle(Point.Empty, strip.Size));
    }

    /// <summary>
    ///  Selects a system renderer variant without changing the machine's theme.
    /// </summary>
    private sealed class SystemRendererVariant(bool dark = false, bool highContrast = false) : ToolStripSystemRenderer
    {
        /// <inheritdoc/>
        internal override ToolStripRenderer? RendererOverride
            => highContrast ? HighContrastRenderer : dark ? DarkModeRenderer : null;
    }

    /// <summary>
    ///  Provides a renderer with a custom background and public rendering events.
    /// </summary>
    private sealed class CustomRenderer : ToolStripRenderer
    {
        /// <inheritdoc/>
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            => e.Graphics.FillRectangle(Brushes.CornflowerBlue, e.AffectedBounds);
    }
}
