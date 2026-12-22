// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms.Metafiles;
using System.Windows.Forms.VisualStyles;

namespace System.Windows.Forms.Tests;

public class CheckBoxRendererTests : AbstractButtonBaseTests
{
    [WinFormsTheory]
    [InlineData(CheckBoxState.CheckedNormal)]
    [InlineData(CheckBoxState.MixedNormal)]
    public void CheckBoxRenderer_DrawCheckBox(CheckBoxState cBState)
    {
        using Form form = new();
        using CheckBox control = (CheckBox)CreateButton();
        form.Controls.Add(control);

        form.Handle.Should().NotBe(IntPtr.Zero);

        using EmfScope emf = new();
        DeviceContextState state = new(emf);
        using Graphics graphics = Graphics.FromHdc((IntPtr)emf.HDC);

        Point point = new(control.Location.X, control.Location.Y);
        Rectangle bounds = control.Bounds;

        CheckBoxRenderer.DrawCheckBox(graphics, point, bounds, control.Text, SystemFonts.DefaultFont, false, cBState);

        emf.Validate(
            state,
            Application.RenderWithVisualStyles
                ? Validate.SkipType(ENHANCED_METAFILE_RECORD_TYPE.EMR_ALPHABLEND)
                : Validate.Repeat(Validate.SkipType(ENHANCED_METAFILE_RECORD_TYPE.EMR_STRETCHDIBITS), 1)
        );
    }

