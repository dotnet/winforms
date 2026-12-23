// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel;
using System.Drawing.Design;
using System.Windows.Forms.TestUtilities;
using Moq;

namespace System.Windows.Forms.Design.Tests;

public class BorderSidesEditorTests
{
    private const ToolStripStatusLabelBorderSides AllEdges =
        ToolStripStatusLabelBorderSides.Top | ToolStripStatusLabelBorderSides.Bottom
        | ToolStripStatusLabelBorderSides.Left | ToolStripStatusLabelBorderSides.Right;

    private static readonly (string Name, ToolStripStatusLabelBorderSides Side)[] s_edges =
    [
        ("topCheckBox", ToolStripStatusLabelBorderSides.Top),
        ("bottomCheckBox", ToolStripStatusLabelBorderSides.Bottom),
        ("leftCheckBox", ToolStripStatusLabelBorderSides.Left),
        ("rightCheckBox", ToolStripStatusLabelBorderSides.Right)
    ];

    [Fact]
    public void BorderSidesEditor_Ctor_Default()
    {
        BorderSidesEditor editor = new();
        Assert.False(editor.IsDropDownResizable);
    }

    public static IEnumerable<TheoryDataRow<object>> EditValue_TestData()
    {
        yield return new(null);
        yield return new("value");
        yield return new(ToolStripStatusLabelBorderSides.Top);
        yield return new(new object());
    }

    // Scenario: Closing the drop-down without touching it returns the original value, and a second edit reuses the
    // same drop-down control instead of creating a new one.
    [WinFormsTheory]
    [MemberData(nameof(EditValue_TestData))]
    public void BorderSidesEditor_EditValue_ValidProvider_ReturnsValue(object value)
    {
        BorderSidesEditor editor = new();
        List<Control> shown = [];
        Mock<IWindowsFormsEditorService> mockEditorService = new(MockBehavior.Strict);
        Mock<IServiceProvider> mockServiceProvider = new(MockBehavior.Strict);
        mockServiceProvider
            .Setup(p => p.GetService(typeof(IWindowsFormsEditorService)))
            .Returns(mockEditorService.Object)
            .Verifiable();
        mockEditorService
            .Setup(e => e.DropDownControl(It.IsAny<Control>()))
            .Callback<Control>(shown.Add)
            .Verifiable();

        try
        {
            Assert.Equal(value, editor.EditValue(null, mockServiceProvider.Object, value));
            mockServiceProvider.Verify(p => p.GetService(typeof(IWindowsFormsEditorService)), Times.Once());
            mockEditorService.Verify(e => e.DropDownControl(It.IsAny<Control>()), Times.Once());

            // Edit again.
            Assert.Equal(value, editor.EditValue(null, mockServiceProvider.Object, value));
            mockServiceProvider.Verify(p => p.GetService(typeof(IWindowsFormsEditorService)), Times.Exactly(2));
            mockEditorService.Verify(e => e.DropDownControl(It.IsAny<Control>()), Times.Exactly(2));

            Assert.Equal(2, shown.Count);
            Assert.Same(shown[0], shown[1]);
        }
        finally
        {
            foreach (Control control in shown.Distinct())
            {
                control.Dispose();
            }
        }
    }

    public static TheoryData<ToolStripStatusLabelBorderSides> AllSideCombinations_TestData()
    {
        TheoryData<ToolStripStatusLabelBorderSides> data = [];
        for (int sides = 0; sides <= (int)AllEdges; sides++)
        {
            data.Add((ToolStripStatusLabelBorderSides)sides);
        }

        return data;
    }

    public static TheoryData<ToolStripStatusLabelBorderSides> SingleEdge_TestData() =>
    [
        ToolStripStatusLabelBorderSides.Top,
        ToolStripStatusLabelBorderSides.Bottom,
        ToolStripStatusLabelBorderSides.Left,
        ToolStripStatusLabelBorderSides.Right
    ];

    // Scenario: Opening the drop-down shows exactly the edges of the current value; None is checked only for an empty
    // value and All only when all four edges are set, for every one of the 16 possible values.
    [WinFormsTheory]
    [MemberData(nameof(AllSideCombinations_TestData))]
    public void BorderSidesEditor_EditValue_Open_ShowsCurrentSides(ToolStripStatusLabelBorderSides value)
    {
        using EditSession session = new();
        CheckBoxState? state = null;

        object result = session.Edit(value, ui => state = GetState(ui));

        Assert.Equal(new CheckBoxState(value == ToolStripStatusLabelBorderSides.None, value == AllEdges, value), state);
        Assert.Equal(value, result);
    }

