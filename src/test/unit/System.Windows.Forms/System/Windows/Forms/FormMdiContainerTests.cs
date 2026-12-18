// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using Moq;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests for turning a <see cref="Form"/> into an MDI container and attaching MDI children to it.
/// </summary>
public class FormMdiContainerTests
{
    [WinFormsFact]
    public void Form_IsMdiContainer_SetTrue_CreatesMdiClient()
    {
        // Turning on MDI container mode adds a single docked MdiClient to the form without creating handles,
        // and turning it on again keeps the same client.
        using Form form = new();

        form.IsMdiContainer = true;

        Assert.True(form.IsMdiContainer);
        MdiClient? client = form.MdiClient;
        Assert.NotNull(client);
        Assert.Same(client, Assert.Single(form.Controls));
        Assert.Same(form, client.Parent);
        Assert.Equal(DockStyle.Fill, client.Dock);
        Assert.Empty(form.MdiChildren);
        Assert.False(form.IsHandleCreated);
        Assert.False(client.IsHandleCreated);

        form.IsMdiContainer = true;

        Assert.Same(client, form.MdiClient);
        Assert.Same(client, Assert.Single(form.Controls));
        Assert.False(client.IsDisposed);
    }

    [WinFormsFact]
    public void Form_IsMdiContainer_SetFalse_DisposesMdiClient()
    {
        // Turning off MDI container mode disposes and removes the MdiClient; turning it back on creates a new one.
        using Form form = new() { IsMdiContainer = true };
        MdiClient? client = form.MdiClient;
        Assert.NotNull(client);

        form.IsMdiContainer = false;

        Assert.False(form.IsMdiContainer);
        Assert.Null(form.MdiClient);
        Assert.True(client.IsDisposed);
        Assert.Null(client.Parent);
        Assert.Empty(form.Controls);
        Assert.Empty(form.MdiChildren);

        form.IsMdiContainer = false;

        Assert.False(form.IsMdiContainer);
        Assert.Empty(form.Controls);

        form.IsMdiContainer = true;

        Assert.NotNull(form.MdiClient);
        Assert.NotSame(client, form.MdiClient);
        Assert.Same(form.MdiClient, Assert.Single(form.Controls));
    }

    [WinFormsFact]
    public void Form_IsMdiContainer_SetTrue_DisablesAllowTransparencyAndAutoScroll()
    {
        // MDI container mode is incompatible with transparency and autoscrolling, so enabling it turns both off.
        using Form form = new()
        {
            AllowTransparency = true,
            AutoScroll = true
        };

        form.IsMdiContainer = true;

        Assert.True(form.IsMdiContainer);
        Assert.False(form.AllowTransparency);
        Assert.False(form.AutoScroll);
    }

    [WinFormsFact]
    public void Form_IsMdiContainer_MdiClientStaysLastInControls()
    {
        // The MdiClient is kept at the back of the z-order (the end of Controls), both when it is added after
        // existing controls and when other controls are added afterwards.
        using Form form = new();
        using Button button = new();
        using Panel panel = new();
        form.Controls.Add(button);

        form.IsMdiContainer = true;

        Assert.Equal(2, form.Controls.Count);
        Assert.Same(button, form.Controls[0]);
        Assert.Same(form.MdiClient, form.Controls[1]);

        form.Controls.Add(panel);

        Assert.Equal(3, form.Controls.Count);
        Assert.Same(form.MdiClient, form.Controls[2]);
    }

    [WinFormsFact]
    public void Form_AutoScroll_SetOnMdiContainer_DisablesMdiContainerOnlyWhenTrue()
    {
        // Setting AutoScroll to false keeps MDI container mode, while setting it to true turns MDI container
        // mode off and disposes the MdiClient.
        using Form form = new() { IsMdiContainer = true };
        MdiClient? client = form.MdiClient;
        Assert.NotNull(client);

        form.AutoScroll = false;

        Assert.True(form.IsMdiContainer);
        Assert.Same(client, form.MdiClient);

        form.AutoScroll = true;

        Assert.True(form.AutoScroll);
        Assert.False(form.IsMdiContainer);
        Assert.Null(form.MdiClient);
        Assert.True(client.IsDisposed);
        Assert.Empty(form.Controls);
    }

