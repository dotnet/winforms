// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using Windows.Win32.System.Com;
using Windows.Win32.System.Variant;
using Windows.Win32.UI.Accessibility;

namespace System.Windows.Forms.Tests.AccessibleObjects;

/// <summary>
///  Tests the native UI Automation pattern-provider interface for WinForms controls.
/// </summary>
public unsafe class UiaPatternProviderTests
{
    // Scenario: supported patterns return their native interface before and after handle creation.
    [WinFormsTheory]
    [InlineData("Button", (int)UIA_PATTERN_ID.UIA_InvokePatternId, false, true)]
    [InlineData("CheckBox", (int)UIA_PATTERN_ID.UIA_TogglePatternId, true, true)]
    [InlineData("RadioButton", (int)UIA_PATTERN_ID.UIA_SelectionItemPatternId, true, true)]
    [InlineData("TextBox", (int)UIA_PATTERN_ID.UIA_ValuePatternId, true, true)]
    [InlineData("TextBox", (int)UIA_PATTERN_ID.UIA_TextPatternId, true, true)]
    [InlineData("ScrollBar", (int)UIA_PATTERN_ID.UIA_RangeValuePatternId, true, true)]
    [InlineData("ListBox", (int)UIA_PATTERN_ID.UIA_SelectionPatternId, true, true)]
    [InlineData("ComboBox", (int)UIA_PATTERN_ID.UIA_ExpandCollapsePatternId, true, true)]
    [InlineData("DataGridView", (int)UIA_PATTERN_ID.UIA_GridPatternId, true, true)]
    [InlineData("DataGridView", (int)UIA_PATTERN_ID.UIA_TablePatternId, true, true)]
    [InlineData("CheckBox", (int)UIA_PATTERN_ID.UIA_SelectionPatternId, false, false)]
    [InlineData("Label", (int)UIA_PATTERN_ID.UIA_TogglePatternId, false, false)]
    public void GetPatternProvider_ReturnsSupportedInterface(
        string controlType,
        int patternId,
        bool expectedWithoutHandle,
        bool expectedWithHandle)
    {
        using Control control = CreateControl(controlType);
        AccessibleObject accessibleObject = control.AccessibilityObject;
        UIA_PATTERN_ID pattern = (UIA_PATTERN_ID)patternId;

        using (ComScope<IUnknown> withoutHandle = GetPattern(accessibleObject, pattern))
        {
            Assert.Equal(expectedWithoutHandle, !withoutHandle.IsNull);
            if (expectedWithoutHandle)
            {
                Assert.True(SupportsPatternInterface(withoutHandle, pattern));
            }
        }

        Assert.False(control.IsHandleCreated);
        _ = control.Handle;

        using ComScope<IUnknown> withHandle = GetPattern(accessibleObject, pattern);
        Assert.Equal(expectedWithHandle, !withHandle.IsNull);
        if (expectedWithHandle)
        {
            Assert.True(SupportsPatternInterface(withHandle, pattern));
        }
    }

    // Scenario: a missing output pointer is rejected without creating a control handle.
    [WinFormsFact]
    public void GetPatternProvider_NullOutput_ReturnsPointerError()
    {
        using CheckBox checkBox = new();
        using var provider = ComHelpers.GetComScope<IRawElementProviderSimple>(checkBox.AccessibilityObject);

        Assert.Equal(HRESULT.E_POINTER, provider.Value->GetPatternProvider(UIA_PATTERN_ID.UIA_TogglePatternId, null));
        Assert.False(checkBox.IsHandleCreated);
    }

    // Scenario: the Invoke provider activates an existing hidden button exactly once.
    [WinFormsFact]
    public void InvokeProvider_InvokesButton()
    {
        using Button button = new();
        int clicks = 0;
        button.Click += (_, _) => clicks++;
        _ = button.Handle;

        using ComScope<IUnknown> pattern = GetPattern(button.AccessibilityObject, UIA_PATTERN_ID.UIA_InvokePatternId);
        Assert.False(pattern.IsNull);
        using ComScope<IInvokeProvider> invoke = pattern.Query<IInvokeProvider>();
        invoke.Value->Invoke();

        Assert.Equal(1, clicks);
        Assert.False(PInvoke.IsWindowVisible(button));
    }

