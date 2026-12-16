// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Collections.Specialized;
using System.Reflection;

namespace System.ComponentModel.Design.Tests;

public class DesignerActionMethodItemTests
{
    public static IEnumerable<TheoryDataRow<DesignerActionList, string, string, string, string, bool, string>> Ctor_DesignerActionList_String_String_String_String_Bool_TestData()
    {
        yield return new(new DesignerActionList(null), "memberName", "displayName", "category", "description", false, "displayName");
        yield return new(new DesignerActionList(null), "member(&a)Name", "displa(&a)yName", "cate(&a)gory", "description", true, "displayName");
        yield return new(null, string.Empty, string.Empty, string.Empty, string.Empty, false, string.Empty);
        yield return new(null, null, null, null, null, false, null);
    }

    [Theory]
    [MemberData(nameof(Ctor_DesignerActionList_String_String_String_String_Bool_TestData))]
    public void DesignerActionMethodItem_Ctor_DesignerActionList_String_String_String_String_Bool(DesignerActionList actionList, string memberName, string displayName, string category, string description, bool includeAsDesignerVerb, string expectedDisplayName)
    {
        DesignerActionMethodItem item = new(actionList, memberName, displayName, category, description, includeAsDesignerVerb);
        Assert.Equal(memberName, item.MemberName);
        Assert.Equal(expectedDisplayName, item.DisplayName);
        Assert.Equal(category, item.Category);
        Assert.Equal(description, item.Description);
        Assert.Equal(includeAsDesignerVerb, item.IncludeAsDesignerVerb);
        Assert.False(item.AllowAssociate);
        Assert.Empty(item.Properties);
        Assert.Same(item.Properties, item.Properties);
        Assert.IsType<HybridDictionary>(item.Properties);
        Assert.True(item.ShowInSourceView);
        Assert.Null(item.RelatedComponent);
    }

    public static IEnumerable<TheoryDataRow<DesignerActionList, string, string, string, string, string>> Ctor_DesignerActionList_String_String_String_String_TestData()
    {
        yield return new(new DesignerActionList(null), "memberName", "displayName", "category", "description", "displayName");
        yield return new(new DesignerActionList(null), "member(&a)Name", "displa(&a)yName", "cate(&a)gory", "description", "displayName");
        yield return new(null, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty);
        yield return new(null, null, null, null, null, null);
    }

    [Theory]
    [MemberData(nameof(Ctor_DesignerActionList_String_String_String_String_TestData))]
    public void DesignerActionMethodItem_Ctor_DesignerActionList_String_String_String_String(DesignerActionList actionList, string memberName, string displayName, string category, string description, string expectedDisplayName)
    {
        DesignerActionMethodItem item = new(actionList, memberName, displayName, category, description);
        Assert.Equal(memberName, item.MemberName);
        Assert.Equal(expectedDisplayName, item.DisplayName);
        Assert.Equal(category, item.Category);
        Assert.Equal(description, item.Description);
        Assert.False(item.IncludeAsDesignerVerb);
        Assert.False(item.AllowAssociate);
        Assert.Empty(item.Properties);
        Assert.Same(item.Properties, item.Properties);
        Assert.IsType<HybridDictionary>(item.Properties);
        Assert.True(item.ShowInSourceView);
        Assert.Null(item.RelatedComponent);
    }

    public static IEnumerable<TheoryDataRow<DesignerActionList, string, string, string, bool, string>> Ctor_DesignerActionList_String_String_String_Bool_TestData()
    {
        yield return new(new DesignerActionList(null), "memberName", "displayName", "category", false, "displayName");
        yield return new(new DesignerActionList(null), "member(&a)Name", "displa(&a)yName", "cate(&a)gory", true, "displayName");
        yield return new(null, string.Empty, string.Empty, string.Empty, false, string.Empty);
        yield return new(null, null, null, null, false, null);
    }

    [Theory]
    [MemberData(nameof(Ctor_DesignerActionList_String_String_String_Bool_TestData))]
    public void DesignerActionMethodItem_Ctor_DesignerActionList_String_String_String_Bool(DesignerActionList actionList, string memberName, string displayName, string category, bool includeAsDesignerVerb, string expectedDisplayName)
    {
        DesignerActionMethodItem item = new(actionList, memberName, displayName, category, includeAsDesignerVerb);
        Assert.Equal(memberName, item.MemberName);
        Assert.Equal(expectedDisplayName, item.DisplayName);
        Assert.Equal(category, item.Category);
        Assert.Null(item.Description);
        Assert.Equal(includeAsDesignerVerb, item.IncludeAsDesignerVerb);
        Assert.False(item.AllowAssociate);
        Assert.Empty(item.Properties);
        Assert.Same(item.Properties, item.Properties);
        Assert.IsType<HybridDictionary>(item.Properties);
        Assert.True(item.ShowInSourceView);
        Assert.Null(item.RelatedComponent);
    }

