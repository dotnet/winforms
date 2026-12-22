// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms.Automation;
using Windows.Win32.System.SystemServices;
using Point = System.Drawing.Point;
using Size = System.Drawing.Size;

namespace System.Windows.Forms.Tests;

public class LabelTests
{
    [WinFormsFact]
    public void Label_Ctor_Default()
    {
        using SubLabel control = new();
        Assert.Null(control.AccessibleDefaultActionDescription);
        Assert.Null(control.AccessibleDescription);
        Assert.Null(control.AccessibleName);
        Assert.Equal(AccessibleRole.Default, control.AccessibleRole);
        Assert.False(control.AllowDrop);
        Assert.Equal(AnchorStyles.Top | AnchorStyles.Left, control.Anchor);
        Assert.False(control.AutoEllipsis);
        Assert.False(control.AutoSize);
        Assert.Equal(Control.DefaultBackColor, control.BackColor);
        Assert.Null(control.BackgroundImage);
        Assert.Equal(ImageLayout.Tile, control.BackgroundImageLayout);
        Assert.Null(control.BindingContext);
        Assert.Equal(BorderStyle.None, control.BorderStyle);
        Assert.Equal(23, control.Bottom);
        Assert.Equal(new Rectangle(0, 0, 100, 23), control.Bounds);
        Assert.False(control.CanEnableIme);
        Assert.False(control.CanFocus);
        Assert.True(control.CanRaiseEvents);
        Assert.False(control.CanSelect);
        Assert.False(control.Capture);
        Assert.True(control.CausesValidation);
        Assert.Equal(new Size(100, 23), control.ClientSize);
        Assert.Equal(new Rectangle(0, 0, 100, 23), control.ClientRectangle);
        Assert.Null(control.Container);
        Assert.False(control.ContainsFocus);
        Assert.Null(control.ContextMenuStrip);
        Assert.Empty(control.Controls);
        Assert.Same(control.Controls, control.Controls);
        Assert.False(control.Created);
        Assert.Same(Cursors.Default, control.Cursor);
        Assert.Same(Cursors.Default, control.DefaultCursor);
        Assert.Equal(ImeMode.Disable, control.DefaultImeMode);
        Assert.Equal(new Padding(3, 0, 3, 0), control.DefaultMargin);
        Assert.Equal(Size.Empty, control.DefaultMaximumSize);
        Assert.Equal(Size.Empty, control.DefaultMinimumSize);
        Assert.Equal(Padding.Empty, control.DefaultPadding);
        Assert.Equal(new Size(100, 23), control.DefaultSize);
        Assert.False(control.DesignMode);
        Assert.Equal(new Rectangle(0, 0, 100, 23), control.DisplayRectangle);
        Assert.Equal(DockStyle.None, control.Dock);
        Assert.True(control.DoubleBuffered);
        Assert.True(control.Enabled);
        Assert.NotNull(control.Events);
        Assert.Same(control.Events, control.Events);
        Assert.Equal(FlatStyle.Standard, control.FlatStyle);
        Assert.False(control.Focused);
        Assert.Equal(Control.DefaultFont, control.Font);
        Assert.Equal(control.Font.Height, control.FontHeight);
        Assert.Equal(Control.DefaultForeColor, control.ForeColor);
        Assert.False(control.HasChildren);
        Assert.Equal(23, control.Height);
        Assert.Null(control.Image);
        Assert.Equal(ContentAlignment.MiddleCenter, control.ImageAlign);
        Assert.Equal(-1, control.ImageIndex);
        Assert.Empty(control.ImageKey);
        Assert.Null(control.ImageList);
        Assert.Equal(ImeMode.Disable, control.ImeMode);
        Assert.Equal(ImeMode.Disable, control.ImeModeBase);
        Assert.False(control.IsAccessible);
        Assert.False(control.IsMirrored);
        Assert.NotNull(control.LayoutEngine);
        Assert.Same(control.LayoutEngine, control.LayoutEngine);
        Assert.Equal(0, control.Left);
        Assert.Equal(Point.Empty, control.Location);
        Assert.Equal(new Padding(3, 0, 3, 0), control.Margin);
        Assert.Equal(Size.Empty, control.MaximumSize);
        Assert.Equal(Size.Empty, control.MinimumSize);
        Assert.Equal(Padding.Empty, control.Padding);
        Assert.Null(control.Parent);
        Assert.Equal("Microsoft\u00AE .NET", control.ProductName);
        Assert.Equal(0, control.PreferredSize.Width);
        Assert.True(control.PreferredSize.Height > 0);
        Assert.True(control.PreferredHeight > 0);
        Assert.Equal(0, control.PreferredWidth);
        Assert.False(control.RecreatingHandle);
        Assert.Null(control.Region);
        Assert.False(control.RenderTransparent);
        Assert.True(control.ResizeRedraw);
        Assert.Equal(100, control.Right);
        Assert.Equal(RightToLeft.No, control.RightToLeft);
        Assert.True(control.ShowFocusCues);
        Assert.True(control.ShowKeyboardCues);
        Assert.Null(control.Site);
        Assert.Equal(new Size(100, 23), control.Size);
        Assert.Equal(0, control.TabIndex);
        Assert.False(control.TabStop);
        Assert.Empty(control.Text);
        Assert.Equal(ContentAlignment.TopLeft, control.TextAlign);
        Assert.Equal(0, control.Top);
        Assert.Null(control.TopLevelControl);
        Assert.True(control.UseCompatibleTextRendering);
        Assert.True(control.UseMnemonic);
        Assert.False(control.UseWaitCursor);
        Assert.True(control.Visible);
        Assert.Equal(100, control.Width);

        Assert.False(control.IsHandleCreated);
    }

