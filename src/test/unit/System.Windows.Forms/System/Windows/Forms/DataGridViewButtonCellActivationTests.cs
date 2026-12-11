// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Drawing;

namespace System.Windows.Forms.Tests;

public class DataGridViewButtonCellActivationTests
{
    private const string CellValue = "Order 42";

    private static (DataGridView Grid, DataGridViewButtonColumn Column, DataGridViewButtonCell Cell) CreateGrid()
    {
        DataGridView dataGridView = new()
        {
            AllowUserToAddRows = false,
            Size = new Size(300, 200)
        };

        DataGridViewButtonColumn column = new() { Width = 120 };
        dataGridView.Columns.Add(column);
        dataGridView.Rows.Add(CellValue);
        return (dataGridView, column, (DataGridViewButtonCell)dataGridView.Rows[0].Cells[0]);
    }

    private static Point CenterOf(Rectangle bounds) => new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);

    private static List<string> TrackActivationEvents(DataGridView dataGridView)
    {
        List<string> events = [];
        dataGridView.CellClick += (sender, e) => events.Add($"CellClick({e.ColumnIndex},{e.RowIndex})");
        dataGridView.CellContentClick += (sender, e) => events.Add($"CellContentClick({e.ColumnIndex},{e.RowIndex})");
        dataGridView.CellDoubleClick += (sender, e) => events.Add($"CellDoubleClick({e.ColumnIndex},{e.RowIndex})");
        dataGridView.CellContentDoubleClick += (sender, e) => events.Add($"CellContentDoubleClick({e.ColumnIndex},{e.RowIndex})");
        dataGridView.CellBeginEdit += (sender, e) => events.Add($"CellBeginEdit({e.ColumnIndex},{e.RowIndex})");
        return events;
    }

    // Runs the shared click gesture and returns the button state observed right after the release, before the
    // gesture's mouse-leave cleanup can reset it.
    private static ButtonState PressAndReleaseButton(
        DataGridView dataGridView,
        DataGridViewButtonCell cell,
        Point press,
        Point release,
        MouseButtons button = MouseButtons.Left,
        bool doubleClick = false)
    {
        ButtonState? stateAfterRelease = null;
        DataGridViewCellMouseGesture.PressAndRelease(
            dataGridView,
            cell,
            press,
            release,
            button,
            doubleClick,
            afterRelease: () => stateAfterRelease = (ButtonState)cell.TestAccessor.Dynamic.ButtonState);

        stateAfterRelease.Should().NotBeNull();
        return stateAfterRelease!.Value;
    }

    // Scenario: pressing and releasing Space on a button cell activates it by raising CellClick and then
    // CellContentClick. The grid only notifies listeners; the cell value and edit state stay unchanged.
    [WinFormsFact]
    public void OnKeyUp_Space_RaisesClickThenContentClick_WithoutChangingValueOrEditState()
    {
        var (dataGridView, _, cell) = CreateGrid();
        using (dataGridView)
        {
            dataGridView.CurrentCell = cell;
            List<string> events = TrackActivationEvents(dataGridView);
            KeyEventArgs keyDown = new(Keys.Space);
            KeyEventArgs keyUp = new(Keys.Space);

            cell.TestAccessor.Dynamic.OnKeyDown(keyDown, 0);
            ((ButtonState)cell.TestAccessor.Dynamic.ButtonState).Should().Be(ButtonState.Checked);

            cell.TestAccessor.Dynamic.OnKeyUp(keyUp, 0);

            keyDown.Handled.Should().BeTrue();
            keyUp.Handled.Should().BeTrue();
            ((ButtonState)cell.TestAccessor.Dynamic.ButtonState).Should().Be(ButtonState.Normal);
            events.Should().Equal("CellClick(0,0)", "CellContentClick(0,0)");
            cell.Value.Should().Be(CellValue);
            dataGridView.IsCurrentCellDirty.Should().BeFalse();
            dataGridView.IsCurrentCellInEditMode.Should().BeFalse();
        }
    }

    // Scenario: releasing Space together with a modifier key only clears the keyboard pressed state; the button
    // is not activated and the key is left unhandled for other processing.
    [WinFormsTheory]
    [InlineData(Keys.Space | Keys.Shift)]
    [InlineData(Keys.Space | Keys.Control)]
    [InlineData(Keys.Space | Keys.Alt)]
    public void OnKeyUp_SpaceWithModifier_DoesNotActivate(Keys keyData)
    {
        var (dataGridView, _, cell) = CreateGrid();
        using (dataGridView)
        {
            List<string> events = TrackActivationEvents(dataGridView);
            cell.TestAccessor.Dynamic.ButtonState = ButtonState.Checked;
            KeyEventArgs keyUp = new(keyData);

            cell.TestAccessor.Dynamic.OnKeyUp(keyUp, 0);

            keyUp.Handled.Should().BeFalse();
            ((ButtonState)cell.TestAccessor.Dynamic.ButtonState).Should().Be(ButtonState.Normal);
            events.Should().BeEmpty();
        }
    }

    // Scenario: a left click inside the button content of the current cell raises CellClick followed by
    // CellContentClick, and a double click raises CellDoubleClick followed by CellContentDoubleClick. Activation is a
    // notification only: it does not start editing, change the value, or leave the button pushed.
    [WinFormsTheory]
    [InlineData(false, new[] { "CellClick(0,0)", "CellContentClick(0,0)" })]
    [InlineData(true, new[] { "CellDoubleClick(0,0)", "CellContentDoubleClick(0,0)" })]
    public void PressAndRelease_InsideContent_RaisesClickEventsInOrder(bool doubleClick, string[] expectedEvents)
    {
        var (dataGridView, _, cell) = CreateGrid();
        using (dataGridView)
        {
            dataGridView.CreateControl();
            dataGridView.CurrentCell = cell;
            List<string> events = TrackActivationEvents(dataGridView);
            Rectangle contentBounds = cell.GetContentBounds(0);
            contentBounds.IsEmpty.Should().BeFalse();
            Point inside = CenterOf(contentBounds);

            ButtonState stateAfterRelease = PressAndReleaseButton(dataGridView, cell, inside, inside, doubleClick: doubleClick);

            events.Should().Equal(expectedEvents);
            stateAfterRelease.Should().Be(ButtonState.Normal);
            cell.Value.Should().Be(CellValue);
            dataGridView.IsCurrentCellDirty.Should().BeFalse();
            dataGridView.IsCurrentCellInEditMode.Should().BeFalse();
        }
    }

    // Scenario: a left click that starts or ends outside the button content still clicks the cell (CellClick) but is
    // not a button activation, so no content click is raised.
    [WinFormsTheory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void PressAndRelease_OutsideContent_RaisesCellClickOnly(bool pressInsideContent, bool releaseInsideContent)
    {
        var (dataGridView, _, cell) = CreateGrid();
        using (dataGridView)
        {
            dataGridView.CreateControl();
            dataGridView.CurrentCell = cell;
            List<string> events = TrackActivationEvents(dataGridView);
            Rectangle contentBounds = cell.GetContentBounds(0);
            Point inside = CenterOf(contentBounds);
            // Button content fills the cell except its right/bottom border, which is the only in-cell point outside it.
            Point outside = new(contentBounds.Right, contentBounds.Bottom);
            contentBounds.Contains(outside).Should().BeFalse();
            new Rectangle(Point.Empty, dataGridView.GetCellDisplayRectangle(0, 0, cutOverflow: false).Size).Contains(outside).Should().BeTrue();

            ButtonState stateAfterRelease = PressAndReleaseButton(
                dataGridView,
                cell,
                pressInsideContent ? inside : outside,
                releaseInsideContent ? inside : outside);

            events.Should().Equal("CellClick(0,0)");
            stateAfterRelease.Should().Be(ButtonState.Normal);
        }
    }

    // Scenario: right and middle clicks inside the button content raise neither CellClick nor a content click.
    [WinFormsTheory]
    [InlineData(MouseButtons.Right)]
    [InlineData(MouseButtons.Middle)]
    public void PressAndRelease_NonLeftButton_DoesNotActivate(MouseButtons button)
    {
        var (dataGridView, _, cell) = CreateGrid();
        using (dataGridView)
        {
            dataGridView.CreateControl();
            dataGridView.CurrentCell = cell;
            List<string> events = TrackActivationEvents(dataGridView);
            Point inside = CenterOf(cell.GetContentBounds(0));

            ButtonState stateAfterRelease = PressAndReleaseButton(dataGridView, cell, inside, inside, button);

            events.Should().BeEmpty();
            stateAfterRelease.Should().Be(ButtonState.Normal);
        }
    }

    // Scenario: a left click inside the content of a button cell that is not the current cell raises neither
    // CellClick nor a content click.
    [WinFormsFact]
    public void PressAndRelease_InsideContentOfNonCurrentCell_DoesNotActivate()
    {
        var (dataGridView, _, cell) = CreateGrid();
        using (dataGridView)
        {
            dataGridView.Rows.Add("Other");
            dataGridView.CreateControl();
            dataGridView.CurrentCell = dataGridView.Rows[1].Cells[0];
            List<string> events = TrackActivationEvents(dataGridView);
            Point inside = CenterOf(cell.GetContentBounds(0));

            DataGridViewCellMouseGesture.PressAndRelease(dataGridView, cell, inside, inside);

            events.Should().BeEmpty();
        }
    }

    // Scenario: the accessibility default action ("Press") behaves like a click once the grid has a handle,
    // raising CellClick followed by CellContentClick without changing the cell value.
    [WinFormsFact]
    public void AccessibilityObject_DoDefaultAction_WithHandle_RaisesClickThenContentClick()
    {
        var (dataGridView, _, cell) = CreateGrid();
        using (dataGridView)
        {
            dataGridView.CreateControl();
            dataGridView.IsHandleCreated.Should().BeTrue();
            List<string> events = TrackActivationEvents(dataGridView);

            cell.AccessibilityObject.DoDefaultAction();

            events.Should().Equal("CellClick(0,0)", "CellContentClick(0,0)");
            cell.Value.Should().Be(CellValue);
        }
    }

    // Scenario: before the grid has a handle, the accessibility default action is ignored and raises nothing.
    [WinFormsFact]
    public void AccessibilityObject_DoDefaultAction_WithoutHandle_DoesNothing()
    {
        var (dataGridView, _, cell) = CreateGrid();
        using (dataGridView)
        {
            List<string> events = TrackActivationEvents(dataGridView);

            cell.AccessibilityObject.DoDefaultAction();

            events.Should().BeEmpty();
            dataGridView.IsHandleCreated.Should().BeFalse();
        }
    }

    // Scenario: when the column text is used for the button, existing rows display the column text while
    // the new-row placeholder keeps its own (empty) value, and the accessible value follows the displayed text.
    [WinFormsFact]
    public void UseColumnTextForButtonValue_AppliesToExistingRowsButNotNewRow()
    {
        using DataGridView dataGridView = new();
        using DataGridViewButtonColumn column = new() { Text = "Details", UseColumnTextForButtonValue = true };
        dataGridView.Columns.Add(column);
        dataGridView.Rows.Add("Row value");

        DataGridViewButtonCell existingCell = (DataGridViewButtonCell)dataGridView.Rows[0].Cells[0];
        DataGridViewButtonCell newRowCell = (DataGridViewButtonCell)dataGridView.Rows[dataGridView.NewRowIndex].Cells[0];

        existingCell.UseColumnTextForButtonValue.Should().BeTrue();
        existingCell.Value.Should().Be("Details");
        existingCell.FormattedValue.Should().Be("Details");
        existingCell.AccessibilityObject.Value.Should().Be("Details");
        newRowCell.Value.Should().BeNull();
    }

    // Scenario: FlatStyle defaults to Standard, round-trips valid values, rejects undefined values, and is
    // carried over by Clone together with UseColumnTextForButtonValue.
    [WinFormsTheory]
    [InlineData(FlatStyle.Flat)]
    [InlineData(FlatStyle.Popup)]
    [InlineData(FlatStyle.Standard)]
    [InlineData(FlatStyle.System)]
    public void FlatStyle_SetAndClone_RoundTrips(FlatStyle flatStyle)
    {
        using DataGridViewButtonCell cell = new();
        cell.FlatStyle.Should().Be(FlatStyle.Standard);

        cell.FlatStyle = flatStyle;
        cell.UseColumnTextForButtonValue = true;

        cell.FlatStyle.Should().Be(flatStyle);
        using DataGridViewButtonCell clone = (DataGridViewButtonCell)cell.Clone();
        clone.FlatStyle.Should().Be(flatStyle);
        clone.UseColumnTextForButtonValue.Should().BeTrue();
    }

    // Scenario: undefined FlatStyle values are rejected and the previous value is preserved.
    [WinFormsTheory]
    [InlineData((FlatStyle)(-1))]
    [InlineData((FlatStyle)4)]
    public void FlatStyle_SetInvalidValue_ThrowsInvalidEnumArgumentException(FlatStyle value)
    {
        using DataGridViewButtonCell cell = new() { FlatStyle = FlatStyle.Popup };

        Action action = () => cell.FlatStyle = value;

        action.Should().Throw<InvalidEnumArgumentException>().WithParameterName("value");
        cell.FlatStyle.Should().Be(FlatStyle.Popup);
    }

    // Scenario: button cells never host an editing control, so activating them cannot start editing.
    [WinFormsFact]
    public void BeginEdit_OnButtonCell_DoesNotEnterEditMode()
    {
        var (dataGridView, _, cell) = CreateGrid();
        using (dataGridView)
        {
            dataGridView.CreateControl();
            dataGridView.CurrentCell = cell;

            cell.EditType.Should().BeNull();
            dataGridView.BeginEdit(selectAll: true);

            dataGridView.IsCurrentCellInEditMode.Should().BeFalse();
            dataGridView.EditingControl.Should().BeNull();
            cell.Value.Should().Be(CellValue);
        }
    }
}
