// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Globalization;
using System.Runtime.CompilerServices;
using Moq;

namespace System.ComponentModel.Design.Tests;

public class DesignerActionListTests
{
    public static IEnumerable<TheoryDataRow<IComponent>> Ctor_IComponent_TestDat()
    {
        yield return new(null);
        yield return new(new Component());
    }

    [Theory]
    [MemberData(nameof(Ctor_IComponent_TestDat))]
    public void DesignerActionList_Ctor_IComponent(IComponent component)
    {
        DesignerActionList list = new(component);
        Assert.Equal(component, list.Component);
        Assert.False(list.AutoShow);
    }

    [Theory]
    [BoolData]
    public void DesignerActionList_AutoShow_Set_GetReturnsExpected(bool value)
    {
        DesignerActionList list = new(new Component())
        {
            AutoShow = value
        };
        Assert.Equal(value, list.AutoShow);

        // Set same.
        list.AutoShow = value;
        Assert.Equal(value, list.AutoShow);
    }

    public static IEnumerable<TheoryDataRow<Component, object>> GetService_TestData()
    {
        yield return new(null, null);
        yield return new(new Component(), null);

        object o = new();
        Mock<ISite> mockSite = new(MockBehavior.Strict);
        mockSite
            .Setup(s => s.GetService(typeof(int)))
            .Returns(o);
        mockSite
            .Setup(s => s.Container)
            .Returns((IContainer)null);
        yield return new(new Component { Site = mockSite.Object }, o);
    }

    [Theory]
    [MemberData(nameof(GetService_TestData))]
    public void DesignerActionList_GetService_Invoke_ReturnsExpected(Component component, object expected)
    {
        DesignerActionList list = new(component);
        Assert.Equal(expected, list.GetService(typeof(int)));
    }

    [Fact]
    public void DesignerActionList_GetService_UsesCurrentComponentSite()
    {
        // Scenario: the list does not cache the site; each lookup routes the requested type
        // through whatever site the component has at call time, including after it is unsited.
        object firstService = new();
        object secondService = new();

        Mock<ISite> firstSite = new(MockBehavior.Strict);
        firstSite.Setup(s => s.Container).Returns((IContainer)null);
        firstSite.Setup(s => s.GetService(typeof(IDesignerHost))).Returns(firstService);

        Mock<ISite> secondSite = new(MockBehavior.Strict);
        secondSite.Setup(s => s.Container).Returns((IContainer)null);
        secondSite.Setup(s => s.GetService(typeof(IDesignerHost))).Returns(secondService);
        secondSite.Setup(s => s.GetService(typeof(ISelectionService))).Returns((object)null);

        using Component component = new() { Site = firstSite.Object };
        DesignerActionList list = new(component);
        Assert.Same(firstService, list.GetService(typeof(IDesignerHost)));

        component.Site = secondSite.Object;
        Assert.Same(secondService, list.GetService(typeof(IDesignerHost)));
        Assert.Null(list.GetService(typeof(ISelectionService)));
        firstSite.Verify(s => s.GetService(typeof(IDesignerHost)), Times.Once());
        secondSite.Verify(s => s.GetService(typeof(IDesignerHost)), Times.Once());
        secondSite.Verify(s => s.GetService(typeof(ISelectionService)), Times.Once());

        component.Site = null;
        Assert.Null(list.GetService(typeof(IDesignerHost)));
    }

    [Fact]
    public void DesignerActionList_GetSortedActionItems_DerivedChain_ReflectsOnlyMostDerivedMembers()
    {
        // Scenario: members are reflected from the runtime type's own declarations only, so
        // public members inherited from an intermediate list type are not offered again.
        DesignerActionItemCollection baseItems = new IntermediateDesignerActionList().GetSortedActionItems();
        Assert.Equal<string>(["InheritedMethod", "InheritedProperty"], baseItems.Cast<DesignerActionItem>().Select(GetMemberName));

        DesignerActionItemCollection derivedItems = new MostDerivedDesignerActionList().GetSortedActionItems();
        Assert.Equal(2, derivedItems.Count);
        Assert.Equal("DerivedMethod", Assert.IsType<DesignerActionMethodItem>(derivedItems[0]).MemberName);
        Assert.Equal("DerivedProperty", Assert.IsType<DesignerActionPropertyItem>(derivedItems[1]).MemberName);
    }

