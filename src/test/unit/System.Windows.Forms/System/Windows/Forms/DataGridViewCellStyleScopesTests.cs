// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Reflection;

namespace System.Windows.Forms.Tests;

public class DataGridViewCellStyleScopesTests
{
    private const DataGridViewCellStyleScopes AllScopes =
        DataGridViewCellStyleScopes.Cell
        | DataGridViewCellStyleScopes.Column
        | DataGridViewCellStyleScopes.Row
        | DataGridViewCellStyleScopes.DataGridView
        | DataGridViewCellStyleScopes.ColumnHeaders
        | DataGridViewCellStyleScopes.RowHeaders
        | DataGridViewCellStyleScopes.Rows
        | DataGridViewCellStyleScopes.AlternatingRows;

    // Scopes whose styles follow the grid's ambient Font (and, for DataGridView, ForeColor).
    private static readonly DataGridViewCellStyleScopes[] s_ambientScopes =
    [
        DataGridViewCellStyleScopes.DataGridView,
        DataGridViewCellStyleScopes.ColumnHeaders,
        DataGridViewCellStyleScopes.RowHeaders
    ];

    // Scenario: every scope identifier keeps its documented numeric value, so persisted or
    // interop values and bitwise checks against CellStyleScope remain stable.
    [Theory]
    [InlineData(DataGridViewCellStyleScopes.None, 0x00)]
    [InlineData(DataGridViewCellStyleScopes.Cell, 0x01)]
    [InlineData(DataGridViewCellStyleScopes.Column, 0x02)]
    [InlineData(DataGridViewCellStyleScopes.Row, 0x04)]
    [InlineData(DataGridViewCellStyleScopes.DataGridView, 0x08)]
    [InlineData(DataGridViewCellStyleScopes.ColumnHeaders, 0x10)]
    [InlineData(DataGridViewCellStyleScopes.RowHeaders, 0x20)]
    [InlineData(DataGridViewCellStyleScopes.Rows, 0x40)]
    [InlineData(DataGridViewCellStyleScopes.AlternatingRows, 0x80)]
    public void DataGridViewCellStyleScopes_Value_MatchesDeclaredConstant(DataGridViewCellStyleScopes scope, int expected)
    {
        ((int)scope).Should().Be(expected);
    }

    // Scenario: the enum is a [Flags] set of exactly nine names in which every non-None member
    // is a distinct single bit, so a style shared by several owners can carry all of them at once.
    [Fact]
    public void DataGridViewCellStyleScopes_Members_AreDistinctSingleBitFlags()
    {
        typeof(DataGridViewCellStyleScopes).GetCustomAttribute<FlagsAttribute>().Should().NotBeNull();

        DataGridViewCellStyleScopes[] values = Enum.GetValues<DataGridViewCellStyleScopes>();
        values.Should().HaveCount(9);

        int combined = 0;
        foreach (DataGridViewCellStyleScopes value in values.Where(v => v != DataGridViewCellStyleScopes.None))
        {
            int bits = (int)value;
            int.PopCount(bits).Should().Be(1, $"{value} must be a single bit");
            (combined & bits).Should().Be(0, $"{value} must not overlap another member");
            combined |= bits;
        }

        ((DataGridViewCellStyleScopes)combined).Should().Be(AllScopes);
        ((int)AllScopes).Should().Be(0xFF);
        AllScopes.ToString().Should().Be("Cell, Column, Row, DataGridView, ColumnHeaders, RowHeaders, Rows, AlternatingRows");
        (DataGridViewCellStyleScopes.Cell | DataGridViewCellStyleScopes.Column).HasFlag(DataGridViewCellStyleScopes.Column).Should().BeTrue();
        (DataGridViewCellStyleScopes.Cell | DataGridViewCellStyleScopes.Column).HasFlag(DataGridViewCellStyleScopes.Row).Should().BeFalse();
    }

    // Scenario: scope is ownership bookkeeping maintained by the grid. Applications can read it
    // from the content-changed event but cannot assign it through any public member.
    [Fact]
    public void DataGridViewCellStyleScopes_Scope_IsNotPubliclyAssignable()
    {
        typeof(DataGridViewCellStyle).GetProperty("Scope", BindingFlags.Public | BindingFlags.Instance).Should().BeNull();

        PropertyInfo? cellStyleScope = typeof(DataGridViewCellStyleContentChangedEventArgs).GetProperty(
            nameof(DataGridViewCellStyleContentChangedEventArgs.CellStyleScope));
        cellStyleScope.Should().NotBeNull();
        cellStyleScope!.CanWrite.Should().BeFalse();
        cellStyleScope.PropertyType.Should().Be<DataGridViewCellStyleScopes>();
    }