    [WinFormsFact]
    public void Form_IsMdiContainer_SetFalseWithMdiChild_DisposesChild()
    {
        // Turning off MDI container mode disposes the MdiClient together with the MDI children it hosts.
        using Form parent = new() { IsMdiContainer = true };
        using Form child = new() { MdiParent = parent };
        MdiClient? client = parent.MdiClient;
        Assert.NotNull(client);

        parent.IsMdiContainer = false;

        Assert.True(client.IsDisposed);
        Assert.True(child.IsDisposed);
        Assert.Null(parent.MdiClient);
        Assert.Empty(parent.MdiChildren);
        Assert.Empty(parent.Controls);
    }

    [WinFormsFact]
    public void Form_TopLevel_SetFalseOnMdiContainer_ThrowsArgumentException()
    {
        // An MDI container must stay top-level outside of design mode.
        using Form form = new() { IsMdiContainer = true };

        Assert.Throws<ArgumentException>("value", () => form.TopLevel = false);

        Assert.True(form.TopLevel);
        Assert.True(form.IsMdiContainer);
        Assert.NotNull(form.MdiClient);
    }

    [WinFormsFact]
    public void Form_IsMdiContainer_SetTrueOnNonTopLevelForm_ThrowsArgumentException()
    {
        // A non-top-level form cannot become an MDI container outside of design mode.
        using Form form = new() { TopLevel = false };

        Assert.Throws<ArgumentException>("value", () => form.IsMdiContainer = true);

        Assert.False(form.IsMdiContainer);
        Assert.Null(form.MdiClient);
        Assert.Empty(form.Controls);
        Assert.False(form.TopLevel);
    }

    [WinFormsFact]
    public void Form_IsMdiContainer_DesignMode_AllowsNonTopLevel()
    {
        // In design mode the top-level requirement is relaxed: a non-top-level form can become an MDI container,
        // and an MDI container can be made non-top-level.
        Mock<ISite> mockSite = new();
        mockSite
            .Setup(s => s.DesignMode)
            .Returns(true);
        using Form nonTopLevelForm = new()
        {
            Site = mockSite.Object,
            TopLevel = false
        };
        using Form container = new()
        {
            Site = mockSite.Object,
            IsMdiContainer = true
        };

        nonTopLevelForm.IsMdiContainer = true;
        container.TopLevel = false;

        Assert.True(nonTopLevelForm.IsMdiContainer);
        Assert.False(nonTopLevelForm.TopLevel);
        Assert.NotNull(nonTopLevelForm.MdiClient);
        Assert.True(container.IsMdiContainer);
        Assert.False(container.TopLevel);
        Assert.NotNull(container.MdiClient);
    }

    [WinFormsFact]
    public void Form_MdiParent_SetMdiContainer_AttachesAndDetachesChild()
    {
        // Assigning an MDI container makes the form a non-top-level child hosted by the container's MdiClient;
        // assigning the same parent again is a no-op, and clearing it restores a detached top-level form.
        using Form parent = new() { IsMdiContainer = true };
        using Form child = new();
        MdiClient? client = parent.MdiClient;
        Assert.NotNull(client);

        child.MdiParent = parent;

        Assert.Same(parent, child.MdiParent);
        Assert.True(child.IsMdiChild);
        Assert.False(child.TopLevel);
        Assert.Same(client, child.Parent);
        Assert.Same(child, Assert.Single(parent.MdiChildren));
        Assert.Same(child, Assert.Single(client.Controls));
        Assert.False(child.IsHandleCreated);
        Assert.False(parent.IsHandleCreated);

        child.MdiParent = parent;

        Assert.Same(parent, child.MdiParent);
        Assert.Same(client, child.Parent);
        Assert.Same(child, Assert.Single(parent.MdiChildren));

        child.MdiParent = null;

        Assert.Null(child.MdiParent);
        Assert.False(child.IsMdiChild);
        Assert.True(child.TopLevel);
        Assert.Null(child.Parent);
        Assert.Empty(parent.MdiChildren);
        Assert.Empty(client.Controls);
        Assert.False(child.IsDisposed);
    }

