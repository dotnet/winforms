// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms.Metafiles;
using System.Windows.Forms.VisualStyles;

namespace System.Windows.Forms.Tests;

public class RadioButtonRendererTests : AbstractButtonBaseTests
{
    [WinFormsTheory]
    [InlineData(RadioButtonState.CheckedNormal)]
    [InlineData(RadioButtonState.CheckedPressed)]
    public void RadioButtonRenderer_DrawRadioButton(RadioButtonState rBState)
    {
        using Form form = new Form();
        using RadioButton control = (RadioButton)CreateButton();
        form.Controls.Add(control);

        form.Handle.Should().NotBe(IntPtr.Zero);

        using EmfScope emf = new();
        DeviceContextState state = new(emf);
        using Graphics graphics = Graphics.FromHdc((IntPtr)emf.HDC);

        Point point = new(control.Location.X, control.Location.Y);
        Rectangle bounds = control.Bounds;

        RadioButtonRenderer.DrawRadioButton(graphics, point, rBState);

        if (Application.RenderWithVisualStyles)
        {
            emf.Validate(
                state,
                Application.RenderWithVisualStyles
                    ? Validate.SkipType(ENHANCED_METAFILE_RECORD_TYPE.EMR_ALPHABLEND)
                    : Validate.Repeat(Validate.SkipType(ENHANCED_METAFILE_RECORD_TYPE.EMR_STRETCHDIBITS), 1)
            );
        }
    }

    [WinFormsTheory]
    [InlineData(RadioButtonState.CheckedNormal)]
    [InlineData(RadioButtonState.CheckedPressed)]
    public void RadioButtonRenderer_DrawRadioButton_OverloadWithSizeAndText(RadioButtonState rBState)
    {
        using Form form = new Form();
        using RadioButton control = (RadioButton)CreateButton();
        form.Controls.Add(control);

        form.Handle.Should().NotBe(IntPtr.Zero);

        using EmfScope emf = new();
        DeviceContextState state = new(emf);
        using Graphics graphics = Graphics.FromHdc((IntPtr)emf.HDC);

        Point point = new(control.Location.X, control.Location.Y);
        Rectangle bounds = control.Bounds;
        control.Text = "Text";

        RadioButtonRenderer.DrawRadioButton(graphics, point, bounds, control.Text, SystemFonts.DefaultFont, false, rBState);

        emf.Validate(
            state,
            Application.RenderWithVisualStyles
                ? Validate.SkipType(ENHANCED_METAFILE_RECORD_TYPE.EMR_ALPHABLEND)
                : Validate.Repeat(Validate.SkipType(ENHANCED_METAFILE_RECORD_TYPE.EMR_STRETCHDIBITS), 1),
            Validate.TextOut(
                control.Text,
                bounds: new Rectangle(41, 5, 20, 12),
                State.FontFace(SystemFonts.DefaultFont.Name)
            )
        );
    }

    [WinFormsTheory]
    [InlineData(TextFormatFlags.Default, RadioButtonState.CheckedNormal)]
    [InlineData(TextFormatFlags.Default, RadioButtonState.CheckedPressed)]
    [InlineData(TextFormatFlags.PreserveGraphicsTranslateTransform, RadioButtonState.CheckedPressed)]
    [InlineData(TextFormatFlags.TextBoxControl, RadioButtonState.UncheckedNormal)]
    public void RadioButtonRenderer_DrawRadioButton_OverloadWithTextFormat(TextFormatFlags textFormat,
        RadioButtonState rBState)
    {
        using Form form = new Form();
        using RadioButton control = (RadioButton)CreateButton();
        form.Controls.Add(control);

        form.Handle.Should().NotBe(IntPtr.Zero);

        using EmfScope emf = new();
        DeviceContextState state = new(emf);
        using Graphics graphics = Graphics.FromHdc((IntPtr)emf.HDC);

        Point point = new(control.Location.X, control.Location.Y);
        Rectangle bounds = control.Bounds;
        control.Text = "Text";

        RadioButtonRenderer.DrawRadioButton(graphics, point, bounds, control.Text, SystemFonts.DefaultFont, textFormat, false, rBState);
    }

