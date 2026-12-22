// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing;
using System.Windows.Forms.Design.Behavior;
using Windows.Win32.UI.WindowsAndMessaging;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Tests selection geometry and runtime property preservation for hosted date and slider controls.
/// </summary>
public sealed class DateAndSliderDesignerGeometryTests
{
    private const SelectionRules MoveableAndVisible = SelectionRules.Moveable | SelectionRules.Visible;

    [WinFormsFact]
    public void DateTimePickerDesigner_ResizeAndSnapLines_RespectPreferredHeight()
    {
        // The picker resizes horizontally and supplies a text baseline.
        using DateTimePicker picker = new();
        using DesignSurface surface = CreateSurface();
        var designer = HostControl<DateTimePickerDesigner>(surface, picker);

        Assert.Equal(MoveableAndVisible | SelectionRules.LeftSizeable | SelectionRules.RightSizeable, designer.SelectionRules);

        int requestedWidth = picker.Width + 40;
        picker.Size = new Size(requestedWidth, picker.PreferredHeight + 40);
        Assert.Equal(new Size(requestedWidth, picker.PreferredHeight), picker.Size);

        SnapLine[] lines = GetSnapLines(designer);
        SnapLine baseline = Assert.Single(lines, line => line.SnapLineType == SnapLineType.Baseline);
        const int PickerBaselineAdjustment = 2;
        Assert.Equal(
            DesignerUtils.GetTextBaseline(picker, ContentAlignment.MiddleLeft) + PickerBaselineAdjustment,
            baseline.Offset);
        Assert.Equal(SnapLinePriority.Medium, baseline.Priority);
    }

    [WinFormsTheory]
    [InlineData(false, SelectionRules.RightSizeable)]
    [InlineData(true, SelectionRules.LeftSizeable)]
    public void MonthCalendarDesigner_Resize_UsesTrailingEdgeAndWholeMonths(bool mirrored, SelectionRules trailingEdge)
    {
        // The calendar exposes the bottom and trailing edges, snaps to whole months, and cannot shrink below one month.
        using CalendarParent parent = new(mirrored);
        using MonthCalendar calendar = new();
        parent.Controls.Add(calendar);
        using DesignSurface surface = CreateSurface();
        var designer = HostControl<MonthCalendarDesigner>(surface, calendar);

        Assert.Equal(mirrored, parent.IsMirrored);
        Assert.Equal(MoveableAndVisible | SelectionRules.BottomSizeable | trailingEdge, designer.SelectionRules);

        Size oneMonth = new(1, 1);
        Size singleMonthBounds = calendar.Size;
        Size twoMonths = new(2, 2);
        calendar.CalendarDimensions = twoMonths;
        Size twoMonthBounds = calendar.Size;
        calendar.CalendarDimensions = new Size(3, 3);
        Size threeMonthBounds = calendar.Size;

        calendar.Size = new Size(
            (twoMonthBounds.Width + threeMonthBounds.Width) / 2,
            (twoMonthBounds.Height + threeMonthBounds.Height) / 2);
        Assert.Equal(twoMonths, calendar.CalendarDimensions);
        Assert.Equal(twoMonthBounds, calendar.Size);

        calendar.Size = new Size(singleMonthBounds.Width - 1, singleMonthBounds.Height - 1);
        Assert.Equal(oneMonth, calendar.CalendarDimensions);
        Assert.Equal(singleMonthBounds, calendar.Size);
    }