    // Scenario: Starting from None and clicking a set of edges produces exactly that combination of independent edges,
    // clears None as soon as any edge is chosen, and checks All only once all four edges are chosen.
    [WinFormsTheory]
    [MemberData(nameof(AllSideCombinations_TestData))]
    public void BorderSidesEditor_EditValue_ClickEdgesFromNone_ComposesSides(ToolStripStatusLabelBorderSides expected)
    {
        using EditSession session = new();
        CheckBoxState? state = null;

        object result = session.Edit(ToolStripStatusLabelBorderSides.None, ui =>
        {
            foreach ((string name, ToolStripStatusLabelBorderSides side) in s_edges)
            {
                if (expected.HasFlag(side))
                {
                    Click(GetCheckBox(ui, name));
                }
            }

            state = GetState(ui);
        });

        Assert.Equal(expected, Assert.IsType<ToolStripStatusLabelBorderSides>(result));
        Assert.Equal(new CheckBoxState(expected == ToolStripStatusLabelBorderSides.None, expected == AllEdges, expected), state);
    }

    // Scenario: Unchecking one edge while All is selected clears All and keeps the other three edges unchanged.
    [WinFormsTheory]
    [MemberData(nameof(SingleEdge_TestData))]
    public void BorderSidesEditor_EditValue_UncheckEdgeFromAll_ClearsAllAndKeepsOtherEdges(ToolStripStatusLabelBorderSides edge)
    {
        using EditSession session = new();
        CheckBoxState? state = null;
        ToolStripStatusLabelBorderSides expected = AllEdges & ~edge;

        object result = session.Edit(ToolStripStatusLabelBorderSides.All, ui =>
        {
            Click(GetCheckBox(ui, GetEdgeName(edge)));
            state = GetState(ui);
        });

        Assert.Equal(expected, result);
        Assert.Equal(new CheckBoxState(None: false, All: false, expected), state);
    }

    // Scenario: Toggling an edge on and then off again within one edit restores the starting value, so each edge is
    // independent of the others.
    [WinFormsTheory]
    [MemberData(nameof(SingleEdge_TestData))]
    public void BorderSidesEditor_EditValue_ToggleEdgeTwice_RestoresOtherEdges(ToolStripStatusLabelBorderSides edge)
    {
        using EditSession session = new();
        ToolStripStatusLabelBorderSides initial = edge == ToolStripStatusLabelBorderSides.Top
            ? ToolStripStatusLabelBorderSides.Bottom
            : ToolStripStatusLabelBorderSides.Top;
        ToolStripStatusLabelBorderSides afterFirstClick = default;

        object result = session.Edit(initial, ui =>
        {
            CheckBox checkBox = GetCheckBox(ui, GetEdgeName(edge));
            Click(checkBox);
            afterFirstClick = GetState(ui).Edges;
            Click(checkBox);
        });

        Assert.Equal(initial | edge, afterFirstClick);
        Assert.Equal(initial, result);
    }

    // Scenario: Unchecking the only remaining edge falls back to None and checks the None box.
    [WinFormsTheory]
    [MemberData(nameof(SingleEdge_TestData))]
    public void BorderSidesEditor_EditValue_UncheckLastEdge_SelectsNone(ToolStripStatusLabelBorderSides edge)
    {
        using EditSession session = new();
        CheckBoxState? state = null;

        object result = session.Edit(edge, ui =>
        {
            Click(GetCheckBox(ui, GetEdgeName(edge)));
            state = GetState(ui);
        });

        Assert.Equal(ToolStripStatusLabelBorderSides.None, result);
        Assert.Equal(new CheckBoxState(None: true, All: false, ToolStripStatusLabelBorderSides.None), state);
    }

    // Scenario: Clicking All checks every edge and clears None, whether the selection was empty or partial, and the
    // value becomes All.
    [WinFormsTheory]
    [InlineData(ToolStripStatusLabelBorderSides.None)]
    [InlineData(ToolStripStatusLabelBorderSides.Top | ToolStripStatusLabelBorderSides.Left)]
    public void BorderSidesEditor_EditValue_ClickAll_SelectsEveryEdge(ToolStripStatusLabelBorderSides initial)
    {
        using EditSession session = new();
        CheckBoxState? state = null;

        object result = session.Edit(initial, ui =>
        {
            Click(GetCheckBox(ui, "allCheckBox"));
            state = GetState(ui);
        });

        Assert.Equal(ToolStripStatusLabelBorderSides.All, result);
        Assert.Equal(new CheckBoxState(None: false, All: true, AllEdges), state);
    }