    [ActiveIssue("https://github.com/dotnet/winforms/issues/12935")]
    [WinFormsTheory]
    [BoolData]
    public void RadioButtonRenderer_DrawRadioButton_OverloadWithHandle(bool focus)
    {
        // Skip verification of focus = true in X86
        // due to the active issue https://github.com/dotnet/winforms/issues/12935
        if (RuntimeInformation.ProcessArchitecture == Architecture.X86 && focus)
        {
            return;
        }

        using Form form = new Form();
        using RadioButton control = (RadioButton)CreateButton();
        form.Controls.Add(control);
        form.Handle.Should().NotBe(IntPtr.Zero);

        using EmfScope emf = new();
        DeviceContextState state = new(emf);
        using Graphics graphics = Graphics.FromHdc((IntPtr)emf.HDC);
        Point point = new(control.Location.X, control.Location.Y);
        Rectangle bounds = control.Bounds;
        control.Text = "Text";

        RadioButtonRenderer.DrawRadioButton(
            graphics,
            point,
            bounds,
            control.Text,
            SystemFonts.DefaultFont,
            TextFormatFlags.Default,
            focus,
            RadioButtonState.CheckedNormal,
            HWND.Null
);

        emf.Validate(
            state,
            Application.RenderWithVisualStyles
                ? Validate.SkipType(ENHANCED_METAFILE_RECORD_TYPE.EMR_ALPHABLEND)
                : Validate.Repeat(Validate.SkipType(ENHANCED_METAFILE_RECORD_TYPE.EMR_STRETCHDIBITS), 1),
            Validate.TextOut(
                control.Text,
                bounds: new Rectangle(3, 0, 20, 12),
                State.FontFace(SystemFonts.DefaultFont.Name)
            ),
            (focus
                ? Validate.PolyPolygon16(new(new(bounds.X, bounds.Y), new Size(-1, -1)))
                : null)!,
            (focus
                ? Validate.Repeat(Validate.SkipType(ENHANCED_METAFILE_RECORD_TYPE.EMR_STRETCHDIBITS), 2)
                : null)!
            );
    }

    [WinFormsTheory]
    [InlineData(RadioButtonState.CheckedNormal)]
    [InlineData(RadioButtonState.CheckedPressed)]
    [InlineData(RadioButtonState.CheckedDisabled)]
    [InlineData(RadioButtonState.UncheckedNormal)]
    [InlineData(RadioButtonState.UncheckedPressed)]
    [InlineData(RadioButtonState.UncheckedDisabled)]
    public void IsBackgroundPartiallyTransparent_ReturnsExpected(RadioButtonState state)
    {
        bool original = RadioButtonRenderer.RenderMatchingApplicationState;

        try
        {
            RadioButtonRenderer.RenderMatchingApplicationState = false;
            bool resultWithVisualStyles = RadioButtonRenderer.IsBackgroundPartiallyTransparent(state);

            RadioButtonRenderer.RenderMatchingApplicationState = true;
            bool resultWithoutVisualStyles = RadioButtonRenderer.IsBackgroundPartiallyTransparent(state);

            if (Application.RenderWithVisualStyles)
            {
                resultWithVisualStyles.Should().BeTrue();
            }
            else
            {
                resultWithVisualStyles.Should().BeFalse();
            }

            if (!Application.RenderWithVisualStyles)
            {
                resultWithoutVisualStyles.Should().BeFalse();
            }
        }
        finally
        {
            RadioButtonRenderer.RenderMatchingApplicationState = original;
        }
    }

    [WinFormsTheory]
    [BoolData]
    public void DrawParentBackground_DoesNotThrow_Or_CallsRenderer(bool renderMatchingApplicationState)
    {
        using Form parent = new();
        using Panel child = new();
        parent.Controls.Add(child);
        parent.Show();
        using Bitmap bmp = new(10, 10);
        using Graphics g = Graphics.FromImage(bmp);
        bool original = RadioButtonRenderer.RenderMatchingApplicationState;
        try
        {
            RadioButtonRenderer.RenderMatchingApplicationState = renderMatchingApplicationState;
            RadioButtonRenderer.DrawParentBackground(g, new Rectangle(0, 0, 10, 10), child);
        }
        finally
        {
            RadioButtonRenderer.RenderMatchingApplicationState = original;
        }
    }

