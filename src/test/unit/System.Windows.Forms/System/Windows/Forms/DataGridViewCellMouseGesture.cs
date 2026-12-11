// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Specialized;
using System.Drawing;
using System.Reflection;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Drives a mouse press and release on a single cell of a hidden grid through the grid's managed handlers, in the
///  order Windows messages produce them.
/// </summary>
/// <remarks>
///  <para>
///   The grid's own OnMouseDown and OnMouseUp are deliberately not called: cell selection captures the mouse and
///   clips the cursor, and the end of mouse tracking clears the cursor clip, both of which are system-wide. Instead
///   the mouse-down cell address is recorded the same way OnMouseDown records it and the release is delivered to the
///   cell with the click count OnMouseUp would build. Mouse moves and leaves go to the cell's own handlers so that
///   cell tooltips are not activated.
///  </para>
/// </remarks>
internal static class DataGridViewCellMouseGesture
{
    public static DataGridViewCellMouseEventArgs CreateCellMouseArgs(
        DataGridViewCell cell,
        Point location,
        MouseButtons button = MouseButtons.Left,
        int clicks = 1) =>
        new(cell.ColumnIndex, cell.RowIndex, location.X, location.Y, new MouseEventArgs(button, clicks, location.X, location.Y, 0));

    public static void PressAndRelease(
        DataGridView dataGridView,
        DataGridViewCell cell,
        Point press,
        Point release,
        MouseButtons button = MouseButtons.Left,
        bool doubleClick = false,
        Action? afterRelease = null)
    {
        dataGridView.CreateControl();
        Point cellOrigin = dataGridView.GetCellDisplayRectangle(cell.ColumnIndex, cell.RowIndex, cutOverflow: false).Location;
        Point gridRelease = new(cellOrigin.X + release.X, cellOrigin.Y + release.Y);
        int pressClicks = doubleClick ? 2 : 1;

        dataGridView.TestAccessor.Dynamic._ptMouseDownCell = new Point(cell.ColumnIndex, cell.RowIndex);
        try
        {
            cell.TestAccessor.Dynamic.OnMouseMove(CreateCellMouseArgs(cell, press, MouseButtons.None));
            cell.OnMouseDownInternal(CreateCellMouseArgs(cell, press, button, pressClicks));
            cell.TestAccessor.Dynamic.OnMouseMove(CreateCellMouseArgs(cell, release, MouseButtons.None));

            // Control raises the click (or double click) before the mouse up for the same release.
            if (doubleClick)
            {
                dataGridView.TestAccessor.Dynamic.OnMouseDoubleClick(new MouseEventArgs(button, 2, gridRelease.X, gridRelease.Y, 0));
            }
            else
            {
                dataGridView.TestAccessor.Dynamic.OnMouseClick(new MouseEventArgs(button, 1, gridRelease.X, gridRelease.Y, 0));
            }

            // OnMouseUp reports a double click to the cell only when the grid's click handling flagged one.
            int releaseClicks = IsNextMouseUpDouble(dataGridView) ? 2 : 1;
            cell.OnMouseUpInternal(CreateCellMouseArgs(cell, release, button, releaseClicks));
            afterRelease?.Invoke();
        }
        finally
        {
            cell.TestAccessor.Dynamic.OnMouseLeave(cell.RowIndex);
            dataGridView.TestAccessor.Dynamic._ptMouseDownCell = new Point(-2, -2);
        }
    }

    private static bool IsNextMouseUpDouble(DataGridView dataGridView)
    {
        int mask = (int)typeof(DataGridView)
            .GetField("State2_NextMouseUpIsDouble", BindingFlags.NonPublic | BindingFlags.Static)!
            .GetRawConstantValue()!;
        BitVector32 state = dataGridView.TestAccessor.Dynamic._dataGridViewState2;
        return state[mask];
    }
}