    [WinFormsTheory]
    [InlineData(Orientation.Horizontal, true, SelectionRules.LeftSizeable | SelectionRules.RightSizeable)]
    [InlineData(Orientation.Vertical, true, SelectionRules.TopSizeable | SelectionRules.BottomSizeable)]
    [InlineData(Orientation.Horizontal, false, SelectionRules.AllSizeable)]
    [InlineData(Orientation.Vertical, false, SelectionRules.AllSizeable)]
    public void TrackBarDesigner_Resize_RespectsOrientationAndAutoSize(
        Orientation orientation,
        bool autoSize,
        SelectionRules resizeEdges)
    {
        // Autosizing locks the slider's thickness, while disabling it permits resizing on either axis.
        using TrackBar slider = new();
        int preferredThickness = slider.Height;
        slider.Orientation = orientation;
        slider.AutoSize = autoSize;
        using DesignSurface surface = CreateSurface();
        var designer = HostControl<TrackBarDesigner>(surface, slider);

        Assert.Equal(MoveableAndVisible | resizeEdges, designer.SelectionRules);

        Size original = slider.Size;
        Size requested = new(original.Width + 40, original.Height + 30);
        slider.Size = requested;
        Size expected = (autoSize, orientation) switch
        {
            (true, Orientation.Horizontal) => new Size(requested.Width, preferredThickness),
            (true, Orientation.Vertical) => new Size(preferredThickness, requested.Height),
            _ => requested
        };

        Assert.Equal(expected, slider.Size);
    }

