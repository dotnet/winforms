// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Windows.Forms.VisualStyles;

namespace System.Windows.Forms.Tests;

public class ButtonRendererTests
{
    public static TheoryData<PushButtonState> ButtonStates => new()
    {
        PushButtonState.Normal,
        PushButtonState.Hot,
        PushButtonState.Pressed,
        PushButtonState.Disabled,
        PushButtonState.Default
    };

    [WinFormsTheory]
    [MemberData(nameof(ButtonStates))]
    public void DrawButton_DoesNotThrow(PushButtonState state)
    {
        using Bitmap bitmap = new(50, 20);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Rectangle bounds = new(0, 0, 50, 20);

        Exception? exception = Record.Exception(() => ButtonRenderer.DrawButton(graphics, bounds, state));
        exception.Should().BeNull();
    }

    [WinFormsTheory]
    [MemberData(nameof(ButtonStates))]
    public void DrawButton_IDeviceContext_DoesNotThrow(PushButtonState state)
    {
        // Scenario: the state-only overload draws with forced visual styles and with the application setting;
        // forcing unavailable visual styles fails explicitly, and the process-wide renderer setting is restored
        // even if drawing fails.
        using Bitmap bitmap = new(60, 25);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Rectangle bounds = new(0, 0, 60, 25);

        bool original = ButtonRenderer.RenderMatchingApplicationState;
        try
        {
            ButtonRenderer.RenderMatchingApplicationState = false;
            Exception? exception = Record.Exception(() => ButtonRenderer.DrawButton(graphics, bounds, state));
            if (VisualStyleRenderer.IsSupported)
            {
                exception.Should().BeNull();
            }
            else
            {
                exception.Should().BeOfType<InvalidOperationException>();
            }

            ButtonRenderer.RenderMatchingApplicationState = true;
            Exception? exception2 = Record.Exception(() => ButtonRenderer.DrawButton(graphics, bounds, state));
            exception2.Should().BeNull();
        }
        finally
        {
            ButtonRenderer.RenderMatchingApplicationState = original;
        }
    }

    [WinFormsTheory]
    [InlineData(PushButtonState.Normal, true)]
    [InlineData(PushButtonState.Normal, false)]
    [InlineData(PushButtonState.Hot, true)]
    [InlineData(PushButtonState.Hot, false)]
    [InlineData(PushButtonState.Pressed, true)]
    [InlineData(PushButtonState.Pressed, false)]
    [InlineData(PushButtonState.Disabled, true)]
    [InlineData(PushButtonState.Disabled, false)]
    [InlineData(PushButtonState.Default, true)]
    [InlineData(PushButtonState.Default, false)]
    public void DrawButton_Focused_DoesNotThrow(PushButtonState state, bool focused)
    {
        using Bitmap bitmap = new(80, 30);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Rectangle bounds = new(0, 0, 80, 30);

        Exception? exception = Record.Exception(() => ButtonRenderer.DrawButton(graphics, bounds, focused, state));
        exception.Should().BeNull();
    }

    [WinFormsTheory]
    [InlineData(PushButtonState.Normal, "Test", true)]
    [InlineData(PushButtonState.Normal, "Test", false)]
    [InlineData(PushButtonState.Normal, null, true)]
    [InlineData(PushButtonState.Normal, null, false)]
    [InlineData(PushButtonState.Hot, "Test", true)]
    [InlineData(PushButtonState.Hot, "Test", false)]
    [InlineData(PushButtonState.Hot, null, true)]
    [InlineData(PushButtonState.Hot, null, false)]
    [InlineData(PushButtonState.Pressed, "Test", true)]
    [InlineData(PushButtonState.Pressed, "Test", false)]
    [InlineData(PushButtonState.Pressed, null, true)]
    [InlineData(PushButtonState.Pressed, null, false)]
    [InlineData(PushButtonState.Disabled, "Test", true)]
    [InlineData(PushButtonState.Disabled, "Test", false)]
    [InlineData(PushButtonState.Disabled, null, true)]
    [InlineData(PushButtonState.Disabled, null, false)]
    [InlineData(PushButtonState.Default, "Test", true)]
    [InlineData(PushButtonState.Default, "Test", false)]
    [InlineData(PushButtonState.Default, null, true)]
    [InlineData(PushButtonState.Default, null, false)]
    public void DrawButton_TextFontFocused_DoesNotThrow(PushButtonState state, string? buttonText, bool focused)
    {
        using Bitmap bitmap = new(100, 40);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Rectangle bounds = new(0, 0, 100, 40);
        using Font font = new("Segoe UI", 10);

        Exception? exception = Record.Exception(() =>
            ButtonRenderer.DrawButton(graphics, bounds, buttonText, font, focused, state));
        exception.Should().BeNull();
    }

