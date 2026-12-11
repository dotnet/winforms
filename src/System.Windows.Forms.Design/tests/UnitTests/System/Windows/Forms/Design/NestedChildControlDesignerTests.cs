// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Tests the design-time registration and lookup of nested controls.
/// </summary>
public sealed class NestedChildControlDesignerTests
{
    private const string OwnerName = "owner";
    private const string ChildName = "content";

    [WinFormsFact]
    public void EnableDesignMode_NestedControls_UsesContainerScopedNames()
    {
        // A nested panel and its own child can use the same local name while retaining distinct full names.
        using DesignSurface surface = new(typeof(TestRootComponent));
        var host = GetHost(surface);
        var ownerDesigner = AddDesignablePanel(host);
        using DesignablePanel panel = new() { Parent = ownerDesigner.Control };
        using Button button = new() { Parent = panel };

        Assert.True(ownerDesigner.EnableChildDesignMode(panel, ChildName));
        var panelDesigner = Assert.IsType<DesignablePanelDesigner>(host.GetDesigner(panel));
        Assert.Same(panel, panelDesigner.Control);
        Assert.True(panelDesigner.EnableChildDesignMode(button, ChildName));

        AssertNestedSite(ownerDesigner.Control, panel, ChildName, $"{OwnerName}.{ChildName}");
        AssertNestedSite(panel, button, ChildName, $"{OwnerName}.{ChildName}.{ChildName}");
        Assert.Same(ownerDesigner.Control, panel.Parent);
        Assert.Same(panel, button.Parent);
        var buttonDesigner = Assert.IsAssignableFrom<ControlDesigner>(host.GetDesigner(button));
        Assert.Same(button, buttonDesigner.Control);
        Assert.DoesNotContain(panel, host.Container.Components.Cast<IComponent>());
        Assert.DoesNotContain(button, host.Container.Components.Cast<IComponent>());
    }

    [WinFormsFact]
    public void EnableDesignMode_AlreadyRegistered_PreservesNameSiteAndDesigner()
    {
        // Enabling the same child a second time must not rename it or create a new site or designer.
        using DesignSurface surface = new(typeof(TestRootComponent));
        var host = GetHost(surface);
        var ownerDesigner = AddDesignablePanel(host);
        using Button child = new() { Parent = ownerDesigner.Control };
        Assert.True(ownerDesigner.EnableChildDesignMode(child, ChildName));
        var site = Assert.IsAssignableFrom<INestedSite>(child.Site);
        var childDesigner = Assert.IsAssignableFrom<ControlDesigner>(host.GetDesigner(child));

        Assert.True(ownerDesigner.EnableChildDesignMode(child, "differentName"));

        Assert.Same(site, child.Site);
        Assert.Same(childDesigner, host.GetDesigner(child));
        AssertNestedSite(ownerDesigner.Control, child, ChildName, $"{OwnerName}.{ChildName}");
        Assert.Same(ownerDesigner.Control, child.Parent);
        Assert.Same(child, Assert.Single(GetNestedContainer(ownerDesigner.Control).Components));
    }

    [WinFormsTheory]
    [InlineData(true, "child")]
    [InlineData(false, "name")]
    public void EnableDesignMode_NullArgument_ThrowsWithoutSiting(bool nullChild, string parameter)
    {
        // Null arguments are rejected before the host can register a child.
        using DesignSurface surface = new(typeof(TestRootComponent));
        var host = GetHost(surface);
        var ownerDesigner = AddDesignablePanel(host);
        using Button child = new() { Parent = ownerDesigner.Control };
        var nestedContainer = GetNestedContainer(ownerDesigner.Control);

        Assert.Throws<ArgumentNullException>(parameter, () =>
            ownerDesigner.EnableChildDesignMode(nullChild ? null! : child, nullChild ? ChildName : null!));

        Assert.Null(child.Site);
        Assert.Null(host.GetDesigner(child));
        Assert.Empty(nestedContainer.Components);
    }