    [WinFormsFact]
    public void Label_CreateParams_GetDefault_ReturnsExpected()
    {
        using SubLabel control = new();
        CreateParams createParams = control.CreateParams;
        Assert.Null(createParams.Caption);
        Assert.Equal("Static", createParams.ClassName);
        Assert.Equal(0x8, createParams.ClassStyle);
        Assert.Equal(0, createParams.ExStyle);
        Assert.Equal(23, createParams.Height);
        Assert.Equal(IntPtr.Zero, createParams.Parent);
        Assert.Null(createParams.Param);
        Assert.Equal(0x5600000D, createParams.Style);
        Assert.Equal(100, createParams.Width);
        Assert.Equal(0, createParams.X);
        Assert.Equal(0, createParams.Y);
        Assert.Same(createParams, control.CreateParams);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsFact]
    public void Label_GetAutoSizeMode_Invoke_ReturnsExpected()
    {
        using SubLabel control = new();
        Assert.Equal(AutoSizeMode.GrowOnly, control.GetAutoSizeMode());
    }

    [WinFormsTheory]
    [InlineData(ControlStyles.ContainerControl, false)]
    [InlineData(ControlStyles.UserPaint, true)]
    [InlineData(ControlStyles.Opaque, false)]
    [InlineData(ControlStyles.ResizeRedraw, true)]
    [InlineData(ControlStyles.FixedWidth, false)]
    [InlineData(ControlStyles.FixedHeight, false)]
    [InlineData(ControlStyles.StandardClick, true)]
    [InlineData(ControlStyles.Selectable, false)]
    [InlineData(ControlStyles.UserMouse, false)]
    [InlineData(ControlStyles.SupportsTransparentBackColor, true)]
    [InlineData(ControlStyles.StandardDoubleClick, true)]
    [InlineData(ControlStyles.AllPaintingInWmPaint, true)]
    [InlineData(ControlStyles.CacheText, false)]
    [InlineData(ControlStyles.EnableNotifyMessage, false)]
    [InlineData(ControlStyles.DoubleBuffer, false)]
    [InlineData(ControlStyles.OptimizedDoubleBuffer, true)]
    [InlineData(ControlStyles.UseTextForAccessibility, true)]
    [InlineData((ControlStyles)0, true)]
    [InlineData((ControlStyles)int.MaxValue, false)]
    [InlineData((ControlStyles)(-1), false)]
    public void Label_GetStyle_Invoke_ReturnsExpected(ControlStyles flag, bool expected)
    {
        using SubLabel control = new();
        Assert.Equal(expected, control.GetStyle(flag));

        // Call again to test caching.
        Assert.Equal(expected, control.GetStyle(flag));
    }

    [WinFormsFact]
    public void Label_GetTopLevel_Invoke_ReturnsExpected()
    {
        using SubLabel control = new();
        Assert.False(control.GetTopLevel());
    }

    [WinFormsFact]
    public void Label_ImageIndex_setting_minus_one_resets_ImageKey()
    {
        int index = -1;

        using SubLabel control = new();
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        Assert.Equal(index, control.ImageIndex);
        Assert.Equal(string.Empty, control.ImageKey);

        control.ImageKey = "key";
        control.ImageIndex = index;

        Assert.Equal(index, control.ImageIndex);
        Assert.Equal(string.Empty, control.ImageKey);
    }

    [WinFormsFact]
    public void Label_ImageKey_setting_empty_resets_ImageIndex()
    {
        string key = string.Empty;

        using SubLabel control = new();
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        Assert.Equal(key, control.ImageKey);
        Assert.Equal(-1, control.ImageIndex);

        control.ImageIndex = 2;
        control.ImageKey = key;

        Assert.Equal(key, control.ImageKey);
        Assert.Equal(-1, control.ImageIndex);
    }

    [WinFormsFact]
    public void Label_SupportsUiaProviders_returns_true()
    {
        using Label label = new();
        Assert.True(label.SupportsUiaProviders);
    }

    [WinFormsFact]
    public void Label_Invokes_SetToolTip_IfExternalToolTipIsSet()
    {
        using Label label = new();
        using ToolTip toolTip = new();
        label.CreateControl();

        dynamic labelDynamic = label.TestAccessor.Dynamic;
        bool actual = labelDynamic._controlToolTip;

        Assert.False(actual);
        Assert.NotEqual(IntPtr.Zero, toolTip.Handle); // A workaround to create the toolTip native window Handle

        toolTip.SetToolTip(label, "Some test text"); // Invokes Label's SetToolTip inside
        actual = labelDynamic._controlToolTip;

        Assert.True(actual);
    }

    // Undefined values, including combinations of declared alignments, are rejected and keep the previously set alignment.
    [WinFormsTheory]
    [InvalidEnumData<ContentAlignment>]
    [MemberData(nameof(ContentAlignmentTestData.UndefinedCombinations), MemberType = typeof(ContentAlignmentTestData))]
    public void Label_ImageAlign_SetInvalidValue_ThrowsInvalidEnumArgumentException(ContentAlignment value)
    {
        using Label control = new();
        control.ImageAlign = ContentAlignment.BottomRight;
        Assert.Throws<InvalidEnumArgumentException>("value", () => control.ImageAlign = value);
        Assert.Equal(ContentAlignment.BottomRight, control.ImageAlign);
    }

    public static IEnumerable<TheoryDataRow<bool, ContentAlignment>> ImageAlign_Set_TestData()
    {
        foreach (bool autoSize in new bool[] { true, false })
        {
            foreach (ContentAlignment value in Enum.GetValues(typeof(ContentAlignment)))
            {
                yield return new(autoSize, value);
            }
        }
    }

    [WinFormsTheory]
    [MemberData(nameof(ImageAlign_Set_TestData))]
    public void Label_ImageAlign_Set_GetReturnsExpected(bool autoSize, ContentAlignment value)
    {
        using Label control = new()
        {
            AutoSize = autoSize
        };
        int layoutCallCount = 0;
        control.Layout += (sender, e) => layoutCallCount++;

        control.ImageAlign = value;
        Assert.Equal(value, control.ImageAlign);
        Assert.Equal(0, layoutCallCount);
        Assert.False(control.IsHandleCreated);

        // Set same.
        control.ImageAlign = value;
        Assert.Equal(value, control.ImageAlign);
        Assert.Equal(0, layoutCallCount);
        Assert.False(control.IsHandleCreated);
    }

