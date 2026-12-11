// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Drawing;

namespace System.Windows.Forms.Tests;

public class DataGridViewImageCellLayoutTests
{
    private const int ImageWidth = 10;
    private const int ImageHeight = 20;

    private static Bitmap CreateSolidBitmap(int width, int height, Color color)
    {
        Bitmap bitmap = new(width, height);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.Clear(color);
        return bitmap;
    }

    private static (DataGridView Grid, DataGridViewImageColumn Column, DataGridViewImageCell Cell) CreateGrid(
        object? value,
        bool valuesAreIcons = false,
        bool allowUserToAddRows = false)
    {
        DataGridView dataGridView = new()
        {
            AllowUserToAddRows = allowUserToAddRows,
            Size = new Size(300, 200)
        };

        DataGridViewImageColumn column = new(valuesAreIcons) { Width = 100 };
        dataGridView.Columns.Add(column);
        dataGridView.RowTemplate.Height = 60;
        dataGridView.Rows.Add();
        DataGridViewImageCell cell = (DataGridViewImageCell)dataGridView.Rows[0].Cells[0];
        cell.Value = value;
        return (dataGridView, column, cell);
    }

    // Scenario: ImageLayout and Alignment decide where the image content sits inside the cell. Stretch fills the
    // whole content area, Normal keeps the image size at the aligned position, and Zoom fills one dimension while
    // preserving the aspect ratio.
    [WinFormsFact]
    public void GetContentBounds_FollowsImageLayoutAndAlignment()
    {
        using Bitmap image = CreateSolidBitmap(ImageWidth, ImageHeight, Color.Red);
        var (dataGridView, _, cell) = CreateGrid(image);
        using (dataGridView)
        {
            cell.ImageLayout = DataGridViewImageCellLayout.Stretch;
            Rectangle stretch = cell.GetContentBounds(0);
            stretch.Width.Should().BeGreaterThan(ImageHeight * 2);
            stretch.Height.Should().BeGreaterThan(ImageHeight);

            cell.ImageLayout = DataGridViewImageCellLayout.Normal;
            cell.Style.Alignment = DataGridViewContentAlignment.TopLeft;
            cell.GetContentBounds(0).Should().Be(new Rectangle(stretch.X, stretch.Y, ImageWidth, ImageHeight));

            cell.Style.Alignment = DataGridViewContentAlignment.BottomRight;
            cell.GetContentBounds(0).Should().Be(
                new Rectangle(stretch.Right - ImageWidth, stretch.Bottom - ImageHeight, ImageWidth, ImageHeight));

            cell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            cell.GetContentBounds(0).Should().Be(new Rectangle(
                stretch.X + (stretch.Width - ImageWidth) / 2,
                stretch.Y + (stretch.Height - ImageHeight) / 2,
                ImageWidth,
                ImageHeight));

            cell.ImageLayout = DataGridViewImageCellLayout.Zoom;
            Rectangle zoom = cell.GetContentBounds(0);
            zoom.Height.Should().Be(stretch.Height);
            zoom.Width.Should().BeCloseTo(stretch.Height * ImageWidth / ImageHeight, 1);
            zoom.X.Should().Be(stretch.X + (stretch.Width - zoom.Width) / 2);
        }
    }

