// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing;
using System.Windows.Forms.Design.Behavior;
using Moq;
using Windows.Win32;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Exercises sizing, snap lines, and selection for hosted button, radio button, and label designers.
/// </summary>
public sealed class AutosizeDesignerBehaviorTests
{
    private const SelectionRules MoveableAndVisible = SelectionRules.Moveable | SelectionRules.Visible;

    // Scenario: A button loses its resize edges only while autosizing in GrowAndShrink mode.
    [WinFormsTheory]
    [InlineData(AutoSizeMode.GrowOnly, SelectionRules.AllSizeable)]
    [InlineData(AutoSizeMode.GrowAndShrink, SelectionRules.None)]
    public void Button_SelectionRules_TracksAutoSizeMode(AutoSizeMode mode, SelectionRules autoSizeEdges)
    {
        using DesignSurface surface = new(typeof(DesignRoot));
        IDesignerHost host = GetHost(surface);
        var button = (Button)host.CreateComponent(typeof(Button));
        var designer = Assert.IsType<ButtonBaseDesigner>(host.GetDesigner(button));
        button.AutoSizeMode = mode;

        Assert.Equal(MoveableAndVisible | SelectionRules.AllSizeable, designer.SelectionRules);
        button.AutoSize = true;
        Assert.Equal(MoveableAndVisible | autoSizeEdges, designer.SelectionRules);
        button.AutoSize = false;
        Assert.Equal(MoveableAndVisible | SelectionRules.AllSizeable, designer.SelectionRules);
    }

    // Scenario: A radio button or label loses all resize edges while autosizing but stays moveable and visible.
    [WinFormsTheory]
    [InlineData(typeof(RadioButton), typeof(RadioButtonDesigner))]
    [InlineData(typeof(Label), typeof(LabelDesigner))]
    public void SelectionRules_WithoutAutoSizeMode_RestoreEdgesWhenAutoSizeIsDisabled(Type controlType, Type designerType)
    {
        using DesignSurface surface = new(typeof(DesignRoot));
        IDesignerHost host = GetHost(surface);
        var control = (Control)host.CreateComponent(controlType);
        var designer = Assert.IsAssignableFrom<ControlDesigner>(host.GetDesigner(control));
        Assert.IsType(designerType, designer);

        Assert.Equal(MoveableAndVisible | SelectionRules.AllSizeable, designer.SelectionRules);
        control.AutoSize = true;
        Assert.Equal(MoveableAndVisible, designer.SelectionRules);
        control.AutoSize = false;
        Assert.Equal(MoveableAndVisible | SelectionRules.AllSizeable, designer.SelectionRules);
    }

    // Scenario: A button's baseline follows vertical alignment with the correction for its flat style.
    [WinFormsTheory]
    [InlineData(ContentAlignment.TopRight, FlatStyle.Popup, 4)]
    [InlineData(ContentAlignment.MiddleCenter, FlatStyle.Standard, 0)]
    [InlineData(ContentAlignment.BottomLeft, FlatStyle.Flat, -5)]
    [InlineData(ContentAlignment.BottomRight, FlatStyle.System, -3)]
    public void Button_SnapLines_TrackTextAlignment(ContentAlignment alignment, FlatStyle style, int correction)
    {
        using DesignSurface surface = new(typeof(DesignRoot));
        IDesignerHost host = GetHost(surface);
        var button = (Button)host.CreateComponent(typeof(Button));
        var designer = Assert.IsType<ButtonBaseDesigner>(host.GetDesigner(button));
        button.TextAlign = alignment;
        button.FlatStyle = style;

        AssertBaseline(designer, button, alignment, correction);
    }

    // Scenario: A radio button uses indicator-specific baseline corrections unless it looks like a push button.
    [WinFormsTheory]
    [InlineData(ContentAlignment.TopLeft, FlatStyle.Standard, Appearance.Normal, 2)]
    [InlineData(ContentAlignment.MiddleRight, FlatStyle.Standard, Appearance.Normal, 0)]
    [InlineData(ContentAlignment.BottomCenter, FlatStyle.Flat, Appearance.Normal, -2)]
    [InlineData(ContentAlignment.TopLeft, FlatStyle.System, Appearance.Normal, 0)]
    [InlineData(ContentAlignment.MiddleCenter, FlatStyle.System, Appearance.Normal, -1)]
    [InlineData(ContentAlignment.TopLeft, FlatStyle.Standard, Appearance.Button, 4)]
    public void RadioButton_SnapLines_TrackAppearanceAndAlignment(
        ContentAlignment alignment, FlatStyle style, Appearance appearance, int correction)
    {
        using DesignSurface surface = new(typeof(DesignRoot));
        IDesignerHost host = GetHost(surface);
        var radio = (RadioButton)host.CreateComponent(typeof(RadioButton));
        var designer = Assert.IsType<RadioButtonDesigner>(host.GetDesigner(radio));
        radio.TextAlign = alignment;
        radio.FlatStyle = style;
        radio.Appearance = appearance;

        AssertBaseline(designer, radio, alignment, correction);
    }

