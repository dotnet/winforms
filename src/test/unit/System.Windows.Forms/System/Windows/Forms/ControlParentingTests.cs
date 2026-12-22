// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests for moving controls between parents: the observable state of both trees and the events raised when a
///  control is attached, moved or detached, and the rejection of cyclic or cross-thread parenting.
/// </summary>
public class ControlParentingTests
{
    private static readonly TimeSpan s_foreignThreadTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    ///  The public ways of making one control the child of another.
    /// </summary>
    public enum ParentingRoute
    {
        ControlsAdd,
        ParentProperty,
        AddRange
    }

    /// <summary>
    ///  The control, relative to the target, that a test tries to make a child of the target.
    /// </summary>
    public enum CycleCandidate
    {
        Self,
        Parent,
        Grandparent
    }

    /// <summary>
    ///  The control that closes a cycle through a form's owner chain.
    /// </summary>
    public enum OwnerCycleCandidate
    {
        OwnerForm,
        OwnerFormContainer
    }

    public static TheoryData<CycleCandidate, ParentingRoute> Parent_Cycle_TestData()
    {
        TheoryData<CycleCandidate, ParentingRoute> data = [];
        foreach (CycleCandidate candidate in Enum.GetValues<CycleCandidate>())
        {
            foreach (ParentingRoute route in Enum.GetValues<ParentingRoute>())
            {
                data.Add(candidate, route);
            }
        }

        return data;
    }

    // Scenario: moving a child from one parent to another detaches it first (ParentChanged with no parent, then the
    // old parent's ControlRemoved) and then attaches it (ParentChanged with the new parent, then the new parent's
    // ControlAdded). Each handler sees both collections in the matching intermediate state, and the siblings in
    // both parents keep their order. The result is the same whichever public route is used.
    [WinFormsTheory]
    [InlineData(ParentingRoute.ControlsAdd)]
    [InlineData(ParentingRoute.ParentProperty)]
    [InlineData(ParentingRoute.AddRange)]
    public void Control_Reparent_ToAnotherParent_MovesChildAndRaisesEventsInOrder(ParentingRoute route)
    {
        using Control oldParent = new() { Name = "oldParent" };
        using Control newParent = new() { Name = "newParent" };
        using Control before = new() { Name = "before" };
        using Control child = new() { Name = "child" };
        using Control after = new() { Name = "after" };
        using Control existing = new() { Name = "existing" };
        oldParent.Controls.AddRange(before, child, after);
        newParent.Controls.Add(existing);

        List<string> events = TrackParentingEvents(oldParent, newParent, before, child, after, existing);

        // Every handler sees the collections already updated for the step it reports.
        void OnChildParentChanged(object? sender, EventArgs e)
        {
            Assert.Equal(new Control[] { before, after }, oldParent.Controls.Cast<Control>());
            if (child.Parent is null)
            {
                Assert.Equal(new Control[] { existing }, newParent.Controls.Cast<Control>());
            }
            else
            {
                Assert.Same(newParent, child.Parent);
                Assert.Equal(new Control[] { existing, child }, newParent.Controls.Cast<Control>());
            }
        }

        void OnOldParentControlRemoved(object? sender, ControlEventArgs e)
        {
            Assert.Same(child, e.Control);
            Assert.Null(child.Parent);
            Assert.Equal(new Control[] { before, after }, oldParent.Controls.Cast<Control>());
            Assert.Equal(new Control[] { existing }, newParent.Controls.Cast<Control>());
        }

        void OnNewParentControlAdded(object? sender, ControlEventArgs e)
        {
            Assert.Same(child, e.Control);
            Assert.Same(newParent, child.Parent);
            Assert.Equal(new Control[] { before, after }, oldParent.Controls.Cast<Control>());
            Assert.Equal(new Control[] { existing, child }, newParent.Controls.Cast<Control>());
        }

        child.ParentChanged += OnChildParentChanged;
        oldParent.ControlRemoved += OnOldParentControlRemoved;
        newParent.ControlAdded += OnNewParentControlAdded;
        try
        {
            SetParent(child, newParent, route);
        }
        finally
        {
            // Disposing the controls later removes them from their parents; those removals are not under test.
            child.ParentChanged -= OnChildParentChanged;
            oldParent.ControlRemoved -= OnOldParentControlRemoved;
            newParent.ControlAdded -= OnNewParentControlAdded;
        }

        string[] expectedEvents =
        [
            "child.ParentChanged(null)",
            "oldParent.ControlRemoved(child)",
            "child.ParentChanged(newParent)",
            "newParent.ControlAdded(child)"
        ];
        Assert.Equal(expectedEvents, events);
        Assert.Same(newParent, child.Parent);
        Assert.Equal(new Control[] { before, after }, oldParent.Controls.Cast<Control>());
        Assert.Equal(new Control[] { existing, child }, newParent.Controls.Cast<Control>());
        Assert.Same(oldParent, before.Parent);
        Assert.Same(oldParent, after.Parent);
        Assert.Same(newParent, existing.Parent);
        Assert.False(oldParent.IsHandleCreated);
        Assert.False(newParent.IsHandleCreated);
        Assert.False(child.IsHandleCreated);
    }