    [WinFormsTheory]
    [InlineData(PushButtonState.Normal, "Sample", TextFormatFlags.Default, true)]
    [InlineData(PushButtonState.Normal, "Sample", TextFormatFlags.Default, false)]
    [InlineData(PushButtonState.Normal, null, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, true)]
    [InlineData(PushButtonState.Normal, "Button", TextFormatFlags.SingleLine, false)]
    [InlineData(PushButtonState.Hot, "Sample", TextFormatFlags.Default, true)]
    [InlineData(PushButtonState.Hot, "Sample", TextFormatFlags.Default, false)]
    [InlineData(PushButtonState.Hot, null, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, true)]
    [InlineData(PushButtonState.Hot, "Button", TextFormatFlags.SingleLine, false)]
    [InlineData(PushButtonState.Pressed, "Sample", TextFormatFlags.Default, true)]
    [InlineData(PushButtonState.Pressed, "Sample", TextFormatFlags.Default, false)]
    [InlineData(PushButtonState.Pressed, null, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, true)]
    [InlineData(PushButtonState.Pressed, "Button", TextFormatFlags.SingleLine, false)]
    [InlineData(PushButtonState.Disabled, "Sample", TextFormatFlags.Default, true)]
    [InlineData(PushButtonState.Disabled, "Sample", TextFormatFlags.Default, false)]
    [InlineData(PushButtonState.Disabled, null, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, true)]
    [InlineData(PushButtonState.Disabled, "Button", TextFormatFlags.SingleLine, false)]
    [InlineData(PushButtonState.Default, "Sample", TextFormatFlags.Default, true)]
    [InlineData(PushButtonState.Default, "Sample", TextFormatFlags.Default, false)]
    [InlineData(PushButtonState.Default, null, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, true)]
    [InlineData(PushButtonState.Default, "Button", TextFormatFlags.SingleLine, false)]
    public void DrawButton_TextFontFlagsFocused_DoesNotThrow(
        PushButtonState state, string? buttonText, TextFormatFlags flags, bool focused)
    {
        using Bitmap bitmap = new(120, 50);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Rectangle bounds = new(0, 0, 120, 50);
        using Font font = new("Arial", 12);

        Exception? exception = Record.Exception(() =>
            ButtonRenderer.DrawButton(graphics, bounds, buttonText, font, flags, focused, state));
        exception.Should().BeNull();
    }

    [WinFormsTheory]
    [InlineData(PushButtonState.Normal, true)]
    [InlineData(PushButtonState.Normal, false)]
    [InlineData(PushButtonState.Hot, true)]
    [InlineData(PushButtonState.Hot, false)]
    [InlineData(PushButtonState.Pressed, true)]
    [InlineData(PushButtonState.Pressed, false)]
    [InlineData(PushButtonState.Disabled, true)]
    [InlineData(PushButtonState.Disabled, false)]
    [InlineData(PushButtonState.Default, true)]
    [InlineData(PushButtonState.Default, false)]
    public void DrawButton_ImageImageBoundsFocused_DoesNotThrow(PushButtonState state, bool focused)
    {
        using Bitmap bitmap = new(120, 50);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Rectangle bounds = new(0, 0, 120, 50);

        using Bitmap image = new(32, 32);
        Rectangle imageBounds = new(10, 10, 32, 32);

        Exception? exception = Record.Exception(() =>
            ButtonRenderer.DrawButton(graphics, bounds, image, imageBounds, focused, state));
        exception.Should().BeNull();
    }