    // Scenario: A label applies its border and alignment corrections only when autosizing is off.
    [WinFormsTheory]
    [InlineData(ContentAlignment.TopLeft, BorderStyle.None, 0)]
    [InlineData(ContentAlignment.TopRight, BorderStyle.FixedSingle, 1)]
    [InlineData(ContentAlignment.MiddleCenter, BorderStyle.Fixed3D, 1)]
    [InlineData(ContentAlignment.BottomLeft, BorderStyle.None, -1)]
    [InlineData(ContentAlignment.BottomRight, BorderStyle.FixedSingle, 0)]
    public void Label_SnapLines_TrackBorderAndAutoSize(ContentAlignment alignment, BorderStyle border, int correction)
    {
        using DesignSurface surface = new(typeof(DesignRoot));
        IDesignerHost host = GetHost(surface);
        var label = (Label)host.CreateComponent(typeof(Label));
        var designer = Assert.IsType<LabelDesigner>(host.GetDesigner(label));
        label.Text = "Caption";
        label.TextAlign = alignment;
        label.BorderStyle = border;

        AssertBaseline(designer, label, alignment, correction);
        label.AutoSize = true;
        AssertBaseline(designer, label, alignment, correction: 0);
    }

    // Scenario: Increasing the control's font moves its top-aligned baseline even when its bounds stay fixed.
    [WinFormsTheory]
    [InlineData(typeof(Button), 4)]
    [InlineData(typeof(RadioButton), 2)]
    [InlineData(typeof(Label), 0)]
    public void SnapLines_TrackFontChanges(Type controlType, int correction)
    {
        Font defaultFont = Control.DefaultFont;
        using Font largerFont = new(defaultFont.FontFamily, defaultFont.SizeInPoints * 2);
        using DesignSurface surface = new(typeof(DesignRoot));
        IDesignerHost host = GetHost(surface);
        var control = (Control)host.CreateComponent(controlType);
        var designer = Assert.IsAssignableFrom<ControlDesigner>(host.GetDesigner(control));
        const ContentAlignment Alignment = ContentAlignment.TopLeft;
        TypeDescriptor.GetProperties(control)[nameof(Button.TextAlign)]!.SetValue(control, Alignment);
        Rectangle bounds = control.Bounds;
        int originalBaseline = GetBaseline(designer).Offset;

        control.Font = largerFont;

        Assert.Equal(bounds, control.Bounds);
        Assert.True(GetBaseline(designer).Offset > originalBaseline);
        AssertBaseline(designer, control, Alignment, correction);
    }

    // Scenario: New controls use their designer site name for text, and new radio buttons participate in tab order.
    [WinFormsTheory]
    [InlineData(typeof(Button), "applyButton")]
    [InlineData(typeof(RadioButton), "optionRadio")]
    [InlineData(typeof(Label), "captionLabel")]
    public void InitializeNewComponent_UsesSiteNameForText(Type controlType, string name)
    {
        using DesignSurface surface = new(typeof(DesignRoot));
        IDesignerHost host = GetHost(surface);
        var control = (Control)host.CreateComponent(controlType, name);
        var designer = Assert.IsAssignableFrom<ControlDesigner>(host.GetDesigner(control));
        Assert.Empty(control.Text);

        designer.InitializeNewComponent(defaultValues: null);

        Assert.Equal(name, control.Text);
        if (control is RadioButton radio)
        {
            Assert.True(radio.TabStop);
            Assert.False(radio.Checked);
        }
    }

    // Scenario: New buttons get a visual-style background unless explicitly opted out before initialization.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Button_InitializeNewComponent_PreservesExplicitBackgroundChoice(bool explicitlyDisabled)
    {
        using DesignSurface surface = new(typeof(DesignRoot));
        IDesignerHost host = GetHost(surface);
        var button = (Button)host.CreateComponent(typeof(Button));
        var designer = Assert.IsType<ButtonBaseDesigner>(host.GetDesigner(button));
        PropertyDescriptor visualStyle = TypeDescriptor.GetProperties(button)[nameof(Button.UseVisualStyleBackColor)]!;
        if (explicitlyDisabled)
        {
            visualStyle.SetValue(button, false);
        }

        Assert.Equal(explicitlyDisabled, visualStyle.ShouldSerializeValue(button));

        designer.InitializeNewComponent(defaultValues: null);

        Assert.Equal(!explicitlyDisabled, button.UseVisualStyleBackColor);
        Assert.True(visualStyle.ShouldSerializeValue(button));
    }

