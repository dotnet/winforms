// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms.TestUtilities;
using Microsoft.DotNet.RemoteExecutor;
using Point = System.Drawing.Point;
using Size = System.Drawing.Size;

namespace System.Windows.Forms.Tests;

public class ContainerControlTests
{
    [WinFormsFact]
    public void ContainerControl_Ctor_Default()
    {
        using SubContainerControl control = new();
        Assert.Null(control.AccessibleDefaultActionDescription);
        Assert.Null(control.AccessibleDescription);
        Assert.Null(control.AccessibleName);
        Assert.Null(control.ActiveControl);
        Assert.Equal(AccessibleRole.Default, control.AccessibleRole);
        Assert.False(control.AllowDrop);
        Assert.Equal(AnchorStyles.Top | AnchorStyles.Left, control.Anchor);
        Assert.False(control.AutoScroll);
        Assert.Equal(SizeF.Empty, control.AutoScaleDimensions);
        Assert.Equal(new SizeF(1, 1), control.AutoScaleFactor);
        Assert.Equal(Size.Empty, control.AutoScrollMargin);
        Assert.Equal(AutoScaleMode.Inherit, control.AutoScaleMode);
        Assert.Equal(Size.Empty, control.AutoScrollMinSize);
        Assert.Equal(Point.Empty, control.AutoScrollPosition);
        Assert.False(control.AutoSize);
        Assert.Equal(AutoValidate.EnablePreventFocusChange, control.AutoValidate);
        Assert.Equal(Control.DefaultBackColor, control.BackColor);
        Assert.Null(control.BackgroundImage);
        Assert.Equal(ImageLayout.Tile, control.BackgroundImageLayout);
        Assert.NotNull(control.BindingContext);
        Assert.Same(control.BindingContext, control.BindingContext);
        Assert.Equal(0, control.Bottom);
        Assert.Equal(Rectangle.Empty, control.Bounds);
        Assert.False(control.CanEnableIme);
        Assert.False(control.CanFocus);
        Assert.True(control.CanRaiseEvents);
        Assert.True(control.CanSelect);
        Assert.False(control.Capture);
        Assert.True(control.CausesValidation);
        Assert.Equal(Rectangle.Empty, control.ClientRectangle);
        Assert.Equal(Size.Empty, control.ClientSize);
        Assert.Null(control.Container);
        Assert.False(control.ContainsFocus);
        Assert.Null(control.ContextMenuStrip);
        Assert.Empty(control.Controls);
        Assert.Same(control.Controls, control.Controls);
        Assert.False(control.Created);
        Assert.Equal(SizeF.Empty, control.CurrentAutoScaleDimensions);
        Assert.Equal(Cursors.Default, control.Cursor);
        Assert.Equal(Cursors.Default, control.DefaultCursor);
        Assert.Equal(ImeMode.Inherit, control.DefaultImeMode);
        Assert.Equal(new Padding(3), control.DefaultMargin);
        Assert.Equal(Size.Empty, control.DefaultMaximumSize);
        Assert.Equal(Size.Empty, control.DefaultMinimumSize);
        Assert.Equal(Padding.Empty, control.DefaultPadding);
        Assert.Equal(Size.Empty, control.DefaultSize);
        Assert.False(control.DesignMode);
        Assert.Equal(Rectangle.Empty, control.DisplayRectangle);
        Assert.Equal(DockStyle.None, control.Dock);
        Assert.NotNull(control.DockPadding);
        Assert.Same(control.DockPadding, control.DockPadding);
        Assert.Equal(0, control.DockPadding.Top);
        Assert.Equal(0, control.DockPadding.Bottom);
        Assert.Equal(0, control.DockPadding.Left);
        Assert.Equal(0, control.DockPadding.Right);
        Assert.False(control.DoubleBuffered);
        Assert.True(control.Enabled);
        Assert.NotNull(control.Events);
        Assert.Same(control.Events, control.Events);
        Assert.False(control.Focused);
        Assert.Equal(Control.DefaultFont, control.Font);
        Assert.Equal(control.Font.Height, control.FontHeight);
        Assert.Equal(Control.DefaultForeColor, control.ForeColor);
        Assert.False(control.HasChildren);
        Assert.Equal(0, control.Height);
        Assert.NotNull(control.HorizontalScroll);
        Assert.Same(control.HorizontalScroll, control.HorizontalScroll);
        Assert.False(control.HScroll);
        Assert.Equal(ImeMode.NoControl, control.ImeMode);
        Assert.Equal(ImeMode.NoControl, control.ImeModeBase);
        Assert.False(control.IsAccessible);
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
        Assert.Equal(Size.Empty, control.PreferredSize);
        Assert.Equal("Microsoft\u00AE .NET", control.ProductName);
        Assert.False(control.RecreatingHandle);
        Assert.Null(control.Region);
        Assert.False(control.ResizeRedraw);
        Assert.Equal(0, control.Right);
        Assert.Equal(RightToLeft.No, control.RightToLeft);
        Assert.True(control.ShowFocusCues);
        Assert.True(control.ShowKeyboardCues);
        Assert.Null(control.Site);
        Assert.Equal(Size.Empty, control.Size);
        Assert.Equal(0, control.TabIndex);
        Assert.True(control.TabStop);
        Assert.Empty(control.Text);
        Assert.Equal(0, control.Top);
        Assert.Null(control.TopLevelControl);
        Assert.False(control.UseWaitCursor);
        Assert.True(control.Visible);
        Assert.NotNull(control.VerticalScroll);
        Assert.Same(control.VerticalScroll, control.VerticalScroll);
        Assert.False(control.VScroll);
        Assert.Equal(0, control.Width);

        Assert.False(control.IsHandleCreated);
    }

    [WinFormsFact]
    public void ContainerControl_CreateParams_GetDefault_ReturnsExpected()
    {
        using SubContainerControl control = new();
        CreateParams createParams = control.CreateParams;
        Assert.Null(createParams.Caption);
        Assert.Null(createParams.ClassName);
        Assert.Equal(0x8, createParams.ClassStyle);
        Assert.Equal(0x10000, createParams.ExStyle);
        Assert.Equal(0, createParams.Height);
        Assert.Equal(IntPtr.Zero, createParams.Parent);
        Assert.Null(createParams.Param);
        Assert.Equal(0x56010000, createParams.Style);
        Assert.Equal(0, createParams.Width);
        Assert.Equal(0, createParams.X);
        Assert.Equal(0, createParams.Y);
        Assert.Same(createParams, control.CreateParams);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsFact]
    public void ContainerControl_ActiveContainerControl_Set_GetReturnsExpected()
    {
        using ContainerControl control = new();
        using Control child = new();
        Control grandchild = new();
        control.Controls.Add(child);
        child.Controls.Add(grandchild);

        control.ActiveControl = child;
        Assert.Same(child, control.ActiveControl);

        // Set same.
        control.ActiveControl = child;
        Assert.Same(child, control.ActiveControl);

        // Set grandchild.
        control.ActiveControl = grandchild;
        Assert.Same(grandchild, control.ActiveControl);

        // Set null.
        control.ActiveControl = null;
        Assert.Null(control.ActiveControl);
    }

    [WinFormsFact]
    public void ContainerControl_ActiveContainerControl_SetInvalid_ThrowsArgumentException()
    {
        using ContainerControl control = new();
        Assert.Throws<ArgumentException>("value", () => control.ActiveControl = control);
        Assert.Throws<ArgumentException>("value", () => control.ActiveControl = new Control());
    }

    [WinFormsTheory]
    [CommonMemberData(typeof(CommonTestHelper), nameof(CommonTestHelper.GetSizeTheoryData), TestIncludeType.NoNegatives)]
    public void ContainerControl_AutoScaleDimensions_Set_GetReturnsExpected(Size value)
    {
        using ContainerControl control = new()
        {
            AutoScaleDimensions = value
        };
        Assert.Equal(value, control.AutoScaleDimensions);
        Assert.False(control.IsHandleCreated);

        // Set same.
        control.AutoScaleDimensions = value;
        Assert.Equal(value, control.AutoScaleDimensions);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsTheory]
    [CommonMemberData(typeof(CommonTestHelper), nameof(CommonTestHelper.GetSizeTheoryData), TestIncludeType.NoNegatives)]
    public void ContainerControl_AutoScaleDimensions_SetWithChildren_GetReturnsExpected(Size value)
    {
        using Control child = new();
        using ContainerControl control = new();
        control.Controls.Add(child);

        control.AutoScaleDimensions = value;
        Assert.Equal(value, control.AutoScaleDimensions);

        // Set same.
        control.AutoScaleDimensions = value;
        Assert.Equal(value, control.AutoScaleDimensions);
    }

    [WinFormsTheory]
    [CommonMemberData(typeof(CommonTestHelper), nameof(CommonTestHelper.GetSizeTheoryData), TestIncludeType.NoPositives)]
    public void ContainerControl_AutoScaleDimensions_SetInvalid_ThrowsArgumentOutOfRangeException(Size value)
    {
        using ContainerControl control = new();
        Assert.Throws<ArgumentOutOfRangeException>("value", () => control.AutoScaleDimensions = value);
    }

    [WinFormsTheory]
    [EnumData<AutoScaleMode>]
    public void ContainerControl_AutoScaleMode_Set_GetReturnsExpected(AutoScaleMode value)
    {
        using ContainerControl control = new()
        {
            AutoScaleMode = value
        };
        Assert.Equal(value, control.AutoScaleMode);
        Assert.False(control.IsHandleCreated);

        // Set same.
        control.AutoScaleMode = value;
        Assert.Equal(value, control.AutoScaleMode);
        Assert.False(control.IsHandleCreated);
    }

    public static IEnumerable<TheoryDataRow<AutoScaleMode, SizeF>> AutoScaleMode_SetWithCustomOldValue_TestData()
    {
        yield return new(AutoScaleMode.None, SizeF.Empty);
        yield return new(AutoScaleMode.Dpi, new SizeF(96, 96));
        yield return new(AutoScaleMode.Inherit, SizeF.Empty);
    }

    [WinFormsTheory]
    [MemberData(nameof(AutoScaleMode_SetWithCustomOldValue_TestData))]
    public void ContainerControl_AutoScaleMode_SetWithCustomOldValue_ResetsAutoScaleDimensions(AutoScaleMode value, SizeF expectedAutoScaleDimensions)
    {
        using ContainerControl control = new()
        {
            AutoScaleDimensions = new SizeF(1, 2),
            AutoScaleMode = AutoScaleMode.Font
        };

        control.AutoScaleMode = value;
        Assert.Equal(value, control.AutoScaleMode);
        Assert.Equal(expectedAutoScaleDimensions, control.AutoScaleDimensions);
        Assert.Equal(expectedAutoScaleDimensions, control.CurrentAutoScaleDimensions);
        Assert.False(control.IsHandleCreated);

        // Set same.
        control.AutoScaleMode = value;
        Assert.Equal(value, control.AutoScaleMode);
        Assert.Equal(expectedAutoScaleDimensions, control.AutoScaleDimensions);
        Assert.Equal(expectedAutoScaleDimensions, control.CurrentAutoScaleDimensions);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsTheory]
    [InvalidEnumData<AutoScaleMode>]
    public void ContainerControl_AutoScaleMode_SetInvalid_ThrowsInvalidEnumArgumentException(AutoScaleMode value)
    {
        using ContainerControl control = new();
        Assert.Throws<InvalidEnumArgumentException>("value", () => control.AutoScaleMode = value);
    }

    public static IEnumerable<TheoryDataRow<AutoValidate, AutoValidate>> AutoValidate_Set_TestData()
    {
        yield return new(AutoValidate.Disable, AutoValidate.Disable);
        yield return new(AutoValidate.EnablePreventFocusChange, AutoValidate.EnablePreventFocusChange);
        yield return new(AutoValidate.EnableAllowFocusChange, AutoValidate.EnableAllowFocusChange);
        yield return new(AutoValidate.Inherit, AutoValidate.EnablePreventFocusChange);
    }

    [WinFormsTheory]
    [MemberData(nameof(AutoValidate_Set_TestData))]
    public void UserControl_AutoValidate_Set_GetReturnsExpected(AutoValidate value, AutoValidate expected)
    {
        using ContainerControl control = new()
        {
            AutoValidate = value
        };
        Assert.Equal(expected, control.AutoValidate);
        Assert.False(control.IsHandleCreated);

        // Set same.
        control.AutoValidate = value;
        Assert.Equal(expected, control.AutoValidate);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsFact]
    public void ContainerControl_AutoValidate_SetWithHandler_CallsAutoValidateChanged()
    {
        using ContainerControl control = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };
        control.AutoValidateChanged += handler;