    // Scenario: the Toggle provider reports and cycles all three checkbox states.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ToggleProvider_CyclesThreeStates(bool createHandle)
    {
        using CheckBox checkBox = new() { ThreeState = true };
        if (createHandle)
        {
            _ = checkBox.Handle;
        }

        using ComScope<IUnknown> pattern = GetPattern(checkBox.AccessibilityObject, UIA_PATTERN_ID.UIA_TogglePatternId);
        Assert.False(pattern.IsNull);
        using ComScope<IToggleProvider> toggle = pattern.Query<IToggleProvider>();

        foreach (var (expectedBefore, expectedAfter) in new[]
        {
            (ToggleState.ToggleState_Off, ToggleState.ToggleState_On),
            (ToggleState.ToggleState_On, ToggleState.ToggleState_Indeterminate),
            (ToggleState.ToggleState_Indeterminate, ToggleState.ToggleState_Off)
        })
        {
            ToggleState state = default;
            Assert.Equal(HRESULT.S_OK, toggle.Value->get_ToggleState(&state));
            Assert.Equal(expectedBefore, state);
            toggle.Value->Toggle();
            Assert.Equal(HRESULT.S_OK, toggle.Value->get_ToggleState(&state));
            Assert.Equal(expectedAfter, state);
        }

        Assert.Equal(CheckState.Unchecked, checkBox.CheckState);
        Assert.Equal(createHandle, checkBox.IsHandleCreated);
    }

    // Scenario: the Value provider reflects current text and read-only state.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ValueProvider_ReportsTextAndReadOnly(bool readOnly)
    {
        using TextBox textBox = new() { Text = "initial", ReadOnly = readOnly };
        using ComScope<IUnknown> pattern = GetPattern(textBox.AccessibilityObject, UIA_PATTERN_ID.UIA_ValuePatternId);
        Assert.False(pattern.IsNull);
        using ComScope<IValueProvider> valueProvider = pattern.Query<IValueProvider>();

        BOOL actualReadOnly = default;
        Assert.Equal(HRESULT.S_OK, valueProvider.Value->get_IsReadOnly(&actualReadOnly));
        Assert.Equal(readOnly, (bool)actualReadOnly);

        BSTR value = default;
        Assert.Equal(HRESULT.S_OK, valueProvider.Value->get_Value(&value));
        Assert.Equal("initial", value.ToStringAndFree());

        textBox.Text = "updated";
        Assert.Equal(HRESULT.S_OK, valueProvider.Value->get_Value(&value));
        Assert.Equal("updated", value.ToStringAndFree());

        if (!readOnly)
        {
            fixed (char* newValue = "from provider")
            {
                valueProvider.Value->SetValue(newValue);
            }

            Assert.Equal("from provider", textBox.Text);
        }
    }

    // Scenario: the RangeValue provider exposes bounds and updates a scrollbar's value.
    [WinFormsFact]
    public void RangeValueProvider_ReportsBoundsAndChangesValue()
    {
        using HScrollBar scrollBar = new() { Minimum = 2, Maximum = 10, Value = 3 };
        _ = scrollBar.Handle;
        using ComScope<IUnknown> pattern = GetPattern(scrollBar.AccessibilityObject, UIA_PATTERN_ID.UIA_RangeValuePatternId);
        Assert.False(pattern.IsNull);
        using ComScope<IRangeValueProvider> range = pattern.Query<IRangeValueProvider>();

        double actual = 0;
        Assert.Equal(HRESULT.S_OK, range.Value->get_Minimum(&actual));
        Assert.Equal(2, actual);
        Assert.Equal(HRESULT.S_OK, range.Value->get_Maximum(&actual));
        Assert.Equal(10, actual);
        Assert.Equal(HRESULT.S_OK, range.Value->get_Value(&actual));
        Assert.Equal(3, actual);
        range.Value->SetValue(10);
        Assert.Equal(10, scrollBar.Value);
        Assert.Equal(HRESULT.S_OK, range.Value->get_Value(&actual));
        Assert.Equal(10, actual);
    }