    // Scenario: Clicking None clears every edge and All, whether all edges or only some were selected, and the value
    // becomes None.
    [WinFormsTheory]
    [InlineData(ToolStripStatusLabelBorderSides.All)]
    [InlineData(ToolStripStatusLabelBorderSides.Bottom | ToolStripStatusLabelBorderSides.Right)]
    public void BorderSidesEditor_EditValue_ClickNone_ClearsEveryEdge(ToolStripStatusLabelBorderSides initial)
    {
        using EditSession session = new();
        CheckBoxState? state = null;

        object result = session.Edit(initial, ui =>
        {
            Click(GetCheckBox(ui, "noneCheckBox"));
            state = GetState(ui);
        });

        Assert.Equal(ToolStripStatusLabelBorderSides.None, result);
        Assert.Equal(new CheckBoxState(None: true, All: false, ToolStripStatusLabelBorderSides.None), state);
    }

    // Scenario: Clicking an already checked None or All box cannot leave the editor with neither selected; the box stays
    // checked and the value is unchanged.
    [WinFormsTheory]
    [InlineData("noneCheckBox", ToolStripStatusLabelBorderSides.None)]
    [InlineData("allCheckBox", ToolStripStatusLabelBorderSides.All)]
    public void BorderSidesEditor_EditValue_ClickCheckedNoneOrAll_StaysChecked(string name, ToolStripStatusLabelBorderSides value)
    {
        using EditSession session = new();
        CheckBoxState? state = null;

        object result = session.Edit(value, ui =>
        {
            Click(GetCheckBox(ui, name));
            state = GetState(ui);
        });

        Assert.Equal(value, result);
        Assert.Equal(
            new CheckBoxState(value == ToolStripStatusLabelBorderSides.None, value == ToolStripStatusLabelBorderSides.All, value),
            state);
    }

    // Scenario: After an edit that changed the selection, the next edit opens with only the new value's edges checked,
    // and closing it untouched returns that new value rather than the previous edit's result.
    [WinFormsTheory]
    [InlineData(ToolStripStatusLabelBorderSides.Bottom)]
    [InlineData(ToolStripStatusLabelBorderSides.None)]
    [InlineData(ToolStripStatusLabelBorderSides.Top | ToolStripStatusLabelBorderSides.Right)]
    public void BorderSidesEditor_EditValue_SecondEdit_DoesNotKeepPreviousSelection(ToolStripStatusLabelBorderSides secondValue)
    {
        using EditSession session = new();

        object first = session.Edit(ToolStripStatusLabelBorderSides.Top, ui =>
        {
            Click(GetCheckBox(ui, "leftCheckBox"));
            Click(GetCheckBox(ui, "allCheckBox"));
        });
        Assert.Equal(ToolStripStatusLabelBorderSides.All, first);

        CheckBoxState? state = null;
        object second = session.Edit(secondValue, ui => state = GetState(ui));

        Assert.Single(session.DropDowns);
        Assert.Equal(secondValue, second);
        Assert.Equal(new CheckBoxState(secondValue == ToolStripStatusLabelBorderSides.None, All: false, secondValue), state);
    }

    // Scenario: A previous edit that ended on All or None does not affect how None and All react in the next edit:
    // clearing the last edge selects None, and choosing an edge clears None.
    [WinFormsFact]
    public void BorderSidesEditor_EditValue_AfterAllOrNoneEdit_NextEditTogglesNormally()
    {
        using EditSession session = new();

        Assert.Equal(
            ToolStripStatusLabelBorderSides.All,
            session.Edit(ToolStripStatusLabelBorderSides.Top, ui => Click(GetCheckBox(ui, "allCheckBox"))));

        CheckBoxState? afterAll = null;
        object second = session.Edit(ToolStripStatusLabelBorderSides.Top, ui =>
        {
            Click(GetCheckBox(ui, "topCheckBox"));
            afterAll = GetState(ui);
        });
        Assert.Equal(ToolStripStatusLabelBorderSides.None, second);
        Assert.Equal(new CheckBoxState(None: true, All: false, ToolStripStatusLabelBorderSides.None), afterAll);

        CheckBoxState? openedAfterNone = null;
        CheckBoxState? afterNone = null;
        object third = session.Edit(ToolStripStatusLabelBorderSides.None, ui =>
        {
            openedAfterNone = GetState(ui);
            Click(GetCheckBox(ui, "rightCheckBox"));
            afterNone = GetState(ui);
        });
        Assert.Equal(new CheckBoxState(None: true, All: false, ToolStripStatusLabelBorderSides.None), openedAfterNone);
        Assert.Equal(ToolStripStatusLabelBorderSides.Right, third);
        Assert.Equal(new CheckBoxState(None: false, All: false, ToolStripStatusLabelBorderSides.Right), afterNone);
    }

