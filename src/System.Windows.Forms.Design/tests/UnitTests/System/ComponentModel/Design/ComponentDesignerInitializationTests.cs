// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.ComponentModel.Design.Tests;

/// <summary>
///  Tests the component and default collections across designer initialization.
/// </summary>
public class ComponentDesignerInitializationTests
{
    [StaFact]
    public void Initialize_NullComponent_PreservesDesignerState()
    {
        // A null component neither prevents subsequent initialization nor detaches the existing component.
        using Component component = new();
        using ComponentDesigner designer = new();

        Assert.Throws<ArgumentNullException>(nameof(component), () => designer.Initialize(null!));
        Assert.Throws<InvalidOperationException>(() => designer.Component);
        designer.Initialize(component);

        Assert.Throws<ArgumentNullException>(nameof(component), () => designer.Initialize(null!));
        Assert.Same(component, designer.Component);
    }

    [StaFact]
    public void Initialize_AfterReadingDefaultCollections_PreservesInstances()
    {
        // Initialization keeps the default collections empty and preserves their identities.
        using Component component = new();
        using ComponentDesigner designer = new();
        DesignerActionListCollection actionLists = designer.ActionLists;
        DesignerVerbCollection verbs = designer.Verbs;

        designer.Initialize(component);

        Assert.Same(actionLists, designer.ActionLists);
        Assert.Empty(actionLists);
        Assert.Same(verbs, designer.Verbs);
        Assert.Empty(verbs);
    }

    [StaFact]
    public void Initialize_BeforeReadingDefaultCollections_ReturnsStableEmptyCollections()
    {
        // First reading the collections after initialization still returns cached, empty defaults.
        using Component component = new();
        using ComponentDesigner designer = new();

        designer.Initialize(component);

        DesignerActionListCollection actionLists = designer.ActionLists;
        DesignerVerbCollection verbs = designer.Verbs;
        Assert.Empty(actionLists);
        Assert.Same(actionLists, designer.ActionLists);
        Assert.Empty(verbs);
        Assert.Same(verbs, designer.Verbs);
    }

    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefaultCollections_ForDifferentDesigners_ReturnDistinctInstances(bool initialize)
    {
        // Each designer owns its mutable default collections, even before initialization.
        using Component firstComponent = new();
        using Component secondComponent = new();
        using ComponentDesigner firstDesigner = new();
        using ComponentDesigner secondDesigner = new();
        if (initialize)
        {
            firstDesigner.Initialize(firstComponent);
            secondDesigner.Initialize(secondComponent);
        }

        Assert.NotSame(firstDesigner.ActionLists, secondDesigner.ActionLists);
        Assert.NotSame(firstDesigner.Verbs, secondDesigner.Verbs);
    }
}