    [WinFormsFact]
    public void DrawRadioButton_WithImage_Overload_CallsMainOverload()
    {
        using Bitmap bmp = new(20, 20);
        using Graphics g = Graphics.FromImage(bmp);
        using Image image = new Bitmap(10, 10);

        Point glyphLocation = new(2, 2);
        Rectangle textBounds = new(5, 5, 30, 15);
        Rectangle imageBounds = new(7, 7, 10, 10);
        string radioButtonText = "Radio";
        Font font = SystemFonts.DefaultFont;
        bool focused = false;
        RadioButtonState state = RadioButtonState.CheckedNormal;

        RadioButtonRenderer.DrawRadioButton(
            g,
            glyphLocation,
            textBounds,
            radioButtonText,
            font,
            image,
            imageBounds,
            focused,
            state
        );
    }

    [WinFormsFact]
    public void DrawRadioButton_WithImage_Overload_AllowsNullTextAndFont()
    {
        using Bitmap bmp = new(20, 20);
        using Graphics g = Graphics.FromImage(bmp);
        using Image image = new Bitmap(10, 10);

        Point glyphLocation = new(0, 0);
        Rectangle textBounds = new(0, 0, 10, 10);
        Rectangle imageBounds = new(0, 0, 10, 10);
        bool focused = false;
        RadioButtonState state = RadioButtonState.UncheckedNormal;

        RadioButtonRenderer.DrawRadioButton(
            g,
            glyphLocation,
            textBounds,
            null,
            null,
            image,
            imageBounds,
            focused,
            state
        );
    }

    [WinFormsTheory]
    [InlineData(RadioButtonState.CheckedNormal)]
    [InlineData(RadioButtonState.CheckedPressed)]
    [InlineData(RadioButtonState.UncheckedNormal)]
    [InlineData(RadioButtonState.UncheckedPressed)]
    [InlineData(RadioButtonState.CheckedHot)]
    [InlineData(RadioButtonState.UncheckedHot)]
    public void GetGlyphSize_ReturnsExpectedSize(RadioButtonState state)
    {
        // Scenario: with the application setting and no window handle, the glyph size is exactly the radio
        // button theme part size when visual styles are used and the fixed classic size otherwise.
        using Bitmap bmp = new(20, 20);
        using Graphics g = Graphics.FromImage(bmp);

        Size size = RadioButtonRenderer.GetGlyphSize(g, state);

        Size? expected = ButtonRenderingTestHelper.GetExpectedGlyphSize(g, GetEnabledElement(state), renderMatchingApplicationState: true);
        expected.Should().NotBeNull();
        size.Should().Be(expected!.Value);
        size.Width.Should().BeGreaterThan(0);
        size.Height.Should().BeGreaterThan(0);
    }

    [WinFormsTheory]
    [InlineData(RadioButtonState.CheckedNormal)]
    [InlineData(RadioButtonState.CheckedHot)]
    [InlineData(RadioButtonState.CheckedPressed)]
    [InlineData(RadioButtonState.UncheckedNormal)]
    [InlineData(RadioButtonState.UncheckedHot)]
    [InlineData(RadioButtonState.UncheckedPressed)]
    public void GetGlyphSize_ForcedVisualStyles_MatchesVisualStylePartSize(RadioButtonState state)
    {
        // Scenario: when the renderer ignores the application setting it always measures the theme part, and
        // fails explicitly if visual styles are unavailable.
        using Bitmap bmp = new(20, 20);
        using Graphics g = Graphics.FromImage(bmp);

        bool original = RadioButtonRenderer.RenderMatchingApplicationState;
        try
        {
            RadioButtonRenderer.RenderMatchingApplicationState = false;
            Size? expected = ButtonRenderingTestHelper.GetExpectedGlyphSize(g, GetEnabledElement(state), renderMatchingApplicationState: false);
            if (expected is null)
            {
                Action action = () => RadioButtonRenderer.GetGlyphSize(g, state);
                action.Should().Throw<InvalidOperationException>();
                return;
            }

            RadioButtonRenderer.GetGlyphSize(g, state).Should().Be(expected.Value);
        }
        finally
        {
            RadioButtonRenderer.RenderMatchingApplicationState = original;
        }
    }

