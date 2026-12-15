// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using Moq;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Tests loading, dirty notifications, and presentation state on component editor pages.
/// </summary>
public class ComponentEditorPageStateTests
{
    [WinFormsFact]
    public void ComponentEditorPage_NestedLoading_SuppressesDirtyUntilOutermostExit()
    {
        // A dirty request is ignored until both loading scopes have ended, even if an extra exit follows.
        Mock<IComponentEditorPageSite> site = new(MockBehavior.Strict);
        site.Setup(s => s.SetDirty());
        using TestPage page = new() { TestSite = site.Object };

        page.BeginLoading();
        page.BeginLoading();
        Assert.Equal(2, page.LoadingDepth);
        page.MarkDirty();
        site.Verify(s => s.SetDirty(), Times.Never());

        page.EndLoading();
        Assert.Equal(1, page.LoadingDepth);
        page.MarkDirty();
        site.Verify(s => s.SetDirty(), Times.Never());

        page.EndLoading();
        Assert.Equal(0, page.LoadingDepth);
        page.MarkDirty();
        site.Verify(s => s.SetDirty(), Times.Once());

        page.EndLoading();
        Assert.Equal(0, page.LoadingDepth);
        page.MarkDirty();
        site.Verify(s => s.SetDirty(), Times.Exactly(2));
        Assert.False(page.IsHandleCreated);
    }

    [WinFormsFact]
    public void ComponentEditorPage_Activate_LoadThrows_LeavesLoadPending()
    {
        // A failed load propagates before activation can leave loading mode or display the page.
        InvalidOperationException failure = new();
        using TestPage page = new(p =>
        {
            Assert.Equal(1, p.LoadingDepth);
            Assert.True(p.IsLoadPending);
            throw failure;
        });
        page.SetComponent(null);

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(page.Activate));
        Assert.Equal(1, page.LoadingDepth);
        Assert.True(page.IsLoadPending);
        Assert.True(page.IsFirstActivation);
        Assert.False(page.Visible);
        Assert.False(page.IsHandleCreated);
    }

    [WinFormsFact]
    public void ComponentEditorPage_Icon_ResetRecreatesDefaultAndLeavesIconsOwnedByCaller()
    {
        // Resetting an accessed default gives a new cached icon without disposing the old or supplied icon.
        using var suppliedIcon = (Icon)SystemIcons.Application.Clone();
        nint suppliedHandle = suppliedIcon.Handle;
        using (TestPage page = new())
        {
            using Icon firstDefault = page.Icon;
            nint firstHandle = firstDefault.Handle;
            Assert.Same(firstDefault, page.Icon);

            page.Icon = null;
            using Icon resetDefault = page.Icon;
            Assert.NotSame(firstDefault, resetDefault);
            Assert.Same(resetDefault, page.Icon);
            Assert.Equal(firstHandle, firstDefault.Handle);

            page.Icon = suppliedIcon;
            Assert.Same(suppliedIcon, page.Icon);
            page.Icon = null;
            Assert.Equal(suppliedHandle, suppliedIcon.Handle);

            page.Icon = suppliedIcon;
            Assert.False(page.IsHandleCreated);
        }

        Assert.Equal(suppliedHandle, suppliedIcon.Handle);
    }

    [WinFormsFact]
    public void ComponentEditorPage_CreateParams_FixedSingleStripsBorder()
    {
        // A fixed single border is suppressed; the page stays dialog-frame-free and retains its tab stop.
        using TestPage page = new() { BorderStyle = BorderStyle.FixedSingle, TabStop = true };

        const WINDOW_STYLE FrameStyles = WINDOW_STYLE.WS_BORDER | WINDOW_STYLE.WS_DLGFRAME;
        WINDOW_STYLE styles = page.WindowStyles;
        Assert.Equal((WINDOW_STYLE)0, styles & FrameStyles);
        Assert.Equal(WINDOW_STYLE.WS_TABSTOP, styles & WINDOW_STYLE.WS_TABSTOP);
        Assert.False(page.IsHandleCreated);
    }

    /// <summary>
    ///  Exposes protected page state and allows a test to control component loading.
    /// </summary>
    private sealed class TestPage(Action<TestPage>? load = null) : ComponentEditorPage
    {
        public IComponentEditorPageSite? TestSite { set => PageSite = value; }

        public int LoadingDepth => Loading;

        public bool IsLoadPending => LoadRequired;

        public bool IsFirstActivation => IsFirstActivate();

        public WINDOW_STYLE WindowStyles
            => (WINDOW_STYLE)CreateParams.Style;

        public void BeginLoading() => EnterLoadingMode();

        public void EndLoading() => ExitLoadingMode();

        public void MarkDirty() => SetDirty();

        /// <inheritdoc/>
        protected override void LoadComponent() => load?.Invoke(this);

        /// <inheritdoc/>
        protected override void SaveComponent()
        {
        }
    }
}
