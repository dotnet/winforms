// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Reflection;

namespace System.Windows.Forms.Tests;

public class ToolStripManagerMergeTests : IDisposable
{
    // The drop-down button layout (also used by each strip's overflow button) keeps its arrow
    // size in a private static on a private nested type.
    private static readonly Type s_dropDownButtonLayoutType = typeof(ToolStripDropDownButton)
        .GetNestedType("ToolStripDropDownButtonInternalLayout", BindingFlags.NonPublic)!;

    // Constructing and laying out tool strips writes process-wide ToolStrip sizing state. Capture it
    // before each test and restore it afterwards so these tests don't leak that state into other tests.
    private readonly int _originalCurrentDpi = ToolStripManager.CurrentDpi;
    private readonly int _originalInsertionBeamWidth = ToolStrip.s_insertionBeamWidth;
    private readonly int _originalIconSize = (int)typeof(ToolStrip).TestAccessor.Dynamic.s_iconSize;
    private readonly Size _originalDropDownArrowSize = (Size)s_dropDownButtonLayoutType.TestAccessor.Dynamic.s_dropDownArrowSize;

    public void Dispose()
    {
        ToolStripManager.CurrentDpi = _originalCurrentDpi;
        ToolStrip.s_insertionBeamWidth = _originalInsertionBeamWidth;
        typeof(ToolStrip).TestAccessor.Dynamic.s_iconSize = _originalIconSize;
        s_dropDownButtonLayoutType.TestAccessor.Dynamic.s_dropDownArrowSize = _originalDropDownArrowSize;
    }

    [WinFormsFact]
    public void ToolStripManager_Merge_Append_MovesItemsToEndAndRevertRestoresOwners()
    {
        // Appended source items move to the end of the target in their original order and are
        // owned by the target; reverting puts them back on the source in the same order.
        using ToolStrip source = new();
        using ToolStrip target = new();
        using ToolStripButton targetA = new("A");
        using ToolStripButton targetB = new("B");
        using ToolStripButton sourceX = new("X") { MergeAction = MergeAction.Append };
        using ToolStripButton sourceY = new("Y") { MergeAction = MergeAction.Append };
        target.Items.AddRange((ToolStripItem[])[targetA, targetB]);
        source.Items.AddRange((ToolStripItem[])[sourceX, sourceY]);

        ToolStripManager.Merge(source, target).Should().BeTrue();

        GetItems(target).Should().Equal(targetA, targetB, sourceX, sourceY);
        GetItems(source).Should().BeEmpty();
        sourceX.Owner.Should().BeSameAs(target);
        sourceY.Owner.Should().BeSameAs(target);

        ToolStripManager.RevertMerge(target).Should().BeTrue();

        GetItems(target).Should().Equal(targetA, targetB);
        GetItems(source).Should().Equal(sourceX, sourceY);
        sourceX.Owner.Should().BeSameAs(source);
        sourceY.Owner.Should().BeSameAs(source);
        targetA.Owner.Should().BeSameAs(target);

        // Nothing is left to revert once the merge history has been unwound.
        ToolStripManager.RevertMerge(target).Should().BeFalse();
    }

    [WinFormsTheory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(10, 2)]
    public void ToolStripManager_Merge_Insert_UsesMergeIndexClampedToTargetCount(int mergeIndex, int expectedIndex)
    {
        // An inserted source item lands at its MergeIndex, or at the end when the index is past
        // the target's item count; reverting removes it from the target and restores the source.
        using ToolStrip source = new();
        using ToolStrip target = new();
        using ToolStripButton targetA = new("A");
        using ToolStripButton targetB = new("B");
        using ToolStripButton sourceX = new("X") { MergeAction = MergeAction.Insert, MergeIndex = mergeIndex };
        target.Items.AddRange((ToolStripItem[])[targetA, targetB]);
        source.Items.Add(sourceX);

        ToolStripManager.Merge(source, target).Should().BeTrue();

        target.Items.Count.Should().Be(3);
        target.Items.IndexOf(sourceX).Should().Be(expectedIndex);
        sourceX.Owner.Should().BeSameAs(target);
        source.Items.Count.Should().Be(0);

        ToolStripManager.RevertMerge(target).Should().BeTrue();

        GetItems(target).Should().Equal(targetA, targetB);
        GetItems(source).Should().Equal(sourceX);
        sourceX.Owner.Should().BeSameAs(source);
    }