    // Scenario: Zoom fills the width for a wide image (keeping the aspect ratio and vertical alignment), and in a
    // right-to-left grid Left/Right alignments are mirrored for Normal-layout images.
    [WinFormsFact]
    public void GetContentBounds_ZoomWideImageAndRightToLeftAlignment()
    {
        const int wideWidth = 400;
        const int wideHeight = 10;
        using Bitmap wideImage = CreateSolidBitmap(wideWidth, wideHeight, Color.Green);
        var (dataGridView, _, cell) = CreateGrid(wideImage);
        using (dataGridView)
        {
            cell.ImageLayout = DataGridViewImageCellLayout.Stretch;
            Rectangle stretch = cell.GetContentBounds(0);

            cell.ImageLayout = DataGridViewImageCellLayout.Zoom;
            cell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            Rectangle zoom = cell.GetContentBounds(0);
            zoom.X.Should().Be(stretch.X);
            zoom.Width.Should().Be(stretch.Width);
            zoom.Height.Should().BeCloseTo(stretch.Width * wideHeight / wideWidth, 1);
            zoom.Y.Should().Be(stretch.Y + (stretch.Height - zoom.Height) / 2);

            using Bitmap image = CreateSolidBitmap(ImageWidth, ImageHeight, Color.Red);
            cell.Value = image;
            cell.ImageLayout = DataGridViewImageCellLayout.Normal;
            dataGridView.RightToLeft = RightToLeft.Yes;
            Rectangle rtlStretchArea = stretch;

            cell.Style.Alignment = DataGridViewContentAlignment.TopLeft;
            Rectangle topLeft = cell.GetContentBounds(0);
            topLeft.Size.Should().Be(new Size(ImageWidth, ImageHeight));

            cell.Style.Alignment = DataGridViewContentAlignment.TopRight;
            Rectangle topRight = cell.GetContentBounds(0);
            topRight.Size.Should().Be(new Size(ImageWidth, ImageHeight));

            // In right-to-left mode TopLeft is drawn at the far (right) edge and TopRight at the near (left) edge.
            topLeft.X.Should().BeGreaterThan(topRight.X);
            (topLeft.X - topRight.X).Should().Be(rtlStretchArea.Width - ImageWidth);
            topLeft.Y.Should().Be(topRight.Y);
        }
    }

    // Scenario: a cell whose ImageLayout is NotSet uses its image column's layout, and falls back to Normal when it
    // is hosted in a column that is not an image column.
    [WinFormsFact]
    public void GetContentBounds_NotSetLayout_UsesColumnLayoutOrNormal()
    {
        using Bitmap image = CreateSolidBitmap(ImageWidth, ImageHeight, Color.Red);
        var (dataGridView, column, cell) = CreateGrid(image);
        using (dataGridView)
        {
            column.ImageLayout = DataGridViewImageCellLayout.Stretch;
            Rectangle stretch = cell.GetContentBounds(0);

            cell.ImageLayout = DataGridViewImageCellLayout.NotSet;
            cell.ImageLayout.Should().Be(DataGridViewImageCellLayout.NotSet);
            cell.GetContentBounds(0).Should().Be(stretch);

            dataGridView.Columns.Add(new DataGridViewTextBoxColumn { Width = 100 });
            using DataGridViewImageCell hostedCell = new() { ImageLayout = DataGridViewImageCellLayout.NotSet };
            dataGridView.Rows[0].Cells[1] = hostedCell;
            hostedCell.Value = image;
            hostedCell.Style.Alignment = DataGridViewContentAlignment.TopLeft;

            hostedCell.GetContentBounds(0).Size.Should().Be(new Size(ImageWidth, ImageHeight));
        }
    }

    // Scenario: icon cells lay out the icon at its own size and report Icon as the formatted value type.
    [WinFormsFact]
    public void ValueIsIcon_UsesIconSizeAndIconFormattedValue()
    {
        using Icon icon = new(SystemIcons.Application, 16, 16);
        var (dataGridView, _, cell) = CreateGrid(icon, valuesAreIcons: true);
        using (dataGridView)
        {
            cell.ValueIsIcon.Should().BeTrue();
            cell.FormattedValueType.Should().Be(typeof(Icon));
            cell.FormattedValue.Should().BeSameAs(icon);

            cell.Style.Alignment = DataGridViewContentAlignment.TopLeft;
            cell.GetContentBounds(0).Size.Should().Be(icon.Size);
        }
    }

