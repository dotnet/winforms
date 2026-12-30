// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Windows.Forms.TestUtilities;
using Microsoft.DotNet.RemoteExecutor;
using Windows.Win32.System.Variant;
using Windows.Win32.UI.Accessibility;
using Point = System.Drawing.Point;
using Size = System.Drawing.Size;

namespace System.Windows.Forms.Tests;

public class RadioButtonTests : AbstractButtonBaseTests
{
    [WinFormsTheory]
    [InlineData(false, false, false, nameof(RadioButton.Checked))]
    [InlineData(false, false, true, nameof(RadioButton.Checked))]
    [InlineData(false, true, false, nameof(RadioButton.Checked))]
    [InlineData(false, true, true, nameof(RadioButton.Checked))]
    [InlineData(true, false, false, nameof(RadioButton.Checked))]
    [InlineData(true, false, true, nameof(RadioButton.Checked))]
    [InlineData(true, true, false, nameof(RadioButton.Checked))]
    [InlineData(true, true, true, nameof(RadioButton.Checked))]
    [InlineData(false, true, true, "checked")]
    public void RadioButton_Checked_DataBindingOnPropertyChanged_UpdatesGroup(
        bool useBindingSource,
        bool notifyPropertyChanged,
        bool formattingEnabled,
        string propertyName)
    {
        RadioButtonBindingData data = notifyPropertyChanged
            ? new NotifyingRadioButtonBindingData()
            : new RadioButtonBindingData();
        data.Third = true;
        using BindingSource bindingSource = new() { DataSource = data };
        object source = useBindingSource ? bindingSource : data;
        using GroupBox group = new() { BindingContext = new BindingContext() };
        using RadioButton first = new();
        using RadioButton second = new();
        using RadioButton third = new();
        group.Controls.AddRange([first, second, third]);
        Binding firstBinding = first.DataBindings.Add(
            propertyName, source, nameof(data.First), formattingEnabled, DataSourceUpdateMode.OnPropertyChanged);
        Binding secondBinding = second.DataBindings.Add(
            propertyName, source, nameof(data.Second), formattingEnabled, DataSourceUpdateMode.OnPropertyChanged);
        Binding thirdBinding = third.DataBindings.Add(
            propertyName, source, nameof(data.Third), formattingEnabled, DataSourceUpdateMode.OnPropertyChanged);
        first.CreateControl();
        second.CreateControl();
        third.CreateControl();

        Assert.True(firstBinding.IsBinding);
        Assert.True(secondBinding.IsBinding);
        Assert.True(thirdBinding.IsBinding);
        AssertSelection(firstChecked: false, secondChecked: false, thirdChecked: true);

        List<(string Button, bool Checked)> changes = [];
        first.CheckedChanged += (_, _) => changes.Add(("First", first.Checked));
        second.CheckedChanged += (_, _) => changes.Add(("Second", second.Checked));
        third.CheckedChanged += (_, _) => changes.Add(("Third", third.Checked));
        bool secondCheckedWhenThirdUnchecked = false;
        EventHandler handler = (_, _) => secondCheckedWhenThirdUnchecked = second.Checked;
        third.CheckedChanged += handler;

        second.Checked = true;

        third.CheckedChanged -= handler;
        AssertSelection(firstChecked: false, secondChecked: true, thirdChecked: false);
        Assert.True(secondCheckedWhenThirdUnchecked);
        Assert.Equal([("Third", false), ("Second", true)], changes);
        changes.Clear();

        first.Checked = true;

        AssertSelection(firstChecked: true, secondChecked: false, thirdChecked: false);
        Assert.Equal([("Second", false), ("First", true)], changes);
        changes.Clear();

        third.Checked = true;
        third.Checked = true;

        AssertSelection(firstChecked: false, secondChecked: false, thirdChecked: true);
        Assert.Equal([("First", false), ("Third", true)], changes);

        if (notifyPropertyChanged)
        {
            data.Second = true;

            AssertSelection(firstChecked: false, secondChecked: true, thirdChecked: false);
        }

        void AssertSelection(bool firstChecked, bool secondChecked, bool thirdChecked)
        {
            Assert.Equal(firstChecked, first.Checked);
            Assert.Equal(secondChecked, second.Checked);
            Assert.Equal(thirdChecked, third.Checked);
            Assert.Equal(firstChecked, data.First);
            Assert.Equal(secondChecked, data.Second);
            Assert.Equal(thirdChecked, data.Third);
        }
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void RadioButton_Checked_ReentrantSelection_PreservesMutualExclusion(bool selectThird)
    {
        using GroupBox group = new();
        using RadioButton first = new() { Checked = true };
        using RadioButton second = new();
        using RadioButton third = new();
        group.Controls.AddRange([third, first, second]);
        int secondCheckedChangedCount = 0;
        second.CheckedChanged += (_, _) => secondCheckedChangedCount++;
        first.CheckedChanged += (_, _) =>
        {
            Assert.True(second.Checked);
            (selectThird ? third : second).Checked = true;
        };

        second.Checked = true;

        Assert.False(first.Checked);
        Assert.Equal(!selectThird, second.Checked);
        Assert.Equal(selectThird, third.Checked);
        Assert.Equal(selectThird ? 2 : 1, secondCheckedChangedCount);
    }

    [WinFormsTheory]
    [InlineData("Position")]
    [InlineData("ReplaceItem")]
    [InlineData("DataSource")]
    [InlineData("RepeatedItem")]
    public void RadioButton_Checked_DataBindingCurrencyChanges_PreservesNewRecord(string change)
    {
        EqualRadioButtonBindingData original = new() { First = true };
        EqualRadioButtonBindingData next = change == "RepeatedItem" ? original : new();
        BindingList<RadioButtonBindingData> records = [original, next];
        using BindingSource source = new() { DataSource = records };
        using GroupBox group = new() { BindingContext = new BindingContext() };
        using RadioButton first = new();
        using RadioButton second = new();
        using RadioButton third = new();
        group.Controls.AddRange([first, second, third]);
        first.DataBindings.Add(
            nameof(RadioButton.Checked), source, nameof(original.First), true, DataSourceUpdateMode.OnPropertyChanged);
        second.DataBindings.Add(
            nameof(RadioButton.Checked), source, nameof(original.Second), true, DataSourceUpdateMode.OnPropertyChanged);
        third.DataBindings.Add(
            nameof(RadioButton.Checked), source, nameof(original.Third), true, DataSourceUpdateMode.OnPropertyChanged);
        first.CreateControl();
        second.CreateControl();
        third.CreateControl();
        Assert.True(first.Checked);
        first.CheckedChanged += (_, _) =>
        {
            switch (change)
            {
                case "Position":
                case "RepeatedItem":
                    source.Position = 1;
                    break;
                case "ReplaceItem":
                    records[0] = next;
                    break;
                case "DataSource":
                    source.DataSource = new BindingList<RadioButtonBindingData> { next };
                    break;
            }
        };

        second.Checked = true;

        Assert.Same(next, source.Current);
        Assert.False(next.Second);
        Assert.False(first.Checked);
        Assert.False(second.Checked);
        Assert.False(third.Checked);
        Assert.False(original.First);
        Assert.False(original.Second);
        Assert.False(next.First);
        Assert.False(next.Third);
    }

    [WinFormsTheory]
    [InlineData(false, DataSourceUpdateMode.Never)]
    [InlineData(true, DataSourceUpdateMode.Never)]
    [InlineData(false, DataSourceUpdateMode.OnValidation)]
    [InlineData(true, DataSourceUpdateMode.OnValidation)]
    public void RadioButton_Checked_DataBindingWithoutImmediateWrites_PreservesSourceRefresh(
        bool useBindingSource,
        DataSourceUpdateMode updateMode)
    {
        RadioButtonBindingData data = new() { First = true };
        using BindingSource bindingSource = new() { DataSource = data };
        object source = useBindingSource ? bindingSource : data;
        using GroupBox group = new() { BindingContext = new BindingContext() };
        using RadioButton first = new();
        using RadioButton second = new();
        group.Controls.AddRange([first, second]);
        first.DataBindings.Add(
            nameof(RadioButton.Checked), source, nameof(data.First), true, DataSourceUpdateMode.OnPropertyChanged);
        second.DataBindings.Add(nameof(RadioButton.Checked), source, nameof(data.Second), true, updateMode);
        first.CreateControl();
        second.CreateControl();
        Assert.True(first.Checked);

        second.Checked = true;

        Assert.False(first.Checked);
        Assert.False(second.Checked);
        Assert.False(data.First);
        Assert.False(data.Second);
    }

    [WinFormsFact]
    public void RadioButton_Checked_DataBindingAfterSiblingThrows_StillReadsSource()
    {
        NotifyingRadioButtonBindingData data = new() { First = true };
        using GroupBox group = new() { BindingContext = new BindingContext() };
        using RadioButton first = new();
        using RadioButton second = new();
        group.Controls.AddRange([first, second]);
        first.DataBindings.Add(
            nameof(RadioButton.Checked), data, nameof(data.First), true, DataSourceUpdateMode.OnPropertyChanged);
        second.DataBindings.Add(
            nameof(RadioButton.Checked), data, nameof(data.Second), true, DataSourceUpdateMode.OnPropertyChanged);
        first.CreateControl();
        second.CreateControl();
        EventHandler handler = (_, _) => throw new InvalidOperationException();
        first.CheckedChanged += handler;

        Assert.Throws<InvalidOperationException>(() => second.Checked = true);
        first.CheckedChanged -= handler;

        data.Second = true;
        data.Second = false;

        Assert.False(first.Checked);
        Assert.False(second.Checked);
        Assert.False(data.First);
        Assert.False(data.Second);
    }

    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void RadioButton_Checked_DataBindingSourceCallback_PreservesPushProtection(
        bool useBindingSource,
        bool throwOnRead)
    {
        RadioButtonBindingData data = new();
        RadioButtonBindingParent parent = new(data);
        using CallbackBindingSource source = new() { DataSource = data };
        using GroupBox group = new() { BindingContext = new BindingContext() };
        using RadioButton control = new();
        group.Controls.Add(control);
        Binding binding = control.DataBindings.Add(
            nameof(RadioButton.Checked),
            useBindingSource ? source : parent,
            useBindingSource ? nameof(data.Second) : $"{nameof(parent.Child)}.{nameof(data.Second)}",
            true,
            DataSourceUpdateMode.OnPropertyChanged);
        control.CreateControl();
        Assert.True(binding.IsBinding);
        Assert.False(control.Checked);
        List<BindingCompleteEventArgs> completions = [];
        binding.BindingComplete += (_, e) => completions.Add(e);
        bool reading = false;
        int reentrantReads = 0;
        SetReadCallback(() =>
        {
            if (throwOnRead)
            {
                throw new InvalidOperationException("Source read failed.");
            }

            if (reading)
            {
                reentrantReads++;
                return;
            }

            reading = true;
            try
            {
                binding.ReadValue();
            }
            finally
            {
                reading = false;
            }
        });
        data.Second = true;

        Exception exception = Record.Exception(binding.ReadValue);
        SetReadCallback(null);

        Assert.Null(exception);
        BindingCompleteEventArgs completion = Assert.Single(completions);
        Assert.Equal(BindingCompleteContext.ControlUpdate, completion.BindingCompleteContext);
        if (throwOnRead)
        {
            Assert.False(control.Checked);
            Assert.Equal(BindingCompleteState.Exception, completion.BindingCompleteState);
            Assert.IsType<InvalidOperationException>(completion.Exception.GetBaseException());
            completions.Clear();

            binding.ReadValue();

            Assert.True(control.Checked);
            Assert.Equal(BindingCompleteState.Success, Assert.Single(completions).BindingCompleteState);
        }
        else
        {
            Assert.True(control.Checked);
            Assert.Equal(BindingCompleteState.Success, completion.BindingCompleteState);
            Assert.Equal(0, reentrantReads);
        }

        void SetReadCallback(Action callback)
        {
            if (useBindingSource)
            {
                source.ReadCallback = callback;
            }
            else
            {
                parent.ReadCallback = callback;
            }
        }
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void RadioButton_Checked_DataBindingNeverControlUpdates_DoesNotRetainRemovedRecord(bool forceRead)
    {
        using BindingSource source = new();
        using GroupBox group = new() { BindingContext = new BindingContext() };
        using RadioButton control = new();
        group.Controls.Add(control);
        WeakReference removedRecord = BindAndRemoveRecord(source, control, forceRead);

        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true);
        GC.WaitForPendingFinalizers();
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true);

        Assert.False(removedRecord.IsAlive);
        GC.KeepAlive(control);
        GC.KeepAlive(source);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference BindAndRemoveRecord(BindingSource source, RadioButton control, bool forceRead)
        {
            RadioButtonBindingData original = new() { First = true };
            source.DataSource = new BindingList<RadioButtonBindingData> { original, new() };
            Binding binding = control.DataBindings.Add(
                nameof(RadioButton.Checked), source, nameof(original.First), true, DataSourceUpdateMode.OnPropertyChanged);
            control.CreateControl();
            Assert.True(control.Checked);
            WeakReference removedRecord = new(original);
            binding.ControlUpdateMode = ControlUpdateMode.Never;
            if (forceRead)
            {
                binding.ReadValue();
            }

            source.RemoveAt(0);

            return removedRecord;
        }
    }