    // Text edits resize an auto-sized label to its preferred size, but leave a fixed-size label alone.
    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Label_AutoSize_BehavesExpected(bool autoSize, bool createHandle)
    {
        using Panel parent = new();
        using Label label = new()
        {
            AutoSize = autoSize,
            Size = new(10, 10),
            Text = "Hello"
        };
        parent.Controls.Add(label);
        if (createHandle)
        {
            parent.CreateControl();
            Assert.True(label.IsHandleCreated);
        }

        Size oldSize = label.Size;
        label.Text = "Say Hello";

        if (autoSize)
        {
            Assert.Equal(label.PreferredSize, label.Size);
            Assert.True(label.Width > oldSize.Width);
        }
        else
        {
            Assert.Equal(oldSize, label.Size);
        }

        Assert.Equal(createHandle, label.IsHandleCreated);
    }

    public static IEnumerable<TheoryDataRow<bool, BorderStyle>> BorderStyles_Set_TestData()
    {
        foreach (bool autoSize in new bool[] { true, false })
        {
            foreach (BorderStyle style in Enum.GetValues(typeof(BorderStyle)))
            {
                yield return new(autoSize, style);
            }
        }
    }

    [WinFormsTheory]
    [MemberData(nameof(BorderStyles_Set_TestData))]
    public void Label_BorderStyle_Set_GetReturnsExpected(bool autoSize, BorderStyle style)
    {
        using Label control = new()
        {
            AutoSize = autoSize
        };
        int layoutCallCount = 0;
        control.Layout += (sender, e) => layoutCallCount++;

        control.BorderStyle = style;
        Assert.Equal(style, control.BorderStyle);
        Assert.Equal(0, layoutCallCount);
        Assert.Equal(autoSize, control.AutoSize);
        Assert.False(control.IsHandleCreated);

        // Set same.
        control.BorderStyle = style;
        Assert.Equal(style, control.BorderStyle);
        Assert.Equal(0, layoutCallCount);
        Assert.Equal(autoSize, control.AutoSize);
        Assert.False(control.IsHandleCreated);

        // Set different.
        if (style != BorderStyle.None)
        {
            control.BorderStyle = BorderStyle.None;
            Assert.Equal(BorderStyle.None, control.BorderStyle);
            Assert.Equal(0, layoutCallCount);
            Assert.Equal(autoSize, control.AutoSize);
            Assert.False(control.IsHandleCreated);
        }
    }

    [WinFormsTheory]
    [InlineData(FlatStyle.System)]
    [InlineData(FlatStyle.Popup)]
    [InlineData(FlatStyle.Standard)]
    [InlineData(FlatStyle.Flat)]
    public void Label_FlatStyle_Set_GetReturnsExpected(FlatStyle style)
    {
        using Label label = new();
        label.FlatStyle = style;
        label.CreateControl();

        Assert.True(label.IsHandleCreated);
        Assert.Equal(style, label.FlatStyle);

        // Set same.
        label.FlatStyle = style;
        label.CreateControl();

        Assert.True(label.IsHandleCreated);
        Assert.Equal(style, label.FlatStyle);

        // Set different.
        if (style != FlatStyle.Flat)
        {
            label.FlatStyle = FlatStyle.Flat;
            label.CreateControl();
            Assert.True(label.IsHandleCreated);
            Assert.Equal(FlatStyle.Flat, label.FlatStyle);
        }
    }

    [WinFormsTheory]
    [InlineData(ContentAlignment.TopLeft)]
    [InlineData(ContentAlignment.TopCenter)]
    [InlineData(ContentAlignment.TopRight)]
    [InlineData(ContentAlignment.MiddleLeft)]
    [InlineData(ContentAlignment.MiddleCenter)]
    [InlineData(ContentAlignment.MiddleRight)]
    [InlineData(ContentAlignment.BottomLeft)]
    [InlineData(ContentAlignment.BottomCenter)]
    [InlineData(ContentAlignment.BottomRight)]
    public void Label_TextAlign_Set_GetReturnsExpected(ContentAlignment alignment)
    {
        using Label label = new();
        label.TextAlign = alignment;

        Assert.Equal(alignment, label.TextAlign);
        Assert.True(label.OwnerDraw);
    }

    // Undefined values, including combinations of declared alignments, are rejected without changing
    // a previously configured alignment or raising TextAlignChanged.
    [WinFormsTheory]
    [InvalidEnumData<ContentAlignment>]
    [MemberData(nameof(ContentAlignmentTestData.UndefinedCombinations), MemberType = typeof(ContentAlignmentTestData))]
    public void Label_TextAlign_SetInvalidValue_ThrowsInvalidEnumArgumentException(ContentAlignment value)
    {
        using Label control = new();
        control.TextAlign = ContentAlignment.BottomRight;
        int callCount = 0;
        control.TextAlignChanged += (sender, e) => callCount++;

        Assert.Throws<InvalidEnumArgumentException>("value", () => control.TextAlign = value);
        Assert.Equal(ContentAlignment.BottomRight, control.TextAlign);
        Assert.Equal(0, callCount);
    }

    [WinFormsFact]
    public void Label_TextAlign_SetSameValue_DoesNotInvalidate()
    {
        using Label label = new();
        label.TextAlign = ContentAlignment.TopLeft;

        label.CreateControl();
        Assert.True(label.IsHandleCreated);

        label.TextAlign = ContentAlignment.TopLeft;
        Assert.True(label.IsHandleCreated);
    }

    [WinFormsFact]
    public void Label_TextAlign_SetDifferentValue_Invalidate()
    {
        using Label label = new();
        label.TextAlign = ContentAlignment.TopLeft;

        label.CreateControl();
        Assert.True(label.IsHandleCreated);

        label.TextAlign = ContentAlignment.MiddleCenter;
        Assert.True(label.IsHandleCreated);
    }

    [WinFormsFact]
    public void Label_AutoSizeChangedEvent_AddRemove_Success()
    {
        using Label label = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(label, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };

        label.AutoSizeChanged += handler;
        label.AutoSizeChanged -= handler;
        Assert.Equal(0, callCount);

        label.AutoSizeChanged += handler;
        label.AutoSize = label.AutoSize;
        Assert.Equal(0, callCount);

        label.AutoSize = !label.AutoSize;
        Assert.Equal(1, callCount);

        label.AutoSize = label.AutoSize;
        Assert.Equal(1, callCount);

        label.AutoSize = !label.AutoSize;
        Assert.Equal(2, callCount);

        label.AutoSizeChanged -= handler;
        label.AutoSize = !label.AutoSize;
        Assert.Equal(2, callCount);
    }