    [WinFormsTheory]
    [InlineData(PushButtonState.Normal, "Icon", true)]
    [InlineData(PushButtonState.Normal, "Icon", false)]
    [InlineData(PushButtonState.Normal, null, true)]
    [InlineData(PushButtonState.Normal, null, false)]
    [InlineData(PushButtonState.Hot, "Icon", true)]
    [InlineData(PushButtonState.Hot, "Icon", false)]
    [InlineData(PushButtonState.Hot, null, true)]
    [InlineData(PushButtonState.Hot, null, false)]
    [InlineData(PushButtonState.Pressed, "Icon", true)]
    [InlineData(PushButtonState.Pressed, "Icon", false)]
    [InlineData(PushButtonState.Pressed, null, true)]
    [InlineData(PushButtonState.Pressed, null, false)]
    [InlineData(PushButtonState.Disabled, "Icon", true)]
    [InlineData(PushButtonState.Disabled, "Icon", false)]
    [InlineData(PushButtonState.Disabled, null, true)]
    [InlineData(PushButtonState.Disabled, null, false)]
    [InlineData(PushButtonState.Default, "Icon", true)]
    [InlineData(PushButtonState.Default, "Icon", false)]
    [InlineData(PushButtonState.Default, null, true)]
    [InlineData(PushButtonState.Default, null, false)]
    public void DrawButton_TextFontImageImageBoundsFocused_DoesNotThrow(
        PushButtonState state, string? buttonText, bool focused)
    {
        using Bitmap bitmap = new(140, 60);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Rectangle bounds = new(0, 0, 140, 60);
        using Font font = new("Tahoma", 11);
        using Bitmap image = new(24, 24);
        Rectangle imageBounds = new(20, 18, 24, 24);

        Exception? exception = Record.Exception(() =>
            ButtonRenderer.DrawButton(graphics, bounds, buttonText, font, image, imageBounds, focused, state));
        exception.Should().BeNull();
    }

    [WinFormsTheory]
    [InlineData(PushButtonState.Normal, "Combo", TextFormatFlags.Default, true)]
    [InlineData(PushButtonState.Normal, "Combo", TextFormatFlags.Default, false)]
    [InlineData(PushButtonState.Normal, null, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, true)]
    [InlineData(PushButtonState.Normal, "Button", TextFormatFlags.SingleLine, false)]
    [InlineData(PushButtonState.Hot, "Combo", TextFormatFlags.Default, true)]
    [InlineData(PushButtonState.Hot, "Combo", TextFormatFlags.Default, false)]
    [InlineData(PushButtonState.Hot, null, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, true)]
    [InlineData(PushButtonState.Hot, "Button", TextFormatFlags.SingleLine, false)]
    [InlineData(PushButtonState.Pressed, "Combo", TextFormatFlags.Default, true)]
    [InlineData(PushButtonState.Pressed, "Combo", TextFormatFlags.Default, false)]
    [InlineData(PushButtonState.Pressed, null, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, true)]
    [InlineData(PushButtonState.Pressed, "Button", TextFormatFlags.SingleLine, false)]
    [InlineData(PushButtonState.Disabled, "Combo", TextFormatFlags.Default, true)]
    [InlineData(PushButtonState.Disabled, "Combo", TextFormatFlags.Default, false)]
    [InlineData(PushButtonState.Disabled, null, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, true)]
    [InlineData(PushButtonState.Disabled, "Button", TextFormatFlags.SingleLine, false)]
    [InlineData(PushButtonState.Default, "Combo", TextFormatFlags.Default, true)]
    [InlineData(PushButtonState.Default, "Combo", TextFormatFlags.Default, false)]
    [InlineData(PushButtonState.Default, null, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, true)]
    [InlineData(PushButtonState.Default, "Button", TextFormatFlags.SingleLine, false)]
    public void DrawButton_TextFontFlagsImageImageBoundsFocused_DoesNotThrow(
        PushButtonState state,
        string? buttonText,
        TextFormatFlags flags,
        bool focused)
    {
        using Bitmap bitmap = new(160, 70);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Rectangle bounds = new(0, 0, 160, 70);
        using Font font = new("Verdana", 13);
        using Bitmap image = new(32, 32);
        Rectangle imageBounds = new(30, 20, 32, 32);

        Exception? exception = Record.Exception(() =>
            ButtonRenderer.DrawButton(graphics, bounds, buttonText, font, flags, image, imageBounds, focused, state));
        exception.Should().BeNull();
    }