    [WinFormsFact]
    public void ToolStripManager_Merge_InsertWithoutMergeIndex_DoesNothing()
    {
        // An Insert item with the default MergeIndex of -1 has no insertion point, so the merge
        // changes nothing, reports failure and records no history to revert.
        using ToolStrip source = new();
        using ToolStrip target = new();
        using ToolStripButton targetA = new("A");
        using ToolStripButton sourceX = new("X") { MergeAction = MergeAction.Insert };
        target.Items.Add(targetA);
        source.Items.Add(sourceX);

        ToolStripManager.Merge(source, target).Should().BeFalse();

        GetItems(target).Should().Equal(targetA);
        GetItems(source).Should().Equal(sourceX);
        ToolStripManager.RevertMerge(target).Should().BeFalse();
    }

    [WinFormsFact]
    public void ToolStripManager_Merge_Replace_MatchesTextIgnoringCaseAndRevertRestoresOriginal()
    {
        // A Replace item takes the place of the target item whose text matches case-insensitively,
        // even when its MergeIndex points at a different item; the replaced item is detached until
        // revert puts it back at its original position.
        using ToolStrip source = new();
        using ToolStrip target = new();
        using ToolStripButton targetFile = new("File");
        using ToolStripButton targetEdit = new("Edit");
        using ToolStripButton targetView = new("View");
        using ToolStripButton sourceEdit = new("eDIT") { MergeAction = MergeAction.Replace, MergeIndex = 0 };
        target.Items.AddRange((ToolStripItem[])[targetFile, targetEdit, targetView]);
        source.Items.Add(sourceEdit);

        ToolStripManager.Merge(source, target).Should().BeTrue();

        GetItems(target).Should().Equal(targetFile, sourceEdit, targetView);
        GetItems(source).Should().BeEmpty();
        sourceEdit.Owner.Should().BeSameAs(target);
        targetEdit.Owner.Should().BeNull();

        ToolStripManager.RevertMerge(target).Should().BeTrue();

        GetItems(target).Should().Equal(targetFile, targetEdit, targetView);
        GetItems(source).Should().Equal(sourceEdit);
        targetEdit.Owner.Should().BeSameAs(target);
        sourceEdit.Owner.Should().BeSameAs(source);
    }

    [WinFormsFact]
    public void ToolStripManager_Merge_ReplaceWithoutTextMatch_FallsBackToMergeIndex()
    {
        // When no target item has matching text, Replace uses the item at MergeIndex instead.
        using ToolStrip source = new();
        using ToolStrip target = new();
        using ToolStripButton targetA = new("A");
        using ToolStripButton targetB = new("B");
        using ToolStripButton sourceX = new("X") { MergeAction = MergeAction.Replace, MergeIndex = 1 };
        target.Items.AddRange((ToolStripItem[])[targetA, targetB]);
        source.Items.Add(sourceX);

        ToolStripManager.Merge(source, target).Should().BeTrue();

        GetItems(target).Should().Equal(targetA, sourceX);
        targetB.Owner.Should().BeNull();

        ToolStripManager.RevertMerge(target).Should().BeTrue();

        GetItems(target).Should().Equal(targetA, targetB);
        GetItems(source).Should().Equal(sourceX);
    }