    // Disabled states are excluded because high contrast can substitute a different theme part for them.
    private static VisualStyleElement GetEnabledElement(RadioButtonState state) => state switch
    {
        RadioButtonState.UncheckedNormal => VisualStyleElement.Button.RadioButton.UncheckedNormal,
        RadioButtonState.UncheckedHot => VisualStyleElement.Button.RadioButton.UncheckedHot,
        RadioButtonState.UncheckedPressed => VisualStyleElement.Button.RadioButton.UncheckedPressed,
        RadioButtonState.CheckedNormal => VisualStyleElement.Button.RadioButton.CheckedNormal,
        RadioButtonState.CheckedHot => VisualStyleElement.Button.RadioButton.CheckedHot,
        RadioButtonState.CheckedPressed => VisualStyleElement.Button.RadioButton.CheckedPressed,
        _ => throw new ArgumentOutOfRangeException(nameof(state))
    };

    [WinFormsTheory]
    [EnumData<RadioButtonState>]
    public void DrawRadioButton_GlyphOnly_PaintsOnlyWithinGlyphBounds(RadioButtonState state)
    {
        // Scenario: the glyph-only overload paints inside the rectangle defined by the glyph location and the
        // reported glyph size, and nowhere else.
        Point glyphLocation = new(5, 4);
        using Bitmap bitmap = ButtonRenderingTestHelper.Render(48, 48, g => RadioButtonRenderer.DrawRadioButton(g, glyphLocation, state));
        using Graphics graphics = Graphics.FromImage(bitmap);
        Rectangle glyphBounds = new(glyphLocation, RadioButtonRenderer.GetGlyphSize(graphics, state));

        ButtonRenderingTestHelper.AssertPaintedOnlyWithin(bitmap, glyphBounds);
    }

    [WinFormsFact]
    public void DrawRadioButton_CheckedAndUnchecked_AreVisuallyDistinct()
    {
        // Scenario: a checked radio button glyph is visually distinct from an unchecked one.
        Point glyphLocation = new(2, 2);
        using Bitmap checkedBitmap = ButtonRenderingTestHelper.Render(40, 40, g => RadioButtonRenderer.DrawRadioButton(g, glyphLocation, RadioButtonState.CheckedNormal));
        using Bitmap uncheckedBitmap = ButtonRenderingTestHelper.Render(40, 40, g => RadioButtonRenderer.DrawRadioButton(g, glyphLocation, RadioButtonState.UncheckedNormal));

        ButtonRenderingTestHelper.GetDifferentPixels(checkedBitmap, uncheckedBitmap).Should().NotBeEmpty();
    }

    public enum RadioButtonOverload
    {
        Text,
        TextFlags,
        TextImage,
        TextFlagsImage
    }

    private static void DrawRadioButton(
        RadioButtonOverload overload,
        Graphics g,
        Point glyphLocation,
        Rectangle textBounds,
        Image image,
        Rectangle imageBounds,
        bool focused,
        RadioButtonState state)
    {
        Font? font = null;
        switch (overload)
        {
            case RadioButtonOverload.Text:
                RadioButtonRenderer.DrawRadioButton(g, glyphLocation, textBounds, null, font, focused, state);
                break;
            case RadioButtonOverload.TextFlags:
                RadioButtonRenderer.DrawRadioButton(g, glyphLocation, textBounds, null, font, TextFormatFlags.Default, focused, state);
                break;
            case RadioButtonOverload.TextImage:
                RadioButtonRenderer.DrawRadioButton(g, glyphLocation, textBounds, null, font, image, imageBounds, focused, state);
                break;
            case RadioButtonOverload.TextFlagsImage:
                RadioButtonRenderer.DrawRadioButton(g, glyphLocation, textBounds, null, font, TextFormatFlags.Default, image, imageBounds, focused, state);
                break;
        }
    }