    // Scenario: clearing Parent removes the child from its parent's collection, keeps the remaining siblings in
    // order, and raises the child's ParentChanged followed by the parent's ControlRemoved exactly once.
    [WinFormsFact]
    public void Control_Parent_SetNull_RemovesFromParentAndRaisesControlRemoved()
    {
        using Control parent = new() { Name = "parent" };
        using Control before = new() { Name = "before" };
        using Control child = new() { Name = "child" };
        using Control after = new() { Name = "after" };
        parent.Controls.AddRange(before, child, after);
        List<string> events = TrackParentingEvents(parent, before, child, after);

        child.Parent = null;

        Assert.Equal(new[] { "child.ParentChanged(null)", "parent.ControlRemoved(child)" }, events);
        Assert.Null(child.Parent);
        Assert.Equal(new Control[] { before, after }, parent.Controls.Cast<Control>());

        // Clearing an already cleared parent does nothing.
        child.Parent = null;
        Assert.Equal(2, events.Count);
        Assert.Null(child.Parent);
    }

    // Scenario: making a control a child of itself, of its parent or of its grandparent is rejected with the
    // circular-owner error before anything is changed: both the target's tree and the candidate's own position
    // (including an ancestor that has a parent of its own) stay exactly as they were, no parenting events are
    // raised, and AddRange does not leave layout suspended.
    [WinFormsTheory]
    [MemberData(nameof(Parent_Cycle_TestData))]
    public void Control_Parent_Cycle_ThrowsWithoutChangingTree(CycleCandidate candidate, ParentingRoute route)
    {
        using Control outer = new() { Name = "outer" };
        using Control root = new() { Name = "root" };
        using Control outerSibling = new() { Name = "outerSibling" };
        using Control middle = new() { Name = "middle" };
        using Control leaf = new() { Name = "leaf" };
        using Control middleSibling = new() { Name = "middleSibling" };
        outer.Controls.AddRange(root, outerSibling);
        root.Controls.Add(middle);
        middle.Controls.AddRange(leaf, middleSibling);

        Control candidateControl = candidate switch
        {
            CycleCandidate.Self => leaf,
            CycleCandidate.Parent => middle,
            CycleCandidate.Grandparent => root,
            _ => throw new ArgumentOutOfRangeException(nameof(candidate))
        };

        List<string> events = TrackParentingEvents(outer, root, outerSibling, middle, leaf, middleSibling);

        ArgumentException exception = Assert.Throws<ArgumentException>(
            () => SetParent(candidateControl, leaf, route));

        Assert.Equal(SR.CircularOwner, exception.Message);
        Assert.Empty(events);
        Assert.Null(outer.Parent);
        Assert.Equal(new Control[] { root, outerSibling }, outer.Controls.Cast<Control>());
        Assert.Same(outer, root.Parent);
        Assert.Same(outer, outerSibling.Parent);
        Assert.Same(middle, Assert.Single(root.Controls));
        Assert.Same(root, middle.Parent);
        Assert.Equal(new Control[] { leaf, middleSibling }, middle.Controls.Cast<Control>());
        Assert.Same(middle, leaf.Parent);
        Assert.Same(middle, middleSibling.Parent);
        Assert.Empty(leaf.Controls);
        foreach (Control control in new[] { outer, root, outerSibling, middle, leaf, middleSibling })
        {
            Assert.Equal((byte)0, control.LayoutSuspendCount);
            Assert.False(control.IsHandleCreated);
        }
    }

