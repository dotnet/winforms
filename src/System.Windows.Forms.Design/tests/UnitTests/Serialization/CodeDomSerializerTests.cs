// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.CodeDom;
using System.ComponentModel;
using System.ComponentModel.Design;
using System.ComponentModel.Design.Serialization;
using System.Drawing;
using System.Reflection;
using Moq;

namespace System.Windows.Forms.Design.Serialization.Tests;

public class CodeDomSerializerTests
{
    [StaTheory]
    [InlineData(typeof(ListViewItem), nameof(ListViewItem.ToolTipText))]
    [InlineData(typeof(ListViewGroup), nameof(ListViewGroup.Name))]
    [InlineData(typeof(TreeNode), nameof(TreeNode.ToolTipText))]
    [InlineData(typeof(DataGridViewCellStyle), nameof(DataGridViewCellStyle.Format))]
    public void CodeDomSerializer_IncompleteDescriptor_SerializesRemainingProperty(Type type, string propertyName)
    {
        // A constructor descriptor does not replace the separate assignment for a changed property.
        object original = type == typeof(ListViewItem) ? new ListViewItem("item", 2)
            : type == typeof(ListViewGroup) ? new ListViewGroup("header", HorizontalAlignment.Center)
            : type == typeof(TreeNode) ? new TreeNode("node", 2, 3)
            : new DataGridViewCellStyle();
        PropertyDescriptor property = TypeDescriptor.GetProperties(original)[propertyName];
        property.SetValue(original, "configured");
        CodeDomSerializer serializer = new();
        DesignerSerializationManager writeManager = new();
        CodeStatementCollection statements;
        using (writeManager.CreateSession())
        {
            Assert.NotNull(((IDesignerSerializationManager)writeManager).GetSerializer(type, typeof(CodeDomSerializer)));
            statements = Assert.IsType<CodeStatementCollection>(serializer.Serialize(writeManager, original));
            Assert.Empty(writeManager.Errors);
        }

        Assert.Contains(statements.Cast<CodeStatement>(), statement =>
            statement is CodeAssignStatement { Left: CodePropertyReferenceExpression propertyReference }
                && propertyReference.PropertyName == propertyName);
        var declaration = Assert.Single(statements.Cast<CodeStatement>().OfType<CodeVariableDeclarationStatement>());
        var creation = Assert.IsType<CodeObjectCreateExpression>(declaration.InitExpression);
        Assert.Equal(type.FullName, creation.CreateType.BaseType);
        Assert.Equal(type == typeof(DataGridViewCellStyle) ? 0 : type == typeof(TreeNode) ? 3 : 2, creation.Parameters.Count);

        DesignerSerializationManager readManager = new WinFormsSerializationManager();
        using (readManager.CreateSession())
        {
            object restored = serializer.Deserialize(readManager, statements);
            Assert.IsType(type, restored);
            Assert.Empty(readManager.Errors);
            Assert.Equal("configured", property.GetValue(restored));
            switch (restored)
            {
                case ListViewItem item:
                    Assert.Equal("item", item.Text);
                    Assert.Equal(2, item.ImageIndex);
                    break;
                case ListViewGroup group:
                    Assert.Equal("header", group.Header);
                    Assert.Equal(HorizontalAlignment.Center, group.HeaderAlignment);
                    break;
                case TreeNode node:
                    Assert.Equal("node", node.Text);
                    Assert.Equal(2, node.ImageIndex);
                    Assert.Equal(3, node.SelectedImageIndex);
                    break;
            }

            (restored as IDisposable)?.Dispose();
        }

        (original as IDisposable)?.Dispose();
    }