    [WinFormsTheory]
    [InlineData(ChildName)]
    [InlineData("CONTENT")]
    public void EnableDesignMode_DuplicateSiblingName_PreservesBothRegistrations(string duplicateName)
    {
        // A duplicate sibling name is rejected even with different casing, without unsiting either control.
        using DesignSurface surface = new(typeof(TestRootComponent));
        var host = GetHost(surface);
        var ownerDesigner = AddDesignablePanel(host);
        using Button registered = new() { Parent = ownerDesigner.Control };
        Assert.True(ownerDesigner.EnableChildDesignMode(registered, ChildName));
        var registeredSite = Assert.IsAssignableFrom<INestedSite>(registered.Site);
        var registeredDesigner = Assert.IsAssignableFrom<ControlDesigner>(host.GetDesigner(registered));
        const string OtherOwnerName = "otherOwner";
        const string CandidateName = "candidate";
        var otherOwnerDesigner = AddDesignablePanel(host, OtherOwnerName);
        using Button candidate = new() { Parent = otherOwnerDesigner.Control };
        Assert.True(otherOwnerDesigner.EnableChildDesignMode(candidate, CandidateName));
        var candidateSite = Assert.IsAssignableFrom<INestedSite>(candidate.Site);
        var candidateDesigner = Assert.IsAssignableFrom<ControlDesigner>(host.GetDesigner(candidate));
        candidate.Parent = ownerDesigner.Control;

        Assert.Throws<ArgumentException>(() => ownerDesigner.EnableChildDesignMode(candidate, duplicateName));

        Assert.Same(registeredSite, registered.Site);
        Assert.Same(registeredDesigner, host.GetDesigner(registered));
        AssertNestedSite(ownerDesigner.Control, registered, ChildName, $"{OwnerName}.{ChildName}");
        Assert.Same(ownerDesigner.Control, registered.Parent);
        Assert.Same(registered, Assert.Single(GetNestedContainer(ownerDesigner.Control).Components));
        Assert.Same(candidateSite, candidate.Site);
        Assert.Same(candidateDesigner, host.GetDesigner(candidate));
        AssertNestedSite(otherOwnerDesigner.Control, candidate, CandidateName, $"{OtherOwnerName}.{CandidateName}");
        Assert.Same(ownerDesigner.Control, candidate.Parent);
        Assert.Same(candidate, Assert.Single(GetNestedContainer(otherOwnerDesigner.Control).Components));
    }

    [WinFormsFact]
    public void EnableDesignMode_WithoutNestedContainerService_PreservesExistingSite()
    {
        // A regular component container cannot enable nested design mode, but the child keeps its site.
        using Container container = new();
        using DesignablePanel owner = new();
        using Button child = new() { Parent = owner };
        using DesignablePanelDesigner designer = new();
        container.Add(owner, OwnerName);
        container.Add(child, ChildName);
        designer.Initialize(owner);
        var site = Assert.IsAssignableFrom<ISite>(child.Site);

        Assert.False(designer.EnableChildDesignMode(child, "differentName"));

        Assert.Same(site, child.Site);
        Assert.False(site.DesignMode);
        Assert.Same(child, container.Components[ChildName]);
        Assert.Same(owner, child.Parent);
    }

    [WinFormsFact]
    public void EnableDesignMode_DesignerInitializationFails_ReleasesNestedName()
    {
        // If a child designer fails to initialize, neither the failed child nor its name remains registered.
        using DesignSurface surface = new(typeof(TestRootComponent));
        var host = GetHost(surface);
        var ownerDesigner = AddDesignablePanel(host);
        using FailingChild child = new() { Parent = ownerDesigner.Control };
        using Button replacement = new() { Parent = ownerDesigner.Control };

        var exception = Assert.Throws<InvalidOperationException>(() => ownerDesigner.EnableChildDesignMode(child, ChildName));

        Assert.Equal(FailingChildDesigner.FailureMessage, exception.Message);
        Assert.Null(child.Site);
        Assert.Null(host.GetDesigner(child));
        Assert.Same(ownerDesigner.Control, child.Parent);
        Assert.Empty(GetNestedContainer(ownerDesigner.Control).Components);
        Assert.True(ownerDesigner.EnableChildDesignMode(replacement, ChildName));
        AssertNestedSite(ownerDesigner.Control, replacement, ChildName, $"{OwnerName}.{ChildName}");
    }

    [WinFormsFact]
    public void SplitContainerDesigner_InternalControlDesigner_ResolvesOnlyItsTwoPanels()
    {
        // Both built-in panels are registered with the host and available by index, but aren't top-level components.
        using DesignSurface surface = new(typeof(TestRootComponent));
        var host = GetHost(surface);
        var splitContainer = (SplitContainer)host.CreateComponent(typeof(SplitContainer), OwnerName);
        var designer = Assert.IsType<SplitContainerDesigner>(host.GetDesigner(splitContainer));

        Assert.Equal(2, designer.NumberOfInternalControlDesigners());
        Assert.Null(designer.InternalControlDesigner(-1));
        Assert.Null(designer.InternalControlDesigner(2));
        var panel1Designer = Assert.IsType<SplitterPanelDesigner>(designer.InternalControlDesigner(0));
        var panel2Designer = Assert.IsType<SplitterPanelDesigner>(designer.InternalControlDesigner(1));
        Assert.Same(splitContainer.Panel1, panel1Designer.Control);
        Assert.Same(splitContainer.Panel2, panel2Designer.Control);
        Assert.Same(panel1Designer, host.GetDesigner(splitContainer.Panel1));
        Assert.Same(panel2Designer, host.GetDesigner(splitContainer.Panel2));
        AssertNestedSite(splitContainer, splitContainer.Panel1, nameof(SplitContainer.Panel1), $"{OwnerName}.{nameof(SplitContainer.Panel1)}");
        AssertNestedSite(splitContainer, splitContainer.Panel2, nameof(SplitContainer.Panel2), $"{OwnerName}.{nameof(SplitContainer.Panel2)}");
        Assert.Same(splitContainer, splitContainer.Panel1.Parent);
        Assert.Same(splitContainer, splitContainer.Panel2.Parent);
        Assert.Equal(2, GetNestedContainer(splitContainer).Components.Count);
        Assert.DoesNotContain(splitContainer.Panel1, host.Container.Components.Cast<IComponent>());
        Assert.DoesNotContain(splitContainer.Panel2, host.Container.Components.Cast<IComponent>());
    }