    [WinFormsFact]
    public void RadioButton_Checked_DataBindingOnValidation_DefersSourceUpdate()
    {
        RadioButtonBindingData data = new() { Third = true };
        using GroupBox group = new() { BindingContext = new BindingContext() };
        using RadioButton first = new();
        using RadioButton second = new();
        using RadioButton third = new();
        group.Controls.AddRange([first, second, third]);
        Binding firstBinding = first.DataBindings.Add(nameof(RadioButton.Checked), data, nameof(data.First));
        Binding secondBinding = second.DataBindings.Add(nameof(RadioButton.Checked), data, nameof(data.Second));
        Binding thirdBinding = third.DataBindings.Add(nameof(RadioButton.Checked), data, nameof(data.Third));
        first.CreateControl();
        second.CreateControl();
        third.CreateControl();
        Assert.True(firstBinding.IsBinding);
        Assert.True(secondBinding.IsBinding);
        Assert.True(thirdBinding.IsBinding);

        second.Checked = true;

        Assert.False(first.Checked);
        Assert.True(second.Checked);
        Assert.False(third.Checked);
        Assert.False(data.First);
        Assert.False(data.Second);
        Assert.True(data.Third);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void RadioButton_Checked_DataBindingDuringSiblingUpdate_AllowsOtherPropertiesAndExplicitReads(bool readChecked)
    {
        NotifyingRadioButtonBindingData data = new() { First = true };
        using GroupBox group = new() { BindingContext = new BindingContext() };
        using RadioButton first = new();
        using RadioButton second = new();
        group.Controls.AddRange([first, second]);
        first.DataBindings.Add(
            nameof(RadioButton.Checked), data, nameof(data.First), true, DataSourceUpdateMode.OnPropertyChanged);
        Binding checkedBinding = second.DataBindings.Add(
            nameof(RadioButton.Checked), data, nameof(data.Second), true, DataSourceUpdateMode.OnPropertyChanged);
        second.DataBindings.Add(nameof(RadioButton.Text), data, nameof(data.First), true);
        first.CreateControl();
        second.CreateControl();
        Assert.Equal(bool.TrueString, second.Text);
        first.CheckedChanged += (_, _) =>
        {
            Assert.Equal(bool.FalseString, second.Text);
            if (readChecked)
            {
                checkedBinding.ReadValue();
            }
        };

        second.Checked = true;

        Assert.False(first.Checked);
        Assert.False(data.First);
        Assert.Equal(!readChecked, second.Checked);
        Assert.Equal(!readChecked, data.Second);
        Assert.Equal(bool.FalseString, second.Text);
    }

    [WinFormsTheory]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(11)]
    public void RadioButton_ToggleSwitch_FontSize_DerivesSwitchGeometry(float fontSize)
    {
        using Font font = new(Control.DefaultFont.FontFamily, fontSize);
        using RadioButton control = new()
        {
            Appearance = Appearance.ToggleSwitch,
            VisualStylesMode = VisualStylesMode.Net11,
            Font = font,
            Text = "Toggle",
            Padding = new Padding(2)
        };

        Rendering.CheckBox.ToggleSwitchMetrics metrics = Rendering.CheckBox.ToggleSwitchMetrics.Create(control);
        Size preferredSize = control.GetPreferredSizeCore(Size.Empty);
        int expectedHeight = Math.Max(
            control.LogicalToDeviceUnits(13),
            (int)(font.Height * 0.9f));

        Assert.Equal(expectedHeight, metrics.SwitchHeight);
        Assert.Equal(2 * expectedHeight, metrics.SwitchWidth);
        Assert.True(metrics.HoverThumbDiameter > metrics.ThumbDiameter);
        Assert.Equal(metrics.GetPreferredSize(control), preferredSize);
    }

    [WinFormsFact]
    public void RadioButton_ToggleSwitch_ModernVisualStyles_PaintsAndAnimates()
    {
        using SystemVisualSettingsTestScope settingsScope = new(clientAreaAnimationEnabled: true);
        using Panel parent = new();
        using RadioButton control = new()
        {
            Appearance = Appearance.ToggleSwitch,
            VisualStylesMode = VisualStylesMode.Net11,
            Text = "Toggle",
            Size = new Size(120, 32)
        };
        parent.Controls.Add(control);
        control.CreateControl();

        using Bitmap bitmap = new(control.Width, control.Height);
        Exception exception = Record.Exception(() => control.DrawToBitmap(bitmap, control.ClientRectangle));
        Assert.Null(exception);

        control.Checked = true;
        Assert.True(control.ToggleSwitchRenderer.IsRunning);
    }

    [WinFormsFact]
    public void RadioButton_ToggleSwitch_RetainsMutualExclusion()
    {
        using Panel parent = new();
        using RadioButton first = new()
        {
            Appearance = Appearance.ToggleSwitch,
            VisualStylesMode = VisualStylesMode.Net11
        };
        using RadioButton second = new()
        {
            Appearance = Appearance.ToggleSwitch,
            VisualStylesMode = VisualStylesMode.Net11
        };
        parent.Controls.Add(first);
        parent.Controls.Add(second);

        first.PerformClick();
        second.PerformClick();

        Assert.False(first.Checked);
        Assert.True(second.Checked);
    }

    [WinFormsFact]
    public void RadioButton_ToggleSwitch_ClassicVisualStyles_UsesClassicFallback()
    {
        using RadioButton classic = new()
        {
            Appearance = Appearance.ToggleSwitch,
            VisualStylesMode = VisualStylesMode.Classic,
            Text = "Toggle"
        };
        using RadioButton normal = new()
        {
            Appearance = Appearance.Normal,
            VisualStylesMode = VisualStylesMode.Classic,
            Text = "Toggle"
        };

        Assert.Equal(normal.GetPreferredSize(Size.Empty), classic.GetPreferredSize(Size.Empty));
    }

    [WinFormsFact]
    public void RadioButton_ToggleSwitch_Dispose_DisposesRenderer()
    {
        using RadioButton control = new()
        {
            Appearance = Appearance.ToggleSwitch,
            VisualStylesMode = VisualStylesMode.Net11
        };
        Assert.NotEqual(IntPtr.Zero, control.Handle);

        _ = control.ToggleSwitchRenderer;
        control.Dispose();

        Assert.Null(control.TestAccessor.Dynamic._toggleSwitchRenderer);
    }

    public static TheoryData<FlatStyle> ModernButtonFlatStyles => new()
    {
        FlatStyle.Standard,
        FlatStyle.Flat,
        FlatStyle.Popup
    };

    [WinFormsTheory]
    [MemberData(nameof(ModernButtonFlatStyles))]
    public void RadioButton_AppearanceButton_ModernVisualStyles_PaintsWithoutThrow(FlatStyle flatStyle)
    {
        using RadioButton control = new()
        {
            Appearance = Appearance.Button,
            FlatStyle = flatStyle,
            Size = new Size(120, 40),
            Checked = true
        };

        control.VisualStylesMode = VisualStylesMode.Net11;

        ButtonInternal.ButtonBaseAdapter adapter = flatStyle switch
        {
            FlatStyle.Standard => control.CreateStandardAdapter(),
            FlatStyle.Popup => control.CreatePopupAdapter(),
            _ => control.CreateFlatAdapter()
        };

        using Bitmap bitmap = new(control.Width, control.Height);
        using Graphics graphics = Graphics.FromImage(bitmap);
        PaintEventArgs e = new(graphics, new Rectangle(Point.Empty, control.Size));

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
    public void RadioButton_AppearanceNormal_ModernVisualStyles_UsesModernAdapter(FlatStyle flatStyle)
    {
        using RadioButton control = new()
        {
            Appearance = Appearance.Normal,
            FlatStyle = flatStyle,
            VisualStylesMode = VisualStylesMode.Net11
        };

        ButtonInternal.ButtonBaseAdapter adapter = flatStyle switch
        {
            FlatStyle.Standard => control.CreateStandardAdapter(),
            FlatStyle.Popup => control.CreatePopupAdapter(),
            _ => control.CreateFlatAdapter()
        };

        Assert.IsType<ButtonInternal.RadioButtonModernAdapter>(adapter);
    }

    [WinFormsFact]
    public void RadioButton_AppearanceChanged_RecreatesModernAdapter()
    {
        using RadioButton control = new()
        {
            Appearance = Appearance.Button,
            VisualStylesMode = VisualStylesMode.Net11
        };

        Assert.IsNotType<ButtonInternal.RadioButtonModernAdapter>(control.Adapter);

        control.Appearance = Appearance.Normal;

        Assert.IsType<ButtonInternal.RadioButtonModernAdapter>(control.Adapter);
    }

    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void RadioButton_ModernGlyph_UsesExplicitBackColorWithoutTintingCheckedGlyph(bool isChecked, bool expectedAccent)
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
        using RadioButton control = new()
        {
            BackColor = backgroundColor,
            UseVisualStyleBackColor = true,
            Checked = isChecked,
            Size = new Size(40, 24),
            VisualStylesMode = VisualStylesMode.Net11
        };
        parent.Controls.Add(control);

        using Bitmap bitmap = new(control.Width, control.Height);
        using Graphics graphics = Graphics.FromImage(bitmap);
        PaintEventArgs e = new(graphics, control.ClientRectangle);

        control.CreateStandardAdapter().PaintUp(
            e,
            isChecked ? CheckState.Checked : CheckState.Unchecked);

        Color backgroundPixel = bitmap.GetPixel(control.Width - 2, control.Height / 2);
        Assert.Equal(backgroundColor.ToArgb(), backgroundPixel.ToArgb());
        Assert.Equal(
            expectedAccent,
            CountPixels(bitmap, accentColor, channelTolerance: 24) > 0);
    }