    [Fact]
    public void DesignerActionList_GetSortedActionItems_SortsMethodsByNameAndPropertiesByDisplayName()
    {
        // Scenario: methods are ordered by member name while properties are ordered by display
        // name; distinct display names prove which key is used and metadata stays attached.
        // The default string comparer is culture-sensitive, so pin a culture with ordinary Latin ordering.
        using ThreadCultureChange culture = new(CultureInfo.InvariantCulture);
        DesignerActionItemCollection items = new OrderingDesignerActionList().GetSortedActionItems();

        Assert.Equal(4, items.Count);

        DesignerActionPropertyItem first = Assert.IsType<DesignerActionPropertyItem>(items[0]);
        Assert.Equal("ZuluProperty", first.MemberName);
        Assert.Equal("Bravo property", first.DisplayName);
        Assert.Equal("Zulu category", first.Category);
        Assert.Equal("Zulu property description", first.Description);

        DesignerActionMethodItem second = Assert.IsType<DesignerActionMethodItem>(items[1]);
        Assert.Equal("MikeMethod", second.MemberName);
        Assert.Equal("MikeMethod", second.DisplayName);
        Assert.Equal("Mike category", second.Category);
        Assert.Equal("Mike method description", second.Description);

        DesignerActionPropertyItem third = Assert.IsType<DesignerActionPropertyItem>(items[2]);
        Assert.Equal("AlphaProperty", third.MemberName);
        Assert.Equal("Yankee property", third.DisplayName);
        Assert.Equal("Alpha category", third.Category);
        Assert.Equal("Alpha property description", third.Description);

        DesignerActionMethodItem fourth = Assert.IsType<DesignerActionMethodItem>(items[3]);
        Assert.Equal("ZuluMethod", fourth.MemberName);
        Assert.Equal("Alpha method", fourth.DisplayName);
        Assert.Equal("Zulu category", fourth.Category);
        Assert.Equal("Zulu method description", fourth.Description);
    }

    [Fact]
    public void DesignerActionList_GetSortedActionItems_PropertyDisplayNameMatchingMethodName_Throws()
    {
        // Scenario: methods and properties share one sort-key space, so a property whose display
        // name equals a method's member name is a duplicate key and enumeration fails.
        CollidingDesignerActionList list = new();
        Assert.Throws<ArgumentException>(() => list.GetSortedActionItems());
    }

    [Fact]
    public void DesignerActionList_GetSortedActionItems_MethodItem_InvokesMethodOnOriginatingList()
    {
        // Scenario: a reflected method item is bound to the list that produced it and is not
        // published as a designer verb by default.
        MostDerivedDesignerActionList list = new();
        DesignerActionMethodItem item = Assert.IsType<DesignerActionMethodItem>(list.GetSortedActionItems()[0]);

        Assert.False(item.IncludeAsDesignerVerb);
        Assert.Equal(0, list.DerivedMethodCallCount);

        item.Invoke();

        Assert.Equal(1, list.DerivedMethodCallCount);
    }

    [Theory]
    [BoolData]
    public void DesignerActionList_AutoShow_IndependentOfItemEnumeration(bool initialAutoShow)
    {
        // Scenario: AutoShow is neither reflected as an action item nor changed by enumeration,
        // and toggling it does not change which items are enumerated.
        MostDerivedDesignerActionList list = new() { AutoShow = initialAutoShow };

        string[] before = [.. list.GetSortedActionItems().Cast<DesignerActionItem>().Select(GetMemberName)];
        Assert.Equal(initialAutoShow, list.AutoShow);
        Assert.DoesNotContain(nameof(DesignerActionList.AutoShow), before);

        list.AutoShow = !initialAutoShow;
        string[] after = [.. list.GetSortedActionItems().Cast<DesignerActionItem>().Select(GetMemberName)];

        Assert.Equal(!initialAutoShow, list.AutoShow);
        Assert.Equal<string>(["DerivedMethod", "DerivedProperty"], before);
        Assert.Equal(before, after);
    }

    [Fact]
    public void DesignerActionList_GetSortedActionItems_CustomClass_ReturnsExpected()
    {
        SubDesignerActionList list = new();
        DesignerActionItemCollection items = list.GetSortedActionItems();
        Assert.Equal(8, items.Count);

        DesignerActionMethodItem item1 = Assert.IsType<DesignerActionMethodItem>(items[0]);
        Assert.Equal("AnnotatedMethod", item1.MemberName);
        Assert.Equal("DisplayName", item1.DisplayName);
        Assert.Equal("Description", item1.Description);
        Assert.Equal("Category", item1.Category);

        DesignerActionPropertyItem item2 = Assert.IsType<DesignerActionPropertyItem>(items[1]);
        Assert.Equal("AnnotatedProperty", item2.MemberName);
        Assert.Equal("DisplayName", item2.DisplayName);
        Assert.Equal("Description", item2.Description);
        Assert.Equal("Category", item2.Category);

        DesignerActionMethodItem item3 = Assert.IsType<DesignerActionMethodItem>(items[2]);
        Assert.Equal("EmptyAnnotatedMethod", item3.MemberName);
        Assert.Equal("EmptyAnnotatedMethod", item3.DisplayName);
        Assert.Empty(item3.Description);
        Assert.Empty(item3.Category);

        DesignerActionPropertyItem item4 = Assert.IsType<DesignerActionPropertyItem>(items[3]);
        Assert.Equal("EmptyAnnotatedProperty", item4.MemberName);
        Assert.Equal("EmptyAnnotatedProperty", item4.DisplayName);
        Assert.Empty(item4.Description);
        Assert.Empty(item4.Category);

        DesignerActionMethodItem item5 = Assert.IsType<DesignerActionMethodItem>(items[4]);
        Assert.Equal("NullAnnotatedMethod", item5.MemberName);
        Assert.Equal("NullAnnotatedMethod", item5.DisplayName);
        Assert.Null(item5.Description);
        Assert.Null(item5.Category);

        DesignerActionPropertyItem item6 = Assert.IsType<DesignerActionPropertyItem>(items[5]);
        Assert.Equal("NullAnnotatedProperty", item6.MemberName);
        Assert.Equal("NullAnnotatedProperty", item6.DisplayName);
        Assert.Null(item6.Description);
        Assert.Null(item6.Category);

        DesignerActionMethodItem item7 = Assert.IsType<DesignerActionMethodItem>(items[6]);
        Assert.Equal("PublicMethod", item7.MemberName);
        Assert.Equal("PublicMethod", item7.DisplayName);
        Assert.Empty(item7.Description);
        Assert.Empty(item7.Category);

        DesignerActionPropertyItem item8 = Assert.IsType<DesignerActionPropertyItem>(items[7]);
        Assert.Equal("PublicProperty", item8.MemberName);
        Assert.Equal("PublicProperty", item8.DisplayName);
        Assert.Empty(item8.Description);
        Assert.Empty(item8.Category);
    }

