// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Windows.Forms.TestUtilities;
using Microsoft.DotNet.RemoteExecutor;
using Windows.Win32.System.Variant;
using Windows.Win32.UI.Accessibility;
using Point = System.Drawing.Point;
using Size = System.Drawing.Size;

namespace System.Windows.Forms.Tests;

public class CheckBoxTests : AbstractButtonBaseTests
{
    [WinFormsFact]
    public void CheckBox_Ctor_Default()
    {
        using SubCheckBox control = new();
        Assert.Null(control.AccessibleDefaultActionDescription);
        Assert.Null(control.AccessibleDescription);
        Assert.Null(control.AccessibleName);
        Assert.Equal(AccessibleRole.Default, control.AccessibleRole);
        Assert.False(control.AllowDrop);
        Assert.Equal(Appearance.Normal, control.Appearance);
        Assert.Equal(AnchorStyles.Top | AnchorStyles.Left, control.Anchor);
        Assert.True(control.AutoCheck);
        Assert.False(control.AutoEllipsis);
        Assert.False(control.AutoSize);
        Assert.Equal(Control.DefaultBackColor, control.BackColor);
        Assert.Null(control.BackgroundImage);
        Assert.Equal(ImageLayout.Tile, control.BackgroundImageLayout);
        Assert.Null(control.BindingContext);
        Assert.Equal(24, control.Bottom);
        Assert.Equal(new Rectangle(0, 0, 104, 24), control.Bounds);
        Assert.False(control.CanEnableIme);
        Assert.False(control.CanFocus);
        Assert.True(control.CanRaiseEvents);
        Assert.True(control.CanSelect);
        Assert.False(control.Capture);
        Assert.True(control.CausesValidation);
        Assert.Equal(ContentAlignment.MiddleLeft, control.CheckAlign);
        Assert.False(control.Checked);
        Assert.Equal(CheckState.Unchecked, control.CheckState);
        Assert.Equal(new Size(104, 24), control.ClientSize);
        Assert.Equal(new Rectangle(0, 0, 104, 24), control.ClientRectangle);
        Assert.Null(control.Container);
        Assert.False(control.ContainsFocus);
        Assert.Null(control.ContextMenuStrip);
        Assert.Empty(control.Controls);
        Assert.Same(control.Controls, control.Controls);
        Assert.False(control.Created);
        Assert.Same(Cursors.Default, control.Cursor);
        Assert.Same(Cursors.Default, control.DefaultCursor);
        Assert.Equal(ImeMode.Disable, control.DefaultImeMode);
        Assert.Equal(new Padding(3), control.DefaultMargin);
        Assert.Equal(Size.Empty, control.DefaultMaximumSize);
        Assert.Equal(Size.Empty, control.DefaultMinimumSize);
        Assert.Equal(Padding.Empty, control.DefaultPadding);
        Assert.Equal(new Size(104, 24), control.DefaultSize);
        Assert.False(control.DesignMode);
        Assert.Equal(new Rectangle(0, 0, 104, 24), control.DisplayRectangle);
        Assert.Equal(DockStyle.None, control.Dock);
        Assert.True(control.DoubleBuffered);
        Assert.True(control.Enabled);
        Assert.NotNull(control.Events);
        Assert.Same(control.Events, control.Events);
        Assert.NotNull(control.FlatAppearance);
        Assert.Same(control.FlatAppearance, control.FlatAppearance);
        Assert.Equal(FlatStyle.Standard, control.FlatStyle);
        Assert.False(control.Focused);
        Assert.Equal(Control.DefaultFont, control.Font);
        Assert.Equal(control.Font.Height, control.FontHeight);
        Assert.Equal(Control.DefaultForeColor, control.ForeColor);
        Assert.False(control.HasChildren);
        Assert.Equal(24, control.Height);
        Assert.Null(control.Image);
        Assert.Equal(ContentAlignment.MiddleCenter, control.ImageAlign);
        Assert.Equal(-1, control.ImageIndex);
        Assert.Empty(control.ImageKey);
        Assert.Null(control.ImageList);
        Assert.Equal(ImeMode.Disable, control.ImeMode);
        Assert.Equal(ImeMode.Disable, control.ImeModeBase);
        Assert.False(control.IsAccessible);
        Assert.False(control.IsDefault);
        Assert.False(control.IsMirrored);
        Assert.NotNull(control.LayoutEngine);
        Assert.Same(control.LayoutEngine, control.LayoutEngine);
        Assert.Equal(0, control.Left);
        Assert.Equal(Point.Empty, control.Location);
        Assert.Equal(new Padding(3), control.Margin);
        Assert.Equal(Size.Empty, control.MaximumSize);
        Assert.Equal(Size.Empty, control.MinimumSize);
        Assert.Equal(Padding.Empty, control.Padding);
        Assert.Null(control.Parent);
        Assert.Equal("Microsoft\u00AE .NET", control.ProductName);
        Assert.True(control.PreferredSize.Width > 0);
        Assert.True(control.PreferredSize.Height > 0);
        Assert.False(control.RecreatingHandle);
        Assert.Null(control.Region);
        Assert.True(control.ResizeRedraw);
        Assert.Equal(104, control.Right);
        Assert.Equal(RightToLeft.No, control.RightToLeft);
        Assert.True(control.ShowFocusCues);
        Assert.True(control.ShowKeyboardCues);
        Assert.Null(control.Site);
        Assert.Equal(new Size(104, 24), control.Size);
        Assert.Equal(0, control.TabIndex);
        Assert.True(control.TabStop);
        Assert.Empty(control.Text);
        Assert.Equal(ContentAlignment.MiddleLeft, control.TextAlign);
        Assert.Equal(TextImageRelation.Overlay, control.TextImageRelation);
        Assert.False(control.ThreeState);
        Assert.Equal(0, control.Top);
        Assert.Null(control.TopLevelControl);
        Assert.True(control.UseMnemonic);
        Assert.True(control.UseCompatibleTextRendering);
        Assert.True(control.UseVisualStyleBackColor);
        Assert.False(control.UseWaitCursor);
        Assert.True(control.Visible);
        Assert.Equal(104, control.Width);

        Assert.False(control.IsHandleCreated);
    }

    [WinFormsFact]
    public void CheckBox_CreateParams_GetDefault_ReturnsExpected()
    {
        using SubCheckBox control = new();
        CreateParams createParams = control.CreateParams;
        Assert.Null(createParams.Caption);
        Assert.Equal("Button", createParams.ClassName);
        Assert.Equal(0x8, createParams.ClassStyle);
        Assert.Equal(0, createParams.ExStyle);
        Assert.Equal(24, createParams.Height);
        Assert.Equal(IntPtr.Zero, createParams.Parent);
        Assert.Null(createParams.Param);
        Assert.Equal(0x5601000B, createParams.Style);
        Assert.Equal(104, createParams.Width);
        Assert.Equal(0, createParams.X);
        Assert.Equal(0, createParams.Y);
        Assert.Same(createParams, control.CreateParams);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsTheory]
    [EnumData<Appearance>]
    public void CheckBox_Appearance_Set_GetReturnsExpected(Appearance value)
    {
        using CheckBox control = new()
        {
            Appearance = value
        };
        Assert.Equal(value, control.Appearance);
        Assert.False(control.IsHandleCreated);

        // Set same.
        control.Appearance = value;
        Assert.Equal(value, control.Appearance);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsTheory]
    [InvalidEnumData<Appearance>]
    public void CheckBox_Appearance_SetInvalidValue_ThrowsInvalidEnumArgumentException(Appearance value)
    {
        using CheckBox control = new();
        Assert.Throws<InvalidEnumArgumentException>("value", () => control.Appearance = value);
    }

    [WinFormsTheory]
    [BoolData]
    public void CheckBox_AutoCheck(bool expected)
    {
        using CheckBox box = new()
        {
            AutoCheck = expected
        };

        Assert.Equal(expected, box.AutoCheck);
    }

    [WinFormsTheory]
    [EnumData<ContentAlignment>]
    public void CheckBox_CheckAlign_Set_GetReturnsExpected(ContentAlignment value)
    {
        using CheckBox control = new()
        {
            CheckAlign = value
        };
        Assert.Equal(value, control.CheckAlign);
        Assert.False(control.IsHandleCreated);

        // Set same.
        control.CheckAlign = value;
        Assert.Equal(value, control.CheckAlign);
        Assert.False(control.IsHandleCreated);
    }

    // Undefined values, including combinations of declared alignments, are rejected and keep the previously set alignment.
    [WinFormsTheory]
    [InvalidEnumData<ContentAlignment>]
    [MemberData(nameof(ContentAlignmentTestData.UndefinedCombinations), MemberType = typeof(ContentAlignmentTestData))]
    public void CheckBox_CheckAlign_SetInvalidValue_ThrowsInvalidEnumArgumentException(ContentAlignment value)
    {
        using CheckBox control = new();
        control.CheckAlign = ContentAlignment.BottomRight;
        Assert.Throws<InvalidEnumArgumentException>("value", () => control.CheckAlign = value);
        Assert.Equal(ContentAlignment.BottomRight, control.CheckAlign);
    }

    [WinFormsTheory]
    [InlineData(true, CheckState.Checked)]
    [InlineData(false, CheckState.Unchecked)]
    public void CheckBox_CheckedGetSet(bool sent, CheckState expected)
    {
        using CheckBox box = new()
        {
            Checked = sent
        };

        Assert.Equal(expected, box.CheckState);
    }

    [WinFormsTheory]
    [InlineData(true, CheckState.Checked, true, CheckState.Indeterminate)]
    [InlineData(true, CheckState.Unchecked, true, CheckState.Checked)]
    [InlineData(true, CheckState.Indeterminate, false, CheckState.Unchecked)]
    [InlineData(false, CheckState.Checked, false, CheckState.Unchecked)]
    [InlineData(false, CheckState.Unchecked, true, CheckState.Checked)]
    [InlineData(false, CheckState.Indeterminate, false, CheckState.Unchecked)]
    public void CheckBox_OnClick_AutoCheck_SetCorrectCheckState(bool threeState, CheckState checkState, bool expectedChecked, CheckState expectedCheckState)
    {
        using SubCheckBox box = new()
        {
            AutoCheck = true,
            ThreeState = threeState,
            CheckState = checkState
        };

        box.OnClick(EventArgs.Empty);

        Assert.Equal(expectedChecked, box.Checked);
        Assert.Equal(expectedCheckState, box.CheckState);
    }