    // Scenario: When the edited value is not a border-sides value, checkbox changes made in the drop-down are not
    // applied, even after a previous edit of a real border-sides value, and the original object is returned.
    [WinFormsFact]
    public void BorderSidesEditor_EditValue_NonBorderSidesValueAfterPreviousEdit_ReturnsOriginalValue()
    {
        using EditSession session = new();
        Assert.Equal(
            ToolStripStatusLabelBorderSides.Top | ToolStripStatusLabelBorderSides.Bottom,
            session.Edit(ToolStripStatusLabelBorderSides.Top, ui => Click(GetCheckBox(ui, "bottomCheckBox"))));

        object value = new();
        object result = session.Edit(value, ui => Click(GetCheckBox(ui, "leftCheckBox")));

        Assert.Same(value, result);
    }

    private static string GetEdgeName(ToolStripStatusLabelBorderSides edge) => s_edges.Single(e => e.Side == edge).Name;

    private static CheckBox GetCheckBox(Control ui, string name) =>
        Assert.IsType<CheckBox>(Assert.Single(ui.Controls.Find(name, searchAllChildren: true)));

    private static void Click(CheckBox checkBox) => checkBox.TestAccessor.Dynamic.OnClick(EventArgs.Empty);

    private static CheckBoxState GetState(Control ui)
    {
        ToolStripStatusLabelBorderSides edges = ToolStripStatusLabelBorderSides.None;
        foreach ((string name, ToolStripStatusLabelBorderSides side) in s_edges)
        {
            if (GetCheckBox(ui, name).Checked)
            {
                edges |= side;
            }
        }

        return new CheckBoxState(GetCheckBox(ui, "noneCheckBox").Checked, GetCheckBox(ui, "allCheckBox").Checked, edges);
    }

    private readonly record struct CheckBoxState(bool None, bool All, ToolStripStatusLabelBorderSides Edges);

    /// <summary>
    ///  Runs edits through one editor and a mocked editor service, and owns every drop-down control it is handed so
    ///  the controls are disposed even when an assertion fails.
    /// </summary>
    private sealed class EditSession : IDisposable
    {
        private readonly BorderSidesEditor _editor = new();
        private readonly HashSet<Control> _dropDowns = [];

        public IReadOnlyCollection<Control> DropDowns => _dropDowns;

        public object Edit(object value, Action<Control> onDropDown)
        {
            Mock<IWindowsFormsEditorService> mockEditorService = new(MockBehavior.Strict);
            mockEditorService
                .Setup(e => e.DropDownControl(It.IsAny<Control>()))
                .Callback<Control>(control =>
                {
                    _dropDowns.Add(control);
                    onDropDown(control);
                    Assert.False(control.IsHandleCreated);
                });
            Mock<IServiceProvider> mockServiceProvider = new(MockBehavior.Strict);
            mockServiceProvider
                .Setup(p => p.GetService(typeof(IWindowsFormsEditorService)))
                .Returns(mockEditorService.Object);

            object result = _editor.EditValue(null, mockServiceProvider.Object, value);
            mockEditorService.Verify(e => e.DropDownControl(It.IsAny<Control>()), Times.Once());
            return result;
        }

        public void Dispose()
        {
            foreach (Control control in _dropDowns)
            {
                control.Dispose();
            }
        }
    }

    [Theory]
    [CommonMemberData(typeof(CommonTestHelperEx), nameof(CommonTestHelperEx.GetEditValueInvalidProviderTestData))]
    public void BorderSidesEditor_EditValue_InvalidProvider_ReturnsValue(IServiceProvider provider, object value)
    {
        BorderSidesEditor editor = new();
        Assert.Same(value, editor.EditValue(null, provider, value));
    }

    [Theory]
    [CommonMemberData(typeof(CommonTestHelperEx), nameof(CommonTestHelperEx.GetITypeDescriptorContextTestData))]
    public void BorderSidesEditor_GetEditStyle_Invoke_ReturnsModal(ITypeDescriptorContext context)
    {
        BorderSidesEditor editor = new();
        Assert.Equal(UITypeEditorEditStyle.DropDown, editor.GetEditStyle(context));
    }

    [Theory]
    [CommonMemberData(typeof(CommonTestHelperEx), nameof(CommonTestHelperEx.GetITypeDescriptorContextTestData))]
    public void BorderSidesEditor_GetPaintValueSupported_Invoke_ReturnsFalse(ITypeDescriptorContext context)
    {
        BorderSidesEditor editor = new();
        Assert.False(editor.GetPaintValueSupported(context));
    }
}