    [WinFormsTheory]
    [InlineData(PushButtonState.Normal, "Advanced", TextFormatFlags.Default, true)]
    [InlineData(PushButtonState.Normal, "Advanced", TextFormatFlags.Default, false)]
    [InlineData(PushButtonState.Normal, null, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, true)]
    [InlineData(PushButtonState.Normal, "Button", TextFormatFlags.SingleLine, false)]
    [InlineData(PushButtonState.Hot, "Advanced", TextFormatFlags.Default, true)]
    [InlineData(PushButtonState.Hot, "Advanced", TextFormatFlags.Default, false)]
    [InlineData(PushButtonState.Hot, null, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, true)]
    [InlineData(PushButtonState.Hot, "Button", TextFormatFlags.SingleLine, false)]
    [InlineData(PushButtonState.Pressed, "Advanced", TextFormatFlags.Default, true)]
    [InlineData(PushButtonState.Pressed, "Advanced", TextFormatFlags.Default, false)]
    [InlineData(PushButtonState.Pressed, null, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, true)]
    [InlineData(PushButtonState.Pressed, "Button", TextFormatFlags.SingleLine, false)]
    [InlineData(PushButtonState.Disabled, "Advanced", TextFormatFlags.Default, true)]
    [InlineData(PushButtonState.Disabled, "Advanced", TextFormatFlags.Default, false)]
    [InlineData(PushButtonState.Disabled, null, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, true)]
    [InlineData(PushButtonState.Disabled, "Button", TextFormatFlags.SingleLine, false)]
    [InlineData(PushButtonState.Default, "Advanced", TextFormatFlags.Default, true)]
    [InlineData(PushButtonState.Default, "Advanced", TextFormatFlags.Default, false)]
    [InlineData(PushButtonState.Default, null, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter, true)]
    [InlineData(PushButtonState.Default, "Button", TextFormatFlags.SingleLine, false)]
    public void DrawButton_IDeviceContext_TextFontFlagsImageImageBoundsFocused_DoesNotThrow(
        PushButtonState state,
        string? buttonText,
        TextFormatFlags flags,
        bool focused)
    {
        // Scenario: the full overload draws with forced visual styles and with the application setting;
        // forcing unavailable visual styles fails explicitly, and the process-wide renderer setting is restored
        // even if drawing fails.
        using Bitmap bitmap = new(180, 80);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Rectangle bounds = new(0, 0, 180, 80);
        using Font font = new("Calibri", 14);
        using Bitmap image = new(40, 40);
        Rectangle imageBounds = new(40, 30, 40, 40);

        bool original = ButtonRenderer.RenderMatchingApplicationState;
        try
        {
            ButtonRenderer.RenderMatchingApplicationState = false;
            Exception? exception = Record.Exception(() =>
                ButtonRenderer.DrawButton(graphics, bounds, buttonText, font, flags, image, imageBounds, focused, state));
            if (VisualStyleRenderer.IsSupported)
            {
                exception.Should().BeNull();
            }
            else
            {
                exception.Should().BeOfType<InvalidOperationException>();
            }

            ButtonRenderer.RenderMatchingApplicationState = true;
            Exception? exception2 = Record.Exception(() =>
                ButtonRenderer.DrawButton(graphics, bounds, buttonText, font, flags, image, imageBounds, focused, state));
            exception2.Should().BeNull();
        }
        finally
        {
            ButtonRenderer.RenderMatchingApplicationState = original;
        }
    }

    [WinFormsTheory]
    [MemberData(nameof(ButtonStates))]
    public void IsBackgroundPartiallyTransparent_MatchesVisualStyleOrClassic(PushButtonState state)
    {
        // Scenario: with the application setting, transparency comes from the push button theme part when
        // visual styles are in use and is always false for classic rendering.
        bool expected = Application.RenderWithVisualStyles
            && new VisualStyleRenderer(VisualStyleElement.Button.PushButton.Normal.ClassName, VisualStyleElement.Button.PushButton.Normal.Part, (int)state)
                .IsBackgroundPartiallyTransparent();

        ButtonRenderer.IsBackgroundPartiallyTransparent(state).Should().Be(expected);
    }

    public static TheoryData<PushButtonState, bool> ButtonStatesWithRenderMatching()
    {
        TheoryData<PushButtonState, bool> data = [];
        foreach (PushButtonState state in Enum.GetValues<PushButtonState>())
        {
            data.Add(state, true);
            data.Add(state, false);
        }

        return data;
    }

    [WinFormsTheory]
    [MemberData(nameof(ButtonStatesWithRenderMatching))]
    public void DrawButton_State_PaintsOnlyWithinBounds(PushButtonState state, bool renderMatchingApplicationState)
    {
        // Scenario: the background is drawn inside the requested bounds and nowhere else, whether the
        // renderer follows the application setting or is forced to use visual styles.
        Rectangle bounds = new(10, 5, 40, 20);
        bool original = ButtonRenderer.RenderMatchingApplicationState;
        try
        {
            ButtonRenderer.RenderMatchingApplicationState = renderMatchingApplicationState;
            if (!renderMatchingApplicationState && !VisualStyleRenderer.IsSupported)
            {
                // Forcing visual styles where they are unavailable fails explicitly.
                Action action = () => ButtonRenderingTestHelper.Render(60, 30, g => ButtonRenderer.DrawButton(g, bounds, state)).Dispose();
                action.Should().Throw<InvalidOperationException>();
                return;
            }

            using Bitmap bitmap = ButtonRenderingTestHelper.Render(60, 30, g => ButtonRenderer.DrawButton(g, bounds, state));
            ButtonRenderingTestHelper.AssertPaintedOnlyWithin(bitmap, bounds);
        }
        finally
        {
            ButtonRenderer.RenderMatchingApplicationState = original;
        }
    }