    // Scenario: a cycle that runs through a form's owner chain is also rejected. Adding the form that owns the
    // target's form, or the control hosting that owner form, into the owned form's content would make the owner its
    // own descendant, so the add fails with the circular-owner error and leaves the ownership and both trees intact.
    [WinFormsTheory]
    [InlineData(OwnerCycleCandidate.OwnerForm)]
    [InlineData(OwnerCycleCandidate.OwnerFormContainer)]
    public void ControlCollection_Add_OwnerChainCycle_ThrowsWithoutChangingTree(OwnerCycleCandidate candidate)
    {
        using Control ownerHost = new() { Name = "ownerHost" };
        using Form ownerForm = new() { Name = "ownerForm", TopLevel = false };
        using Form ownedForm = new() { Name = "ownedForm" };
        using Control content = new() { Name = "content" };
        ownedForm.Controls.Add(content);
        if (candidate == OwnerCycleCandidate.OwnerFormContainer)
        {
            ownerHost.Controls.Add(ownerForm);
        }

        ownedForm.Owner = ownerForm;
        Control candidateControl = candidate == OwnerCycleCandidate.OwnerForm
            ? ownerForm
            : ownerHost;
        List<string> events = TrackParentingEvents(ownerHost, ownerForm, ownedForm, content);

        ArgumentException exception = Assert.Throws<ArgumentException>(() => content.Controls.Add(candidateControl));

        Assert.Equal(SR.CircularOwner, exception.Message);
        Assert.Empty(events);
        Assert.Empty(content.Controls);
        Assert.Same(ownedForm, content.Parent);
        Assert.Same(content, Assert.Single(ownedForm.Controls));
        Assert.Same(ownerForm, ownedForm.Owner);
        Assert.Same(ownedForm, Assert.Single(ownerForm.OwnedForms));
        Assert.Null(ownerHost.Parent);
        if (candidate == OwnerCycleCandidate.OwnerFormContainer)
        {
            Assert.Same(ownerHost, ownerForm.Parent);
            Assert.Same(ownerForm, Assert.Single(ownerHost.Controls));
        }
        else
        {
            Assert.Null(ownerForm.Parent);
            Assert.Empty(ownerHost.Controls);
        }

        Assert.False(ownerForm.IsHandleCreated);
        Assert.False(ownedForm.IsHandleCreated);
    }