    [WinFormsTheory]
    [InlineData(MergeAction.Replace, -1)]
    [InlineData(MergeAction.Replace, 2)]
    [InlineData(MergeAction.Remove, -1)]
    [InlineData(MergeAction.Remove, 2)]
    [InlineData(MergeAction.MatchOnly, -1)]
    [InlineData(MergeAction.MatchOnly, 0)]
    public void ToolStripManager_Merge_MatchingActionWithoutEffect_DoesNothing(MergeAction action, int mergeIndex)
    {
        // Replace, Remove and MatchOnly need a target item matched by text or by an in-range
        // MergeIndex; without one, the merge changes nothing and reports failure. A matched
        // MatchOnly item without drop-down children also has nothing to merge.
        using ToolStrip source = new();
        using ToolStrip target = new();
        using ToolStripButton targetA = new("A");
        using ToolStripButton targetB = new("B");
        using ToolStripButton sourceX = new("X") { MergeAction = action, MergeIndex = mergeIndex };
        target.Items.AddRange((ToolStripItem[])[targetA, targetB]);
        source.Items.Add(sourceX);

        ToolStripManager.Merge(source, target).Should().BeFalse();

        GetItems(target).Should().Equal(targetA, targetB);
        GetItems(source).Should().Equal(sourceX);
        ToolStripManager.RevertMerge(target).Should().BeFalse();
    }

    [WinFormsFact]
    public void ToolStripManager_Merge_Remove_RemovesMatchedTargetItemAndKeepsSourceItem()
    {
        // A Remove item deletes the matching target item while itself staying on the source;
        // reverting reinserts the removed item at its original index.
        using ToolStrip source = new();
        using ToolStrip target = new();
        using ToolStripButton targetFile = new("File");
        using ToolStripButton targetEdit = new("Edit");
        using ToolStripButton targetView = new("View");
        using ToolStripButton sourceEdit = new("Edit") { MergeAction = MergeAction.Remove };
        target.Items.AddRange((ToolStripItem[])[targetFile, targetEdit, targetView]);
        source.Items.Add(sourceEdit);

        ToolStripManager.Merge(source, target).Should().BeTrue();

        GetItems(target).Should().Equal(targetFile, targetView);
        GetItems(source).Should().Equal(sourceEdit);
        sourceEdit.Owner.Should().BeSameAs(source);
        targetEdit.Owner.Should().BeNull();

        ToolStripManager.RevertMerge(target).Should().BeTrue();

        GetItems(target).Should().Equal(targetFile, targetEdit, targetView);
        GetItems(source).Should().Equal(sourceEdit);
        targetEdit.Owner.Should().BeSameAs(target);
    }

    [WinFormsFact]
    public void ToolStripManager_Merge_MatchOnly_MergesDropDownItemsIntoMatchedMenu()
    {
        // A MatchOnly menu item stays on the source but merges its drop-down children into the
        // matching target menu using each child's own action; reverting restores both drop-downs.
        using MenuStrip source = new();
        using MenuStrip target = new();
        using ToolStripMenuItem targetFile = new("&File");
        using ToolStripMenuItem targetOpen = new("Open");
        using ToolStripMenuItem targetExit = new("Exit");
        using ToolStripMenuItem sourceFile = new("&File") { MergeAction = MergeAction.MatchOnly };
        using ToolStripMenuItem sourceSave = new("Save") { MergeAction = MergeAction.Append };
        using ToolStripMenuItem sourceNew = new("New") { MergeAction = MergeAction.Insert, MergeIndex = 0 };
        using ToolStripMenuItem sourceExit = new("Exit") { MergeAction = MergeAction.Remove };
        targetFile.DropDownItems.AddRange((ToolStripItem[])[targetOpen, targetExit]);
        sourceFile.DropDownItems.AddRange((ToolStripItem[])[sourceSave, sourceNew, sourceExit]);
        target.Items.Add(targetFile);
        source.Items.Add(sourceFile);

        ToolStripManager.Merge(source, target).Should().BeTrue();

        GetItems(target).Should().Equal(targetFile);
        GetItems(source).Should().Equal(sourceFile);
        GetDropDownItems(targetFile).Should().Equal(sourceNew, targetOpen, sourceSave);
        GetDropDownItems(sourceFile).Should().Equal(sourceExit);
        sourceSave.Owner.Should().BeSameAs(targetFile.DropDown);
        sourceNew.Owner.Should().BeSameAs(targetFile.DropDown);
        targetExit.Owner.Should().BeNull();

        ToolStripManager.RevertMerge(target).Should().BeTrue();

        GetItems(target).Should().Equal(targetFile);
        GetItems(source).Should().Equal(sourceFile);
        GetDropDownItems(targetFile).Should().Equal(targetOpen, targetExit);
        GetDropDownItems(sourceFile).Should().Equal(sourceSave, sourceNew, sourceExit);
        sourceSave.Owner.Should().BeSameAs(sourceFile.DropDown);
        sourceNew.Owner.Should().BeSameAs(sourceFile.DropDown);
        targetExit.Owner.Should().BeSameAs(targetFile.DropDown);
    }