    [WinFormsFact]
    public void Label_AutoEllipsis_SetWithHandle_GetReturnsExpected()
    {
        using Label label = new();
        Assert.NotEqual(0, label.Handle);

        int invalidatedCallCount = 0;
        label.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        label.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        label.HandleCreated += (sender, e) => createdCallCount++;

        // Set true.
        label.AutoEllipsis = true;
        Assert.True(label.AutoEllipsis);
        Assert.True(label.IsHandleCreated);
        Assert.Equal(1, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);

        // Set same.
        label.AutoEllipsis = true;
        Assert.True(label.AutoEllipsis);
        Assert.True(label.IsHandleCreated);
        Assert.Equal(1, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);

        // Set different.
        label.AutoEllipsis = false;
        Assert.False(label.AutoEllipsis);
        Assert.True(label.IsHandleCreated);
        Assert.Equal(2, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    [WinFormsFact]
    public void Label_BackgroundImageGetSet()
    {
        using Label label = new();
        Assert.Null(label.BackgroundImage);  // Default value

        // Set image.
        using Bitmap image1 = new(10, 10);
        label.BackgroundImage = image1;
        Assert.Same(image1, label.BackgroundImage);

        // Set same.
        label.BackgroundImage = image1;
        Assert.Same(image1, label.BackgroundImage);

        // Set different.
        using Bitmap image2 = new(50, 10);
        label.BackgroundImage = image2;
        Assert.Same(image2, label.BackgroundImage);

        // Set null.
        label.BackgroundImage = null;
        Assert.Null(label.BackgroundImage);
    }

    [WinFormsFact]
    public void Label_BackgroundImageChangedEvent_AddRemove_Success()
    {
        using Label label = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(label, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };

        label.BackgroundImageChanged += handler;
        label.BackgroundImageChanged -= handler;
        Assert.Equal(0, callCount);

        label.BackgroundImageChanged += handler;
        label.BackgroundImage = label.BackgroundImage;
        Assert.Equal(0, callCount);

        using Bitmap image = new(10, 10);
        label.BackgroundImage = image;
        Assert.Equal(1, callCount);

        label.BackgroundImage = label.BackgroundImage;
        Assert.Equal(1, callCount);

        label.BackgroundImage = null;
        Assert.Equal(2, callCount);

        label.BackgroundImageChanged -= handler;
        label.BackgroundImage = image;
        Assert.Equal(2, callCount);
    }

    [WinFormsFact]
    public void Label_BackgroundImageLayoutGetSet()
    {
        using Label label = new();
        Assert.Equal(ImageLayout.Tile, label.BackgroundImageLayout);  // Default value

        // Set valid value.
        label.BackgroundImageLayout = ImageLayout.Center;
        Assert.Equal(ImageLayout.Center, label.BackgroundImageLayout);

        // Set same.
        label.BackgroundImageLayout = ImageLayout.Center;
        Assert.Equal(ImageLayout.Center, label.BackgroundImageLayout);

        // Set different.
        label.BackgroundImageLayout = ImageLayout.Stretch;
        Assert.Equal(ImageLayout.Stretch, label.BackgroundImageLayout);
    }

    [WinFormsFact]
    public void Label_BackgroundImageLayoutChangedEvent_AddRemove_Success()
    {
        using Label label = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(label, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };

        label.BackgroundImageLayoutChanged += handler;
        label.BackgroundImageLayoutChanged -= handler;
        Assert.Equal(0, callCount);

        label.BackgroundImageLayoutChanged += handler;
        label.BackgroundImageLayout = label.BackgroundImageLayout;
        Assert.Equal(0, callCount);

        label.BackgroundImageLayout = ImageLayout.Center;
        Assert.Equal(1, callCount);

        label.BackgroundImageLayout = label.BackgroundImageLayout;
        Assert.Equal(1, callCount);

        label.BackgroundImageLayout = ImageLayout.Stretch;
        Assert.Equal(2, callCount);

        label.BackgroundImageLayoutChanged -= handler;
        label.BackgroundImageLayout = ImageLayout.Zoom;
        Assert.Equal(2, callCount);
    }

    [WinFormsFact]
    public void Label_ImageIndex_GetSet_ImageList()
    {
        using ImageList imageList = new();
        using Bitmap bitmap1 = new(10, 10);
        using Bitmap bitmap2 = new(10, 10);

        imageList.Images.Add(bitmap1);
        imageList.Images.Add(bitmap2);

        using Label label = new();
        label.ImageList = imageList;

        // Set valid value.
        label.ImageIndex = 0;
        Assert.Equal(0, label.ImageIndex);

        // Set same.
        label.ImageIndex = 0;
        Assert.Equal(0, label.ImageIndex);

        // Set different.
        label.ImageIndex = 1;
        Assert.Equal(1, label.ImageIndex);

        // Set invalid value.
        Assert.Throws<ArgumentOutOfRangeException>(() => label.ImageIndex = -2);
        Assert.Equal(1, label.ImageIndex);  // Value should not have changed.

        // Set to default value.
        label.ImageIndex = -1;
        Assert.Equal(-1, label.ImageIndex);
    }

    [WinFormsFact]
    public void Label_ImageKey_GetSet_ImageList()
    {
        using ImageList imageList = new();
        using Bitmap bitmap1 = new(10, 10);
        using Bitmap bitmap2 = new(10, 10);

        imageList.Images.Add("key1", bitmap1);
        imageList.Images.Add("key2", bitmap2);

        using Label label = new();
        label.ImageList = imageList;

        // Set valid value exists in the ImageList.
        label.ImageKey = "key1";
        Assert.Equal("key1", label.ImageKey);

        // Set different value exists in the ImageList.
        label.ImageKey = "key2";
        Assert.Equal("key2", label.ImageKey);

        // Set value does not exist in the ImageList.
        label.ImageKey = "nonexistent";
        Assert.Equal("nonexistent", label.ImageKey);

        // Set null.
        label.ImageKey = null;
        Assert.Equal(ImageList.Indexer.DefaultKey, label.ImageKey);  // Should reset to default value.

        // Set empty.
        label.ImageKey = string.Empty;
        Assert.Equal(ImageList.Indexer.DefaultKey, label.ImageKey);  // Should reset to default value.
    }

    [WinFormsFact]
    public void Label_ImageList_GetSet_Image()
    {
        using Label label = new();
        using Bitmap image = new(10, 10);
        label.Image = image;

        // Set valid value.
        using ImageList imageList = new();
        label.ImageList = imageList;
        Assert.Same(imageList, label.ImageList);
        Assert.Null(label.Image);  // Image should be reset.
    }

    [WinFormsFact]
    public void Label_ImageList_Disposing_UnsetsImageList()
    {
        using Label label = new();
        using ImageList imageList = new();
        label.ImageList = imageList;

        imageList.Dispose();
        Assert.Null(label.ImageList);
    }

    [WinFormsFact]
    public void Label_ImageList_RecreateHandleRefreshesControl()
    {
        using SubLabel label = new();
        using ImageList imageList = new();
        using Bitmap bitmap = new(10, 10);

        label.ImageList = imageList;
        imageList.Images.Add(bitmap);

        label.CreateControl();
        Assert.True(label.IsHandleCreated);

        label.RecreateHandle();
        Assert.True(label.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(AutomationLiveSetting.Off)]
    [InlineData(AutomationLiveSetting.Polite)]
    [InlineData(AutomationLiveSetting.Assertive)]
    public void Label_LiveSetting_Set_GetReturnsExpected(AutomationLiveSetting value)
    {
        using Label label = new();
        label.LiveSetting = value;
        Assert.Equal(value, label.LiveSetting);
    }

    [WinFormsFact]
    public void Label_LiveSetting_SetInvalidValue_ThrowsInvalidEnumArgumentException()
    {
        using Label label = new();
        Assert.Throws<InvalidEnumArgumentException>(() => label.LiveSetting = (AutomationLiveSetting)999);
    }

    [WinFormsFact]
    public void Label_KeyUp_AddRemove_Success()
    {
        using SubLabel label = new();
        int callCount = 0;
        KeyEventHandler handler = (sender, e) =>
        {
            Assert.Same(label, sender);
            callCount++;
        };

        KeyEventArgs keyEventArgs = new KeyEventArgs(Keys.A);

        label.KeyUp += handler;
        label.OnKeyUp(keyEventArgs);
        Assert.Equal(1, callCount);

        label.KeyUp -= handler;
        label.OnKeyUp(keyEventArgs);
        Assert.Equal(1, callCount);
    }

    [WinFormsFact]
    public void Label_KeyDown_AddRemove_Success()
    {
        using SubLabel label = new();
        int callCount = 0;
        KeyEventHandler handler = (sender, e) =>
        {
            Assert.Same(label, sender);
            callCount++;
        };

        KeyEventArgs keyEventArgs = new KeyEventArgs(Keys.A);

        label.KeyDown += handler;
        label.OnKeyDown(keyEventArgs);
        Assert.Equal(1, callCount);

        label.KeyDown -= handler;
        label.OnKeyDown(keyEventArgs);
        Assert.Equal(1, callCount);
    }

    [WinFormsFact]
    public void Label_KeyPress_AddRemove_Success()
    {
        using SubLabel label = new();
        int callCount = 0;
        KeyPressEventHandler handler = (sender, e) =>
        {
            Assert.Same(label, sender);
            callCount++;
        };

        KeyPressEventArgs keyPressEventArgs = new KeyPressEventArgs('A');

        label.KeyPress += handler;
        label.OnKeyPress(keyPressEventArgs);
        Assert.Equal(1, callCount);

        label.KeyPress -= handler;
        label.OnKeyPress(keyPressEventArgs);
        Assert.Equal(1, callCount);
    }

    [WinFormsFact]
    public void Label_TabStopChanged_AddRemove_Success()
    {
        using Label label = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(label, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };

        label.TabStopChanged += handler;
        label.TabStop = !label.TabStop;
        Assert.Equal(1, callCount);

        label.TabStopChanged -= handler;
        label.TabStop = !label.TabStop;
        Assert.Equal(1, callCount);
    }

    [WinFormsFact]
    public void Label_TextAlignChanged_AddRemove_Success()
    {
        using Label label = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(label, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };

        label.TextAlignChanged += handler;
        label.TextAlign = ContentAlignment.BottomCenter;
        Assert.Equal(1, callCount);

        label.TextAlignChanged -= handler;
        label.TextAlign = ContentAlignment.BottomLeft;
        Assert.Equal(1, callCount);
    }

    [WinFormsFact]
    public void Label_UseCompatibleTextRendering_GetSet_ReturnsExpected()
    {
        using Label label = new();
        bool defaultValue = label.UseCompatibleTextRendering;

        // Set true.
        label.UseCompatibleTextRendering = true;
        Assert.True(label.UseCompatibleTextRendering);

        // Set false.
        label.UseCompatibleTextRendering = false;
        Assert.False(label.UseCompatibleTextRendering);

        // Set default.
        label.UseCompatibleTextRendering = defaultValue;
        Assert.Equal(defaultValue, label.UseCompatibleTextRendering);
    }

    [WinFormsFact]
    public void Label_UseCompatibleTextRendering_SetWithAutoSize_UpdatesPreferredSize()
    {
        using Label label = new()
        {
            AutoSize = true,
            Text = "Some text"
        };
        Size defaultSize = label.PreferredSize;

        label.UseCompatibleTextRendering = !label.UseCompatibleTextRendering;
        Assert.NotEqual(defaultSize, label.PreferredSize);
    }

    // Empty text has a line height but no text width; a multiline label can wrap under a real width constraint.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Label_PreferredSize_AccountsForTextAndWidthConstraint(bool compatibleRendering)
    {
        using Label label = new() { UseCompatibleTextRendering = compatibleRendering };
        Size empty = label.PreferredSize;
        Assert.Equal(0, empty.Width);
        Assert.True(empty.Height > 0);

        label.Text = "Hello";
        int wordWidth = label.PreferredWidth;
        label.Text = "Hello Hello Hello";
        Size natural = label.PreferredSize;
        Size wrapped = label.GetPreferredSize(new Size(wordWidth * 2, 0));

        Assert.True(natural.Width > wordWidth * 2);
        Assert.True(wrapped.Width < natural.Width);
        Assert.True(wrapped.Height > natural.Height);
        Assert.Equal(natural, label.GetPreferredSize(new Size(1, 1)));
        Assert.Equal(natural.Width, label.PreferredWidth);
        Assert.Equal(natural.Height, label.PreferredHeight);
        Assert.False(label.IsHandleCreated);
    }

    // Borders increase the preferred dimensions and visibly frame the client area.
    [WinFormsTheory]
    [InlineData(false, BorderStyle.FixedSingle)]
    [InlineData(false, BorderStyle.Fixed3D)]
    [InlineData(true, BorderStyle.FixedSingle)]
    [InlineData(true, BorderStyle.Fixed3D)]
    public void Label_BorderStyle_ChangesPreferredSizeAndRenderedFrame(bool compatibleRendering, BorderStyle border)
    {
        using Panel parent = new();
        using Label label = new()
        {
            BackColor = Color.Magenta,
            UseCompatibleTextRendering = compatibleRendering,
            Text = "Label"
        };
        parent.Controls.Add(label);
        Size unbordered = label.PreferredSize;
        label.BorderStyle = border;
        Assert.True(label.PreferredWidth > unbordered.Width);
        Assert.True(label.PreferredHeight > unbordered.Height);

        label.Text = string.Empty;
        using Bitmap framed = new(label.Width, label.Height, PixelFormat.Format24bppRgb);
        label.DrawToBitmap(framed, new Rectangle(Point.Empty, framed.Size));
        label.BorderStyle = BorderStyle.None;
        using Bitmap plain = new(label.Width, label.Height, PixelFormat.Format24bppRgb);
        label.DrawToBitmap(plain, new Rectangle(Point.Empty, plain.Size));

        int middleX = plain.Width / 2;
        int middleY = plain.Height / 2;
        Assert.Equal(label.BackColor.ToArgb(), plain.GetPixel(middleX, 0).ToArgb());
        Assert.Equal(plain.GetPixel(middleX, middleY), framed.GetPixel(middleX, middleY));
        Assert.NotEqual(plain.GetPixel(middleX, 0), framed.GetPixel(middleX, 0));

        // The two frames can print identically, so distinguish them by the native border style they request.
        label.BorderStyle = border;
        Assert.True(label.IsHandleCreated);
        WINDOW_STYLE style = (WINDOW_STYLE)PInvokeCore.GetWindowLong(label, WINDOW_LONG_PTR_INDEX.GWL_STYLE);
        Assert.Equal(border == BorderStyle.FixedSingle, style.HasFlag(WINDOW_STYLE.WS_BORDER));
        Assert.Equal(border == BorderStyle.Fixed3D, ((uint)style & (uint)STATIC_STYLES.SS_SUNKEN) != 0);
    }

    // Both text renderers place the glyphs near the requested corner or center of the label.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Label_OnPaint_TextAlign_MovesText(bool compatibleRendering)
    {
        using SubLabel label = new()
        {
            BackColor = Color.White,
            ForeColor = Color.Black,
            Padding = new Padding(5),
            Text = "Label",
            UseCompatibleTextRendering = compatibleRendering
        };
        label.Size = new Size(label.PreferredWidth * 4, label.PreferredHeight * 4);
        using Bitmap bitmap = new(label.Width, label.Height, PixelFormat.Format24bppRgb);

        label.TextAlign = ContentAlignment.TopLeft;
        PaintLabel(label, bitmap);
        Rectangle topLeft = GetPaintedBounds(bitmap, label.BackColor);
        label.TextAlign = ContentAlignment.MiddleCenter;
        PaintLabel(label, bitmap);
        Rectangle center = GetPaintedBounds(bitmap, label.BackColor);
        label.TextAlign = ContentAlignment.BottomRight;
        PaintLabel(label, bitmap);
        Rectangle bottomRight = GetPaintedBounds(bitmap, label.BackColor);

        Assert.True(topLeft.Left >= label.Padding.Left && topLeft.Top >= label.Padding.Top);
        Assert.True(topLeft.Right < center.Left && topLeft.Bottom < center.Top);
        Assert.True(center.Left < bitmap.Width / 2 && center.Right > bitmap.Width / 2);
        Assert.True(center.Top < bitmap.Height / 2 && center.Bottom > bitmap.Height / 2);
        Assert.True(bottomRight.Left > center.Right && bottomRight.Top > center.Bottom);
        Assert.True(bottomRight.Right <= bitmap.Width - label.Padding.Right);
        Assert.True(bottomRight.Bottom <= bitmap.Height - label.Padding.Bottom);
    }

    // Managed and native styles both render text; only managed styles raise Paint for the surface.
    [WinFormsTheory]
    [InlineData(FlatStyle.Flat)]
    [InlineData(FlatStyle.Popup)]
    [InlineData(FlatStyle.Standard)]
    [InlineData(FlatStyle.System)]
    public void Label_DrawToBitmap_FlatStyle_RendersText(FlatStyle flatStyle)
    {
        using Label label = new()
        {
            FlatStyle = flatStyle,
            Size = new Size(160, 60),
            BackColor = Color.White,
            ForeColor = Color.Black,
            UseCompatibleTextRendering = true
        };
        bool painted = false;
        label.Paint += (_, _) => painted = true;
        using Bitmap empty = new(label.Width, label.Height, PixelFormat.Format24bppRgb);
        using Bitmap withText = new(label.Width, label.Height, PixelFormat.Format24bppRgb);
        Rectangle bounds = new(Point.Empty, empty.Size);
        label.DrawToBitmap(empty, bounds);

        label.Text = "Label";
        painted = false;
        label.DrawToBitmap(withText, bounds);

        Assert.False(BitmapsMatch(empty, withText));
        Assert.Equal(flatStyle != FlatStyle.System, painted);
    }

    // Turning ellipsis on changes overflowing text but leaves text that fits unchanged.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Label_OnPaint_AutoEllipsis_ChangesOnlyOverflowingText(bool compatibleRendering)
    {
        using SubLabel label = new()
        {
            BackColor = Color.White,
            ForeColor = Color.Black,
            Text = "WWWW",
            UseMnemonic = false,
            UseCompatibleTextRendering = compatibleRendering
        };
        label.Size = new Size(label.PreferredWidth * 2, label.PreferredHeight);
        using Bitmap withoutEllipsis = new(label.Width, label.Height, PixelFormat.Format24bppRgb);
        using Bitmap withEllipsis = new(label.Width, label.Height, PixelFormat.Format24bppRgb);
        PaintLabel(label, withoutEllipsis);
        label.AutoEllipsis = true;
        PaintLabel(label, withEllipsis);
        GetPaintedBounds(withoutEllipsis, label.BackColor);
        Assert.True(BitmapsMatch(withoutEllipsis, withEllipsis));

        label.Text = "WWWWWWWWWWWWWWWW";
        Assert.True(label.PreferredWidth > label.Width);
        label.AutoEllipsis = false;
        PaintLabel(label, withoutEllipsis);
        label.AutoEllipsis = true;
        PaintLabel(label, withEllipsis);
        GetPaintedBounds(withEllipsis, label.BackColor);
        Assert.False(BitmapsMatch(withoutEllipsis, withEllipsis));

        using Bitmap expected = new(label.Width, label.Height, PixelFormat.Format24bppRgb);
        using (Graphics graphics = Graphics.FromImage(expected))
        {
            graphics.Clear(label.BackColor);
            if (compatibleRendering)
            {
                using StringFormat format = new()
                {
                    Trimming = StringTrimming.EllipsisCharacter,
                    FormatFlags = StringFormatFlags.LineLimit
                };
                graphics.DrawString(label.Text, label.Font, Brushes.Black, label.ClientRectangle, format);
            }
            else
            {
                TextRenderer.DrawText(
                    graphics,
                    label.Text,
                    label.Font,
                    label.ClientRectangle,
                    label.ForeColor,
                    TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.EndEllipsis);
            }
        }

        Assert.True(BitmapsMatch(expected, withEllipsis));
    }

    // Disabling mnemonic processing paints a literal ampersand, just like escaping it with mnemonics on.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Label_OnPaint_UseMnemonic_ControlsAmpersandRendering(bool compatibleRendering)
    {
        using SubLabel label = new()
        {
            BackColor = Color.White,
            ForeColor = Color.Black,
            Text = "A&B",
            UseCompatibleTextRendering = compatibleRendering
        };
        label.Size = new Size(label.PreferredWidth * 3, label.PreferredHeight * 2);
        using Bitmap mnemonic = new(label.Width, label.Height, PixelFormat.Format24bppRgb);
        using Bitmap literal = new(label.Width, label.Height, PixelFormat.Format24bppRgb);
        using Bitmap escaped = new(label.Width, label.Height, PixelFormat.Format24bppRgb);

        PaintLabel(label, mnemonic);
        label.UseMnemonic = false;
        PaintLabel(label, literal);
        label.UseMnemonic = true;
        label.Text = "A&&B";
        PaintLabel(label, escaped);

        Assert.True(GetPaintedBounds(literal, label.BackColor).Width > GetPaintedBounds(mnemonic, label.BackColor).Width);
        Assert.True(BitmapsMatch(literal, escaped));
    }

    // The aligned image and text both remain visible when disabled, but neither uses its enabled appearance.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Label_OnPaint_ImageAlign_AndDisabledAppearance(bool compatibleRendering)
    {
        using Bitmap image = new(12, 12, PixelFormat.Format24bppRgb);
        using (Graphics graphics = Graphics.FromImage(image))
        {
            graphics.Clear(Color.Red);
        }

        using SubLabel label = new()
        {
            BackColor = Color.White,
            ForeColor = Color.Blue,
            Image = image,
            ImageAlign = ContentAlignment.TopRight,
            Text = "Label",
            TextAlign = ContentAlignment.MiddleCenter,
            UseCompatibleTextRendering = compatibleRendering
        };
        label.Size = new Size(label.PreferredWidth * 4, label.PreferredHeight * 4 + image.Height);
        using Bitmap bitmap = new(label.Width, label.Height, PixelFormat.Format24bppRgb);
        Rectangle topRight = Rectangle.FromLTRB(bitmap.Width / 2, 0, bitmap.Width, bitmap.Height / 3);
        Rectangle bottomLeft = Rectangle.FromLTRB(0, bitmap.Height * 2 / 3, bitmap.Width / 2, bitmap.Height);
        Rectangle middle = Rectangle.FromLTRB(0, topRight.Bottom, bitmap.Width, bottomLeft.Top);

        PaintLabel(label, bitmap);
        Rectangle firstImage = GetPaintedBounds(bitmap, label.BackColor, topRight);
        Point firstCenter = new(firstImage.Left + firstImage.Width / 2, firstImage.Top + firstImage.Height / 2);
        Assert.Equal(Color.Red.ToArgb(), bitmap.GetPixel(firstCenter.X, firstCenter.Y).ToArgb());

        label.ImageAlign = ContentAlignment.BottomLeft;
        PaintLabel(label, bitmap);
        Assert.True(FindPaintedBounds(bitmap, label.BackColor, topRight).IsEmpty);
        Rectangle enabledImage = GetPaintedBounds(bitmap, label.BackColor, bottomLeft);
        Point imageCenter = new(enabledImage.Left + enabledImage.Width / 2, enabledImage.Top + enabledImage.Height / 2);
        Assert.Equal(Color.Red.ToArgb(), bitmap.GetPixel(imageCenter.X, imageCenter.Y).ToArgb());
        Rectangle enabledText = GetPaintedBounds(bitmap, label.BackColor, middle);
        using Bitmap enabled = (Bitmap)bitmap.Clone();

        label.Enabled = false;
        PaintLabel(label, bitmap);
        GetPaintedBounds(bitmap, label.BackColor, bottomLeft);
        GetPaintedBounds(bitmap, label.BackColor, middle);
        Assert.NotEqual(Color.Red.ToArgb(), bitmap.GetPixel(imageCenter.X, imageCenter.Y).ToArgb());
        Assert.False(BitmapsMatch(enabled, bitmap, enabledText));
    }

    // Disposing a label releases its references without disposing the caller's image or image list.
    [WinFormsFact]
    public void Label_Dispose_LeavesAssignedImageResourcesUsable()
    {
        using Bitmap image = new(12, 12);
        using ImageList images = new();
        images.Images.Add(image);
        using Label direct = new() { Image = image };
        using Label indexed = new() { ImageList = images, ImageIndex = 0 };
        Assert.Same(image, direct.Image);
        using (Image indexedImage = indexed.Image)
        {
            Assert.NotNull(indexedImage);
        }

        direct.Dispose();
        indexed.Dispose();

        Assert.Null(direct.Image);
        Assert.Null(indexed.ImageList);
        image.SetPixel(0, 0, Color.Red);
        Assert.Equal(Color.Red.ToArgb(), image.GetPixel(0, 0).ToArgb());
        using Image listedImage = images.Images[0];
        Assert.False(listedImage.Size.IsEmpty);
    }

    // The mnemonic selects the next eligible control, skips disabled controls, and does not wrap.
    [WinFormsTheory]
    [InlineData("&Name", 'n', true, true, true, true, true)]
    [InlineData("&Name", 'X', true, true, true, true, false)]
    [InlineData("&&Name", 'N', true, true, true, true, false)]
    [InlineData("&Name", 'N', false, true, true, true, false)]
    [InlineData("&Name", 'N', true, false, true, true, false)]
    [InlineData("&Name", 'N', true, true, false, true, false)]
    [InlineData("&Name", 'N', true, true, true, false, true)]
    public void Label_ProcessMnemonic_SelectsFollowingEligibleControl(
        string text, char key, bool useMnemonic, bool enabled, bool visible, bool successorEnabled, bool handled)
    {
        using MnemonicParent parent = new();
        using SelectionProbe earlier = new() { TabIndex = 0 };
        using Label label = new() { TabIndex = 1, Text = text, UseMnemonic = useMnemonic };
        using SelectionProbe skipped = new() { TabIndex = 2, Enabled = false };
        using SelectionProbe successor = new() { TabIndex = 3, TabStop = false, Enabled = successorEnabled };
        parent.Controls.AddRange([earlier, label, skipped, successor]);
        parent.CreateControl();
        Assert.True(label.IsHandleCreated);
        Assert.True(successor.IsHandleCreated);
        label.Enabled = enabled;
        label.Visible = visible;

        Assert.Equal(handled, label.ProcessMnemonic(key));
        int expectedSelections = handled && successorEnabled ? 1 : 0;
        Assert.Equal(expectedSelections, successor.SelectionCount);
        Assert.Equal(expectedSelections, parent.FocusRequestCount);
        Assert.Equal(0, earlier.SelectionCount);
        Assert.Equal(0, skipped.SelectionCount);
    }

    private static void PaintLabel(SubLabel label, Bitmap bitmap)
    {
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.Clear(label.BackColor);
        using PaintEventArgs args = new(graphics, label.ClientRectangle);
        label.PaintToSurface(args);
    }

    private static Rectangle GetPaintedBounds(Bitmap bitmap, Color background, Rectangle? region = null)
    {
        Rectangle bounds = FindPaintedBounds(bitmap, background, region ?? new Rectangle(Point.Empty, bitmap.Size));
        Assert.False(bounds.IsEmpty, "The expected region contains no painted pixels.");
        return bounds;
    }

    private static Rectangle FindPaintedBounds(Bitmap bitmap, Color background, Rectangle region)
    {
        Rectangle bounds = Rectangle.Empty;
        int backgroundArgb = background.ToArgb();
        for (int y = region.Top; y < region.Bottom; y++)
        {
            for (int x = region.Left; x < region.Right; x++)
            {
                if (bitmap.GetPixel(x, y).ToArgb() != backgroundArgb)
                {
                    Rectangle pixel = new(x, y, 1, 1);
                    bounds = bounds.IsEmpty ? pixel : Rectangle.Union(bounds, pixel);
                }
            }
        }

        return bounds;
    }

    private static bool BitmapsMatch(Bitmap first, Bitmap second, Rectangle? region = null)
    {
        Assert.Equal(first.Size, second.Size);
        Rectangle bounds = region ?? new Rectangle(Point.Empty, first.Size);
        for (int y = bounds.Top; y < bounds.Bottom; y++)
        {
            for (int x = bounds.Left; x < bounds.Right; x++)
            {
                if (first.GetPixel(x, y) != second.GetPixel(x, y))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Observes the parent focus request without changing native focus.</summary>
    private sealed class MnemonicParent : Control
    {
        public int FocusRequestCount { get; private set; }

        private protected override bool FocusInternal()
        {
            FocusRequestCount++;
            return false;
        }
    }

    /// <summary>Records directed selections without forwarding them to a container.</summary>
    private sealed class SelectionProbe : Control
    {
        public int SelectionCount { get; private set; }

        protected override void Select(bool directed, bool forward) => SelectionCount++;
    }

    public class SubLabel : Label
    {
        public void PaintToSurface(PaintEventArgs e) => OnPaint(e);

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

#pragma warning disable 0618
        public new bool RenderTransparent
        {
            get => base.RenderTransparent;
            set => base.RenderTransparent = value;
        }
#pragma warning restore 0618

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

        public new void RecreateHandle() => base.RecreateHandle();

        public new void OnKeyUp(KeyEventArgs e) => base.OnKeyUp(e);

        public new void OnKeyDown(KeyEventArgs e) => base.OnKeyDown(e);

        public new void OnKeyPress(KeyPressEventArgs e) => base.OnKeyPress(e);
    }
}