    [ActiveIssue("https://github.com/dotnet/winforms/issues/11496")]
    [WinFormsTheory]
    [InlineData(CheckBoxState.CheckedNormal)]
    [InlineData(CheckBoxState.MixedNormal)]
    public void CheckBoxRenderer_DrawCheckBox_OverloadWithSizeAndText(CheckBoxState cBState)
    {
        // Skip validation of CheckBoxState.CheckedNormal on X86 due to the active issue "https://github.com/dotnet/winforms/issues/11496"
        if (cBState == CheckBoxState.CheckedNormal
            && RuntimeInformation.ProcessArchitecture == Architecture.X86)
        {
            return;
        }

        using Form form = new();
        using CheckBox control = (CheckBox)CreateButton();
        form.Controls.Add(control);

        form.Handle.Should().NotBe(IntPtr.Zero);

        using EmfScope emf = new();
        DeviceContextState state = new(emf);
        using Graphics graphics = Graphics.FromHdc((IntPtr)emf.HDC);

        Point point = new(control.Location.X, control.Location.Y);
        Rectangle bounds = control.Bounds;
        control.Text = "Text";

        CheckBoxRenderer.DrawCheckBox(graphics, point, bounds, control.Text, SystemFonts.DefaultFont, false, cBState);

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
    [InlineData(TextFormatFlags.Default, CheckBoxState.CheckedNormal)]
    [InlineData(TextFormatFlags.Default, CheckBoxState.MixedNormal)]
    [InlineData(TextFormatFlags.GlyphOverhangPadding, CheckBoxState.MixedHot)]
    [InlineData(TextFormatFlags.PreserveGraphicsTranslateTransform, CheckBoxState.CheckedPressed)]
    [InlineData(TextFormatFlags.TextBoxControl, CheckBoxState.UncheckedNormal)]
    public void CheckBoxRenderer_DrawCheckBox_VisualStyleOn_OverloadWithTextFormat(TextFormatFlags textFormat, CheckBoxState cBState)
    {
        using Form form = new();
        using CheckBox control = (CheckBox)CreateButton();
        form.Controls.Add(control);

        form.Handle.Should().NotBe(IntPtr.Zero);

        using EmfScope emf = new();
        DeviceContextState state = new(emf);
        using Graphics graphics = Graphics.FromHdc((IntPtr)emf.HDC);

        Point point = new(control.Location.X, control.Location.Y);
        Rectangle bounds = control.Bounds;
        control.Text = "Text";

        CheckBoxRenderer.DrawCheckBox(graphics, point, bounds, control.Text, SystemFonts.DefaultFont, textFormat, false, cBState);

        emf.Validate(
            state,
            Application.RenderWithVisualStyles
                ? Validate.SkipType(ENHANCED_METAFILE_RECORD_TYPE.EMR_ALPHABLEND)
                : Validate.Repeat(Validate.SkipType(ENHANCED_METAFILE_RECORD_TYPE.EMR_STRETCHDIBITS), 1),
            Validate.TextOut(
                control.Text,
                bounds: new Rectangle(3, 0, 20, 12),
                State.FontFace(SystemFonts.DefaultFont.Name)
            )
        );
    }

    [WinFormsTheory]
    [InlineData(CheckBoxState.CheckedNormal, true)]
    [InlineData(CheckBoxState.MixedNormal, true)]
    [InlineData(CheckBoxState.CheckedNormal, false)]
    [InlineData(CheckBoxState.MixedNormal, false)]
    public void CheckBoxRenderer_DrawCheckBox_OverloadWithHandle(CheckBoxState cBState, bool focus)
    {
        using Form form = new();
        using CheckBox control = (CheckBox)CreateButton();
        form.Controls.Add(control);
        form.Handle.Should().NotBe(IntPtr.Zero);

        using EmfScope emf = new();
        DeviceContextState state = new(emf);
        using Graphics graphics = Graphics.FromHdc((IntPtr)emf.HDC);
        Point point = new(control.Location.X, control.Location.Y);
        Rectangle bounds = control.Bounds;
        control.Text = "Text";

        CheckBoxRenderer.DrawCheckBox(graphics, point, bounds, control.Text, SystemFonts.DefaultFont, TextFormatFlags.Default, focus, cBState, HWND.Null);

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

    private static readonly CheckBoxState[] s_enabledStates =
    [
        CheckBoxState.UncheckedNormal,
        CheckBoxState.UncheckedHot,
        CheckBoxState.UncheckedPressed,
        CheckBoxState.CheckedNormal,
        CheckBoxState.CheckedHot,
        CheckBoxState.CheckedPressed,
        CheckBoxState.MixedNormal,
        CheckBoxState.MixedHot,
        CheckBoxState.MixedPressed
    ];

    public static TheoryData<CheckBoxState> EnabledStates()
    {
        TheoryData<CheckBoxState> data = [];
        foreach (CheckBoxState state in s_enabledStates)
        {
            data.Add(state);
        }

        return data;
    }

    public static TheoryData<CheckBoxState, bool> EnabledStatesWithRenderMatching()
    {
        TheoryData<CheckBoxState, bool> data = [];
        foreach (CheckBoxState state in s_enabledStates)
        {
            data.Add(state, true);
            data.Add(state, false);
        }

        return data;
    }

    // Disabled states are excluded because high contrast can substitute a different theme part for them.
    private static VisualStyleElement GetEnabledElement(CheckBoxState state) => state switch
    {
        CheckBoxState.UncheckedNormal => VisualStyleElement.Button.CheckBox.UncheckedNormal,
        CheckBoxState.UncheckedHot => VisualStyleElement.Button.CheckBox.UncheckedHot,
        CheckBoxState.UncheckedPressed => VisualStyleElement.Button.CheckBox.UncheckedPressed,
        CheckBoxState.CheckedNormal => VisualStyleElement.Button.CheckBox.CheckedNormal,
        CheckBoxState.CheckedHot => VisualStyleElement.Button.CheckBox.CheckedHot,
        CheckBoxState.CheckedPressed => VisualStyleElement.Button.CheckBox.CheckedPressed,
        CheckBoxState.MixedNormal => VisualStyleElement.Button.CheckBox.MixedNormal,
        CheckBoxState.MixedHot => VisualStyleElement.Button.CheckBox.MixedHot,
        CheckBoxState.MixedPressed => VisualStyleElement.Button.CheckBox.MixedPressed,
        _ => throw new ArgumentOutOfRangeException(nameof(state))
    };

    [WinFormsTheory]
    [MemberData(nameof(EnabledStatesWithRenderMatching))]
    public void GetGlyphSize_MatchesVisualStylePartSizeOrClassicSize(CheckBoxState state, bool renderMatchingApplicationState)
    {
        // Scenario: without a window handle the glyph size is the theme part size when visual styles are used
        // (forced, or through the application setting) and the fixed classic size otherwise.
        using Bitmap bitmap = new(20, 20);
        using Graphics graphics = Graphics.FromImage(bitmap);

        bool original = CheckBoxRenderer.RenderMatchingApplicationState;
        try
        {
            CheckBoxRenderer.RenderMatchingApplicationState = renderMatchingApplicationState;
            Size? expected = ButtonRenderingTestHelper.GetExpectedGlyphSize(graphics, GetEnabledElement(state), renderMatchingApplicationState);
            if (expected is null)
            {
                Action action = () => CheckBoxRenderer.GetGlyphSize(graphics, state);
                action.Should().Throw<InvalidOperationException>();
                return;
            }

            Size size = CheckBoxRenderer.GetGlyphSize(graphics, state);
            size.Should().Be(expected.Value);
            size.Width.Should().BeGreaterThan(0);
            size.Height.Should().BeGreaterThan(0);
        }
        finally
        {
            CheckBoxRenderer.RenderMatchingApplicationState = original;
        }
    }

    [WinFormsTheory]
    [MemberData(nameof(EnabledStates))]
    public void IsBackgroundPartiallyTransparent_MatchesVisualStyleOrClassic(CheckBoxState state)
    {
        // Scenario: with the application setting, transparency comes from the check box theme part when visual
        // styles are in use and is always false for classic rendering.
        bool expected = Application.RenderWithVisualStyles
            && new VisualStyleRenderer(GetEnabledElement(state)).IsBackgroundPartiallyTransparent();

        CheckBoxRenderer.IsBackgroundPartiallyTransparent(state).Should().Be(expected);
    }

    [WinFormsTheory]
    [EnumData<CheckBoxState>]
    public void DrawCheckBox_GlyphOnly_PaintsOnlyWithinGlyphBounds(CheckBoxState state)
    {
        // Scenario: the glyph-only overload paints inside the rectangle defined by the glyph location and the
        // reported glyph size, and nowhere else.
        Point glyphLocation = new(5, 4);
        using Bitmap bitmap = ButtonRenderingTestHelper.Render(48, 48, g => CheckBoxRenderer.DrawCheckBox(g, glyphLocation, state));
        using Graphics graphics = Graphics.FromImage(bitmap);
        Rectangle glyphBounds = new(glyphLocation, CheckBoxRenderer.GetGlyphSize(graphics, state));

        ButtonRenderingTestHelper.AssertPaintedOnlyWithin(bitmap, glyphBounds);
    }

    [WinFormsTheory]
    [InlineData(CheckBoxState.CheckedNormal, CheckBoxState.UncheckedNormal)]
    [InlineData(CheckBoxState.MixedNormal, CheckBoxState.UncheckedNormal)]
    [InlineData(CheckBoxState.CheckedNormal, CheckBoxState.MixedNormal)]
    public void DrawCheckBox_CheckStates_AreVisuallyDistinct(CheckBoxState first, CheckBoxState second)
    {
        // Scenario: checked, mixed and unchecked glyphs are visually distinct from each other.
        Point glyphLocation = new(2, 2);
        using Bitmap firstBitmap = ButtonRenderingTestHelper.Render(40, 40, g => CheckBoxRenderer.DrawCheckBox(g, glyphLocation, first));
        using Bitmap secondBitmap = ButtonRenderingTestHelper.Render(40, 40, g => CheckBoxRenderer.DrawCheckBox(g, glyphLocation, second));

        ButtonRenderingTestHelper.GetDifferentPixels(firstBitmap, secondBitmap).Should().NotBeEmpty();
    }

    public enum CheckBoxOverload
    {
        Text,
        TextFlags,
        TextImage,
        TextFlagsImage
    }

    private static void DrawCheckBox(
        CheckBoxOverload overload,
        Graphics g,
        Point glyphLocation,
        Rectangle textBounds,
        Image image,
        Rectangle imageBounds,
        bool focused,
        CheckBoxState state)
    {
        Font font = null;
        switch (overload)
        {
            case CheckBoxOverload.Text:
                CheckBoxRenderer.DrawCheckBox(g, glyphLocation, textBounds, null, font, focused, state);
                break;
            case CheckBoxOverload.TextFlags:
                CheckBoxRenderer.DrawCheckBox(g, glyphLocation, textBounds, null, font, TextFormatFlags.Default, focused, state);
                break;
            case CheckBoxOverload.TextImage:
                CheckBoxRenderer.DrawCheckBox(g, glyphLocation, textBounds, null, font, image, imageBounds, focused, state);
                break;
            case CheckBoxOverload.TextFlagsImage:
                CheckBoxRenderer.DrawCheckBox(g, glyphLocation, textBounds, null, font, TextFormatFlags.Default, image, imageBounds, focused, state);
                break;
        }
    }

    [WinFormsTheory]
    [EnumData<CheckBoxOverload>]
    public void DrawCheckBox_Focused_DrawsFocusRectangleOnTextBounds(CheckBoxOverload overload)
    {
        // Scenario: each focus-aware overload draws the glyph at its location and, when focused, adds a focus
        // rectangle exactly on the perimeter of the text bounds and nothing else.
        Point glyphLocation = new(2, 2);
        Rectangle textBounds = new(40, 4, 40, 20);
        Rectangle imageBounds = new(90, 6, 10, 10);
        using Bitmap image = ButtonRenderingTestHelper.CreateSolidImage(10, 10, Color.Blue);

        using Bitmap unfocused = ButtonRenderingTestHelper.Render(110, 40, g =>
            DrawCheckBox(overload, g, glyphLocation, textBounds, image, imageBounds, false, CheckBoxState.CheckedNormal));
        using Bitmap focused = ButtonRenderingTestHelper.Render(110, 40, g =>
            DrawCheckBox(overload, g, glyphLocation, textBounds, image, imageBounds, true, CheckBoxState.CheckedNormal));

        using Graphics graphics = Graphics.FromImage(unfocused);
        Rectangle glyphBounds = new(glyphLocation, CheckBoxRenderer.GetGlyphSize(graphics, CheckBoxState.CheckedNormal));
        ButtonRenderingTestHelper.GetChangedPixels(unfocused).Should().Contain(point => glyphBounds.Contains(point));

        List<Point> different = ButtonRenderingTestHelper.GetDifferentPixels(unfocused, focused);
        ButtonRenderingTestHelper.AssertFocusRectangle(different, textBounds);
    }

    [WinFormsTheory]
    [InlineData(CheckBoxOverload.TextImage)]
    [InlineData(CheckBoxOverload.TextFlagsImage)]
    public void DrawCheckBox_Image_DrawsImageAtImageBounds(CheckBoxOverload overload)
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
            DrawCheckBox(overload, g, glyphLocation, textBounds, image, imageBounds, false, CheckBoxState.UncheckedNormal));
        using Bitmap baseline = ButtonRenderingTestHelper.Render(90, 40, g =>
            DrawCheckBox(overload, g, glyphLocation, textBounds, transparentImage, imageBounds, false, CheckBoxState.UncheckedNormal));
        using Bitmap glyphOnly = ButtonRenderingTestHelper.Render(90, 40, g =>
            CheckBoxRenderer.DrawCheckBox(g, glyphLocation, CheckBoxState.UncheckedNormal));

        ButtonRenderingTestHelper.AssertImageDrawn(bitmap, baseline, glyphOnly, imageBounds);
    }

