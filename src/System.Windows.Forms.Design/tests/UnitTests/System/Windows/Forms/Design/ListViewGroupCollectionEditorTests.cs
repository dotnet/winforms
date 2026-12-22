// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using Moq;

namespace System.Windows.Forms.Design.Tests;

public class ListViewGroupCollectionEditorTests
{
    private readonly Mock<ListViewGroupCollectionEditor> _mockEditor;

    public ListViewGroupCollectionEditorTests() =>
        _mockEditor = new(typeof(ListViewGroup)) { CallBase = true };

    [Fact]
    public void Constructor_InitializesCollectionType()
    {
        Type expectedType = typeof(ListViewGroup);

        ListViewGroupCollectionEditor editor = new(expectedType);

        Type actualType = editor.TestAccessor.Dynamic.CollectionType;

        actualType.Should().Be(expectedType);
    }

    // Scenario: The real group editor exposes the current collection while requesting a service and clears it afterward.
    [WinFormsFact]
    public void EditValue_SetsAndResetsEditValue()
    {
        using ListView listView = new();
        Mock<ITypeDescriptorContext> mockContext = new();
        Mock<IServiceProvider> mockProvider = new();
        ListViewGroupCollectionEditor editor = new(typeof(ListViewGroupCollection));
        mockProvider
            .Setup(provider => provider.GetService(typeof(IWindowsFormsEditorService)))
            .Callback(() => Assert.Same(listView.Groups, (object?)editor.TestAccessor.Dynamic._editValue))
            .Returns((object?)null);

        object result = editor.EditValue(mockContext.Object, mockProvider.Object, listView.Groups);

        Assert.Same(listView.Groups, result);
        Assert.Null((object?)editor.TestAccessor.Dynamic._editValue);
    }

    [Fact]
    public void CreateInstance_CreatesListViewGroupWithUniqueName()
    {
        Mock<ListViewGroupCollection> mockCollection = new(new ListView());
        _mockEditor.Object.TestAccessor.Dynamic._editValue = mockCollection.Object;

        ListViewGroup? result = _mockEditor.Object.TestAccessor.Dynamic.CreateInstance(typeof(ListViewGroup)) as ListViewGroup;

        result.Should().NotBeNull();
        result?.Name.Should().BeOfType<string>();
        result?.Name.Should().StartWith("ListViewGroup");
        result?.GetType().Should().Be(typeof(ListViewGroup));
    }
}
