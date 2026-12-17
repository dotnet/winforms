// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Drawing.Design;
using System.Reflection;
using System.Windows.Forms.Design;
using System.Windows.Forms.TestUtilities;
using Moq;
using Windows.Win32;
using Windows.Win32.UI.WindowsAndMessaging;

namespace System.ComponentModel.Design.Tests;

public class ObjectSelectorEditorTests
{
    [Fact]
    public void ObjectSelectorEditor_Ctor_Default()
    {
        SubObjectSelectorEditor editor = new();
        Assert.False(editor.IsDropDownResizable);
        Assert.False(editor.SubObjectSelector);
    }

    [Theory]
    [BoolData]
    public void ObjectSelectorEditor_Ctor_Bool(bool subObjectSelector)
    {
        SubObjectSelectorEditor editor = new(subObjectSelector);
        Assert.False(editor.IsDropDownResizable);
        Assert.Equal(subObjectSelector, editor.SubObjectSelector);
    }

    public static IEnumerable<TheoryDataRow<object>> EditValue_TestData()
    {
        yield return new(null);
        yield return new("value");
        yield return new(new object());
    }

    [Theory]
    [MemberData(nameof(EditValue_TestData))]
    public void ObjectSelectorEditor_EditValue_ValidProvider_ReturnsValue(object value)
    {
        SubObjectSelectorEditor editor = new();
        Mock<IWindowsFormsEditorService> mockEditorService = new(MockBehavior.Strict);
        Mock<IServiceProvider> mockServiceProvider = new(MockBehavior.Strict);
        mockServiceProvider
            .Setup(p => p.GetService(typeof(IWindowsFormsEditorService)))
            .Returns(mockEditorService.Object)
            .Verifiable();
        mockEditorService
            .Setup(e => e.DropDownControl(It.IsAny<Control>()))
            .Verifiable();
        Assert.Same(value, editor.EditValue(null, mockServiceProvider.Object, value));
        mockServiceProvider.Verify(p => p.GetService(typeof(IWindowsFormsEditorService)), Times.Once());
        mockEditorService.Verify(e => e.DropDownControl(It.IsAny<Control>()), Times.Once());

        // Edit again.
        Assert.Same(value, editor.EditValue(null, mockServiceProvider.Object, value));
        mockServiceProvider.Verify(p => p.GetService(typeof(IWindowsFormsEditorService)), Times.Exactly(2));
        mockServiceProvider.Verify(p => p.GetService(typeof(IWindowsFormsEditorService)), Times.Exactly(2));
    }

    [Theory]
    [CommonMemberData(typeof(CommonTestHelperEx), nameof(CommonTestHelperEx.GetEditValueInvalidProviderTestData))]
    public void ObjectSelectorEditor_EditValue_InvalidProvider_ReturnsValue(IServiceProvider provider, object value)
    {
        SubObjectSelectorEditor editor = new();
        Assert.Same(value, editor.EditValue(null, provider, value));
    }

    [Theory]
    [CommonMemberData(typeof(CommonTestHelperEx), nameof(CommonTestHelperEx.GetITypeDescriptorContextTestData))]
    public void ObjectSelectorEditor_GetEditStyle_Invoke_ReturnsDropDown(ITypeDescriptorContext context)
    {
        SubObjectSelectorEditor editor = new();
        Assert.Equal(UITypeEditorEditStyle.DropDown, editor.GetEditStyle(context));
    }

    [Theory]
    [CommonMemberData(typeof(CommonTestHelperEx), nameof(CommonTestHelperEx.GetITypeDescriptorContextTestData))]
    public void ObjectSelectorEditor_GetPaintValueSupported_Invoke_ReturnsFalse(ITypeDescriptorContext context)
    {
        SubObjectSelectorEditor editor = new();
        Assert.False(editor.GetPaintValueSupported(context));
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("value", false)]
    public void ObjectSelectorEditor_EqualsToValue_InvokeWithoutValue_ReturnsExpected(object value, bool expected)
    {
        SubObjectSelectorEditor editor = new();
        Assert.Equal(expected, editor.EqualsToValue(value));
    }