    [WinFormsTheory]
    [InlineData(true, CheckState.Checked, true)]
    [InlineData(true, CheckState.Unchecked, false)]
    [InlineData(true, CheckState.Indeterminate, true)]
    [InlineData(false, CheckState.Checked, true)]
    [InlineData(false, CheckState.Unchecked, false)]
    [InlineData(false, CheckState.Indeterminate, true)]
    public void CheckBox_OnClick_AutoCheckFalse_DoesNotChangeCheckState(bool threeState, CheckState expectedCheckState, bool expectedChecked)
    {
        using SubCheckBox box = new()
        {
            AutoCheck = false,
            ThreeState = threeState,
            CheckState = expectedCheckState
        };

        box.OnClick(EventArgs.Empty);

        Assert.Equal(expectedChecked, box.Checked);
        Assert.Equal(expectedCheckState, box.CheckState);
    }

    [WinFormsTheory]
    [EnumData<CheckState>]
    public void CheckBox_CheckState_Set_GetReturnsExpected(CheckState value)
    {
        using CheckBox control = new()
        {
            CheckState = value
        };
        Assert.Equal(value, control.CheckState);
        Assert.False(control.IsHandleCreated);

        // Set same.
        control.CheckState = value;
        Assert.Equal(value, control.CheckState);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsTheory]
    [InvalidEnumData<CheckState>]
    public void CheckBox_CheckState_SetInvalidValue_ThrowsInvalidEnumArgumentException(CheckState value)
    {
        using CheckBox control = new();
        Assert.Throws<InvalidEnumArgumentException>("value", () => control.CheckState = value);
    }

    [WinFormsTheory]
    [NewAndDefaultData<EventArgs>]
    public void CheckBox_OnCheckedChanged_Invoke_CallsCheckedChanged(EventArgs eventArgs)
    {
        using SubCheckBox control = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            sender.Should().BeSameAs(control);
            eventArgs.Should().BeSameAs(e);
            callCount++;
        };

        // Call with handler.
        control.CheckedChanged += handler;
        control.OnCheckedChanged(eventArgs);
        callCount.Should().Be(1);