    // Scenario: a header style starts with automatic glyph color and reports only actual
    // color changes, including clearing an override, without affecting preferred size.
    [WinFormsFact]
    public void DataGridViewCellStyle_SortGlyphColor_NotifiesOnlyWhenColorChanges()
    {
        using DataGridView grid = new();
        DataGridViewCellStyle style = grid.ColumnHeadersDefaultCellStyle;
        List<Color> changes = [];
        grid.CellStyleContentChanged += (sender, e) =>
        {
            Assert.Same(grid, sender);
            Assert.Same(style, e.CellStyle);
            Assert.Equal(DataGridViewCellStyleScopes.ColumnHeaders, e.CellStyleScope);
            Assert.False(e.ChangeAffectsPreferredSize);
            changes.Add(e.CellStyle.SortGlyphColor);
        };

        Assert.Equal(Color.Empty, style.SortGlyphColor);
        style.SortGlyphColor = Color.Empty;
        style.SortGlyphColor = Color.Coral;
        style.SortGlyphColor = Color.Coral;
        style.SortGlyphColor = Color.Purple;
        style.SortGlyphColor = Color.Empty;
        style.SortGlyphColor = Color.Empty;

        Assert.Equal(new[] { Color.Coral, Color.Purple, Color.Empty }, changes);
        Assert.Equal(Color.Empty, style.SortGlyphColor);
        Assert.False(grid.IsHandleCreated);
    }

    // Scenario: editing a grid-owned default style in place tags the notification with that
    // owner's scope, raises exactly that owner's changed event, and updates the effective
    // (inherited) style of the elements it governs.
    [WinFormsTheory]
    [InlineData(DataGridViewCellStyleScopes.DataGridView, nameof(DataGridView.DefaultCellStyleChanged))]
    [InlineData(DataGridViewCellStyleScopes.ColumnHeaders, nameof(DataGridView.ColumnHeadersDefaultCellStyleChanged))]
    [InlineData(DataGridViewCellStyleScopes.RowHeaders, nameof(DataGridView.RowHeadersDefaultCellStyleChanged))]
    [InlineData(DataGridViewCellStyleScopes.Rows, nameof(DataGridView.RowsDefaultCellStyleChanged))]
    [InlineData(DataGridViewCellStyleScopes.AlternatingRows, nameof(DataGridView.AlternatingRowsDefaultCellStyleChanged))]
    public void DataGridViewCellStyleScopes_GridOwnedStyleEdit_RaisesOwnerNotificationAndPropagates(
        DataGridViewCellStyleScopes scope,
        string expectedEvent)
    {
        using DataGridView grid = CreateGrid();
        DataGridViewCellStyle style = GetGridOwnedStyle(grid, scope);
        style.Scope.Should().Be(scope);
        GetGridOwnedEffectiveStyle(grid, scope).BackColor.Should().NotBe(Color.Coral);

        StyleEventRecorder recorder = new(grid);
        style.BackColor = Color.Coral;

        recorder.ContentChanges.Should().ContainSingle();
        recorder.ContentChanges[0].CellStyle.Should().BeSameAs(style);
        recorder.ContentChanges[0].CellStyleScope.Should().Be(scope);
        recorder.Events.Should().Equal(expectedEvent, nameof(DataGridView.CellStyleContentChanged));
        GetGridOwnedEffectiveStyle(grid, scope).BackColor.Should().Be(Color.Coral);
    }

    // Scenario: editing a column-, row-, cell- or header-cell-owned style in place reports the
    // owning scope through CellStyleContentChanged only. The replacement events
    // (ColumnDefaultCellStyleChanged, RowDefaultCellStyleChanged, CellStyleChanged) and the
    // grid-level default style events are not raised, yet the owner's effective style updates.
    [WinFormsTheory]
    [InlineData("Column", DataGridViewCellStyleScopes.Column)]
    [InlineData("Row", DataGridViewCellStyleScopes.Row)]
    [InlineData("Cell", DataGridViewCellStyleScopes.Cell)]
    [InlineData("ColumnHeaderCell", DataGridViewCellStyleScopes.Cell)]
    [InlineData("RowHeaderCell", DataGridViewCellStyleScopes.Cell)]
    public void DataGridViewCellStyleScopes_ElementOwnedStyleEdit_RaisesOnlyContentChangedAndPropagates(
        string owner,
        DataGridViewCellStyleScopes expectedScope)
    {
        using DataGridView grid = CreateGrid();
        DataGridViewCell element = owner is "Column" or "Row" or "Cell"
            ? grid.Rows[0].Cells[0]
            : owner == "ColumnHeaderCell" ? grid.Columns[0].HeaderCell : grid.Rows[0].HeaderCell;
        DataGridViewCellStyle style = owner switch
        {
            "Column" => grid.Columns[0].DefaultCellStyle,
            "Row" => grid.Rows[0].DefaultCellStyle,
            _ => element.Style
        };

        style.Scope.Should().Be(expectedScope);
        element.InheritedStyle.BackColor.Should().NotBe(Color.Coral);

        StyleEventRecorder recorder = new(grid);
        style.BackColor = Color.Coral;

        recorder.ContentChanges.Should().ContainSingle();
        recorder.ContentChanges[0].CellStyle.Should().BeSameAs(style);
        recorder.ContentChanges[0].CellStyleScope.Should().Be(expectedScope);
        recorder.Events.Should().Equal(nameof(DataGridView.CellStyleContentChanged));
        element.InheritedStyle.BackColor.Should().Be(Color.Coral);
    }