    [Fact]
    public void DesignerActionList_GetSortedActionItems_BaseClass_ReturnsEmpty()
    {
        DesignerActionList list = new(null);
        DesignerActionItemCollection items = list.GetSortedActionItems();
        Assert.Empty(items);
    }

    private class SubDesignerActionList : DesignerActionList
    {
        public SubDesignerActionList() : base(null)
        {
        }

        public void PublicMethod()
        {
        }

        [Description("Description")]
        [DisplayName("DisplayName")]
        [Category("Category")]
        public void AnnotatedMethod()
        {
        }

        [Description("")]
        [DisplayName("")]
        [Category("")]
        public void EmptyAnnotatedMethod()
        {
        }

        [Description(null)]
        [DisplayName(null)]
        [Category(null)]
        public void NullAnnotatedMethod()
        {
        }

#pragma warning disable IDE0051 // Remove unused private members
#pragma warning disable IDE0060 // Remove unused parameter
        private void PrivateMethod()
        {
        }

        public void MethodWithParameters(object o)
        {
        }

        [SpecialName]
        public void MethodWithSpecialName()
        {
        }

        public static void StaticMethod()
        {
        }

        public int PublicProperty { get; set; }

        [Description("Description")]
        [DisplayName("DisplayName")]
        [Category("Category")]
        public int AnnotatedProperty { get; set; }

        [Description("")]
        [DisplayName("")]
        [Category("")]
        public int EmptyAnnotatedProperty { get; set; }

        [Description(null)]
        [DisplayName(null)]
        [Category(null)]
        public int NullAnnotatedProperty { get; set; }

        private int PrivateProperty { get; set; }

        public static int StaticProperty { get; set; }

#pragma warning restore IDE0051
#pragma warning restore IDE0060
    }

    private static string GetMemberName(DesignerActionItem item) => item switch
    {
        DesignerActionMethodItem methodItem => methodItem.MemberName,
        DesignerActionPropertyItem propertyItem => propertyItem.MemberName,
        _ => throw new InvalidOperationException($"Unexpected item type {item.GetType()}.")
    };

    private class IntermediateDesignerActionList : DesignerActionList
    {
        public IntermediateDesignerActionList() : base(null)
        {
        }

        public void InheritedMethod()
        {
        }

        public int InheritedProperty { get; set; }
    }

    private class MostDerivedDesignerActionList : IntermediateDesignerActionList
    {
        // Internal so the counter itself is not reflected as an action item.
        internal int DerivedMethodCallCount { get; private set; }

        public void DerivedMethod() => DerivedMethodCallCount++;

        public int DerivedProperty { get; set; }
    }

    private class OrderingDesignerActionList : DesignerActionList
    {
        public OrderingDesignerActionList() : base(null)
        {
        }

        [DisplayName("Alpha method")]
        [Category("Zulu category")]
        [Description("Zulu method description")]
        public void ZuluMethod()
        {
        }

        [Category("Mike category")]
        [Description("Mike method description")]
        public void MikeMethod()
        {
        }

        [DisplayName("Yankee property")]
        [Category("Alpha category")]
        [Description("Alpha property description")]
        public int AlphaProperty { get; set; }

        [DisplayName("Bravo property")]
        [Category("Zulu category")]
        [Description("Zulu property description")]
        public int ZuluProperty { get; set; }
    }

    private class CollidingDesignerActionList : DesignerActionList
    {
        public CollidingDesignerActionList() : base(null)
        {
        }

        public void Refresh()
        {
        }

        [DisplayName("Refresh")]
        public int RefreshInterval { get; set; }
    }
}