    // Scenario: a null value is displayed with the column's placeholder: the error bitmap for image columns and the
    // error icon for icon columns.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void NullValue_UsesErrorPlaceholderMatchingValueIsIcon(bool valuesAreIcons)
    {
        var (dataGridView, _, cell) = CreateGrid(null, valuesAreIcons);
        using (dataGridView)
        {
            object? formattedValue = cell.FormattedValue;

            if (valuesAreIcons)
            {
                formattedValue.Should().BeSameAs(DataGridViewImageCell.ErrorIcon);
            }
            else
            {
                formattedValue.Should().BeSameAs(DataGridViewImageCell.ErrorBitmap);
            }

            cell.GetContentBounds(0).IsEmpty.Should().BeFalse();
        }
    }

    // Scenario: when the placeholder is removed (NullValue is null) a null value shows nothing, so the cell has no
    // content to click or paint.
    [WinFormsFact]
    public void NullValue_WithoutPlaceholder_HasNoContent()
    {
        var (dataGridView, column, cell) = CreateGrid(null);
        using (dataGridView)
        {
            column.DefaultCellStyle.NullValue = null;

            cell.FormattedValue.Should().BeNull();
            cell.GetContentBounds(0).Should().Be(Rectangle.Empty);
        }
    }

    // Scenario: a value of the wrong type cannot be shown as an image; after the DataError notification the cell
    // falls back to the error placeholder instead of throwing.
    [WinFormsFact]
    public void WrongValueType_FallsBackToErrorPlaceholder()
    {
        var (dataGridView, _, cell) = CreateGrid("not an image");
        using (dataGridView)
        {
            int dataErrors = 0;
            dataGridView.DataError += (sender, e) =>
            {
                dataErrors++;
                e.ThrowException = false;
            };

            cell.FormattedValue.Should().BeSameAs(DataGridViewImageCell.ErrorBitmap);
            dataErrors.Should().Be(1);
        }
    }

    // Scenario: a cell without its own value shows the column's Image (or Icon for icon columns).
    [WinFormsFact]
    public void NullValue_UsesColumnImageOrIcon()
    {
        using Bitmap columnImage = CreateSolidBitmap(ImageWidth, ImageHeight, Color.Blue);
        var (dataGridView, column, cell) = CreateGrid(null);
        using (dataGridView)
        {
            column.Image = columnImage;
            cell.Value.Should().BeSameAs(columnImage);
            cell.FormattedValue.Should().BeSameAs(columnImage);
        }

        using Icon columnIcon = new(SystemIcons.Application, 16, 16);
        var (iconGrid, iconColumn, iconCell) = CreateGrid(null, valuesAreIcons: true);
        using (iconGrid)
        {
            iconColumn.Icon = columnIcon;
            iconCell.Value.Should().BeSameAs(columnIcon);
            iconCell.FormattedValue.Should().BeSameAs(columnIcon);
        }
    }

    // Scenario: switching ValueIsIcon on the new-row placeholder swaps its default value between the error bitmap
    // and the error icon.
    [WinFormsFact]
    public void ValueIsIcon_OnNewRow_SwapsDefaultPlaceholderValue()
    {
        var (dataGridView, _, _) = CreateGrid(null, allowUserToAddRows: true);
        using (dataGridView)
        {
            DataGridViewImageCell newRowCell = (DataGridViewImageCell)dataGridView.Rows[dataGridView.NewRowIndex].Cells[0];
            newRowCell.Value.Should().BeSameAs(DataGridViewImageCell.ErrorBitmap);

            newRowCell.ValueIsIcon = true;
            newRowCell.Value.Should().BeSameAs(DataGridViewImageCell.ErrorIcon);

            newRowCell.ValueIsIcon = false;
            newRowCell.Value.Should().BeSameAs(DataGridViewImageCell.ErrorBitmap);
        }
    }