    // Scenario: a control whose window belongs to another, still running thread cannot be added to a parent created
    // on the test thread, whether or not that parent's window exists yet. The add fails with the different-threads
    // error, the foreign control stays unparented with its window where it was, the parent keeps only its existing
    // child, no parenting events are raised and layout is not left suspended.
    [WinFormsTheory]
    [InlineData(ParentingRoute.ControlsAdd, false)]
    [InlineData(ParentingRoute.ControlsAdd, true)]
    [InlineData(ParentingRoute.ParentProperty, false)]
    [InlineData(ParentingRoute.ParentProperty, true)]
    [InlineData(ParentingRoute.AddRange, false)]
    [InlineData(ParentingRoute.AddRange, true)]
    public void Control_Parent_ChildFromAnotherThread_ThrowsWithoutChangingTree(
        ParentingRoute route,
        bool createOwnerHandle)
    {
        bool originalCheck = Control.CheckForIllegalCrossThreadCalls;
        try
        {
            // The rejection itself must not depend on whether a debugger enables cross-thread checks.
            Control.CheckForIllegalCrossThreadCalls = false;
            using ForeignThreadControl foreign = new("foreign");
            using Control owner = new() { Name = "owner" };
            using Control existing = new() { Name = "existing" };
            owner.Controls.Add(existing);
            if (createOwnerHandle)
            {
                owner.CreateControl();
            }

            Assert.Equal(createOwnerHandle, owner.IsHandleCreated);
            Assert.Equal(createOwnerHandle, existing.IsHandleCreated);
            Assert.True(foreign.Control.IsHandleCreated);
            Assert.True(foreign.Control.InvokeRequired);

            // Snapshots use accessors that never create a window, so a destroyed or recreated window is noticed.
            NativeState ownerState = NativeState.Of(owner);
            NativeState existingState = NativeState.Of(existing);
            NativeState foreignState = NativeState.Of(foreign.Control);
            Assert.Equal(ownerState.Handle, existingState.NativeParent);
            List<string> events = TrackParentingEvents(owner, existing, foreign.Control);

            ArgumentException exception = Assert.Throws<ArgumentException>(
                () => SetParent(foreign.Control, owner, route));

            Assert.Equal(SR.AddDifferentThreads, exception.Message);
            Assert.Empty(events);
            Assert.Null(foreign.Control.Parent);
            Assert.Same(existing, Assert.Single(owner.Controls));
            Assert.Same(owner, existing.Parent);
            Assert.Equal((byte)0, owner.LayoutSuspendCount);
            Assert.True(foreign.Control.InvokeRequired);
            Assert.Equal(ownerState, NativeState.Of(owner));
            Assert.Equal(existingState, NativeState.Of(existing));
            Assert.Equal(foreignState, NativeState.Of(foreign.Control));
        }
        finally
        {
            Control.CheckForIllegalCrossThreadCalls = originalCheck;
        }
    }

    // Scenario: moving a child that already has a parent into a parent whose window belongs to another, still
    // running thread is rejected before the child is detached, whether or not the child's window exists. The child
    // stays in its current parent at the same position (and its window stays under the parent's window), the
    // foreign parent gets no children, and no parenting events are raised.
    [WinFormsTheory]
    [InlineData(ParentingRoute.ControlsAdd, false)]
    [InlineData(ParentingRoute.ControlsAdd, true)]
    [InlineData(ParentingRoute.ParentProperty, false)]
    [InlineData(ParentingRoute.ParentProperty, true)]
    public void Control_Parent_ParentFromAnotherThread_ThrowsWithoutDetachingChild(
        ParentingRoute route,
        bool createChildHandle)
    {
        bool originalCheck = Control.CheckForIllegalCrossThreadCalls;
        try
        {
            // The rejection itself must not depend on whether a debugger enables cross-thread checks.
            Control.CheckForIllegalCrossThreadCalls = false;
            using ForeignThreadControl foreign = new("foreign");
            using Control currentParent = new() { Name = "currentParent" };
            using Control child = new() { Name = "child" };
            using Control sibling = new() { Name = "sibling" };
            currentParent.Controls.AddRange(child, sibling);
            if (createChildHandle)
            {
                currentParent.CreateControl();
            }

            Assert.Equal(createChildHandle, currentParent.IsHandleCreated);
            Assert.Equal(createChildHandle, child.IsHandleCreated);
            Assert.Equal(createChildHandle, sibling.IsHandleCreated);
            Assert.True(foreign.Control.IsHandleCreated);
            Assert.True(foreign.Control.InvokeRequired);

            // Snapshots use accessors that never create a window, so a destroyed or recreated window is noticed.
            NativeState currentParentState = NativeState.Of(currentParent);
            NativeState childState = NativeState.Of(child);
            NativeState siblingState = NativeState.Of(sibling);
            NativeState foreignState = NativeState.Of(foreign.Control);
            Assert.Equal(currentParentState.Handle, childState.NativeParent);
            Assert.Equal(currentParentState.Handle, siblingState.NativeParent);
            List<string> events = TrackParentingEvents(currentParent, child, sibling, foreign.Control);

            ArgumentException exception = Assert.Throws<ArgumentException>(
                () => SetParent(child, foreign.Control, route));

            Assert.Equal(SR.AddDifferentThreads, exception.Message);
            Assert.Empty(events);
            Assert.Same(currentParent, child.Parent);
            Assert.Equal(new Control[] { child, sibling }, currentParent.Controls.Cast<Control>());
            Assert.Empty(foreign.Control.Controls);
            Assert.Equal(currentParentState, NativeState.Of(currentParent));
            Assert.Equal(childState, NativeState.Of(child));
            Assert.Equal(siblingState, NativeState.Of(sibling));
            Assert.Equal(foreignState, NativeState.Of(foreign.Control));
        }
        finally
        {
            Control.CheckForIllegalCrossThreadCalls = originalCheck;
        }
    }