    // Scenario: assigning one style instance to every owner composes all eight scope flags. A single
    // edit then produces one content notification carrying the composite scope and one changed event
    // per grid-level owner. Replacing owners one by one clears only that owner's flag; once no owner
    // remains, the style is detached and edits no longer notify the grid.
    [WinFormsFact]
    public void DataGridViewCellStyleScopes_SharedStyle_ComposesAndReleasesScopesPerOwner()
    {
        using DataGridView grid = CreateGrid();
        DataGridViewCellStyle shared = CreateCompleteStyle(grid);
        DataGridViewColumn column = grid.Columns[0];
        DataGridViewRow row = grid.Rows[0];
        DataGridViewCell cell = row.Cells[0];

        grid.DefaultCellStyle = shared;
        grid.ColumnHeadersDefaultCellStyle = shared;
        grid.RowHeadersDefaultCellStyle = shared;
        grid.RowsDefaultCellStyle = shared;
        grid.AlternatingRowsDefaultCellStyle = shared;
        column.DefaultCellStyle = shared;
        row.DefaultCellStyle = shared;
        cell.Style = shared;

        shared.Scope.Should().Be(AllScopes);

        StyleEventRecorder recorder = new(grid);
        shared.BackColor = Color.Coral;

        recorder.ContentChanges.Should().ContainSingle();
        recorder.ContentChanges[0].CellStyleScope.Should().Be(AllScopes);
        recorder.Events.Should().Equal(
            nameof(DataGridView.DefaultCellStyleChanged),
            nameof(DataGridView.ColumnHeadersDefaultCellStyleChanged),
            nameof(DataGridView.RowHeadersDefaultCellStyleChanged),
            nameof(DataGridView.RowsDefaultCellStyleChanged),
            nameof(DataGridView.AlternatingRowsDefaultCellStyleChanged),
            nameof(DataGridView.CellStyleContentChanged));

        (DataGridViewCellStyleScopes Scope, Action Release)[] owners =
        [
            (DataGridViewCellStyleScopes.Cell, () => cell.Style = new DataGridViewCellStyle()),
            (DataGridViewCellStyleScopes.Column, () => column.DefaultCellStyle = new DataGridViewCellStyle()),
            (DataGridViewCellStyleScopes.Row, () => row.DefaultCellStyle = new DataGridViewCellStyle()),
            (DataGridViewCellStyleScopes.ColumnHeaders, () => grid.ColumnHeadersDefaultCellStyle = CreateCompleteStyle(grid)),
            (DataGridViewCellStyleScopes.RowHeaders, () => grid.RowHeadersDefaultCellStyle = CreateCompleteStyle(grid)),
            (DataGridViewCellStyleScopes.Rows, () => grid.RowsDefaultCellStyle = new DataGridViewCellStyle()),
            (DataGridViewCellStyleScopes.AlternatingRows, () => grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle()),
            (DataGridViewCellStyleScopes.DataGridView, () => grid.DefaultCellStyle = CreateCompleteStyle(grid)),
        ];

        DataGridViewCellStyleScopes remaining = AllScopes;
        int edit = 0;
        foreach ((DataGridViewCellStyleScopes scope, Action release) in owners)
        {
            release();
            remaining &= ~scope;
            shared.Scope.Should().Be(remaining, $"releasing {scope} must clear only that flag");

            // The owners that remain must still receive notifications for the shared instance.
            recorder.Clear();
            shared.BackColor = edit++ % 2 == 0 ? Color.SeaGreen : Color.Coral;
            if (remaining == DataGridViewCellStyleScopes.None)
            {
                recorder.Events.Should().BeEmpty();
            }
            else
            {
                recorder.ContentChanges.Should().ContainSingle($"after releasing {scope}");
                recorder.ContentChanges[0].CellStyleScope.Should().Be(remaining);
            }
        }

        shared.Scope.Should().Be(DataGridViewCellStyleScopes.None);
    }

    // Scenario: the cell and column flags are checked independently, so a style shared by a cell and
    // its column reports both flags in one notification without raising any replacement event.
    [WinFormsFact]
    public void DataGridViewCellStyleScopes_CellAndColumnSharedStyle_ReportsCompositeScopeOnce()
    {
        using DataGridView grid = CreateGrid();
        DataGridViewCellStyle shared = new();
        grid.Columns[0].DefaultCellStyle = shared;
        grid.Rows[1].Cells[0].Style = shared;

        StyleEventRecorder recorder = new(grid);
        shared.Padding = new Padding(3);

        recorder.ContentChanges.Should().ContainSingle();
        recorder.ContentChanges[0].CellStyleScope.Should().Be(DataGridViewCellStyleScopes.Cell | DataGridViewCellStyleScopes.Column);
        recorder.Events.Should().Equal(nameof(DataGridView.CellStyleContentChanged));
        GetIndependentInheritedStyle(grid.Rows[0].Cells[0]).Padding.Should().Be(new Padding(3));
        GetIndependentInheritedStyle(grid.Rows[1].Cells[0]).Padding.Should().Be(new Padding(3));
    }