    [WinFormsFact]
    public void Form_MdiParent_SetAnotherContainerAfterClearing_MovesChild()
    {
        // A detached MDI child can be attached to a different MDI container and only belongs to that container.
        using Form firstParent = new() { IsMdiContainer = true };
        using Form secondParent = new() { IsMdiContainer = true };
        using Form child = new() { MdiParent = firstParent };

        child.MdiParent = null;
        child.MdiParent = secondParent;

        Assert.Same(secondParent, child.MdiParent);
        Assert.Same(secondParent.MdiClient, child.Parent);
        Assert.Empty(firstParent.MdiChildren);
        Assert.Same(child, Assert.Single(secondParent.MdiChildren));
    }

    [WinFormsFact]
    public void Form_MdiParent_SetAnotherContainer_MovesAttachedChild()
    {
        // Assigning a different MDI container to an attached MDI child moves it directly: the child records the new
        // parent, stays an MDI child, and belongs only to the new container's MdiClient.
        using Form firstParent = new() { IsMdiContainer = true };
        using Form secondParent = new() { IsMdiContainer = true };
        using Form child = new() { MdiParent = firstParent };
        MdiClient? firstClient = firstParent.MdiClient;
        MdiClient? secondClient = secondParent.MdiClient;
        Assert.NotNull(firstClient);
        Assert.NotNull(secondClient);

        child.MdiParent = secondParent;

        Assert.Same(secondParent, child.MdiParent);
        Assert.True(child.IsMdiChild);
        Assert.False(child.TopLevel);
        Assert.Same(secondClient, child.Parent);
        Assert.Same(child, Assert.Single(secondParent.MdiChildren));
        Assert.Same(child, Assert.Single(secondClient.Controls));
        Assert.Empty(firstParent.MdiChildren);
        Assert.Empty(firstClient.Controls);
        Assert.False(child.IsHandleCreated);

        child.MdiParent = null;

        Assert.Null(child.MdiParent);
        Assert.False(child.IsMdiChild);
        Assert.True(child.TopLevel);
        Assert.Null(child.Parent);
        Assert.Empty(secondParent.MdiChildren);
        Assert.Empty(secondClient.Controls);
    }

    [WinFormsFact]
    public void Form_MdiParent_SetContainerOnFormHostedInControl_MovesChild()
    {
        // A non-top-level form hosted in an ordinary control leaves that control when it is assigned an MDI parent,
        // and becomes an undocked MDI child of the container. The dock reset happens while the form is still in its
        // original host.
        using Panel host = new();
        using Form parent = new() { IsMdiContainer = true };
        using Form child = new()
        {
            TopLevel = false,
            Dock = DockStyle.Fill
        };
        host.Controls.Add(child);
        List<Control?> parentsAtDockChanged = [];
        child.DockChanged += (sender, e) => parentsAtDockChanged.Add(child.Parent);

        child.MdiParent = parent;

        Assert.Same(parent, child.MdiParent);
        Assert.True(child.IsMdiChild);
        Assert.Same(parent.MdiClient, child.Parent);
        Assert.Equal(DockStyle.None, child.Dock);
        Assert.Same(host, Assert.Single(parentsAtDockChanged));
        Assert.Same(child, Assert.Single(parent.MdiChildren));
        Assert.Empty(host.Controls);
    }

    [WinFormsFact]
    public void Form_MdiParent_SetContainerWithCreatedHandles_DestroysChildHandle()
    {
        // A hosted form whose window already exists is moved into an MDI container whose MdiClient window also
        // exists. The form's window is destroyed so it can be recreated as a real MDI child later, and the form
        // stays hidden. Only hidden windows are created; nothing is shown or activated.
        using Panel host = new();
        using Form parent = new() { IsMdiContainer = true };
        using Form child = new() { TopLevel = false };
        host.Controls.Add(child);
        MdiClient? client = parent.MdiClient;
        Assert.NotNull(client);
        Assert.NotEqual(IntPtr.Zero, child.Handle);
        Assert.NotEqual(IntPtr.Zero, client.Handle);

        child.MdiParent = parent;

        Assert.Same(parent, child.MdiParent);
        Assert.True(child.IsMdiChild);
        Assert.Same(client, child.Parent);
        Assert.False(child.IsHandleCreated);
        Assert.False(child.Visible);
        Assert.True(client.IsHandleCreated);
        Assert.Same(child, Assert.Single(parent.MdiChildren));
        Assert.Empty(host.Controls);
    }