    // Scenario: Selected radio buttons and labels redirect focus and consume keyboard input without runtime side effects.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DesignerSelection_RedirectsFocusAndSuppressesRuntimeInput(bool initialChecked)
    {
        List<Exception> reportedErrors = [];
        Mock<IUIService> uiService = new();
        uiService.Setup(service => service.ShowError(It.IsAny<Exception>()))
            .Callback<Exception>(reportedErrors.Add);
        Mock<IServiceProvider> services = new();
        services.Setup(provider => provider.GetService(typeof(IUIService))).Returns(uiService.Object);
        using DesignSurface surface = new(services.Object, typeof(DesignRoot));
        IDesignerHost host = GetHost(surface);
        var radio = (RadioButton)host.CreateComponent(typeof(RadioButton));
        var label = (Label)host.CreateComponent(typeof(Label));
        var selection = Assert.IsAssignableFrom<ISelectionService>(surface.GetService(typeof(ISelectionService)));
        var rootDesigner = Assert.IsType<DesignRootDesigner>(host.GetDesigner(host.RootComponent!));
        Assert.IsType<RadioButtonDesigner>(host.GetDesigner(radio));
        Assert.IsType<LabelDesigner>(host.GetDesigner(label));
        radio.Checked = initialChecked;
        int clicks = 0;
        int checkedChanges = 0;
        int focusEvents = 0;
        int keyEvents = 0;
        radio.Click += (_, _) => clicks++;
        label.Click += (_, _) => clicks++;
        radio.CheckedChanged += (_, _) => checkedChanges++;
        radio.GotFocus += (_, _) => focusEvents++;
        label.GotFocus += (_, _) => focusEvents++;
        radio.KeyDown += (_, _) => keyEvents++;
        radio.KeyPress += (_, _) => keyEvents++;
        radio.KeyUp += (_, _) => keyEvents++;
        label.KeyDown += (_, _) => keyEvents++;
        label.KeyPress += (_, _) => keyEvents++;
        label.KeyUp += (_, _) => keyEvents++;

        SelectAndVerify(radio);
        SelectAndVerify(label);
        SelectAndVerify(radio);

        void SelectAndVerify(Control expected)
        {
            selection.SetSelectedComponents(new[] { expected }, SelectionTypes.Replace);

            Assert.Same(expected, selection.PrimarySelection);
            Assert.Same(expected, Assert.Single(selection.GetSelectedComponents()));

            // Dispatch directly to the designer's window target without changing native focus or injecting input.
            nint handle = expected.Handle;
            int viewRequests = rootDesigner.ViewRequests;
            Dispatch(PInvokeCore.WM_SETFOCUS, 0);
            Dispatch(PInvokeCore.WM_KEYDOWN, (nint)Keys.Space);
            Dispatch(PInvokeCore.WM_CHAR, ' ');
            Dispatch(PInvokeCore.WM_KEYUP, (nint)Keys.Space);

            Assert.Empty(reportedErrors);
            Assert.Equal(viewRequests + 1, rootDesigner.ViewRequests);
            Assert.Equal(initialChecked, radio.Checked);
            Assert.Equal(0, checkedChanges);
            Assert.Equal(0, clicks);
            Assert.Equal(0, focusEvents);
            Assert.Equal(0, keyEvents);

            void Dispatch(uint messageId, nint wParam)
            {
                Message message = Message.Create(handle, (int)messageId, wParam, 0);
                expected.WindowTarget.OnMessage(ref message);
            }
        }
    }

    private static IDesignerHost GetHost(DesignSurface surface)
        => Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));

    private static void AssertBaseline(ControlDesigner designer, Control control, ContentAlignment alignment, int correction)
    {
        // Resolve native client bounds before either baseline calculation, especially for bordered labels.
        _ = control.Handle;
        SnapLine baseline = GetBaseline(designer);
        Assert.Equal(SnapLinePriority.Medium, baseline.Priority);
        Assert.Equal(DesignerUtils.GetTextBaseline(control, alignment) + correction, baseline.Offset);
    }

    private static SnapLine GetBaseline(ControlDesigner designer)
        => Assert.Single(designer.SnapLines.Cast<SnapLine>(), line => line.SnapLineType == SnapLineType.Baseline);

    /// <summary>
    ///  Provides a design root without document commands that access the system clipboard.
    /// </summary>
    [Designer(typeof(DesignRootDesigner), typeof(IRootDesigner))]
    private sealed class DesignRoot : Component;

    /// <summary>
    ///  Hosts components without supplying a visual design surface.
    /// </summary>
    private sealed class DesignRootDesigner : ComponentDesigner, IRootDesigner
    {
        internal int ViewRequests { get; private set; }

        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology)
        {
            ViewRequests++;
            return Component;
        }
    }
}