    // Scenario: two owners of the same kind (two cells, two columns or two rows) share one style.
    // The scope flag is set once rather than doubled, and a single edit raises one content
    // notification with that scope and reaches the effective style of both owners.
    [WinFormsTheory]
    [InlineData(DataGridViewCellStyleScopes.Cell)]
    [InlineData(DataGridViewCellStyleScopes.Column)]
    [InlineData(DataGridViewCellStyleScopes.Row)]
    public void DataGridViewCellStyleScopes_SameScopeSharedStyle_NotifiesOnceAndReachesEveryOwner(DataGridViewCellStyleScopes scope)
    {
        using DataGridView grid = CreateGrid();
        grid.Columns.Add(new DataGridViewTextBoxColumn());
        DataGridViewCellStyle shared = new();

        DataGridViewCell[] affectedCells;
        switch (scope)
        {
            case DataGridViewCellStyleScopes.Cell:
                grid.Rows[0].Cells[0].Style = shared;
                grid.Rows[1].Cells[1].Style = shared;
                affectedCells = [grid.Rows[0].Cells[0], grid.Rows[1].Cells[1]];
                break;
            case DataGridViewCellStyleScopes.Column:
                grid.Columns[0].DefaultCellStyle = shared;
                grid.Columns[1].DefaultCellStyle = shared;
                affectedCells = [grid.Rows[0].Cells[0], grid.Rows[0].Cells[1]];
                break;
            default:
                grid.Rows[0].DefaultCellStyle = shared;
                grid.Rows[1].DefaultCellStyle = shared;
                affectedCells = [grid.Rows[0].Cells[0], grid.Rows[1].Cells[0]];
                break;
        }

        shared.Scope.Should().Be(scope);

        StyleEventRecorder recorder = new(grid);
        shared.Padding = new Padding(4);

        recorder.Events.Should().Equal(nameof(DataGridView.CellStyleContentChanged));
        recorder.ContentChanges[0].CellStyle.Should().BeSameAs(shared);
        recorder.ContentChanges[0].CellStyleScope.Should().Be(scope);
        foreach (DataGridViewCell cell in affectedCells)
        {
            GetIndependentInheritedStyle(cell).Padding.Should().Be(new Padding(4));
        }
    }

    // Scenario: replacing an owner's style transfers the scope. The replaced instance becomes
    // unscoped and silent, while the new instance carries the owner's scope and notifies.
    [WinFormsTheory]
    [InlineData(DataGridViewCellStyleScopes.DataGridView)]
    [InlineData(DataGridViewCellStyleScopes.ColumnHeaders)]
    [InlineData(DataGridViewCellStyleScopes.RowHeaders)]
    [InlineData(DataGridViewCellStyleScopes.Rows)]
    [InlineData(DataGridViewCellStyleScopes.AlternatingRows)]
    [InlineData(DataGridViewCellStyleScopes.Column)]
    [InlineData(DataGridViewCellStyleScopes.Row)]
    [InlineData(DataGridViewCellStyleScopes.Cell)]
    public void DataGridViewCellStyleScopes_ReplacedStyle_LosesScopeAndStopsNotifying(DataGridViewCellStyleScopes scope)
    {
        using DataGridView grid = CreateGrid();
        DataGridViewCellStyle original = GetOwnedStyle(grid, scope);
        original.Scope.Should().Be(scope);

        DataGridViewCellStyle replacement = CreateCompleteStyle(grid);
        SetOwnedStyle(grid, scope, replacement);

        original.Scope.Should().Be(DataGridViewCellStyleScopes.None);
        replacement.Scope.Should().Be(scope);
        GetOwnedStyle(grid, scope).Should().BeSameAs(replacement);

        StyleEventRecorder recorder = new(grid);
        original.BackColor = Color.Coral;
        recorder.ContentChanges.Should().BeEmpty();

        replacement.BackColor = Color.Coral;
        recorder.ContentChanges.Should().ContainSingle();
        recorder.ContentChanges[0].CellStyleScope.Should().Be(scope);
    }