    // Scenario: the SelectionItem provider reflects changes to a radio button's selected state.
    [WinFormsFact]
    public void SelectionItemProvider_ReportsRadioButtonState()
    {
        using RadioButton radioButton = new();
        using ComScope<IUnknown> pattern = GetPattern(radioButton.AccessibilityObject, UIA_PATTERN_ID.UIA_SelectionItemPatternId);
        Assert.False(pattern.IsNull);
        using ComScope<ISelectionItemProvider> selection = pattern.Query<ISelectionItemProvider>();
        BOOL selected = default;

        Assert.Equal(HRESULT.S_OK, selection.Value->get_IsSelected(&selected));
        Assert.False((bool)selected);
        radioButton.Checked = true;
        Assert.Equal(HRESULT.S_OK, selection.Value->get_IsSelected(&selected));
        Assert.True((bool)selected);
        radioButton.Checked = false;
        Assert.Equal(HRESULT.S_OK, selection.Value->get_IsSelected(&selected));
        Assert.False((bool)selected);
    }

    // Scenario: selecting a tree item updates selection and replaces the previous selection.
    [WinFormsFact]
    public void SelectionItemProvider_SelectsTreeNode()
    {
        using TreeView tree = new();
        TreeNode first = tree.Nodes.Add("First");
        TreeNode second = tree.Nodes.Add("Second");
        _ = tree.Handle;
        Assert.False(PInvoke.IsWindowVisible(tree));
        AccessibleObject? firstAccessibleObject = first.AccessibilityObject;
        AccessibleObject? secondAccessibleObject = second.AccessibilityObject;
        Assert.NotNull(firstAccessibleObject);
        Assert.NotNull(secondAccessibleObject);
        using ComScope<IUnknown> firstPattern = GetPattern(firstAccessibleObject, UIA_PATTERN_ID.UIA_SelectionItemPatternId);
        using ComScope<IUnknown> secondPattern = GetPattern(secondAccessibleObject, UIA_PATTERN_ID.UIA_SelectionItemPatternId);
        Assert.False(firstPattern.IsNull);
        Assert.False(secondPattern.IsNull);
        using ComScope<ISelectionItemProvider> firstSelection = firstPattern.Query<ISelectionItemProvider>();
        using ComScope<ISelectionItemProvider> secondSelection = secondPattern.Query<ISelectionItemProvider>();

        firstSelection.Value->Select();
        Assert.Same(first, tree.SelectedNode);
        secondSelection.Value->Select();
        Assert.Same(second, tree.SelectedNode);
        BOOL selected = default;
        Assert.Equal(HRESULT.S_OK, firstSelection.Value->get_IsSelected(&selected));
        Assert.False((bool)selected);
        Assert.Equal(HRESULT.S_OK, secondSelection.Value->get_IsSelected(&selected));
        Assert.True((bool)selected);
    }

    // Scenario: the Selection provider reflects the list box's selection mode.
    [WinFormsTheory]
    [InlineData(SelectionMode.None, false)]
    [InlineData(SelectionMode.One, false)]
    [InlineData(SelectionMode.MultiSimple, true)]
    [InlineData(SelectionMode.MultiExtended, true)]
    public void SelectionProvider_ReportsSelectionMode(SelectionMode mode, bool canSelectMultiple)
    {
        using ListBox listBox = new() { SelectionMode = mode };
        _ = listBox.Handle;
        using ComScope<IUnknown> pattern = GetPattern(listBox.AccessibilityObject, UIA_PATTERN_ID.UIA_SelectionPatternId);
        Assert.False(pattern.IsNull);
        using ComScope<ISelectionProvider> selection = pattern.Query<ISelectionProvider>();
        BOOL value = default;

        Assert.Equal(HRESULT.S_OK, selection.Value->get_CanSelectMultiple(&value));
        Assert.Equal(canSelectMultiple, (bool)value);
    }