    // Scenario: painting to an offscreen bitmap honors the layout and paint parts: Normal draws the image only at its
    // own size, Stretch fills the cell, and omitting ContentForeground or the formatted value paints background only.
    [WinFormsTheory]
    [InlineData(DataGridViewImageCellLayout.Normal, DataGridViewPaintParts.All, true, true, false)]
    [InlineData(DataGridViewImageCellLayout.Stretch, DataGridViewPaintParts.All, true, true, true)]
    [InlineData(DataGridViewImageCellLayout.Normal, DataGridViewPaintParts.Background, true, false, false)]
    [InlineData(DataGridViewImageCellLayout.Stretch, DataGridViewPaintParts.All, false, false, false)]
    public void Paint_OffscreenBitmap_HonorsLayoutAndPaintParts(
        DataGridViewImageCellLayout layout,
        DataGridViewPaintParts paintParts,
        bool supplyImage,
        bool expectImageAtOrigin,
        bool expectImageAtCenter)
    {
        using Bitmap image = CreateSolidBitmap(ImageWidth, ImageHeight, Color.Red);
        var (dataGridView, _, cell) = CreateGrid(image);
        using (dataGridView)
        {
            cell.ImageLayout = layout;
            Rectangle cellBounds = new(0, 0, 100, 60);
            using Bitmap canvas = CreateSolidBitmap(cellBounds.Width, cellBounds.Height, Color.Black);
            using Graphics graphics = Graphics.FromImage(canvas);
            DataGridViewCellStyle style = new()
            {
                BackColor = Color.White,
                Alignment = DataGridViewContentAlignment.TopLeft
            };
            DataGridViewAdvancedBorderStyle borderStyle = new() { All = DataGridViewAdvancedCellBorderStyle.None };

            cell.TestAccessor.Dynamic.Paint(
                graphics,
                cellBounds,
                cellBounds,
                0,
                DataGridViewElementStates.None,
                image,
                supplyImage ? image : null,
                null,
                style,
                borderStyle,
                paintParts);

            Color expectedOrigin = expectImageAtOrigin ? Color.Red : Color.White;
            Color expectedCenter = expectImageAtCenter ? Color.Red : Color.White;
            canvas.GetPixel(ImageWidth / 2, ImageHeight / 2).ToArgb().Should().Be(expectedOrigin.ToArgb());
            canvas.GetPixel(cellBounds.Width / 2, cellBounds.Height / 2).ToArgb().Should().Be(expectedCenter.ToArgb());
        }
    }

    // Scenario: a left click on the image of the current cell raises CellClick followed by CellContentClick (a double
    // click raises CellDoubleClick then CellContentDoubleClick), while a click or double click in the empty area beside
    // a Normal-layout image only raises the cell-level event. Activation never starts editing or changes the value.
    [WinFormsTheory]
    [InlineData(true, false, new[] { "CellClick(0,0)", "CellContentClick(0,0)" })]
    [InlineData(true, true, new[] { "CellDoubleClick(0,0)", "CellContentDoubleClick(0,0)" })]
    [InlineData(false, false, new[] { "CellClick(0,0)" })]
    [InlineData(false, true, new[] { "CellDoubleClick(0,0)" })]
    public void PressAndRelease_RaisesContentEventOnlyOnImage(bool onImage, bool doubleClick, string[] expectedEvents)
    {
        using Bitmap image = CreateSolidBitmap(ImageWidth, ImageHeight, Color.Red);
        var (dataGridView, _, cell) = CreateGrid(image);
        using (dataGridView)
        {
            cell.Style.Alignment = DataGridViewContentAlignment.TopLeft;
            dataGridView.CreateControl();
            dataGridView.CurrentCell = cell;
            List<string> events = [];
            dataGridView.CellClick += (sender, e) => events.Add($"CellClick({e.ColumnIndex},{e.RowIndex})");
            dataGridView.CellContentClick += (sender, e) => events.Add($"CellContentClick({e.ColumnIndex},{e.RowIndex})");
            dataGridView.CellDoubleClick += (sender, e) => events.Add($"CellDoubleClick({e.ColumnIndex},{e.RowIndex})");
            dataGridView.CellContentDoubleClick += (sender, e) => events.Add($"CellContentDoubleClick({e.ColumnIndex},{e.RowIndex})");
            dataGridView.CellBeginEdit += (sender, e) => events.Add("CellBeginEdit");
            Rectangle content = cell.GetContentBounds(0);
            Point location = onImage ? new(content.X + 1, content.Y + 1) : new(content.Right + 20, content.Bottom + 20);
            content.Contains(location).Should().Be(onImage);

            DataGridViewCellMouseGesture.PressAndRelease(dataGridView, cell, location, location, doubleClick: doubleClick);

            events.Should().Equal(expectedEvents);
            cell.Value.Should().BeSameAs(image);
            dataGridView.IsCurrentCellInEditMode.Should().BeFalse();
        }
    }