    // Scenario: a column's own style and its header cell's style carry their flags before the column
    // joins a grid but cannot notify one. Adding the column attaches both styles to the grid; removing
    // it clears their scopes, and the column's data cells release their styles too, so later edits no
    // longer reach the former grid.
    [WinFormsFact]
    public void DataGridViewCellStyleScopes_ColumnStyles_AttachAndDetachWithGrid()
    {
        using DataGridView grid = CreateGrid();
        using DataGridViewTextBoxColumn column = new();
        DataGridViewCellStyle style = column.DefaultCellStyle;
        DataGridViewCellStyle headerStyle = column.HeaderCell.Style;
        style.Scope.Should().Be(DataGridViewCellStyleScopes.Column);
        headerStyle.Scope.Should().Be(DataGridViewCellStyleScopes.Cell);

        StyleEventRecorder recorder = new(grid);
        style.BackColor = Color.Coral;
        headerStyle.BackColor = Color.Coral;
        recorder.Events.Should().BeEmpty();

        grid.Columns.Add(column);
        DataGridViewCellStyle cellStyle = grid.Rows[0].Cells[column.Index].Style;
        recorder.Clear();
        style.BackColor = Color.SeaGreen;
        recorder.ContentChanges.Should().ContainSingle();
        recorder.ContentChanges[0].CellStyleScope.Should().Be(DataGridViewCellStyleScopes.Column);
        grid.Rows[0].Cells[column.Index].InheritedStyle.BackColor.Should().Be(Color.SeaGreen);

        recorder.Clear();
        headerStyle.BackColor = Color.SeaGreen;
        recorder.ContentChanges.Should().ContainSingle();
        recorder.ContentChanges[0].CellStyle.Should().BeSameAs(headerStyle);
        recorder.ContentChanges[0].CellStyleScope.Should().Be(DataGridViewCellStyleScopes.Cell);
        column.HeaderCell.InheritedStyle.BackColor.Should().Be(Color.SeaGreen);

        grid.Columns.Remove(column);
        style.Scope.Should().Be(DataGridViewCellStyleScopes.None);
        headerStyle.Scope.Should().Be(DataGridViewCellStyleScopes.None);
        cellStyle.Scope.Should().Be(DataGridViewCellStyleScopes.None);
        recorder.Clear();
        style.BackColor = Color.Coral;
        headerStyle.BackColor = Color.Coral;
        cellStyle.BackColor = Color.Coral;
        recorder.Events.Should().BeEmpty();
    }

    // Scenario: a detached row's own style, data cell style and header cell style carry their flags but
    // cannot notify a grid. Adding the row attaches each style so edits notify with the owner's scope;
    // removing the row clears each scope so later edits are silent.
    [WinFormsTheory]
    [InlineData("Row", DataGridViewCellStyleScopes.Row)]
    [InlineData("Cell", DataGridViewCellStyleScopes.Cell)]
    [InlineData("RowHeaderCell", DataGridViewCellStyleScopes.Cell)]
    public void DataGridViewCellStyleScopes_RowStyles_AttachAndDetachWithGrid(string owner, DataGridViewCellStyleScopes expectedScope)
    {
        using DataGridView grid = CreateGrid();
        using DataGridViewRow row = new();
        row.CreateCells(grid);
        DataGridViewCellStyle style = owner switch
        {
            "Row" => row.DefaultCellStyle,
            "Cell" => row.Cells[0].Style,
            "RowHeaderCell" => row.HeaderCell.Style,
            _ => throw new ArgumentOutOfRangeException(nameof(owner))
        };

        style.Scope.Should().Be(expectedScope);

        StyleEventRecorder recorder = new(grid);
        style.BackColor = Color.Coral;
        recorder.Events.Should().BeEmpty();

        int index = grid.Rows.Add(row);
        grid.Rows[index].Should().BeSameAs(row);
        recorder.Clear();
        style.BackColor = Color.SeaGreen;
        recorder.ContentChanges.Should().ContainSingle();
        recorder.ContentChanges[0].CellStyle.Should().BeSameAs(style);
        recorder.ContentChanges[0].CellStyleScope.Should().Be(expectedScope);
        recorder.Events.Should().Equal(nameof(DataGridView.CellStyleContentChanged));

        grid.Rows.Remove(row);
        style.Scope.Should().Be(DataGridViewCellStyleScopes.None);
        recorder.Clear();
        style.BackColor = Color.Coral;
        recorder.Events.Should().BeEmpty();
    }