        // Set different.
        control.AutoValidate = AutoValidate.EnablePreventFocusChange;
        Assert.Equal(AutoValidate.EnablePreventFocusChange, control.AutoValidate);
        Assert.Equal(1, callCount);

        // Set same.
        control.AutoValidate = AutoValidate.EnablePreventFocusChange;
        Assert.Equal(AutoValidate.EnablePreventFocusChange, control.AutoValidate);
        Assert.Equal(1, callCount);

        // Set different.
        control.AutoValidate = AutoValidate.EnableAllowFocusChange;
        Assert.Equal(AutoValidate.EnableAllowFocusChange, control.AutoValidate);
        Assert.Equal(2, callCount);

        // Remove handler.
        control.AutoValidateChanged -= handler;
        control.AutoValidate = AutoValidate.Disable;
        Assert.False(control.AutoSize);
        Assert.Equal(2, callCount);
    }

    [WinFormsTheory]
    [InvalidEnumData<AutoValidate>]
    public void ContainerControl_AutoValidate_SetInvalidValue_ThrowsInvalidEnumArgumentException(AutoValidate value)
    {
        using ContainerControl control = new();
        Assert.Throws<InvalidEnumArgumentException>("value", () => control.AutoValidate = value);
    }

    [WinFormsFact]
    public void ContainerControl_BindingContext_Set_GetReturnsExpected()
    {
        BindingContext value = [];
        using ContainerControl control = new()
        {
            BindingContext = value
        };
        Assert.Same(value, control.BindingContext);
        Assert.False(control.IsHandleCreated);

        // Set same.
        control.BindingContext = value;
        Assert.Same(value, control.BindingContext);
        Assert.False(control.IsHandleCreated);

        // Set null.
        control.BindingContext = null;
        Assert.NotNull(control.BindingContext);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsFact]
    public void ContainerControl_BindingContext_SetWithHandler_CallsBindingContextChanged()
    {
        using ContainerControl control = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };
        control.BindingContextChanged += handler;

        // Set different.
        BindingContext value1 = [];
        control.BindingContext = value1;
        Assert.Same(value1, control.BindingContext);
        Assert.Equal(1, callCount);

        // Set same.
        control.BindingContext = value1;
        Assert.Same(value1, control.BindingContext);
        Assert.Equal(1, callCount);

        // Set different.
        BindingContext value2 = [];
        control.BindingContext = value2;
        Assert.Equal(value2, control.BindingContext);
        Assert.Equal(2, callCount);

        // Remove handler.
        BindingContext value3 = [];
        control.BindingContextChanged -= handler;
        control.BindingContext = value3;
        Assert.Same(value3, control.BindingContext);
        Assert.Equal(2, callCount);
    }

    [WinFormsTheory]
    [CommonMemberData(typeof(CommonTestHelperEx), nameof(CommonTestHelperEx.GetFontTheoryData))]
    public void ContainerControl_Font_Set_GetReturnsExpected(Font value)
    {
        using SubContainerControl control = new()
        {
            Font = value
        };
        Assert.Equal(value ?? Control.DefaultFont, control.Font);
        Assert.Equal(control.Font.Height, control.FontHeight);
        Assert.False(control.IsHandleCreated);

        // Set same.
        control.Font = value;
        Assert.Equal(value ?? Control.DefaultFont, control.Font);
        Assert.Equal(control.Font.Height, control.FontHeight);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsTheory]
    [CommonMemberData(typeof(CommonTestHelperEx), nameof(CommonTestHelperEx.GetFontTheoryData))]
    public void ContainerControl_Font_SetWithAutoScaleModeFont_GetReturnsExpected(Font value)
    {
        using SubContainerControl control = new()
        {
            AutoScaleMode = AutoScaleMode.Font
        };

        control.Font = value;
        Assert.Equal(value ?? Control.DefaultFont, control.Font);
        Assert.Equal(control.Font.Height, control.FontHeight);
        Assert.Equal(new Size(1, 1), control.AutoScaleFactor);
        Assert.False(control.IsHandleCreated);

        // Set same.
        control.Font = value;
        Assert.Equal(value ?? Control.DefaultFont, control.Font);
        Assert.Equal(control.Font.Height, control.FontHeight);
        Assert.Equal(new Size(1, 1), control.AutoScaleFactor);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsFact]
    public void ContainerControl_Font_SetWithHandler_CallsFontChanged()
    {
        using ContainerControl control = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };
        control.FontChanged += handler;

        // Set different.
        using Font font1 = new("Arial", 8.25f);
        control.Font = font1;
        Assert.Same(font1, control.Font);
        Assert.Equal(1, callCount);

        // Set same.
        control.Font = font1;
        Assert.Same(font1, control.Font);
        Assert.Equal(1, callCount);

        // Set different.
        using var font2 = SystemFonts.DialogFont;
        control.Font = font2;
        Assert.Same(font2, control.Font);
        Assert.Equal(2, callCount);

        // Set null.
        control.Font = null;
        Assert.Equal(Control.DefaultFont, control.Font);
        Assert.Equal(3, callCount);

        // Remove handler.
        control.FontChanged -= handler;
        control.Font = font1;
        Assert.Same(font1, control.Font);
        Assert.Equal(3, callCount);
    }

    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ContainerControl_Font_Set_ScalesInheritingContainers(bool nested, bool explicitFont)
    {
        using Font font = new(Control.DefaultFont.FontFamily, Control.DefaultFont.Size * 2);
        using ContainerControl parent = new()
        {
            AutoScaleMode = AutoScaleMode.Font
        };
        using ContainerControl container = new();
        if (explicitFont)
        {
            container.Font = Control.DefaultFont;
        }

        using ContainerControl child = new()
        {
            Bounds = new Rectangle(40, 50, 100, 80)
        };
        if (explicitFont && !nested)
        {
            child.Font = Control.DefaultFont;
        }

        using ContainerControl sibling = new()
        {
            Bounds = child.Bounds
        };
        parent.Controls.Add(container);
        (nested ? container.Controls : parent.Controls).Add(child);
        parent.Controls.Add(sibling);
        Assert.NotEqual(IntPtr.Zero, parent.Handle);
        Assert.NotEqual(IntPtr.Zero, container.Handle);
        Assert.NotEqual(IntPtr.Zero, child.Handle);
        Assert.NotEqual(IntPtr.Zero, sibling.Handle);
        parent.PerformAutoScale();
        SizeF dimensions = parent.CurrentAutoScaleDimensions;
        Rectangle bounds = child.Bounds;

        parent.Font = font;

        SizeF factor = ContainerControl.GetCurrentAutoScaleFactor(parent.CurrentAutoScaleDimensions, dimensions);
        Rectangle expected = new(
            (int)Math.Round(bounds.X * factor.Width),
            (int)Math.Round(bounds.Y * factor.Height),
            (int)Math.Round(bounds.Width * factor.Width),
            (int)Math.Round(bounds.Height * factor.Height));
        child.Bounds.Should().Be(expected);
        sibling.Bounds.Should().Be(expected);

        child.Font = Control.DefaultFont;
        child.Bounds.Should().Be(expected);
        child.ResetFont();
        child.Bounds.Should().Be(expected);
    }

    [Theory]
    [InlineData(AutoScaleMode.Font, false)]
    [InlineData(AutoScaleMode.Font, true)]
    [InlineData(AutoScaleMode.Dpi, false)]
    [InlineData(AutoScaleMode.Dpi, true)]
    public void ContainerControl_DpiChanged_ScalesNestedContainersOnce(AutoScaleMode autoScaleMode, bool explicitFont)
    {
        // DPI awareness must be set before any windows are created, without changing the test host's mode.
        using RemoteInvokeHandle handle = RemoteExecutor.Invoke((mode, fontSet) =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2).Should().BeTrue();
            ScaleHelper.IsThreadPerMonitorV2Aware.Should().BeTrue();
            bool hasExplicitFont = bool.Parse(fontSet);
            using SubContainerControl parent = new()
            {
                AutoScaleMode = Enum.Parse<AutoScaleMode>(mode),
                Font = Control.DefaultFont
            };
            using SubContainerControl child = new()
            {
                Bounds = new Rectangle(40, 50, 100, 80)
            };
            if (hasExplicitFont)
            {
                child.Font = Control.DefaultFont;
            }

            using SubContainerControl grandchild = new()
            {
                Bounds = new Rectangle(20, 30, 40, 50)
            };
            parent.Controls.Add(child);
            child.Controls.Add(grandchild);
            Assert.NotEqual(IntPtr.Zero, parent.Handle);
            Assert.NotEqual(IntPtr.Zero, child.Handle);
            Assert.NotEqual(IntPtr.Zero, grandchild.Handle);
            parent.PerformAutoScale();
            SizeF dimensions = parent.CurrentAutoScaleDimensions;
            Rectangle childBounds = child.Bounds;
            Rectangle grandchildBounds = grandchild.Bounds;
            int childFontChanged = 0;
            int grandchildFontChanged = 0;
            child.FontChanged += (_, _) => childFontChanged++;
            grandchild.FontChanged += (_, _) => grandchildFontChanged++;
            int newDpi = parent.DeviceDpi * 2;

            Message grandchildMessage = Message.Create(grandchild.Handle, (int)PInvokeCore.WM_DPICHANGED_BEFOREPARENT, newDpi, 0);
            grandchild.WndProc(ref grandchildMessage);
            Message childMessage = Message.Create(child.Handle, (int)PInvokeCore.WM_DPICHANGED_BEFOREPARENT, newDpi, 0);
            child.WndProc(ref childMessage);

            child.IsDpiChangeScalingRequired.Should().Be(hasExplicitFont);
            child.Bounds.Should().Be(childBounds);
            grandchild.Bounds.Should().Be(grandchildBounds);
            childFontChanged.Should().Be(0);
            grandchildFontChanged.Should().Be(0);

            Message parentMessage = Message.Create(parent.Handle, (int)PInvokeCore.WM_DPICHANGED_BEFOREPARENT, newDpi, 0);
            parent.WndProc(ref parentMessage);

            SizeF factor = ContainerControl.GetCurrentAutoScaleFactor(parent.CurrentAutoScaleDimensions, dimensions);
            factor.Width.Should().BeGreaterThan(1);
            factor.Height.Should().BeGreaterThan(1);
            child.Bounds.Should().Be(new Rectangle(
                (int)Math.Round(childBounds.X * factor.Width),
                (int)Math.Round(childBounds.Y * factor.Height),
                (int)Math.Round(childBounds.Width * factor.Width),
                (int)Math.Round(childBounds.Height * factor.Height)));
            grandchild.Bounds.Should().Be(new Rectangle(
                (int)Math.Round(grandchildBounds.X * factor.Width),
                (int)Math.Round(grandchildBounds.Y * factor.Height),
                (int)Math.Round(grandchildBounds.Width * factor.Width),
                (int)Math.Round(grandchildBounds.Height * factor.Height)));
            childFontChanged.Should().Be(1);
            grandchildFontChanged.Should().Be(1);
            child.IsDpiChangeScalingRequired.Should().BeFalse();
            parent._currentAutoScaleFactor.Should().Be(new SizeF(1, 1));
            child._currentAutoScaleFactor.Should().Be(new SizeF(1, 1));
        }, autoScaleMode.ToString(), explicitFont.ToString());

        handle.ExitCode.Should().Be(RemoteExecutor.SuccessExitCode);
    }

    [WinFormsTheory]
    [InlineData(AutoScaleMode.Font, false)]
    [InlineData(AutoScaleMode.Font, true)]
    [InlineData(AutoScaleMode.Dpi, false)]
    [InlineData(AutoScaleMode.Dpi, true)]
    public void ContainerControl_ResumeLayout_ScalesNestedContainersOnce(AutoScaleMode autoScaleMode, bool performLayout)
    {
        using SubContainerControl parent = new()
        {
            AutoScaleMode = autoScaleMode
        };
        using ContainerControl child = new()
        {
            Font = Control.DefaultFont,
            Bounds = new Rectangle(40, 50, 100, 80)
        };
        using ContainerControl grandchild = new()
        {
            Bounds = new Rectangle(20, 30, 40, 50)
        };
        parent.Controls.Add(child);
        child.Controls.Add(grandchild);
        Assert.NotEqual(IntPtr.Zero, parent.Handle);
        Assert.NotEqual(IntPtr.Zero, child.Handle);
        Assert.NotEqual(IntPtr.Zero, grandchild.Handle);
        parent.SuspendLayout();
        SizeF dimensions = parent.CurrentAutoScaleDimensions;
        parent.AutoScaleDimensions = new SizeF(dimensions.Width / 2, dimensions.Height / 2);

        parent.AutoScaleFactor.Should().Be(new SizeF(2, 2));
        parent._currentAutoScaleFactor.Should().Be(new SizeF(1, 1));
        child.Bounds.Should().Be(new Rectangle(40, 50, 100, 80));
        grandchild.Bounds.Should().Be(new Rectangle(20, 30, 40, 50));

        parent.ResumeLayout(performLayout);

        child.Bounds.Should().Be(new Rectangle(80, 100, 200, 160));
        grandchild.Bounds.Should().Be(new Rectangle(40, 60, 80, 100));
        parent.AutoScaleDimensions.Should().Be(dimensions);
        parent._currentAutoScaleFactor.Should().Be(new SizeF(1, 1));

        using Font childFont = new(Control.DefaultFont, FontStyle.Bold);
        child.Font = childFont;
        child.Bounds.Should().Be(new Rectangle(80, 100, 200, 160));
        grandchild.Bounds.Should().Be(new Rectangle(40, 60, 80, 100));
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ContainerControl_Font_Set_ScalesNonContainerChildren(bool explicitFont)
    {
        using Font font = new(Control.DefaultFont.FontFamily, Control.DefaultFont.Size * 2);
        using ContainerControl parent = new()
        {
            AutoScaleMode = AutoScaleMode.Font
        };
        using Label label = new();
        using TextBox textBox = new() { AutoSize = false, BorderStyle = BorderStyle.None };
        using Panel panel = new();
        Control[] controls = [label, textBox, panel];
        foreach (Control control in controls)
        {
            if (explicitFont)
            {
                control.Font = Control.DefaultFont;
            }

            control.Bounds = new Rectangle(40, 50, 100, 80);
            parent.Controls.Add(control);
            Assert.NotEqual(IntPtr.Zero, control.Handle);
        }

        using ContainerControl nested = new()
        {
            Bounds = new Rectangle(40, 50, 100, 80)
        };
        panel.Controls.Add(nested);
        Assert.NotEqual(IntPtr.Zero, parent.Handle);
        Assert.NotEqual(IntPtr.Zero, nested.Handle);
        parent.PerformAutoScale();
        SizeF dimensions = parent.CurrentAutoScaleDimensions;
        Rectangle bounds = nested.Bounds;

        parent.Font = font;

        SizeF factor = ContainerControl.GetCurrentAutoScaleFactor(parent.CurrentAutoScaleDimensions, dimensions);
        Rectangle expected = new(
            (int)Math.Round(bounds.X * factor.Width),
            (int)Math.Round(bounds.Y * factor.Height),
            (int)Math.Round(bounds.Width * factor.Width),
            (int)Math.Round(bounds.Height * factor.Height));
        foreach (Control control in controls)
        {
            control.Bounds.Should().Be(expected);
            control.Font.Should().BeSameAs(explicitFont ? Control.DefaultFont : font);
        }

        nested.Bounds.Should().Be(expected);

        parent.ResetFont();

        foreach (Control control in controls)
        {
            control.Bounds.Should().Be(bounds);
        }

        nested.Bounds.Should().Be(bounds);
    }

    [WinFormsFact]
    public void ContainerControl_GetAutoSizeMode_Invoke_ReturnsExpected()
    {
        using SubContainerControl control = new();
        Assert.Equal(AutoSizeMode.GrowOnly, control.GetAutoSizeMode());
    }

    [WinFormsTheory]
    [InlineData(0, true)]
    [InlineData(SubContainerControl.ScrollStateAutoScrolling, false)]
    [InlineData(SubContainerControl.ScrollStateFullDrag, false)]
    [InlineData(SubContainerControl.ScrollStateHScrollVisible, false)]
    [InlineData(SubContainerControl.ScrollStateUserHasScrolled, false)]
    [InlineData(SubContainerControl.ScrollStateVScrollVisible, false)]
    [InlineData(int.MaxValue, false)]
    [InlineData((-1), false)]
    public void ContainerControl_GetScrollState_Invoke_ReturnsExpected(int bit, bool expected)
    {
        using SubContainerControl control = new();
        Assert.Equal(expected, control.GetScrollState(bit));
    }

    [WinFormsTheory]
    [InlineData(ControlStyles.ContainerControl, true)]
    [InlineData(ControlStyles.UserPaint, true)]
    [InlineData(ControlStyles.Opaque, false)]
    [InlineData(ControlStyles.ResizeRedraw, false)]
    [InlineData(ControlStyles.FixedWidth, false)]
    [InlineData(ControlStyles.FixedHeight, false)]
    [InlineData(ControlStyles.StandardClick, true)]
    [InlineData(ControlStyles.Selectable, true)]
    [InlineData(ControlStyles.UserMouse, false)]
    [InlineData(ControlStyles.SupportsTransparentBackColor, false)]
    [InlineData(ControlStyles.StandardDoubleClick, true)]
    [InlineData(ControlStyles.AllPaintingInWmPaint, false)]
    [InlineData(ControlStyles.CacheText, false)]
    [InlineData(ControlStyles.EnableNotifyMessage, false)]
    [InlineData(ControlStyles.DoubleBuffer, false)]
    [InlineData(ControlStyles.OptimizedDoubleBuffer, false)]
    [InlineData(ControlStyles.UseTextForAccessibility, true)]
    [InlineData((ControlStyles)0, true)]
    [InlineData((ControlStyles)int.MaxValue, false)]
    [InlineData((ControlStyles)(-1), false)]
    public void ContainerControl_GetStyle_Invoke_ReturnsExpected(ControlStyles flag, bool expected)
    {
        using SubContainerControl control = new();
        Assert.Equal(expected, control.GetStyle(flag));

        // Call again to test caching.
        Assert.Equal(expected, control.GetStyle(flag));
    }

    [WinFormsFact]
    public void ContainerControl_GetTopLevel_Invoke_ReturnsExpected()
    {
        using SubContainerControl control = new();
        Assert.False(control.GetTopLevel());
    }

    [WinFormsTheory]
    [EnumData<AutoScaleMode>]
    public void PerformAutoScale_InvokeWithoutChildren_Success(AutoScaleMode autoScaleMode)
    {
        using SubContainerControl control = new()
        {
            AutoScaleMode = autoScaleMode
        };
        control.PerformAutoScale();
    }

    [WinFormsTheory]
    [EnumData<AutoScaleMode>]
    public void PerformAutoScale_InvokeWithChildren_Success(AutoScaleMode autoScaleMode)
    {
        using Control child = new();
        using SubContainerControl control = new()
        {
            AutoScaleMode = autoScaleMode
        };
        control.Controls.Add(child);
        control.PerformAutoScale();
    }

    [WinFormsTheory]
    [InlineData(false, true, 1F, false)]
    [InlineData(false, true, 3F, false)]
    [InlineData(true, true, 1F, false)]
    [InlineData(true, true, 3F, false)]
    [InlineData(false, false, 3F, false)]
    [InlineData(true, false, 3F, false)]
    [InlineData(false, true, 1F, true)]
    [InlineData(false, true, 3F, true)]
    [InlineData(true, true, 1F, true)]
    [InlineData(true, true, 3F, true)]
    [InlineData(false, false, 3F, true)]
    [InlineData(true, false, 3F, true)]
    public void ContainerControl_DpiScaling_GroupBoxChildHasExpectedSize(
        bool radioButton, bool autoSize, float designScale, bool performLayout)
    {
        using Form form = new();
        using GroupBox group = new();
        using ButtonBase child = radioButton ? new RadioButton() : new CheckBox();

        form.SuspendLayout();
        group.SuspendLayout();

        group.Size = new Size(600, 300);
        group.Controls.Add(child);
        child.AutoSize = autoSize;
        child.Text = "Option";
        child.Location = new Point(72, 96);
        child.Size = new Size(235, 52);
        form.Controls.Add(group);

        form.AutoScaleMode = AutoScaleMode.Dpi;
        SizeF current = form.CurrentAutoScaleDimensions;
        form.AutoScaleDimensions = new SizeF(
            current.Width * designScale,
            current.Height * designScale);

        group.ResumeLayout(performLayout);
        if (!performLayout)
        {
            group.PerformLayout();
        }

        form.ResumeLayout(false);

        Size expected = autoSize
            ? child.PreferredSize
            : new Size(
                (int)Math.Round(235F / designScale),
                (int)Math.Round(52F / designScale));

        Assert.Equal(expected, child.Size);
        Assert.False(form.IsHandleCreated);
        Assert.False(group.IsHandleCreated);
        Assert.False(child.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(false, AutoScaleMode.None, 1F, false)]
    [InlineData(true, AutoScaleMode.None, 1F, false)]
    [InlineData(false, AutoScaleMode.Inherit, 3F, false)]
    [InlineData(true, AutoScaleMode.Inherit, 3F, false)]
    [InlineData(false, AutoScaleMode.Font, 2F, false)]
    [InlineData(true, AutoScaleMode.Font, 2F, false)]
    [InlineData(false, AutoScaleMode.Dpi, 2F, false)]
    [InlineData(true, AutoScaleMode.Dpi, 2F, false)]
    [InlineData(false, AutoScaleMode.None, 1F, true)]
    [InlineData(true, AutoScaleMode.None, 1F, true)]
    [InlineData(false, AutoScaleMode.Inherit, 3F, true)]
    [InlineData(true, AutoScaleMode.Inherit, 3F, true)]
    [InlineData(false, AutoScaleMode.Dpi, 2F, true)]
    [InlineData(true, AutoScaleMode.Dpi, 2F, true)]
    public void ContainerControl_DpiScaling_NestedGroupBoxRespectsAutoScaleMode(
        bool radioButton, AutoScaleMode autoScaleMode, float expectedScale, bool performLayout)
    {
        using Form form = new();
        using UserControl container = new();
        using Panel panel = new();
        using GroupBox group = new();
        using ButtonBase child = radioButton ? new RadioButton() : new CheckBox();

        form.SuspendLayout();
        container.SuspendLayout();
        panel.SuspendLayout();
        group.SuspendLayout();

        container.Size = new Size(1800, 900);
        panel.Size = new Size(1200, 600);
        group.Bounds = new Rectangle(72, 96, 600, 300);
        child.AutoSize = true;
        child.Text = "Option";
        child.Location = new Point(72, 96);
        child.Size = new Size(235, 52);
        group.Controls.Add(child);
        panel.Controls.Add(group);
        container.Controls.Add(panel);
        form.Controls.Add(container);

        container.AutoScaleMode = autoScaleMode;
        if (autoScaleMode is AutoScaleMode.Font or AutoScaleMode.Dpi)
        {
            SizeF containerDimensions = container.CurrentAutoScaleDimensions;
            container.AutoScaleDimensions = new SizeF(
                containerDimensions.Width * 2F,
                containerDimensions.Height * 2F);
        }

        form.AutoScaleMode = AutoScaleMode.Dpi;
        SizeF formDimensions = form.CurrentAutoScaleDimensions;
        form.AutoScaleDimensions = new SizeF(formDimensions.Width * 3F, formDimensions.Height * 3F);

        group.ResumeLayout(performLayout);

        Rectangle expectedBounds = new(
            (int)(72F / expectedScale),
            (int)(96F / expectedScale),
            (int)(600F / expectedScale),
            (int)(300F / expectedScale));
        Point expectedLocation = new((int)(72F / expectedScale), (int)(96F / expectedScale));
        Assert.Equal(expectedBounds, group.Bounds);
        Assert.Equal(expectedLocation, child.Location);

        if (!performLayout)
        {
            group.PerformLayout();
        }

        panel.ResumeLayout(false);
        container.ResumeLayout(false);
        form.ResumeLayout(false);

        Assert.Equal(expectedBounds, group.Bounds);
        Assert.Equal(expectedLocation, child.Location);
        Assert.Equal(child.PreferredSize, child.Size);
    }

    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void ContainerControl_DpiScaling_GroupBoxNestedInPanelHasExpectedSize(bool radioButton, bool performLayout)
    {
        using Form form = new();
        using Panel panel = new();
        using GroupBox group = new();
        using ButtonBase child = radioButton ? new RadioButton() : new CheckBox();

        form.SuspendLayout();
        panel.SuspendLayout();
        group.SuspendLayout();

        panel.Size = new Size(1200, 600);
        group.Size = new Size(600, 300);
        child.AutoSize = true;
        child.Text = "Option";
        child.Location = new Point(72, 96);
        child.Size = new Size(235, 52);
        group.Controls.Add(child);
        panel.Controls.Add(group);
        form.Controls.Add(panel);

        form.AutoScaleMode = AutoScaleMode.Dpi;
        SizeF current = form.CurrentAutoScaleDimensions;
        form.AutoScaleDimensions = new SizeF(current.Width * 3F, current.Height * 3F);

        group.ResumeLayout(performLayout);

        Assert.Equal(new Size(200, 100), group.Size);
        Assert.Equal(new Point(24, 32), child.Location);

        if (!performLayout)
        {
            group.PerformLayout();
        }

        int groupLayouts = 0;
        group.Layout += (_, _) => groupLayouts++;
        panel.ResumeLayout(false);
        Assert.Equal(0, groupLayouts);
        form.ResumeLayout(false);

        Assert.Equal(child.PreferredSize, child.Size);
    }

    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ContainerControl_DpiScaling_PanelResumePreservesNestedContainerFactor(bool withSibling, bool performLayout)
    {
        using Form form = new();
        using Panel panel = new() { Size = new Size(1800, 900) };
        using UserControl container = new() { Size = new Size(1200, 600) };
        using GroupBox group = new() { Size = new Size(600, 300) };
        using CheckBox child = new() { AutoSize = true, Text = "Option", Location = new Point(72, 96) };
        using CheckBox sibling = new() { AutoSize = true, Text = "Sibling", Location = new Point(72, 96) };

        form.SuspendLayout();
        panel.SuspendLayout();
        container.SuspendLayout();
        group.SuspendLayout();
        form.Controls.Add(panel);
        panel.Controls.Add(container);
        container.Controls.Add(group);
        group.Controls.Add(child);
        if (withSibling)
        {
            panel.Controls.Add(sibling);
        }

        container.AutoScaleMode = AutoScaleMode.Dpi;
        SizeF containerDimensions = container.CurrentAutoScaleDimensions;
        container.AutoScaleDimensions = new SizeF(containerDimensions.Width * 2F, containerDimensions.Height * 2F);
        form.AutoScaleMode = AutoScaleMode.Dpi;
        SizeF formDimensions = form.CurrentAutoScaleDimensions;
        form.AutoScaleDimensions = new SizeF(formDimensions.Width * 3F, formDimensions.Height * 3F);

        panel.ResumeLayout(performLayout);

        Assert.Equal(new Point(72, 96), child.Location);
        if (withSibling)
        {
            Assert.Equal(new Point(24, 32), sibling.Location);
        }

        container.ResumeLayout(false);
        group.ResumeLayout(true);
        form.ResumeLayout(false);

        Assert.Equal(new Point(36, 48), child.Location);
        Assert.Equal(child.PreferredSize, child.Size);
    }

    [WinFormsFact]
    public void ContainerControl_DpiScaling_PanelResumeDoesNotLayOutAlreadyScaledSiblingGroup()
    {
        using Form form = new();
        using Panel panel = new();
        using GroupBox group = new();
        using GroupBox pendingGroup = new();
        using CheckBox child = new() { AutoSize = true, Text = "Option", Location = new Point(72, 96) };
        using CheckBox pendingChild = new() { AutoSize = true, Text = "Pending", Location = new Point(72, 96) };

        form.SuspendLayout();
        panel.SuspendLayout();
        group.SuspendLayout();
        pendingGroup.SuspendLayout();
        form.Controls.Add(panel);
        panel.Controls.Add(group);
        panel.Controls.Add(pendingGroup);
        group.Controls.Add(child);
        pendingGroup.Controls.Add(pendingChild);
        form.AutoScaleMode = AutoScaleMode.Dpi;
        SizeF current = form.CurrentAutoScaleDimensions;
        form.AutoScaleDimensions = new SizeF(current.Width * 3F, current.Height * 3F);
        group.ResumeLayout(true);
        Assert.Equal(new Point(24, 32), child.Location);
        Assert.Equal(new Point(72, 96), pendingChild.Location);

        int groupLayouts = 0;
        group.Layout += (_, _) => groupLayouts++;
        panel.ResumeLayout(false);

        Assert.Equal(0, groupLayouts);
        Assert.Equal(new Point(24, 32), pendingChild.Location);
    }

    [WinFormsTheory]
    [InlineData(false, 2F)]
    [InlineData(true, 2F)]
    [InlineData(false, 1F / 3F)]
    [InlineData(true, 1F / 3F)]
    public void ContainerControl_DpiScaling_PerformAutoScaleAfterEarlyResumeScalesBoundsOnce(bool radioButton, float factor)
    {
        using Form form = new();
        using GroupBox group = new() { Bounds = new Rectangle(72, 96, 300, 240) };
        using ButtonBase button = radioButton ? new RadioButton() : new CheckBox();
        form.SuspendLayout();
        group.SuspendLayout();
        form.Controls.Add(group);
        group.Controls.Add(button);
        button.AutoSize = true;
        button.Text = "Option";
        button.Location = new Point(72, 96);
        form.AutoScaleMode = AutoScaleMode.Dpi;
        SizeF dpi = form.CurrentAutoScaleDimensions;
        form.AutoScaleDimensions = new SizeF(dpi.Width / factor, dpi.Height / factor);
        group.ResumeLayout(true);
        Rectangle scaledGroup = group.Bounds;
        int scaledButtonLeft = button.Left;
        Assert.Equal((int)Math.Round(72 * factor), scaledButtonLeft);

        form.PerformAutoScale();
        Assert.Equal(scaledGroup, group.Bounds);
        Assert.Equal(scaledButtonLeft, button.Left);
        form.ResumeLayout(true);
        Assert.Equal(scaledGroup, group.Bounds);
        Assert.Equal(scaledButtonLeft, button.Left);

        form.SuspendLayout();
        form.AutoScaleDimensions = new SizeF(dpi.Width / 2F, dpi.Height / 2F);
        form.PerformAutoScale();
        Assert.Equal(scaledButtonLeft * 2, button.Left);
        form.ResumeLayout(true);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ContainerControl_DpiScaling_PerformAutoScalePreservesNewAndUnconsumedBounds(bool changeAfterEarlyScaling)
    {
        using Form form = new();
        using GroupBox group = new() { Bounds = new Rectangle(72, 96, 300, 240) };
        using CheckBox button = new() { AutoSize = true, Text = "Option", Location = new Point(72, 96) };
        form.SuspendLayout();
        group.SuspendLayout();
        form.Controls.Add(group);
        group.Controls.Add(button);
        form.AutoScaleMode = AutoScaleMode.Dpi;
        SizeF dpi = form.CurrentAutoScaleDimensions;
        form.AutoScaleDimensions = new SizeF(dpi.Width / 2F, dpi.Height / 2F);
        if (!changeAfterEarlyScaling)
        {
            group.RequiredScaling = BoundsSpecified.Location;
        }

        group.ResumeLayout(true);
        if (changeAfterEarlyScaling)
        {
            group.Left = 72;
        }

        form.PerformAutoScale();
        Assert.Equal(new Rectangle(144, 192, 600, 480), group.Bounds);
        Assert.Equal(144, button.Left);
        form.ResumeLayout(true);
    }

    [WinFormsFact]
    public void ContainerControl_DpiScaling_EarlyScaledBoundsCanScaleForAnotherForm()
    {
        using Form form = new();
        using Form replacement = new();
        using GroupBox group = new() { Bounds = new Rectangle(72, 96, 300, 240) };
        using CheckBox button = new() { AutoSize = true, Text = "Option", Location = new Point(72, 96) };
        form.SuspendLayout();
        replacement.SuspendLayout();
        group.SuspendLayout();
        form.Controls.Add(group);
        group.Controls.Add(button);
        form.AutoScaleMode = AutoScaleMode.Dpi;
        SizeF dpi = form.CurrentAutoScaleDimensions;
        form.AutoScaleDimensions = new SizeF(dpi.Width / 2F, dpi.Height / 2F);
        group.ResumeLayout(true);
        Assert.Equal(144, button.Left);

        replacement.Controls.Add(group);
        replacement.AutoScaleMode = AutoScaleMode.Dpi;
        replacement.AutoScaleDimensions = new SizeF(dpi.Width / 2F, dpi.Height / 2F);
        replacement.PerformAutoScale();
        Assert.Equal(288, button.Left);
        replacement.ResumeLayout(true);
        form.ResumeLayout(true);
    }

    [WinFormsTheory]
    [InlineData(false, null)]
    [InlineData(true, null)]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void ContainerControl_DpiScaling_PolicyCallbackUsesOnlyReachableButtons(bool fromForm, bool? scaleSecondButton)
    {
        using ScaleChildrenForm form = new();
        using ScaleChildrenPanel panel = new() { Bounds = new Rectangle(72, 96, 300, 240) };
        using UserControl independent = new() { AutoScaleMode = AutoScaleMode.Dpi };
        using CheckBox button = new() { AutoSize = true, Text = "Option", Location = new Point(72, 96) };
        using Label label = new() { Text = "Label", Location = new Point(72, 96) };
        using Panel nested = scaleSecondButton is true ? new Panel() : new NonScalingPanel();
        using CheckBox second = new() { AutoSize = true, Text = "Second", Location = new Point(72, 96) };
        form.SuspendLayout();
        panel.SuspendLayout();
        independent.SuspendLayout();
        nested.SuspendLayout();
        form.Controls.Add(panel);
        form.Controls.Add(independent);
        panel.Controls.Add(button);
        panel.Controls.Add(label);
        if (scaleSecondButton is not null)
        {
            panel.Controls.Add(nested);
            nested.Controls.Add(second);
        }

        form.AutoScaleMode = AutoScaleMode.Dpi;
        SizeF dpi = form.CurrentAutoScaleDimensions;
        form.AutoScaleDimensions = new SizeF(dpi.Width * 3F, dpi.Height * 3F);

        void MoveButton()
        {
            form.QueryScaleChildren = null;
            panel.QueryScaleChildren = null;
            independent.Controls.Add(button);
        }

        if (fromForm)
        {
            form.QueryScaleChildren = MoveButton;
        }
        else
        {
            panel.QueryScaleChildren = MoveButton;
        }

        panel.ResumeLayout(false);
        Assert.Same(independent, button.Parent);
        Point expectedLocation = scaleSecondButton is true ? new(24, 32) : new(72, 96);
        Rectangle expectedBounds = scaleSecondButton is true ? new(24, 32, 100, 80) : new(72, 96, 300, 240);
        Assert.Equal(expectedLocation, label.Location);
        Assert.Equal(expectedBounds, panel.Bounds);
        Assert.Equal(expectedLocation, second.Location);
        form.ResumeLayout(false);
        Assert.Equal(new Point(24, 32), label.Location);
        Assert.Equal(new Rectangle(24, 32, 100, 80), panel.Bounds);
        Assert.Equal(expectedLocation, second.Location);
    }

    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ContainerControl_DpiScaling_EarlyGroupBoxResumePreservesScaledAnchors(bool performLayout, bool radioButton)
    {
        RemoteExecutor.Invoke(static (layout, radio) =>
        {
            using AnchorLayoutV2Scope scope = new(true);
            Assert.True(Application.SetHighDpiMode(HighDpiMode.PerMonitorV2));
            Assert.True(ScaleHelper.IsThreadPerMonitorV2Aware);

            using Form form = new() { AutoScaleMode = AutoScaleMode.Dpi, ClientSize = new(500, 400) };
            using Panel panel = new() { Size = new(400, 300) };
            using GroupBox group = new()
            {
                Bounds = new(240, 180, 120, 80),
                Anchor = AnchorStyles.Right | AnchorStyles.Bottom
            };
            using ButtonBase button = bool.Parse(radio) ? new RadioButton() : new CheckBox();
            button.AutoSize = true;
            button.Text = "Option";
            button.Location = new(8, 20);

            form.Controls.Add(panel);
            panel.Controls.Add(group);
            group.Controls.Add(button);
            form.PerformLayout();
            panel.PerformLayout();
            group.PerformLayout();
            int scaledButtonLeft = button.Left * 2;

            form.SuspendLayout();
            panel.SuspendLayout();
            group.SuspendLayout();
            SizeF dpi = form.CurrentAutoScaleDimensions;
            form.AutoScaleDimensions = new(dpi.Width / 2, dpi.Height / 2);

            group.ResumeLayout(bool.Parse(layout));
            Assert.Equal(scaledButtonLeft, button.Left);
            Assert.Equal(new Size(400, 300), panel.Size);

            form.ResumeLayout(true);
            panel.ResumeLayout(true);
            panel.PerformLayout();

            Assert.Equal(new Size(800, 600), panel.Size);
            Assert.Equal(new Rectangle(480, 360, 240, 160), group.Bounds);
            Assert.Equal(scaledButtonLeft, button.Left);
        }, performLayout.ToString(), radioButton.ToString()).Dispose();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ContainerControl_DpiScaling_EarlyScaledContainerCanBeDetachedOrReparented(bool reparent)
    {
        RemoteExecutor.Invoke(static moveToNewParent =>
        {
            using AnchorLayoutV2Scope scope = new(true);
            Assert.True(Application.SetHighDpiMode(HighDpiMode.PerMonitorV2));
            using Form form = new() { AutoScaleMode = AutoScaleMode.Dpi };
            using Panel panel = new() { Size = new(400, 300) };
            using UserControl container = new()
            {
                AutoScaleMode = AutoScaleMode.Inherit,
                Bounds = new(240, 180, 120, 80),
                Anchor = AnchorStyles.Right | AnchorStyles.Bottom
            };
            using CheckBox button = new() { AutoSize = true, Text = "Option", Location = new(24, 30) };
            form.Controls.Add(panel);
            panel.Controls.Add(container);
            container.Controls.Add(button);
            form.PerformLayout();
            panel.PerformLayout();
            container.PerformLayout();
            form.SuspendLayout();
            panel.SuspendLayout();
            container.SuspendLayout();
            SizeF dpi = form.CurrentAutoScaleDimensions;
            form.AutoScaleDimensions = new(dpi.Width / 2, dpi.Height / 2);
            container.ResumeLayout(false);
            Assert.Equal(new Size(240, 160), container.Size);

            panel.Controls.Remove(container);
            using Panel newParent = new() { Size = new(700, 500) };
            if (bool.Parse(moveToNewParent))
            {
                newParent.Controls.Add(container);
                Rectangle bounds = container.Bounds;
                newParent.Size = new(740, 540);
                Assert.Equal(new Rectangle(bounds.X + 40, bounds.Y + 40, bounds.Width, bounds.Height), container.Bounds);
            }
            else
            {
                container.AutoScaleMode = AutoScaleMode.Dpi;
                dpi = container.CurrentAutoScaleDimensions;
                container.AutoScaleDimensions = new(dpi.Width / 2, dpi.Height / 2);
                container.PerformAutoScale();
                Assert.Equal(new Size(240, 160), container.Size);
            }
        }, reparent.ToString()).Dispose();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ContainerControl_DpiScaling_EarlyResumeMatchesParentFirstAnchoring(bool useV2, bool performLayout)
    {
        RemoteExecutor.Invoke(static (v2, layout) =>
        {
            using AnchorLayoutV2Scope scope = new(bool.Parse(v2));
            Assert.True(Application.SetHighDpiMode(HighDpiMode.PerMonitorV2));
            Assert.True(ScaleHelper.IsThreadPerMonitorV2Aware);

            foreach (float factor in new[] { 0.5F, 2F })
            {
                foreach (AnchorStyles anchors in new[]
                {
                    AnchorStyles.Right | AnchorStyles.Bottom,
                    AnchorStyles.Left | AnchorStyles.Top,
                    AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top | AnchorStyles.Bottom,
                    AnchorStyles.None
                })
                {
                    foreach (bool directParent in new[] { false, true })
                    {
                        Assert.Equal(Run(earlyResume: false, directParent), Run(earlyResume: true, directParent));
                    }

                    (Rectangle GroupBounds, Rectangle ButtonBounds, Rectangle ResizedBounds) Run(bool earlyResume, bool directParent)
                    {
                        using Form form = new() { AutoScaleMode = AutoScaleMode.Dpi, ClientSize = new(500, 400) };
                        using Panel panel = new() { Size = new(400, 300), MaximumSize = new(700, 500) };
                        using GroupBox group = new() { Bounds = new(240, 180, 120, 80), Anchor = anchors };
                        using CheckBox button = new()
                        {
                            AutoSize = true,
                            Text = "Option",
                            Location = new(24, 30),
                            Anchor = anchors
                        };
                        Control parent = directParent ? form : panel;
                        if (!directParent)
                        {
                            form.Controls.Add(panel);
                        }

                        parent.Controls.Add(group);
                        group.Controls.Add(button);
                        form.PerformLayout();
                        parent.PerformLayout();
                        group.PerformLayout();
                        form.SuspendLayout();
                        panel.SuspendLayout();
                        group.SuspendLayout();
                        SizeF dpi = form.CurrentAutoScaleDimensions;
                        form.AutoScaleDimensions = new(dpi.Width / factor, dpi.Height / factor);
                        if (earlyResume)
                        {
                            group.ResumeLayout(bool.Parse(layout));
                            group.SuspendLayout();
                            group.ResumeLayout(bool.Parse(layout));
                        }

                        form.ResumeLayout(true);
                        if (!earlyResume)
                        {
                            group.ResumeLayout(bool.Parse(layout));
                        }

                        panel.ResumeLayout(true);
                        parent.PerformLayout();
                        // Compare the AutoSize child after layout in both paths; ResumeLayout(false) can leave it unmeasured.
                        group.PerformLayout();
                        Rectangle groupBounds = group.Bounds;
                        Rectangle buttonBounds = button.Bounds;
                        Size parentSize = parent.ClientSize;
                        parent.ClientSize = new(parentSize.Width + 40, parentSize.Height + 40);
                        Rectangle resizedBounds = group.Bounds;
                        parent.ClientSize = parentSize;
                        Assert.Equal(groupBounds, group.Bounds);
                        return (groupBounds, buttonBounds, resizedBounds);
                    }
                }
            }
        }, useV2.ToString(), performLayout.ToString()).Dispose();
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ContainerControl_DpiScaling_AlreadyScaledButtonDoesNotTriggerEarlyScalingOfSibling(bool radioButton)
    {
        using Form form = new();
        using Panel panel = new() { Size = new Size(900, 600) };
        using GroupBox buttonGroup = new() { Size = new Size(300, 240) };
        using GroupBox labelGroup = new() { Bounds = new Rectangle(350, 0, 300, 240) };
        using ButtonBase button = radioButton ? new RadioButton() : new CheckBox();
        using Label label = new() { Text = "Label", Location = new Point(72, 96) };

        form.SuspendLayout();
        panel.SuspendLayout();
        buttonGroup.SuspendLayout();
        labelGroup.SuspendLayout();
        form.Controls.Add(panel);
        panel.Controls.Add(buttonGroup);
        panel.Controls.Add(labelGroup);
        buttonGroup.Controls.Add(button);
        button.AutoSize = true;
        button.Text = "Option";
        button.Location = new Point(72, 96);
        labelGroup.Controls.Add(label);
        form.AutoScaleMode = AutoScaleMode.Dpi;
        SizeF current = form.CurrentAutoScaleDimensions;
        form.AutoScaleDimensions = new SizeF(current.Width * 3F, current.Height * 3F);

        buttonGroup.ResumeLayout();
        labelGroup.ResumeLayout();
        Assert.Equal(new Point(24, 32), button.Location);
        Assert.Equal(new Point(72, 96), label.Location);

        int labelGroupLayouts = 0;
        labelGroup.Layout += (_, _) => labelGroupLayouts++;
        panel.ResumeLayout(false);

        Assert.Equal(new Point(72, 96), label.Location);
        Assert.Equal(0, labelGroupLayouts);

        form.ResumeLayout(false);

        Assert.Equal(new Point(24, 32), label.Location);
    }

    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ContainerControl_DpiScaling_PanelWithoutEligibleChildDoesNotQueryScaleChildren(
        bool performLayout, bool resumeGroup)
    {
        using ScaleChildrenForm form = new();
        using ScaleChildrenPanel panel = new();
        using GroupBox group = new();
        using Label label = new() { AutoSize = true, Text = "Label" };
        form.SuspendLayout();
        panel.SuspendLayout();
        group.SuspendLayout();
        form.Controls.Add(panel);
        panel.Controls.Add(group);
        group.Controls.Add(label);
        form.AutoScaleMode = AutoScaleMode.Dpi;
        SizeF current = form.CurrentAutoScaleDimensions;
        form.AutoScaleDimensions = new SizeF(current.Width * 3F, current.Height * 3F);

        int scaleChildrenCalls = 0;
        form.QueryScaleChildren = () => scaleChildrenCalls++;
        panel.QueryScaleChildren = () => scaleChildrenCalls++;
        (resumeGroup ? (Control)group : panel).ResumeLayout(performLayout);

        Assert.Equal(0, scaleChildrenCalls);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ContainerControl_DpiScaling_GroupBoxResumeRespectsIntermediateScaleChildrenOptOut(bool performLayout)
    {
        using Form form = new();
        using NonScalingPanel panel = new();
        using GroupBox group = new();
        Point originalLocation = new(72, 96);
        using CheckBox child = new() { AutoSize = true, Text = "Option", Location = originalLocation };
        form.SuspendLayout();
        panel.SuspendLayout();
        group.SuspendLayout();
        form.Controls.Add(panel);
        panel.Controls.Add(group);
        group.Controls.Add(child);
        form.AutoScaleMode = AutoScaleMode.Dpi;
        SizeF current = form.CurrentAutoScaleDimensions;
        form.AutoScaleDimensions = new SizeF(current.Width * 3F, current.Height * 3F);

        group.ResumeLayout(performLayout);

        Assert.Equal(originalLocation, child.Location);

        panel.ResumeLayout(false);
        form.ResumeLayout(false);

        Assert.Equal(originalLocation, child.Location);
    }

    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ContainerControl_DpiScaling_GroupBoxResumeRespectsRequestingContainerScaleChildrenOptOut(
        bool performLayout, bool withIntermediatePanel)
    {
        using ScaleChildrenForm form = new() { AllowChildScaling = false };
        using ScaleChildrenPanel panel = new();
        using GroupBox group = new();
        Point originalLocation = new(72, 96);
        using CheckBox child = new() { AutoSize = true, Text = "Option", Location = originalLocation };
        form.SuspendLayout();
        panel.SuspendLayout();
        group.SuspendLayout();
        if (withIntermediatePanel)
        {
            form.Controls.Add(panel);
            panel.Controls.Add(group);
        }
        else
        {
            form.Controls.Add(group);
        }

        group.Controls.Add(child);
        form.AutoScaleMode = AutoScaleMode.Dpi;
        SizeF current = form.CurrentAutoScaleDimensions;
        form.AutoScaleDimensions = new SizeF(current.Width * 3F, current.Height * 3F);

        int panelQueries = 0;
        panel.QueryScaleChildren = () => panelQueries++;
        group.ResumeLayout(performLayout);

        Assert.Equal(originalLocation, child.Location);
        Assert.Equal(0, panelQueries);
        form.ResumeLayout(false);
        Assert.Equal(originalLocation, child.Location);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ContainerControl_DpiScaling_AlreadyScaledGroupBoxResumeDoesNotQueryAncestorScaleChildren(
        bool withIntermediatePanel)
    {
        using ScaleChildrenForm form = new();
        using ScaleChildrenPanel panel = new();
        using GroupBox group = new();
        using CheckBox child = new() { AutoSize = true, Text = "Option", Location = new Point(72, 96) };
        form.SuspendLayout();
        panel.SuspendLayout();
        group.SuspendLayout();
        if (withIntermediatePanel)
        {
            form.Controls.Add(panel);
            panel.Controls.Add(group);
        }
        else
        {
            form.Controls.Add(group);
        }

        group.Controls.Add(child);
        form.AutoScaleMode = AutoScaleMode.Dpi;
        SizeF current = form.CurrentAutoScaleDimensions;
        form.AutoScaleDimensions = new SizeF(current.Width * 3F, current.Height * 3F);
        group.ResumeLayout();
        Assert.Equal(new Point(24, 32), child.Location);

        group.SuspendLayout();
        int formQueries = 0;
        int panelQueries = 0;
        form.QueryScaleChildren = () => formQueries++;
        panel.QueryScaleChildren = () => panelQueries++;
        group.ResumeLayout(false);

        Assert.Equal(new Point(24, 32), child.Location);
        Assert.Equal(0, formQueries);
        Assert.Equal(0, panelQueries);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ContainerControl_DpiScaling_GroupBoxResumeDoesNotScaleAfterReparentingFromScaleChildren(
        bool reparentFromForm)
    {
        using ScaleChildrenForm form = new();
        using ScaleChildrenPanel panel = new();
        using Panel innerPanel = new();
        using NonScalingPanel replacement = new();
        using GroupBox group = new();
        Point originalLocation = new(72, 96);
        using CheckBox child = new() { AutoSize = true, Text = "Option", Location = originalLocation };
        form.SuspendLayout();
        panel.SuspendLayout();
        innerPanel.SuspendLayout();
        replacement.SuspendLayout();
        group.SuspendLayout();
        form.Controls.Add(panel);
        form.Controls.Add(replacement);
        panel.Controls.Add(innerPanel);
        innerPanel.Controls.Add(group);
        group.Controls.Add(child);
        form.AutoScaleMode = AutoScaleMode.Dpi;
        SizeF current = form.CurrentAutoScaleDimensions;
        form.AutoScaleDimensions = new SizeF(current.Width * 3F, current.Height * 3F);

        void ReparentGroup()
        {
            form.QueryScaleChildren = null;
            panel.QueryScaleChildren = null;
            replacement.Controls.Add(group);
        }

        if (reparentFromForm)
        {
            form.QueryScaleChildren = ReparentGroup;
        }
        else
        {
            panel.QueryScaleChildren = ReparentGroup;
        }

        group.ResumeLayout();

        Assert.Same(replacement, group.Parent);
        Assert.Equal(originalLocation, child.Location);
    }

    [WinFormsFact]
    public void ContainerControl_DpiScaling_ScaleChildrenOverrideCannotStartAnotherEarlyPass()
    {
        using Form form = new();
        using ScaleChildrenPanel panel = new();
        using Panel sibling = new();
        using CheckBox child = new() { AutoSize = true, Text = "Option", Location = new Point(72, 96) };
        using CheckBox siblingChild = new() { AutoSize = true, Text = "Sibling", Location = new Point(72, 96) };
        form.SuspendLayout();
        panel.SuspendLayout();
        sibling.SuspendLayout();
        form.Controls.Add(panel);
        form.Controls.Add(sibling);
        panel.Controls.Add(child);
        sibling.Controls.Add(siblingChild);
        form.AutoScaleMode = AutoScaleMode.Dpi;
        SizeF current = form.CurrentAutoScaleDimensions;
        form.AutoScaleDimensions = new SizeF(current.Width * 3F, current.Height * 3F);

        panel.QueryScaleChildren = () =>
        {
            panel.QueryScaleChildren = null;
            sibling.ResumeLayout(false);
            Assert.Equal(new Point(72, 96), siblingChild.Location);
        };
        panel.ResumeLayout(false);

        Assert.Equal(new Point(24, 32), child.Location);
        form.ResumeLayout(false);
        Assert.Equal(new Point(24, 32), siblingChild.Location);
    }

    [WinFormsFact]
    public void ContainerControl_OnChildLayoutResuming_NoScaling_DoesNotCreateChildCollection()
    {
        using ContainerControl control = new()
        {
            AutoScaleMode = AutoScaleMode.Dpi
        };
        control.PerformAutoScale();
        using Control child = new();

        Assert.Null(child.ChildControls);

        control.OnChildLayoutResuming(child, performLayout: false);

        Assert.Null(child.ChildControls);
    }

    [WinFormsTheory]
    [InlineData(false, 1F)]
    [InlineData(false, 3F)]
    [InlineData(true, 1F)]
    [InlineData(true, 3F)]
    public void ContainerControl_OnChildLayoutResuming_DpiScaling_DoesNotCreateChildCollection(
        bool performLayout, float designScale)
    {
        using ContainerControl control = new();
        control.SuspendLayout();
        control.AutoScaleMode = AutoScaleMode.Dpi;
        SizeF current = control.CurrentAutoScaleDimensions;
        control.AutoScaleDimensions = new SizeF(
            current.Width * designScale,
            current.Height * designScale);
        using Control child = new();

        Assert.Null(child.ChildControls);

        control.OnChildLayoutResuming(child, performLayout);

        Assert.Null(child.ChildControls);
    }

    [WinFormsTheory]
    [InlineData(AutoScaleMode.Font, false, 200)]
    [InlineData(AutoScaleMode.Font, true, 600)]
    [InlineData(AutoScaleMode.Dpi, false, 200)]
    [InlineData(AutoScaleMode.Dpi, true, 200)]
    public void ContainerControl_OnChildLayoutResuming_ScalingPreservesFontModeBehavior(
        AutoScaleMode autoScaleMode, bool performLayout, int expectedWidth)
    {
        using ContainerControl control = new();
        using GroupBox group = new();
        using CheckBox child = new();
        control.SuspendLayout();
        group.SuspendLayout();
        group.Size = new Size(600, 300);
        child.AutoSize = true;
        child.Text = "Option";
        group.Controls.Add(child);
        control.Controls.Add(group);

        control.AutoScaleMode = autoScaleMode;
        SizeF current = control.CurrentAutoScaleDimensions;
        control.AutoScaleDimensions = new SizeF(current.Width * 3F, current.Height * 3F);

        control.OnChildLayoutResuming(group, performLayout);

        Assert.Equal(expectedWidth, group.Width);
    }

    [WinFormsFact]
    public void ContainerControl_CreateContainerControl_Invoke_CallsBindingContextChanged()
    {
        using ContainerControl control = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };
        control.BindingContextChanged += handler;

        // Set different.
        BindingContext value1 = [];
        control.BindingContext = value1;
        Assert.Same(value1, control.BindingContext);
        Assert.Equal(1, callCount);

        // Set same.
        control.BindingContext = value1;
        Assert.Same(value1, control.BindingContext);
        Assert.Equal(1, callCount);

        // Set different.
        BindingContext value2 = [];
        control.BindingContext = value2;
        Assert.Equal(value2, control.BindingContext);
        Assert.Equal(2, callCount);

        // Remove handler.
        BindingContext value3 = [];
        control.BindingContextChanged -= handler;
        control.BindingContext = value3;
        Assert.Same(value3, control.BindingContext);
        Assert.Equal(2, callCount);
    }

    [WinFormsFact]
    public void ContainerControl_Dispose_Invoke_ResetsActiveControl()
    {
        using ContainerControl control = new();
        using Control child = new();
        control.Controls.Add(child);
        control.ActiveControl = child;

        control.Dispose();
        Assert.Null(control.ActiveControl);
    }

    [WinFormsTheory]
    [NewAndDefaultData<EventArgs>]
    public void ContainerControl_OnAutoValidateChanged_Invoke_CallsAutoValidateChanged(EventArgs eventArgs)
    {
        using SubContainerControl control = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        // Call with handler.
        control.AutoValidateChanged += handler;
        control.OnAutoValidateChanged(eventArgs);
        Assert.Equal(1, callCount);

        // Remove handler.
        control.AutoValidateChanged -= handler;
        control.OnAutoValidateChanged(eventArgs);
        Assert.Equal(1, callCount);
    }

    [WinFormsFact]
    public void UserControl_OnCreateControl_Invoke_Nop()
    {
        using SubContainerControl control = new();
        int bindingContextChangedCallCount = 0;
        control.BindingContextChanged += (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(EventArgs.Empty, e);
            bindingContextChangedCallCount++;
        };
        control.OnCreateControl();
        Assert.False(control.Created);
        Assert.False(control.IsHandleCreated);
        Assert.Equal(1, bindingContextChangedCallCount);

        control.OnCreateControl();
        Assert.False(control.Created);
        Assert.False(control.IsHandleCreated);
        Assert.Equal(2, bindingContextChangedCallCount);
    }

    [WinFormsTheory]
    [NewAndDefaultData<EventArgs>]
    public void ContainerControl_OnFontChanged_Invoke_CallsFontChanged(EventArgs eventArgs)
    {
        using SubContainerControl control = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        // Call with handler.
        control.FontChanged += handler;
        control.OnFontChanged(eventArgs);
        Assert.Equal(1, callCount);

        // Remove handler.
        control.FontChanged -= handler;
        control.OnFontChanged(eventArgs);
        Assert.Equal(1, callCount);
    }

    [WinFormsTheory]
    [NewAndDefaultData<EventArgs>]
    public void ContainerControl_OnFontChanged_InvokeWithAutoScaleModeFont_CallsFontChanged(EventArgs eventArgs)
    {
        using SubContainerControl control = new()
        {
            AutoScaleMode = AutoScaleMode.Font
        };
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        // Call with handler.
        control.FontChanged += handler;
        control.OnFontChanged(eventArgs);
        Assert.Equal(new Size(1, 1), control.AutoScaleFactor);
        Assert.Equal(1, callCount);

        // Remove handler.
        control.FontChanged -= handler;
        control.OnFontChanged(eventArgs);
        Assert.Equal(new Size(1, 1), control.AutoScaleFactor);
        Assert.Equal(1, callCount);
    }

    [WinFormsTheory]
    [CommonMemberData(typeof(CommonTestHelperEx), nameof(CommonTestHelperEx.GetLayoutEventArgsTheoryData))]
    public void ContainerControl_OnLayout_Invoke_CallsLayout(LayoutEventArgs eventArgs)
    {
        using SubContainerControl control = new();
        int callCount = 0;
        LayoutEventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        // Call with handler.
        control.Layout += handler;
        control.OnLayout(eventArgs);
        Assert.Equal(1, callCount);

        // Remove handler.
        control.Layout -= handler;
        control.OnLayout(eventArgs);
        Assert.Equal(1, callCount);
    }

    [WinFormsTheory]
    [NewAndDefaultData<EventArgs>]
    public void ContainerControl_OnParentChanged_Invoke_CallsParentChanged(EventArgs eventArgs)
    {
        using SubContainerControl control = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        // Call with handler.
        control.ParentChanged += handler;
        control.OnParentChanged(eventArgs);
        Assert.Equal(1, callCount);

        // Remove handler.
        control.ParentChanged -= handler;
        control.OnParentChanged(eventArgs);
        Assert.Equal(1, callCount);
    }

    [WinFormsFact]
    public void ContainerControl_UpdateDefaultButton_Invoke_Nop()
    {
        using SubContainerControl control = new();
        control.UpdateDefaultButton();
        control.UpdateDefaultButton();
    }

    [WinFormsFact]
    public void ContainerControl_ValidateChildren_InvokeWithoutChildren_ReturnsTrue()
    {
        using ContainerControl control = new();
        Assert.True(control.ValidateChildren());
    }

    public static IEnumerable<TheoryDataRow<bool, int>> ValidateChildren_TestData()
    {
        yield return new(true, 0);
        yield return new(false, 1);
    }

    [WinFormsTheory]
    [MemberData(nameof(ValidateChildren_TestData))]
    public void ContainerControl_ValidateChildren_InvokeWithChildren_ReturnsExpected(bool cancel, int expectedCallCount)
    {
        using ContainerControl control = new();
        using Control child1 = new();
        using Control grandchild1 = new();
        child1.Controls.Add(grandchild1);
        using ContainerControl child2 = new();
        using Control grandchild2 = new();
        child2.Controls.Add(grandchild2);
        using TabControl child3 = new();
        using TabPage grandchild3 = new();
        child3.Controls.Add(grandchild3);
        using SubControl child4 = new();
        child4.SetStyle(ControlStyles.Selectable, false);
        using SubControl child5 = new()
        {
            Enabled = false
        };
        using SubControl child6 = new()
        {
            Visible = false
        };
        using SubControl child7 = new()
        {
            TabStop = false
        };
        using SubControl child8 = new()
        {
            CausesValidation = false
        };
        control.Controls.Add(child1);
        control.Controls.Add(child2);
        control.Controls.Add(child3);
        control.Controls.Add(child4);
        control.Controls.Add(child5);
        control.Controls.Add(child6);
        control.Controls.Add(child7);
        control.Controls.Add(child8);

        int validatingCallCount = 0;
        control.Validating += (sender, e) => validatingCallCount++;
        int validatedCallCount = 0;
        control.Validated += (sender, e) => validatedCallCount++;

        int child1ValidatingCallCount = 0;
        child1.Validating += (sender, e) =>
        {
            Assert.Same(child1, sender);
            Assert.False(e.Cancel);
            child1ValidatingCallCount++;
            e.Cancel = cancel;
        };
        int child1ValidatedCallCount = 0;
        child1.Validated += (sender, e) =>
        {
            Assert.Same(child1, sender);
            Assert.Same(EventArgs.Empty, e);
            child1ValidatedCallCount++;
        };
        int grandchild1ValidatingCallCount = 0;
        grandchild1.Validating += (sender, e) =>
        {
            Assert.Same(grandchild1, sender);
            Assert.False(e.Cancel);
            grandchild1ValidatingCallCount++;
        };
        int grandchild1ValidatedCallCount = 0;
        grandchild1.Validated += (sender, e) => grandchild1ValidatedCallCount++;
        int child2ValidatingCallCount = 0;
        child2.Validating += (sender, e) =>
        {
            Assert.Same(child2, sender);
            Assert.False(e.Cancel);
            child2ValidatingCallCount++;
        };
        int child2ValidatedCallCount = 0;
        child2.Validated += (sender, e) =>
        {
            Assert.Same(child2, sender);
            Assert.Same(EventArgs.Empty, e);
            child2ValidatedCallCount++;
        };
        int grandchild2ValidatingCallCount = 0;
        grandchild2.Validating += (sender, e) =>
        {
            Assert.Same(grandchild2, sender);
            Assert.False(e.Cancel);
            grandchild2ValidatingCallCount++;
        };
        int grandchild2ValidatedCallCount = 0;
        grandchild2.Validated += (sender, e) =>
        {
            Assert.Same(grandchild2, sender);
            Assert.Same(EventArgs.Empty, e);
            grandchild2ValidatedCallCount++;
        };
        int child3ValidatingCallCount = 0;
        child3.Validating += (sender, e) =>
        {
            Assert.Same(child3, sender);
            Assert.False(e.Cancel);
            child3ValidatingCallCount++;
        };
        int child3ValidatedCallCount = 0;
        child3.Validated += (sender, e) =>
        {
            Assert.Same(child3, sender);
            Assert.Same(EventArgs.Empty, e);
            child3ValidatedCallCount++;
        };
        int grandchild3ValidatingCallCount = 0;
        grandchild3.Validating += (sender, e) => grandchild3ValidatingCallCount++;
        int grandchild3ValidatedCallCount = 0;
        grandchild3.Validated += (sender, e) => grandchild3ValidatedCallCount++;
        int child4ValidatingCallCount = 0;
        child4.Validating += (sender, e) => child4ValidatingCallCount++;
        int child4ValidatedCallCount = 0;
        child4.Validated += (sender, e) => child4ValidatedCallCount++;
        int child5ValidatingCallCount = 0;
        child5.Validating += (sender, e) =>
        {
            Assert.Same(child5, sender);
            Assert.False(e.Cancel);
            child5ValidatingCallCount++;
        };
        int child5ValidatedCallCount = 0;
        child5.Validated += (sender, e) =>
        {
            Assert.Same(child5, sender);
            Assert.Same(EventArgs.Empty, e);
            child5ValidatedCallCount++;
        };
        int child6ValidatingCallCount = 0;
        child6.Validating += (sender, e) =>
        {
            Assert.Same(child6, sender);
            Assert.False(e.Cancel);
            child6ValidatingCallCount++;
        };
        int child6ValidatedCallCount = 0;
        child6.Validated += (sender, e) =>
        {
            Assert.Same(child6, sender);
            Assert.Same(EventArgs.Empty, e);
            child6ValidatedCallCount++;
        };
        int child7ValidatingCallCount = 0;
        child7.Validating += (sender, e) =>
        {
            Assert.Same(child7, sender);
            Assert.False(e.Cancel);
            child7ValidatingCallCount++;
        };
        int child7ValidatedCallCount = 0;
        child7.Validated += (sender, e) =>
        {
            Assert.Same(child7, sender);
            Assert.Same(EventArgs.Empty, e);
            child7ValidatedCallCount++;
        };
        int child8ValidatingCallCount = 0;
        child8.Validating += (sender, e) => child8ValidatingCallCount++;
        int child8ValidatedCallCount = 0;
        child8.Validated += (sender, e) => child8ValidatedCallCount++;

        Assert.Equal(!cancel, control.ValidateChildren());
        Assert.Equal(0, validatingCallCount);
        Assert.Equal(0, validatedCallCount);
        Assert.Equal(1, child1ValidatingCallCount);
        Assert.Equal(expectedCallCount, child1ValidatedCallCount);
        Assert.Equal(0, grandchild1ValidatingCallCount);
        Assert.Equal(0, grandchild1ValidatedCallCount);
        Assert.Equal(1, child2ValidatingCallCount);
        Assert.Equal(1, child2ValidatedCallCount);
        Assert.Equal(1, grandchild2ValidatingCallCount);
        Assert.Equal(1, grandchild2ValidatedCallCount);
        Assert.Equal(1, child3ValidatingCallCount);
        Assert.Equal(1, child3ValidatedCallCount);
        Assert.Equal(0, grandchild3ValidatingCallCount);
        Assert.Equal(0, grandchild3ValidatedCallCount);
        Assert.Equal(0, child4ValidatingCallCount);
        Assert.Equal(0, child4ValidatedCallCount);
        Assert.Equal(1, child5ValidatingCallCount);
        Assert.Equal(1, child5ValidatedCallCount);
        Assert.Equal(1, child6ValidatingCallCount);
        Assert.Equal(1, child6ValidatedCallCount);
        Assert.Equal(1, child7ValidatingCallCount);
        Assert.Equal(1, child7ValidatedCallCount);
        Assert.Equal(0, child8ValidatingCallCount);
        Assert.Equal(0, child8ValidatedCallCount);
    }

    [WinFormsTheory]
    [EnumData<ValidationConstraints>]
    public void ContainerControl_ValidateChildren_InvokeValidationConstraintsWithoutChildren_ReturnsTrue(ValidationConstraints validationConstraints)
    {
        using ContainerControl control = new();
        Assert.True(control.ValidateChildren(validationConstraints));
    }

    public static IEnumerable<TheoryDataRow<ValidationConstraints, bool, int, int, int, int, int, int, int>> ValidateChildren_ValidationConstraints_TestData()
    {
        yield return new(ValidationConstraints.ImmediateChildren, true, 0, 0, 0, 1, 1, 1, 1);
        yield return new(ValidationConstraints.ImmediateChildren, false, 1, 0, 0, 1, 1, 1, 1);

        yield return new(ValidationConstraints.Selectable, true, 0, 1, 0, 0, 1, 1, 1);
        yield return new(ValidationConstraints.Selectable, false, 1, 1, 0, 0, 1, 1, 1);

        yield return new(ValidationConstraints.Enabled, true, 0, 1, 1, 1, 0, 1, 1);
        yield return new(ValidationConstraints.Enabled, false, 1, 1, 1, 1, 0, 1, 1);

        yield return new(ValidationConstraints.Visible, true, 0, 1, 0, 1, 1, 0, 1);
        yield return new(ValidationConstraints.Visible, false, 1, 1, 0, 1, 1, 0, 1);

        yield return new(ValidationConstraints.TabStop, true, 0, 1, 0, 1, 1, 1, 0);
        yield return new(ValidationConstraints.TabStop, false, 1, 1, 0, 1, 1, 1, 0);

        yield return new(ValidationConstraints.None, true, 0, 1, 1, 1, 1, 1, 1);
        yield return new(ValidationConstraints.None, false, 1, 1, 1, 1, 1, 1, 1);

        yield return new(ValidationConstraints.ImmediateChildren | ValidationConstraints.Selectable | ValidationConstraints.Enabled | ValidationConstraints.Visible | ValidationConstraints.TabStop, true, 0, 0, 0, 0, 0, 0, 0);
        yield return new(ValidationConstraints.ImmediateChildren | ValidationConstraints.Selectable | ValidationConstraints.Enabled | ValidationConstraints.Visible | ValidationConstraints.TabStop, false, 1, 0, 0, 0, 0, 0, 0);
    }

    [WinFormsTheory]
    [MemberData(nameof(ValidateChildren_ValidationConstraints_TestData))]
    public void ContainerControl_ValidateChildren_InvokeValidationConstraintsWithChildren_ReturnsExpected(ValidationConstraints validationConstraints, bool cancel, int expectedChild1CallCount, int expectedGrandchild2CallCount, int expectedGrandchild3CallCount, int expectedChild4CallCount, int expectedChild5CallCount, int expectedChild6CallCount, int expectedChild7CallCount)
    {
        using ContainerControl control = new();
        using Control child1 = new();
        using Control grandchild1 = new();
        child1.Controls.Add(grandchild1);
        using ContainerControl child2 = new();
        using Control grandchild2 = new();
        child2.Controls.Add(grandchild2);
        using TabControl child3 = new();
        using TabPage grandchild3 = new();
        child3.Controls.Add(grandchild3);
        using SubControl child4 = new();
        child4.SetStyle(ControlStyles.Selectable, false);
        using SubControl child5 = new()
        {
            Enabled = false
        };
        using SubControl child6 = new()
        {
            Visible = false
        };
        using SubControl child7 = new()
        {
            TabStop = false
        };
        using SubControl child8 = new()
        {
            CausesValidation = false
        };
        control.Controls.Add(child1);
        control.Controls.Add(child2);
        control.Controls.Add(child3);
        control.Controls.Add(child4);
        control.Controls.Add(child5);
        control.Controls.Add(child6);
        control.Controls.Add(child7);
        control.Controls.Add(child8);

        int validatingCallCount = 0;
        control.Validating += (sender, e) => validatingCallCount++;
        int validatedCallCount = 0;
        control.Validated += (sender, e) => validatedCallCount++;

        int child1ValidatingCallCount = 0;
        child1.Validating += (sender, e) =>
        {
            Assert.Same(child1, sender);
            Assert.False(e.Cancel);
            child1ValidatingCallCount++;
            e.Cancel = cancel;
        };
        int child1ValidatedCallCount = 0;
        child1.Validated += (sender, e) =>
        {
            Assert.Same(child1, sender);
            Assert.Same(EventArgs.Empty, e);
            child1ValidatedCallCount++;
        };
        int grandchild1ValidatingCallCount = 0;
        grandchild1.Validating += (sender, e) =>
        {
            Assert.Same(grandchild1, sender);
            Assert.False(e.Cancel);
            grandchild1ValidatingCallCount++;
        };
        int grandchild1ValidatedCallCount = 0;
        grandchild1.Validated += (sender, e) => grandchild1ValidatedCallCount++;
        int child2ValidatingCallCount = 0;
        child2.Validating += (sender, e) =>
        {
            Assert.Same(child2, sender);
            Assert.False(e.Cancel);
            child2ValidatingCallCount++;
        };
        int child2ValidatedCallCount = 0;
        child2.Validated += (sender, e) =>
        {
            Assert.Same(child2, sender);
            Assert.Same(EventArgs.Empty, e);
            child2ValidatedCallCount++;
        };
        int grandchild2ValidatingCallCount = 0;
        grandchild2.Validating += (sender, e) =>
        {
            Assert.Same(grandchild2, sender);
            Assert.False(e.Cancel);
            grandchild2ValidatingCallCount++;
        };
        int grandchild2ValidatedCallCount = 0;
        grandchild2.Validated += (sender, e) =>
        {
            Assert.Same(grandchild2, sender);
            Assert.Same(EventArgs.Empty, e);
            grandchild2ValidatedCallCount++;
        };
        int child3ValidatingCallCount = 0;
        child3.Validating += (sender, e) =>
        {
            Assert.Same(child3, sender);
            Assert.False(e.Cancel);
            child3ValidatingCallCount++;
        };
        int child3ValidatedCallCount = 0;
        child3.Validated += (sender, e) =>
        {
            Assert.Same(child3, sender);
            Assert.Same(EventArgs.Empty, e);
            child3ValidatedCallCount++;
        };
        int grandchild3ValidatingCallCount = 0;
        grandchild3.Validating += (sender, e) => grandchild3ValidatingCallCount++;
        int grandchild3ValidatedCallCount = 0;
        grandchild3.Validated += (sender, e) => grandchild3ValidatedCallCount++;
        int child4ValidatingCallCount = 0;
        child4.Validating += (sender, e) => child4ValidatingCallCount++;
        int child4ValidatedCallCount = 0;
        child4.Validated += (sender, e) => child4ValidatedCallCount++;
        int child5ValidatingCallCount = 0;
        child5.Validating += (sender, e) =>
        {
            Assert.Same(child5, sender);
            Assert.False(e.Cancel);
            child5ValidatingCallCount++;
        };
        int child5ValidatedCallCount = 0;
        child5.Validated += (sender, e) =>
        {
            Assert.Same(child5, sender);
            Assert.Same(EventArgs.Empty, e);
            child5ValidatedCallCount++;
        };
        int child6ValidatingCallCount = 0;
        child6.Validating += (sender, e) =>
        {
            Assert.Same(child6, sender);
            Assert.False(e.Cancel);
            child6ValidatingCallCount++;
        };
        int child6ValidatedCallCount = 0;
        child6.Validated += (sender, e) =>
        {
            Assert.Same(child6, sender);
            Assert.Same(EventArgs.Empty, e);
            child6ValidatedCallCount++;
        };
        int child7ValidatingCallCount = 0;
        child7.Validating += (sender, e) =>
        {
            Assert.Same(child7, sender);
            Assert.False(e.Cancel);
            child7ValidatingCallCount++;
        };
        int child7ValidatedCallCount = 0;
        child7.Validated += (sender, e) =>
        {
            Assert.Same(child7, sender);
            Assert.Same(EventArgs.Empty, e);
            child7ValidatedCallCount++;
        };
        int child8ValidatingCallCount = 0;
        child8.Validating += (sender, e) => child8ValidatingCallCount++;
        int child8ValidatedCallCount = 0;
        child8.Validated += (sender, e) => child8ValidatedCallCount++;

        Assert.Equal(!cancel, control.ValidateChildren(validationConstraints));
        Assert.Equal(0, validatingCallCount);
        Assert.Equal(0, validatedCallCount);
        Assert.Equal(1, child1ValidatingCallCount);
        Assert.Equal(expectedChild1CallCount, child1ValidatedCallCount);
        Assert.Equal(0, grandchild1ValidatingCallCount);
        Assert.Equal(0, grandchild1ValidatedCallCount);
        Assert.Equal(1, child2ValidatingCallCount);
        Assert.Equal(1, child2ValidatedCallCount);
        Assert.Equal(expectedGrandchild2CallCount, grandchild2ValidatingCallCount);
        Assert.Equal(expectedGrandchild2CallCount, grandchild2ValidatedCallCount);
        Assert.Equal(1, child3ValidatingCallCount);
        Assert.Equal(1, child3ValidatedCallCount);
        Assert.Equal(expectedGrandchild3CallCount, grandchild3ValidatingCallCount);
        Assert.Equal(expectedGrandchild3CallCount, grandchild3ValidatedCallCount);
        Assert.Equal(expectedChild4CallCount, child4ValidatingCallCount);
        Assert.Equal(expectedChild4CallCount, child4ValidatedCallCount);
        Assert.Equal(expectedChild5CallCount, child5ValidatingCallCount);
        Assert.Equal(expectedChild5CallCount, child5ValidatedCallCount);
        Assert.Equal(expectedChild6CallCount, child6ValidatingCallCount);
        Assert.Equal(expectedChild6CallCount, child6ValidatedCallCount);
        Assert.Equal(expectedChild7CallCount, child7ValidatingCallCount);
        Assert.Equal(expectedChild7CallCount, child7ValidatedCallCount);
        Assert.Equal(0, child8ValidatingCallCount);
        Assert.Equal(0, child8ValidatedCallCount);
    }

    [WinFormsTheory]
    [InlineData((ValidationConstraints)(-1))]
    [InlineData((ValidationConstraints)(0x20))]
    public void ContainerControl_ValidateChildren_InvalidValidationConstraints_ThrowsInvalidEnumArgumentException(ValidationConstraints validationConstraints)
    {
        using ContainerControl control = new();
        Assert.Throws<InvalidEnumArgumentException>("validationConstraints", () => control.ValidateChildren(validationConstraints));
    }

    [WinFormsFact]
    public void ContainerControl_WndProc_InvokeMouseHoverWithHandle_Success()
    {
        using SubContainerControl control = new();
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        int invalidatedCallCount = 0;
        control.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        control.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        control.HandleCreated += (sender, e) => createdCallCount++;

        int callCount = 0;
        control.MouseHover += (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };
        Message m = new()
        {
            Msg = (int)PInvokeCore.WM_MOUSEHOVER,
            Result = 250
        };
        control.WndProc(ref m);
        Assert.Equal(IntPtr.Zero, m.Result);
        Assert.Equal(1, callCount);
        Assert.True(control.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    [WinFormsFact]
    public void ContainerControl_WndProc_InvokeSetFocusWithHandle_Success()
    {
        using Control child1 = new();
        using Control child2 = new();
        using SubContainerControl control = new();
        control.Controls.Add(child1);
        control.Controls.Add(child2);
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        int invalidatedCallCount = 0;
        control.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        control.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        control.HandleCreated += (sender, e) => createdCallCount++;

        Message m = new()
        {
            Msg = (int)PInvokeCore.WM_SETFOCUS,
            Result = 250
        };
        control.WndProc(ref m);
        Assert.Equal(IntPtr.Zero, m.Result);
        Assert.Null(control.ActiveControl);
        Assert.True(control.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    [WinFormsFact]
    public void ContainerControl_WndProc_InvokeSetFocusWithActiveControlWithHandle_Success()
    {
        using Control child1 = new();
        using Control child2 = new();
        using SubContainerControl control = new();
        control.Controls.Add(child1);
        control.Controls.Add(child2);
        control.ActiveControl = child2;
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        int invalidatedCallCount = 0;
        control.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        control.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        control.HandleCreated += (sender, e) => createdCallCount++;

        Message m = new()
        {
            Msg = (int)PInvokeCore.WM_SETFOCUS,
            Result = 250
        };
        control.WndProc(ref m);
        Assert.Equal(250, m.Result);
        Assert.Same(child2, control.ActiveControl);
        Assert.True(control.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    [WinFormsFact]
    public void ContainerControl_OnMove_HidesToolTip_IfToolTipIsShown()
    {
        using Control control = new();
        using SubContainerControl container = new();
        container.Controls.Add(control);
        container.SetTopLevel();
        container.CreateControl();

        // Simulate that a keyboard toolTip is shown
        KeyboardToolTipStateMachine instance = KeyboardToolTipStateMachine.Instance;
        instance.TestAccessor.Dynamic._currentTool = control;
        instance.TestAccessor.Dynamic._currentState = (byte)2;

        container.MoveContainer();
        IKeyboardToolTip currentTool = instance.TestAccessor.Dynamic._currentTool;
        string currentState = instance.TestAccessor.Dynamic._currentState.ToString();

        Assert.Null(currentTool);
        Assert.Equal("Hidden", currentState);

        Assert.True(control.IsHandleCreated);
        Assert.True(container.IsHandleCreated);
    }

    [WinFormsFact]
    public void ContainerControl_OnResize_HidesToolTip_IfToolTipIsShown()
    {
        using Control control = new();
        using SubContainerControl container = new();
        container.Controls.Add(control);
        container.SetTopLevel();
        container.CreateControl();

        // Simulate that a keyboard toolTip is shown
        KeyboardToolTipStateMachine instance = KeyboardToolTipStateMachine.Instance;
        instance.TestAccessor.Dynamic._currentTool = control;
        instance.TestAccessor.Dynamic._currentState = (byte)2;

        container.ResizeContainer();
        IKeyboardToolTip currentTool = instance.TestAccessor.Dynamic._currentTool;
        string currentState = instance.TestAccessor.Dynamic._currentState.ToString();

        Assert.Null(currentTool);
        Assert.Equal("Hidden", currentState);

        Assert.True(control.IsHandleCreated);
        Assert.True(container.IsHandleCreated);
    }

    [WinFormsFact]
    public void ContainerControl_OnResize_DoNothing_IfInstanceIsNotCreated()
    {
        using Control control = new();
        using SubContainerControl container = new();
        container.Controls.Add(control);
        container.CreateControl();

        container.ResizeContainer();
        object instance = typeof(KeyboardToolTipStateMachine).GetField("s_instance", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);

        Assert.Null(instance);
        Assert.True(control.IsHandleCreated);
        Assert.True(container.IsHandleCreated);
    }

    [WinFormsFact]
    public void ContainerControl_OnMove_DoNothing_IfInstanceIsNotCreated()
    {
        using Control control = new();
        using SubContainerControl container = new();
        container.Controls.Add(control);
        container.CreateControl();

        container.MoveContainer();
        object instance = typeof(KeyboardToolTipStateMachine).GetField("s_instance", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);

        Assert.Null(instance);
        Assert.True(control.IsHandleCreated);
        Assert.True(container.IsHandleCreated);
    }

    private sealed class ScaleChildrenForm : Form
    {
        public bool AllowChildScaling { get; init; } = true;

        public Action QueryScaleChildren { get; set; }

        protected override bool ScaleChildren
        {
            get
            {
                QueryScaleChildren?.Invoke();
                return AllowChildScaling;
            }
        }
    }

    private sealed class NonScalingPanel : Panel
    {
        protected override bool ScaleChildren => false;
    }

    private sealed class ScaleChildrenPanel : Panel
    {
        public Action QueryScaleChildren { get; set; }

        protected override bool ScaleChildren
        {
            get
            {
                QueryScaleChildren?.Invoke();
                return base.ScaleChildren;
            }
        }
    }

    private class SubControl : Control
    {
        public new void SetStyle(ControlStyles flag, bool value) => base.SetStyle(flag, value);
    }

    public class SubContainerControl : ContainerControl
    {
        public new const int ScrollStateAutoScrolling = ScrollableControl.ScrollStateAutoScrolling;

        public new const int ScrollStateHScrollVisible = ScrollableControl.ScrollStateHScrollVisible;

        public new const int ScrollStateVScrollVisible = ScrollableControl.ScrollStateVScrollVisible;

        public new const int ScrollStateUserHasScrolled = ScrollableControl.ScrollStateUserHasScrolled;

        public new const int ScrollStateFullDrag = ScrollableControl.ScrollStateFullDrag;

        public new SizeF AutoScaleFactor => base.AutoScaleFactor;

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

        public void MoveContainer() => base.OnMove(EventArgs.Empty);

        public void ResizeContainer() => base.OnResize(EventArgs.Empty);

        public new bool ResizeRedraw
        {
            get => base.ResizeRedraw;
            set => base.ResizeRedraw = value;
        }

        public new bool ShowFocusCues => base.ShowFocusCues;

        public new bool ShowKeyboardCues => base.ShowKeyboardCues;

        public new bool HScroll
        {
            get => base.HScroll;
            set => base.HScroll = value;
        }

        public new bool VScroll
        {
            get => base.VScroll;
            set => base.VScroll = value;
        }

        public new AutoSizeMode GetAutoSizeMode() => base.GetAutoSizeMode();

        public new bool GetScrollState(int bit) => base.GetScrollState(bit);

        public new bool GetStyle(ControlStyles flag) => base.GetStyle(flag);

        public new bool GetTopLevel() => base.GetTopLevel();

        public new void OnAutoValidateChanged(EventArgs e) => base.OnAutoValidateChanged(e);

        public new void OnCreateControl() => base.OnCreateControl();

        public new void OnFontChanged(EventArgs e) => base.OnFontChanged(e);

        public new void OnLayout(LayoutEventArgs e) => base.OnLayout(e);

        public new void OnParentChanged(EventArgs e) => base.OnParentChanged(e);

        public void SetTopLevel() => SetTopLevel(true);

        public new void UpdateDefaultButton() => base.UpdateDefaultButton();

        public new void WndProc(ref Message m) => base.WndProc(ref m);
    }
}
