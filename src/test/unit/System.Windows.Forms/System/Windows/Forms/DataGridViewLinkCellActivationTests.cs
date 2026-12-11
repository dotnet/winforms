// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;

namespace System.Windows.Forms.Tests;

public class DataGridViewLinkCellActivationTests
{
    private const string CellValue = "Open item";

    private static (DataGridView Grid, DataGridViewLinkColumn Column, DataGridViewLinkCell Cell) CreateGrid()
    {
        DataGridView dataGridView = new()
        {
            AllowUserToAddRows = false,
            Size = new Size(400, 200)
        };

        DataGridViewLinkColumn column = new() { Width = 250 };
        dataGridView.Columns.Add(column);
        dataGridView.Rows.Add(CellValue);
        return (dataGridView, column, (DataGridViewLinkCell)dataGridView.Rows[0].Cells[0]);
    }

    private static DataGridViewCellMouseEventArgs CreateMouseArgs(Point location, MouseButtons button = MouseButtons.Left, int clicks = 1) =>
        new(0, 0, location.X, location.Y, new MouseEventArgs(button, clicks, location.X, location.Y, 0));

    private static Point CenterOf(Rectangle bounds) => new(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);

    private static LinkState GetLinkState(DataGridViewLinkCell cell) => (LinkState)cell.TestAccessor.Dynamic.LinkState;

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

    // Scenario: a left click on the link text of the current cell raises CellClick followed by CellContentClick (a
    // double click raises CellDoubleClick then CellContentDoubleClick) and, while visited state is tracked, marks the
    // link as visited. Activation is a notification only: it does not start editing or change the value.
    [WinFormsTheory]
    [InlineData(true, false, new[] { "CellClick(0,0)", "CellContentClick(0,0)" })]
    [InlineData(false, false, new[] { "CellClick(0,0)", "CellContentClick(0,0)" })]
    [InlineData(true, true, new[] { "CellDoubleClick(0,0)", "CellContentDoubleClick(0,0)" })]
    public void PressAndRelease_InsideLink_RaisesClickEvents_AndTracksVisitedState(
        bool trackVisitedState,
        bool doubleClick,
        string[] expectedEvents)
    {
        var (dataGridView, _, cell) = CreateGrid();
        using (dataGridView)
        {
            dataGridView.CreateControl();
            dataGridView.CurrentCell = cell;
            cell.TrackVisitedState = trackVisitedState;
            List<string> events = TrackActivationEvents(dataGridView);
            Rectangle linkBounds = cell.GetContentBounds(0);
            linkBounds.IsEmpty.Should().BeFalse();
            Point inside = CenterOf(linkBounds);

            DataGridViewCellMouseGesture.PressAndRelease(dataGridView, cell, inside, inside, doubleClick: doubleClick);

            events.Should().Equal(expectedEvents);
            cell.LinkVisited.Should().Be(trackVisitedState);
            GetLinkState(cell).Should().Be(LinkState.Normal);
            cell.Value.Should().Be(CellValue);
            dataGridView.IsCurrentCellInEditMode.Should().BeFalse();
        }
    }