    // Scenario: content notifications classify edits. Color-only edits do not affect preferred size;
    // layout-affecting edits do. The grid-level changed event mirrors that classification.
    [WinFormsTheory]
    [InlineData(nameof(DataGridViewCellStyle.BackColor), false)]
    [InlineData(nameof(DataGridViewCellStyle.ForeColor), false)]
    [InlineData(nameof(DataGridViewCellStyle.SelectionBackColor), false)]
    [InlineData(nameof(DataGridViewCellStyle.SelectionForeColor), false)]
    [InlineData(nameof(DataGridViewCellStyle.Padding), true)]
    [InlineData(nameof(DataGridViewCellStyle.Alignment), true)]
    [InlineData(nameof(DataGridViewCellStyle.WrapMode), true)]
    [InlineData(nameof(DataGridViewCellStyle.Format), true)]
    public void DataGridViewCellStyleScopes_DefaultStyleEdit_ReportsWhetherPreferredSizeIsAffected(string property, bool expected)
    {
        using DataGridView grid = CreateGrid();
        DataGridViewCellStyle style = grid.DefaultCellStyle;

        List<bool> gridLevel = [];
        grid.DefaultCellStyleChanged += (sender, e) =>
            gridLevel.Add(((DataGridViewCellStyleChangedEventArgs)e).ChangeAffectsPreferredSize);
        StyleEventRecorder recorder = new(grid);

        switch (property)
        {
            case nameof(DataGridViewCellStyle.BackColor): style.BackColor = Color.Coral; break;
            case nameof(DataGridViewCellStyle.ForeColor): style.ForeColor = Color.Coral; break;
            case nameof(DataGridViewCellStyle.SelectionBackColor): style.SelectionBackColor = Color.Coral; break;
            case nameof(DataGridViewCellStyle.SelectionForeColor): style.SelectionForeColor = Color.Coral; break;
            case nameof(DataGridViewCellStyle.Padding): style.Padding = new Padding(4); break;
            case nameof(DataGridViewCellStyle.Alignment): style.Alignment = DataGridViewContentAlignment.BottomRight; break;
            case nameof(DataGridViewCellStyle.WrapMode): style.WrapMode = DataGridViewTriState.True; break;
            case nameof(DataGridViewCellStyle.Format): style.Format = "N2"; break;
            default: throw new ArgumentOutOfRangeException(nameof(property));
        }

        recorder.ContentChanges.Should().ContainSingle();
        recorder.ContentChanges[0].ChangeAffectsPreferredSize.Should().Be(expected);
        gridLevel.Should().Equal(expected);
    }

    // Scenario: Tag is application data on the style, so editing it in place on an owned style
    // raises no content notification and no owner changed event.
    [WinFormsFact]
    public void DataGridViewCellStyleScopes_OwnedStyleTagEdit_DoesNotNotify()
    {
        using DataGridView grid = CreateGrid();
        DataGridViewCellStyle style = grid.DefaultCellStyle;
        StyleEventRecorder recorder = new(grid);

        style.Tag = "tag";

        style.Tag.Should().Be("tag");
        recorder.Events.Should().BeEmpty();
    }

    // Scenario: grid, column-header and row-header styles keep following every grid font change until
    // their own font is edited. Editing one scope's font stops only that scope from tracking.
    [WinFormsTheory]
    [InlineData(null)]
    [InlineData(DataGridViewCellStyleScopes.DataGridView)]
    [InlineData(DataGridViewCellStyleScopes.ColumnHeaders)]
    [InlineData(DataGridViewCellStyleScopes.RowHeaders)]
    public void DataGridViewCellStyleScopes_FontEdit_StopsOnlyThatScopeFromTrackingGridFont(DataGridViewCellStyleScopes? editedScope)
    {
        using Font customFont = new(FontFamily.GenericSerif, 13f);
        using Font firstGridFont = new(FontFamily.GenericSansSerif, 11f);
        using Font secondGridFont = new(FontFamily.GenericMonospace, 9f);
        using DataGridView grid = CreateGrid();

        // Realize the lazily created styles so each one exists before the grid font changes.
        foreach (DataGridViewCellStyleScopes scope in s_ambientScopes)
        {
            GetGridOwnedStyle(grid, scope).Font.Should().Be(grid.Font);
        }

        if (editedScope is { } edited)
        {
            GetGridOwnedStyle(grid, edited).Font = customFont;
        }

        foreach (Font gridFont in new[] { firstGridFont, secondGridFont })
        {
            grid.Font = gridFont;

            foreach (DataGridViewCellStyleScopes scope in s_ambientScopes)
            {
                GetGridOwnedStyle(grid, scope).Font.Should().Be(
                    scope == editedScope ? customFont : gridFont,
                    $"scope {scope} after the grid font became {gridFont.Name}");
            }
        }
    }

    // Scenario: one style shared by the grid and column-header scopes carries both flags, so a single
    // font edit stops both scopes from tracking the grid font while the row-header scope still tracks it.
    [WinFormsFact]
    public void DataGridViewCellStyleScopes_SharedStyleFontEdit_StopsEveryScopeItCarriesFromTrackingGridFont()
    {
        using Font customFont = new(FontFamily.GenericSerif, 13f);
        using Font gridFont = new(FontFamily.GenericSansSerif, 11f);
        using DataGridView grid = CreateGrid();
        DataGridViewCellStyle shared = CreateCompleteStyle(grid);
        grid.DefaultCellStyle = shared;
        grid.ColumnHeadersDefaultCellStyle = shared;
        grid.RowHeadersDefaultCellStyle.Font.Should().Be(grid.Font);
        shared.Scope.Should().Be(DataGridViewCellStyleScopes.DataGridView | DataGridViewCellStyleScopes.ColumnHeaders);

        shared.Font = customFont;
        grid.Font = gridFont;

        grid.DefaultCellStyle.Should().BeSameAs(shared);
        grid.ColumnHeadersDefaultCellStyle.Should().BeSameAs(shared);
        shared.Font.Should().Be(customFont);
        grid.RowHeadersDefaultCellStyle.Font.Should().Be(gridFont);
    }