    [WinFormsFact]
    public void DrawCheckBox_DoesNotDisposeOrAlterSuppliedResources()
    {
        // Scenario: the renderer borrows the caller's Graphics, Font and Image; they remain usable and the
        // Graphics transform, clip and device context are left as they were. Text drawn into a clipped,
        // translated Graphics must request that the clip and transform be preserved.
        const TextFormatFlags preserve = TextFormatFlags.PreserveGraphicsClipping | TextFormatFlags.PreserveGraphicsTranslateTransform;
        ButtonRenderingTestHelper.AssertResourcesNotOwned((g, font, image) =>
        {
            CheckBoxRenderer.DrawCheckBox(g, new Point(1, 1), CheckBoxState.CheckedNormal);
            CheckBoxRenderer.DrawCheckBox(g, new Point(1, 1), new Rectangle(20, 0, 60, 20), "Text", font, preserve, true, CheckBoxState.MixedHot);
            CheckBoxRenderer.DrawCheckBox(g, new Point(1, 1), new Rectangle(20, 0, 60, 20), "Text", font, preserve, image, new Rectangle(4, 24, 8, 8), true, CheckBoxState.UncheckedPressed);
            CheckBoxRenderer.GetGlyphSize(g, CheckBoxState.CheckedDisabled);
        });
    }