    [WinFormsFact]
    public void RadioButton_ModernGlyph_UsesExplicitBackColorWhenVisualStyleBackgroundDisabled()
    {
        using Panel parent = new() { BackColor = Color.White };
        using RadioButton control = new()
        {
            BackColor = Color.Aqua,
            Checked = false,
            Text = string.Empty,
            Size = new Size(40, 24),
            VisualStylesMode = VisualStylesMode.Net11
        };

        parent.Controls.Add(control);

        using Bitmap bitmap = new(control.Width, control.Height);
        using Graphics graphics = Graphics.FromImage(bitmap);
        PaintEventArgs e = new(graphics, control.ClientRectangle);

        control.CreateStandardAdapter().PaintUp(e, CheckState.Unchecked);

        Color backgroundPixel = bitmap.GetPixel(control.Width - 2, control.Height / 2);
        Assert.Equal(Color.Aqua.ToArgb(), backgroundPixel.ToArgb());
    }

    [WinFormsFact]
    public void RadioButton_ModernGlyph_InheritedOpaqueBackColor_DoesNotPaintParentBackgroundImage()
    {
        using Bitmap backgroundImage = new(1, 1);
        backgroundImage.SetPixel(0, 0, Color.Blue);
        using GroupBox parent = new()
        {
            BackgroundImage = backgroundImage,
            Size = new Size(80, 50),
            VisualStylesMode = VisualStylesMode.Net11
        };
        using RadioButton control = new()
        {
            Location = new Point(20, 20),
            Size = new Size(40, 24),
            VisualStylesMode = VisualStylesMode.Net11
        };
        parent.Controls.Add(control);

        using Bitmap bitmap = new(control.Width, control.Height);
        using Graphics graphics = Graphics.FromImage(bitmap);
        PaintEventArgs e = new(graphics, control.ClientRectangle);

        control.CreateStandardAdapter().PaintUp(e, CheckState.Unchecked);

        Assert.Equal(parent.BackColor.ToArgb(), bitmap.GetPixel(control.Width - 2, control.Height / 2).ToArgb());
    }

    [WinFormsFact]
    public void RadioButton_ModernGlyph_UsesTranslucentBackColorWhenVisualStyleBackgroundEnabled()
    {
        Color parentBackColor = Color.White;
        Color translucentBackColor = Color.FromArgb(128, Color.Aqua);

        using Panel parent = new() { BackColor = parentBackColor };
        using RadioButton control = new()
        {
            BackColor = translucentBackColor,
            UseVisualStyleBackColor = true,
            Checked = false,
            Text = string.Empty,
            Size = new Size(40, 24),
            VisualStylesMode = VisualStylesMode.Net11
        };

        parent.Controls.Add(control);

        using Bitmap bitmap = new(control.Width, control.Height);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.Clear(parentBackColor);
        PaintEventArgs e = new(graphics, control.ClientRectangle);

        control.CreateStandardAdapter().PaintUp(e, CheckState.Unchecked);

        Color backgroundPixel = bitmap.GetPixel(control.Width - 2, control.Height / 2);
        Color expected = BlendColors(parentBackColor, translucentBackColor);
        Assert.InRange(Math.Abs(backgroundPixel.R - expected.R), 0, 1);
        Assert.InRange(Math.Abs(backgroundPixel.G - expected.G), 0, 1);
        Assert.InRange(Math.Abs(backgroundPixel.B - expected.B), 0, 1);
    }

    [WinFormsFact]
    public void RadioButton_ModernGlyph_RightToLeftHovered_DoesNotClipAtRightEdge()
    {
        using Panel parent = new() { BackColor = Color.Magenta };
        using RadioButton control = new()
        {
            RightToLeft = RightToLeft.Yes,
            Size = new Size(40, 24),
            VisualStylesMode = VisualStylesMode.Net11
        };
        control.FlatAppearance.BorderColor = Color.Black;
        parent.Controls.Add(control);

        control.TestAccessor.Dynamic.OnMouseEnter(EventArgs.Empty);
        control.RadioGlyphRenderer.SetInteractionState(hovered: true, focused: false);
        control.RadioGlyphRenderer.EndAnimation();
        using Bitmap bitmap = new(control.Width, control.Height);
        using Graphics graphics = Graphics.FromImage(bitmap);
        PaintEventArgs e = new(graphics, control.ClientRectangle);

        control.CreateStandardAdapter().PaintOver(e, CheckState.Unchecked);

        for (int y = 0; y < bitmap.Height; y++)
        {
            Assert.Equal(parent.BackColor.ToArgb(), bitmap.GetPixel(bitmap.Width - 1, y).ToArgb());
        }
    }

    [WinFormsTheory]
    [InlineData(96, false, false, true)]
    [InlineData(96, true, false, true)]
    [InlineData(96, false, true, true)]
    [InlineData(96, true, true, true)]
    [InlineData(96, false, false, false)]
    [InlineData(96, true, true, false)]
    [InlineData(144, false, false, true)]
    [InlineData(192, true, false, true)]
    public void RadioButton_InheritedNet11_OnPaint_GlyphIsConsistentAcrossFlatStyles(
        int deviceDpi,
        bool hovered,
        bool isChecked,
        bool enabled)
    {
        RemoteExecutor.Invoke(static (dpiValue, hoveredValue, checkedValue, enabledValue) =>
        {
            Assert.True(Application.SetHighDpiMode(HighDpiMode.PerMonitorV2));
            Assert.True(ScaleHelper.IsThreadPerMonitorV2Aware);
            int dpi = int.Parse(dpiValue);
            bool isHovered = bool.Parse(hoveredValue);
            using SystemVisualSettingsTestScope settingsScope = new(clientAreaAnimationEnabled: false);
            using Form form = new()
            {
                AutoScaleMode = AutoScaleMode.None,
                VisualStylesMode = VisualStylesMode.Net11,
                BackColor = Color.Magenta
            };

            Size bitmapSize = new(80 * dpi / 96, 40 * dpi / 96);
            using Bitmap standard = new(bitmapSize.Width, bitmapSize.Height);
            using Bitmap flat = new(bitmapSize.Width, bitmapSize.Height);
            using Bitmap popup = new(bitmapSize.Width, bitmapSize.Height);
            PaintGlyph(standard, FlatStyle.Standard);
            PaintGlyph(flat, FlatStyle.Flat);
            PaintGlyph(popup, FlatStyle.Popup);

            Assert.True(CountPixels(standard, form.BackColor) < standard.Width * standard.Height);
            for (int y = 0; y < standard.Height; y++)
            {
                for (int x = 0; x < standard.Width; x++)
                {
                    Assert.Equal(standard.GetPixel(x, y), flat.GetPixel(x, y));
                    Assert.Equal(standard.GetPixel(x, y), popup.GetPixel(x, y));
                }
            }

            void PaintGlyph(Bitmap bitmap, FlatStyle style)
            {
                using RadioButton control = new()
                {
                    AutoSize = false,
                    AutoCheck = false,
                    FlatStyle = style,
                    VisualStylesMode = VisualStylesMode.Inherit,
                    Checked = bool.Parse(checkedValue),
                    Enabled = bool.Parse(enabledValue),
                    Text = string.Empty,
                    Size = bitmapSize,
                    BackColor = form.BackColor
                };
                form.Controls.Add(control);
                control.DeviceDpiInternal = dpi;
                control.FlatAppearance.BorderColor = Color.Lime;
                Assert.Equal(dpi, control.DeviceDpi);
                Assert.IsType<ButtonInternal.RadioButtonModernAdapter>(control.Adapter);
                Assert.False(control.Focused);
                if (isHovered)
                {
                    control.TestAccessor.Dynamic.OnMouseEnter(EventArgs.Empty);
                }

                control.RadioGlyphRenderer.SetInteractionState(isHovered, focused: false);
                control.RadioGlyphRenderer.EndAnimation();
                using Graphics graphics = Graphics.FromImage(bitmap);
                graphics.Clear(form.BackColor);
                graphics.PixelOffsetMode = PixelOffsetMode.HighSpeed;
                using PaintEventArgs e = new(graphics, control.ClientRectangle);

                control.TestAccessor.Dynamic.OnPaint(e);

                Assert.Equal(PixelOffsetMode.HighSpeed, graphics.PixelOffsetMode);
            }
        }, deviceDpi.ToString(), hovered.ToString(), isChecked.ToString(), enabled.ToString()).Dispose();
    }

    [WinFormsTheory]
    [InlineData(96, 16, 1)]
    [InlineData(120, 20, 1)]
    [InlineData(144, 24, 2)]
    [InlineData(192, 32, 2)]
    public void RadioButton_ModernGlyph_HoveredBorderStaysInsideBounds(
        int deviceDpi,
        int glyphSize,
        int borderThickness)
    {
        RemoteExecutor.Invoke(static (dpiValue, sizeValue, thicknessValue) =>
        {
            Assert.True(Application.SetHighDpiMode(HighDpiMode.PerMonitorV2));
            Assert.True(ScaleHelper.IsThreadPerMonitorV2Aware);
            int size = int.Parse(sizeValue);
            int thickness = int.Parse(thicknessValue);
            using RadioButton control = new() { DeviceDpiInternal = int.Parse(dpiValue) };
            Assert.Equal(int.Parse(dpiValue), control.DeviceDpi);
            Rectangle bounds = new(4, 4, size, size);
            using Bitmap bitmap = new(size + 8, size + 8);
            using Graphics graphics = Graphics.FromImage(bitmap);
            graphics.Clear(Color.Magenta);
            graphics.PixelOffsetMode = PixelOffsetMode.Default;
            graphics.SmoothingMode = SmoothingMode.None;

            control.RadioGlyphRenderer.DrawGlyph(
                graphics,
                bounds,
                enabled: true,
                hovered: true,
                focused: false,
                customOnColor: null,
                customBorderColor: Color.Lime);

            Color borderColor = SystemInformation.HighContrast ? SystemColors.WindowText : Color.Lime;
            Color fillColor = SystemInformation.HighContrast
                ? SystemColors.Window
                : Application.IsDarkModeEnabled
                    ? Color.FromArgb(0x2D, 0x2D, 0x2D)
                    : Color.White;
            int center = 4 + (size / 2);
            for (int offset = 0; offset <= thickness; offset++)
            {
                Color expected = offset < thickness ? borderColor : fillColor;
                Color other = offset < thickness ? fillColor : borderColor;
                AssertEdgeColor(expected, other, bitmap.GetPixel(center, bounds.Top + offset));
                AssertEdgeColor(expected, other, bitmap.GetPixel(center, bounds.Bottom - 1 - offset));
                AssertEdgeColor(expected, other, bitmap.GetPixel(bounds.Left + offset, center));
                AssertEdgeColor(expected, other, bitmap.GetPixel(bounds.Right - 1 - offset, center));
            }

            for (int y = 0; y < bitmap.Height; y++)
            {
                for (int x = 0; x < bitmap.Width; x++)
                {
                    if (!bounds.Contains(x, y))
                    {
                        Assert.Equal(Color.Magenta.ToArgb(), bitmap.GetPixel(x, y).ToArgb());
                    }
                }
            }

            Assert.Equal(PixelOffsetMode.Default, graphics.PixelOffsetMode);
            Assert.Equal(SmoothingMode.None, graphics.SmoothingMode);

            static void AssertEdgeColor(Color expected, Color other, Color actual)
            {
                // Curved edges are antialiased; the intended color must cover most of each sampled pixel.
                int expectedDistance = ColorDistance(expected, actual);
                int otherDistance = ColorDistance(other, actual);
                Assert.True(
                    expectedDistance < otherDistance,
                    $"Expected {actual} to be closer to {expected} than {other}.");
            }

            static int ColorDistance(Color first, Color second)
                => Math.Abs(first.R - second.R) + Math.Abs(first.G - second.G) + Math.Abs(first.B - second.B);
        }, deviceDpi.ToString(), glyphSize.ToString(), borderThickness.ToString()).Dispose();
    }