    // Scenario: one style shared by the grid and row-header scopes still carries the grid flag, so
    // editing its ForeColor stops grid ForeColor tracking for that shared instance.
    [WinFormsFact]
    public void DataGridViewCellStyleScopes_SharedStyleForeColorEdit_StopsGridScopeFromTrackingGridForeColor()
    {
        using DataGridView grid = CreateGrid();
        DataGridViewCellStyle shared = CreateCompleteStyle(grid);
        grid.DefaultCellStyle = shared;
        grid.RowHeadersDefaultCellStyle = shared;
        shared.Scope.Should().Be(DataGridViewCellStyleScopes.DataGridView | DataGridViewCellStyleScopes.RowHeaders);

        shared.ForeColor = Color.SeaGreen;
        grid.ForeColor = Color.Coral;

        grid.DefaultCellStyle.Should().BeSameAs(shared);
        grid.RowHeadersDefaultCellStyle.Should().BeSameAs(shared);
        shared.ForeColor.Should().Be(Color.SeaGreen);
    }

    // Scenario: only the grid-scope default style keeps following every grid ForeColor change, and only
    // until its own ForeColor is edited. Header styles never track it, and editing a header style's
    // ForeColor does not stop the grid-scope style from tracking.
    [WinFormsTheory]
    [InlineData(null)]
    [InlineData(DataGridViewCellStyleScopes.DataGridView)]
    [InlineData(DataGridViewCellStyleScopes.ColumnHeaders)]
    [InlineData(DataGridViewCellStyleScopes.RowHeaders)]
    public void DataGridViewCellStyleScopes_ForeColorEdit_StopsOnlyGridScopeFromTrackingGridForeColor(DataGridViewCellStyleScopes? editedScope)
    {
        using DataGridView grid = CreateGrid();

        // Realize the lazily created styles so each one exists before the grid ForeColor changes.
        Dictionary<DataGridViewCellStyleScopes, Color> expected = s_ambientScopes.ToDictionary(
            scope => scope,
            scope => GetGridOwnedStyle(grid, scope).ForeColor);
        DataGridViewCellStyle defaultStyle = grid.DefaultCellStyle;

        if (editedScope is { } edited)
        {
            GetGridOwnedStyle(grid, edited).ForeColor = Color.SeaGreen;
            expected[edited] = Color.SeaGreen;
        }

        bool gridScopeTracks = editedScope != DataGridViewCellStyleScopes.DataGridView;
        int defaultChanged = 0;
        grid.DefaultCellStyleChanged += (sender, e) => defaultChanged++;

        foreach (Color gridForeColor in new[] { Color.Coral, Color.SteelBlue })
        {
            grid.ForeColor = gridForeColor;
            if (gridScopeTracks)
            {
                expected[DataGridViewCellStyleScopes.DataGridView] = gridForeColor;
            }

            grid.DefaultCellStyle.Should().BeSameAs(defaultStyle);
            foreach (DataGridViewCellStyleScopes scope in s_ambientScopes)
            {
                GetGridOwnedStyle(grid, scope).ForeColor.Should().Be(
                    expected[scope],
                    $"scope {scope} after the grid ForeColor became {gridForeColor.Name}");
            }
        }

        // While tracking, each grid change notifies once for the in-place edit and once for the ambient update.
        defaultChanged.Should().Be(gridScopeTracks ? 4 : 0);
    }

    private static DataGridView CreateGrid()
    {
        DataGridView grid = new() { AllowUserToAddRows = false };
        grid.Columns.Add(new DataGridViewTextBoxColumn());
        grid.Rows.Add(2);
        return grid;
    }

    // DataGridView.DefaultCellStyle returns the assigned instance only when every property is set;
    // otherwise it returns a scoped temporary copy.
    private static DataGridViewCellStyle CreateCompleteStyle(DataGridView grid) => new()
    {
        BackColor = Color.White,
        ForeColor = Color.Black,
        SelectionBackColor = Color.Navy,
        SelectionForeColor = Color.White,
        Font = grid.Font,
        Alignment = DataGridViewContentAlignment.MiddleLeft,
        WrapMode = DataGridViewTriState.False
    };

    // A data cell's InheritedStyle reuses one grid-wide placeholder object, so comparing two cells
    // through it would hide a regression that stopped filling a property for one of them. Resolve
    // each cell into its own style instead.
    private static DataGridViewCellStyle GetIndependentInheritedStyle(DataGridViewCell cell) =>
        cell.GetInheritedStyle(new DataGridViewCellStyle(), cell.RowIndex, includeColors: true);