    public static IEnumerable<TheoryDataRow<DesignerActionList, string, string, string, string>> Ctor_DesignerActionList_String_String_String_TestData()
    {
        yield return new(new DesignerActionList(null), "memberName", "displayName", "category", "displayName");
        yield return new(new DesignerActionList(null), "member(&a)Name", "displa(&a)yName", "cate(&a)gory", "displayName");
        yield return new(null, string.Empty, string.Empty, string.Empty, string.Empty);
        yield return new(null, null, null, null, null);
    }

    [Theory]
    [MemberData(nameof(Ctor_DesignerActionList_String_String_String_TestData))]
    public void DesignerActionMethodItem_Ctor_DesignerActionList_String_String_String(DesignerActionList actionList, string memberName, string displayName, string category, string expectedDisplayName)
    {
        DesignerActionMethodItem item = new(actionList, memberName, displayName, category);
        Assert.Equal(memberName, item.MemberName);
        Assert.Equal(expectedDisplayName, item.DisplayName);
        Assert.Equal(category, item.Category);
        Assert.Null(item.Description);
        Assert.False(item.IncludeAsDesignerVerb);
        Assert.False(item.AllowAssociate);
        Assert.Empty(item.Properties);
        Assert.Same(item.Properties, item.Properties);
        Assert.IsType<HybridDictionary>(item.Properties);
        Assert.True(item.ShowInSourceView);
        Assert.Null(item.RelatedComponent);
    }

    public static IEnumerable<TheoryDataRow<DesignerActionList, string, string, bool, string>> Ctor_DesignerActionList_String_String_Bool_TestData()
    {
        yield return new(new DesignerActionList(null), "memberName", "displayName", false, "displayName");
        yield return new(new DesignerActionList(null), "member(&a)Name", "displa(&a)yName", true, "displayName");
        yield return new(null, string.Empty, string.Empty, false, string.Empty);
        yield return new(null, null, null, false, null);
    }

    [Theory]
    [MemberData(nameof(Ctor_DesignerActionList_String_String_Bool_TestData))]
    public void DesignerActionMethodItem_Ctor_DesignerActionList_String_String_Bool(DesignerActionList actionList, string memberName, string displayName, bool includeAsDesignerVerb, string expectedDisplayName)
    {
        DesignerActionMethodItem item = new(actionList, memberName, displayName, includeAsDesignerVerb);
        Assert.Equal(memberName, item.MemberName);
        Assert.Equal(expectedDisplayName, item.DisplayName);
        Assert.Null(item.Category);
        Assert.Null(item.Description);
        Assert.Equal(includeAsDesignerVerb, item.IncludeAsDesignerVerb);
        Assert.False(item.AllowAssociate);
        Assert.Empty(item.Properties);
        Assert.Same(item.Properties, item.Properties);
        Assert.IsType<HybridDictionary>(item.Properties);
        Assert.True(item.ShowInSourceView);
        Assert.Null(item.RelatedComponent);
    }

    public static IEnumerable<TheoryDataRow<DesignerActionList, string, string, string>> Ctor_DesignerActionList_String_String_TestData()
    {
        yield return new(new DesignerActionList(null), "memberName", "displayName", "displayName");
        yield return new(new DesignerActionList(null), "member(&a)Name", "displa(&a)yName", "displayName");
        yield return new(null, string.Empty, string.Empty, string.Empty);
        yield return new(null, null, null, null);
    }

    [Theory]
    [MemberData(nameof(Ctor_DesignerActionList_String_String_TestData))]
    public void DesignerActionMethodItem_Ctor_DesignerActionList_String_String(DesignerActionList actionList, string memberName, string displayName, string expectedDisplayName)
    {
        DesignerActionMethodItem item = new(actionList, memberName, displayName);
        Assert.Equal(memberName, item.MemberName);
        Assert.Equal(expectedDisplayName, item.DisplayName);
        Assert.Null(item.Category);
        Assert.Null(item.Description);
        Assert.False(item.IncludeAsDesignerVerb);
        Assert.False(item.AllowAssociate);
        Assert.Empty(item.Properties);
        Assert.Same(item.Properties, item.Properties);
        Assert.IsType<HybridDictionary>(item.Properties);
        Assert.True(item.ShowInSourceView);
        Assert.Null(item.RelatedComponent);
    }

    public static IEnumerable<TheoryDataRow<IComponent>> RelatedComponent_Set_TestData()
    {
        yield return new(new Component());
        yield return new(null);
    }