    [WinFormsFact]
    public void ToolStripManager_Merge_MixedActions_RevertRestoresOriginalLayout()
    {
        // Several actions in one merge are applied in source order, and a single revert unwinds
        // all of them, returning every item to its original strip, index and owner.
        using ToolStrip source = new();
        using ToolStrip target = new();
        using ToolStripButton targetA = new("A");
        using ToolStripButton targetB = new("B");
        using ToolStripButton targetC = new("C");
        using ToolStripButton sourceReplaceA = new("a") { MergeAction = MergeAction.Replace };
        using ToolStripButton sourceRemoveC = new("C") { MergeAction = MergeAction.Remove };
        using ToolStripButton sourceInsert = new("Inserted") { MergeAction = MergeAction.Insert, MergeIndex = 1 };
        using ToolStripButton sourceAppend = new("Appended") { MergeAction = MergeAction.Append };
        target.Items.AddRange((ToolStripItem[])[targetA, targetB, targetC]);
        source.Items.AddRange((ToolStripItem[])[sourceReplaceA, sourceRemoveC, sourceInsert, sourceAppend]);

        ToolStripManager.Merge(source, target).Should().BeTrue();

        GetItems(target).Should().Equal(sourceReplaceA, sourceInsert, targetB, sourceAppend);
        GetItems(source).Should().Equal(sourceRemoveC);
        targetA.Owner.Should().BeNull();
        targetC.Owner.Should().BeNull();

        ToolStripManager.RevertMerge(target).Should().BeTrue();

        GetItems(target).Should().Equal(targetA, targetB, targetC);
        GetItems(source).Should().Equal(sourceReplaceA, sourceRemoveC, sourceInsert, sourceAppend);
        foreach (ToolStripItem item in GetItems(target))
        {
            item.Owner.Should().BeSameAs(target);
        }

        foreach (ToolStripItem item in GetItems(source))
        {
            item.Owner.Should().BeSameAs(source);
        }
    }

