// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

#if NET11_0_OR_GREATER
public class SuspendPaintingUpdateRoutingTests
{
    private static readonly Type[] s_updatableControlTypes =
    [
        typeof(RedrawTrackingListBox),
        typeof(RedrawTrackingComboBox),
        typeof(RedrawTrackingListView),
        typeof(RedrawTrackingTreeView)
    ];

    [WinFormsTheory]
    [InlineData(typeof(RedrawTrackingListBox))]
    [InlineData(typeof(RedrawTrackingComboBox))]
    [InlineData(typeof(RedrawTrackingListView))]
    [InlineData(typeof(RedrawTrackingTreeView))]
    [InlineData(typeof(RedrawTrackingRichTextBox))]
    public void SuspendPainting_HandleCreatedInsideScope_StartsSuspendedAndResumesOnce(Type controlType)
    {
        // A handle created while a painting scope is active starts with redraw disabled, and ending the
        // scope re-enables redraw and invalidates the control exactly once.
        using Control control = CreateControl(controlType);
        IRedrawTrackingControl tracker = (IRedrawTrackingControl)control;

        IDisposable scope = control.SuspendPainting();

        Assert.False(control.IsHandleCreated);
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        Assert.Equal([false], tracker.RedrawStates);
        Assert.True(control.IsUpdating());

        int invalidatedCallCount = 0;
        control.Invalidated += (sender, e) => invalidatedCallCount++;

        scope.Dispose();

        Assert.Equal([false, true], tracker.RedrawStates);
        Assert.Equal(1, invalidatedCallCount);
        Assert.False(control.IsUpdating());
    }

    [WinFormsTheory]
    [InlineData(typeof(RedrawTrackingListBox))]
    [InlineData(typeof(RedrawTrackingComboBox))]
    [InlineData(typeof(RedrawTrackingListView))]
    [InlineData(typeof(RedrawTrackingTreeView))]
    [InlineData(typeof(RedrawTrackingRichTextBox))]
    public void SuspendPainting_HandleRecreatedInsideScope_NewHandleStartsSuspended(Type controlType)
    {
        // Recreating the handle inside an active scope must not redraw early: the replacement handle is
        // suspended immediately and is resumed only when the scope ends.
        using Control control = CreateControl(controlType);
        IRedrawTrackingControl tracker = (IRedrawTrackingControl)control;
        Assert.NotEqual(IntPtr.Zero, control.Handle);

        IDisposable scope = control.SuspendPainting();
        tracker.RedrawStates.Clear();
        tracker.RecreateHandleForTest();

        Assert.True(control.IsHandleCreated);
        Assert.True(control.IsUpdating());
        Assert.Equal([false], tracker.RedrawStates);

        int invalidatedCallCount = 0;
        control.Invalidated += (sender, e) => invalidatedCallCount++;

        scope.Dispose();

        Assert.Equal([false, true], tracker.RedrawStates);
        Assert.Equal(1, invalidatedCallCount);
        Assert.False(control.IsUpdating());
    }

    [WinFormsTheory]
    [InlineData(typeof(RedrawTrackingListBox))]
    [InlineData(typeof(RedrawTrackingComboBox))]
    [InlineData(typeof(RedrawTrackingListView))]
    [InlineData(typeof(RedrawTrackingTreeView))]
    [InlineData(typeof(RedrawTrackingRichTextBox))]
    public void SuspendPainting_HandleDestroyedInsideScope_LaterHandleIsNotSuspended(Type controlType)
    {
        // When the handle is destroyed inside the scope, ending the scope neither creates a handle nor
        // leaves the suspension behind, so a handle created afterwards paints normally.
        using Control control = CreateControl(controlType);
        IRedrawTrackingControl tracker = (IRedrawTrackingControl)control;
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        tracker.RedrawStates.Clear();

        IDisposable scope = control.SuspendPainting();
        Assert.Equal([false], tracker.RedrawStates);

        tracker.RedrawStates.Clear();
        tracker.DestroyHandleForTest();

        Assert.DoesNotContain(true, tracker.RedrawStates);
        Assert.True(control.IsUpdating());

        tracker.RedrawStates.Clear();
        scope.Dispose();

        Assert.False(control.IsHandleCreated);
        Assert.False(control.IsUpdating());
        Assert.Equal(0, control.SuspendPaintingCount);
        Assert.Empty(tracker.RedrawStates);

        Assert.NotEqual(IntPtr.Zero, control.Handle);

        // Some controls bracket their own handle initialization with an update, but the new handle must
        // finish with redraw enabled.
        Assert.True(tracker.RedrawStates is [] or [.., true]);
        Assert.False(control.IsUpdating());
    }