    [WinFormsFact]
    public void Form_MdiParent_SetContainerOwnedByChild_ThrowsArgumentExceptionAndKeepsParent()
    {
        // Moving an MDI child into a container that the child owns would create an ownership cycle. The move is
        // rejected and the child stays attached to its original container without joining the rejected one.
        using Form firstParent = new() { IsMdiContainer = true };
        using Form child = new() { MdiParent = firstParent };
        using Form secondParent = new() { IsMdiContainer = true };
        secondParent.Owner = child;
        MdiClient? secondClient = secondParent.MdiClient;
        Assert.NotNull(secondClient);

        Assert.Throws<ArgumentException>(() => child.MdiParent = secondParent);

        Assert.Same(firstParent, child.MdiParent);
        Assert.True(child.IsMdiChild);
        Assert.Same(firstParent.MdiClient, child.Parent);
        Assert.Same(child, Assert.Single(firstParent.MdiChildren));
        Assert.Empty(secondParent.MdiChildren);
        Assert.Empty(secondClient.Controls);
    }

    [WinFormsFact]
    public void Form_MdiParent_DestinationDisabledWhileLeavingParent_ThrowsArgumentException()
    {
        // If code reacting to the child leaving its old container turns off MDI mode on the new container, the move
        // is rejected without recording the new container as the child's MDI parent.
        using Form firstParent = new() { IsMdiContainer = true };
        using Form secondParent = new() { IsMdiContainer = true };
        using Form child = new() { MdiParent = firstParent };
        MdiClient? firstClient = firstParent.MdiClient;
        Assert.NotNull(firstClient);
        firstClient.ControlRemoved += (sender, e) => secondParent.IsMdiContainer = false;

        Assert.Throws<ArgumentException>("value", () => child.MdiParent = secondParent);

        Assert.Null(child.MdiParent);
        Assert.False(child.IsMdiChild);
        Assert.Null(child.Parent);
        Assert.False(child.IsDisposed);
        Assert.Empty(firstParent.MdiChildren);
        Assert.False(secondParent.IsMdiContainer);
        Assert.Null(secondParent.MdiClient);
    }

    [WinFormsFact]
    public void Form_MdiParent_DestinationOwnedByChildWhileLeavingParent_ThrowsArgumentException()
    {
        // If code reacting to the child leaving its old container makes the new container owned by the child, the
        // move is rejected as an ownership cycle without recording the new container as the child's MDI parent.
        using Form firstParent = new() { IsMdiContainer = true };
        using Form child = new() { MdiParent = firstParent };
        using Form secondParent = new() { IsMdiContainer = true };
        MdiClient? firstClient = firstParent.MdiClient;
        Assert.NotNull(firstClient);
        firstClient.ControlRemoved += (sender, e) => secondParent.Owner = child;

        Assert.Throws<ArgumentException>(() => child.MdiParent = secondParent);

        Assert.Null(child.MdiParent);
        Assert.False(child.IsMdiChild);
        Assert.Null(child.Parent);
        Assert.Same(child, secondParent.Owner);
        Assert.Empty(firstParent.MdiChildren);
        Assert.Empty(secondParent.MdiChildren);
    }

    [WinFormsFact]
    public void Form_MdiParent_SetNonContainer_ThrowsArgumentException()
    {
        // A form that is not an MDI container is rejected as an MDI parent and the child stays detached.
        using Form parent = new();
        using Form child = new();

        Assert.Throws<ArgumentException>("value", () => child.MdiParent = parent);

        Assert.Null(child.MdiParent);
        Assert.False(child.IsMdiChild);
        Assert.True(child.TopLevel);
        Assert.Null(child.Parent);
        Assert.False(parent.IsMdiContainer);
        Assert.Empty(parent.Controls);
    }

    [WinFormsFact]
    public void Form_MdiParent_SetNonContainerOnMdiChild_ThrowsArgumentExceptionAndKeepsParent()
    {
        // Rejecting a non-container parent for an attached MDI child leaves the child attached to its
        // original MDI container.
        using Form parent = new() { IsMdiContainer = true };
        using Form nonContainer = new();
        using Form child = new() { MdiParent = parent };

        Assert.Throws<ArgumentException>("value", () => child.MdiParent = nonContainer);

        Assert.Same(parent, child.MdiParent);
        Assert.True(child.IsMdiChild);
        Assert.False(child.TopLevel);
        Assert.Same(parent.MdiClient, child.Parent);
        Assert.Same(child, Assert.Single(parent.MdiChildren));
        Assert.Empty(nonContainer.Controls);
    }