    [WinFormsTheory]
    [EnumData<RadioButtonOverload>]
    public void DrawRadioButton_Focused_DrawsFocusRectangleOnTextBounds(RadioButtonOverload overload)
    {
        // Scenario: each focus-aware overload draws the glyph at its location and, when focused, adds a focus
        // rectangle exactly on the perimeter of the text bounds and nothing else.
        Point glyphLocation = new(2, 2);
        Rectangle textBounds = new(40, 4, 40, 20);
        Rectangle imageBounds = new(90, 6, 10, 10);
        using Bitmap image = ButtonRenderingTestHelper.CreateSolidImage(10, 10, Color.Blue);

        using Bitmap unfocused = ButtonRenderingTestHelper.Render(110, 40, g =>
            DrawRadioButton(overload, g, glyphLocation, textBounds, image, imageBounds, false, RadioButtonState.CheckedNormal));
        using Bitmap focused = ButtonRenderingTestHelper.Render(110, 40, g =>
            DrawRadioButton(overload, g, glyphLocation, textBounds, image, imageBounds, true, RadioButtonState.CheckedNormal));

        using Graphics graphics = Graphics.FromImage(unfocused);
        Rectangle glyphBounds = new(glyphLocation, RadioButtonRenderer.GetGlyphSize(graphics, RadioButtonState.CheckedNormal));
        ButtonRenderingTestHelper.GetChangedPixels(unfocused).Should().Contain(point => glyphBounds.Contains(point));

        List<Point> different = ButtonRenderingTestHelper.GetDifferentPixels(unfocused, focused);
        ButtonRenderingTestHelper.AssertFocusRectangle(different, textBounds);
    }

    [WinFormsTheory]
    [InlineData(RadioButtonOverload.TextImage)]
    [InlineData(RadioButtonOverload.TextFlagsImage)]
    public void DrawRadioButton_Image_DrawsImageAtImageBounds(RadioButtonOverload overload)
    {
        // Scenario: the image overloads draw the glyph exactly as the glyph-only overload does and scale the
        // supplied image into the image bounds, and nothing outside those bounds differs from drawing a fully
        // transparent image.
        Point glyphLocation = new(2, 2);
        Rectangle textBounds = new(40, 2, 20, 16);
        Rectangle imageBounds = new(70, 4, 12, 12);
        using Bitmap image = ButtonRenderingTestHelper.CreateQuadrantImage(24);
        using Bitmap transparentImage = ButtonRenderingTestHelper.CreateSolidImage(24, 24, Color.Transparent);

        using Bitmap bitmap = ButtonRenderingTestHelper.Render(90, 40, g =>
            DrawRadioButton(overload, g, glyphLocation, textBounds, image, imageBounds, false, RadioButtonState.UncheckedNormal));
        using Bitmap baseline = ButtonRenderingTestHelper.Render(90, 40, g =>
            DrawRadioButton(overload, g, glyphLocation, textBounds, transparentImage, imageBounds, false, RadioButtonState.UncheckedNormal));
        using Bitmap glyphOnly = ButtonRenderingTestHelper.Render(90, 40, g =>
            RadioButtonRenderer.DrawRadioButton(g, glyphLocation, RadioButtonState.UncheckedNormal));

        ButtonRenderingTestHelper.AssertImageDrawn(bitmap, baseline, glyphOnly, imageBounds);
    }