    // Scenario: a click that starts or ends beside the link text (inside the cell but outside its content) only
    // clicks the cell; no content click is raised. Visited state follows the release point alone: releasing on the
    // link text marks it visited even when the press began beside it.
    [WinFormsTheory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void PressAndRelease_OutsideLinkText_DoesNotRaiseContentClick(bool pressInsideLink, bool releaseInsideLink)
    {
        var (dataGridView, _, cell) = CreateGrid();
        using (dataGridView)
        {
            dataGridView.CreateControl();
            dataGridView.CurrentCell = cell;
            List<string> events = TrackActivationEvents(dataGridView);
            Rectangle linkBounds = cell.GetContentBounds(0);
            Point inside = CenterOf(linkBounds);
            Point outside = new(linkBounds.Right + 5, linkBounds.Y + linkBounds.Height / 2);
            linkBounds.Contains(outside).Should().BeFalse();
            outside.X.Should().BeLessThan(dataGridView.Columns[0].Width);

            DataGridViewCellMouseGesture.PressAndRelease(
                dataGridView,
                cell,
                pressInsideLink ? inside : outside,
                releaseInsideLink ? inside : outside);

            events.Should().Equal("CellClick(0,0)");
            cell.LinkVisited.Should().Be(releaseInsideLink);
        }
    }

    // Scenario: pressing the mouse on the link text makes the link active, hovering adds the hover state and the
    // hand cursor, and leaving the cell restores the normal link state and the grid's previous cursor.
    [WinFormsFact]
    public void MouseDownMoveAndLeave_UpdateActiveAndHoverState()
    {
        var (dataGridView, _, cell) = CreateGrid();
        using (dataGridView)
        {
            dataGridView.Cursor = Cursors.Cross;
            Point inside = CenterOf(cell.GetContentBounds(0));

            try
            {
                cell.TestAccessor.Dynamic.OnMouseDown(CreateMouseArgs(inside));
                GetLinkState(cell).Should().Be(LinkState.Active);

                cell.TestAccessor.Dynamic.OnMouseMove(CreateMouseArgs(inside, MouseButtons.None));
                GetLinkState(cell).Should().Be(LinkState.Active | LinkState.Hover);
                dataGridView.Cursor.Should().Be(Cursors.Hand);
            }
            finally
            {
                cell.TestAccessor.Dynamic.OnMouseLeave(0);
            }

            GetLinkState(cell).Should().Be(LinkState.Normal);
            dataGridView.Cursor.Should().Be(Cursors.Cross);
        }
    }

    // Scenario: a mouse press outside the link text does not make the link active.
    [WinFormsFact]
    public void OnMouseDown_OutsideLinkText_DoesNotActivateLink()
    {
        var (dataGridView, _, cell) = CreateGrid();
        using (dataGridView)
        {
            Rectangle linkBounds = cell.GetContentBounds(0);
            Point outside = new(linkBounds.Right + 5, linkBounds.Y + linkBounds.Height / 2);

            cell.TestAccessor.Dynamic.OnMouseDown(CreateMouseArgs(outside));

            GetLinkState(cell).Should().Be(LinkState.Normal);
        }
    }

    // Scenario: modified Space presses are not link activations; nothing is raised and the link stays unvisited.
    [WinFormsTheory]
    [InlineData(Keys.Space | Keys.Shift)]
    [InlineData(Keys.Space | Keys.Control)]
    [InlineData(Keys.Space | Keys.Alt)]
    public void OnKeyUp_SpaceWithModifier_DoesNotActivateLink(Keys keyData)
    {
        var (dataGridView, _, cell) = CreateGrid();
        using (dataGridView)
        {
            List<string> events = TrackActivationEvents(dataGridView);
            KeyEventArgs keyUp = new(keyData);

            cell.TestAccessor.Dynamic.OnKeyUp(keyUp, 0);

            keyUp.Handled.Should().BeFalse();
            events.Should().BeEmpty();
            cell.LinkVisited.Should().BeFalse();
        }
    }

    // Scenario: the accessibility default action ("Click") raises only CellContentClick once the grid has a handle;
    // before the handle exists it is ignored.
    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void AccessibilityObject_DoDefaultAction_RaisesContentClickOnlyWithHandle(bool createHandle)
    {
        var (dataGridView, _, cell) = CreateGrid();
        using (dataGridView)
        {
            if (createHandle)
            {
                dataGridView.CreateControl();
            }

            List<string> events = TrackActivationEvents(dataGridView);

            cell.AccessibilityObject.DoDefaultAction();

            dataGridView.IsHandleCreated.Should().Be(createHandle);
            if (createHandle)
            {
                events.Should().Equal("CellContentClick(0,0)");
            }
            else
            {
                events.Should().BeEmpty();
            }

            cell.Value.Should().Be(CellValue);
        }
    }

    // Scenario: with UseColumnTextForLinkValue the link shows the column text even when the cell has no value, so it
    // has clickable content and an accessible value; the new-row placeholder keeps its own empty value.
    [WinFormsFact]
    public void UseColumnTextForLinkValue_ProvidesClickableContentAndAccessibleValue()
    {
        using DataGridView dataGridView = new() { Size = new Size(400, 200) };
        using DataGridViewLinkColumn column = new() { Width = 250, Text = "Open", UseColumnTextForLinkValue = true };
        dataGridView.Columns.Add(column);
        dataGridView.Rows.Add();
        List<string> events = TrackActivationEvents(dataGridView);

        DataGridViewLinkCell cell = (DataGridViewLinkCell)dataGridView.Rows[0].Cells[0];
        DataGridViewLinkCell newRowCell = (DataGridViewLinkCell)dataGridView.Rows[dataGridView.NewRowIndex].Cells[0];

        cell.Value.Should().Be("Open");
        cell.FormattedValue.Should().Be("Open");
        cell.AccessibilityObject.Value.Should().Be("Open");
        newRowCell.Value.Should().BeNull();

        Rectangle linkBounds = cell.GetContentBounds(0);
        linkBounds.IsEmpty.Should().BeFalse();
        dataGridView.CreateControl();
        dataGridView.CurrentCell = cell;
        Point inside = CenterOf(linkBounds);
        DataGridViewCellMouseGesture.PressAndRelease(dataGridView, cell, inside, inside);

        events.Should().Equal("CellClick(0,0)", "CellContentClick(0,0)");
        cell.LinkVisited.Should().BeTrue();
    }

    // Scenario: without a value and without column text, the link has no clickable content, so clicking the cell
    // raises only CellClick and does not mark the link visited.
    [WinFormsFact]
    public void EmptyLinkWithoutColumnText_HasNoClickableContent()
    {
        using DataGridView dataGridView = new() { Size = new Size(400, 200), AllowUserToAddRows = false };
        using DataGridViewLinkColumn column = new() { Width = 250, Text = "Open" };
        dataGridView.Columns.Add(column);
        dataGridView.Rows.Add();
        DataGridViewLinkCell cell = (DataGridViewLinkCell)dataGridView.Rows[0].Cells[0];
        dataGridView.CreateControl();
        dataGridView.CurrentCell = cell;
        List<string> events = TrackActivationEvents(dataGridView);

        cell.Value.Should().BeNull();
        cell.GetContentBounds(0).Size.Should().Be(Size.Empty);

        DataGridViewCellMouseGesture.PressAndRelease(dataGridView, cell, new Point(10, 10), new Point(10, 10));

        events.Should().Equal("CellClick(0,0)");
        cell.LinkVisited.Should().BeFalse();
    }
}
