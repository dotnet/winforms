// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.ComponentModel.Design.Serialization;
using System.Drawing;
using System.Windows.Forms.Design.Behavior;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Exercises table layout editing through a hosted designer.
/// </summary>
public class TableLayoutPanelHostedDesignerTests
{
    [WinFormsTheory]
    [InlineData(nameof(TableLayoutPanel.RowCount), 0)]
    [InlineData(nameof(TableLayoutPanel.RowCount), -1)]
    [InlineData(nameof(TableLayoutPanel.ColumnCount), 0)]
    [InlineData(nameof(TableLayoutPanel.ColumnCount), -1)]
    public void CountDescriptor_RejectsNonPositiveValueWithoutChangingLayout(string propertyName, int value)
    {
        // Negative and zero edits through the property grid must not change counts or styles.
        using DesignSurface surface = new(typeof(TestRootComponent));
        var (_, table, _) = CreateTable(surface);
        PropertyDescriptor property = TypeDescriptor.GetProperties(table)[propertyName]!;
        var rows = GetStyleValues(table, isRow: true);
        var columns = GetStyleValues(table, isRow: false);

        Assert.True(property.IsBrowsable);
        Assert.Equal(typeof(TableLayoutPanelDesigner), property.ComponentType);
        Exception thrown = Assert.ThrowsAny<Exception>(() => property.SetValue(table, value));
        var exception = Assert.IsType<ArgumentException>(thrown.GetBaseException());
        Assert.Equal(string.Format(SR.TableLayoutPanelDesignerInvalidColumnRowCount, propertyName), exception.Message);
        Assert.Equal(2, table.RowCount);
        Assert.Equal(2, table.ColumnCount);
        Assert.Equal(rows, GetStyleValues(table, isRow: true));
        Assert.Equal(columns, GetStyleValues(table, isRow: false));
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Verbs_AddAndRemoveStylesAndStopAtOne(bool isRow)
    {
        // Adding and removing an axis must update its styles and prevent removing the last cell.
        using DesignSurface surface = new(typeof(TestRootComponent));
        var (host, table, designer) = CreateTable(surface);
        DesignerVerb add = GetVerb(designer, isRow, add: true);
        DesignerVerb remove = GetVerb(designer, isRow, add: false);
        TableLayoutStyle[] original = [.. GetStyles(table, isRow)];
        var originalValues = GetStyleValues(table, isRow);
        var otherValues = GetStyleValues(table, !isRow);
        List<bool> commits = [];
        host.TransactionClosed += (_, e) => commits.Add(e.TransactionCommitted);

        add.Invoke();

        Assert.Equal(3, isRow ? table.RowCount : table.ColumnCount);
        TableLayoutStyle[] added = [.. GetStyles(table, isRow)];
        Assert.Equal(3, added.Length);
        Assert.Equal(original, added[..2]);
        Assert.Equal(originalValues, GetStyleValues(table, isRow)[..2]);
        Assert.Equal(SizeType.Absolute, added[2].SizeType);

        remove.Invoke();

        Assert.Equal(2, isRow ? table.RowCount : table.ColumnCount);
        Assert.Equal(original, GetStyles(table, isRow));
        Assert.Equal(originalValues, GetStyleValues(table, isRow));
        remove.Invoke();

        Assert.Equal(1, isRow ? table.RowCount : table.ColumnCount);
        Assert.Same(original[0], Assert.Single(GetStyles(table, isRow)));
        Assert.False(remove.Enabled);
        remove.Invoke();

        Assert.Equal(1, isRow ? table.RowCount : table.ColumnCount);
        Assert.Same(original[0], Assert.Single(GetStyles(table, isRow)));
        Assert.Equal(2, isRow ? table.ColumnCount : table.RowCount);
        Assert.Equal(originalValues[0], Assert.Single(GetStyleValues(table, isRow)));
        Assert.Equal(otherValues, GetStyleValues(table, !isRow));
        Assert.Equal([true, true, true], commits);
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void RemoveVerb_TrimsSpanningControlAndDestroysControlAnchoredInRemovedCell(bool isRow)
    {
        // Removing the final row or column preserves a control anchored outside it, but destroys one anchored in it.
        using DesignSurface surface = new(typeof(TestRootComponent));
        var (host, table, designer) = CreateTable(surface);
        table.GrowStyle = TableLayoutPanelGrowStyle.FixedSize;
        var spanning = (Button)host.CreateComponent(typeof(Button), "spanningButton");
        var anchored = (Button)host.CreateComponent(typeof(Button), "anchoredButton");
        table.Controls.Add(spanning, column: 0, row: 0);
        SetSpan(table, spanning, isRow, 2);
        table.Controls.Add(anchored, column: 1, row: 1);
        Assert.Same(spanning, GetBoundaryControl(table, isRow));
        Assert.Same(anchored, table.GetControlFromPosition(1, 1));

        GetVerb(designer, isRow, add: false).Invoke();

        Assert.Equal(1, isRow ? table.RowCount : table.ColumnCount);
        Assert.Single(GetStyles(table, isRow));
        Assert.Same(spanning, Assert.Single(table.Controls.Cast<Control>()));
        Assert.Same(spanning, table.GetControlFromPosition(0, 0));
        Assert.Equal(1, isRow ? table.GetRowSpan(spanning) : table.GetColumnSpan(spanning));
        Assert.Null(anchored.Parent);
        Assert.Null(anchored.Site);
        Assert.True(anchored.IsDisposed);
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void RemoveVerb_CancelingOuterTransactionRestoresStyleAndSpannedCell(bool isRow)
    {
        // Canceling the host edit restores the removed style and occupancy of the spanning control.
        using DesignSurface surface = new(typeof(TestRootComponent));
        var (host, table, designer) = CreateTable(surface);
        var control = (Button)host.CreateComponent(typeof(Button), "spanningButton");
        TableLayoutPanelCellPosition anchor = isRow ? new(1, 0) : new(0, 1);
        table.Controls.Add(control, anchor.Column, anchor.Row);
        SetSpan(table, control, isRow, 2);
        if (isRow)
        {
            table.RowStyles[1].SizeType = SizeType.Absolute;
            table.RowStyles[1].Height = 37;
        }
        else
        {
            table.ColumnStyles[1].SizeType = SizeType.Absolute;
            table.ColumnStyles[1].Width = 37;
        }

        var original = GetStyleValues(table, isRow);
        Assert.Same(control, table.GetControlFromPosition(1, 1));
        using TestUndoEngine undo = EnableUndo(surface, host);

        using DesignerTransaction transaction = host.CreateTransaction("Edit table layout");
        GetVerb(designer, isRow, add: false).Invoke();
        Assert.Equal(1, isRow ? table.RowCount : table.ColumnCount);
        Assert.Single(GetStyles(table, isRow));
        Assert.Equal(1, isRow ? table.GetRowSpan(control) : table.GetColumnSpan(control));

        transaction.Cancel();

        Assert.False(host.InTransaction);
        Assert.Equal(2, isRow ? table.RowCount : table.ColumnCount);
        Assert.Equal(original, GetStyleValues(table, isRow));
        Assert.Equal(2, isRow ? table.GetRowSpan(control) : table.GetColumnSpan(control));
        Assert.Equal(anchor, table.GetCellPosition(control));
        Assert.Same(control, table.GetControlFromPosition(anchor.Column, anchor.Row));
        Assert.Same(control, table.GetControlFromPosition(1, 1));
    }

    [WinFormsTheory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public void ResizeBoundary_CommitsOnMouseUpAndRestoresStylesOnCaptureLoss(bool isRow, bool cancel)
    {
        // Resizing transfers space between adjacent styles, and losing capture rolls back that edit.
        using DesignSurface surface = new(typeof(TestRootComponent));
        var (host, table, designer) = CreateTable(surface);
        const float InitialSize = 40;
        const int Delta = 5;
        for (int i = 0; i < 2; i++)
        {
            if (isRow)
            {
                table.RowStyles[i].SizeType = SizeType.Absolute;
                table.RowStyles[i].Height = InitialSize;
            }
            else
            {
                table.ColumnStyles[i].SizeType = SizeType.Absolute;
                table.ColumnStyles[i].Width = InitialSize;
            }
        }

        var original = GetStyleValues(table, isRow);
        var other = GetStyleValues(table, !isRow);
        (SizeType Mode, float Size)[] resized =
        [
            (SizeType.Absolute, InitialSize + Delta),
            (SizeType.Absolute, InitialSize - Delta)
        ];
        using TestUndoEngine undo = EnableUndo(surface, host);
        var behaviorService = Assert.IsType<BehaviorService>(surface.GetService(typeof(BehaviorService)));
        TableLayoutPanelBehavior behavior = new(table, designer, table.Site!);
        TableLayoutPanelResizeGlyph glyph = new(
            Rectangle.Empty, GetStyles(table, isRow).First(), isRow ? Cursors.HSplit : Cursors.VSplit, behavior);
        Point target = isRow ? new(0, Delta) : new(Delta, 0);
        List<bool> commits = [];
        host.TransactionClosed += (_, e) =>
        {
            if (!undo.UndoInProgress)
            {
                commits.Add(e.TransactionCommitted);
            }
        };

        try
        {
            behavior.OnMouseDown(glyph, MouseButtons.Left, Point.Empty);
            Assert.True(host.InTransaction);
            Assert.Empty(commits);

            behavior.OnMouseMove(glyph, MouseButtons.Left, target);
            Assert.Equal(resized, GetStyleValues(table, isRow));
            Assert.Equal(other, GetStyleValues(table, !isRow));
            Assert.True(host.InTransaction);

            if (cancel)
            {
                behavior.OnLoseCapture(glyph, EventArgs.Empty);
            }
            else
            {
                behavior.OnMouseUp(glyph, MouseButtons.Left);
            }

            Assert.False(host.InTransaction);
            Assert.Equal(!cancel, Assert.Single(commits));
            Assert.Equal(cancel ? original : resized, GetStyleValues(table, isRow));
            Assert.Equal(other, GetStyleValues(table, !isRow));
            Assert.NotSame(behavior, behaviorService.CurrentBehavior);
            Assert.False(behaviorService.HasCapture);
            Assert.False(behaviorService.AdornerWindowControl.Capture);

            if (cancel)
            {
                Assert.Empty(undo.UndoActions);
            }
            else
            {
                Assert.Single(undo.UndoActions).Invoke();
                Assert.Equal(original, GetStyleValues(table, isRow));
                Assert.Equal(other, GetStyleValues(table, !isRow));
            }
        }
        finally
        {
            try
            {
                behavior.OnLoseCapture(glyph, EventArgs.Empty);
                if (behaviorService.CurrentBehavior == behavior)
                {
                    behaviorService.PopBehavior(behavior);
                }
            }
            finally
            {
                behaviorService.AdornerWindowControl.Capture = false;
            }
        }
    }

    private static TestUndoEngine EnableUndo(DesignSurface surface, IDesignerHost host)
    {
        var services = (IServiceContainer)host;
        services.AddService(typeof(ComponentSerializationService), new CodeDomComponentSerializationService(surface));
        TestUndoEngine undo = new(surface);
        services.AddService(typeof(UndoEngine), undo);
        return undo;
    }

    private static (IDesignerHost Host, TableLayoutPanel Table, TableLayoutPanelDesigner Designer) CreateTable(DesignSurface surface)
    {
        Assert.True(surface.IsLoaded);
        var host = Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
        var table = (TableLayoutPanel)host.CreateComponent(typeof(TableLayoutPanel), "layoutPanel");
        var designer = Assert.IsType<TableLayoutPanelDesigner>(host.GetDesigner(table));
        designer.InitializeNewComponent(defaultValues: null);
        return (host, table, designer);
    }

    private static DesignerVerb GetVerb(TableLayoutPanelDesigner designer, bool isRow, bool add)
    {
        string text = (isRow, add) switch
        {
            (true, true) => SR.TableLayoutPanelDesignerAddRow,
            (true, false) => SR.TableLayoutPanelDesignerRemoveRow,
            (false, true) => SR.TableLayoutPanelDesignerAddColumn,
            _ => SR.TableLayoutPanelDesignerRemoveColumn
        };

        string normalizedText = new DesignerVerb(text, (_, _) => { }).Text;
        return Assert.Single(designer.Verbs.Cast<DesignerVerb>(), verb => verb.Text == normalizedText);
    }

    private static IEnumerable<TableLayoutStyle> GetStyles(TableLayoutPanel table, bool isRow)
        => isRow ? table.RowStyles.Cast<TableLayoutStyle>() : table.ColumnStyles.Cast<TableLayoutStyle>();

    private static (SizeType Mode, float Size)[] GetStyleValues(TableLayoutPanel table, bool isRow)
        => isRow
            ? [.. table.RowStyles.Cast<RowStyle>().Select(style => (style.SizeType, style.Height))]
            : [.. table.ColumnStyles.Cast<ColumnStyle>().Select(style => (style.SizeType, style.Width))];

    private static Control? GetBoundaryControl(TableLayoutPanel table, bool isRow)
        => isRow ? table.GetControlFromPosition(0, 1) : table.GetControlFromPosition(1, 0);

    private static void SetSpan(TableLayoutPanel table, Control control, bool isRow, int span)
    {
        if (isRow)
        {
            table.SetRowSpan(control, span);
        }
        else
        {
            table.SetColumnSpan(control, span);
        }
    }

    /// <summary>
    ///  Hosts the table without the document designer's clipboard commands.
    /// </summary>
    [Designer(typeof(TestRootDesigner), typeof(IRootDesigner))]
    private sealed class TestRootComponent : Component;

    /// <summary>
    ///  Provides a root designer without creating a design view.
    /// </summary>
    private sealed class TestRootDesigner : ComponentDesigner, IRootDesigner
    {
        private IServiceContainer? _services;
        private DesignerFrame? _frame;
        private BehaviorService? _behavior;

        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();

        public override void Initialize(IComponent component)
        {
            base.Initialize(component);
            ISite site = component.Site!;
            _services = (IServiceContainer)site.GetService(typeof(IDesignerHost))!;
            _frame = new DesignerFrame(site) { Visible = false };
            _behavior = new BehaviorService(site, _frame);
            _behavior.AdornerWindowControl.Visible = false;
            _services.AddService(typeof(BehaviorService), _behavior);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _services?.RemoveService(typeof(BehaviorService));
                _behavior?.Dispose();
                _frame?.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    /// <summary>
    ///  Rolls back canceled transactions and captures units from committed edits.
    /// </summary>
    private sealed class TestUndoEngine(IServiceProvider provider) : UndoEngine(provider)
    {
        internal List<Action> UndoActions { get; } = [];

        protected override void AddUndoUnit(UndoUnit unit) => UndoActions.Add(unit.Undo);
    }
}