    // Scenario: a multi-select list returns all selected providers and allows an empty selection.
    [WinFormsFact]
    public void SelectionProvider_ReturnsSelectedListViewItems()
    {
        using ListView listView = new() { MultiSelect = true };
        ListViewItem first = listView.Items.Add("First");
        ListViewItem second = listView.Items.Add("Second");
        listView.CreateControl();
        Assert.False(PInvoke.IsWindowVisible(listView));
        using ComScope<IUnknown> pattern = GetPattern(listView.AccessibilityObject, UIA_PATTERN_ID.UIA_SelectionPatternId);
        Assert.False(pattern.IsNull);
        using ComScope<ISelectionProvider> selection = pattern.Query<ISelectionProvider>();
        BOOL value = default;
        Assert.Equal(HRESULT.S_OK, selection.Value->get_CanSelectMultiple(&value));
        Assert.True((bool)value);
        Assert.Equal(HRESULT.S_OK, selection.Value->get_IsSelectionRequired(&value));
        Assert.False((bool)value);
        AssertSelection(selection, []);

        first.Selected = true;
        AssertSelection(selection, [first]);
        second.Selected = true;
        AssertSelection(selection, [first, second]);
        first.Selected = false;
        second.Selected = false;
        AssertSelection(selection, []);
    }

    // Scenario: the ExpandCollapse pattern follows the combo box's style.
    [WinFormsFact]
    public void ExpandCollapseProvider_FollowsComboBoxStyle()
    {
        using ComboBox comboBox = new() { DropDownStyle = ComboBoxStyle.Simple };
        AccessibleObject accessibleObject = comboBox.AccessibilityObject;
        using (ComScope<IUnknown> unavailable = GetPattern(accessibleObject, UIA_PATTERN_ID.UIA_ExpandCollapsePatternId))
        {
            Assert.True(unavailable.IsNull);
        }

        comboBox.DropDownStyle = ComboBoxStyle.DropDown;
        using ComScope<IUnknown> pattern = GetPattern(accessibleObject, UIA_PATTERN_ID.UIA_ExpandCollapsePatternId);
        Assert.False(pattern.IsNull);
        using ComScope<IExpandCollapseProvider> expandCollapse = pattern.Query<IExpandCollapseProvider>();
        ExpandCollapseState state = default;
        Assert.Equal(HRESULT.S_OK, expandCollapse.Value->get_ExpandCollapseState(&state));
        Assert.Equal(ExpandCollapseState.ExpandCollapseState_Collapsed, state);
        Assert.False(comboBox.IsHandleCreated);
    }

    // Scenario: the ExpandCollapse provider changes a tree node's state before and after handle creation.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExpandCollapseProvider_ExpandsAndCollapsesTreeNode(bool createHandle)
    {
        using TreeView tree = new();
        TreeNode node = new("Parent", [new TreeNode("Child")]);
        tree.Nodes.Add(node);
        if (createHandle)
        {
            _ = tree.Handle;
            Assert.False(PInvoke.IsWindowVisible(tree));
        }

        AccessibleObject? accessibleObject = node.AccessibilityObject;
        Assert.NotNull(accessibleObject);
        using ComScope<IUnknown> pattern = GetPattern(accessibleObject, UIA_PATTERN_ID.UIA_ExpandCollapsePatternId);
        Assert.False(pattern.IsNull);
        using ComScope<IExpandCollapseProvider> expandCollapse = pattern.Query<IExpandCollapseProvider>();

        expandCollapse.Value->Expand();
        Assert.True(node.IsExpanded);
        ExpandCollapseState state = default;
        Assert.Equal(HRESULT.S_OK, expandCollapse.Value->get_ExpandCollapseState(&state));
        Assert.Equal(ExpandCollapseState.ExpandCollapseState_Expanded, state);

        expandCollapse.Value->Collapse();
        Assert.False(node.IsExpanded);
        Assert.Equal(HRESULT.S_OK, expandCollapse.Value->get_ExpandCollapseState(&state));
        Assert.Equal(ExpandCollapseState.ExpandCollapseState_Collapsed, state);
        Assert.Equal(createHandle, tree.IsHandleCreated);
    }