    [StaTheory]
    [InlineData(2, -1, nameof(TreeNode.ImageIndex))]
    [InlineData(-1, 3, nameof(TreeNode.SelectedImageIndex))]
    public void CodeDomSerializer_TreeNodeWithOneImageIndex_SerializesOmittedIndex(int imageIndex, int selectedImageIndex, string propertyName)
    {
        // The text-only constructor omits an individual image index, so the designer must assign it.
        TreeNode original = new("node") { ImageIndex = imageIndex, SelectedImageIndex = selectedImageIndex };
        CodeDomSerializer serializer = new();
        DesignerSerializationManager writeManager = new();
        CodeStatementCollection statements;
        using (writeManager.CreateSession())
        {
            Assert.NotNull(((IDesignerSerializationManager)writeManager).GetSerializer(typeof(TreeNode), typeof(CodeDomSerializer)));
            statements = Assert.IsType<CodeStatementCollection>(serializer.Serialize(writeManager, original));
            Assert.Empty(writeManager.Errors);
        }

        var declaration = Assert.Single(statements.Cast<CodeStatement>().OfType<CodeVariableDeclarationStatement>());
        var creation = Assert.IsType<CodeObjectCreateExpression>(declaration.InitExpression);
        Assert.Single(creation.Parameters.Cast<CodeExpression>());
        Assert.Contains(statements.Cast<CodeStatement>(), statement =>
            statement is CodeAssignStatement { Left: CodePropertyReferenceExpression propertyReference }
                && propertyReference.PropertyName == propertyName);

        DesignerSerializationManager readManager = new WinFormsSerializationManager();
        using (readManager.CreateSession())
        {
            var restored = Assert.IsType<TreeNode>(serializer.Deserialize(readManager, statements));
            Assert.Empty(readManager.Errors);
            Assert.Equal("node", restored.Text);
            Assert.Equal(imageIndex, restored.ImageIndex);
            Assert.Equal(selectedImageIndex, restored.SelectedImageIndex);
        }
    }

    [StaFact]
    public void CodeDomSerializer_ColumnHeader_UsesComponentSerializer()
    {
        // The component serializer emits both the image constructor and the changed text.
        using ColumnHeader original = new(2) { Text = "heading" };
        DesignerSerializationManager writeManager = new();
        CodeStatementCollection statements;
        using (writeManager.CreateSession())
        {
            IDesignerSerializationManager manager = writeManager;
            manager.SetName(original, "column");
            var serializer = Assert.IsAssignableFrom<CodeDomSerializer>(manager.GetSerializer(typeof(ColumnHeader), typeof(CodeDomSerializer)));
            Assert.IsType<ComponentCodeDomSerializer>(serializer);
            statements = Assert.IsType<CodeStatementCollection>(serializer.Serialize(manager, original));
            Assert.Empty(writeManager.Errors);
        }

        var creation = Assert.Single(statements.Cast<CodeStatement>().OfType<CodeAssignStatement>(),
            statement => statement.Right is CodeObjectCreateExpression).Right;
        var constructor = Assert.IsType<CodeObjectCreateExpression>(creation);
        Assert.Equal(typeof(ColumnHeader).FullName, constructor.CreateType.BaseType);
        Assert.Equal(2, Assert.IsType<CodePrimitiveExpression>(Assert.Single(constructor.Parameters.Cast<CodeExpression>())).Value);
        Assert.Contains(statements.Cast<CodeStatement>(), statement =>
            statement is CodeAssignStatement { Left: CodePropertyReferenceExpression propertyReference }
                && propertyReference.PropertyName == nameof(ColumnHeader.Text));

        DesignerSerializationManager readManager = new WinFormsSerializationManager();
        using (readManager.CreateSession())
        {
            var serializer = Assert.IsAssignableFrom<CodeDomSerializer>(
                ((IDesignerSerializationManager)readManager).GetSerializer(typeof(ColumnHeader), typeof(CodeDomSerializer)));
            using var restored = Assert.IsType<ColumnHeader>(serializer.Deserialize(readManager, statements));
            Assert.Empty(readManager.Errors);
            Assert.Equal(2, restored.ImageIndex);
            Assert.Equal("heading", restored.Text);
        }
    }