    [Theory]
    [InlineData(CheckBoxState.UncheckedNormal, ButtonState.Normal)]
    [InlineData(CheckBoxState.UncheckedHot, ButtonState.Normal)]
    [InlineData(CheckBoxState.UncheckedPressed, ButtonState.Pushed)]
    [InlineData(CheckBoxState.UncheckedDisabled, ButtonState.Inactive)]
    [InlineData(CheckBoxState.CheckedNormal, ButtonState.Checked)]
    [InlineData(CheckBoxState.CheckedHot, ButtonState.Checked)]
    [InlineData(CheckBoxState.CheckedPressed, ButtonState.Checked | ButtonState.Pushed)]
    [InlineData(CheckBoxState.CheckedDisabled, ButtonState.Checked | ButtonState.Inactive)]
    [InlineData(CheckBoxState.MixedNormal, ButtonState.Checked)]
    [InlineData(CheckBoxState.MixedHot, ButtonState.Checked)]
    [InlineData(CheckBoxState.MixedPressed, ButtonState.Checked | ButtonState.Pushed)]
    [InlineData(CheckBoxState.MixedDisabled, ButtonState.Checked | ButtonState.Inactive)]
    public void ConvertToButtonState_ReturnsExpected(CheckBoxState state, ButtonState expected)
    {
        // Scenario: classic rendering maps every check box state, including mixed states that require the
        // checked flag, to the matching ControlPaint button state.
        CheckBoxRenderer.ConvertToButtonState(state).Should().Be(expected);
    }