    [Fact]
    public void ObjectSelectorEditor_EqualsToValue_InvokeWithValue_ReturnsExpected()
    {
        SubObjectSelectorEditor editor = new();
        editor.SetValue("value");
        Assert.True(editor.EqualsToValue("value"));
        Assert.False(editor.EqualsToValue("other value"));
        Assert.False(editor.EqualsToValue(null));
    }

    [Fact]
    public void ObjectSelectorEditor_Selector()
    {
        ObjectSelectorEditor.Selector underTest = new(new SubObjectSelectorEditor());

        Assert.NotNull(underTest);
        underTest.AddNode("node", "value", null);
        Assert.Single(underTest.Nodes);
        Assert.True(underTest.SetSelection("value", null));
        Assert.False(underTest.SetSelection("other value", null));
        underTest.Clear();
        Assert.Empty(underTest.Nodes);
    }

    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ObjectSelectorEditor_EditValue_NestedSelectionAndEscape(bool subObjectSelector, bool escape)
    {
        // A nested selection is committed unless Escape restores the original value; either way the
        // editor's current value is settled before the dropdown is asked to close.
        object original = new();
        object replacement = new();
        HierarchicalEditor editor = new(subObjectSelector, original, replacement);
        Mock<IWindowsFormsEditorService> service = new(MockBehavior.Strict);
        Mock<IServiceProvider> provider = new(MockBehavior.Strict);
        provider.Setup(p => p.GetService(typeof(IWindowsFormsEditorService))).Returns(service.Object);
        List<object> valuesAtClose = [];
        service.Setup(s => s.CloseDropDown()).Callback(() => valuesAtClose.Add(editor.CurrentValue));
        ObjectSelectorEditor.Selector selector = null;
        service.Setup(s => s.DropDownControl(It.IsAny<Control>())).Callback<Control>(control =>
        {
            selector = Assert.IsType<ObjectSelectorEditor.Selector>(control);
            selector.Visible = false;
            Assert.False(selector.Visible);
            Assert.Equal(!subObjectSelector, selector.FullRowSelect);
            Assert.Equal(subObjectSelector, selector.ShowPlusMinus);
            Assert.Equal(subObjectSelector, selector.ShowRootLines);
            Assert.False(selector.ShowLines); // The editor applies its theme after construction.
            ObjectSelectorEditor.SelectorNode root = Assert.IsType<ObjectSelectorEditor.SelectorNode>(Assert.Single(selector.Nodes));
            ObjectSelectorEditor.SelectorNode child = Assert.IsType<ObjectSelectorEditor.SelectorNode>(Assert.Single(root.Nodes));
            Assert.Same(original, root.value);
            Assert.Same(replacement, child.value);
            Assert.Same(root, selector.SelectedNode);

            if (escape)
            {
                selector.SelectedNode = child;
                editor.SetValue(replacement);
                service.Verify(s => s.CloseDropDown(), Times.Never);
                KeyEventArgs key = new(Keys.Escape);
                typeof(ObjectSelectorEditor.Selector)
                    .GetMethod("OnKeyDown", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(selector, [key]);
                Assert.True(key.Handled);
                Assert.Same(original, editor.CurrentValue);
            }
            else
            {
                selector.clickSeen = true;
                selector.SelectedNode = child;
                Assert.Same(replacement, editor.CurrentValue);
            }
        });

        try
        {
            Assert.Same(escape ? original : replacement, editor.EditValue(null, provider.Object, original));
            service.Verify(s => s.DropDownControl(It.IsAny<Control>()), Times.Once);
            Assert.Same(escape ? original : replacement, Assert.Single(valuesAtClose));
        }
        finally
        {
            selector?.Dispose();
        }
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ObjectSelectorEditor_Selector_SetSelection_SearchesNestedValues(bool subObjectSelector)
    {
        // Both selector modes search nested values while keeping their own presentation settings.
        object value = new();
        using ObjectSelectorEditor.Selector selector = new(new SubObjectSelectorEditor(subObjectSelector)) { Visible = false };
        Assert.Equal(!subObjectSelector, selector.FullRowSelect);
        Assert.Equal(subObjectSelector, selector.ShowPlusMinus);
        Assert.Equal(subObjectSelector, selector.ShowLines);
        Assert.Equal(subObjectSelector, selector.ShowRootLines);
        ObjectSelectorEditor.SelectorNode first = selector.AddNode("first", new object(), null);
        selector.AddNode("other", new object(), first);
        ObjectSelectorEditor.SelectorNode root = selector.AddNode("root", new object(), null);
        ObjectSelectorEditor.SelectorNode child = selector.AddNode("child", value, root);

        Assert.False(selector.SetSelection(new object(), null));
        Assert.Null(selector.SelectedNode);
        Assert.False(first.IsExpanded);
        Assert.False(root.IsExpanded);
        Assert.True(selector.SetSelection(value, null));
        Assert.Same(child, selector.SelectedNode);
        Assert.True(root.IsExpanded);
        Assert.False(first.IsExpanded);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ObjectSelectorEditor_ApplyTreeViewThemeStyles_PreservesSelection(bool createHandleFirst)
    {
        // Theme presentation preserves data selected before or after creating the hidden tree's handle.
        object value = new();
        using TreeView tree = new() { ShowLines = true, HotTracking = false, Visible = false };
        ObjectSelectorEditor.SelectorNode node = new("node", value);
        tree.Nodes.Add(node);
        if (createHandleFirst)
        {
            _ = tree.Handle;
            uint initialStyles = (uint)PInvokeCore.GetWindowLong(tree, WINDOW_LONG_PTR_INDEX.GWL_STYLE);
            Assert.Equal(PInvoke.TVS_HASLINES, initialStyles & (PInvoke.TVS_HASLINES | PInvoke.TVS_TRACKSELECT));
        }

        tree.SelectedNode = node;
        Assert.Same(node, tree.SelectedNode);

        ObjectSelectorEditor.ApplyTreeViewThemeStyles(tree);

        Assert.True(tree.IsHandleCreated);
        Assert.True(tree.HotTracking);
        Assert.False(tree.ShowLines);
        uint styles = (uint)PInvokeCore.GetWindowLong(tree, WINDOW_LONG_PTR_INDEX.GWL_STYLE);
        Assert.Equal(PInvoke.TVS_TRACKSELECT, styles & (PInvoke.TVS_HASLINES | PInvoke.TVS_TRACKSELECT));
        Assert.Same(node, tree.SelectedNode);
        Assert.Same(value, node.value);
        Assert.Same(node, Assert.Single(tree.Nodes));
    }

    [Fact]
    public void ObjectSelectorEditor_ApplyTreeViewThemeStyles_Null_Throws()
    {
        // A missing tree is rejected before any theme operation.
        Assert.Throws<ArgumentNullException>("treeView", () => ObjectSelectorEditor.ApplyTreeViewThemeStyles(null));
    }

    private class HierarchicalEditor(bool subObjectSelector, object original, object replacement)
        : ObjectSelectorEditor(subObjectSelector)
    {
        public object CurrentValue => currValue;

        protected override void FillTreeWithData(Selector selector, ITypeDescriptorContext context, IServiceProvider provider)
        {
            selector.Clear();
            SelectorNode root = selector.AddNode("root", original, null);
            selector.AddNode("child", replacement, root);
        }
    }

    private class SubObjectSelectorEditor : ObjectSelectorEditor
    {
        public SubObjectSelectorEditor()
        {
        }

        public SubObjectSelectorEditor(bool subObjectSelector) : base(subObjectSelector)
        {
        }
    }
}