    [WinFormsTheory]
    [InlineData(typeof(DateTimePicker), true)]
    [InlineData(typeof(MonthCalendar), false)]
    [InlineData(typeof(TrackBar), false)]
    public void Designers_SnapLines_ReflectAsymmetricMargins(Type controlType, bool hasBaseline)
    {
        // Each control provides distinct offsets for the four margin edges; only the picker adds a baseline.
        using DesignSurface surface = CreateSurface();
        var host = Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
        var control = Assert.IsAssignableFrom<Control>(host.CreateComponent(controlType));
        var designer = Assert.IsAssignableFrom<ControlDesigner>(host.GetDesigner(control));
        Padding margin = new(left: 4, top: 7, right: 11, bottom: 13);
        control.Margin = margin;

        SnapLine[] lines = GetSnapLines(designer);
        AssertMargin(lines, SnapLine.MarginLeft, SnapLineType.Vertical, -margin.Left);
        AssertMargin(lines, SnapLine.MarginTop, SnapLineType.Horizontal, -margin.Top);
        AssertMargin(lines, SnapLine.MarginRight, SnapLineType.Vertical, control.Width + margin.Right);
        AssertMargin(lines, SnapLine.MarginBottom, SnapLineType.Horizontal, control.Height + margin.Bottom);
        Assert.Equal(hasBaseline, lines.Any(line => line.SnapLineType == SnapLineType.Baseline));
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DateTimePickerDesigner_Selection_PreservesConfiguredDates(bool initializeNew)
    {
        // Attaching or initializing and then selecting the picker does not replace a configured boundary value.
        DateTime minDate = new(2020, 2, 10);
        DateTime maxDate = new(2020, 2, 20);
        using DateTimePicker picker = new() { MinDate = minDate, MaxDate = maxDate, Value = maxDate };
        using DesignSurface surface = CreateSurface();
        var designer = HostControl<DateTimePickerDesigner>(surface, picker);

        InitializeAndSelect(surface, designer, initializeNew);

        Assert.Equal(minDate, picker.MinDate);
        Assert.Equal(maxDate, picker.MaxDate);
        Assert.Equal(maxDate, picker.Value);
        AssertDesignerProperty(picker, nameof(DateTimePicker.MinDate), minDate);
        AssertDesignerProperty(picker, nameof(DateTimePicker.MaxDate), maxDate);
        AssertDesignerProperty(picker, nameof(DateTimePicker.Value), maxDate);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MonthCalendarDesigner_Selection_PreservesConfiguredDateRange(bool initializeNew)
    {
        // Selecting a calendar leaves its date limits and multi-day selection intact.
        DateTime minDate = new(2020, 2, 10);
        DateTime maxDate = new(2020, 2, 20);
        DateTime selectionEnd = new(2020, 2, 13);
        using MonthCalendar calendar = new() { MinDate = minDate, MaxDate = maxDate };
        calendar.SetSelectionRange(minDate, selectionEnd);
        using DesignSurface surface = CreateSurface();
        var designer = HostControl<MonthCalendarDesigner>(surface, calendar);

        InitializeAndSelect(surface, designer, initializeNew);

        Assert.Equal(minDate, calendar.MinDate);
        Assert.Equal(maxDate, calendar.MaxDate);
        Assert.Equal(minDate, calendar.SelectionStart);
        Assert.Equal(selectionEnd, calendar.SelectionEnd);
        AssertDesignerProperty(calendar, nameof(MonthCalendar.MinDate), minDate);
        AssertDesignerProperty(calendar, nameof(MonthCalendar.MaxDate), maxDate);
        var range = Assert.IsType<SelectionRange>(
            TypeDescriptor.GetProperties(calendar)[nameof(MonthCalendar.SelectionRange)]!.GetValue(calendar));
        Assert.Equal(minDate, range.Start);
        Assert.Equal(selectionEnd, range.End);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TrackBarDesigner_Selection_PreservesConfiguredRangeAndValue(bool initializeNew)
    {
        // Selecting a slider keeps its nondefault limits and does not reset its position.
        const int Minimum = -12;
        const int Maximum = 24;
        const int Value = -5;
        using TrackBar slider = new() { Minimum = Minimum, Maximum = Maximum, Value = Value };
        using DesignSurface surface = CreateSurface();
        var designer = HostControl<TrackBarDesigner>(surface, slider);

        InitializeAndSelect(surface, designer, initializeNew);

        Assert.Equal(Minimum, slider.Minimum);
        Assert.Equal(Maximum, slider.Maximum);
        Assert.Equal(Value, slider.Value);
        AssertDesignerProperty(slider, nameof(TrackBar.Minimum), Minimum);
        AssertDesignerProperty(slider, nameof(TrackBar.Maximum), Maximum);
        AssertDesignerProperty(slider, nameof(TrackBar.Value), Value);
    }

    private static DesignSurface CreateSurface()
    {
        DesignSurface surface = new();
        surface.BeginLoad(typeof(GeometryRoot));
        return surface;
    }

    private static TDesigner HostControl<TDesigner>(DesignSurface surface, Control control) where TDesigner : ControlDesigner
    {
        var host = Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
        host.Container.Add(control, "testControl");
        return Assert.IsType<TDesigner>(host.GetDesigner(control));
    }

    private static void InitializeAndSelect(DesignSurface surface, ControlDesigner designer, bool initializeNew)
    {
        if (initializeNew)
        {
            var host = Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
            var parent = Assert.IsType<Panel>(host.CreateComponent(typeof(Panel)));
            designer.InitializeNewComponent(new Hashtable
            {
                ["Parent"] = parent,
                ["Size"] = designer.Control.Size
            });
            Assert.Same(parent, designer.Control.Parent);
        }

        var selection = Assert.IsAssignableFrom<ISelectionService>(surface.GetService(typeof(ISelectionService)));
        selection.SetSelectedComponents(new[] { designer.Component }, SelectionTypes.Replace);
        Assert.Same(designer.Component, selection.PrimarySelection);
    }

    private static SnapLine[] GetSnapLines(ControlDesigner designer)
        => [.. designer.SnapLines.Cast<SnapLine>()];

    private static void AssertMargin(SnapLine[] lines, string filter, SnapLineType type, int offset)
    {
        SnapLine line = Assert.Single(lines, line => line.Filter == filter);
        Assert.Equal(type, line.SnapLineType);
        Assert.Equal(offset, line.Offset);
        Assert.Equal(SnapLinePriority.Always, line.Priority);
    }

    private static void AssertDesignerProperty<T>(Control control, string name, T expected)
        => Assert.Equal(expected, Assert.IsType<T>(TypeDescriptor.GetProperties(control)[name]!.GetValue(control)));

    /// <summary>
    ///  Provides a parent with deterministic right-to-left window geometry.
    /// </summary>
    private sealed class CalendarParent(bool mirrored) : Panel
    {
        /// <inheritdoc/>
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                if (mirrored)
                {
                    parameters.ExStyle |= (int)WINDOW_EX_STYLE.WS_EX_LAYOUTRTL;
                }

                return parameters;
            }
        }
    }

    /// <summary>
    ///  Hosts controls without activating a document designer.
    /// </summary>
    [Designer(typeof(GeometryRootDesigner), typeof(IRootDesigner))]
    private sealed class GeometryRoot : Component;

    /// <summary>
    ///  Registers a component root without creating a design view.
    /// </summary>
    private sealed class GeometryRootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }
}