    [WinFormsTheory]
    [BoolData]
    public void Form_MdiParent_SetSelf_ThrowsArgumentException(bool isMdiContainer)
    {
        // A form can never be its own MDI parent, whether or not it is an MDI container.
        using Form form = new() { IsMdiContainer = isMdiContainer };

        Assert.Throws<ArgumentException>("value", () => form.MdiParent = form);

        Assert.Null(form.MdiParent);
        Assert.False(form.IsMdiChild);
        Assert.Equal(isMdiContainer, form.IsMdiContainer);
        Assert.True(form.TopLevel);
        Assert.Null(form.Parent);
    }

    [WinFormsFact]
    public void Form_MdiParent_SetOnMdiContainer_ThrowsArgumentException()
    {
        // An MDI container cannot also become the MDI child of another container.
        using Form parent = new() { IsMdiContainer = true };
        using Form container = new() { IsMdiContainer = true };

        Assert.Throws<ArgumentException>("value", () => container.MdiParent = parent);

        Assert.Null(container.MdiParent);
        Assert.True(container.IsMdiContainer);
        Assert.True(container.TopLevel);
        Assert.Null(container.Parent);
        Assert.Empty(parent.MdiChildren);
    }

    [WinFormsTheory]
    [BoolData]
    public void Form_IsMdiContainer_SetTrueOnMdiChild_ThrowsArgumentException(bool designMode)
    {
        // An MDI child cannot become an MDI container and keeps its membership in its parent. Outside of design
        // mode the child is rejected because it is not top-level; in design mode the top-level requirement is
        // relaxed, so the rejection comes from the child already having an MDI parent.
        using Form parent = new() { IsMdiContainer = true };
        using Form child = new();
        if (designMode)
        {
            Mock<ISite> mockSite = new();
            mockSite
                .Setup(s => s.DesignMode)
                .Returns(true);
            child.Site = mockSite.Object;
        }

        child.MdiParent = parent;

        Assert.Throws<ArgumentException>("value", () => child.IsMdiContainer = true);

        Assert.False(child.IsMdiContainer);
        Assert.Null(child.MdiClient);
        Assert.Empty(child.Controls);
        Assert.Same(parent, child.MdiParent);
        Assert.Same(child, Assert.Single(parent.MdiChildren));
    }

    [WinFormsFact]
    public void Form_TopLevel_SetTrueOnMdiChild_ThrowsArgumentException()
    {
        // An attached MDI child cannot be made top-level while it is parented to the MdiClient.
        using Form parent = new() { IsMdiContainer = true };
        using Form child = new() { MdiParent = parent };

        Assert.Throws<ArgumentException>("value", () => child.TopLevel = true);

        Assert.False(child.TopLevel);
        Assert.Same(parent, child.MdiParent);
        Assert.Same(parent.MdiClient, child.Parent);
        Assert.Same(child, Assert.Single(parent.MdiChildren));
    }

    [WinFormsTheory]
    [BoolData]
    public void Form_MdiClient_AddNonMdiChildForm_ThrowsArgumentException(bool topLevel)
    {
        // Forms can only join an MdiClient through MdiParent; adding a non-MDI-child form directly is rejected.
        using Form parent = new() { IsMdiContainer = true };
        using Form form = new() { TopLevel = topLevel };
        MdiClient? client = parent.MdiClient;
        Assert.NotNull(client);

        Assert.Throws<ArgumentException>("value", () => client.Controls.Add(form));

        Assert.Empty(client.Controls);
        Assert.Empty(parent.MdiChildren);
        Assert.Null(form.Parent);
        Assert.False(form.IsMdiChild);
    }

    [WinFormsFact]
    public void Form_MdiParent_DisposeChild_RemovesFromMdiChildren()
    {
        // Disposing an MDI child removes it from its container while the container keeps its MdiClient.
        using Form parent = new() { IsMdiContainer = true };
        using Form child = new() { MdiParent = parent };
        MdiClient? client = parent.MdiClient;
        Assert.NotNull(client);

        child.Dispose();

        Assert.Empty(parent.MdiChildren);
        Assert.Empty(client.Controls);
        Assert.True(parent.IsMdiContainer);
        Assert.Same(client, parent.MdiClient);
        Assert.False(client.IsDisposed);
    }
}