    [WinFormsFact]
    public void RadioButton_ModernGlyph_DefaultCheckedColorUsesWindowsAccent()
    {
        if (SystemInformation.HighContrast)
        {
            return;
        }

        using RadioButton control = new() { VisualStylesMode = VisualStylesMode.Net11 };
        Rendering.RadioButton.AnimatedRadioGlyphRenderer renderer = control.RadioGlyphRenderer;
        renderer.NotifyCheckedChanged(newChecked: true);
        using Bitmap bitmap = new(24, 24);
        using Graphics graphics = Graphics.FromImage(bitmap);

        renderer.DrawGlyph(
            graphics,
            new Rectangle(4, 4, 16, 16),
            enabled: true,
            hovered: false,
            focused: false,
            customOnColor: null,
            customBorderColor: null);

        Assert.True(CountPixels(bitmap, Application.SystemVisualSettings.AccentColor) > 0);
    }

    [WinFormsFact]
    public void RadioButton_ModernGlyph_TransparentBackColor_CheckedUsesWindowsAccent()
    {
        if (SystemInformation.HighContrast)
        {
            return;
        }

        using Panel parent = new() { BackColor = Color.White };
        using RadioButton control = new()
        {
            BackColor = Color.Transparent,
            Checked = true,
            Size = new Size(40, 24),
            VisualStylesMode = VisualStylesMode.Net11
        };
        parent.Controls.Add(control);

        using Bitmap bitmap = new(control.Width, control.Height);
        using Graphics graphics = Graphics.FromImage(bitmap);
        PaintEventArgs e = new(graphics, control.ClientRectangle);

        control.CreateStandardAdapter().PaintUp(e, CheckState.Checked);

        Assert.True(
            CountPixels(
                bitmap,
                Application.SystemVisualSettings.AccentColor,
                channelTolerance: 24) > 0);
    }

    [WinFormsTheory]
    [InlineData(0xFF, 0xB9, 0x00, 0, 0, 0)]
    [InlineData(0x00, 0x66, 0xCC, 255, 255, 255)]
    [InlineData(0x4D, 0x4D, 0x4D, 255, 255, 255)]
    public void RadioButton_ModernGlyph_AccentUsesReadableDot(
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

        using RadioButton control = new() { VisualStylesMode = VisualStylesMode.Net11 };
        Rendering.RadioButton.AnimatedRadioGlyphRenderer renderer = control.RadioGlyphRenderer;
        renderer.NotifyCheckedChanged(newChecked: true);
        using Bitmap bitmap = new(24, 24);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Color accent = Color.FromArgb(accentR, accentG, accentB);

        renderer.DrawGlyph(
            graphics,
            new Rectangle(4, 4, 16, 16),
            enabled: true,
            hovered: false,
            focused: false,
            customOnColor: accent,
            customBorderColor: null);

        Assert.True(CountPixels(bitmap, Color.FromArgb(expectedR, expectedG, expectedB)) > 0);
    }

    [WinFormsFact]
    public void RadioButton_ModernGlyph_HoverAndFocusUseIndependentAnimationChannels()
    {
        using SystemVisualSettingsTestScope settingsScope = new(clientAreaAnimationEnabled: true);
        using RadioButton control = new() { VisualStylesMode = VisualStylesMode.Net11 };
        Rendering.RadioButton.AnimatedRadioGlyphRenderer renderer = control.RadioGlyphRenderer;
        renderer.SetInteractionState(hovered: false, focused: false);

        renderer.SetInteractionState(hovered: true, focused: false);
        renderer.EndAnimation();

        Assert.Equal(1f, (float)renderer.TestAccessor.Dynamic._hoverCurrent);
        Assert.Equal(0f, (float)renderer.TestAccessor.Dynamic._focusCurrent);

        renderer.SetInteractionState(hovered: false, focused: true);

        Assert.True(renderer.IsRunning);
        Assert.Equal(0f, (float)renderer.TestAccessor.Dynamic._hoverTarget);
        Assert.Equal(1f, (float)renderer.TestAccessor.Dynamic._focusTarget);
    }

    [WinFormsFact]
    public void RadioButton_ModernGlyph_EndAnimation_StopsAndSettles()
    {
        using SystemVisualSettingsTestScope settingsScope = new(clientAreaAnimationEnabled: true);
        using RadioButton control = new() { VisualStylesMode = VisualStylesMode.Net11 };
        Assert.NotEqual(IntPtr.Zero, control.Handle);

        Rendering.RadioButton.AnimatedRadioGlyphRenderer renderer = control.RadioGlyphRenderer;
        renderer.NotifyCheckedChanged(newChecked: false);
        renderer.NotifyCheckedChanged(newChecked: true);
        Assert.True(renderer.IsRunning);

        renderer.EndAnimation();

        Assert.False(renderer.IsRunning);
    }

    private static int CountPixels(Bitmap bitmap, Color color)
        => CountPixels(bitmap, color, channelTolerance: 0);

    private static Color BlendColors(Color background, Color overlay)
    {
        int alpha = overlay.A;
        int inverseAlpha = byte.MaxValue - alpha;

        int red = ((overlay.R * alpha) + (background.R * inverseAlpha) + 127) / 255;
        int green = ((overlay.G * alpha) + (background.G * inverseAlpha) + 127) / 255;
        int blue = ((overlay.B * alpha) + (background.B * inverseAlpha) + 127) / 255;

        return Color.FromArgb(red, green, blue);
    }