    [WinFormsTheory]
    [InlineData(PushButtonState.Pressed)]
    [InlineData(PushButtonState.Disabled)]
    public void DrawButton_State_DiffersFromNormal(PushButtonState state)
    {
        // Scenario: pressed and disabled buttons match the push button theme part for their state, or the
        // classic frame for the matching ControlPaint button state. They differ from a normal button except
        // for a classic disabled frame, which only looks disabled through its label.
        Rectangle bounds = new(0, 0, 60, 24);
        using Bitmap normal = ButtonRenderingTestHelper.Render(60, 24, g => ButtonRenderer.DrawButton(g, bounds, PushButtonState.Normal));
        using Bitmap other = ButtonRenderingTestHelper.Render(60, 24, g => ButtonRenderer.DrawButton(g, bounds, state));
        using Bitmap reference = ButtonRenderingTestHelper.Render(60, 24, g =>
        {
            if (Application.RenderWithVisualStyles)
            {
                new VisualStyleRenderer(VisualStyleElement.Button.PushButton.Normal.ClassName, VisualStyleElement.Button.PushButton.Normal.Part, (int)state)
                    .DrawBackground(g, bounds);
            }
            else
            {
                ControlPaint.DrawButton(g, bounds, ButtonRenderer.ConvertToButtonState(state));
            }
        });

        ButtonRenderingTestHelper.GetDifferentPixels(reference, other).Should().BeEmpty();
        if (Application.RenderWithVisualStyles || state != PushButtonState.Disabled)
        {
            ButtonRenderingTestHelper.GetDifferentPixels(normal, other).Should().NotBeEmpty();
        }
    }

    public enum ButtonOverload
    {
        Focus,
        Text,
        TextFlags,
        Image,
        TextImage,
        TextFlagsImage
    }

    [WinFormsTheory]
    [EnumData<ButtonOverload>]
    public void DrawButton_Focused_DrawsFocusRectangleOnContentBounds(ButtonOverload overload)
    {
        // Scenario: each focus-aware overload adds a focus rectangle exactly on the perimeter of the
        // button content bounds and changes nothing else.
        Rectangle bounds = new(4, 4, 80, 30);
        Rectangle imageBounds = new(30, 14, 10, 10);
        using Bitmap image = ButtonRenderingTestHelper.CreateSolidImage(10, 10, Color.Blue);
        Font? font = null;

        void Draw(Graphics g, bool focused)
        {
            switch (overload)
            {
                case ButtonOverload.Focus:
                    ButtonRenderer.DrawButton(g, bounds, focused, PushButtonState.Normal);
                    break;
                case ButtonOverload.Text:
                    ButtonRenderer.DrawButton(g, bounds, null, font, focused, PushButtonState.Normal);
                    break;
                case ButtonOverload.TextFlags:
                    ButtonRenderer.DrawButton(g, bounds, null, font, TextFormatFlags.Default, focused, PushButtonState.Normal);
                    break;
                case ButtonOverload.Image:
                    ButtonRenderer.DrawButton(g, bounds, image, imageBounds, focused, PushButtonState.Normal);
                    break;
                case ButtonOverload.TextImage:
                    ButtonRenderer.DrawButton(g, bounds, null, font, image, imageBounds, focused, PushButtonState.Normal);
                    break;
                case ButtonOverload.TextFlagsImage:
                    ButtonRenderer.DrawButton(g, bounds, null, font, TextFormatFlags.Default, image, imageBounds, focused, PushButtonState.Normal);
                    break;
            }
        }

        using Bitmap unfocused = ButtonRenderingTestHelper.Render(90, 40, g => Draw(g, focused: false));
        using Bitmap focusedBitmap = ButtonRenderingTestHelper.Render(90, 40, g => Draw(g, focused: true));

        Rectangle contentBounds;
        if (Application.RenderWithVisualStyles)
        {
            using Graphics graphics = Graphics.FromImage(unfocused);
            contentBounds = new VisualStyleRenderer(VisualStyleElement.Button.PushButton.Normal)
                .GetBackgroundContentRectangle(graphics, bounds);
        }
        else
        {
            contentBounds = Rectangle.Inflate(bounds, -3, -3);
        }

        List<Point> different = ButtonRenderingTestHelper.GetDifferentPixels(unfocused, focusedBitmap);
        ButtonRenderingTestHelper.AssertFocusRectangle(different, contentBounds);
    }