    [WinFormsFact]
    public void DrawRadioButton_DoesNotDisposeOrAlterSuppliedResources()
    {
        // Scenario: the renderer borrows the caller's Graphics, Font and Image; they remain usable and the
        // Graphics transform, clip and device context are left as they were. Text drawn into a clipped,
        // translated Graphics must request that the clip and transform be preserved.
        const TextFormatFlags preserve = TextFormatFlags.PreserveGraphicsClipping | TextFormatFlags.PreserveGraphicsTranslateTransform;
        ButtonRenderingTestHelper.AssertResourcesNotOwned((g, font, image) =>
        {
            RadioButtonRenderer.DrawRadioButton(g, new Point(1, 1), RadioButtonState.CheckedNormal);
            RadioButtonRenderer.DrawRadioButton(g, new Point(1, 1), new Rectangle(20, 0, 60, 20), "Text", font, preserve, true, RadioButtonState.CheckedHot);
            RadioButtonRenderer.DrawRadioButton(g, new Point(1, 1), new Rectangle(20, 0, 60, 20), "Text", font, preserve, image, new Rectangle(4, 24, 8, 8), true, RadioButtonState.UncheckedPressed);
            RadioButtonRenderer.GetGlyphSize(g, RadioButtonState.CheckedDisabled);
        });
    }

    [WinFormsFact]
    public void DrawRadioButton_Internal_WithImageAndText_DoesNotThrow()
    {
        using Bitmap bmp = new(30, 30);
        using Graphics g = Graphics.FromImage(bmp);
        using Image image = new Bitmap(10, 10);

        Point glyphLocation = new(1, 1);
        Rectangle textBounds = new(12, 1, 15, 15);
        Rectangle imageBounds = new(2, 2, 10, 10);
        string radioButtonText = "Test";
        Font font = SystemFonts.DefaultFont;
        TextFormatFlags flags = TextFormatFlags.Default;
        bool focused = true;
        RadioButtonState state = RadioButtonState.CheckedNormal;
        HWND hwnd = HWND.Null;

        typeof(RadioButtonRenderer)
            .TestAccessor
            .Dynamic
            .DrawRadioButton(
                g,
                glyphLocation,
                textBounds,
                radioButtonText,
                font,
                flags,
                image,
                imageBounds,
                focused,
                state,
                hwnd
            );
    }

    [Theory]
    [InlineData(RadioButtonState.CheckedNormal, ButtonState.Checked)]
    [InlineData(RadioButtonState.CheckedHot, ButtonState.Checked)]
    [InlineData(RadioButtonState.CheckedPressed, ButtonState.Checked | ButtonState.Pushed)]
    [InlineData(RadioButtonState.CheckedDisabled, ButtonState.Checked | ButtonState.Inactive)]
    [InlineData(RadioButtonState.UncheckedPressed, ButtonState.Pushed)]
    [InlineData(RadioButtonState.UncheckedDisabled, ButtonState.Inactive)]
    [InlineData(RadioButtonState.UncheckedNormal, ButtonState.Normal)]
    public void ConvertToButtonState_ReturnsExpected(RadioButtonState radioState, ButtonState expected)
    {
        RadioButtonRenderer.ConvertToButtonState(radioState).Should().Be(expected);
    }

    [Theory]
    [InlineData(ButtonState.Checked, false, RadioButtonState.CheckedNormal)]
    [InlineData(ButtonState.Checked, true, RadioButtonState.CheckedHot)]
    [InlineData(ButtonState.Checked | ButtonState.Pushed, false, RadioButtonState.CheckedPressed)]
    [InlineData(ButtonState.Checked | ButtonState.Inactive, false, RadioButtonState.CheckedDisabled)]
    [InlineData(ButtonState.Pushed, false, RadioButtonState.UncheckedPressed)]
    [InlineData(ButtonState.Inactive, false, RadioButtonState.UncheckedDisabled)]
    [InlineData(ButtonState.Normal, false, RadioButtonState.UncheckedNormal)]
    [InlineData(ButtonState.Normal, true, RadioButtonState.UncheckedHot)]
    public void ConvertFromButtonState_ReturnsExpected(ButtonState buttonState, bool isHot, RadioButtonState expected)
    {
        RadioButtonRenderer.ConvertFromButtonState(buttonState, isHot).Should().Be(expected);
    }

    protected override ButtonBase CreateButton() => new RadioButton();
}