    // Scenario: Grid and Table providers reflect rows and reject out-of-range cells.
    [WinFormsFact]
    public void GridAndTableProviders_FollowRows()
    {
        using DataGridView grid = new() { AllowUserToAddRows = false };
        grid.Columns.Add(new DataGridViewTextBoxColumn());
        AccessibleObject accessibleObject = grid.AccessibilityObject;
        using (ComScope<IUnknown> emptyTable = GetPattern(accessibleObject, UIA_PATTERN_ID.UIA_TablePatternId))
        {
            Assert.True(emptyTable.IsNull);
        }

        grid.Rows.Add("first");
        using ComScope<IUnknown> gridPattern = GetPattern(accessibleObject, UIA_PATTERN_ID.UIA_GridPatternId);
        using ComScope<IUnknown> tablePattern = GetPattern(accessibleObject, UIA_PATTERN_ID.UIA_TablePatternId);
        Assert.False(gridPattern.IsNull);
        Assert.False(tablePattern.IsNull);
        using ComScope<IGridProvider> gridProvider = gridPattern.Query<IGridProvider>();
        using ComScope<ITableProvider> tableProvider = tablePattern.Query<ITableProvider>();

        int count = 0;
        Assert.Equal(HRESULT.S_OK, gridProvider.Value->get_RowCount(&count));
        Assert.Equal(1, count);
        Assert.Equal(HRESULT.S_OK, gridProvider.Value->get_ColumnCount(&count));
        Assert.Equal(1, count);
        RowOrColumnMajor major = default;
        Assert.Equal(HRESULT.S_OK, tableProvider.Value->get_RowOrColumnMajor(&major));
        Assert.Equal(RowOrColumnMajor.RowOrColumnMajor_RowMajor, major);

        using ComScope<IRawElementProviderSimple> cell = new(gridProvider.Value->GetItem(0, 0));
        Assert.False(cell.IsNull);
        using var actualIdentity = cell.Query<IUnknown>();
        using var expectedIdentity = ComHelpers.GetComScope<IUnknown>(grid.Rows[0].Cells[0].AccessibilityObject);
        Assert.Equal((nint)expectedIdentity.Value, (nint)actualIdentity.Value);

        using ComScope<IRawElementProviderSimple> invalid = new(gridProvider.Value->GetItem(1, 0));
        Assert.True(invalid.IsNull);

        grid.Rows.Clear();
        using ComScope<IUnknown> clearedTable = GetPattern(accessibleObject, UIA_PATTERN_ID.UIA_TablePatternId);
        Assert.True(clearedTable.IsNull);
    }

    // Scenario: the Text provider returns a range containing the text box's document text.
    [WinFormsFact]
    public void TextProvider_ReturnsDocumentRange()
    {
        using TextBox textBox = new() { Text = "document text" };
        _ = textBox.Handle;
        using ComScope<IUnknown> pattern = GetPattern(textBox.AccessibilityObject, UIA_PATTERN_ID.UIA_TextPatternId);
        Assert.False(pattern.IsNull);
        using ComScope<ITextProvider> textProvider = pattern.Query<ITextProvider>();
        using ComScope<ITextRangeProvider> document = new(textProvider.Value->DocumentRange);
        Assert.False(document.IsNull);

        BSTR value = document.Value->GetText(-1);
        Assert.Equal("document text", value.ToStringAndFree());
    }

    // Scenario: the native provider reflects enabled changes and viewport clipping.
    [WinFormsFact]
    public void ProviderProperties_ReflectEnabledAndOffscreenState()
    {
        using Button button = new();
        AccessibleObject buttonObject = button.AccessibilityObject;
        Assert.True(GetBooleanProperty(buttonObject, UIA_PROPERTY_ID.UIA_IsEnabledPropertyId));
        button.Enabled = false;
        Assert.False(GetBooleanProperty(buttonObject, UIA_PROPERTY_ID.UIA_IsEnabledPropertyId));

        using DataGridView grid = new()
        {
            Size = new Size(200, 100),
            AllowUserToAddRows = false,
            ColumnHeadersVisible = false,
            RowHeadersVisible = false
        };
        grid.RowTemplate.Height = 40;
        grid.CreateControl();
        Assert.False(PInvoke.IsWindowVisible(grid));
        grid.Columns.Add(new DataGridViewTextBoxColumn());
        for (int i = 0; i < 6; i++)
        {
            grid.Rows.Add(i.ToString());
        }

        Assert.False(GetBooleanProperty(grid.Rows[0].Cells[0].AccessibilityObject, UIA_PROPERTY_ID.UIA_IsOffscreenPropertyId));
        Assert.True(GetBooleanProperty(grid.Rows[5].Cells[0].AccessibilityObject, UIA_PROPERTY_ID.UIA_IsOffscreenPropertyId));
    }