    private static DataGridViewCellStyle GetGridOwnedStyle(DataGridView grid, DataGridViewCellStyleScopes scope) => scope switch
    {
        DataGridViewCellStyleScopes.DataGridView => grid.DefaultCellStyle,
        DataGridViewCellStyleScopes.ColumnHeaders => grid.ColumnHeadersDefaultCellStyle,
        DataGridViewCellStyleScopes.RowHeaders => grid.RowHeadersDefaultCellStyle,
        DataGridViewCellStyleScopes.Rows => grid.RowsDefaultCellStyle,
        DataGridViewCellStyleScopes.AlternatingRows => grid.AlternatingRowsDefaultCellStyle,
        _ => throw new ArgumentOutOfRangeException(nameof(scope))
    };

    // Row 1 is the first alternating row; row 0 uses the regular rows style.
    private static DataGridViewCellStyle GetGridOwnedEffectiveStyle(DataGridView grid, DataGridViewCellStyleScopes scope) => scope switch
    {
        DataGridViewCellStyleScopes.DataGridView => grid.Rows[0].Cells[0].InheritedStyle,
        DataGridViewCellStyleScopes.ColumnHeaders => grid.Columns[0].HeaderCell.InheritedStyle,
        DataGridViewCellStyleScopes.RowHeaders => grid.Rows[0].HeaderCell.InheritedStyle,
        DataGridViewCellStyleScopes.Rows => grid.Rows[0].Cells[0].InheritedStyle,
        DataGridViewCellStyleScopes.AlternatingRows => grid.Rows[1].Cells[0].InheritedStyle,
        _ => throw new ArgumentOutOfRangeException(nameof(scope))
    };

    private static DataGridViewCellStyle GetOwnedStyle(DataGridView grid, DataGridViewCellStyleScopes scope) => scope switch
    {
        DataGridViewCellStyleScopes.Column => grid.Columns[0].DefaultCellStyle,
        DataGridViewCellStyleScopes.Row => grid.Rows[0].DefaultCellStyle,
        DataGridViewCellStyleScopes.Cell => grid.Rows[0].Cells[0].Style,
        _ => GetGridOwnedStyle(grid, scope)
    };

    private static void SetOwnedStyle(DataGridView grid, DataGridViewCellStyleScopes scope, DataGridViewCellStyle style)
    {
        switch (scope)
        {
            case DataGridViewCellStyleScopes.DataGridView: grid.DefaultCellStyle = style; break;
            case DataGridViewCellStyleScopes.ColumnHeaders: grid.ColumnHeadersDefaultCellStyle = style; break;
            case DataGridViewCellStyleScopes.RowHeaders: grid.RowHeadersDefaultCellStyle = style; break;
            case DataGridViewCellStyleScopes.Rows: grid.RowsDefaultCellStyle = style; break;
            case DataGridViewCellStyleScopes.AlternatingRows: grid.AlternatingRowsDefaultCellStyle = style; break;
            case DataGridViewCellStyleScopes.Column: grid.Columns[0].DefaultCellStyle = style; break;
            case DataGridViewCellStyleScopes.Row: grid.Rows[0].DefaultCellStyle = style; break;
            case DataGridViewCellStyleScopes.Cell: grid.Rows[0].Cells[0].Style = style; break;
            default: throw new ArgumentOutOfRangeException(nameof(scope));
        }
    }

    private sealed class StyleEventRecorder
    {
        public StyleEventRecorder(DataGridView grid)
        {
            grid.DefaultCellStyleChanged += (sender, e) => Events.Add(nameof(DataGridView.DefaultCellStyleChanged));
            grid.ColumnHeadersDefaultCellStyleChanged += (sender, e) => Events.Add(nameof(DataGridView.ColumnHeadersDefaultCellStyleChanged));
            grid.RowHeadersDefaultCellStyleChanged += (sender, e) => Events.Add(nameof(DataGridView.RowHeadersDefaultCellStyleChanged));
            grid.RowsDefaultCellStyleChanged += (sender, e) => Events.Add(nameof(DataGridView.RowsDefaultCellStyleChanged));
            grid.AlternatingRowsDefaultCellStyleChanged += (sender, e) => Events.Add(nameof(DataGridView.AlternatingRowsDefaultCellStyleChanged));
            grid.ColumnDefaultCellStyleChanged += (sender, e) => Events.Add(nameof(DataGridView.ColumnDefaultCellStyleChanged));
            grid.RowDefaultCellStyleChanged += (sender, e) => Events.Add(nameof(DataGridView.RowDefaultCellStyleChanged));
            grid.CellStyleChanged += (sender, e) => Events.Add(nameof(DataGridView.CellStyleChanged));
            grid.CellStyleContentChanged += (sender, e) =>
            {
                sender.Should().BeSameAs(grid);
                Events.Add(nameof(DataGridView.CellStyleContentChanged));
                ContentChanges.Add(e);
            };
        }

        public List<string> Events { get; } = [];

        public List<DataGridViewCellStyleContentChangedEventArgs> ContentChanges { get; } = [];

        public void Clear()
        {
            Events.Clear();
            ContentChanges.Clear();
        }
    }
}