    [WinFormsTheory]
    [InlineData(ButtonOverload.Image)]
    [InlineData(ButtonOverload.TextImage)]
    [InlineData(ButtonOverload.TextFlagsImage)]
    public void DrawButton_Image_DrawsImageOverBackgroundAtImageBounds(ButtonOverload overload)
    {
        // Scenario: the supplied image is scaled into the requested image bounds on top of a background drawn
        // exactly as the background-only overload draws it, and nothing outside those bounds differs from drawing
        // a fully transparent image.
        Rectangle bounds = new(0, 0, 60, 30);
        Rectangle imageBounds = new(20, 8, 12, 12);
        using Bitmap image = ButtonRenderingTestHelper.CreateQuadrantImage(24);
        using Bitmap transparentImage = ButtonRenderingTestHelper.CreateSolidImage(24, 24, Color.Transparent);

        void Draw(Graphics g, Image source)
        {
            switch (overload)
            {
                case ButtonOverload.Image:
                    ButtonRenderer.DrawButton(g, bounds, source, imageBounds, false, PushButtonState.Normal);
                    break;
                case ButtonOverload.TextImage:
                    ButtonRenderer.DrawButton(g, bounds, null, null, source, imageBounds, false, PushButtonState.Normal);
                    break;
                case ButtonOverload.TextFlagsImage:
                    ButtonRenderer.DrawButton(g, bounds, null, null, TextFormatFlags.Default, source, imageBounds, false, PushButtonState.Normal);
                    break;
            }
        }

        using Bitmap bitmap = ButtonRenderingTestHelper.Render(60, 30, g => Draw(g, image));
        using Bitmap baseline = ButtonRenderingTestHelper.Render(60, 30, g => Draw(g, transparentImage));
        using Bitmap backgroundOnly = ButtonRenderingTestHelper.Render(60, 30, g => ButtonRenderer.DrawButton(g, bounds, PushButtonState.Normal));

        ButtonRenderingTestHelper.AssertImageDrawn(bitmap, baseline, backgroundOnly, imageBounds);
    }

    [WinFormsFact]
    public void DrawButton_DoesNotDisposeOrAlterSuppliedResources()
    {
        // Scenario: the renderer borrows the caller's Graphics, Font and Image; they remain usable and the
        // Graphics transform, clip and device context are left as they were. Text drawn into a clipped,
        // translated Graphics must request that the clip and transform be preserved.
        const TextFormatFlags preserve = TextFormatFlags.PreserveGraphicsClipping | TextFormatFlags.PreserveGraphicsTranslateTransform;
        ButtonRenderingTestHelper.AssertResourcesNotOwned((g, font, image) =>
        {
            ButtonRenderer.DrawButton(g, new Rectangle(0, 0, 80, 30), "Text", font, preserve, image, new Rectangle(4, 4, 8, 8), true, PushButtonState.Pressed);
            ButtonRenderer.DrawButton(g, new Rectangle(0, 0, 80, 30), "Text", font, preserve, true, PushButtonState.Hot);
            ButtonRenderer.DrawButton(g, new Rectangle(0, 0, 80, 30), image, new Rectangle(4, 4, 8, 8), true, PushButtonState.Normal);
            ButtonRenderer.DrawButton(g, new Rectangle(0, 0, 80, 30), true, PushButtonState.Default);
        });
    }

    [Theory]
    [InlineData(PushButtonState.Normal, ButtonState.Normal)]
    [InlineData(PushButtonState.Hot, ButtonState.Normal)]
    [InlineData(PushButtonState.Pressed, ButtonState.Pushed)]
    [InlineData(PushButtonState.Disabled, ButtonState.Inactive)]
    [InlineData(PushButtonState.Default, ButtonState.Normal)]
    public void ConvertToButtonState_ReturnsExpected(PushButtonState state, ButtonState expected)
    {
        // Scenario: classic rendering maps each push button state to the matching ControlPaint button state.
        ButtonRenderer.ConvertToButtonState(state).Should().Be(expected);
    }
}
