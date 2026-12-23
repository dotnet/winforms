// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

// Forms here are shown without activation so the tests never take foreground or focus.
// Native visibility is always queried through a captured window handle so the query itself
// can never create a replacement window.
public class FormModelessVisibilityTests
{
    [WinFormsFact]
    public void Form_ShowHideCycle_TracksNativeAndManagedVisibility()
    {
        // Showing, hiding and showing a modeless form again toggles the real window visibility
        // and raises VisibleChanged once per transition. Repeated Show/Hide calls or Visible
        // assignments for the current state are ignored, the same native window is kept and
        // Load runs only on the first show.
        using NoActivateForm form = new();
        int loadCount = 0;
        form.Load += (_, _) => loadCount++;
        int handleCreatedCount = 0;
        form.HandleCreated += (_, _) => handleCreatedCount++;
        int handleDestroyedCount = 0;
        form.HandleDestroyed += (_, _) => handleDestroyedCount++;
        List<bool> visibleChanges = [];
        form.VisibleChanged += (_, _) => visibleChanges.Add(form.Visible);

        form.Show();

        Assert.True(form.IsHandleCreated);
        HWND hwnd = (HWND)form.Handle;
        Assert.True(form.Visible);
        Assert.True(PInvoke.IsWindowVisible(hwnd));
        Assert.Equal(1, loadCount);
        Assert.Equal(1, handleCreatedCount);
        Assert.Equal([true], visibleChanges);

        form.Show();
        form.Visible = true;

        Assert.True(PInvoke.IsWindowVisible(hwnd));
        Assert.Equal(1, loadCount);
        Assert.Equal([true], visibleChanges);

        form.Hide();

        Assert.True(form.IsHandleCreated);
        Assert.False(form.Visible);
        Assert.False(PInvoke.IsWindowVisible(hwnd));
        Assert.Equal([true, false], visibleChanges);

        form.Hide();
        form.Visible = false;

        Assert.True(form.IsHandleCreated);
        Assert.False(PInvoke.IsWindowVisible(hwnd));
        Assert.Equal([true, false], visibleChanges);

        form.Visible = true;

        Assert.True(form.Visible);
        Assert.True(PInvoke.IsWindowVisible(hwnd));
        Assert.Equal([true, false, true], visibleChanges);

        form.Visible = false;

        Assert.False(PInvoke.IsWindowVisible(hwnd));

        form.Show();

        Assert.True(form.Visible);
        Assert.True(PInvoke.IsWindowVisible(hwnd));
        Assert.Equal(hwnd, (HWND)form.Handle);
        Assert.Equal(1, loadCount);
        Assert.Equal(1, handleCreatedCount);
        Assert.Equal(0, handleDestroyedCount);
        Assert.Equal([true, false, true, false, true], visibleChanges);
    }

    [WinFormsFact]
    public void Form_ShowWithOwner_AlreadyVisible_ThrowsWithoutChangingVisibilityOrOwner()
    {
        // The Show overload that takes an owner is only valid for a hidden form. Calling it on a
        // visible modeless form is rejected before the prospective owner is applied and leaves the
        // window visible and unowned without another Load or VisibleChanged.
        using NoActivateForm form = new();
        using NoActivateForm prospectiveOwner = new();
        int loadCount = 0;
        form.Load += (_, _) => loadCount++;
        int visibleChangedCount = 0;
        form.VisibleChanged += (_, _) => visibleChangedCount++;
        form.Show();
        HWND hwnd = (HWND)form.Handle;
        nint nativeOwner = PInvokeCore.GetWindowLong(hwnd, WINDOW_LONG_PTR_INDEX.GWL_HWNDPARENT);

        Assert.Throws<InvalidOperationException>(() => form.Show(prospectiveOwner));

        Assert.True(form.Visible);
        Assert.True(PInvoke.IsWindowVisible(hwnd));
        Assert.Null(form.Owner);
        Assert.Empty(prospectiveOwner.OwnedForms);
        Assert.False(prospectiveOwner.IsHandleCreated);
        Assert.Equal(nativeOwner, PInvokeCore.GetWindowLong(hwnd, WINDOW_LONG_PTR_INDEX.GWL_HWNDPARENT));
        Assert.Equal(1, loadCount);
        Assert.Equal(1, visibleChangedCount);
    }