    [WinFormsTheory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void ToolStripManager_Merge_AllowMergeFalse_DoesNothing(bool sourceAllowMerge, bool targetAllowMerge)
    {
        // Merging requires AllowMerge on both strips; otherwise no item moves.
        using ToolStrip source = new() { AllowMerge = sourceAllowMerge };
        using ToolStrip target = new() { AllowMerge = targetAllowMerge };
        using ToolStripButton targetA = new("A");
        using ToolStripButton sourceX = new("X");
        target.Items.Add(targetA);
        source.Items.Add(sourceX);

        ToolStripManager.Merge(source, target).Should().BeFalse();

        GetItems(target).Should().Equal(targetA);
        GetItems(source).Should().Equal(sourceX);
        ToolStripManager.RevertMerge(target).Should().BeFalse();
    }

    [WinFormsFact]
    public void ToolStripManager_Merge_StripTypeCompatibility_DeterminesWhetherItemsMerge()
    {
        // Strips merge only when one type derives from the other: a ToolStrip can merge into a
        // MenuStrip, but sibling types such as MenuStrip and StatusStrip cannot merge.
        using MenuStrip menuStrip = new();
        using StatusStrip statusStrip = new();
        using ToolStrip toolStrip = new();
        using ToolStripMenuItem menuItem = new("Menu");
        using ToolStripButton toolItem = new("Tool");
        menuStrip.Items.Add(menuItem);
        toolStrip.Items.Add(toolItem);

        ToolStripManager.Merge(menuStrip, statusStrip).Should().BeFalse();
        GetItems(menuStrip).Should().Equal(menuItem);
        statusStrip.Items.Count.Should().Be(0);

        ToolStripManager.Merge(toolStrip, menuStrip).Should().BeTrue();
        GetItems(menuStrip).Should().Equal(menuItem, toolItem);

        ToolStripManager.RevertMerge(menuStrip, toolStrip).Should().BeTrue();
        GetItems(menuStrip).Should().Equal(menuItem);
        GetItems(toolStrip).Should().Equal(toolItem);
    }

    [WinFormsFact]
    public void ToolStripManager_Merge_EmptySource_ReturnsFalse()
    {
        // A source without items has nothing to merge, so no history is recorded.
        using ToolStrip source = new();
        using ToolStrip target = new();
        using ToolStripButton targetA = new("A");
        target.Items.Add(targetA);

        ToolStripManager.Merge(source, target).Should().BeFalse();

        GetItems(target).Should().Equal(targetA);
        ToolStripManager.RevertMerge(target).Should().BeFalse();
    }

    [WinFormsFact]
    public void ToolStripManager_Merge_InvalidArguments_Throws()
    {
        // Merge rejects null strips, a null target name and merging a strip into itself.
        using ToolStrip toolStrip = new();

        Action mergeNullSource = () => ToolStripManager.Merge(null!, toolStrip);
        Action mergeNullTarget = () => ToolStripManager.Merge(toolStrip, (ToolStrip)null!);
        Action mergeNullSourceByName = () => ToolStripManager.Merge(null!, "name");
        Action mergeNullTargetName = () => ToolStripManager.Merge(toolStrip, (string)null!);
        Action mergeIntoSelf = () => ToolStripManager.Merge(toolStrip, toolStrip);

        mergeNullSource.Should().Throw<ArgumentNullException>().WithParameterName("sourceToolStrip");
        mergeNullTarget.Should().Throw<ArgumentNullException>().WithParameterName("targetToolStrip");
        mergeNullSourceByName.Should().Throw<ArgumentNullException>().WithParameterName("sourceToolStrip");
        mergeNullTargetName.Should().Throw<ArgumentNullException>().WithParameterName("targetName");
        mergeIntoSelf.Should().Throw<ArgumentException>();
    }

    [WinFormsFact]
    public void ToolStripManager_RevertMerge_InvalidArguments_Throws()
    {
        // RevertMerge rejects a null target, a null source and reverting a strip from itself.
        using ToolStrip toolStrip = new();

        Action revertNullTarget = () => ToolStripManager.RevertMerge((ToolStrip)null!);
        Action revertNullTargetWithSource = () => ToolStripManager.RevertMerge(null!, toolStrip);
        Action revertNullSource = () => ToolStripManager.RevertMerge(toolStrip, null!);
        Action revertFromSelf = () => ToolStripManager.RevertMerge(toolStrip, toolStrip);

        revertNullTarget.Should().Throw<ArgumentNullException>().WithParameterName("targetToolStrip");
        revertNullTargetWithSource.Should().Throw<ArgumentNullException>().WithParameterName("targetToolStrip");
        revertNullSource.Should().Throw<ArgumentNullException>().WithParameterName("sourceToolStrip");
        revertFromSelf.Should().Throw<ArgumentException>();
    }

    [WinFormsFact]
    public void ToolStripManager_MergeAndRevertMerge_ByName_UseNamedTarget()
    {
        // The name-based overloads find the target strip by its exact Name, and report failure
        // without side effects when no strip has that name.
        string targetName = $"MergeTarget_{Guid.NewGuid():N}";
        string missingName = $"MissingTarget_{Guid.NewGuid():N}";
        using ToolStrip source = new();
        using ToolStrip target = new() { Name = targetName };
        using ToolStripButton targetA = new("A");
        using ToolStripButton sourceX = new("X");
        target.Items.Add(targetA);
        source.Items.Add(sourceX);

        ToolStripManager.Merge(source, missingName).Should().BeFalse();
        ToolStripManager.Merge(source, targetName.ToUpperInvariant()).Should().BeFalse();
        GetItems(source).Should().Equal(sourceX);

        ToolStripManager.Merge(source, targetName).Should().BeTrue();
        GetItems(target).Should().Equal(targetA, sourceX);

        ToolStripManager.RevertMerge(missingName).Should().BeFalse();
        GetItems(target).Should().Equal(targetA, sourceX);

        ToolStripManager.RevertMerge(targetName).Should().BeTrue();
        GetItems(target).Should().Equal(targetA);
        GetItems(source).Should().Equal(sourceX);
    }

    [WinFormsFact]
    public void ToolStripManager_RevertMerge_SpecificSource_KeepsLaterMergesApplied()
    {
        // Reverting one source unwinds only that source's items: merges applied after it are
        // temporarily reverted and then re-applied, and an unmerged strip reverts nothing.
        using ToolStrip firstSource = new();
        using ToolStrip secondSource = new();
        using ToolStrip unmergedSource = new();
        using ToolStrip target = new();
        using ToolStripButton targetA = new("A");
        using ToolStripButton firstX = new("X");
        using ToolStripButton secondY = new("Y");
        using ToolStripButton unmergedZ = new("Z");
        target.Items.Add(targetA);
        firstSource.Items.Add(firstX);
        secondSource.Items.Add(secondY);
        unmergedSource.Items.Add(unmergedZ);

        ToolStripManager.Merge(firstSource, target).Should().BeTrue();
        ToolStripManager.Merge(secondSource, target).Should().BeTrue();
        GetItems(target).Should().Equal(targetA, firstX, secondY);

        ToolStripManager.RevertMerge(target, unmergedSource).Should().BeFalse();
        GetItems(target).Should().Equal(targetA, firstX, secondY);
        GetItems(unmergedSource).Should().Equal(unmergedZ);

        ToolStripManager.RevertMerge(target, firstSource).Should().BeTrue();

        GetItems(target).Should().Equal(targetA, secondY);
        GetItems(firstSource).Should().Equal(firstX);
        firstX.Owner.Should().BeSameAs(firstSource);
        secondSource.Items.Count.Should().Be(0);
        secondY.Owner.Should().BeSameAs(target);

        // The first source is no longer in the merge history, but the re-applied second one is.
        ToolStripManager.RevertMerge(target, firstSource).Should().BeFalse();
        ToolStripManager.RevertMerge(target, secondSource).Should().BeTrue();

        GetItems(target).Should().Equal(targetA);
        GetItems(secondSource).Should().Equal(secondY);
        ToolStripManager.RevertMerge(target).Should().BeFalse();
    }

    [WinFormsFact]
    public void ToolStripManager_RevertMerge_WithoutSource_RevertsAllMerges()
    {
        // Reverting without naming a source unwinds every merged strip, newest first.
        using ToolStrip firstSource = new();
        using ToolStrip secondSource = new();
        using ToolStrip target = new();
        using ToolStripButton targetA = new("A");
        using ToolStripButton firstX = new("X") { MergeAction = MergeAction.Insert, MergeIndex = 0 };
        using ToolStripButton secondReplaceA = new("A") { MergeAction = MergeAction.Replace };
        target.Items.Add(targetA);
        firstSource.Items.Add(firstX);
        secondSource.Items.Add(secondReplaceA);

        ToolStripManager.Merge(firstSource, target).Should().BeTrue();
        ToolStripManager.Merge(secondSource, target).Should().BeTrue();
        GetItems(target).Should().Equal(firstX, secondReplaceA);
        targetA.Owner.Should().BeNull();

        ToolStripManager.RevertMerge(target).Should().BeTrue();

        GetItems(target).Should().Equal(targetA);
        GetItems(firstSource).Should().Equal(firstX);
        GetItems(secondSource).Should().Equal(secondReplaceA);
        targetA.Owner.Should().BeSameAs(target);
        ToolStripManager.RevertMerge(target).Should().BeFalse();
    }

    [WinFormsFact]
    public void Form_ActivateMdiChild_MergesOnlyActiveChildMenu()
    {
        // Activating an MDI child merges that child's menu into the parent's main menu and reverts
        // the previously active child's menu, so switching children never duplicates items or
        // click routing; clearing the active child restores the parent's original menu.
        using MdiParentForm parent = new() { IsMdiContainer = true };
        using MenuStrip parentMenu = new();
        using ToolStripMenuItem parentFile = new("&File");
        using ToolStripMenuItem parentHelp = new("&Help");
        parentMenu.Items.AddRange((ToolStripItem[])[parentFile, parentHelp]);
        parent.Controls.Add(parentMenu);
        parent.MainMenuStrip = parentMenu;

        using Form firstChild = new() { MdiParent = parent };
        using MenuStrip firstChildMenu = new();
        using ToolStripMenuItem firstChildTools = new("&Tools") { MergeAction = MergeAction.Insert, MergeIndex = 1 };
        firstChildMenu.Items.Add(firstChildTools);
        firstChild.Controls.Add(firstChildMenu);

        using Form secondChild = new() { MdiParent = parent };
        using MenuStrip secondChildMenu = new();
        using ToolStripMenuItem secondChildFile = new("&File") { MergeAction = MergeAction.Replace };
        secondChildMenu.Items.Add(secondChildFile);
        secondChild.Controls.Add(secondChildMenu);

        int toolsClickCount = 0;
        int parentItemClickedCount = 0;
        int firstChildMenuItemClickedCount = 0;
        firstChildTools.Click += (sender, e) => toolsClickCount++;
        parentMenu.ItemClicked += (sender, e) => parentItemClickedCount++;
        firstChildMenu.ItemClicked += (sender, e) => firstChildMenuItemClickedCount++;

        parent.ActivateChild(firstChild);

        GetItems(parentMenu).Should().Equal(parentFile, firstChildTools, parentHelp);
        firstChildMenu.Items.Count.Should().Be(0);
        firstChildTools.Owner.Should().BeSameAs(parentMenu);

        parent.ActivateChild(secondChild);

        GetItems(parentMenu).Should().Equal(secondChildFile, parentHelp);
        GetItems(firstChildMenu).Should().Equal(firstChildTools);
        firstChildTools.Owner.Should().BeSameAs(firstChildMenu);
        parentFile.Owner.Should().BeNull();

        parent.ActivateChild(firstChild);

        GetItems(parentMenu).Should().Equal(parentFile, firstChildTools, parentHelp);
        GetItems(secondChildMenu).Should().Equal(secondChildFile);
        parentFile.Owner.Should().BeSameAs(parentMenu);

        // Activating the already active child must not revert or merge its menu a second time.
        int parentItemAddedCount = 0;
        int parentItemRemovedCount = 0;
        parentMenu.ItemAdded += (sender, e) => parentItemAddedCount++;
        parentMenu.ItemRemoved += (sender, e) => parentItemRemovedCount++;

        parent.ActivateChild(firstChild);

        GetItems(parentMenu).Should().Equal(parentFile, firstChildTools, parentHelp);
        parentItemAddedCount.Should().Be(0);
        parentItemRemovedCount.Should().Be(0);

        firstChildTools.PerformClick();

        toolsClickCount.Should().Be(1);
        parentItemClickedCount.Should().Be(1);
        firstChildMenuItemClickedCount.Should().Be(0);

        parent.ActivateChild(null);

        GetItems(parentMenu).Should().Equal(parentFile, parentHelp);
        GetItems(firstChildMenu).Should().Equal(firstChildTools);
        GetItems(secondChildMenu).Should().Equal(secondChildFile);
        firstChildTools.Owner.Should().BeSameAs(firstChildMenu);

        // The whole activation sequence runs without creating any native window.
        parent.IsHandleCreated.Should().BeFalse();
        firstChild.IsHandleCreated.Should().BeFalse();
        secondChild.IsHandleCreated.Should().BeFalse();
        parentMenu.IsHandleCreated.Should().BeFalse();
    }

    [WinFormsFact]
    public void Form_ActivateMdiChild_NonMergeableChildStrips_LeaveParentMenuUnchanged()
    {
        // Child strips that opt out of merging, or are not menu strips, are not merged into the
        // parent's main menu when the child is activated.
        using MdiParentForm parent = new() { IsMdiContainer = true };
        using MenuStrip parentMenu = new();
        using ToolStripMenuItem parentFile = new("&File");
        parentMenu.Items.Add(parentFile);
        parent.Controls.Add(parentMenu);
        parent.MainMenuStrip = parentMenu;

        using Form child = new() { MdiParent = parent };
        using MenuStrip childMenu = new() { AllowMerge = false };
        using ToolStripMenuItem childMenuItem = new("&Tools");
        using ToolStrip childToolStrip = new();
        using ToolStripButton childButton = new("Button");
        childMenu.Items.Add(childMenuItem);
        childToolStrip.Items.Add(childButton);
        child.Controls.Add(childMenu);
        child.Controls.Add(childToolStrip);

        parent.ActivateChild(child);

        GetItems(parentMenu).Should().Equal(parentFile);
        GetItems(childMenu).Should().Equal(childMenuItem);
        GetItems(childToolStrip).Should().Equal(childButton);

        parent.ActivateChild(null);

        GetItems(parentMenu).Should().Equal(parentFile);
    }

    [WinFormsFact]
    public void Form_ActivateMdiChild_ParentWithoutMainMenuStrip_DoesNotMoveChildItems()
    {
        // Without a MainMenuStrip on the MDI parent there is no merge target, so the active
        // child's menu keeps its items, even if the parent has another menu strip.
        using MdiParentForm parent = new() { IsMdiContainer = true };
        using MenuStrip parentMenu = new();
        using ToolStripMenuItem parentFile = new("&File");
        parentMenu.Items.Add(parentFile);
        parent.Controls.Add(parentMenu);

        using Form child = new() { MdiParent = parent };
        using MenuStrip childMenu = new();
        using ToolStripMenuItem childTools = new("&Tools");
        childMenu.Items.Add(childTools);
        child.Controls.Add(childMenu);

        parent.ActivateChild(child);

        GetItems(parentMenu).Should().Equal(parentFile);
        GetItems(childMenu).Should().Equal(childTools);
        childTools.Owner.Should().BeSameAs(childMenu);
    }

    private static ToolStripItem[] GetItems(ToolStrip toolStrip) => [.. toolStrip.Items.Cast<ToolStripItem>()];

    private static ToolStripItem[] GetDropDownItems(ToolStripDropDownItem item)
        => [.. item.DropDownItems.Cast<ToolStripItem>()];

    /// <summary>
    ///  An MDI parent form that exposes MDI child activation without showing or focusing windows.
    /// </summary>
    private sealed class MdiParentForm : Form
    {
        public void ActivateChild(Form? child) => ActivateMdiChild(child);
    }
}