    [WinFormsTheory]
    [InlineData(typeof(RedrawTrackingListBox))]
    [InlineData(typeof(RedrawTrackingComboBox))]
    [InlineData(typeof(RedrawTrackingListView))]
    [InlineData(typeof(RedrawTrackingTreeView))]
    [InlineData(typeof(RedrawTrackingRichTextBox))]
    public void SuspendPainting_ControlDisposedInsideScope_ScopeEndsWithoutRecreatingHandle(Type controlType)
    {
        // Disposing the control inside the scope is safe: ending the scope afterwards releases the
        // suspension without recreating a handle or sending redraw messages.
        using Control control = CreateControl(controlType);
        IRedrawTrackingControl tracker = (IRedrawTrackingControl)control;
        Assert.NotEqual(IntPtr.Zero, control.Handle);

        IDisposable scope = control.SuspendPainting();
        tracker.RedrawStates.Clear();
        control.Dispose();

        Assert.DoesNotContain(true, tracker.RedrawStates);

        tracker.RedrawStates.Clear();
        scope.Dispose();

        Assert.True(control.IsDisposed);
        Assert.False(control.IsHandleCreated);
        Assert.False(control.IsUpdating());
        Assert.Equal(0, control.SuspendPaintingCount);
        Assert.Empty(tracker.RedrawStates);
    }

    public static TheoryData<Type, bool, bool> InterleavedWithBeginUpdate_TestData()
    {
        TheoryData<Type, bool, bool> data = [];
        foreach (Type controlType in s_updatableControlTypes)
        {
            foreach (bool beginScopeFirst in new[] { true, false })
            {
                foreach (bool endScopeFirst in new[] { true, false })
                {
                    data.Add(controlType, beginScopeFirst, endScopeFirst);
                }
            }
        }

        return data;
    }

    [WinFormsTheory]
    [MemberData(nameof(InterleavedWithBeginUpdate_TestData))]
    public void SuspendPainting_InterleavedWithBeginUpdate_SharesOneRedrawSuspension(
        Type controlType,
        bool beginScopeFirst,
        bool endScopeFirst)
    {
        // A painting scope and the control's own BeginUpdate/EndUpdate share one suspension: in any
        // acquisition and release order, whichever ends first leaves redraw disabled, and redraw is
        // re-enabled exactly once when both have ended.
        using Control control = CreateControl(controlType);
        IUpdatableRedrawTrackingControl tracker = (IUpdatableRedrawTrackingControl)control;
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        tracker.RedrawStates.Clear();

        IDisposable scope;
        if (beginScopeFirst)
        {
            scope = control.SuspendPainting();
            tracker.BeginUpdate();
        }
        else
        {
            tracker.BeginUpdate();
            scope = control.SuspendPainting();
        }

        Assert.Equal([false], tracker.RedrawStates);

        if (endScopeFirst)
        {
            scope.Dispose();
        }
        else
        {
            tracker.EndUpdate();
        }

        Assert.True(control.IsUpdating());
        Assert.Equal([false], tracker.RedrawStates);

        if (endScopeFirst)
        {
            tracker.EndUpdate();
        }
        else
        {
            scope.Dispose();
        }

        Assert.False(control.IsUpdating());
        Assert.Equal([false, true], tracker.RedrawStates);
    }

    [WinFormsTheory]
    [InlineData(typeof(RedrawTrackingListBox))]
    [InlineData(typeof(RedrawTrackingComboBox))]
    [InlineData(typeof(RedrawTrackingListView))]
    [InlineData(typeof(RedrawTrackingTreeView))]
    public void SuspendPainting_AddRangeInsideScope_DoesNotResumeRedrawEarly(Type controlType)
    {
        // Bulk item additions use the control's own update brackets internally; inside a painting scope
        // their closing EndUpdate must not re-enable redraw before the scope ends. The tree view only
        // brackets batches larger than its bulk-operation threshold, so the batch exceeds that threshold.
        using Control control = CreateControl(controlType);
        IUpdatableRedrawTrackingControl tracker = (IUpdatableRedrawTrackingControl)control;
        Assert.NotEqual(IntPtr.Zero, control.Handle);
        tracker.RedrawStates.Clear();
        string[] items = [.. Enumerable.Range(0, TreeNode.MAX_TREENODES_OPS + 1).Select(i => $"Item {i}")];

        IDisposable scope = control.SuspendPainting();
        tracker.AddItems(items);

        Assert.True(control.IsUpdating());
        Assert.Equal([false], tracker.RedrawStates);

        scope.Dispose();

        Assert.False(control.IsUpdating());
        Assert.Equal([false, true], tracker.RedrawStates);
        Assert.Equal(items.Length, tracker.ItemCount);
    }

