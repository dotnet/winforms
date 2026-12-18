// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Windows.Forms.Design;
using Moq;

namespace System.ComponentModel.Design.Tests;

/// <summary>
///  Tests how accepted and canceled edits affect an array property.
/// </summary>
public class ArrayEditorReplacementTests
{
    [WinFormsTheory]
    [InlineData(DialogResult.OK, false)]
    [InlineData(DialogResult.OK, true)]
    [InlineData(DialogResult.Cancel, false)]
    public void ArrayEditor_EditValue_ReturnsReplacementOnlyWhenAccepted(DialogResult dialogResult, bool clearItems)
    {
        // Accept changed or cleared items as a new string array; cancel keeps the original array.
        string[] original = ["original", "second"];
        string[] replacement = clearItems ? [] : ["second", "edited"];
        Mock<ITypeDescriptorContext> context = new();
        context.Setup(c => c.OnComponentChanging()).Returns(true);
        string[]? pending = null;
        Mock<IWindowsFormsEditorService> editorService = new(MockBehavior.Strict);
        editorService.Setup(s => s.ShowDialog(It.IsAny<Form>())).Returns((Form dialog) =>
        {
            pending = TestArrayEditor.StageReplacement(dialog, original, replacement);
            Assert.NotSame(original, pending);
            Assert.NotSame(replacement, pending);
            Assert.Equal(replacement, pending);
            Assert.False(dialog.IsHandleCreated);

            return dialogResult;
        });

        Mock<IServiceProvider> provider = new();
        provider.Setup(p => p.GetService(typeof(IWindowsFormsEditorService))).Returns(editorService.Object);
        TestArrayEditor editor = new();

        var result = Assert.IsType<string[]>(editor.EditValue(context.Object, provider.Object, original));

        editorService.Verify(s => s.ShowDialog(It.IsAny<Form>()), Times.Once());
        Assert.Equal(["original", "second"], original);
        if (dialogResult == DialogResult.OK)
        {
            Assert.Same(pending, result);
        }
        else
        {
            Assert.Same(original, result);
        }
    }

    /// <summary>
    ///  Supplies a non-shown form without changing how array items are replaced.
    /// </summary>
    private sealed class TestArrayEditor() : ArrayEditor(typeof(string[]))
    {
        /// <inheritdoc/>
        protected override CollectionForm CreateCollectionForm() => new NonShowingCollectionForm(this);

        public static string[] StageReplacement(Form dialog, string[] original, string[] replacement)
        {
            var form = Assert.IsType<NonShowingCollectionForm>(dialog);
            Assert.Same(original, form.EditValue);
            form.ReplaceItems(replacement);

            return Assert.IsType<string[]>(form.EditValue);
        }

        /// <summary>
        ///  Exposes the item editing hook without opening a dialog.
        /// </summary>
        private sealed class NonShowingCollectionForm(CollectionEditor editor) : CollectionForm(editor)
        {
            public void ReplaceItems(object[] items) => Items = items;

            /// <inheritdoc/>
            protected override void OnEditValueChanged()
            {
            }
        }
    }
}
