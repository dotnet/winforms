// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using Moq;
using Windows.Win32.System.Com;
using Windows.Win32.Web.MsHtml;
using NativeEvent = Interop.Mshtml.IHTMLEventObj;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the managed payload of an HTML event without hosting a browser.
/// </summary>
public class HtmlElementEventArgsTests
{
    private static readonly ComInterfaceTable s_htmlElementInterfaces = ComInterfaceTable.Create<IHTMLElement>();

    // The managed flags retain each recognized button bit and ignore unrelated bits.
    [Theory]
    [InlineData(0, MouseButtons.None)]
    [InlineData(1, MouseButtons.Left)]
    [InlineData(2, MouseButtons.Right)]
    [InlineData(3, MouseButtons.Left | MouseButtons.Right)]
    [InlineData(4, MouseButtons.Middle)]
    [InlineData(5, MouseButtons.Left | MouseButtons.Middle)]
    [InlineData(6, MouseButtons.Right | MouseButtons.Middle)]
    [InlineData(7, MouseButtons.Left | MouseButtons.Right | MouseButtons.Middle)]
    [InlineData(8, MouseButtons.None)]
    [InlineData(13, MouseButtons.Left | MouseButtons.Middle)]
    public void HtmlElementEventArgs_MouseButtonsPressed_MapsNativeBits(int nativeButtons, MouseButtons expected)
    {
        using HtmlShimManager manager = new();
        Mock<NativeEvent> native = new(MockBehavior.Strict);
        native.Setup(e => e.GetButton()).Returns(nativeButtons);
        HtmlElementEventArgs args = new(manager, native.Object);

        Assert.Equal(expected, args.MouseButtonsPressed);
    }

    // Positions keep their coordinate spaces, and each modifier, key code, and event type comes from the payload.
    [Theory]
    [InlineData("mousemove", 0, false, false, false)]
    [InlineData("mousemove", 0, true, false, false)]
    [InlineData("keydown", 65, false, true, false)]
    [InlineData("keyup", 97, false, false, true)]
    [InlineData("keydown", 65, true, true, false)]
    [InlineData("keyup", 97, true, false, true)]
    [InlineData("keydown", 65, false, true, true)]
    [InlineData("keydown", 65, true, true, true)]
    public void HtmlElementEventArgs_NativeData_IsPreserved(string eventType, int keyCode, bool alt, bool ctrl, bool shift)
    {
        using HtmlShimManager manager = new();
        Mock<NativeEvent> native = new(MockBehavior.Strict);
        Point mouse = new(-3, 5);
        Point client = new(7, -11);
        Point offset = new(-13, 17);
        native.Setup(e => e.GetX()).Returns(mouse.X);
        native.Setup(e => e.GetY()).Returns(mouse.Y);
        native.Setup(e => e.GetClientX()).Returns(client.X);
        native.Setup(e => e.GetClientY()).Returns(client.Y);
        native.Setup(e => e.GetOffsetX()).Returns(offset.X);
        native.Setup(e => e.GetOffsetY()).Returns(offset.Y);
        native.Setup(e => e.GetKeyCode()).Returns(keyCode);
        native.Setup(e => e.GetEventType()).Returns(eventType);
        native.Setup(e => e.GetAltKey()).Returns(alt);
        native.Setup(e => e.GetCtrlKey()).Returns(ctrl);
        native.Setup(e => e.GetShiftKey()).Returns(shift);
        HtmlElementEventArgs args = new(manager, native.Object);

        Assert.Equal(mouse, args.MousePosition);
        Assert.Equal(client, args.ClientMousePosition);
        Assert.Equal(offset, args.OffsetMousePosition);
        Assert.Equal(keyCode, args.KeyPressedCode);
        Assert.Equal(eventType, args.EventType);
        Assert.Equal(alt, args.AltKeyPressed);
        Assert.Equal(ctrl, args.CtrlKeyPressed);
        Assert.Equal(shift, args.ShiftKeyPressed);
    }