    [StaFact]
    public void CodeDomSerializer_ListViewItemWithStyledSubitem_ReconstructsDistinctSubitem()
    {
        // A nested styled subitem is rebuilt from its constructor arguments.
        using Font font = new(FontFamily.GenericSansSerif, 9);
        var first = new ListViewItem.ListViewSubItem(null, "first");
        var second = new ListViewItem.ListViewSubItem(null, "second", Color.Red, Color.Blue, font);
        ListViewItem original = new([first, second], "key") { ToolTipText = "tip" };
        CodeDomSerializer serializer = new();
        DesignerSerializationManager writeManager = new();
        CodeStatementCollection statements;
        using (writeManager.CreateSession())
        {
            Assert.NotNull(((IDesignerSerializationManager)writeManager).GetSerializer(typeof(ListViewItem), typeof(CodeDomSerializer)));
            statements = Assert.IsType<CodeStatementCollection>(serializer.Serialize(writeManager, original));
            Assert.Empty(writeManager.Errors);
        }

        DesignerSerializationManager readManager = new WinFormsSerializationManager();
        using (readManager.CreateSession())
        {
            var restored = Assert.IsType<ListViewItem>(serializer.Deserialize(readManager, statements));
            Assert.Empty(readManager.Errors);
            Assert.Equal("key", restored.ImageKey);
            Assert.Equal("tip", restored.ToolTipText);
            Assert.Equal("second", restored.SubItems[1].Text);
            Assert.Equal(Color.Red, restored.SubItems[1].ForeColor);
            Assert.Equal(Color.Blue, restored.SubItems[1].BackColor);
            var subitem = restored.SubItems[1];
            const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
            Assert.True((bool)typeof(ListViewItem.ListViewSubItem).GetProperty("CustomStyle", Flags).GetValue(subitem));
            Assert.True((bool)typeof(ListViewItem.ListViewSubItem).GetProperty("CustomFont", Flags).GetValue(subitem));
            using Font restoredFont = restored.SubItems[1].Font;
            Assert.Equal(font.Name, restoredFont.Name);
            Assert.Equal(font.Size, restoredFont.Size);
            Assert.Equal(font.Style, restoredFont.Style);
            Assert.Equal(font.Unit, restoredFont.Unit);
            Assert.Equal(font.GdiCharSet, restoredFont.GdiCharSet);
            Assert.Equal(font.GdiVerticalFont, restoredFont.GdiVerticalFont);
        }
    }

    /// <summary>
    ///  Resolves WinForms types named by the generated constructor expressions.
    /// </summary>
    private sealed class WinFormsSerializationManager : DesignerSerializationManager
    {
        protected override Type GetType(string typeName)
            => typeof(ListViewItem).Assembly.GetType(typeName) ?? typeof(Font).Assembly.GetType(typeName) ?? base.GetType(typeName);
    }

    [Fact]
    public void CodeDomSerializer_Constructor()
    {
        CodeDomSerializer underTest = new();
        Assert.NotNull(underTest);
    }

    [Fact]
    public void CodeDomSerializer_Deserialize_GenericTypeRef()
    {
        CodeDomSerializer underTest = new();
        Type type = typeof(List<int?>);
        CodeTypeOfExpression expression = new(new CodeTypeReference(type));

        Mock<IDesignerSerializationManager> mockManager = new(MockBehavior.Strict);
        mockManager
            .Setup(s => s.GetService(typeof(TypeDescriptionProviderService)))
            .Returns(null);
        mockManager
            .Setup(s => s.GetType("System.Int32"))
            .Returns(typeof(int));
        mockManager
            .Setup(s => s.GetType($"System.Collections.Generic.List`1[[System.Nullable`1[[{typeof(int).AssemblyQualifiedName}]]]]"))
            .Returns(type);

        object result = underTest.Deserialize(mockManager.Object, expression);
        Assert.Equal(type, result);
    }
}