    // Scenario: the image accessibility object exposes the cell Description, ignores attempts to set its Value, and
    // its default action raises CellContentClick only after the grid has a handle.
    [WinFormsFact]
    public void AccessibilityObject_DescriptionValueAndDefaultAction()
    {
        using Bitmap image = CreateSolidBitmap(ImageWidth, ImageHeight, Color.Red);
        var (dataGridView, _, cell) = CreateGrid(image);
        using (dataGridView)
        {
            List<string> events = [];
            dataGridView.CellClick += (sender, e) => events.Add("CellClick");
            dataGridView.CellContentClick += (sender, e) => events.Add("CellContentClick");
            dataGridView.CellBeginEdit += (sender, e) => events.Add("CellBeginEdit");
            cell.Description = "Product photo";
            AccessibleObject accessibleObject = cell.AccessibilityObject;

            accessibleObject.Description.Should().Be("Product photo");
            accessibleObject.Value = "replacement";
            cell.Value.Should().BeSameAs(image);

            accessibleObject.DoDefaultAction();
            events.Should().BeEmpty();

            dataGridView.CreateControl();
            accessibleObject.DoDefaultAction();
            events.Should().Equal("CellContentClick");
            cell.Value.Should().BeSameAs(image);
        }
    }

    // Scenario: ImageLayout defaults to Normal, accepts every defined value, rejects undefined values, and Clone
    // preserves ImageLayout, Description and ValueIsIcon.
    [WinFormsTheory]
    [InlineData(DataGridViewImageCellLayout.NotSet)]
    [InlineData(DataGridViewImageCellLayout.Normal)]
    [InlineData(DataGridViewImageCellLayout.Stretch)]
    [InlineData(DataGridViewImageCellLayout.Zoom)]
    public void ImageLayout_SetAndClone_RoundTrips(DataGridViewImageCellLayout layout)
    {
        using DataGridViewImageCell cell = new(valueIsIcon: true);
        cell.ImageLayout.Should().Be(DataGridViewImageCellLayout.Normal);

        cell.ImageLayout = layout;
        cell.Description = "Status icon";

        cell.ImageLayout.Should().Be(layout);
        using DataGridViewImageCell clone = (DataGridViewImageCell)cell.Clone();
        clone.ImageLayout.Should().Be(layout);
        clone.Description.Should().Be("Status icon");
        clone.ValueIsIcon.Should().BeTrue();
    }

    // Scenario: undefined ImageLayout values are rejected and the previous layout is preserved.
    [WinFormsTheory]
    [InlineData((DataGridViewImageCellLayout)(-1))]
    [InlineData((DataGridViewImageCellLayout)4)]
    public void ImageLayout_SetInvalidValue_ThrowsInvalidEnumArgumentException(DataGridViewImageCellLayout value)
    {
        using DataGridViewImageCell cell = new() { ImageLayout = DataGridViewImageCellLayout.Zoom };

        Action action = () => cell.ImageLayout = value;

        action.Should().Throw<InvalidEnumArgumentException>().WithParameterName("value");
        cell.ImageLayout.Should().Be(DataGridViewImageCellLayout.Zoom);
    }
}