    // Scenario: moving a child whose window already exists between two parents whose windows exist moves the native
    // window under the new parent window without recreating it, and its own child window stays attached to it.
    // Detaching the child afterwards keeps its window alive and takes it out of the parent window.
    [WinFormsFact]
    public void ControlCollection_Add_HandleCreatedChildToAnotherHandleCreatedParent_MovesNativeWindow()
    {
        using Control oldParent = new();
        using Control newParent = new();
        using Control child = new();
        using Control grandChild = new();
        child.Controls.Add(grandChild);
        oldParent.Controls.Add(child);
        oldParent.CreateControl();
        newParent.CreateControl();
        Assert.True(child.IsHandleCreated);
        Assert.True(grandChild.IsHandleCreated);
        IntPtr childHandle = child.Handle;
        IntPtr grandChildHandle = grandChild.Handle;
        Assert.Equal(oldParent.Handle, (IntPtr)PInvoke.GetParent(child));

        int handleCreatedCallCount = 0;
        int handleDestroyedCallCount = 0;
        foreach (Control control in new[] { child, grandChild })
        {
            control.HandleCreated += (sender, e) => handleCreatedCallCount++;
            control.HandleDestroyed += (sender, e) => handleDestroyedCallCount++;
        }

        newParent.Controls.Add(child);

        Assert.Same(newParent, child.Parent);
        Assert.Empty(oldParent.Controls);
        Assert.Same(child, Assert.Single(newParent.Controls));
        Assert.Equal(childHandle, child.Handle);
        Assert.Equal(newParent.Handle, (IntPtr)PInvoke.GetParent(child));
        Assert.Equal(grandChildHandle, grandChild.Handle);
        Assert.Equal(childHandle, (IntPtr)PInvoke.GetParent(grandChild));
        Assert.Equal(0, handleCreatedCallCount);
        Assert.Equal(0, handleDestroyedCallCount);

        newParent.Controls.Remove(child);

        Assert.Null(child.Parent);
        Assert.Empty(newParent.Controls);
        Assert.True(child.IsHandleCreated);
        Assert.Equal(childHandle, child.Handle);
        IntPtr detachedParentHandle = (IntPtr)PInvoke.GetParent(child);
        IntPtr parkingWindowHandle = (IntPtr)PInvoke.GetParent(newParent);

        // A detached child window is parked in the same parking window that holds the unparented parents.
        Assert.NotEqual(IntPtr.Zero, parkingWindowHandle);
        Assert.Equal(parkingWindowHandle, (IntPtr)PInvoke.GetParent(oldParent));
        Assert.Equal(parkingWindowHandle, detachedParentHandle);
        Assert.Equal(childHandle, (IntPtr)PInvoke.GetParent(grandChild));
        Assert.Equal(0, handleCreatedCallCount);
        Assert.Equal(0, handleDestroyedCallCount);
    }