    [WinFormsFact]
    public void SplitterPanelDesigner_IsDropOk_RejectsOrdinaryPanelAsParent()
    {
        // The drop check accepts a regular button but rejects a splitter panel without changing its parent or site.
        using DesignSurface surface = new(typeof(TestRootComponent));
        var host = GetHost(surface);
        var splitContainer = (SplitContainer)host.CreateComponent(typeof(SplitContainer), OwnerName);
        var panel = (Panel)host.CreateComponent(typeof(Panel), "otherPanel");
        IComponent button = host.CreateComponent(typeof(Button), "ordinaryButton");
        var splitDesigner = Assert.IsType<SplitContainerDesigner>(host.GetDesigner(splitContainer));
        var panelDesigner = Assert.IsType<PanelDesigner>(host.GetDesigner(panel));
        var splitterPanelDesigner = Assert.IsType<SplitterPanelDesigner>(host.GetDesigner(splitContainer.Panel1));
        var site = Assert.IsAssignableFrom<INestedSite>(splitContainer.Panel1.Site);
        var nestedContainer = GetNestedContainer(panel);
        IOleDragClient dropTarget = panelDesigner;

        Assert.True(splitterPanelDesigner.CanBeParentedTo(splitDesigner));
        Assert.True(dropTarget.IsDropOk(button));
        Assert.False(dropTarget.IsDropOk(splitContainer.Panel1));

        Assert.Same(site, splitContainer.Panel1.Site);
        Assert.Same(splitContainer, splitContainer.Panel1.Parent);
        Assert.Same(splitterPanelDesigner, host.GetDesigner(splitContainer.Panel1));
        Assert.Empty(nestedContainer.Components);
    }

    private static IDesignerHost GetHost(DesignSurface surface)
        => Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));

    private static DesignablePanelDesigner AddDesignablePanel(IDesignerHost host, string name = OwnerName)
    {
        IComponent panel = host.CreateComponent(typeof(DesignablePanel), name);
        return Assert.IsType<DesignablePanelDesigner>(host.GetDesigner(panel));
    }

    private static INestedContainer GetNestedContainer(Control owner)
        => Assert.IsAssignableFrom<INestedContainer>(owner.Site?.GetService(typeof(INestedContainer)));

    private static void AssertNestedSite(Control owner, Control child, string name, string fullName)
    {
        var nestedContainer = GetNestedContainer(owner);
        var site = Assert.IsAssignableFrom<INestedSite>(child.Site);
        Assert.Same(owner, nestedContainer.Owner);
        Assert.Same(child, site.Component);
        Assert.Same(child, nestedContainer.Components[name]);
        Assert.Same(nestedContainer, site.Container);
        Assert.True(site.DesignMode);
        Assert.Equal(name, site.Name);
        Assert.Equal(fullName, site.FullName);
    }

    /// <summary>
    ///  Hosts control designers without loading the Form design command set.
    /// </summary>
    [Designer(typeof(TestRootDesigner), typeof(IRootDesigner))]
    private sealed class TestRootComponent : Component;

    /// <summary>
    ///  Provides the root designer services needed to load the design surface without a view.
    /// </summary>
    private sealed class TestRootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    /// <summary>
    ///  A panel that exposes the protected design-mode API through its designer.
    /// </summary>
    [Designer(typeof(DesignablePanelDesigner))]
    private sealed class DesignablePanel : Panel;

    /// <summary>
    ///  Allows tests to enable design mode on children without a drag or drop gesture.
    /// </summary>
    private sealed class DesignablePanelDesigner : ControlDesigner
    {
        public bool EnableChildDesignMode(Control child, string name)
            => EnableDesignMode(child, name);
    }

    /// <summary>
    ///  A control whose attributed designer fails during registration.
    /// </summary>
    [Designer(typeof(FailingChildDesigner))]
    private sealed class FailingChild : Control;

    /// <summary>
    ///  Simulates a child designer that cannot initialize.
    /// </summary>
    private sealed class FailingChildDesigner : ComponentDesigner
    {
        public const string FailureMessage = "The child designer could not be initialized.";

        /// <inheritdoc/>
        public override void Initialize(IComponent component) => throw new InvalidOperationException(FailureMessage);
    }
}
