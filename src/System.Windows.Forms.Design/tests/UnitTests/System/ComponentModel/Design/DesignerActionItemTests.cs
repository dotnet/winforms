// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Collections;
using System.Collections.Specialized;

namespace System.ComponentModel.Design.Tests;

public class DesignerActionItemTests
{
    // Mnemonic markers of the form "(&x)" are removed from the display name only; other
    // ampersand or parenthesized text, and the category and description, are kept as supplied.
    [Theory]
    [InlineData("displayName", "category", "description", "displayName")]
    [InlineData("displa(&a)yName", "cate(&a)gory", "descr(&a)iption", "displayName")]
    [InlineData("a(&b)c(&d)e", "category", "description", "ace")]
    [InlineData("a(&ab)c", "category", "description", "a(&ab)c")]
    [InlineData("a(&)c", "category", "description", "a(&)c")]
    [InlineData("a&bc", "category", "description", "a&bc")]
    [InlineData("a(& )c(&&)d", "category", "description", "acd")]
    [InlineData("a(&\n)c", "category", "description", "a(&\n)c")]
    [InlineData("", "", "", "")]
    [InlineData(null, null, null, null)]
    public void DesignerActionItem_Ctor_String_String_String(string displayName, string category, string description, string expectedDisplayName)
    {
        SubDesignerActionItem item = new(displayName, category, description);
        Assert.Equal(expectedDisplayName, item.DisplayName);
        Assert.Equal(category, item.Category);
        Assert.Equal(description, item.Description);
        Assert.False(item.AllowAssociate);
        Assert.Empty(item.Properties);
        Assert.Same(item.Properties, item.Properties);
        Assert.IsType<HybridDictionary>(item.Properties);
        Assert.True(item.ShowInSourceView);
    }

    [Theory]
    [BoolData]
    public void DesignerActionItem_AllowAssociate_Set_GetReturnsExpected(bool value)
    {
        SubDesignerActionItem item = new("displayName", "category", "description")
        {
            AllowAssociate = value
        };
        Assert.Equal(value, item.AllowAssociate);

        // Set same.
        item.AllowAssociate = value;
        Assert.Equal(value, item.AllowAssociate);
    }

    [Theory]
    [BoolData]
    public void DesignerActionItem_ShowInSourceView_Set_GetReturnsExpected(bool value)
    {
        SubDesignerActionItem item = new("displayName", "category", "description")
        {
            ShowInSourceView = value
        };
        Assert.Equal(value, item.ShowInSourceView);

        // Set same.
        item.ShowInSourceView = value;
        Assert.Equal(value, item.ShowInSourceView);
    }

    // A designer stores its own presentation hints in an item's property bag and toggles the
    // source-view and association flags. Every item kind must keep that bag per instance, and
    // none of these changes may alter the supplied display metadata or the kind-specific shape
    // (text and header items carry no description or member; property and method items do).
    [Theory]
    [InlineData("Text")]
    [InlineData("Header")]
    [InlineData("Property")]
    [InlineData("Method")]
    public void DesignerActionItem_Properties_ClientMetadata_RetainedIsolatedAndIndependentOfFlags(string kind)
    {
        DesignerActionItem item = CreateItem(kind);
        DesignerActionItem sibling = CreateItem(kind);
        string expectedDescription = kind is "Text" or "Header" ? null : "description";
        object marker = new();

        IDictionary properties = item.Properties;
        properties["Marker"] = marker;
        properties["Order"] = 3;
        properties["Empty"] = null;
        AssertRetained(expectedCount: 3);

        item.ShowInSourceView = false;
        AssertRetained(expectedCount: 3);

        item.AllowAssociate = true;
        AssertRetained(expectedCount: 3);

        Assert.NotSame(properties, sibling.Properties);
        Assert.Empty(sibling.Properties);
        Assert.True(sibling.ShowInSourceView);
        Assert.False(sibling.AllowAssociate);

        item.ShowInSourceView = true;
        AssertRetained(expectedCount: 3);

        item.AllowAssociate = false;
        AssertRetained(expectedCount: 3);

        properties.Remove("Order");
        AssertRetained(expectedCount: 2);
        Assert.False(item.Properties.Contains("Order"));

        void AssertRetained(int expectedCount)
        {
            Assert.Same(properties, item.Properties);
            Assert.Equal(expectedCount, item.Properties.Count);
            Assert.Same(marker, item.Properties["Marker"]);
            Assert.True(item.Properties.Contains("Empty"));
            Assert.Null(item.Properties["Empty"]);
            Assert.False(item.Properties.Contains("marker"));
            if (expectedCount == 3)
            {
                Assert.Equal(3, item.Properties["Order"]);
            }

            Assert.Equal("displayName", item.DisplayName);
            Assert.Equal("category", item.Category);
            Assert.Equal(expectedDescription, item.Description);

            switch (item)
            {
                case DesignerActionPropertyItem propertyItem:
                    Assert.Equal("memberName", propertyItem.MemberName);
                    break;
                case DesignerActionMethodItem methodItem:
                    Assert.Equal("memberName", methodItem.MemberName);
                    Assert.True(methodItem.IncludeAsDesignerVerb);
                    break;
                default:
                    Assert.IsAssignableFrom<DesignerActionTextItem>(item);
                    break;
            }
        }
    }

    // The source-view and association flags are separate switches; changing one must not
    // affect the other, whatever order they are assigned in.
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void DesignerActionItem_ShowInSourceViewAndAllowAssociate_SetIndependently(bool showInSourceView, bool allowAssociate)
    {
        SubDesignerActionItem item = new("displayName", "category", "description")
        {
            ShowInSourceView = showInSourceView,
            AllowAssociate = allowAssociate
        };
        Assert.Equal(showInSourceView, item.ShowInSourceView);
        Assert.Equal(allowAssociate, item.AllowAssociate);

        item.ShowInSourceView = !showInSourceView;
        Assert.Equal(!showInSourceView, item.ShowInSourceView);
        Assert.Equal(allowAssociate, item.AllowAssociate);

        item.AllowAssociate = !allowAssociate;
        Assert.Equal(!showInSourceView, item.ShowInSourceView);
        Assert.Equal(!allowAssociate, item.AllowAssociate);
    }

    private static DesignerActionItem CreateItem(string kind) => kind switch
    {
        "Text" => new DesignerActionTextItem("displa(&a)yName", "category"),
        "Header" => new DesignerActionHeaderItem("displa(&a)yName", "category"),
        "Property" => new DesignerActionPropertyItem("memberName", "displa(&a)yName", "category", "description"),
        "Method" => new DesignerActionMethodItem(actionList: null, "memberName", "displa(&a)yName", "category", "description", includeAsDesignerVerb: true),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    private class SubDesignerActionItem : DesignerActionItem
    {
        public SubDesignerActionItem(string displayName, string category, string description) : base(displayName, category, description)
        {
        }
    }
}