    [Theory]
    [MemberData(nameof(RelatedComponent_Set_TestData))]
    public void DesignerActionMethodItem_RelatedComponent_Set_GetReturnsExpected(IComponent value)
    {
        DesignerActionMethodItem item = new(null, "memberName", "displayName", "category", "description")
        {
            RelatedComponent = value
        };
        Assert.Same(value, item.RelatedComponent);

        // Set same.
        item.RelatedComponent = value;
        Assert.Same(value, item.RelatedComponent);
    }

    [Theory]
    [InlineData(nameof(SubDesignerActionList.PublicMethod))]
    [InlineData("PrivateMethod")]
    public void Invoke_ValidMemberName_ReturnsExpected(string memberName)
    {
        SubDesignerActionList list = new();
        DesignerActionMethodItem item = new(list, memberName, "displayName", "category", "description");
        item.Invoke();
        Assert.Equal(memberName, list.CalledMethod);

        // Call again to test caching behavior.
        list.CalledMethod = null;
        item.Invoke();
        Assert.Equal(memberName, list.CalledMethod);
    }

    [Fact]
    public void Invoke_NullActionList_ThrowsInvalidOperationException()
    {
        // Without an action list there is nothing to resolve the member on, so the error names the missing method.
        DesignerActionMethodItem item = new(null, "memberName", "displayName", "category", "description");
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(item.Invoke);
        Assert.Equal(string.Format(SR.DesignerActionPanel_CouldNotFindMethod, "memberName"), exception.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("NoSuchMember")]
    [InlineData("publicMethod")]
    [InlineData(nameof(SubDesignerActionList.StaticMethod))]
    public void Invoke_NoSuchMemberName_ThrowsInvalidOperationException(string memberName)
    {
        // A missing member name fails before any lookup; a name that resolves to no instance method on the
        // action list, including an existing method named with different casing, reports which method could
        // not be found and nothing is called.
        SubDesignerActionList list = new();
        DesignerActionMethodItem item = new(list, memberName, "displayName", "category", "description");
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(item.Invoke);
        if (memberName is null)
        {
            Assert.Equal(new InvalidOperationException().Message, exception.Message);
        }
        else
        {
            Assert.Equal(string.Format(SR.DesignerActionPanel_CouldNotFindMethod, memberName), exception.Message);
        }

        Assert.Null(list.CalledMethod);
    }

    [Fact]
    public void Invoke_MemberWithParameters_ThrowsTargetParameterCountException()
    {
        SubDesignerActionList list = new();
        DesignerActionMethodItem item = new(list, nameof(SubDesignerActionList.MethodWithParameters), "displayName", "category", "description");
        Assert.Throws<TargetParameterCountException>(item.Invoke);
    }

    [Theory]
    [InlineData(nameof(BaseDesignerActionList.InheritedPublicMethod), nameof(BaseDesignerActionList.InheritedPublicMethod))]
    [InlineData("InheritedProtectedMethod", "InheritedProtectedMethod")]
    [InlineData(nameof(BaseDesignerActionList.VirtualMethod), nameof(DerivedDesignerActionList) + "." + nameof(BaseDesignerActionList.VirtualMethod))]
    public void Invoke_InheritedMember_ResolvesOnRuntimeActionListType(string memberName, string expectedCall)
    {
        // The method is looked up on the action list's runtime type, so public and protected methods declared
        // by a base list are found and a virtual method runs the derived override.
        DerivedDesignerActionList list = new();
        DesignerActionMethodItem item = new(list, memberName, "displayName");

        item.Invoke();

        Assert.Equal(expectedCall, Assert.Single(list.Calls));
    }

    [Fact]
    public void Invoke_PrivateMemberOfBaseActionList_ThrowsInvalidOperationException()
    {
        // Private methods are only found on the action list's own type, never on its base types.
        DerivedDesignerActionList list = new();
        DesignerActionMethodItem item = new(list, "BasePrivateMethod", "displayName");

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(item.Invoke);

        Assert.Equal(string.Format(SR.DesignerActionPanel_CouldNotFindMethod, "BasePrivateMethod"), exception.Message);
        Assert.Empty(list.Calls);
    }

    [Fact]
    public void Invoke_OverloadedMember_ThrowsAmbiguousMatchException()
    {
        // A member name shared by several overloads cannot be resolved to a single method, so nothing is invoked.
        DerivedDesignerActionList list = new();
        DesignerActionMethodItem item = new(list, nameof(DerivedDesignerActionList.Overloaded), "displayName");

        Assert.Throws<AmbiguousMatchException>(item.Invoke);
        Assert.Empty(list.Calls);
    }

    [Fact]
    public void Invoke_TargetThrows_WrapsExceptionAndInvokesAgainOnRetry()
    {
        // An exception from the action list's method is surfaced wrapped in TargetInvocationException,
        // and a later Invoke still calls the method again.
        DerivedDesignerActionList list = new();
        DesignerActionMethodItem item = new(list, nameof(DerivedDesignerActionList.ThrowingMethod), "displayName");

        TargetInvocationException first = Assert.Throws<TargetInvocationException>(item.Invoke);
        TargetInvocationException second = Assert.Throws<TargetInvocationException>(item.Invoke);

        Assert.Same(list.Failures[0], first.InnerException);
        Assert.Same(list.Failures[1], second.InnerException);
        Assert.Equal(2, list.Failures.Count);
    }

    [Fact]
    public void Invoke_OverriddenMemberName_ResolvesOverriddenName()
    {
        // A derived item that overrides MemberName is resolved by the overridden name, not the constructor argument.
        SubDesignerActionList list = new();
        OverriddenMemberNameItem item = new(list);

        item.Invoke();

        Assert.Equal(nameof(SubDesignerActionList.PublicMethod), list.CalledMethod);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Invoke_WithRelatedComponent_TargetsActionListAndKeepsVerbFlag(bool includeAsDesignerVerb)
    {
        // Setting or clearing a related component, even one exposing a method with the same name, neither
        // redirects invocation away from the action list nor changes the member name or the verb flag.
        SubDesignerActionList list = new();
        DesignerActionMethodItem item = new(list, nameof(SubDesignerActionList.PublicMethod), "displayName", includeAsDesignerVerb);
        using SameMemberComponent related = new();

        item.RelatedComponent = related;
        item.Invoke();

        Assert.Same(related, item.RelatedComponent);
        Assert.Equal(nameof(SubDesignerActionList.PublicMethod), list.CalledMethod);
        Assert.Equal(0, related.Calls);
        Assert.Equal(nameof(SubDesignerActionList.PublicMethod), item.MemberName);
        Assert.Equal(includeAsDesignerVerb, item.IncludeAsDesignerVerb);

        item.RelatedComponent = null;
        list.CalledMethod = null;
        item.Invoke();

        Assert.Null(item.RelatedComponent);
        Assert.Equal(nameof(SubDesignerActionList.PublicMethod), list.CalledMethod);
        Assert.Equal(0, related.Calls);
        Assert.Equal(includeAsDesignerVerb, item.IncludeAsDesignerVerb);
    }

    private class BaseDesignerActionList : DesignerActionList
    {
        protected BaseDesignerActionList() : base(null)
        {
        }

        public List<string> Calls { get; } = [];

        public void InheritedPublicMethod() => Calls.Add(nameof(InheritedPublicMethod));

        protected void InheritedProtectedMethod() => Calls.Add(nameof(InheritedProtectedMethod));

        public virtual void VirtualMethod() => Calls.Add(nameof(BaseDesignerActionList) + "." + nameof(VirtualMethod));

        private void BasePrivateMethod() => Calls.Add(nameof(BasePrivateMethod));
    }

    private sealed class DerivedDesignerActionList : BaseDesignerActionList
    {
        public List<Exception> Failures { get; } = [];

        public override void VirtualMethod() => Calls.Add(nameof(DerivedDesignerActionList) + "." + nameof(VirtualMethod));

        public void Overloaded() => Calls.Add(nameof(Overloaded));

        public void Overloaded(int value) => Calls.Add($"{nameof(Overloaded)}({value})");

        public void ThrowingMethod()
        {
            InvalidOperationException failure = new();
            Failures.Add(failure);
            throw failure;
        }
    }

    private sealed class OverriddenMemberNameItem(DesignerActionList actionList)
        : DesignerActionMethodItem(actionList, "NoSuchMember", "displayName")
    {
        public override string MemberName => nameof(SubDesignerActionList.PublicMethod);
    }

    private sealed class SameMemberComponent : Component
    {
        public int Calls { get; private set; }

        public void PublicMethod() => Calls++;
    }

    private class SubDesignerActionList : DesignerActionList
    {
        public SubDesignerActionList() : base(null)
        {
        }

        public string CalledMethod { get; set; }

        public void PublicMethod()
        {
            Assert.Null(CalledMethod);
            CalledMethod = nameof(PublicMethod);
        }

        private void PrivateMethod()
        {
            Assert.Null(CalledMethod);
            CalledMethod = nameof(PrivateMethod);
        }

        public static void StaticMethod()
        {
            throw new InvalidOperationException();
        }

        public void MethodWithParameters(object o)
        {
            throw new InvalidOperationException();
        }
    }
}