        // Remove handler.
        control.CheckedChanged -= handler;
        control.OnCheckedChanged(eventArgs);
        callCount.Should().Be(1);
    }

    [WinFormsTheory]
    [NewAndDefaultData<EventArgs>]
    public void CheckBox_OnCheckedChanged_InvokeWithHandle_CallsCheckedChanged(EventArgs eventArgs)
    {
        using SubCheckBox control = new();
        control.Handle.Should().NotBe(IntPtr.Zero);
        int invalidatedCallCount = 0;
        control.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        control.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        control.HandleCreated += (sender, e) => createdCallCount++;
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            sender.Should().BeSameAs(control);
            eventArgs.Should().BeSameAs(e);
            callCount++;
        };

        // Call with handler.
        control.CheckedChanged += handler;
        control.OnCheckedChanged(eventArgs);
        callCount.Should().Be(1);
        control.Handle.Should().NotBe(IntPtr.Zero);
        control.IsHandleCreated.Should().BeTrue();
        invalidatedCallCount.Should().Be(0);
        styleChangedCallCount.Should().Be(0);
        createdCallCount.Should().Be(0);

        // Remove handler.
        control.CheckedChanged -= handler;
        control.OnCheckedChanged(eventArgs);
        callCount.Should().Be(1);
        control.Handle.Should().NotBe(IntPtr.Zero);
        control.IsHandleCreated.Should().BeTrue();
        invalidatedCallCount.Should().Be(0);
        styleChangedCallCount.Should().Be(0);
        createdCallCount.Should().Be(0);
    }

    [WinFormsTheory]
    [NewAndDefaultData<EventArgs>]
    public void CheckBox_OnCheckStateChanged_Invoke_CallsCheckStateChanged(EventArgs eventArgs)
    {
        using SubCheckBox control = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            sender.Should().BeSameAs(control);
            eventArgs.Should().BeSameAs(e);
            callCount++;
        };

        // Call with handler.
        control.CheckStateChanged += handler;
        control.OnCheckStateChanged(eventArgs);
        callCount.Should().Be(1);

        // Remove handler.
        control.CheckStateChanged -= handler;
        control.OnCheckStateChanged(eventArgs);
        callCount.Should().Be(1);
    }

    [WinFormsTheory]
    [NewAndDefaultData<EventArgs>]
    public void CheckBox_OnCheckStateChanged_InvokeWithHandle_CallsCheckStateChanged(EventArgs eventArgs)
    {
        using SubCheckBox control = new();
        control.Handle.Should().NotBe(IntPtr.Zero);
        int invalidatedCallCount = 0;
        control.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        control.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        control.HandleCreated += (sender, e) => createdCallCount++;
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            sender.Should().BeSameAs(control);
            eventArgs.Should().BeSameAs(e);
            callCount++;
        };

        // Call with handler.
        control.CheckStateChanged += handler;
        control.OnCheckStateChanged(eventArgs);
        callCount.Should().Be(1);
        control.Handle.Should().NotBe(IntPtr.Zero);
        control.IsHandleCreated.Should().BeTrue();
        invalidatedCallCount.Should().Be(1);
        styleChangedCallCount.Should().Be(0);
        createdCallCount.Should().Be(0);

        // Remove handler.
        control.CheckStateChanged -= handler;
        control.OnCheckStateChanged(eventArgs);
        callCount.Should().Be(1);
        control.Handle.Should().NotBe(IntPtr.Zero);
        control.IsHandleCreated.Should().BeTrue();
        invalidatedCallCount.Should().Be(2);
        styleChangedCallCount.Should().Be(0);
        createdCallCount.Should().Be(0);
    }

    [WinFormsTheory]
    [EnumData<ContentAlignment>]
    public void CheckBox_TextAlign_Set_GetReturnsExpected(ContentAlignment value)
    {
        using CheckBox control = new()
        {
            TextAlign = value
        };
        Assert.Equal(value, control.TextAlign);
        Assert.False(control.IsHandleCreated);

        // Set same.
        control.TextAlign = value;
        Assert.Equal(value, control.TextAlign);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsTheory]
    [InvalidEnumData<ContentAlignment>]
    public void CheckBox_TextAlign_SetInvalidValue_ThrowsInvalidEnumArgumentException(ContentAlignment value)
    {
        using CheckBox control = new();
        Assert.Throws<InvalidEnumArgumentException>("value", () => control.TextAlign = value);
    }

    [WinFormsTheory]
    [BoolData]
    public void CheckBox_ThreeState(bool expected)
    {
        using CheckBox box = new()
        {
            ThreeState = expected
        };

        Assert.Equal(expected, box.ThreeState);
    }

    [WinFormsFact]
    public void CheckBox_CreateFlatAdapter()
    {
        using CheckBox box = new();

        ButtonInternal.ButtonBaseAdapter buttonBaseAdptr = box.CreateFlatAdapter();

        Assert.NotNull(buttonBaseAdptr);
    }

    [WinFormsFact]
    public void CheckBox_CreatePopupAdapter()
    {
        using CheckBox box = new();

        ButtonInternal.ButtonBaseAdapter checkBoxPopupAdptr = box.CreatePopupAdapter();

        Assert.NotNull(checkBoxPopupAdptr);
    }

    [WinFormsFact]
    public void CheckBox_CreateStandardAdapter()
    {
        using CheckBox box = new();

        ButtonInternal.ButtonBaseAdapter checkBoxSndAdptr = box.CreateStandardAdapter();

        Assert.NotNull(checkBoxSndAdptr);
    }

    public static TheoryData<FlatStyle> ModernButtonFlatStyles => new()
    {
        FlatStyle.Standard,
        FlatStyle.Flat,
        FlatStyle.Popup
    };

    [WinFormsTheory]
    [MemberData(nameof(ModernButtonFlatStyles))]
    public void CheckBox_AppearanceButton_ModernVisualStyles_PaintsWithoutThrow(FlatStyle flatStyle)
    {
        using CheckBox box = new()
        {
            Appearance = Appearance.Button,
            FlatStyle = flatStyle,
            Size = new Size(120, 40),
            Checked = true
        };

        box.VisualStylesMode = VisualStylesMode.Net11;

        ButtonInternal.ButtonBaseAdapter adapter = flatStyle switch
        {
            FlatStyle.Standard => box.CreateStandardAdapter(),
            FlatStyle.Popup => box.CreatePopupAdapter(),
            _ => box.CreateFlatAdapter()
        };

        using Bitmap bitmap = new(box.Width, box.Height);
        using Graphics graphics = Graphics.FromImage(bitmap);
        PaintEventArgs e = new(graphics, new Rectangle(Point.Empty, box.Size));

        // Appearance.Button under modern visual styles is delegated to the shared modern button renderer.
        Exception exception = Record.Exception(() =>
        {
            adapter.PaintUp(e, CheckState.Checked);
            adapter.PaintOver(e, CheckState.Checked);
            adapter.PaintDown(e, CheckState.Checked);
        });

        Assert.Null(exception);
    }

    [WinFormsTheory]
    [MemberData(nameof(ModernButtonFlatStyles))]
    public void CheckBox_AppearanceNormal_ModernVisualStyles_UsesModernAdapter(FlatStyle flatStyle)
    {
        using CheckBox box = new()
        {
            Appearance = Appearance.Normal,
            FlatStyle = flatStyle,
            VisualStylesMode = VisualStylesMode.Net11
        };

        ButtonInternal.ButtonBaseAdapter adapter = flatStyle switch
        {
            FlatStyle.Standard => box.CreateStandardAdapter(),
            FlatStyle.Popup => box.CreatePopupAdapter(),
            _ => box.CreateFlatAdapter()
        };

        Assert.IsType<ButtonInternal.CheckBoxModernAdapter>(adapter);
    }

    [WinFormsFact]
    public void CheckBox_AppearanceChanged_RecreatesModernAdapter()
    {
        using CheckBox box = new()
        {
            Appearance = Appearance.Button,
            VisualStylesMode = VisualStylesMode.Net11
        };

        Assert.IsNotType<ButtonInternal.CheckBoxModernAdapter>(box.Adapter);

        box.Appearance = Appearance.Normal;

        Assert.IsType<ButtonInternal.CheckBoxModernAdapter>(box.Adapter);
    }

    [WinFormsTheory]
    [InlineData(CheckState.Unchecked, false)]
    [InlineData(CheckState.Checked, true)]
    [InlineData(CheckState.Indeterminate, true)]
    public void CheckBox_ModernGlyph_UsesExplicitBackColorWithoutTintingCheckedGlyph(CheckState checkState, bool expectedAccent)
    {
        if (SystemInformation.HighContrast)
        {
            return;
        }

        Color accentColor = Application.SystemVisualSettings.AccentColor;
        Color backgroundColor = Color.FromArgb(
            accentColor.R ^ 0xFF,
            accentColor.G ^ 0xFF,
            accentColor.B ^ 0xFF);

        using Panel parent = new() { BackColor = Color.White };
        using CheckBox box = new()
        {
            BackColor = backgroundColor,
            UseVisualStyleBackColor = true,
            CheckState = checkState,
            Size = new Size(40, 24),
            VisualStylesMode = VisualStylesMode.Net11
        };
        parent.Controls.Add(box);

        using Bitmap bitmap = new(box.Width, box.Height);
        using Graphics graphics = Graphics.FromImage(bitmap);
        PaintEventArgs e = new(graphics, box.ClientRectangle);

        box.CreateStandardAdapter().PaintUp(e, checkState);

        Color backgroundPixel = bitmap.GetPixel(box.Width - 2, box.Height / 2);
        Assert.Equal(backgroundColor.ToArgb(), backgroundPixel.ToArgb());
        Assert.Equal(
            expectedAccent,
            CountPixels(bitmap, accentColor) > 0);
    }

    [WinFormsFact]
    public void CheckBox_ModernGlyph_UsesExplicitBackColorWhenVisualStyleBackgroundDisabled()
    {
        using Panel parent = new() { BackColor = Color.White };
        using CheckBox box = new()
        {
            BackColor = Color.Aqua,
            CheckState = CheckState.Unchecked,
            Text = string.Empty,
            Size = new Size(40, 24),
            VisualStylesMode = VisualStylesMode.Net11
        };

        parent.Controls.Add(box);

        using Bitmap bitmap = new(box.Width, box.Height);
        using Graphics graphics = Graphics.FromImage(bitmap);
        PaintEventArgs e = new(graphics, box.ClientRectangle);

        box.CreateStandardAdapter().PaintUp(e, box.CheckState);

        Color backgroundPixel = bitmap.GetPixel(box.Width - 2, box.Height / 2);
        Assert.Equal(Color.Aqua.ToArgb(), backgroundPixel.ToArgb());
    }

    [WinFormsFact]
    public void CheckBox_ModernGlyph_InheritedOpaqueBackColor_DoesNotPaintParentBackgroundImage()
    {
        using Bitmap backgroundImage = new(1, 1);
        backgroundImage.SetPixel(0, 0, Color.Blue);
        using GroupBox parent = new()
        {
            BackgroundImage = backgroundImage,
            Size = new Size(80, 50),
            VisualStylesMode = VisualStylesMode.Net11
        };
        using CheckBox box = new()
        {
            Location = new Point(20, 20),
            Size = new Size(40, 24),
            VisualStylesMode = VisualStylesMode.Net11
        };
        parent.Controls.Add(box);

        using Bitmap bitmap = new(box.Width, box.Height);
        using Graphics graphics = Graphics.FromImage(bitmap);
        PaintEventArgs e = new(graphics, box.ClientRectangle);

        box.CreateStandardAdapter().PaintUp(e, box.CheckState);

        Assert.Equal(parent.BackColor.ToArgb(), bitmap.GetPixel(box.Width - 2, box.Height / 2).ToArgb());
    }

    [WinFormsFact]
    public void CheckBox_ModernGlyph_UsesTranslucentBackColorWhenVisualStyleBackgroundEnabled()
    {
        Color parentBackColor = Color.White;
        Color translucentBackColor = Color.FromArgb(128, Color.Aqua);

        using Panel parent = new() { BackColor = parentBackColor };
        using CheckBox box = new()
        {
            BackColor = translucentBackColor,
            UseVisualStyleBackColor = true,
            CheckState = CheckState.Unchecked,
            Text = string.Empty,
            Size = new Size(40, 24),
            VisualStylesMode = VisualStylesMode.Net11
        };

        parent.Controls.Add(box);

        using Bitmap bitmap = new(box.Width, box.Height);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.Clear(parentBackColor);
        PaintEventArgs e = new(graphics, box.ClientRectangle);

        box.CreateStandardAdapter().PaintUp(e, box.CheckState);

        Color backgroundPixel = bitmap.GetPixel(box.Width - 2, box.Height / 2);
        Color expected = BlendColors(parentBackColor, translucentBackColor);
        Assert.InRange(Math.Abs(backgroundPixel.R - expected.R), 0, 1);
        Assert.InRange(Math.Abs(backgroundPixel.G - expected.G), 0, 1);
        Assert.InRange(Math.Abs(backgroundPixel.B - expected.B), 0, 1);
    }

    [WinFormsFact]
    public void CheckBox_ModernGlyph_DefaultCheckedColorUsesWindowsAccent()
    {
        if (SystemInformation.HighContrast)
        {
            return;
        }

        using CheckBox box = new() { VisualStylesMode = VisualStylesMode.Net11 };
        Rendering.CheckBox.AnimatedCheckGlyphRenderer renderer = box.CheckGlyphRenderer;
        renderer.NotifyCheckStateChanged(CheckState.Checked);
        using Bitmap bitmap = new(24, 24);
        using Graphics graphics = Graphics.FromImage(bitmap);

        renderer.DrawGlyph(
            graphics,
            new Rectangle(4, 4, 16, 16),
            FlatStyle.Standard,
            enabled: true,
            hovered: false,
            focused: false,
            customOnColor: null,
            customBorderColor: null);

        Assert.True(CountPixels(bitmap, Application.SystemVisualSettings.AccentColor) > 0);
    }

    [WinFormsFact]
    public void CheckBox_ModernGlyph_TransparentBackColor_CheckedUsesWindowsAccent()
    {
        if (SystemInformation.HighContrast)
        {
            return;
        }

        using Panel parent = new() { BackColor = Color.White };
        using CheckBox box = new()
        {
            BackColor = Color.Transparent,
            CheckState = CheckState.Checked,
            Size = new Size(40, 24),
            VisualStylesMode = VisualStylesMode.Net11
        };
        parent.Controls.Add(box);

        using Bitmap bitmap = new(box.Width, box.Height);
        using Graphics graphics = Graphics.FromImage(bitmap);
        PaintEventArgs e = new(graphics, box.ClientRectangle);

        box.CreateStandardAdapter().PaintUp(e, box.CheckState);

        Assert.True(CountPixels(bitmap, Application.SystemVisualSettings.AccentColor) > 0);
    }

    [WinFormsTheory]
    [InlineData(0xFF, 0xB9, 0x00, 0, 0, 0)]
    [InlineData(0x00, 0x66, 0xCC, 255, 255, 255)]
    [InlineData(0x4D, 0x4D, 0x4D, 255, 255, 255)]
    public void CheckBox_ModernGlyph_AccentUsesReadableCheckmark(
        int accentR,
        int accentG,
        int accentB,
        int expectedR,
        int expectedG,
        int expectedB)
    {
        if (SystemInformation.HighContrast)
        {
            return;
        }

        using CheckBox box = new() { VisualStylesMode = VisualStylesMode.Net11 };
        Rendering.CheckBox.AnimatedCheckGlyphRenderer renderer = box.CheckGlyphRenderer;
        renderer.NotifyCheckStateChanged(CheckState.Checked);
        using Bitmap bitmap = new(24, 24);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Color accent = Color.FromArgb(accentR, accentG, accentB);

        renderer.DrawGlyph(
            graphics,
            new Rectangle(4, 4, 16, 16),
            FlatStyle.Standard,
            enabled: true,
            hovered: false,
            focused: false,
            customOnColor: accent,
            customBorderColor: null);

        Assert.True(CountPixels(bitmap, Color.FromArgb(expectedR, expectedG, expectedB)) > 0);
    }

    [WinFormsFact]
    public void CheckBox_ModernGlyph_AccentCacheCanBeInvalidated()
    {
        if (SystemInformation.HighContrast)
        {
            return;
        }

        using CheckBox box = new() { VisualStylesMode = VisualStylesMode.Net11 };
        Rendering.CheckBox.AnimatedCheckGlyphRenderer renderer = box.CheckGlyphRenderer;
        renderer.NotifyCheckStateChanged(CheckState.Checked);
        using Bitmap bitmap = new(24, 24);
        using Graphics graphics = Graphics.FromImage(bitmap);

        renderer.DrawGlyph(
            graphics,
            new Rectangle(4, 4, 16, 16),
            FlatStyle.Standard,
            enabled: true,
            hovered: false,
            focused: false,
            customOnColor: null,
            customBorderColor: null);

        Assert.True(renderer.IsAccentColorCached);

        renderer.InvalidateAccentColor();

        Assert.False(renderer.IsAccentColorCached);
    }

    [WinFormsTheory]
    [InlineData(FlatStyle.Standard)]
    [InlineData(FlatStyle.Popup)]
    public void CheckBox_InheritedNet11_OnPaint_GlyphBorderIsCrispSinglePixelLine(
        FlatStyle flatStyle)
    {
        RemoteExecutor.Invoke(static styleValue =>
        {
            Assert.True(Application.SetHighDpiMode(HighDpiMode.PerMonitorV2));
            Assert.True(ScaleHelper.IsThreadPerMonitorV2Aware);

            if (SystemInformation.HighContrast)
            {
                return;
            }

            using Form form = new()
            {
                AutoScaleMode = AutoScaleMode.None,
                VisualStylesMode = VisualStylesMode.Net11,
                BackColor = Color.Magenta
            };
            using CheckBox box = new()
            {
                Appearance = Appearance.Normal,
                FlatStyle = Enum.Parse<FlatStyle>(styleValue),
                VisualStylesMode = VisualStylesMode.Inherit,
                CheckState = CheckState.Unchecked,
                AutoSize = false,
                Text = string.Empty,
                Size = new Size(80, 40),
                BackColor = Color.Magenta
            };
            form.Controls.Add(box);
            box.DeviceDpiInternal = 96;
            Assert.Equal(96, box.DeviceDpi);
            box.FlatAppearance.BorderColor = Color.Lime;

            Assert.Equal(VisualStylesMode.Inherit, box.VisualStylesMode);
            var adapter = Assert.IsType<ButtonInternal.CheckBoxModernAdapter>(box.Adapter);
            Assert.False(box.Focused);
            Assert.False(box.MouseIsOver);

            using Bitmap bitmap = new(box.Width, box.Height);
            using Graphics graphics = Graphics.FromImage(bitmap);
            graphics.Clear(Color.Magenta);
            graphics.PixelOffsetMode = PixelOffsetMode.Default;
            using PaintEventArgs e = new(graphics, box.ClientRectangle);

            var layout = (ButtonInternal.ButtonBaseAdapter.LayoutOptions)
                adapter.TestAccessor.Dynamic.Layout(e);
            Rectangle bounds = layout.Layout().CheckBounds;
            Assert.True(bounds.Width > 4 && bounds.Height > 4);

            box.TestAccessor.Dynamic.OnPaint(e);

            Color fillColor = Application.IsDarkModeEnabled
                ? Color.FromArgb(0x2D, 0x2D, 0x2D)
                : Color.White;
            int centerX = bounds.Left + (bounds.Width / 2);
            int centerY = bounds.Top + (bounds.Height / 2);

            Assert.Equal(Color.Lime.ToArgb(), bitmap.GetPixel(centerX, bounds.Top).ToArgb());
            Assert.Equal(fillColor.ToArgb(), bitmap.GetPixel(centerX, bounds.Top + 1).ToArgb());
            Assert.Equal(Color.Lime.ToArgb(), bitmap.GetPixel(centerX, bounds.Bottom - 1).ToArgb());
            Assert.Equal(fillColor.ToArgb(), bitmap.GetPixel(centerX, bounds.Bottom - 2).ToArgb());
            Assert.Equal(Color.Lime.ToArgb(), bitmap.GetPixel(bounds.Left, centerY).ToArgb());
            Assert.Equal(fillColor.ToArgb(), bitmap.GetPixel(bounds.Left + 1, centerY).ToArgb());
            Assert.Equal(Color.Lime.ToArgb(), bitmap.GetPixel(bounds.Right - 1, centerY).ToArgb());
            Assert.Equal(fillColor.ToArgb(), bitmap.GetPixel(bounds.Right - 2, centerY).ToArgb());
            Assert.Equal(
                PixelOffsetMode.Default,
                graphics.PixelOffsetMode);
        }, flatStyle.ToString()).Dispose();
    }

    [WinFormsTheory]
    [InlineData(FlatStyle.Popup, 13, 3, 2)]
    [InlineData(FlatStyle.Popup, 14, 4, 3)]
    [InlineData(FlatStyle.Popup, 16, 4, 3)]
    [InlineData(FlatStyle.Standard, 13, 2, 1)]
    [InlineData(FlatStyle.Standard, 7, 1, 0)]
    [InlineData(FlatStyle.Flat, 13, 0, 0)]
    public void CheckBox_ModernGlyph_BorderCornersFollowOuterShape(
        FlatStyle flatStyle,
        int glyphSize,
        int outerDiameter,
        int borderDiameter)
    {
        RemoteExecutor.Invoke(static (styleValue, sizeValue, outerDiameterValue, borderDiameterValue) =>
        {
            Assert.True(Application.SetHighDpiMode(HighDpiMode.PerMonitorV2));
            Assert.True(ScaleHelper.IsThreadPerMonitorV2Aware);
            FlatStyle style = Enum.Parse<FlatStyle>(styleValue);
            int size = int.Parse(sizeValue);
            int outer = int.Parse(outerDiameterValue);
            int border = int.Parse(borderDiameterValue);
            using SystemVisualSettingsTestScope settingsScope = new(clientAreaAnimationEnabled: false);
            using CheckBox box = new() { DeviceDpiInternal = 96 };
            Assert.Equal(96, box.DeviceDpi);

            Rectangle bounds = new(4, 4, size, size);
            using Bitmap actual = new(size + 8, size + 8);
            using Graphics graphics = Graphics.FromImage(actual);
            graphics.Clear(Color.Magenta);

            box.CheckGlyphRenderer.DrawGlyph(
                graphics,
                bounds,
                style,
                enabled: true,
                hovered: false,
                focused: false,
                customOnColor: null,
                customBorderColor: Color.Lime);

            using Bitmap expected = new(actual.Width, actual.Height);
            using Graphics expectedGraphics = Graphics.FromImage(expected);
            expectedGraphics.Clear(Color.Magenta);
            expectedGraphics.SmoothingMode = SmoothingMode.AntiAlias;
            expectedGraphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            using GraphicsPath outerPath = new();
            using GraphicsPath borderPath = new();
            RectangleF borderBounds = new(4.5f, 4.5f, size - 1, size - 1);
            if (outer == 0)
            {
                outerPath.AddRectangle(bounds);
            }
            else
            {
                outerPath.AddRoundedRectangle(bounds, new Size(outer, outer));
            }

            if (border == 0)
            {
                borderPath.AddRectangle(borderBounds);
            }
            else
            {
                borderPath.AddRoundedRectangle(borderBounds, new SizeF(border, border));
            }

            Color fillColor = SystemInformation.HighContrast
                ? SystemColors.Window
                : Application.IsDarkModeEnabled
                    ? Color.FromArgb(0x2D, 0x2D, 0x2D)
                    : Color.White;
            using SolidBrush fillBrush = new(fillColor);
            using Pen borderPen = new(SystemInformation.HighContrast ? SystemColors.WindowText : Color.Lime, 1);
            expectedGraphics.FillPath(fillBrush, outerPath);
            expectedGraphics.DrawPath(borderPen, borderPath);

            for (int y = 0; y < 3; y++)
            {
                for (int x = 0; x < 3; x++)
                {
                    Assert.Equal(
                        expected.GetPixel(bounds.Left + x, bounds.Top + y),
                        actual.GetPixel(bounds.Left + x, bounds.Top + y));
                    Assert.Equal(
                        expected.GetPixel(bounds.Right - 1 - x, bounds.Top + y),
                        actual.GetPixel(bounds.Right - 1 - x, bounds.Top + y));
                    Assert.Equal(
                        expected.GetPixel(bounds.Left + x, bounds.Bottom - 1 - y),
                        actual.GetPixel(bounds.Left + x, bounds.Bottom - 1 - y));
                    Assert.Equal(
                        expected.GetPixel(bounds.Right - 1 - x, bounds.Bottom - 1 - y),
                        actual.GetPixel(bounds.Right - 1 - x, bounds.Bottom - 1 - y));
                }
            }
        }, flatStyle.ToString(), glyphSize.ToString(), outerDiameter.ToString(), borderDiameter.ToString()).Dispose();
    }

    [Fact]
    public void AnimatedControlRenderer_InteractionShade_BlendsEightPercentTowardsContrast()
    {
        Color color = Color.FromArgb(40, 80, 120);
        Color expectedTarget = Rendering.Button.PopupButtonColorMath.TowardsContrast(color, 0.08f);
        Color expected = Rendering.Button.PopupButtonColorMath.Blend(color, expectedTarget, 0.5f);

        Color actual = Rendering.Animation.AnimatedControlRenderer.ApplyInteractionShade(color, 0.5f);

        Assert.Equal(expected, actual);
    }

    [WinFormsFact]
    public void CheckBox_ModernGlyph_InteractionChange_AnimatesFromCurrentShade()
    {
        using SystemVisualSettingsTestScope settingsScope = new(clientAreaAnimationEnabled: true);
        using CheckBox box = new() { VisualStylesMode = VisualStylesMode.Net11 };
        Rendering.CheckBox.AnimatedCheckGlyphRenderer renderer = box.CheckGlyphRenderer;
        renderer.SetInteractionState(hovered: false, focused: false);
        renderer.SetInteractionState(hovered: true, focused: false);
        renderer.AnimationProc(0.5f);
        float beforeReverse = renderer.TestAccessor.Dynamic._interactionCurrent;

        renderer.SetInteractionState(hovered: false, focused: false);

        Assert.True(renderer.IsRunning);
        Assert.Equal(beforeReverse, (float)renderer.TestAccessor.Dynamic._interactionStart);
        Assert.Equal(0f, (float)renderer.TestAccessor.Dynamic._interactionTarget);
    }

    [WinFormsFact]
    public void CheckBox_ModernGlyph_EndAnimation_StopsAndSettles()
    {
        using SystemVisualSettingsTestScope settingsScope = new(clientAreaAnimationEnabled: true);
        using CheckBox box = new() { VisualStylesMode = VisualStylesMode.Net11 };
        Assert.NotEqual(IntPtr.Zero, box.Handle);

        Rendering.CheckBox.AnimatedCheckGlyphRenderer renderer = box.CheckGlyphRenderer;
        renderer.NotifyCheckStateChanged(CheckState.Unchecked);
        renderer.NotifyCheckStateChanged(CheckState.Checked);
        Assert.True(renderer.IsRunning);

        renderer.EndAnimation();

        Assert.False(renderer.IsRunning);
    }

    [WinFormsTheory]
    [InlineData(ContentAlignment.MiddleLeft, RightToLeft.No, false)]
    [InlineData(ContentAlignment.TopLeft, RightToLeft.No, false)]
    [InlineData(ContentAlignment.BottomLeft, RightToLeft.No, false)]
    [InlineData(ContentAlignment.MiddleCenter, RightToLeft.No, false)]
    [InlineData(ContentAlignment.TopCenter, RightToLeft.No, false)]
    [InlineData(ContentAlignment.MiddleRight, RightToLeft.No, true)]
    [InlineData(ContentAlignment.TopRight, RightToLeft.No, true)]
    [InlineData(ContentAlignment.BottomRight, RightToLeft.No, true)]
    [InlineData(ContentAlignment.MiddleLeft, RightToLeft.Yes, true)]
    [InlineData(ContentAlignment.MiddleRight, RightToLeft.Yes, false)]
    public void CheckBox_ToggleSwitch_CheckAlign_PositionsSwitch(
        ContentAlignment checkAlign,
        RightToLeft rightToLeft,
        bool switchOnRight)
    {
        using CheckBox box = new()
        {
            Appearance = Appearance.ToggleSwitch,
            Text = "x",
            CheckAlign = checkAlign,
            RightToLeft = rightToLeft,
            Checked = true,
            Size = new Size(180, 30),
            BackColor = Color.White
        };

        box.VisualStylesMode = VisualStylesMode.Net11;
        box.CreateControl();

        using Bitmap bitmap = new(box.Width, box.Height);

        // The modern toggle switch is owner-painted from CheckBox.OnPaint via the animated renderer.
        Exception exception = Record.Exception(() => box.DrawToBitmap(bitmap, new Rectangle(Point.Empty, box.Size)));
        Assert.Null(exception);

        Rendering.CheckBox.ToggleSwitchMetrics metrics = Rendering.CheckBox.ToggleSwitchMetrics.Create(box);
        Rectangle switchBounds = Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetSwitchBounds(
            box,
            box.RtlTranslatedCheckAlign,
            metrics);
        Rectangle contentBounds = Rendering.CheckBox.ToggleSwitchMetrics.GetContentBounds(box);

        int edgeTolerance = Math.Max(1, (metrics.BorderThickness / 2) + 1);
        if (switchOnRight)
        {
            Assert.InRange(
                switchBounds.Right,
                contentBounds.Right - edgeTolerance,
                contentBounds.Right);
        }
        else
        {
            Assert.InRange(
                switchBounds.Left,
                contentBounds.Left,
                contentBounds.Left + edgeTolerance);
        }
    }

    [WinFormsFact]
    public void CheckBox_ToggleSwitch_RtlLongText_AutoSizeFalse_TextBounds_DoNotOverlapSwitch()
    {
        using CheckBox box = new()
        {
            Appearance = Appearance.ToggleSwitch,
            AutoSize = false,
            RightToLeft = RightToLeft.Yes,
            CheckAlign = ContentAlignment.MiddleLeft,
            Text = "This is a very long toggle-switch label to verify RTL clipping does not overlap the switch glyph.",
            Size = new Size(160, 30)
        };

        box.VisualStylesMode = VisualStylesMode.Net11;
        box.CreateControl();

        Rendering.CheckBox.ToggleSwitchMetrics metrics = Rendering.CheckBox.ToggleSwitchMetrics.Create(box);
        Rectangle switchBounds = Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetSwitchBounds(
            box,
            box.RtlTranslatedCheckAlign,
            metrics);
        Rectangle textBounds = Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetTextBounds(
            box,
            box.RtlTranslatedCheckAlign,
            metrics);
        Rectangle overlap = Rectangle.Intersect(switchBounds, textBounds);

        Assert.True(overlap.IsEmpty);
    }

    [WinFormsFact]
    public void CheckBox_ToggleSwitch_NarrowWidth_TextBoundsCanCollapseWithoutThrowing()
    {
        using CheckBox box = new()
        {
            Appearance = Appearance.ToggleSwitch,
            AutoSize = false,
            Text = "Narrow control text",
            Size = new Size(8, 30),
            VisualStylesMode = VisualStylesMode.Net11
        };
        using Bitmap bitmap = new(box.Width, box.Height);

        Exception exception = Record.Exception(
            () => box.DrawToBitmap(bitmap, new Rectangle(Point.Empty, box.Size)));

        Assert.Null(exception);

        Rendering.CheckBox.ToggleSwitchMetrics metrics = Rendering.CheckBox.ToggleSwitchMetrics.Create(box);
        Rectangle textBounds = Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetTextBounds(
            box,
            box.RtlTranslatedCheckAlign,
            metrics);

        Assert.InRange(textBounds.Width, 0, 1);
    }

    [WinFormsTheory]
    [InlineData(96)]
    [InlineData(120)]
    [InlineData(144)]
    public void CheckBox_ToggleSwitch_GetPreferredSize_ScalesWithDeviceDpi(int deviceDpi)
    {
        using SubCheckBox box = new()
        {
            Appearance = Appearance.ToggleSwitch,
            Text = string.Empty,
            VisualStylesMode = VisualStylesMode.Net11
        };
        box.DeviceDpiInternal = deviceDpi;

        Size preferredSize = box.GetPreferredSizeCore(Size.Empty);
        Rendering.CheckBox.ToggleSwitchMetrics metrics = Rendering.CheckBox.ToggleSwitchMetrics.Create(box);
        int expectedHeight = Math.Max(
            box.LogicalToDeviceUnits(13),
            (int)(box.Font.Height * 0.9f));

        Assert.Equal(expectedHeight, metrics.SwitchHeight);
        Assert.Equal(2 * expectedHeight, metrics.SwitchWidth);
        Assert.True(metrics.HoverThumbDiameter > metrics.ThumbDiameter);
        Assert.Equal(metrics.GetPreferredSize(box), preferredSize);
    }

    [WinFormsTheory]
    [InlineData(96, 0f, 0f)]
    [InlineData(96, 1f, 0f)]
    [InlineData(96, 0f, 1f)]
    [InlineData(96, 1f, 1f)]
    [InlineData(120, 0f, 0f)]
    [InlineData(120, 1f, 0f)]
    [InlineData(120, 0f, 1f)]
    [InlineData(120, 1f, 1f)]
    [InlineData(144, 0f, 0f)]
    [InlineData(144, 1f, 0f)]
    [InlineData(144, 0f, 1f)]
    [InlineData(144, 1f, 1f)]
    [InlineData(192, 0f, 0f)]
    [InlineData(192, 1f, 0f)]
    [InlineData(192, 0f, 1f)]
    [InlineData(192, 1f, 1f)]
    public void CheckBox_ToggleSwitch_ThumbBounds_LeaveScaledHorizontalGap(
        int deviceDpi,
        float position,
        float hoverAmount)
    {
        using CheckBox box = new()
        {
            Appearance = Appearance.ToggleSwitch,
            VisualStylesMode = VisualStylesMode.Net11
        };
        box.DeviceDpiInternal = deviceDpi;
        Rendering.CheckBox.ToggleSwitchMetrics metrics = Rendering.CheckBox.ToggleSwitchMetrics.Create(box);
        Rectangle switchBounds = new(10, 10, metrics.SwitchWidth, metrics.SwitchHeight);

        RectangleF thumbBounds = Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetThumbBounds(
            box,
            switchBounds,
            metrics,
            position,
            hoverAmount);

        float borderInset = metrics.BorderThickness / 2f;
        float actualGap = position == 0f
            ? thumbBounds.Left - switchBounds.Left - borderInset
            : switchBounds.Right - borderInset - thumbBounds.Right;

        Assert.Equal(box.LogicalToDeviceUnits(1), actualGap);
        Assert.Equal(hoverAmount == 0f ? metrics.ThumbDiameter : metrics.HoverThumbDiameter, thumbBounds.Width);
        Assert.Equal(thumbBounds.Width, thumbBounds.Height);
        Assert.Equal(switchBounds.Top + (switchBounds.Height / 2f), thumbBounds.Top + (thumbBounds.Height / 2f));
        Assert.True(switchBounds.Contains(Rectangle.Ceiling(thumbBounds)));
    }

    [WinFormsTheory]
    [InlineData(96, 0f)]
    [InlineData(96, 0.5f)]
    [InlineData(96, 1f)]
    [InlineData(144, 0f)]
    [InlineData(144, 0.5f)]
    [InlineData(144, 1f)]
    [InlineData(192, 0f)]
    [InlineData(192, 0.5f)]
    [InlineData(192, 1f)]
    public void CheckBox_ToggleSwitch_ThumbBounds_TravelPreservesGapThroughoutAnimation(int deviceDpi, float hoverAmount)
    {
        using CheckBox box = new()
        {
            Appearance = Appearance.ToggleSwitch,
            VisualStylesMode = VisualStylesMode.Net11
        };
        box.DeviceDpiInternal = deviceDpi;
        Rendering.CheckBox.ToggleSwitchMetrics metrics = Rendering.CheckBox.ToggleSwitchMetrics.Create(box);
        Rectangle switchBounds = new(10, 10, metrics.SwitchWidth, metrics.SwitchHeight);
        float diameter = metrics.ThumbDiameter + ((metrics.HoverThumbDiameter - metrics.ThumbDiameter) * hoverAmount);
        float inset = (metrics.BorderThickness / 2f) + box.LogicalToDeviceUnits(1);
        float expectedLeft = switchBounds.Left + inset;
        float expectedRight = switchBounds.Right - inset;
        float expectedTravel = expectedRight - expectedLeft - diameter;
        float[] positions = [0f, 0.25f, 0.5f, 0.75f, 1f];

        foreach (float position in positions)
        {
            RectangleF thumbBounds = Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetThumbBounds(
                box,
                switchBounds,
                metrics,
                position,
                hoverAmount);

            Assert.Equal(expectedLeft + (expectedTravel * position), thumbBounds.Left);
            Assert.Equal(diameter, thumbBounds.Width);
            Assert.Equal(diameter, thumbBounds.Height);
            Assert.InRange(thumbBounds.Left, expectedLeft, expectedRight - diameter);
            Assert.InRange(thumbBounds.Right, expectedLeft + diameter, expectedRight);
            Assert.Equal(switchBounds.Top + (switchBounds.Height / 2f), thumbBounds.Top + (diameter / 2f));
            Assert.True(switchBounds.Contains(Rectangle.Ceiling(thumbBounds)));
        }

        RectangleF uncheckedBounds = Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetThumbBounds(
            box, switchBounds, metrics, position: 0f, hoverAmount: hoverAmount);
        RectangleF checkedBounds = Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetThumbBounds(
            box, switchBounds, metrics, position: 1f, hoverAmount: hoverAmount);

        Assert.Equal(expectedTravel, checkedBounds.Left - uncheckedBounds.Left);
        Assert.Equal(expectedRight, checkedBounds.Right);
    }

    public static IEnumerable<TheoryDataRow<int, RightToLeft, Size, bool, bool>> CheckBox_ToggleSwitch_RendererGeometry_TestData()
    {
        int[] deviceDpis = [96, 144, 192];
        RightToLeft[] directions = [RightToLeft.No, RightToLeft.Yes];
        Size[] sizes = [new(100, 60), new(1, 1), new(8, 8), new(1, 30), new(30, 1)];
        bool[] states = [false, true];

        foreach (int deviceDpi in deviceDpis)
        {
            foreach (RightToLeft direction in directions)
            {
                foreach (Size size in sizes)
                {
                    foreach (bool isChecked in states)
                    {
                        foreach (bool hovered in states)
                        {
                            yield return new(deviceDpi, direction, size, isChecked, hovered);
                        }
                    }
                }
            }
        }
    }

    [WinFormsTheory]
    [MemberData(nameof(CheckBox_ToggleSwitch_RendererGeometry_TestData))]
    public void CheckBox_ToggleSwitch_RendererGeometry_PreservesEndpointsWhenClipped(
        int deviceDpi,
        RightToLeft rightToLeft,
        Size size,
        bool isChecked,
        bool hovered)
    {
        using SystemVisualSettingsTestScope settingsScope = new(
            clientAreaAnimationEnabled: false,
            highContrastEnabled: false);
        using CheckBox box = new()
        {
            Appearance = Appearance.ToggleSwitch,
            VisualStylesMode = VisualStylesMode.Net11,
            RightToLeft = rightToLeft,
            CheckAlign = ContentAlignment.MiddleLeft,
            Checked = isChecked,
            Size = size,
            Text = string.Empty
        };
        box.DeviceDpiInternal = deviceDpi;
        Rendering.CheckBox.AnimatedToggleSwitchRenderer renderer =
            box.TestAccessor.Dynamic.ToggleSwitchRenderer;
        if (hovered)
        {
            box.TestAccessor.Dynamic.OnMouseEnter(EventArgs.Empty);
        }

        renderer.SynchronizeState();
        using Bitmap bitmap = new(box.Width, box.Height);
        using Graphics graphics = Graphics.FromImage(bitmap);

        renderer.RenderControl(graphics);

        float position = renderer.TestAccessor.Dynamic._positionCurrent;
        float hoverAmount = renderer.TestAccessor.Dynamic._hoverCurrent;
        Assert.Equal(isChecked ? 1f : 0f, position);
        Assert.Equal(hovered ? 1f : 0f, hoverAmount);
        Rendering.CheckBox.ToggleSwitchMetrics metrics = Rendering.CheckBox.ToggleSwitchMetrics.Create(box);
        Rectangle switchBounds = Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetSwitchBounds(
            box, box.RtlTranslatedCheckAlign, metrics);
        RectangleF thumbBounds = Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetThumbBounds(
            box, switchBounds, metrics, position, hoverAmount);
        float borderInset = metrics.BorderThickness / 2f;
        float actualGap = isChecked
            ? switchBounds.Right - borderInset - thumbBounds.Right
            : thumbBounds.Left - switchBounds.Left - borderInset;

        Assert.Equal(box.LogicalToDeviceUnits(1), actualGap);
        Assert.Equal(hovered ? metrics.HoverThumbDiameter : metrics.ThumbDiameter, thumbBounds.Width);
        Assert.True(switchBounds.Contains(Rectangle.Ceiling(thumbBounds)));
        Assert.Equal(metrics.SwitchWidth, switchBounds.Width);
        Assert.Equal(metrics.SwitchHeight, switchBounds.Height);
        int edgeInset = Math.Max(1, (metrics.BorderThickness / 2) + 1);
        int maximumSwitchX = Math.Max(0, box.ClientRectangle.Width - metrics.SwitchWidth);
        if (rightToLeft == RightToLeft.Yes)
        {
            Assert.InRange(switchBounds.Left, Math.Max(0, maximumSwitchX - edgeInset), maximumSwitchX);
        }
        else
        {
            Assert.InRange(switchBounds.Left, 0, Math.Min(edgeInset, maximumSwitchX));
        }
    }

    [WinFormsFact]
    public void CheckBox_ToggleSwitch_CheckedTrackUsesContrastAdjustedWindowsAccent()
    {
        if (SystemInformation.HighContrast)
        {
            return;
        }

        using CheckBox box = new()
        {
            Appearance = Appearance.ToggleSwitch,
            BackColor = Color.White,
            Checked = true,
            Size = new Size(60, 24),
            VisualStylesMode = VisualStylesMode.Net11
        };
        Rendering.CheckBox.AnimatedToggleSwitchRenderer renderer =
            box.TestAccessor.Dynamic.ToggleSwitchRenderer;
        renderer.SynchronizeState();
        using Bitmap bitmap = new(box.Width, box.Height);
        using Graphics graphics = Graphics.FromImage(bitmap);

        renderer.RenderControl(graphics);

        Color expectedTrackColor = Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetCheckedTrackColor(
            Application.SystemVisualSettings.AccentColor,
            Application.IsDarkModeEnabled);

        Assert.True(CountPixels(bitmap, expectedTrackColor) > 0);
    }

    [Theory]
    [InlineData(false, 0x4D, 0x4D, 0x4D, true)]
    [InlineData(false, 0xFF, 0xD8, 0x00, false)]
    [InlineData(true, 0x20, 0x20, 0x20, false)]
    [InlineData(true, 0xFF, 0xD8, 0x00, true)]
    public void CheckBox_ToggleSwitch_CheckedTrackMaintainsThumbContrast(
        bool darkMode,
        int red,
        int green,
        int blue,
        bool unchanged)
    {
        Color accentColor = Color.FromArgb(red, green, blue);

        Color trackColor = Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetCheckedTrackColor(
            accentColor,
            darkMode);
        Color focusedTrackColor = Rendering.Animation.AnimatedControlRenderer.ApplyInteractionShade(
            trackColor,
            1f);
        Color thumbColor = darkMode ? Color.Black : Color.White;
        float contrastRatio = Rendering.Button.PopupButtonColorMath.GetContrastRatio(
            thumbColor,
            trackColor);

        Assert.Equal(unchanged, trackColor == accentColor);
        Assert.True(contrastRatio >= 3f);
        Assert.True(
            Rendering.Button.PopupButtonColorMath.GetContrastRatio(
                thumbColor,
                focusedTrackColor) >= 3f);
    }

    [Theory]
    [InlineData(false, false, 0x5D, 0x5D, 0x5D)]
    [InlineData(false, true, 0xFF, 0xFF, 0xFF)]
    [InlineData(true, false, 0xCF, 0xCE, 0xCD)]
    [InlineData(true, true, 0x00, 0x00, 0x00)]
    public void CheckBox_ToggleSwitch_CircleUsesModeAndStateColor(
        bool darkMode,
        bool isChecked,
        int expectedRed,
        int expectedGreen,
        int expectedBlue)
    {
        Color expected = Color.FromArgb(expectedRed, expectedGreen, expectedBlue);

        Assert.Equal(
            expected,
            Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetCircleColor(
                darkMode,
                isChecked ? 1f : 0f,
                interactionAmount: 0f));
    }

    [Fact]
    public void CheckBox_ToggleSwitch_LightModeUncheckedTrackMatchesWindowsColors()
    {
        Assert.Equal(
            Color.WhiteSmoke,
            Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetUncheckedTrackColor(darkMode: false));
        Assert.Equal(
            Color.FromArgb(0x89, 0x89, 0x89),
            Rendering.CheckBox.AnimatedToggleSwitchRenderer.GetUncheckedBorderColor(darkMode: false));
    }

    [WinFormsFact]
    public void CheckBox_ToggleSwitch_HoverAndFocusAnimateWithoutChangingPreferredSize()
    {
        using SystemVisualSettingsTestScope settingsScope = new(clientAreaAnimationEnabled: true);
        using CheckBox box = new()
        {
            Appearance = Appearance.ToggleSwitch,
            Text = "Toggle",
            VisualStylesMode = VisualStylesMode.Net11
        };
        Rendering.CheckBox.AnimatedToggleSwitchRenderer renderer =
            box.TestAccessor.Dynamic.ToggleSwitchRenderer;
        renderer.SynchronizeState();
        renderer.SetInteractionState(hovered: false, focused: false);
        Size preferredSize = box.GetPreferredSize(Size.Empty);

        renderer.SetInteractionState(hovered: true, focused: false);
        renderer.EndAnimation();

        Assert.Equal(1f, (float)renderer.TestAccessor.Dynamic._hoverCurrent);
        Assert.Equal(preferredSize, box.GetPreferredSize(Size.Empty));

        renderer.SetInteractionState(hovered: false, focused: true);

        Assert.True(renderer.IsRunning);
        Assert.Equal(0f, (float)renderer.TestAccessor.Dynamic._hoverTarget);
        Assert.Equal(1f, (float)renderer.TestAccessor.Dynamic._focusTarget);
        Assert.Equal(preferredSize, box.GetPreferredSize(Size.Empty));
    }

    [WinFormsFact]
    public void CheckBox_ToggleSwitch_SynchronizeState_SettlesInteractionChannels()
    {
        using SystemVisualSettingsTestScope settingsScope = new(clientAreaAnimationEnabled: true);
        using CheckBox box = new()
        {
            Appearance = Appearance.ToggleSwitch,
            VisualStylesMode = VisualStylesMode.Net11
        };
        Rendering.CheckBox.AnimatedToggleSwitchRenderer renderer =
            box.TestAccessor.Dynamic.ToggleSwitchRenderer;
        renderer.SynchronizeState();
        renderer.SetInteractionState(hovered: true, focused: true);
        renderer.AnimationProc(0.5f);

        renderer.SynchronizeState();

        Assert.False(renderer.IsRunning);
        Assert.Equal(
            (float)renderer.TestAccessor.Dynamic._hoverTarget,
            (float)renderer.TestAccessor.Dynamic._hoverCurrent);
        Assert.Equal(
            (float)renderer.TestAccessor.Dynamic._focusTarget,
            (float)renderer.TestAccessor.Dynamic._focusCurrent);
    }

    [WinFormsFact]
    public void CheckBox_ToggleSwitch_OnAnimationEnded_StopsAnimation()
    {
        using SystemVisualSettingsTestScope settingsScope = new(clientAreaAnimationEnabled: true);
        using CheckBox box = new()
        {
            Appearance = Appearance.ToggleSwitch,
            VisualStylesMode = VisualStylesMode.Net11
        };
        Assert.NotEqual(IntPtr.Zero, box.Handle);

        box.Checked = true;
        var renderer = (Rendering.CheckBox.AnimatedToggleSwitchRenderer)box.TestAccessor.Dynamic._toggleSwitchRenderer;
        Assert.True(renderer.IsRunning);

        typeof(Rendering.CheckBox.AnimatedToggleSwitchRenderer)
            .GetMethod("OnAnimationEnded", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(renderer, null);

        Assert.False(renderer.IsRunning);
    }

    [WinFormsFact]
    public void CheckBox_ToggleSwitch_RapidStateChange_PreservesThumbPosition()
    {
        using SystemVisualSettingsTestScope settingsScope = new(clientAreaAnimationEnabled: true);
        using CheckBox box = new()
        {
            Appearance = Appearance.ToggleSwitch,
            VisualStylesMode = VisualStylesMode.Net11
        };
        Assert.NotEqual(IntPtr.Zero, box.Handle);

        Rendering.CheckBox.AnimatedToggleSwitchRenderer renderer =
            box.TestAccessor.Dynamic.ToggleSwitchRenderer;
        renderer.SynchronizeState();
        box.Checked = true;
        renderer.AnimationProc(0.5f);
        float positionBeforeReverse = renderer.TestAccessor.Dynamic._positionCurrent;

        box.Checked = false;
        float positionAfterReverse = renderer.TestAccessor.Dynamic._positionCurrent;

        Assert.Equal(positionBeforeReverse, positionAfterReverse);
    }

    [WinFormsFact]
    public void CheckBox_ToggleSwitch_ThreeStateChange_UpdatesOwnerDraw()
    {
        using SubCheckBox box = new()
        {
            Appearance = Appearance.ToggleSwitch,
            FlatStyle = FlatStyle.System,
            VisualStylesMode = VisualStylesMode.Net11
        };
        Assert.NotEqual(IntPtr.Zero, box.Handle);
        Assert.True(box.GetStyle(ControlStyles.UserPaint));

        box.ThreeState = true;

        Assert.False(box.GetStyle(ControlStyles.UserPaint));
    }

    [WinFormsFact]
    public void CheckBox_ToggleSwitch_FlatStyleSystem_DrawToBitmap_DoesNotThrow()
    {
        using CheckBox box = new()
        {
            Appearance = Appearance.ToggleSwitch,
            FlatStyle = FlatStyle.System,
            VisualStylesMode = VisualStylesMode.Net11,
            Text = "Toggle",
            Size = new Size(120, 30)
        };
        using Bitmap bitmap = new(box.Width, box.Height);

        Exception exception = Record.Exception(
            () => box.DrawToBitmap(bitmap, new Rectangle(Point.Empty, box.Size)));

        Assert.Null(exception);
    }

    private static int CountPixels(Bitmap bitmap, Color color)
    {
        int argb = color.ToArgb();
        int count = 0;

        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y).ToArgb() == argb)
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static Color BlendColors(Color background, Color overlay)
    {
        int alpha = overlay.A;
        int inverseAlpha = byte.MaxValue - alpha;

        int red = ((overlay.R * alpha) + (background.R * inverseAlpha) + 127) / 255;
        int green = ((overlay.G * alpha) + (background.G * inverseAlpha) + 127) / 255;
        int blue = ((overlay.B * alpha) + (background.B * inverseAlpha) + 127) / 255;

        return Color.FromArgb(red, green, blue);
    }

    [WinFormsFact]
    public void CheckBox_GetAutoSizeMode_Invoke_ReturnsExpected()
    {
        using SubCheckBox control = new();
        Assert.Equal(AutoSizeMode.GrowAndShrink, control.GetAutoSizeMode());
    }

    [WinFormsTheory]
    [InlineData(ControlStyles.ContainerControl, false)]
    [InlineData(ControlStyles.UserPaint, true)]
    [InlineData(ControlStyles.Opaque, true)]
    [InlineData(ControlStyles.ResizeRedraw, true)]
    [InlineData(ControlStyles.FixedWidth, false)]
    [InlineData(ControlStyles.FixedHeight, false)]
    [InlineData(ControlStyles.StandardClick, false)]
    [InlineData(ControlStyles.Selectable, true)]
    [InlineData(ControlStyles.UserMouse, true)]
    [InlineData(ControlStyles.SupportsTransparentBackColor, true)]
    [InlineData(ControlStyles.StandardDoubleClick, false)]
    [InlineData(ControlStyles.AllPaintingInWmPaint, true)]
    [InlineData(ControlStyles.CacheText, true)]
    [InlineData(ControlStyles.EnableNotifyMessage, false)]
    [InlineData(ControlStyles.DoubleBuffer, false)]
    [InlineData(ControlStyles.OptimizedDoubleBuffer, true)]
    [InlineData(ControlStyles.UseTextForAccessibility, true)]
    [InlineData((ControlStyles)0, true)]
    [InlineData((ControlStyles)int.MaxValue, false)]
    [InlineData((ControlStyles)(-1), false)]
    public void CheckBox_GetStyle_Invoke_ReturnsExpected(ControlStyles flag, bool expected)
    {
        using SubCheckBox control = new();
        Assert.Equal(expected, control.GetStyle(flag));

        // Call again to test caching.
        Assert.Equal(expected, control.GetStyle(flag));
    }

    [WinFormsFact]
    public void CheckBox_GetTopLevel_Invoke_ReturnsExpected()
    {
        using SubCheckBox control = new();
        Assert.False(control.GetTopLevel());
    }

    [WinFormsFact]
    public void CheckBox_RaiseAutomationEvent_Invoke_Success()
    {
        using TestCheckBox checkBox = new();
        Assert.False(checkBox.IsHandleCreated);

        var accessibleObject = (SubCheckBoxAccessibleObject)checkBox.AccessibilityObject;
        Assert.Equal(0, accessibleObject.RaiseAutomationEventCallsCount);
        Assert.Equal(0, accessibleObject.RaiseAutomationPropertyChangedEventCallsCount);

        checkBox.Checked = true;

        Assert.Equal(1, accessibleObject.RaiseAutomationEventCallsCount);
        Assert.Equal(1, accessibleObject.RaiseAutomationPropertyChangedEventCallsCount);
        Assert.False(checkBox.IsHandleCreated);
    }

    [WinFormsTheory]
    [NewAndDefaultData<EventArgs>]
    public void CheckBox_OnAppearanceChanged_Invoke_CallsDoubleClick(EventArgs eventArgs)
    {
        using SubCheckBox control = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            sender.Should().BeSameAs(control);
            eventArgs.Should().BeSameAs(e);
            callCount++;
        };

        // Call with handler.
        control.AppearanceChanged += handler;
        control.OnAppearanceChanged(eventArgs);
        callCount.Should().Be(1);

        // Remove handler.
        control.AppearanceChanged -= handler;
        control.OnAppearanceChanged(eventArgs);
        callCount.Should().Be(1);
    }

    [WinFormsTheory]
    [NewAndDefaultData<EventArgs>]
    public void CheckBox_OnDoubleClick_Invoke_CallsDoubleClick(EventArgs eventArgs)
    {
        using SubCheckBox control = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            sender.Should().BeSameAs(control);
            eventArgs.Should().BeSameAs(e);
            callCount++;
        };

        // Call with handler.
        control.DoubleClick += handler;
        control.OnDoubleClick(eventArgs);
        callCount.Should().Be(1);

        // Remove handler.
        control.DoubleClick -= handler;
        control.OnDoubleClick(eventArgs);
        callCount.Should().Be(1);
    }

    [WinFormsTheory]
    [CommonMemberData(typeof(CommonTestHelperEx), nameof(CommonTestHelperEx.GetMouseEventArgsTheoryData))]
    public void CheckBox_OnMouseDoubleClick_Invoke_CallsMouseDoubleClick(MouseEventArgs eventArgs)
    {
        using SubCheckBox control = new();
        int callCount = 0;
        MouseEventHandler handler = (sender, e) =>
        {
            sender.Should().BeSameAs(control);
            eventArgs.Should().BeSameAs(e);
            callCount++;
        };

        // Call with handler.
        control.MouseDoubleClick += handler;
        control.OnMouseDoubleClick(eventArgs);
        callCount.Should().Be(1);

        // Remove handler.
        control.MouseDoubleClick -= handler;
        control.OnMouseDoubleClick(eventArgs);
        callCount.Should().Be(1);
    }

    // the zero here may be an issue with cultural variance
    [WinFormsFact]
    public void CheckBox_ToStringTest()
    {
        using CheckBox box = new();
        string expected = "System.Windows.Forms.CheckBox, CheckState: 0";

        string actual = box.ToString();

        Assert.Equal(expected, actual);
    }

    public class SubCheckBox : CheckBox
    {
        public new bool CanEnableIme => base.CanEnableIme;

        public new bool CanRaiseEvents => base.CanRaiseEvents;

        public new CreateParams CreateParams => base.CreateParams;

        public new Cursor DefaultCursor => base.DefaultCursor;

        public new ImeMode DefaultImeMode => base.DefaultImeMode;

        public new Padding DefaultMargin => base.DefaultMargin;

        public new Size DefaultMaximumSize => base.DefaultMaximumSize;

        public new Size DefaultMinimumSize => base.DefaultMinimumSize;

        public new Padding DefaultPadding => base.DefaultPadding;

        public new Size DefaultSize => base.DefaultSize;

        public new bool DesignMode => base.DesignMode;

        public new bool DoubleBuffered
        {
            get => base.DoubleBuffered;
            set => base.DoubleBuffered = value;
        }

        public new EventHandlerList Events => base.Events;

        public new int FontHeight
        {
            get => base.FontHeight;
            set => base.FontHeight = value;
        }

        public new ImeMode ImeModeBase
        {
            get => base.ImeModeBase;
            set => base.ImeModeBase = value;
        }

        public new bool IsDefault
        {
            get => base.IsDefault;
            set => base.IsDefault = value;
        }

        public new bool ResizeRedraw
        {
            get => base.ResizeRedraw;
            set => base.ResizeRedraw = value;
        }

        public new bool ShowFocusCues => base.ShowFocusCues;

        public new bool ShowKeyboardCues => base.ShowKeyboardCues;

        public new AutoSizeMode GetAutoSizeMode() => base.GetAutoSizeMode();

        public new bool GetStyle(ControlStyles flag) => base.GetStyle(flag);

        public new bool GetTopLevel() => base.GetTopLevel();

        public new void OnAppearanceChanged(EventArgs e) => base.OnAppearanceChanged(e);

        public new void OnClick(EventArgs e) => base.OnClick(e);

        public new void OnDoubleClick(EventArgs e) => base.OnDoubleClick(e);

        public new void OnMouseDoubleClick(MouseEventArgs e) => base.OnMouseDoubleClick(e);

        public new void OnMouseUp(MouseEventArgs e) => base.OnMouseUp(e);

        public new void OnCheckedChanged(EventArgs e) => base.OnCheckedChanged(e);

        public new void OnCheckStateChanged(EventArgs e) => base.OnCheckStateChanged(e);

        internal new void OnMouseClick(MouseEventArgs e) => base.OnMouseClick(e);

        internal new void OnMouseDown(MouseEventArgs e) => base.OnMouseDown(e);
    }

    private class TestCheckBox : CheckBox
    {
        protected override AccessibleObject CreateAccessibilityInstance()
        {
            return new SubCheckBoxAccessibleObject(this);
        }
    }

    private class SubCheckBoxAccessibleObject : CheckBox.CheckBoxAccessibleObject
    {
        public SubCheckBoxAccessibleObject(CheckBox owner) : base(owner)
        {
            RaiseAutomationEventCallsCount = 0;
            RaiseAutomationPropertyChangedEventCallsCount = 0;
        }

        public int RaiseAutomationEventCallsCount { get; private set; }

        public int RaiseAutomationPropertyChangedEventCallsCount { get; private set; }

        internal override bool RaiseAutomationEvent(UIA_EVENT_ID eventId)
        {
            RaiseAutomationEventCallsCount++;
            return base.RaiseAutomationEvent(eventId);
        }

        internal override bool RaiseAutomationPropertyChangedEvent(UIA_PROPERTY_ID propertyId, VARIANT oldValue, VARIANT newValue)
        {
            RaiseAutomationPropertyChangedEventCallsCount++;
            return base.RaiseAutomationPropertyChangedEvent(propertyId, oldValue, newValue);
        }
    }

    [WinFormsFact]
    public void CheckBox_CheckedChangedEvent_Raised()
    {
        using CheckBox checkBox = (CheckBox)CreateButton();
        bool eventFired = false;

        checkBox.CheckedChanged += (sender, args) => eventFired = true;
        checkBox.Checked = !checkBox.Checked;

        eventFired.Should().BeTrue();
    }

    [WinFormsFact]
    public void CheckBox_CheckStateChangedEvent_Raised()
    {
        using CheckBox checkBox = (CheckBox)CreateButton();
        bool eventFired = false;

        checkBox.CheckStateChanged += (sender, args) => eventFired = true;
        checkBox.CheckState = checkBox.CheckState == CheckState.Checked ? CheckState.Unchecked : CheckState.Checked;

        eventFired.Should().BeTrue();
    }

    public static IEnumerable<TheoryDataRow<Appearance, FlatStyle>> Appearance_FlatStyle_TestData()
    {
        yield return new(Appearance.Button, FlatStyle.Standard);
        yield return new(Appearance.Button, FlatStyle.Flat);
        yield return new(Appearance.Button, FlatStyle.Popup);
        yield return new(Appearance.Button, FlatStyle.System);
        yield return new(Appearance.Normal, FlatStyle.Standard);
        yield return new(Appearance.Normal, FlatStyle.Flat);
        yield return new(Appearance.Normal, FlatStyle.Popup);
        yield return new(Appearance.Normal, FlatStyle.System);
    }

    [WinFormsTheory]
    [MemberData(nameof(Appearance_FlatStyle_TestData))]
    public void CheckBox_OverChangeRectangle_Get(
        Appearance appearance,
        FlatStyle flatStyle)
    {
        if (appearance == Appearance.Normal
            && flatStyle == FlatStyle.System)
        {
            using SubCheckBox control = (SubCheckBox)CreateButton();
            control.Appearance = appearance;
            control.FlatStyle = flatStyle;

            Assert.Equal(
                control.ClientRectangle,
                control.OverChangeRectangle);
            return;
        }

        base.ButtonBase_OverChangeRectangle_Get(
            appearance,
            flatStyle);
    }

    [WinFormsTheory]
    [MemberData(nameof(Appearance_FlatStyle_TestData))]
    public void CheckBox_DownChangeRectangle_ReturnsExpectedRectangle(Appearance appearance, FlatStyle flatStyle)
    {
        CheckBox checkBox = (CheckBox)CreateButton();
        checkBox.Appearance = appearance;
        checkBox.FlatStyle = flatStyle;

        Rectangle downChangeRectangle = checkBox.DownChangeRectangle;

        if (appearance == Appearance.Button || flatStyle == FlatStyle.System)
        {
            downChangeRectangle.Should().Be(checkBox.ClientRectangle);
        }
        else
        {
            downChangeRectangle.Should().Be(checkBox.Adapter.CommonLayout().Layout().CheckBounds);
        }
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void CheckBox_LeftClick_MouseUpCounts(bool capture)
    {
        using Form form = new();
        using SubCheckBox control = (SubCheckBox)CreateButton();
        control.Capture = capture;
        form.Controls.Add(control);
        control.TabIndex = 9999;
        form.Show();

        MouseEventArgs eventArgs = new(MouseButtons.Left, 1, new Point(0, 0), 0);

        int callCountOnMouseUp = 0;

        control.MouseUp += (sender, e) =>
        {
            sender.Should().Be(control);
            e.Should().Be(eventArgs);
            callCountOnMouseUp++;
        };

        control.OnMouseUp(eventArgs);
        callCountOnMouseUp.Should().Be(1);
    }

    [WinFormsTheory]
    [InlineData(true, '&', "&MnemonicText")]
    [InlineData(true, 'N', "NonMnemonicText")]
    [InlineData(true, 'M', "&MnemonicText")]
    [InlineData(false, 'M', "&MnemonicText")]
    public void CheckBox_ProcessMnemonic_ValidCases(bool useMnemonic, char charCode, string buttonText)
    {
        // Arrange
        using Form form = new();
        using SubCheckBox checkBox = new()
        {
            UseMnemonic = useMnemonic,
            Text = buttonText,
        };
        form.Controls.Add(checkBox);
        form.Show();

        // Act
        bool result = checkBox.ProcessMnemonic(charCode);

        // Assert
        // Requirements for SUT to process mnemonic
        bool requirements =
            useMnemonic
                && charCode != '&'
                && buttonText.Contains($"&{charCode}", StringComparison.OrdinalIgnoreCase);

        if (!requirements)
        {
            return;
        }

        result.Should().BeTrue();
        checkBox.Focused.Should().BeTrue();
        checkBox.CheckState.Should().Be(CheckState.Checked);
    }

    [WinFormsTheory]
    [InlineData(Appearance.Button, FlatStyle.Standard, "Test", 12, 8, 100, 20)]
    [InlineData(Appearance.Normal, FlatStyle.System, "Test", 12, 8, 100, 20)]
    [InlineData(Appearance.Normal, FlatStyle.Flat, "Test", 12, 8, 100, 20)]
    [InlineData(Appearance.Normal, FlatStyle.Standard, "Test", 12, 8, 100, 20)]
    public void CheckBox_GetPreferredSizeCore_VariousStyles_ReturnsExpected(
        Appearance appearance, FlatStyle flatStyle, string text, int fontSize, int padding, int width, int height)
    {
        using SubCheckBox control = (SubCheckBox)CreateButton();
        control.Appearance = appearance;
        control.FlatStyle = flatStyle;
        control.Text = text;
        control.Font = new Font(FontFamily.GenericSansSerif, fontSize);
        control.Padding = new Padding(padding);

        Size proposed = new(width, height);

        if (appearance == Appearance.Button)
        {
            Size size = control.GetPreferredSizeCore(proposed);
            size.Width.Should().BeGreaterThan(0);
            size.Height.Should().BeGreaterThan(0);
        }
        else if (flatStyle == FlatStyle.System)
        {
            Size size = control.GetPreferredSizeCore(proposed);
            size.Width.Should().BeGreaterThan(0);
            size.Height.Should().BeGreaterThan(0);
        }
        else
        {
            Size size = control.GetPreferredSizeCore(proposed);
            size.Width.Should().BeGreaterThan(0);
            size.Height.Should().BeGreaterThan(0);
        }
    }

    [WinFormsFact]
    public void CheckBox_GetPreferredSizeCore_EnsuresMinimumHeight()
    {
        using SubCheckBox control = (SubCheckBox)CreateButton();
        control.FlatStyle = FlatStyle.System;
        control.Text = "A";
        control.Font = new Font(FontFamily.GenericSansSerif, 1);
        control.Padding = Padding.Empty;

        Size proposed = new(1, 1);
        Size result = control.GetPreferredSizeCore(proposed);

        result.Height.Should().BeGreaterThanOrEqualTo(13);
    }

    protected override ButtonBase CreateButton() => new SubCheckBox();
}