    [Theory]
    [InlineData(ButtonState.Normal, true, false, CheckBoxState.MixedNormal)]
    [InlineData(ButtonState.Normal, true, true, CheckBoxState.MixedHot)]
    [InlineData(ButtonState.Pushed, true, true, CheckBoxState.MixedPressed)]
    [InlineData(ButtonState.Inactive, true, true, CheckBoxState.MixedDisabled)]
    [InlineData(ButtonState.Checked, false, false, CheckBoxState.CheckedNormal)]
    [InlineData(ButtonState.Checked, false, true, CheckBoxState.CheckedHot)]
    [InlineData(ButtonState.Checked | ButtonState.Pushed, false, true, CheckBoxState.CheckedPressed)]
    [InlineData(ButtonState.Checked | ButtonState.Inactive, false, true, CheckBoxState.CheckedDisabled)]
    [InlineData(ButtonState.Normal, false, false, CheckBoxState.UncheckedNormal)]
    [InlineData(ButtonState.Normal, false, true, CheckBoxState.UncheckedHot)]
    [InlineData(ButtonState.Pushed, false, true, CheckBoxState.UncheckedPressed)]
    [InlineData(ButtonState.Inactive, false, true, CheckBoxState.UncheckedDisabled)]
    [InlineData(ButtonState.Pushed | ButtonState.Inactive, false, false, CheckBoxState.UncheckedPressed)]
    [InlineData(ButtonState.Checked, true, false, CheckBoxState.MixedNormal)]
    [InlineData(ButtonState.Checked, true, true, CheckBoxState.MixedHot)]
    [InlineData(ButtonState.Checked | ButtonState.Pushed, true, false, CheckBoxState.MixedPressed)]
    [InlineData(ButtonState.Checked | ButtonState.Inactive, true, false, CheckBoxState.MixedDisabled)]
    public void ConvertFromButtonState_ReturnsExpected(ButtonState buttonState, bool isMixed, bool isHot, CheckBoxState expected)
    {
        // Scenario: mixed takes precedence over checked, including when an indeterminate check box also reports the
        // checked flag, and pressed over disabled over hot, when a classic button state is mapped back to a check
        // box state.
        CheckBoxRenderer.ConvertFromButtonState(buttonState, isMixed, isHot).Should().Be(expected);
    }

    protected override ButtonBase CreateButton() => new CheckBox();
}