    private static void SetParent(Control child, Control parent, ParentingRoute route)
    {
        switch (route)
        {
            case ParentingRoute.ControlsAdd:
                parent.Controls.Add(child);
                break;
            case ParentingRoute.ParentProperty:
                child.Parent = parent;
                break;
            case ParentingRoute.AddRange:
                parent.Controls.AddRange(child);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(route));
        }
    }

    private static List<string> TrackParentingEvents(params Control[] controls)
    {
        List<string> events = [];
        foreach (Control control in controls)
        {
            control.ControlAdded += (sender, e)
                => events.Add($"{control.Name}.ControlAdded({e.Control?.Name})");
            control.ControlRemoved += (sender, e)
                => events.Add($"{control.Name}.ControlRemoved({e.Control?.Name})");
            control.ParentChanged += (sender, e)
                => events.Add($"{control.Name}.ParentChanged({control.Parent?.Name ?? "null"})");
        }

        return events;
    }

    /// <summary>
    ///  The native window state of a control, read without creating its window.
    /// </summary>
    private readonly record struct NativeState(bool IsHandleCreated, IntPtr Handle, IntPtr NativeParent)
    {
        public static NativeState Of(Control control) => control.IsHandleCreated
            ? new(
                IsHandleCreated: true,
                Handle: control.HandleInternal,
                NativeParent: (IntPtr)PInvoke.GetParent(control.HWNDInternal))
            : new(IsHandleCreated: false, Handle: IntPtr.Zero, NativeParent: IntPtr.Zero);
    }

    /// <summary>
    ///  Creates a control and its window on a separate STA thread and keeps that thread alive until disposed, so
    ///  the window's owning thread is known to differ from the test thread while the test runs.
    /// </summary>
    /// <remarks>
    ///  <para>
    ///   The control is created and disposed on its own thread; the test thread only reads its state and attempts
    ///   to parent it, which must fail before any message is sent to the window.
    ///  </para>
    /// </remarks>
    private sealed class ForeignThreadControl : IDisposable
    {
        private readonly ManualResetEventSlim _created = new();
        private readonly ManualResetEventSlim _release = new();
        private readonly Thread _thread;
        private Control? _control;
        private Exception? _creationException;
        private Exception? _teardownException;

        public ForeignThreadControl(string name)
        {
            _thread = new Thread(() => Run(name)) { IsBackground = true };
            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();

            if (!_created.Wait(s_foreignThreadTimeout))
            {
                _release.Set();
                throw new TimeoutException("The foreign thread did not create its control in time.");
            }

            if (_creationException is not null)
            {
                _release.Set();
                _thread.Join(s_foreignThreadTimeout);
                throw new InvalidOperationException(
                    "The foreign thread could not create its control.",
                    _creationException);
            }
        }

        public Control Control => _control!;

        public void Dispose()
        {
            _release.Set();
            Assert.True(_thread.Join(s_foreignThreadTimeout), "The foreign thread did not finish in time.");
            _created.Dispose();
            _release.Dispose();
            if (_teardownException is not null)
            {
                throw new InvalidOperationException(
                    "The foreign thread could not dispose its control.",
                    _teardownException);
            }
        }

        private void Run(string name)
        {
            Control? control = null;
            try
            {
                control = new Control { Name = name };

                // CreateControl also marks the control as created, as a parent shown on screen would be.
                control.CreateControl();
                Assert.True(control.Created);
                _control = control;
            }
            catch (Exception ex)
            {
                _creationException = ex;
            }
            finally
            {
                _created.Set();
            }

            // Keep the window alive until the test releases it, so its owning thread stays known.
            _release.Wait();

            // Exceptions are reported on the test thread; an unhandled one here would end the test process.
            try
            {
                control?.Dispose();
            }
            catch (Exception ex)
            {
                _teardownException = ex;
            }

            try
            {
                // Tear down this thread's WinForms state, including its parking window.
                Application.ExitThread();
            }
            catch (Exception ex)
            {
                _teardownException ??= ex;
            }
        }
    }
}