    internal static Control CreateControl(string controlType) => controlType switch
    {
        "Button" => new Button(),
        "CheckBox" => new CheckBox(),
        "RadioButton" => new RadioButton(),
        "TextBox" => new TextBox(),
        "ScrollBar" => new HScrollBar(),
        "ListBox" => new ListBox(),
        "ComboBox" => new ComboBox(),
        "ComboBoxSimple" => new ComboBox() { DropDownStyle = ComboBoxStyle.Simple },
        "DataGridView" => CreateGrid(),
        "Label" => new Label(),
        _ => throw new ArgumentOutOfRangeException(nameof(controlType))
    };

    private static DataGridView CreateGrid()
    {
        DataGridView grid = new() { AllowUserToAddRows = false };
        grid.Columns.Add(new DataGridViewTextBoxColumn());
        grid.Rows.Add("first");
        return grid;
    }

    private static ComScope<IUnknown> GetPattern(AccessibleObject accessibleObject, UIA_PATTERN_ID patternId)
    {
        using var provider = ComHelpers.GetComScope<IRawElementProviderSimple>(accessibleObject);
        ComScope<IUnknown> result = new(null);
        HRESULT hr = provider.Value->GetPatternProvider(patternId, result);
        if (hr != HRESULT.S_OK)
        {
            result.Dispose();
            Assert.Equal(HRESULT.S_OK, hr);
        }

        return result;
    }

    private static bool SupportsPatternInterface(in ComScope<IUnknown> pattern, UIA_PATTERN_ID patternId) => patternId switch
    {
        UIA_PATTERN_ID.UIA_InvokePatternId => pattern.SupportsInterface<IInvokeProvider>(),
        UIA_PATTERN_ID.UIA_TogglePatternId => pattern.SupportsInterface<IToggleProvider>(),
        UIA_PATTERN_ID.UIA_SelectionItemPatternId => pattern.SupportsInterface<ISelectionItemProvider>(),
        UIA_PATTERN_ID.UIA_ValuePatternId => pattern.SupportsInterface<IValueProvider>(),
        UIA_PATTERN_ID.UIA_TextPatternId => pattern.SupportsInterface<ITextProvider>(),
        UIA_PATTERN_ID.UIA_RangeValuePatternId => pattern.SupportsInterface<IRangeValueProvider>(),
        UIA_PATTERN_ID.UIA_SelectionPatternId => pattern.SupportsInterface<ISelectionProvider>(),
        UIA_PATTERN_ID.UIA_ExpandCollapsePatternId => pattern.SupportsInterface<IExpandCollapseProvider>(),
        UIA_PATTERN_ID.UIA_GridPatternId => pattern.SupportsInterface<IGridProvider>(),
        UIA_PATTERN_ID.UIA_TablePatternId => pattern.SupportsInterface<ITableProvider>(),
        _ => throw new ArgumentOutOfRangeException(nameof(patternId))
    };

    private static bool GetBooleanProperty(AccessibleObject accessibleObject, UIA_PROPERTY_ID propertyId)
    {
        using var provider = ComHelpers.GetComScope<IRawElementProviderSimple>(accessibleObject);
        VARIANT value = default;
        try
        {
            provider.Value->GetPropertyValue(propertyId, &value).ThrowOnFailure();
            return (bool)value;
        }
        finally
        {
            value.Dispose();
        }
    }

    private static void AssertSelection(ISelectionProvider* provider, ListViewItem[] expectedItems)
    {
        using ComSafeArrayScope<IRawElementProviderSimple> selected = new(provider->GetSelection());
        if (selected.IsNull)
        {
            Assert.Empty(expectedItems);
            return;
        }

        Assert.Equal(expectedItems.Length, selected.Length);
        for (int i = 0; i < expectedItems.Length; i++)
        {
            using ComScope<IRawElementProviderSimple> item = new(selected[i]);
            Assert.Same(expectedItems[i].AccessibilityObject, ComHelpers.GetObjectForIUnknown(item));
        }
    }
}