    // Both reading and changing the managed bubble flag invert the native cancel-bubble flag.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void HtmlElementEventArgs_BubbleEvent_InvertsCancelBubble(bool cancelBubble, bool expectedBubbleEvent)
    {
        using HtmlShimManager manager = new();
        Mock<NativeEvent> native = new(MockBehavior.Strict);
        native.Setup(e => e.GetCancelBubble()).Returns(() => cancelBubble);
        native.Setup(e => e.SetCancelBubble(It.IsAny<bool>())).Callback<bool>(value => cancelBubble = value);
        HtmlElementEventArgs args = new(manager, native.Object);

        Assert.Equal(expectedBubbleEvent, args.BubbleEvent);

        args.BubbleEvent = !expectedBubbleEvent;

        Assert.Equal(expectedBubbleEvent, cancelBubble);
        Assert.Equal(!expectedBubbleEvent, args.BubbleEvent);
    }

    // An unset native result allows the default action; explicit booleans are read and written as booleans.
    [Theory]
    [InlineData(null, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void HtmlElementEventArgs_ReturnValue_UsesNativeDefaultAndWritesBoolean(bool? initialValue, bool expected)
    {
        using HtmlShimManager manager = new();
        Mock<NativeEvent> native = new(MockBehavior.Strict);
        object? nativeValue = initialValue;
        native.Setup(e => e.GetReturnValue()).Returns(() => nativeValue!);
        native.Setup(e => e.SetReturnValue(It.IsAny<object>())).Callback<object>(value => nativeValue = value);
        HtmlElementEventArgs args = new(manager, native.Object);

        Assert.Equal(expected, args.ReturnValue);

        args.ReturnValue = !expected;
        Assert.Equal(!expected, Assert.IsType<bool>(nativeValue));
        Assert.Equal(!expected, args.ReturnValue);

        args.ReturnValue = expected;
        Assert.Equal(expected, Assert.IsType<bool>(nativeValue));
        Assert.Equal(expected, args.ReturnValue);
    }

    // Present endpoints own the matching native elements and use the supplied shim manager; absent endpoints stay null.
    [StaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void HtmlElementEventArgs_FromAndToElement_WrapNativeElements(bool hasFrom, bool hasTo)
    {
        using HtmlShimManager manager = new();
        IHTMLElement.Interface? nativeFrom = hasFrom ? CreateNativeElement() : null;
        IHTMLElement.Interface? nativeTo = hasTo ? CreateNativeElement() : null;
        Mock<NativeEvent> native = new(MockBehavior.Strict);
        native.Setup(e => e.GetFromElement()).Returns(nativeFrom!);
        native.Setup(e => e.GetToElement()).Returns(nativeTo!);
        HtmlElementEventArgs args = new(manager, native.Object);

        AssertEndpoint(nativeFrom, () => args.FromElement, manager);
        AssertEndpoint(nativeTo, () => args.ToElement, manager);
    }

    private static IHTMLElement.Interface CreateNativeElement()
    {
        // Expose the element IID through a COM callable wrapper. No DOM methods should be invoked.
        Mock<IHTMLElement.Interface> element = new(MockBehavior.Strict);
        element.As<IManagedWrapper>().Setup(wrapper => wrapper.GetComInterfaceTable()).Returns(s_htmlElementInterfaces);
        return element.Object;
    }

    private static unsafe void AssertEndpoint(
        IHTMLElement.Interface? native,
        Func<HtmlElement?> getEndpoint,
        HtmlShimManager manager)
    {
        if (native is null)
        {
            HtmlElement? element = getEndpoint();
            using var owner = element?.NativeHtmlElement;
            Assert.Null(element);
            return;
        }

        using var expected = ComHelpers.GetComScope<IHTMLElement>(native);
        using var observer = expected.Query<IUnknown>();
        uint baseline = GetReferenceCount(observer.Value);

        HtmlElement? endpoint = getEndpoint();
        using (AgileComPointer<IHTMLElement>? owner = endpoint?.NativeHtmlElement)
        {
            Assert.NotNull(endpoint);
            Assert.NotNull(owner);
            Assert.True(owner.IsSameNativeObject(expected.Value));
            Assert.Same(manager, (object)endpoint.TestAccessor.Dynamic._shimManager);
        }

        Assert.Equal(baseline, GetReferenceCount(observer.Value));

        static uint GetReferenceCount(IUnknown* unknown)
        {
            unknown->AddRef();
            return unknown->Release();
        }
    }
}