    [WinFormsFact]
    public void Form_ShowHide_OwnerAndOwnedForm_TrackVisibilityIndependently()
    {
        // An owned modeless form keeps its native owner and its own visibility. Hiding or showing
        // the owned form leaves the owner untouched, and hiding or showing the owner neither hides
        // nor reveals the owned form, nor reloads it or raises VisibleChanged on it.
        using NoActivateForm owner = new();
        using NoActivateForm owned = new();
        int ownerLoadCount = 0;
        owner.Load += (_, _) => ownerLoadCount++;
        int ownedLoadCount = 0;
        owned.Load += (_, _) => ownedLoadCount++;
        List<bool> ownerVisibleChanges = [];
        owner.VisibleChanged += (_, _) => ownerVisibleChanges.Add(owner.Visible);
        List<bool> ownedVisibleChanges = [];
        owned.VisibleChanged += (_, _) => ownedVisibleChanges.Add(owned.Visible);

        owner.Show();
        owned.Show(owner);

        HWND ownerHwnd = (HWND)owner.Handle;
        HWND ownedHwnd = (HWND)owned.Handle;
        AssertVisibility(ownerVisible: true, ownedVisible: true);

        owned.Hide();
        AssertVisibility(ownerVisible: true, ownedVisible: false);

        // Hiding and showing the owner does not bring back the hidden owned form.
        owner.Hide();
        AssertVisibility(ownerVisible: false, ownedVisible: false);

        owner.Show();
        AssertVisibility(ownerVisible: true, ownedVisible: false);

        // The owned form can be shown while its owner is hidden.
        owner.Hide();
        AssertVisibility(ownerVisible: false, ownedVisible: false);

        owned.Show();
        AssertVisibility(ownerVisible: false, ownedVisible: true);

        owner.Show();
        AssertVisibility(ownerVisible: true, ownedVisible: true);

        // Hiding the owner, unlike minimizing it, leaves the visible owned form shown.
        owner.Hide();
        AssertVisibility(ownerVisible: false, ownedVisible: true);

        owner.Show();
        AssertVisibility(ownerVisible: true, ownedVisible: true);

        Assert.Equal([true, false, true, false, true, false, true], ownerVisibleChanges);
        Assert.Equal([true, false, true], ownedVisibleChanges);
        Assert.Equal(1, ownerLoadCount);
        Assert.Equal(1, ownedLoadCount);
        Assert.Equal(ownerHwnd, (HWND)owner.Handle);
        Assert.Equal(ownedHwnd, (HWND)owned.Handle);

        void AssertVisibility(bool ownerVisible, bool ownedVisible)
        {
            Assert.True(owner.IsHandleCreated);
            Assert.True(owned.IsHandleCreated);
            Assert.Equal(ownerVisible, owner.Visible);
            Assert.Equal(ownerVisible, (bool)PInvoke.IsWindowVisible(ownerHwnd));
            Assert.Equal(ownedVisible, owned.Visible);
            Assert.Equal(ownedVisible, (bool)PInvoke.IsWindowVisible(ownedHwnd));
            Assert.Same(owner, owned.Owner);
            Assert.Same(owned, Assert.Single(owner.OwnedForms));
            Assert.Equal(ownerHwnd, (HWND)PInvokeCore.GetWindowLong(ownedHwnd, WINDOW_LONG_PTR_INDEX.GWL_HWNDPARENT));
        }
    }

    private class NoActivateForm : Form
    {
        protected override bool ShowWithoutActivation => true;
    }
}