    private static int CountPixels(Bitmap bitmap, Color color, int channelTolerance)
    {
        int count = 0;

        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                Color pixel = bitmap.GetPixel(x, y);
                if (Math.Abs(pixel.R - color.R) <= channelTolerance
                    && Math.Abs(pixel.G - color.G) <= channelTolerance
                    && Math.Abs(pixel.B - color.B) <= channelTolerance)
                {
                    count++;
                }
            }
        }

        return count;
    }

    [WinFormsFact]
    public void RadioButton_Ctor_Default()
    {
        using SubRadioButton control = new();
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
        Assert.Equal(new Size(14, 13), control.PreferredSize);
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
        Assert.False(control.TabStop);
        Assert.Empty(control.Text);
        Assert.Equal(ContentAlignment.MiddleLeft, control.TextAlign);
        Assert.Equal(TextImageRelation.Overlay, control.TextImageRelation);
        Assert.Equal(0, control.Top);
        Assert.Null(control.TopLevelControl);
        Assert.True(control.UseCompatibleTextRendering);
        Assert.True(control.UseMnemonic);
        Assert.True(control.UseVisualStyleBackColor);
        Assert.False(control.UseWaitCursor);
        Assert.True(control.Visible);
        Assert.Equal(104, control.Width);

        Assert.False(control.IsHandleCreated);
    }

    [WinFormsFact]
    public void RadioButton_CreateParams_GetDefault_ReturnsExpected()
    {
        using SubRadioButton control = (SubRadioButton)CreateButton();
        CreateParams createParams = control.CreateParams;
        Assert.Null(createParams.Caption);
        Assert.Equal("Button", createParams.ClassName);
        Assert.Equal(0x8, createParams.ClassStyle);
        Assert.Equal(0, createParams.ExStyle);
        Assert.Equal(24, createParams.Height);
        Assert.Equal(IntPtr.Zero, createParams.Parent);
        Assert.Null(createParams.Param);
        Assert.Equal(0x5600000B, createParams.Style);
        Assert.Equal(104, createParams.Width);
        Assert.Equal(0, createParams.X);
        Assert.Equal(0, createParams.Y);
        Assert.Same(createParams, control.CreateParams);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(true, 0x5600000B)]
    [InlineData(false, 0x5600000B)]
    public void RadioButton_CreateParams_GetUserPaint_ReturnsExpected(bool userPaint, int expectedStyle)
    {
        using SubRadioButton control = (SubRadioButton)CreateButton();
        control.SetStyle(ControlStyles.UserPaint, userPaint);

        CreateParams createParams = control.CreateParams;
        Assert.Null(createParams.Caption);
        Assert.Equal("Button", createParams.ClassName);
        Assert.Equal(0x8, createParams.ClassStyle);
        Assert.Equal(0, createParams.ExStyle);
        Assert.Equal(24, createParams.Height);
        Assert.Equal(IntPtr.Zero, createParams.Parent);
        Assert.Null(createParams.Param);
        Assert.Equal(expectedStyle, createParams.Style);
        Assert.Equal(104, createParams.Width);
        Assert.Equal(0, createParams.X);
        Assert.Equal(0, createParams.Y);
        Assert.Same(createParams, control.CreateParams);
        Assert.False(control.IsHandleCreated);
    }

    // Undefined values, including combinations of declared alignments, are rejected and keep the previously set alignment.
    [WinFormsTheory]
    [InvalidEnumData<ContentAlignment>]
    [MemberData(nameof(ContentAlignmentTestData.UndefinedCombinations), MemberType = typeof(ContentAlignmentTestData))]
    public void RadioButton_CheckAlign_SetInvalidValue_ThrowsInvalidEnumArgumentException(ContentAlignment value)
    {
        using RadioButton control = new();
        control.CheckAlign = ContentAlignment.BottomRight;
        Assert.Throws<InvalidEnumArgumentException>("value", () => control.CheckAlign = value);
        Assert.Equal(ContentAlignment.BottomRight, control.CheckAlign);
    }

    public static TheoryData<ContentAlignment> CheckAlignData =>
    [
        ContentAlignment.TopLeft,
        ContentAlignment.TopRight,
        ContentAlignment.BottomCenter,
        ContentAlignment.BottomLeft,
        ContentAlignment.BottomRight,
        ContentAlignment.MiddleLeft,
        ContentAlignment.MiddleRight,
        ContentAlignment.TopCenter,
        ContentAlignment.MiddleCenter
    ];

    [WinFormsTheory]
    [MemberData(nameof(CheckAlignData))]
    public void RadioButton_CheckAlign_Set_GetReturnsExpected(ContentAlignment value)
    {
        using RadioButton control = new();
        control.CheckAlign = value;
        control.CheckAlign.Should().Be(value);

        // Set same.
        control.CheckAlign = value;
        control.CheckAlign.Should().Be(value);
    }

    [WinFormsTheory]
    [BoolData]
    public void RadioRadioButton_TabStop_Set_GetReturnsExpected(bool value)
    {
        using RadioButton control = new()
        {
            TabStop = value
        };
        Assert.Equal(value, control.TabStop);
        Assert.False(control.IsHandleCreated);

        // Set same.
        control.TabStop = value;
        Assert.Equal(value, control.TabStop);
        Assert.False(control.IsHandleCreated);

        // Set different.
        control.TabStop = value;
        Assert.Equal(value, control.TabStop);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsTheory]
    [BoolData]
    public void RadioRadioButton_TabStop_SetWithHandle_GetReturnsExpected(bool value)
    {
        using RadioButton control = new();
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        int invalidatedCallCount = 0;
        control.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        control.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        control.HandleCreated += (sender, e) => createdCallCount++;

        control.TabStop = value;
        Assert.Equal(value, control.TabStop);
        Assert.True(control.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);

        // Set same.
        control.TabStop = value;
        Assert.Equal(value, control.TabStop);
        Assert.True(control.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);

        // Set different.
        control.TabStop = value;
        Assert.Equal(value, control.TabStop);
        Assert.True(control.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    [WinFormsFact]
    public void RadioRadioButton_TabStop_SetWithHandler_CallsTabStopChanged()
    {
        using RadioButton control = new()
        {
            TabStop = true
        };
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };
        control.TabStopChanged += handler;

        // Set different.
        control.TabStop = false;
        Assert.False(control.TabStop);
        Assert.Equal(1, callCount);

        // Set same.
        control.TabStop = false;
        Assert.False(control.TabStop);
        Assert.Equal(1, callCount);

        // Set different.
        control.TabStop = true;
        Assert.True(control.TabStop);
        Assert.Equal(2, callCount);

        // Remove handler.
        control.TabStopChanged -= handler;
        control.TabStop = false;
        Assert.False(control.TabStop);
        Assert.Equal(2, callCount);
    }

    public static IEnumerable<TheoryDataRow<bool, FlatStyle, ContentAlignment>> TextAlign_Set_TestData()
    {
        foreach (bool autoSize in new bool[] { true, false })
        {
            foreach (FlatStyle flatStyle in Enum.GetValues(typeof(FlatStyle)))
            {
                foreach (ContentAlignment value in Enum.GetValues(typeof(ContentAlignment)))
                {
                    yield return new(autoSize, flatStyle, value);
                }
            }
        }
    }

    [WinFormsTheory]
    [MemberData(nameof(TextAlign_Set_TestData))]
    public void RadioRadioButton_TextAlign_Set_GetReturnsExpected(bool autoSize, FlatStyle flatStyle, ContentAlignment value)
    {
        using SubRadioButton control = new()
        {
            AutoSize = autoSize,
            FlatStyle = flatStyle
        };
        int layoutCallCount = 0;
        control.Layout += (sender, e) => layoutCallCount++;

        control.TextAlign = value;
        Assert.Equal(value, control.TextAlign);
        Assert.Equal(0, layoutCallCount);
        Assert.False(control.IsHandleCreated);

        // Set same.
        control.TextAlign = value;
        Assert.Equal(value, control.TextAlign);
        Assert.Equal(0, layoutCallCount);
        Assert.False(control.IsHandleCreated);
    }

    public static IEnumerable<TheoryDataRow<bool, FlatStyle, ContentAlignment, int, int>> TextAlign_SetWithHandle_TestData()
    {
        foreach (bool autoSize in new bool[] { true, false })
        {
            foreach (ContentAlignment value in Enum.GetValues(typeof(ContentAlignment)))
            {
                int expectedCallCount = value == ContentAlignment.MiddleLeft ? 0 : 1;
                yield return new(autoSize, FlatStyle.Flat, value, expectedCallCount, 0);
                yield return new(autoSize, FlatStyle.Popup, value, expectedCallCount, 0);
                yield return new(autoSize, FlatStyle.Standard, value, expectedCallCount, 0);
                yield return new(autoSize, FlatStyle.System, value, expectedCallCount, expectedCallCount);
            }
        }
    }

    [WinFormsTheory]
    [MemberData(nameof(TextAlign_SetWithHandle_TestData))]
    public void RadioRadioButton_TextAlign_SetWithHandle_GetReturnsExpected(bool autoSize, FlatStyle flatStyle, ContentAlignment value, int expectedInvalidatedCallCount, int expectedStyleChangedCallCount)
    {
        using SubRadioButton control = new()
        {
            AutoSize = autoSize,
            FlatStyle = flatStyle
        };
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        int invalidatedCallCount = 0;
        control.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        control.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        control.HandleCreated += (sender, e) => createdCallCount++;
        int layoutCallCount = 0;
        control.Layout += (sender, e) => layoutCallCount++;

        control.TextAlign = value;
        Assert.Equal(value, control.TextAlign);
        Assert.Equal(0, layoutCallCount);
        Assert.True(control.IsHandleCreated);
        Assert.Equal(expectedInvalidatedCallCount, invalidatedCallCount);
        Assert.Equal(expectedStyleChangedCallCount, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);

        // Set same.
        control.TextAlign = value;
        Assert.Equal(value, control.TextAlign);
        Assert.Equal(0, layoutCallCount);
        Assert.True(control.IsHandleCreated);
        Assert.Equal(expectedInvalidatedCallCount, invalidatedCallCount);
        Assert.Equal(expectedStyleChangedCallCount, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    [WinFormsTheory]
    [InvalidEnumData<ContentAlignment>]
    public void RadioRadioButton_TextAlign_SetInvalidValue_ThrowsInvalidEnumArgumentException(ContentAlignment value)
    {
        using SubRadioButton control = new();
        Assert.Throws<InvalidEnumArgumentException>("value", () => control.TextAlign = value);
    }

    [WinFormsTheory]
    [EnumData<FlatStyle>]
    public void RadioButton_CreateAccessibilityInstance_Invoke_ReturnsExpected_IfHandleIsCreated(FlatStyle flatStyle)
    {
        using SubRadioButton control = new()
        {
            FlatStyle = flatStyle
        };

        control.CreateControl();
        Assert.True(control.IsHandleCreated);
        RadioButton.RadioButtonAccessibleObject instance = Assert.IsType<RadioButton.RadioButtonAccessibleObject>(control.CreateAccessibilityInstance());
        Assert.True(control.IsHandleCreated);
        Assert.NotNull(instance);
        Assert.Same(control, instance.Owner);
        Assert.NotEmpty(instance.DefaultAction);
        Assert.Equal(AccessibleStates.Focusable, instance.State);
        Assert.Equal(AccessibleRole.RadioButton, instance.Role);
        Assert.NotSame(control.CreateAccessibilityInstance(), instance);
        Assert.NotSame(control.AccessibilityObject, instance);
    }

    [WinFormsTheory]
    [EnumData<FlatStyle>]
    public void RadioButton_CreateAccessibilityInstance_Invoke_ReturnsExpected_IfHandleIsNotCreated(FlatStyle flatStyle)
    {
        using SubRadioButton control = new()
        {
            FlatStyle = flatStyle
        };

        Assert.False(control.IsHandleCreated);
        RadioButton.RadioButtonAccessibleObject instance = Assert.IsType<RadioButton.RadioButtonAccessibleObject>(control.CreateAccessibilityInstance());
        Assert.False(control.IsHandleCreated);
        Assert.NotNull(instance);
        Assert.Same(control, instance.Owner);
        Assert.NotEmpty(instance.DefaultAction);
        Assert.Equal(AccessibleStates.None, instance.State);
        Assert.Equal(AccessibleRole.RadioButton, instance.Role);
        Assert.NotSame(control.CreateAccessibilityInstance(), instance);
        Assert.NotSame(control.AccessibilityObject, instance);
    }

    [WinFormsTheory]
    [EnumData<FlatStyle>]
    public void RadioButton_CreateAccessibilityInstance_InvokeWithCustomRole_ReturnsExpected_IfHandleIsCreated(FlatStyle flatStyle)
    {
        using SubRadioButton control = new()
        {
            FlatStyle = flatStyle,
            AccessibleRole = AccessibleRole.HelpBalloon
        };

        control.CreateControl();
        Assert.True(control.IsHandleCreated);
        RadioButton.RadioButtonAccessibleObject instance = Assert.IsType<RadioButton.RadioButtonAccessibleObject>(control.CreateAccessibilityInstance());
        Assert.True(control.IsHandleCreated);
        Assert.NotNull(instance);
        Assert.Same(control, instance.Owner);
        Assert.NotEmpty(instance.DefaultAction);
        Assert.Equal(AccessibleStates.Focusable, instance.State);
        Assert.Equal(AccessibleRole.HelpBalloon, instance.Role);
        Assert.NotSame(control.CreateAccessibilityInstance(), instance);
        Assert.NotSame(control.AccessibilityObject, instance);
    }

    [WinFormsTheory]
    [EnumData<FlatStyle>]
    public void RadioButton_CreateAccessibilityInstance_InvokeWithCustomRole_ReturnsExpected_IfHandleIsNotCreated(FlatStyle flatStyle)
    {
        using SubRadioButton control = new()
        {
            FlatStyle = flatStyle,
            AccessibleRole = AccessibleRole.HelpBalloon
        };

        Assert.False(control.IsHandleCreated);
        RadioButton.RadioButtonAccessibleObject instance = Assert.IsType<RadioButton.RadioButtonAccessibleObject>(control.CreateAccessibilityInstance());
        Assert.False(control.IsHandleCreated);
        Assert.NotNull(instance);
        Assert.Same(control, instance.Owner);
        Assert.NotEmpty(instance.DefaultAction);
        Assert.Equal(AccessibleStates.None, instance.State);
        Assert.Equal(AccessibleRole.HelpBalloon, instance.Role);
        Assert.NotSame(control.CreateAccessibilityInstance(), instance);
        Assert.NotSame(control.AccessibilityObject, instance);
    }

    [WinFormsTheory]
    [InlineData(FlatStyle.Flat, "", true, AccessibleStates.Focusable)]
    [InlineData(FlatStyle.Popup, "", true, AccessibleStates.Focusable)]
    [InlineData(FlatStyle.Standard, "", true, AccessibleStates.Focusable)]
    [InlineData(FlatStyle.System, "", true, AccessibleStates.Focusable)]
    [InlineData(FlatStyle.Flat, "Description", true, AccessibleStates.Focusable)]
    [InlineData(FlatStyle.Popup, "Description", true, AccessibleStates.Focusable)]
    [InlineData(FlatStyle.Standard, "Description", true, AccessibleStates.Focusable)]
    [InlineData(FlatStyle.System, "Description", true, AccessibleStates.Focusable)]
    [InlineData(FlatStyle.Flat, "", false, AccessibleStates.None)]
    [InlineData(FlatStyle.Popup, "", false, AccessibleStates.None)]
    [InlineData(FlatStyle.Standard, "", false, AccessibleStates.None)]
    [InlineData(FlatStyle.System, "", false, AccessibleStates.None)]
    [InlineData(FlatStyle.Flat, "Description", false, AccessibleStates.None)]
    [InlineData(FlatStyle.Popup, "Description", false, AccessibleStates.None)]
    [InlineData(FlatStyle.Standard, "Description", false, AccessibleStates.None)]
    [InlineData(FlatStyle.System, "Description", false, AccessibleStates.None)]
    public void RadioButton_CreateAccessibilityInstance_InvokeWithCustomDefaultActionDescription_ReturnsExpected(FlatStyle flatStyle, string defaultActionDescription, bool createControl, AccessibleStates expectedAccessibleStates)
    {
        using SubRadioButton control = new()
        {
            FlatStyle = flatStyle,
            AccessibleDefaultActionDescription = defaultActionDescription
        };

        if (createControl)
        {
            control.CreateControl();
        }

        Assert.Equal(createControl, control.IsHandleCreated);
        RadioButton.RadioButtonAccessibleObject instance = Assert.IsType<RadioButton.RadioButtonAccessibleObject>(control.CreateAccessibilityInstance());
        Assert.Equal(createControl, control.IsHandleCreated);
        Assert.NotNull(instance);
        Assert.Same(control, instance.Owner);
        Assert.Equal(defaultActionDescription, instance.DefaultAction);
        Assert.Equal(expectedAccessibleStates, instance.State);
        Assert.Equal(AccessibleRole.RadioButton, instance.Role);
        Assert.NotSame(control.CreateAccessibilityInstance(), instance);
        Assert.NotSame(control.AccessibilityObject, instance);
    }

    [WinFormsTheory]
    [EnumData<FlatStyle>]
    public void RadioButton_CreateAccessibilityInstance_InvokeChecked_ReturnsExpected_IfHandleIsCreated(FlatStyle flatStyle)
    {
        using SubRadioButton control = new()
        {
            FlatStyle = flatStyle,
            Checked = true
        };

        control.CreateControl();
        Assert.True(control.IsHandleCreated);
        RadioButton.RadioButtonAccessibleObject instance = Assert.IsType<RadioButton.RadioButtonAccessibleObject>(control.CreateAccessibilityInstance());
        Assert.True(control.IsHandleCreated);
        Assert.NotNull(instance);
        Assert.Same(control, instance.Owner);
        Assert.NotEmpty(instance.DefaultAction);
        Assert.Equal(AccessibleStates.Focusable | AccessibleStates.Checked, instance.State);
        Assert.Equal(AccessibleRole.RadioButton, instance.Role);
        Assert.NotSame(control.CreateAccessibilityInstance(), instance);
        Assert.NotSame(control.AccessibilityObject, instance);
    }

    [WinFormsTheory]
    [EnumData<FlatStyle>]
    public void RadioButton_CreateAccessibilityInstance_InvokeChecked_ReturnsExpected_IfHandleIsNotCreated(FlatStyle flatStyle)
    {
        using SubRadioButton control = new()
        {
            FlatStyle = flatStyle,
            Checked = true
        };

        Assert.False(control.IsHandleCreated);
        RadioButton.RadioButtonAccessibleObject instance = Assert.IsType<RadioButton.RadioButtonAccessibleObject>(control.CreateAccessibilityInstance());
        Assert.False(control.IsHandleCreated);
        Assert.NotNull(instance);
        Assert.Same(control, instance.Owner);
        Assert.NotEmpty(instance.DefaultAction);
        Assert.Equal(AccessibleStates.Checked, instance.State);
        Assert.Equal(AccessibleRole.RadioButton, instance.Role);
        Assert.NotSame(control.CreateAccessibilityInstance(), instance);
        Assert.NotSame(control.AccessibilityObject, instance);
    }

    [WinFormsTheory]
    [EnumData<FlatStyle>]
    public void RadioButton_CreateAccessibilityInstance_InvokeDoDefaultAction_CallsOnClick_IfHandleIsCreated(FlatStyle flatStyle)
    {
        using SubRadioButton control = new()
        {
            FlatStyle = flatStyle
        };

        control.CreateControl();
        int callCount = 0;
        control.Click += (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };
        RadioButton.RadioButtonAccessibleObject instance = Assert.IsType<RadioButton.RadioButtonAccessibleObject>(control.CreateAccessibilityInstance());
        instance.DoDefaultAction();
        Assert.Equal(1, callCount);
    }

    [WinFormsTheory]
    [EnumData<FlatStyle>]
    public void RadioButton_CreateAccessibilityInstance_InvokeDoDefaultAction_CallsOnClick_IfHandleIsNotCreated(FlatStyle flatStyle)
    {
        using SubRadioButton control = new()
        {
            FlatStyle = flatStyle
        };

        int callCount = 0;
        control.Click += (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };
        RadioButton.RadioButtonAccessibleObject instance = Assert.IsType<RadioButton.RadioButtonAccessibleObject>(control.CreateAccessibilityInstance());
        instance.DoDefaultAction();
        Assert.Equal(0, callCount);
    }

    [WinFormsFact]
    public void RadioButton_GetAutoSizeMode_Invoke_ReturnsExpected()
    {
        using SubRadioButton control = new();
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
    [InlineData(ControlStyles.StandardDoubleClick, true)]
    [InlineData(ControlStyles.AllPaintingInWmPaint, true)]
    [InlineData(ControlStyles.CacheText, true)]
    [InlineData(ControlStyles.EnableNotifyMessage, false)]
    [InlineData(ControlStyles.DoubleBuffer, false)]
    [InlineData(ControlStyles.OptimizedDoubleBuffer, true)]
    [InlineData(ControlStyles.UseTextForAccessibility, true)]
    [InlineData((ControlStyles)0, true)]
    [InlineData((ControlStyles)int.MaxValue, false)]
    [InlineData((ControlStyles)(-1), false)]
    public void RadioButton_GetStyle_Invoke_ReturnsExpected(ControlStyles flag, bool expected)
    {
        using SubRadioButton control = new();
        Assert.Equal(expected, control.GetStyle(flag));

        // Call again to test caching.
        Assert.Equal(expected, control.GetStyle(flag));
    }

    [WinFormsFact]
    public void RadioButton_GetTopLevel_Invoke_ReturnsExpected()
    {
        using SubRadioButton control = new();
        Assert.False(control.GetTopLevel());
    }

    [WinFormsTheory]
    [NewAndDefaultData<EventArgs>]
    public void RadioButton_OnCheckedChanged_Invoke_CallsCheckedChanged(EventArgs eventArgs)
    {
        using SubRadioButton control = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        // Call with handler.
        control.CheckedChanged += handler;
        control.OnCheckedChanged(eventArgs);
        Assert.Equal(1, callCount);
        Assert.False(control.IsHandleCreated);

        // Remove handler.
        control.CheckedChanged -= handler;
        control.OnCheckedChanged(eventArgs);
        Assert.Equal(1, callCount);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsTheory]
    [NewAndDefaultData<EventArgs>]
    public void RadioButton_OnCheckedChanged_InvokeWithHandle_CallsCheckedChanged(EventArgs eventArgs)
    {
        using SubRadioButton control = new();
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        int invalidatedCallCount = 0;
        control.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        control.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        control.HandleCreated += (sender, e) => createdCallCount++;
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        // Call with handler.
        control.CheckedChanged += handler;
        control.OnCheckedChanged(eventArgs);
        Assert.Equal(1, callCount);
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        Assert.True(control.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);

        // Remove handler.
        control.CheckedChanged -= handler;
        control.OnCheckedChanged(eventArgs);
        Assert.Equal(1, callCount);
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        Assert.True(control.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    public static IEnumerable<TheoryDataRow<bool, EventArgs>> OnClick_TestData()
    {
        foreach (bool autoCheck in new bool[] { true, false })
        {
            yield return new(autoCheck, null);
            yield return new(autoCheck, new EventArgs());
        }
    }

    [WinFormsTheory]
    [MemberData(nameof(OnClick_TestData))]
    public void RadioButton_OnClick_Invoke_CallsClick(bool autoCheck, EventArgs eventArgs)
    {
        using SubRadioButton control = new()
        {
            AutoCheck = autoCheck
        };
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(eventArgs, e);
            Assert.Equal(autoCheck, control.Checked);
            callCount++;
        };

        // Call with handler.
        control.Click += handler;
        control.OnClick(eventArgs);
        Assert.Equal(1, callCount);
        Assert.Equal(autoCheck, control.Checked);
        Assert.False(control.IsHandleCreated);

        // Remove handler.
        control.Click -= handler;
        control.OnClick(eventArgs);
        Assert.Equal(1, callCount);
        Assert.Equal(autoCheck, control.Checked);
        Assert.False(control.IsHandleCreated);
    }

    public static IEnumerable<TheoryDataRow<bool, EventArgs, int>> OnClick_WithHandle_TestData()
    {
        yield return new(true, null, 1);
        yield return new(true, new EventArgs(), 1);
        yield return new(false, null, 0);
        yield return new(false, new EventArgs(), 0);
    }

    [WinFormsTheory]
    [MemberData(nameof(OnClick_WithHandle_TestData))]
    public void RadioButton_OnClick_InvokeWithHandle_CallsClick(bool autoCheck, EventArgs eventArgs, int expectedInvalidatedCallCount)
    {
        using SubRadioButton control = new()
        {
            AutoCheck = autoCheck
        };
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        int invalidatedCallCount = 0;
        control.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        control.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        control.HandleCreated += (sender, e) => createdCallCount++;
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(eventArgs, e);
            Assert.Equal(autoCheck, control.Checked);
            callCount++;
        };

        // Call with handler.
        control.Click += handler;
        control.OnClick(eventArgs);
        Assert.Equal(1, callCount);
        Assert.Equal(autoCheck, control.Checked);
        Assert.True(control.IsHandleCreated);
        Assert.Equal(expectedInvalidatedCallCount, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);

        // Remove handler.
        control.Click -= handler;
        control.OnClick(eventArgs);
        Assert.Equal(1, callCount);
        Assert.Equal(autoCheck, control.Checked);
        Assert.True(control.IsHandleCreated);
        Assert.Equal(expectedInvalidatedCallCount, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    [WinFormsTheory]
    [NewAndDefaultData<EventArgs>]
    public void RadioButton_OnDoubleClick_Invoke_CallsDoubleClick(EventArgs eventArgs)
    {
        using SubRadioButton control = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        // Call with handler.
        control.DoubleClick += handler;
        control.OnDoubleClick(eventArgs);
        Assert.Equal(1, callCount);
        Assert.False(control.IsHandleCreated);

        // Remove handler.
        control.DoubleClick -= handler;
        control.OnDoubleClick(eventArgs);
        Assert.Equal(1, callCount);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsTheory]
    [NewAndDefaultData<EventArgs>]
    public void RadioButton_OnEnter_Invoke_CallsEnter(EventArgs eventArgs)
    {
        using SubRadioButton control = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        // Call with handler.
        control.Enter += handler;
        control.OnEnter(eventArgs);
        Assert.Equal(1, callCount);
        Assert.False(control.IsHandleCreated);

        // Remove handler.
        control.Enter -= handler;
        control.OnEnter(eventArgs);
        Assert.Equal(1, callCount);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsTheory]
    [NewAndDefaultData<EventArgs>]
    public void RadioButton_OnEnter_InvokeWithHandle_CallsEnter(EventArgs eventArgs)
    {
        using SubRadioButton control = new();
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        int invalidatedCallCount = 0;
        control.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        control.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        control.HandleCreated += (sender, e) => createdCallCount++;
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        // Call with handler.
        control.Enter += handler;
        control.OnEnter(eventArgs);
        Assert.Equal(1, callCount);
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        Assert.True(control.IsHandleCreated);
        Assert.True(invalidatedCallCount >= 0);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);

        // Remove handler.
        control.Enter -= handler;
        control.OnEnter(eventArgs);
        Assert.Equal(1, callCount);
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        Assert.True(control.IsHandleCreated);
        Assert.True(invalidatedCallCount >= 0);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    [WinFormsTheory]
    [NewAndDefaultData<EventArgs>]
    public void RadioButton_OnHandleCreated_Invoke_CallsHandleCreated(EventArgs eventArgs)
    {
        using SubRadioButton control = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        // Call with handler.
        control.HandleCreated += handler;
        control.OnHandleCreated(eventArgs);
        Assert.Equal(1, callCount);
        Assert.False(control.IsHandleCreated);

        // Remove handler.
        control.HandleCreated -= handler;
        control.OnHandleCreated(eventArgs);
        Assert.Equal(1, callCount);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsTheory]
    [NewAndDefaultData<EventArgs>]
    public void RadioButton_OnHandleCreated_InvokeWithHandle_CallsHandleCreated(EventArgs eventArgs)
    {
        using SubRadioButton control = new();
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        // Call with handler.
        control.HandleCreated += handler;
        control.OnHandleCreated(eventArgs);
        Assert.Equal(1, callCount);
        Assert.True(control.IsHandleCreated);

        // Remove handler.
        control.HandleCreated -= handler;
        control.OnHandleCreated(eventArgs);
        Assert.Equal(1, callCount);
        Assert.True(control.IsHandleCreated);
    }

    [WinFormsTheory]
    [NewAndDefaultData<EventArgs>]
    public void RadioButton_OnHandleDestroyed_Invoke_CallsHandleDestroyed(EventArgs eventArgs)
    {
        using SubRadioButton control = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        // Call with handler.
        control.HandleDestroyed += handler;
        control.OnHandleDestroyed(eventArgs);
        Assert.Equal(1, callCount);
        Assert.False(control.IsHandleCreated);

        // Remove handler.
        control.HandleDestroyed -= handler;
        control.OnHandleDestroyed(eventArgs);
        Assert.Equal(1, callCount);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsTheory]
    [NewAndDefaultData<EventArgs>]
    public void RadioButton_OnHandleDestroyed_InvokeWithHandle_CallsHandleDestroyed(EventArgs eventArgs)
    {
        using SubRadioButton control = new();
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        // Call with handler.
        control.HandleDestroyed += handler;
        control.OnHandleDestroyed(eventArgs);
        Assert.Equal(1, callCount);
        Assert.True(control.IsHandleCreated);

        // Remove handler.
        control.HandleDestroyed -= handler;
        control.OnHandleDestroyed(eventArgs);
        Assert.Equal(1, callCount);
        Assert.True(control.IsHandleCreated);
    }

    [WinFormsTheory]
    [CommonMemberData(typeof(CommonTestHelperEx), nameof(CommonTestHelperEx.GetMouseEventArgsTheoryData))]
    public void RadioButton_OnMouseDoubleClick_Invoke_CallsMouseDoubleClick(MouseEventArgs eventArgs)
    {
        using SubRadioButton control = new();
        int callCount = 0;
        MouseEventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };

        // Call with handler.
        control.MouseDoubleClick += handler;
        control.OnMouseDoubleClick(eventArgs);
        Assert.Equal(1, callCount);
        Assert.False(control.IsHandleCreated);

        // Remove handler.
        control.MouseDoubleClick -= handler;
        control.OnMouseDoubleClick(eventArgs);
        Assert.Equal(1, callCount);
        Assert.False(control.IsHandleCreated);
    }

    public static IEnumerable<TheoryDataRow<FlatStyle, MouseEventArgs>> OnMouseUp_TestData()
    {
        foreach (FlatStyle flatStyle in Enum.GetValues(typeof(FlatStyle)))
        {
            yield return new(flatStyle, new MouseEventArgs(MouseButtons.None, 1, 2, 3, 4));
            yield return new(flatStyle, new MouseEventArgs(MouseButtons.Left, 1, 2, 3, 4));
            yield return new(flatStyle, new MouseEventArgs(MouseButtons.Middle, 1, 2, 3, 4));
            yield return new(flatStyle, new MouseEventArgs(MouseButtons.Right, 1, 2, 3, 4));
            yield return new(flatStyle, new HandledMouseEventArgs(MouseButtons.None, 1, 2, 3, 4));
            yield return new(flatStyle, new HandledMouseEventArgs(MouseButtons.Left, 1, 2, 3, 4));
            yield return new(flatStyle, new HandledMouseEventArgs(MouseButtons.Middle, 1, 2, 3, 4));
            yield return new(flatStyle, new HandledMouseEventArgs(MouseButtons.Right, 1, 2, 3, 4));
        }
    }

    [WinFormsTheory]
    [MemberData(nameof(OnMouseUp_TestData))]
    public void RadioButton_OnMouseUp_Invoke_CallsMouseUp(FlatStyle flatStyle, MouseEventArgs eventArgs)
    {
        using SubRadioButton control = new()
        {
            FlatStyle = flatStyle
        };
        int callCount = 0;
        MouseEventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };
        int clickCallCount = 0;
        control.Click += (sender, e) => clickCallCount++;
        int mouseClickCallCount = 0;
        control.MouseClick += (sender, e) => mouseClickCallCount++;

        // Call with handler.
        control.MouseUp += handler;
        control.OnMouseUp(eventArgs);
        Assert.Equal(1, callCount);
        Assert.Equal(0, clickCallCount);
        Assert.Equal(0, mouseClickCallCount);
        Assert.False(control.IsHandleCreated);

        // Remove handler.
        control.MouseUp -= handler;
        control.OnMouseUp(eventArgs);
        Assert.Equal(1, callCount);
        Assert.Equal(0, clickCallCount);
        Assert.Equal(0, mouseClickCallCount);
        Assert.False(control.IsHandleCreated);
    }

    public static IEnumerable<TheoryDataRow<FlatStyle, MouseEventArgs, bool>> OnMouseUp_MouseDown_TestData()
    {
        foreach (FlatStyle flatStyle in Enum.GetValues(typeof(FlatStyle)))
        {
            bool expectedIsHandleCreated = flatStyle != FlatStyle.System;
            yield return new(flatStyle, new MouseEventArgs(MouseButtons.None, 1, 2, 3, 4), false);
            yield return new(flatStyle, new MouseEventArgs(MouseButtons.Left, 1, 2, 3, 4), expectedIsHandleCreated);
            yield return new(flatStyle, new MouseEventArgs(MouseButtons.Middle, 1, 2, 3, 4), false);
            yield return new(flatStyle, new MouseEventArgs(MouseButtons.Right, 1, 2, 3, 4), false);
            yield return new(flatStyle, new HandledMouseEventArgs(MouseButtons.None, 1, 2, 3, 4), false);
            yield return new(flatStyle, new HandledMouseEventArgs(MouseButtons.Left, 1, 2, 3, 4), expectedIsHandleCreated);
            yield return new(flatStyle, new HandledMouseEventArgs(MouseButtons.Middle, 1, 2, 3, 4), false);
            yield return new(flatStyle, new HandledMouseEventArgs(MouseButtons.Right, 1, 2, 3, 4), false);
        }
    }

    [WinFormsTheory]
    [MemberData(nameof(OnMouseUp_MouseDown_TestData))]
    public void RadioButton_OnMouseUp_InvokeMouseDown_CallsMouseUp(FlatStyle flatStyle, MouseEventArgs eventArgs, bool expectedIsHandleCreated)
    {
        using SubRadioButton control = new()
        {
            FlatStyle = flatStyle
        };
        control.OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, 0, 0, 0));
        int callCount = 0;
        MouseEventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };
        int clickCallCount = 0;
        control.Click += (sender, e) => clickCallCount++;
        int mouseClickCallCount = 0;
        control.MouseClick += (sender, e) => mouseClickCallCount++;

        // Call with handler.
        control.MouseUp += handler;
        control.OnMouseUp(eventArgs);
        Assert.Equal(1, callCount);
        Assert.Equal(0, clickCallCount);
        Assert.Equal(0, mouseClickCallCount);
        Assert.Equal(expectedIsHandleCreated, control.IsHandleCreated);

        // Remove handler.
        control.MouseUp -= handler;
        control.OnMouseUp(eventArgs);
        Assert.Equal(1, callCount);
        Assert.Equal(0, clickCallCount);
        Assert.Equal(0, mouseClickCallCount);
        Assert.Equal(expectedIsHandleCreated, control.IsHandleCreated);
    }

    [WinFormsTheory]
    [MemberData(nameof(OnMouseUp_TestData))]
    public void RadioButton_OnMouseUp_InvokeWithHandle_CallsMouseUp(FlatStyle flatStyle, MouseEventArgs eventArgs)
    {
        using SubRadioButton control = new()
        {
            FlatStyle = flatStyle
        };
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        int invalidatedCallCount = 0;
        control.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        control.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        control.HandleCreated += (sender, e) => createdCallCount++;
        int callCount = 0;
        MouseEventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };
        int clickCallCount = 0;
        control.Click += (sender, e) => clickCallCount++;
        int mouseClickCallCount = 0;
        control.MouseClick += (sender, e) => mouseClickCallCount++;

        // Call with handler.
        control.MouseUp += handler;
        control.OnMouseUp(eventArgs);
        Assert.Equal(1, callCount);
        Assert.Equal(0, clickCallCount);
        Assert.Equal(0, mouseClickCallCount);
        Assert.True(control.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);

        // Remove handler.
        control.MouseUp -= handler;
        control.OnMouseUp(eventArgs);
        Assert.Equal(1, callCount);
        Assert.Equal(0, clickCallCount);
        Assert.Equal(0, mouseClickCallCount);
        Assert.True(control.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    public static IEnumerable<TheoryDataRow<FlatStyle, MouseEventArgs>> OnMouseUp_WithHandle_TestData()
    {
        foreach (FlatStyle flatStyle in Enum.GetValues(typeof(FlatStyle)))
        {
            yield return new(flatStyle, new MouseEventArgs(MouseButtons.None, 1, 2, 3, 4));
            yield return new(flatStyle, new MouseEventArgs(MouseButtons.Left, 1, 2, 3, 4));
            yield return new(flatStyle, new MouseEventArgs(MouseButtons.Middle, 1, 2, 3, 4));
            yield return new(flatStyle, new MouseEventArgs(MouseButtons.Right, 1, 2, 3, 4));
            yield return new(flatStyle, new HandledMouseEventArgs(MouseButtons.None, 1, 2, 3, 4));
            yield return new(flatStyle, new HandledMouseEventArgs(MouseButtons.Left, 1, 2, 3, 4));
            yield return new(flatStyle, new HandledMouseEventArgs(MouseButtons.Middle, 1, 2, 3, 4));
            yield return new(flatStyle, new HandledMouseEventArgs(MouseButtons.Right, 1, 2, 3, 4));
        }
    }

    [WinFormsTheory]
    [MemberData(nameof(OnMouseUp_WithHandle_TestData))]
    public void RadioButton_OnMouseUp_InvokeMouseDownWithHandle_CallsMouseUp(FlatStyle flatStyle, MouseEventArgs eventArgs)
    {
        using SubRadioButton control = new()
        {
            FlatStyle = flatStyle
        };
        control.OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, 0, 0, 0));
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        int invalidatedCallCount = 0;
        control.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        control.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        control.HandleCreated += (sender, e) => createdCallCount++;
        int callCount = 0;
        MouseEventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(eventArgs, e);
            callCount++;
        };
        int clickCallCount = 0;
        control.Click += (sender, e) => clickCallCount++;
        int mouseClickCallCount = 0;
        control.MouseClick += (sender, e) => mouseClickCallCount++;

        // Call with handler.
        control.MouseUp += handler;
        control.OnMouseUp(eventArgs);
        Assert.Equal(1, callCount);
        Assert.Equal(0, clickCallCount);
        Assert.Equal(0, mouseClickCallCount);
        Assert.True(control.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);

        // Remove handler.
        control.MouseUp -= handler;
        control.OnMouseUp(eventArgs);
        Assert.Equal(1, callCount);
        Assert.Equal(0, clickCallCount);
        Assert.Equal(0, mouseClickCallCount);
        Assert.True(control.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    [WinFormsFact]
    public void RadioButton_OnMouseUp_NullE_ThrowsNullReferenceException()
    {
        using SubRadioButton control = new();
        Assert.Throws<NullReferenceException>(() => control.OnMouseUp(null));
    }

    [WinFormsFact]
    public void RadioButton_PerformClick_Invoke_CallsClick()
    {
        using SubRadioButton control = new();
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };

        // Call with handler.
        control.Click += handler;
        control.PerformClick();
        Assert.Equal(1, callCount);
        Assert.False(control.IsHandleCreated);

        // Remove handler.
        control.Click -= handler;
        control.PerformClick();
        Assert.Equal(1, callCount);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsFact]
    public void RadioButton_PerformClick_InvokeWithHandle_CallsClick()
    {
        using SubRadioButton control = new();
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        int invalidatedCallCount = 0;
        control.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        control.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        control.HandleCreated += (sender, e) => createdCallCount++;
        int callCount = 0;
        EventHandler handler = (sender, e) =>
        {
            Assert.Same(control, sender);
            Assert.Same(EventArgs.Empty, e);
            callCount++;
        };

        // Call with handler.
        control.Click += handler;
        control.PerformClick();
        Assert.Equal(1, callCount);
        Assert.True(control.IsHandleCreated);
        Assert.Equal(2, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);

        // Remove handler.
        control.Click -= handler;
        control.PerformClick();
        Assert.Equal(1, callCount);
        Assert.True(control.IsHandleCreated);
        Assert.Equal(3, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    [WinFormsTheory]
    [InlineData(true, "", 'a', false)]
    [InlineData(true, "", char.MinValue, false)]
    [InlineData(true, "&a", 'a', true)]
    [InlineData(true, "&a", 'b', false)]
    [InlineData(true, "&&a", 'a', false)]
    [InlineData(true, "&", 'a', false)]
    [InlineData(true, "text", 'a', false)]
    [InlineData(false, "", 'a', false)]
    [InlineData(false, "", char.MinValue, false)]
    [InlineData(false, "&a", 'a', false)]
    [InlineData(false, "&a", 'b', false)]
    [InlineData(false, "&&a", 'a', false)]
    [InlineData(false, "&", 'a', false)]
    [InlineData(false, "text", 'a', false)]
    public void RadioButton_ProcessMnemonic_Invoke_ReturnsExpected(bool useMnemonic, string text, char charCode, bool expected)
    {
        using SubRadioButton control = new()
        {
            UseMnemonic = useMnemonic,
            Text = text
        };
        int clickCallCount = 0;
        control.Click += (sender, e) => clickCallCount++;
        Assert.Equal(expected, control.ProcessMnemonic(charCode));
        Assert.Equal(0, clickCallCount);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(true, "", 'a')]
    [InlineData(true, "", char.MinValue)]
    [InlineData(true, "&a", 'a')]
    [InlineData(true, "&a", 'b')]
    [InlineData(true, "&&a", 'a')]
    [InlineData(true, "&", 'a')]
    [InlineData(true, "text", 'a')]
    [InlineData(false, "", 'a')]
    [InlineData(false, "", char.MinValue)]
    [InlineData(false, "&a", 'a')]
    [InlineData(false, "&a", 'b')]
    [InlineData(false, "&&a", 'a')]
    [InlineData(false, "&", 'a')]
    [InlineData(false, "text", 'a')]
    public void RadioButton_ProcessMnemonic_InvokeCantProcessMnemonic_ReturnsFalse(bool useMnemonic, string text, char charCode)
    {
        using SubRadioButton control = new()
        {
            UseMnemonic = useMnemonic,
            Text = text,
            Enabled = false
        };
        int clickCallCount = 0;
        control.Click += (sender, e) => clickCallCount++;
        Assert.False(control.ProcessMnemonic(charCode));
        Assert.Equal(0, clickCallCount);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(true, "", 'a', false)]
    [InlineData(true, "", char.MinValue, false)]
    [InlineData(true, "&a", 'a', true)]
    [InlineData(true, "&a", 'b', false)]
    [InlineData(true, "&&a", 'a', false)]
    [InlineData(true, "&", 'a', false)]
    [InlineData(true, "text", 'a', false)]
    [InlineData(false, "", 'a', false)]
    [InlineData(false, "", char.MinValue, false)]
    [InlineData(false, "&a", 'a', false)]
    [InlineData(false, "&a", 'b', false)]
    [InlineData(false, "&&a", 'a', false)]
    [InlineData(false, "&", 'a', false)]
    [InlineData(false, "text", 'a', false)]
    public void RadioButton_ProcessMnemonic_InvokeWithHandle_ReturnsExpected(bool useMnemonic, string text, char charCode, bool expected)
    {
        using SubRadioButton control = new()
        {
            UseMnemonic = useMnemonic,
            Text = text
        };
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        int invalidatedCallCount = 0;
        control.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        control.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        control.HandleCreated += (sender, e) => createdCallCount++;
        int clickCallCount = 0;
        control.Click += (sender, e) => clickCallCount++;

        Assert.Equal(expected, control.ProcessMnemonic(charCode));
        Assert.Equal(0, clickCallCount);
        Assert.True(control.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    [WinFormsTheory]
    [InlineData(true, "", 'a')]
    [InlineData(true, "", char.MinValue)]
    [InlineData(true, "&a", 'a')]
    [InlineData(true, "&a", 'b')]
    [InlineData(true, "&&a", 'a')]
    [InlineData(true, "&", 'a')]
    [InlineData(true, "text", 'a')]
    [InlineData(false, "", 'a')]
    [InlineData(false, "", char.MinValue)]
    [InlineData(false, "&a", 'a')]
    [InlineData(false, "&a", 'b')]
    [InlineData(false, "&&a", 'a')]
    [InlineData(false, "&", 'a')]
    [InlineData(false, "text", 'a')]
    public void RadioButton_ProcessMnemonic_InvokeCantProcessMnemonicWithHandle_ReturnsFalse(bool useMnemonic, string text, char charCode)
    {
        using SubRadioButton control = new()
        {
            UseMnemonic = useMnemonic,
            Text = text,
            Enabled = false
        };
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        int invalidatedCallCount = 0;
        control.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        control.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        control.HandleCreated += (sender, e) => createdCallCount++;

        int clickCallCount = 0;
        control.Click += (sender, e) => clickCallCount++;
        Assert.False(control.ProcessMnemonic(charCode));
        Assert.Equal(0, clickCallCount);
        Assert.True(control.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    [WinFormsFact]
    public void RadioButton_RaiseAutomationEvent_Invoke_Success()
    {
        using TestRadioButton radioButton = new();
        Assert.False(radioButton.IsHandleCreated);

        var accessibleObject = (SubRadioButtonAccessibleObject)radioButton.AccessibilityObject;
        Assert.Equal(0, accessibleObject.RaiseAutomationEventCallsCount);
        Assert.Equal(0, accessibleObject.RaiseAutomationPropertyChangedEventCallsCount);

        radioButton.PerformClick();

        Assert.Equal(1, accessibleObject.RaiseAutomationEventCallsCount);
        Assert.Equal(1, accessibleObject.RaiseAutomationPropertyChangedEventCallsCount);
        Assert.False(radioButton.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(1, 2)]
    [InlineData(0, 0)]
    [InlineData(-1, -2)]
    public void RadioButton_RescaleConstantsForDpi_Invoke_Nop(int deviceDpiOld, int deviceDpiNew)
    {
        using SubRadioButton control = new();
        control.RescaleConstantsForDpi(deviceDpiOld, deviceDpiNew);
        Assert.False(control.IsHandleCreated);

        // Call again.
        control.RescaleConstantsForDpi(deviceDpiOld, deviceDpiNew);
        Assert.False(control.IsHandleCreated);
    }

    [WinFormsFact]
    public void RadioButton_ToString_Invoke_ReturnsExpected()
    {
        using RadioButton control = new();
        Assert.Equal("System.Windows.Forms.RadioButton, Checked: False", control.ToString());
    }

    [WinFormsFact]
    public void RadioButton_ToString_InvokeShortText_ReturnsExpected()
    {
        using RadioButton control = new()
        {
            Text = "Text"
        };
        Assert.Equal("System.Windows.Forms.RadioButton, Checked: False", control.ToString());
    }

    private class SubRadioButton : RadioButton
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

        public new bool IsHandleCreated => base.IsHandleCreated;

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

        public new AccessibleObject CreateAccessibilityInstance() => base.CreateAccessibilityInstance();

        public new void CreateControl() => base.CreateControl();

        public new AutoSizeMode GetAutoSizeMode() => base.GetAutoSizeMode();

        public new bool GetStyle(ControlStyles flag) => base.GetStyle(flag);

        public new bool GetTopLevel() => base.GetTopLevel();

        public new void OnCheckedChanged(EventArgs e) => base.OnCheckedChanged(e);

        public new void OnClick(EventArgs e) => base.OnClick(e);

        public new void OnDoubleClick(EventArgs e) => base.OnDoubleClick(e);

        public new void OnEnter(EventArgs e) => base.OnEnter(e);

        public new void OnHandleCreated(EventArgs e) => base.OnHandleCreated(e);

        public new void OnHandleDestroyed(EventArgs e) => base.OnHandleDestroyed(e);

        public new void OnMouseDoubleClick(MouseEventArgs e) => base.OnMouseDoubleClick(e);

        public new void OnMouseDown(MouseEventArgs eventargs) => base.OnMouseDown(eventargs);

        public new void OnMouseUp(MouseEventArgs eventargs) => base.OnMouseUp(eventargs);

        public new bool ProcessMnemonic(char charCode) => base.ProcessMnemonic(charCode);

        public new void RescaleConstantsForDpi(int deviceDpiOld, int deviceDpiNew) => base.RescaleConstantsForDpi(deviceDpiOld, deviceDpiNew);

        public new void SetStyle(ControlStyles flag, bool value) => base.SetStyle(flag, value);
    }

    /// <summary>
    ///  Provides independently bound selection properties without change notifications.
    /// </summary>
    private class RadioButtonBindingData
    {
        public virtual bool First { get; set; }

        public virtual bool Second { get; set; }

        public virtual bool Third { get; set; }
    }

    /// <summary>
    ///  Gives distinct records equal values for object-equality comparisons.
    /// </summary>
    private class EqualRadioButtonBindingData : RadioButtonBindingData
    {
        public override bool Equals(object obj) => obj is EqualRadioButtonBindingData;

        public override int GetHashCode() => 0;
    }

    /// <summary>
    ///  Exercises callbacks from a nested binding path's current-item getter.
    /// </summary>
    private class RadioButtonBindingParent(RadioButtonBindingData child)
    {
        public Action ReadCallback { get; set; }

        public RadioButtonBindingData Child
        {
            get
            {
                ReadCallback?.Invoke();

                return child;
            }
        }
    }

    /// <summary>
    ///  Exercises callbacks from the CurrencyManager's current-item indexer.
    /// </summary>
    private class CallbackBindingSource : BindingSource
    {
        public Action ReadCallback { get; set; }

        public override object this[int index]
        {
            get
            {
                ReadCallback?.Invoke();

                return base[index];
            }
            set => base[index] = value;
        }
    }

    /// <summary>
    ///  Refreshes bindings reentrantly when a selection property changes.
    /// </summary>
    private class NotifyingRadioButtonBindingData : RadioButtonBindingData, INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        public override bool First
        {
            get;
            set
            {
                if (field != value)
                {
                    field = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(First)));
                }
            }
        }

        public override bool Second
        {
            get;
            set
            {
                if (field != value)
                {
                    field = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Second)));
                }
            }
        }

        public override bool Third
        {
            get;
            set
            {
                if (field != value)
                {
                    field = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Third)));
                }
            }
        }
    }

    private class TestRadioButton : RadioButton
    {
        protected override AccessibleObject CreateAccessibilityInstance()
        {
            return new SubRadioButtonAccessibleObject(this);
        }
    }

    private class SubRadioButtonAccessibleObject : RadioButton.RadioButtonAccessibleObject
    {
        public SubRadioButtonAccessibleObject(RadioButton owner) : base(owner)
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

    [WinFormsTheory]
    [InlineData(Appearance.Button, FlatStyle.Standard)]
    [InlineData(Appearance.Button, FlatStyle.Flat)]
    [InlineData(Appearance.Button, FlatStyle.Popup)]
    [InlineData(Appearance.Button, FlatStyle.System)]
    [InlineData(Appearance.Normal, FlatStyle.Standard)]
    [InlineData(Appearance.Normal, FlatStyle.Flat)]
    [InlineData(Appearance.Normal, FlatStyle.Popup)]
    [InlineData(Appearance.Normal, FlatStyle.System)]
    public void RadioButton_OverChangeRectangle_Get(Appearance appearance, FlatStyle flatStyle) => base.ButtonBase_OverChangeRectangle_Get(appearance, flatStyle);

    protected override ButtonBase CreateButton() => new SubRadioButton();
}