    [WinFormsFact]
    public void ComboBox_SuspendPainting_ReportsUpdateInProgressUntilScopeEnds()
    {
        // The combo box scope routes through BeginUpdate, so the combo box reports an update in
        // progress for the lifetime of the scope, including nested scopes.
        using ComboBox comboBox = new();

        Assert.True(comboBox.UpdateNeeded());

        IDisposable outerScope = comboBox.SuspendPainting();
        IDisposable innerScope = comboBox.SuspendPainting();

        Assert.False(comboBox.UpdateNeeded());

        innerScope.Dispose();

        Assert.False(comboBox.UpdateNeeded());

        outerScope.Dispose();

        Assert.True(comboBox.UpdateNeeded());
        Assert.False(comboBox.IsHandleCreated);
    }

    private static Control CreateControl(Type controlType) => (Control)Activator.CreateInstance(controlType)!;

    private static void RecordRedrawState(List<bool> redrawStates, ref Message m)
    {
        if (m.MsgInternal == PInvokeCore.WM_SETREDRAW)
        {
            redrawStates.Add((nint)m.WParamInternal != 0);
        }
    }

    /// <summary>
    ///  Records redraw-state messages and exposes handle lifetime operations for a test control.
    /// </summary>
    private interface IRedrawTrackingControl
    {
        List<bool> RedrawStates { get; }

        void RecreateHandleForTest();

        void DestroyHandleForTest();
    }

    /// <summary>
    ///  A redraw-tracking control that also has a public BeginUpdate/EndUpdate pair and an item collection.
    /// </summary>
    private interface IUpdatableRedrawTrackingControl : IRedrawTrackingControl
    {
        int ItemCount { get; }

        void BeginUpdate();

        void EndUpdate();

        void AddItems(string[] items);
    }

    private sealed class RedrawTrackingListBox : ListBox, IUpdatableRedrawTrackingControl
    {
        public List<bool> RedrawStates { get; } = [];

        public int ItemCount => Items.Count;

        public void AddItems(string[] items) => Items.AddRange(items);

        public void RecreateHandleForTest() => RecreateHandle();

        public void DestroyHandleForTest() => DestroyHandle();

        protected override void WndProc(ref Message m)
        {
            RecordRedrawState(RedrawStates, ref m);
            base.WndProc(ref m);
        }
    }

    private sealed class RedrawTrackingComboBox : ComboBox, IUpdatableRedrawTrackingControl
    {
        public List<bool> RedrawStates { get; } = [];

        public int ItemCount => Items.Count;

        public void AddItems(string[] items) => Items.AddRange(items);

        public void RecreateHandleForTest() => RecreateHandle();

        public void DestroyHandleForTest() => DestroyHandle();

        protected override void WndProc(ref Message m)
        {
            RecordRedrawState(RedrawStates, ref m);
            base.WndProc(ref m);
        }
    }

    private sealed class RedrawTrackingListView : ListView, IUpdatableRedrawTrackingControl
    {
        public List<bool> RedrawStates { get; } = [];

        public int ItemCount => Items.Count;

        public void AddItems(string[] items) => Items.AddRange(Array.ConvertAll(items, item => new ListViewItem(item)));

        public void RecreateHandleForTest() => RecreateHandle();

        public void DestroyHandleForTest() => DestroyHandle();

        protected override void WndProc(ref Message m)
        {
            RecordRedrawState(RedrawStates, ref m);
            base.WndProc(ref m);
        }
    }

    private sealed class RedrawTrackingTreeView : TreeView, IUpdatableRedrawTrackingControl
    {
        public List<bool> RedrawStates { get; } = [];

        public int ItemCount => Nodes.Count;

        public void AddItems(string[] items) => Nodes.AddRange(Array.ConvertAll(items, item => new TreeNode(item)));

        public void RecreateHandleForTest() => RecreateHandle();

        public void DestroyHandleForTest() => DestroyHandle();

        protected override void WndProc(ref Message m)
        {
            RecordRedrawState(RedrawStates, ref m);
            base.WndProc(ref m);
        }
    }

    private sealed class RedrawTrackingRichTextBox : RichTextBox, IRedrawTrackingControl
    {
        public List<bool> RedrawStates { get; } = [];

        public void RecreateHandleForTest() => RecreateHandle();

        public void DestroyHandleForTest() => DestroyHandle();

        protected override void WndProc(ref Message m)
        {
            RecordRedrawState(RedrawStates, ref m);
            base.WndProc(ref m);
        }
    }
}
#endif
