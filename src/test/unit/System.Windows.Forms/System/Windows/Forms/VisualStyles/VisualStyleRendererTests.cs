// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel;
using System.Drawing;
using System.Reflection;
using Microsoft.DotNet.RemoteExecutor;

namespace System.Windows.Forms.VisualStyles.Tests;

// NB: doesn't require thread affinity
public class VisualStyleRendererTests
{
    private const int NativePushButtonPart = 1;
    private const int NativePushButtonHotState = 2;

    public static IEnumerable<TheoryDataRow<VisualStyleElement>> Ctor_VisualStyleElement_TestData()
    {
        yield return new(VisualStyleElement.Button.PushButton.Hot);
        yield return new(VisualStyleElement.Button.PushButton.Normal);
        yield return new(VisualStyleElement.Button.RadioButton.CheckedHot);
        yield return new(VisualStyleElement.Button.RadioButton.CheckedNormal);
        yield return new(VisualStyleElement.ComboBox.DropDownButton.Hot);
        yield return new(VisualStyleElement.ComboBox.DropDownButton.Normal);
        yield return new(VisualStyleElement.CreateElement("BUTTON", 0, int.MinValue));
        yield return new(VisualStyleElement.CreateElement("BUTTON", 0, int.MaxValue));
    }

    [Theory]
    [MemberData(nameof(Ctor_VisualStyleElement_TestData))]
    public void VisualStyleRenderer_Ctor_String_Int_Int(VisualStyleElement element)
    {
        VisualStyleRenderer renderer = new(element.ClassName, element.Part, element.State);
        Assert.Equal(element.ClassName, renderer.Class);
        Assert.Equal(element.Part, renderer.Part);
        Assert.Equal(element.State, renderer.State);
        Assert.Equal(0, renderer.LastHResult);
        Assert.NotEqual(IntPtr.Zero, renderer.Handle);
    }

    [Fact]
    public void VisualStyleRenderer_Ctor_NullClassName_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("className", () => new VisualStyleRenderer(null, 0, 0));
    }

    public static IEnumerable<TheoryDataRow<VisualStyleElement>> Ctor_InvalidElement_TestData()
    {
        yield return new(VisualStyleElement.CreateElement("", 0, 0));
        yield return new(VisualStyleElement.CreateElement("NoSuchClassName", 0, 0));
        yield return new(VisualStyleElement.CreateElement("BUTTON", -1, 0));
        yield return new(VisualStyleElement.CreateElement("BUTTON", int.MinValue, 0));
        yield return new(VisualStyleElement.CreateElement("BUTTON", int.MaxValue, 0));
    }

    [Theory]
    [MemberData(nameof(Ctor_InvalidElement_TestData))]
    public void VisualStyleRenderer_Ctor_InvalidClassNamePartOrState_ThrowsArgumentException(VisualStyleElement element)
    {
        Assert.Throws<ArgumentException>(() => new VisualStyleRenderer(element.ClassName, element.Part, element.State));
    }

    [Theory]
    [MemberData(nameof(Ctor_VisualStyleElement_TestData))]
    public void VisualStyleRenderer_Ctor_VisualStyleElement(VisualStyleElement element)
    {
        VisualStyleRenderer renderer = new(element);
        Assert.Equal(element.ClassName, renderer.Class);
        Assert.Equal(element.Part, renderer.Part);
        Assert.Equal(element.State, renderer.State);
        Assert.Equal(0, renderer.LastHResult);
        Assert.NotEqual(IntPtr.Zero, renderer.Handle);
    }

    [Fact]
    public void VisualStyleRenderer_Ctor_NullElement_ThrowsNullReferenceException()
    {
        Assert.Throws<NullReferenceException>(() => new VisualStyleRenderer(null));
    }

    [Theory]
    [MemberData(nameof(Ctor_InvalidElement_TestData))]
    public void VisualStyleRenderer_Ctor_InvalidElement_ThrowsArgumentException(VisualStyleElement element)
    {
        Assert.Throws<ArgumentException>(() => new VisualStyleRenderer(element));
    }

    [Fact]
    public void VisualStyleRenderer_IsSupported_Get_ReturnsExpected()
    {
        bool result = VisualStyleRenderer.IsSupported;
        Assert.True(result);
        Assert.Equal(result, VisualStyleRenderer.IsSupported);
    }

    public static IEnumerable<TheoryDataRow<VisualStyleElement, bool>> IsElementDefined_TestData()
    {
        yield return new(VisualStyleElement.Button.PushButton.Hot, true);
        yield return new(VisualStyleElement.Button.PushButton.Normal, true);
        yield return new(VisualStyleElement.Button.RadioButton.CheckedHot, true);
        yield return new(VisualStyleElement.Button.RadioButton.CheckedNormal, true);
        yield return new(VisualStyleElement.ComboBox.DropDownButton.Hot, true);
        yield return new(VisualStyleElement.ComboBox.DropDownButton.Normal, true);

        yield return new(VisualStyleElement.CreateElement(string.Empty, 0, 0), false);
        yield return new(VisualStyleElement.CreateElement("NoSuchName", 0, 0), false);
    }

    [Theory]
    [MemberData(nameof(IsElementDefined_TestData))]
    public void VisualStyleRenderer_IsElementDefined_Invoke_ReturnsExpected(VisualStyleElement element, bool expected)
    {
        Assert.Equal(expected, VisualStyleRenderer.IsElementDefined(element));
    }

    [Fact]
    public void VisualStyleRenderer_IsElementDefined_NullElement_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("element", () => VisualStyleRenderer.IsElementDefined(null));
    }

    public static IEnumerable<TheoryDataRow<string, int, int, bool>> IsElementDefined_ClassPartState_TestData()
    {
        // A defined part stays defined whatever state is requested, including states the theme doesn't have.
        yield return new("BUTTON", 1, 0, true);
        yield return new("BUTTON", 1, -1, true);
        yield return new("BUTTON", 1, int.MinValue, true);
        yield return new("BUTTON", 1, int.MaxValue, true);

        // Part 0 refers to the theme class itself, so it is defined whenever the class exists.
        yield return new("BUTTON", 0, 0, true);
        yield return new("BUTTON", 0, int.MaxValue, true);

        // An existing class doesn't make an undefined part valid, even with a valid state.
        yield return new("BUTTON", -1, 1, false);
        yield return new("BUTTON", int.MinValue, 1, false);
        yield return new("BUTTON", int.MaxValue, 1, false);

        // An unknown class is never defined, not even at the class level.
        yield return new("NoSuchClassName", 1, 1, false);
        yield return new("NoSuchClassName", 0, int.MaxValue, false);
    }

    [Theory]
    [MemberData(nameof(IsElementDefined_ClassPartState_TestData))]
    public void VisualStyleRenderer_IsElementDefined_ClassPartState_ReturnsExpected(string className, int part, int state, bool expected)
    {
        // Scenario: callers describe an element by class, part and state. Only the class and part are
        // looked up in the current theme; the state never decides whether the element exists.
        Assert.Equal(expected, VisualStyleRenderer.IsElementDefined(VisualStyleElement.CreateElement(className, part, state)));
    }

    public static IEnumerable<TheoryDataRow<string, string>> FactoryDescriptorParts_TestData()
    {
        foreach (Type classType in typeof(VisualStyleElement).GetNestedTypes(BindingFlags.Public))
        {
            foreach (Type partType in classType.GetNestedTypes(BindingFlags.Public))
            {
                if (GetFactoryDescriptors(partType).Any())
                {
                    yield return new(classType.Name, partType.Name);
                }
            }
        }
    }

    private static IEnumerable<VisualStyleElement> GetFactoryDescriptors(Type partType) =>
        partType.GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Where(property => property.PropertyType == typeof(VisualStyleElement))
            .Select(property => (VisualStyleElement)property.GetValue(null));

    private static bool IsDefinedByCurrentTheme(string className, int part)
    {
        // Ask the theme directly, without the renderer's handle cache. Part 0 refers to the class itself.
        using PInvoke.OpenThemeDataScope theme = new(HWND.Null, className);
        return !theme.IsNull && (part == 0 || (bool)PInvoke.IsThemePartDefined(theme, part, 0));
    }

    [Theory]
    [MemberData(nameof(FactoryDescriptorParts_TestData))]
    public void VisualStyleRenderer_IsElementDefined_FactoryDescriptor_MatchesRendererCreation(string className, string partName)
    {
        // Scenario: every public descriptor names a theme class and part, but the current theme may not
        // define it. The answer must match what the theme itself reports for that class and part, must not
        // depend on the descriptor's state, and a renderer can be created exactly when the element is defined.
        Type partType = typeof(VisualStyleElement).GetNestedType(className).GetNestedType(partName);

        foreach (VisualStyleElement element in GetFactoryDescriptors(partType))
        {
            bool expected = IsDefinedByCurrentTheme(element.ClassName, element.Part);
            Assert.Equal(expected, VisualStyleRenderer.IsElementDefined(element));
            Assert.Equal(expected, VisualStyleRenderer.IsElementDefined(VisualStyleElement.CreateElement(element.ClassName, element.Part, 0)));

            if (expected)
            {
                VisualStyleRenderer renderer = new(element);
                Assert.Equal(element.ClassName, renderer.Class);
                Assert.Equal(element.Part, renderer.Part);
                Assert.Equal(element.State, renderer.State);
            }
            else
            {
                Assert.Throws<ArgumentException>(() => new VisualStyleRenderer(element));
            }
        }
    }

    [Theory]
    [InlineData(VisualStyleState.NoneEnabled)]
    [InlineData(VisualStyleState.NonClientAreaEnabled)]
    public void VisualStyleRenderer_IsElementDefined_ClientAreaStylesDisabled_ThrowsInvalidOperationException(VisualStyleState state)
    {
        // Scenario: an application turns off visual styles for its client area. Theme elements can then
        // no longer be resolved, so lookups and renderer creation fail instead of claiming an element
        // is or isn't defined. A separate process is used because the setting applies to the whole process.
        RemoteExecutor.Invoke(static stateString =>
        {
            // Start from a process where the renderer is supported, so the failures below are caused by
            // turning the client area styles off.
            Application.VisualStyleState = VisualStyleState.ClientAndNonClientAreasEnabled;
            Assert.True(VisualStyleRenderer.IsSupported);

            VisualStyleState disabledState = Enum.Parse<VisualStyleState>(stateString);
            Application.VisualStyleState = disabledState;
            Assert.Equal(disabledState, Application.VisualStyleState);
            Assert.False(VisualStyleRenderer.IsSupported);

            string expectedMessage = VisualStyleInformation.IsEnabledByUser
                ? SR.VisualStylesDisabledInClientArea
                : SR.VisualStyleNotActive;

            Assert.Equal(expectedMessage, Assert.Throws<InvalidOperationException>(
                () => VisualStyleRenderer.IsElementDefined(VisualStyleElement.Button.PushButton.Normal)).Message);
            Assert.Equal(expectedMessage, Assert.Throws<InvalidOperationException>(
                () => VisualStyleRenderer.IsElementDefined(VisualStyleElement.CreateElement("NoSuchClassName", 0, 0))).Message);
            Assert.Equal(expectedMessage, Assert.Throws<InvalidOperationException>(
                () => new VisualStyleRenderer(VisualStyleElement.Button.PushButton.Normal)).Message);

            // Argument validation still comes first.
            Assert.Throws<ArgumentNullException>("element", () => VisualStyleRenderer.IsElementDefined(null));
        }, state.ToString()).Dispose();
    }

    public static IEnumerable<TheoryDataRow<Rectangle>> DrawBackground_IDeviceContext_Rectangle_TestData()
    {
        yield return new(new Rectangle(1, 2, 3, 4));
        yield return new(new Rectangle(0, 0, 3, 4));
        yield return new(new Rectangle(0, 0, 0, 4));
        yield return new(new Rectangle(0, 0, -1, 4));
        yield return new(new Rectangle(0, 0, 3, 0));
        yield return new(new Rectangle(0, 0, 3, -1));
        yield return new(new Rectangle(0, 0, 0, 0));
        yield return new(new Rectangle(0, 0, -1, -1));
        yield return new(new Rectangle(-1, -2, 3, 4));
    }

    [Theory]
    [MemberData(nameof(DrawBackground_IDeviceContext_Rectangle_TestData))]
    public void VisualStyleRenderer_DrawBackground_InvokeIDeviceContextRectangle_Success(Rectangle bounds)
    {
        // Don't verify anything, just make sure the interop call succeeds.
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        renderer.DrawBackground(graphics, bounds);
        Assert.Equal(0, renderer.LastHResult);
    }

    public static IEnumerable<TheoryDataRow<Rectangle, Rectangle>> DrawBackground_IDeviceContext_Rectangle_Rectangle_TestData()
    {
        yield return new(new Rectangle(1, 2, 3, 4), new Rectangle(1, 2, 3, 4));
        yield return new(new Rectangle(0, 0, 3, 4), new Rectangle(1, 2, 3, 4));
        yield return new(new Rectangle(0, 0, 0, 4), new Rectangle(1, 2, 3, 4));
        yield return new(new Rectangle(0, 0, -1, 4), new Rectangle(1, 2, 3, 4));
        yield return new(new Rectangle(0, 0, 3, 0), new Rectangle(1, 2, 3, 4));
        yield return new(new Rectangle(0, 0, 3, -1), new Rectangle(1, 2, 3, 4));
        yield return new(new Rectangle(0, 0, 0, 0), new Rectangle(1, 2, 3, 4));
        yield return new(new Rectangle(0, 0, -1, -1), new Rectangle(1, 2, 3, 4));
        yield return new(new Rectangle(-1, -2, 3, 4), new Rectangle(1, 2, 3, 4));
        yield return new(new Rectangle(1, 2, 3, 4), new Rectangle(1, 2, 3, 4));
        yield return new(new Rectangle(1, 2, 3, 4), new Rectangle(0, 0, 3, 4));
        yield return new(new Rectangle(1, 2, 3, 4), new Rectangle(0, 0, 0, 4));
        yield return new(new Rectangle(1, 2, 3, 4), new Rectangle(0, 0, -1, 4));
        yield return new(new Rectangle(1, 2, 3, 4), new Rectangle(0, 0, 3, 0));
        yield return new(new Rectangle(1, 2, 3, 4), new Rectangle(0, 0, 3, -1));
        yield return new(new Rectangle(1, 2, 3, 4), new Rectangle(0, 0, 0, 0));
        yield return new(new Rectangle(1, 2, 3, 4), new Rectangle(0, 0, -1, -1));
        yield return new(new Rectangle(1, 2, 3, 4), new Rectangle(-1, -2, 3, 4));
    }

    [Theory]
    [MemberData(nameof(DrawBackground_IDeviceContext_Rectangle_Rectangle_TestData))]
    public void VisualStyleRenderer_DrawBackground_InvokeIDeviceContextRectangleRectangle_Success(Rectangle bounds, Rectangle clipBounds)
    {
        // Don't verify anything, just make sure the interop call succeeds.
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        renderer.DrawBackground(graphics, bounds, clipBounds);
        Assert.Equal(0, renderer.LastHResult);
    }

    [Fact]
    public void VisualStyleRenderer_DrawBackground_NullDc_ThrowsArgumentNullException()
    {
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        Assert.Throws<ArgumentNullException>("dc", () => renderer.DrawBackground(null, new Rectangle(1, 2, 3, 4)));
        Assert.Throws<ArgumentNullException>("dc", () => renderer.DrawBackground(null, new Rectangle(1, 2, 3, 4), new Rectangle(1, 2, 3, 4)));
    }

    public static IEnumerable<TheoryDataRow<Rectangle, Edges, EdgeStyle, EdgeEffects>> DrawEdge_TestData()
    {
        yield return new(new Rectangle(1, 2, 3, 4), Edges.Left, EdgeStyle.Raised, EdgeEffects.None);
        yield return new(new Rectangle(1, 2, 3, 4), Edges.Top, EdgeStyle.Bump, EdgeEffects.Mono);
        yield return new(new Rectangle(1, 2, 3, 4), Edges.Left | Edges.Top | Edges.Right | Edges.Bottom | Edges.Diagonal, EdgeStyle.Sunken, EdgeEffects.FillInterior | EdgeEffects.Flat | EdgeEffects.Soft | EdgeEffects.Mono);
        yield return new(new Rectangle(0, 0, 3, 4), Edges.Left, EdgeStyle.Raised, EdgeEffects.None);
        yield return new(new Rectangle(0, 0, 0, 4), Edges.Left, EdgeStyle.Raised, EdgeEffects.None);
        yield return new(new Rectangle(0, 0, -1, 4), Edges.Left, EdgeStyle.Raised, EdgeEffects.None);
        yield return new(new Rectangle(0, 0, 3, 0), Edges.Left, EdgeStyle.Raised, EdgeEffects.None);
        yield return new(new Rectangle(0, 0, 3, -1), Edges.Left, EdgeStyle.Raised, EdgeEffects.None);
        yield return new(new Rectangle(0, 0, 0, 0), Edges.Left, EdgeStyle.Raised, EdgeEffects.None);
        yield return new(new Rectangle(0, 0, -1, -1), Edges.Left, EdgeStyle.Raised, EdgeEffects.None);
        yield return new(new Rectangle(-1, -2, 3, 4), Edges.Left, EdgeStyle.Raised, EdgeEffects.None);
    }

    [Theory]
    [MemberData(nameof(DrawEdge_TestData))]
    public void VisualStyleRenderer_DrawEdge_Invoke_Success(Rectangle bounds, Edges edges, EdgeStyle style, EdgeEffects effects)
    {
        // Don't verify anything, just make sure the interop call succeeds.
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Rectangle result = renderer.DrawEdge(graphics, bounds, edges, style, effects);
        Assert.Equal(0, renderer.LastHResult);
    }

    [Fact]
    public void VisualStyleRenderer_DrawEdge_NullDc_ThrowsArgumentNullException()
    {
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        Assert.Throws<ArgumentNullException>("dc", () => renderer.DrawEdge(null, new Rectangle(1, 2, 3, 4), Edges.Top, EdgeStyle.Bump, EdgeEffects.FillInterior));
    }

    [Theory]
    [InvalidEnumData<Edges>]
    public void VisualStyleRenderer_DrawEdge_InvalidEdges_ThrowsInvalidEnumArgumentException(Edges edges)
    {
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Assert.Throws<InvalidEnumArgumentException>("edges", () => renderer.DrawEdge(graphics, new Rectangle(1, 2, 3, 4), edges, EdgeStyle.Bump, EdgeEffects.FillInterior));
    }

    [Theory]
    [InvalidEnumData<EdgeStyle>]
    public void VisualStyleRenderer_DrawEdge_InvalidStyle_ThrowsInvalidEnumArgumentException(EdgeStyle style)
    {
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Assert.Throws<InvalidEnumArgumentException>("style", () => renderer.DrawEdge(graphics, new Rectangle(1, 2, 3, 4), Edges.Bottom, style, EdgeEffects.FillInterior));
    }

    [Theory]
    [InvalidEnumData<EdgeEffects>]
    public void VisualStyleRenderer_DrawEdge_InvalidEffects_ThrowsInvalidEnumArgumentException(EdgeEffects effects)
    {
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Assert.Throws<InvalidEnumArgumentException>("effects", () => renderer.DrawEdge(graphics, new Rectangle(1, 2, 3, 4), Edges.Bottom, EdgeStyle.Bump, effects));
    }

    public static IEnumerable<object[]> DrawImage_IDeviceContext_Rectangle_TestData()
    {
        yield return new object[] { new Rectangle(1, 2, 3, 4) };
        yield return new object[] { new Rectangle(0, 0, 3, 4) };
        yield return new object[] { new Rectangle(0, 0, 0, 4) };
        yield return new object[] { new Rectangle(0, 0, -1, 4) };
        yield return new object[] { new Rectangle(0, 0, 3, 0) };
        yield return new object[] { new Rectangle(0, 0, 3, -1) };
        yield return new object[] { new Rectangle(0, 0, 0, 0) };
        yield return new object[] { new Rectangle(0, 0, -1, -1) };
        yield return new object[] { new Rectangle(-1, -2, 3, 4) };
    }

    [Theory]
    [MemberData(nameof(DrawBackground_IDeviceContext_Rectangle_TestData))]
    public void VisualStyleRenderer_DrawImage_InvokeIDeviceContextRectangleImage_Success(Rectangle bounds)
    {
        // Don't verify anything, just make sure the interop call succeeds.
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using Bitmap image = new(10, 10);
        renderer.DrawImage(graphics, bounds, image);
        Assert.Equal(0, renderer.LastHResult);
    }

    [Theory]
    [MemberData(nameof(DrawBackground_IDeviceContext_Rectangle_TestData))]
    public void VisualStyleRenderer_DrawImage_InvokeIDeviceContextRectangleImageListInt_Success(Rectangle bounds)
    {
        // Don't verify anything, just make sure the interop call succeeds.
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using Bitmap image = new(10, 10);
        using ImageList imageList = new();
        imageList.Images.Add(image);
        renderer.DrawImage(graphics, bounds, imageList, 0);
        Assert.Equal(0, renderer.LastHResult);
    }

    [Fact]
    public void VisualStyleRenderer_DrawImage_NullG_ThrowsArgumentNullException()
    {
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        using Bitmap image = new(10, 10);
        using ImageList imageList = new();
        Assert.Throws<ArgumentNullException>("g", () => renderer.DrawImage(null, new Rectangle(1, 2, 3, 4), image));
        Assert.Throws<ArgumentNullException>("g", () => renderer.DrawImage(null, new Rectangle(1, 2, 3, 4), imageList, 0));
    }

    [Fact]
    public void VisualStyleRenderer_DrawImage_NullImage_ThrowsArgumentNullException()
    {
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        using Bitmap image = new(10, 10);
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Assert.Throws<ArgumentNullException>("image", () => renderer.DrawImage(graphics, new Rectangle(1, 2, 3, 4), null));
    }

    [Fact]
    public void VisualStyleRenderer_DrawImage_NullImageList_ThrowsArgumentNullException()
    {
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        using Bitmap image = new(10, 10);
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Assert.Throws<ArgumentNullException>("imageList", () => renderer.DrawImage(graphics, new Rectangle(1, 2, 3, 4), null, 0));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void VisualStyleRenderer_DrawImage_InvalidImageIndex_ThrowsArgumentNullException(int imageIndex)
    {
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using Bitmap image = new(10, 10);
        using ImageList imageList = new();
        imageList.Images.Add(image);
        Assert.Throws<ArgumentOutOfRangeException>("imageIndex", () => renderer.DrawImage(graphics, new Rectangle(1, 2, 3, 4), imageList, imageIndex));
    }

    public static IEnumerable<TheoryDataRow<Rectangle>> DrawParentBackground_TestData()
    {
        yield return new(new Rectangle(1, 2, 3, 4));
        yield return new(new Rectangle(0, 0, 3, 4));
        yield return new(new Rectangle(0, 0, 0, 4));
        yield return new(new Rectangle(0, 0, -1, 4));
        yield return new(new Rectangle(0, 0, 3, 0));
        yield return new(new Rectangle(0, 0, 3, -1));
        yield return new(new Rectangle(0, 0, 0, 0));
        yield return new(new Rectangle(0, 0, -1, -1));
        yield return new(new Rectangle(-1, -2, 3, 4));
    }

    [Theory]
    [MemberData(nameof(DrawParentBackground_TestData))]
    public void VisualStyleRenderer_DrawParentBackgroundInvokeIDeviceContextRectangleChildWithoutHandle_Success(Rectangle bounds)
    {
        // Don't verify anything, just make sure the interop call succeeds.
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using Control childControl = new();
        renderer.DrawParentBackground(graphics, bounds, childControl);
        Assert.False(childControl.IsHandleCreated);
        Assert.Equal(0, renderer.LastHResult);
    }

    public static IEnumerable<TheoryDataRow<Rectangle>> DrawParentBackground_WithHandle_TestData()
    {
        yield return new(new Rectangle(1, 2, 3, 4));
        yield return new(new Rectangle(0, 0, 3, 4));
        yield return new(new Rectangle(0, 0, 0, 4));
        yield return new(new Rectangle(0, 0, -1, 4));
        yield return new(new Rectangle(0, 0, 3, 0));
        yield return new(new Rectangle(0, 0, 3, -1));
        yield return new(new Rectangle(0, 0, 0, 0));
        yield return new(new Rectangle(0, 0, -1, -1));
        yield return new(new Rectangle(-1, -2, 3, 4));
    }

    [Theory]
    [MemberData(nameof(DrawParentBackground_WithHandle_TestData))]
    public void VisualStyleRenderer_DrawParentBackground_InvokeIDeviceContextRectangleChildWithHandle_Success(Rectangle bounds)
    {
        // Don't verify anything, just make sure the interop call succeeds.
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using Control childControl = new();
        Assert.NotEqual(IntPtr.Zero, childControl.Handle);
        renderer.DrawParentBackground(graphics, bounds, childControl);
        Assert.True(childControl.IsHandleCreated);
        Assert.Equal(0, renderer.LastHResult);
    }

    [Fact]
    public void VisualStyleRenderer_DrawParentBackground_NullDc_ThrowsArgumentNullException()
    {
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        using Control childControl = new();
        Assert.Throws<ArgumentNullException>("dc", () => renderer.DrawParentBackground(null, new Rectangle(1, 2, 3, 4), childControl));
    }

    public static IEnumerable<TheoryDataRow<Rectangle, string>> DrawText_IDeviceContext_Rectangle_String_TestData()
    {
        foreach (string textToDraw in new string[] { null, string.Empty, "text" })
        {
            yield return new(new Rectangle(1, 2, 3, 4), textToDraw);
            yield return new(new Rectangle(0, 0, 3, 4), textToDraw);
            yield return new(new Rectangle(0, 0, 0, 4), textToDraw);
            yield return new(new Rectangle(0, 0, -1, 4), textToDraw);
            yield return new(new Rectangle(0, 0, 3, 0), textToDraw);
            yield return new(new Rectangle(0, 0, 3, -1), textToDraw);
            yield return new(new Rectangle(0, 0, 0, 0), textToDraw);
            yield return new(new Rectangle(0, 0, -1, -1), textToDraw);
            yield return new(new Rectangle(-1, -2, 3, 4), textToDraw);
        }
    }

    [Theory]
    [MemberData(nameof(DrawText_IDeviceContext_Rectangle_String_TestData))]
    public void VisualStyleRenderer_DrawText_InvokeIDeviceContextRectangleString_Success(Rectangle bounds, string textToDraw)
    {
        // Don't verify anything, just make sure the interop call succeeds.
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        renderer.DrawText(graphics, bounds, textToDraw);
        Assert.Equal(0, renderer.LastHResult);
    }

    public static IEnumerable<TheoryDataRow<Rectangle, string, bool>> DrawText_IDeviceContext_Rectangle_String_Bool_TestData()
    {
        foreach (string textToDraw in new string[] { null, string.Empty, "text" })
        {
            foreach (bool drawDisabled in new bool[] { true, false })
            {
                yield return new(new Rectangle(1, 2, 3, 4), textToDraw, drawDisabled);
                yield return new(new Rectangle(0, 0, 3, 4), textToDraw, drawDisabled);
                yield return new(new Rectangle(0, 0, 0, 4), textToDraw, drawDisabled);
                yield return new(new Rectangle(0, 0, -1, 4), textToDraw, drawDisabled);
                yield return new(new Rectangle(0, 0, 3, 0), textToDraw, drawDisabled);
                yield return new(new Rectangle(0, 0, 3, -1), textToDraw, drawDisabled);
                yield return new(new Rectangle(0, 0, 0, 0), textToDraw, drawDisabled);
                yield return new(new Rectangle(0, 0, -1, -1), textToDraw, drawDisabled);
                yield return new(new Rectangle(-1, -2, 3, 4), textToDraw, drawDisabled);
            }
        }
    }

    [Theory]
    [MemberData(nameof(DrawText_IDeviceContext_Rectangle_String_Bool_TestData))]
    public void VisualStyleRenderer_DrawText_InvokeIDeviceContextRectangleStringBool_Success(Rectangle bounds, string textToDraw, bool drawDisabled)
    {
        // Don't verify anything, just make sure the interop call succeeds.
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        renderer.DrawText(graphics, bounds, textToDraw, drawDisabled);
        Assert.Equal(0, renderer.LastHResult);
    }

    public static IEnumerable<TheoryDataRow<Rectangle, string, bool, TextFormatFlags>> DrawText_IDeviceContext_Rectangle_String_Bool_TextFormatFlags_TestData()
    {
        foreach (string textToDraw in new string[] { null, string.Empty, "text" })
        {
            foreach (bool drawDisabled in new bool[] { true, false })
            {
                yield return new(new Rectangle(1, 2, 3, 4), textToDraw, drawDisabled, TextFormatFlags.Default);
                yield return new(new Rectangle(0, 0, 3, 4), textToDraw, drawDisabled, TextFormatFlags.VerticalCenter);
                yield return new(new Rectangle(0, 0, 0, 4), textToDraw, drawDisabled, TextFormatFlags.Default);
                yield return new(new Rectangle(0, 0, -1, 4), textToDraw, drawDisabled, TextFormatFlags.Default);
                yield return new(new Rectangle(0, 0, 3, 0), textToDraw, drawDisabled, TextFormatFlags.Default);
                yield return new(new Rectangle(0, 0, 3, -1), textToDraw, drawDisabled, TextFormatFlags.Default);
                yield return new(new Rectangle(0, 0, 0, 0), textToDraw, drawDisabled, TextFormatFlags.Default);
                yield return new(new Rectangle(0, 0, -1, -1), textToDraw, drawDisabled, TextFormatFlags.Default);
                yield return new(new Rectangle(-1, -2, 3, 4), textToDraw, drawDisabled, TextFormatFlags.Default);
            }
        }
    }

    [Theory]
    [MemberData(nameof(DrawText_IDeviceContext_Rectangle_String_Bool_TextFormatFlags_TestData))]
    public void VisualStyleRenderer_DrawText_InvokeIDeviceContextRectangleStringBoolTextFormatFlags_Success(Rectangle bounds, string textToDraw, bool drawDisabled, TextFormatFlags flags)
    {
        // Don't verify anything, just make sure the interop call succeeds.
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        renderer.DrawText(graphics, bounds, textToDraw, drawDisabled, flags);
        Assert.Equal(0, renderer.LastHResult);
    }

    [Fact]
    public void VisualStyleRenderer_DrawText_NullDc_ThrowsArgumentNullException()
    {
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        using Bitmap image = new(10, 10);
        Assert.Throws<ArgumentNullException>("dc", () => renderer.DrawText(null, new Rectangle(1, 2, 3, 4), "text"));
        Assert.Throws<ArgumentNullException>("dc", () => renderer.DrawText(null, new Rectangle(1, 2, 3, 4), "text", true));
        Assert.Throws<ArgumentNullException>("dc", () => renderer.DrawText(null, new Rectangle(1, 2, 3, 4), "text", false));
        Assert.Throws<ArgumentNullException>("dc", () => renderer.DrawText(null, new Rectangle(1, 2, 3, 4), "text", true, TextFormatFlags.Default));
        Assert.Throws<ArgumentNullException>("dc", () => renderer.DrawText(null, new Rectangle(1, 2, 3, 4), "text", false, TextFormatFlags.Default));
    }

    [Fact]
    public void VisualStyleRenderer_GetMargins()
    {
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);

        using Form form = new();
        using Graphics graphics = form.CreateGraphics();

        // GetMargins should not throw an exception.
        // See https://github.com/dotnet/winforms/issues/526.
        renderer.GetMargins(graphics, MarginProperty.SizingMargins);
    }

    // Scenario: Boolean property identifiers select the corresponding native theme query.
    [Theory]
    [InlineData(BooleanProperty.Transparent, (int)THEME_PROPERTY_SYMBOL_ID.TMT_TRANSPARENT)]
    [InlineData(BooleanProperty.BorderOnly, (int)THEME_PROPERTY_SYMBOL_ID.TMT_BORDERONLY)]
    public void VisualStyleRenderer_GetBoolean_MatchesNativeQuery(BooleanProperty property, int nativeProperty)
    {
        Assert.Equal(nativeProperty, (int)property);
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Hot);
        bool actual = renderer.GetBoolean(property);
        int actualHResult = renderer.LastHResult;
        HRESULT result = PInvoke.GetThemeBool((HTHEME)renderer.Handle, NativePushButtonPart, NativePushButtonHotState, (THEME_PROPERTY_SYMBOL_ID)nativeProperty, out BOOL expected);

        Assert.Equal((int)result, actualHResult);
        if (result.Succeeded)
        {
            Assert.Equal((bool)expected, actual);
        }
    }

    // Scenario: Color property identifiers select the corresponding native theme query.
    [Theory]
    [InlineData(ColorProperty.TextColor, (int)THEME_PROPERTY_SYMBOL_ID.TMT_TEXTCOLOR)]
    [InlineData(ColorProperty.BorderColor, (int)THEME_PROPERTY_SYMBOL_ID.TMT_BORDERCOLOR)]
    public void VisualStyleRenderer_GetColor_MatchesNativeQuery(ColorProperty property, int nativeProperty)
    {
        Assert.Equal(nativeProperty, (int)property);
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Hot);
        Color actual = renderer.GetColor(property);
        int actualHResult = renderer.LastHResult;
        HRESULT result = PInvoke.GetThemeColor((HTHEME)renderer.Handle, NativePushButtonPart, NativePushButtonHotState, (THEME_PROPERTY_SYMBOL_ID)nativeProperty, out COLORREF expected);

        Assert.Equal((int)result, actualHResult);
        if (result.Succeeded)
        {
            Assert.Equal((Color)expected, actual);
        }
    }

    // Scenario: An enum property identifier is passed through without interpreting its native value.
    [Theory]
    [InlineData(EnumProperty.BackgroundType, (int)THEME_PROPERTY_SYMBOL_ID.TMT_BGTYPE)]
    [InlineData(EnumProperty.SizingType, (int)THEME_PROPERTY_SYMBOL_ID.TMT_SIZINGTYPE)]
    public void VisualStyleRenderer_GetEnumValue_MatchesNativeQuery(EnumProperty property, int nativeProperty)
    {
        Assert.Equal(nativeProperty, (int)property);
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Hot);
        int actual = renderer.GetEnumValue(property);
        int actualHResult = renderer.LastHResult;
        HRESULT result = PInvoke.GetThemeEnumValue((HTHEME)renderer.Handle, NativePushButtonPart, NativePushButtonHotState, (THEME_PROPERTY_SYMBOL_ID)nativeProperty, out int expected);

        Assert.Equal((int)result, actualHResult);
        if (result.Succeeded)
        {
            Assert.Equal(expected, actual);
        }
    }

    // Scenario: Integer property identifiers select the corresponding native theme query.
    [Theory]
    [InlineData(IntegerProperty.BorderSize, (int)THEME_PROPERTY_SYMBOL_ID.TMT_BORDERSIZE)]
    [InlineData(IntegerProperty.ImageCount, (int)THEME_PROPERTY_SYMBOL_ID.TMT_IMAGECOUNT)]
    public void VisualStyleRenderer_GetInteger_MatchesNativeQuery(IntegerProperty property, int nativeProperty)
    {
        Assert.Equal(nativeProperty, (int)property);
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Hot);
        int actual = renderer.GetInteger(property);
        int actualHResult = renderer.LastHResult;
        HRESULT result = PInvoke.GetThemeInt((HTHEME)renderer.Handle, NativePushButtonPart, NativePushButtonHotState, (THEME_PROPERTY_SYMBOL_ID)nativeProperty, out int expected);

        Assert.Equal((int)result, actualHResult);
        if (result.Succeeded)
        {
            Assert.Equal(expected, actual);
        }
    }

    // Scenario: Point property identifiers select the corresponding native theme query.
    [Theory]
    [InlineData(PointProperty.Offset, (int)THEME_PROPERTY_SYMBOL_ID.TMT_OFFSET)]
    [InlineData(PointProperty.MinSize, (int)THEME_PROPERTY_SYMBOL_ID.TMT_MINSIZE)]
    public void VisualStyleRenderer_GetPoint_MatchesNativeQuery(PointProperty property, int nativeProperty)
    {
        Assert.Equal(nativeProperty, (int)property);
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Hot);
        Point actual = renderer.GetPoint(property);
        int actualHResult = renderer.LastHResult;
        HRESULT result = PInvoke.GetThemePosition((HTHEME)renderer.Handle, NativePushButtonPart, NativePushButtonHotState, (THEME_PROPERTY_SYMBOL_ID)nativeProperty, out Point expected);

        Assert.Equal((int)result, actualHResult);
        if (result.Succeeded)
        {
            Assert.Equal(expected, actual);
        }
    }

    // Scenario: Margin property queries use the supplied off-screen device context and preserve the native result.
    [Theory]
    [InlineData(MarginProperty.SizingMargins, (int)THEME_PROPERTY_SYMBOL_ID.TMT_SIZINGMARGINS)]
    [InlineData(MarginProperty.ContentMargins, (int)THEME_PROPERTY_SYMBOL_ID.TMT_CONTENTMARGINS)]
    public unsafe void VisualStyleRenderer_GetMargins_MatchesNativeQuery(MarginProperty property, int nativeProperty)
    {
        Assert.Equal(nativeProperty, (int)property);
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Hot);
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Padding actual = renderer.GetMargins(graphics, property);
        int actualHResult = renderer.LastHResult;
        using DeviceContextHdcScope hdc = new(graphics, applyGraphicsState: false);
        HRESULT result = PInvoke.GetThemeMargins((HTHEME)renderer.Handle, hdc, NativePushButtonPart, NativePushButtonHotState, (THEME_PROPERTY_SYMBOL_ID)nativeProperty, null, out MARGINS expected);

        Assert.Equal((int)result, actualHResult);
        if (result.Succeeded)
        {
            Assert.Equal(new Padding(expected.cxLeftWidth, expected.cyTopHeight, expected.cxRightWidth, expected.cyBottomHeight), actual);
        }
    }

    // Scenario: Filename identifiers preserve native success or failure for the current theme.
    [Theory]
    [InlineData(FilenameProperty.ImageFile, (int)THEME_PROPERTY_SYMBOL_ID.TMT_IMAGEFILE)]
    [InlineData(FilenameProperty.GlyphImageFile, (int)THEME_PROPERTY_SYMBOL_ID.TMT_GLYPHIMAGEFILE)]
    public unsafe void VisualStyleRenderer_GetFilename_MatchesNativeQuery(FilenameProperty property, int nativeProperty)
    {
        Assert.Equal(nativeProperty, (int)property);
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Hot);
        string actual = renderer.GetFilename(property);
        int actualHResult = renderer.LastHResult;
        Span<char> buffer = stackalloc char[512];
        HRESULT result;
        fixed (char* pBuffer = buffer)
        {
            result = PInvoke.GetThemeFilename((HTHEME)renderer.Handle, NativePushButtonPart, NativePushButtonHotState, (THEME_PROPERTY_SYMBOL_ID)nativeProperty, pBuffer, buffer.Length);
        }

        Assert.Equal((int)result, actualHResult);
        if (result.Succeeded)
        {
            Assert.Equal(new string(buffer[..buffer.IndexOf('\0')]), actual);
        }
    }

    // Scenario: A text property query preserves the current theme's native result.
    [Fact]
    public unsafe void VisualStyleRenderer_GetString_MatchesNativeQuery()
    {
        Assert.Equal((int)THEME_PROPERTY_SYMBOL_ID.TMT_TEXT, (int)StringProperty.Text);
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Hot);
        string actual = renderer.GetString(StringProperty.Text);
        int actualHResult = renderer.LastHResult;
        Span<char> buffer = stackalloc char[512];
        HRESULT result;
        fixed (char* pBuffer = buffer)
        {
            result = PInvoke.GetThemeString((HTHEME)renderer.Handle, NativePushButtonPart, NativePushButtonHotState, (int)THEME_PROPERTY_SYMBOL_ID.TMT_TEXT, pBuffer, buffer.Length);
        }

        Assert.Equal((int)result, actualHResult);
        if (result.Succeeded)
        {
            Assert.Equal(new string(buffer[..buffer.IndexOf('\0')]), actual);
        }
    }

    // Scenario: Undefined Boolean identifiers are rejected before making a native query.
    [Theory]
    [InvalidEnumData<BooleanProperty>]
    public void VisualStyleRenderer_GetBoolean_InvalidProperty_Throws(BooleanProperty property)
    {
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        Assert.Throws<InvalidEnumArgumentException>("prop", () => renderer.GetBoolean(property));
        Assert.Equal(0, renderer.LastHResult);
    }

    // Scenario: Undefined color identifiers are rejected before making a native query.
    [Theory]
    [InvalidEnumData<ColorProperty>]
    public void VisualStyleRenderer_GetColor_InvalidProperty_Throws(ColorProperty property)
    {
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        Assert.Throws<InvalidEnumArgumentException>("prop", () => renderer.GetColor(property));
        Assert.Equal(0, renderer.LastHResult);
    }

    // Scenario: Undefined enum-property identifiers are rejected before making a native query.
    [Theory]
    [InvalidEnumData<EnumProperty>]
    public void VisualStyleRenderer_GetEnumValue_InvalidProperty_Throws(EnumProperty property)
    {
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        Assert.Throws<InvalidEnumArgumentException>("prop", () => renderer.GetEnumValue(property));
        Assert.Equal(0, renderer.LastHResult);
    }

    // Scenario: Undefined filename identifiers are rejected before making a native query.
    [Theory]
    [InvalidEnumData<FilenameProperty>]
    public void VisualStyleRenderer_GetFilename_InvalidProperty_Throws(FilenameProperty property)
    {
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        Assert.Throws<InvalidEnumArgumentException>("prop", () => renderer.GetFilename(property));
        Assert.Equal(0, renderer.LastHResult);
    }

    // Scenario: Undefined integer identifiers are rejected before making a native query.
    [Theory]
    [InvalidEnumData<IntegerProperty>]
    public void VisualStyleRenderer_GetInteger_InvalidProperty_Throws(IntegerProperty property)
    {
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        Assert.Throws<InvalidEnumArgumentException>("prop", () => renderer.GetInteger(property));
        Assert.Equal(0, renderer.LastHResult);
    }

    // Scenario: Undefined point identifiers are rejected before making a native query.
    [Theory]
    [InvalidEnumData<PointProperty>]
    public void VisualStyleRenderer_GetPoint_InvalidProperty_Throws(PointProperty property)
    {
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        Assert.Throws<InvalidEnumArgumentException>("prop", () => renderer.GetPoint(property));
        Assert.Equal(0, renderer.LastHResult);
    }

    // Scenario: Undefined margin identifiers are rejected before making a native query.
    [Theory]
    [InvalidEnumData<MarginProperty>]
    public void VisualStyleRenderer_GetMargins_InvalidProperty_Throws(MarginProperty property)
    {
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        using Bitmap bitmap = new(10, 10);
        using Graphics graphics = Graphics.FromImage(bitmap);
        Assert.Throws<InvalidEnumArgumentException>("prop", () => renderer.GetMargins(graphics, property));
        Assert.Equal(0, renderer.LastHResult);
    }

    // Scenario: Undefined string identifiers are rejected before making a native query.
    [Theory]
    [InvalidEnumData<StringProperty>]
    public void VisualStyleRenderer_GetString_InvalidProperty_Throws(StringProperty property)
    {
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        Assert.Throws<InvalidEnumArgumentException>("prop", () => renderer.GetString(property));
        Assert.Equal(0, renderer.LastHResult);
    }

    // Scenario: Device-context validation precedes property validation for font and margin queries.
    [Fact]
    public void VisualStyleRenderer_GetFontAndMargins_NullDeviceContext_Throws()
    {
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Normal);
        Assert.Throws<ArgumentNullException>("dc", () => renderer.GetFont(null, (FontProperty)(-1)));
        Assert.Throws<ArgumentNullException>("dc", () => renderer.GetMargins(null, (MarginProperty)(-1)));
        Assert.Equal(0, renderer.LastHResult);
    }

    [Theory]
    [MemberData(nameof(Ctor_VisualStyleElement_TestData))]
    public void VisualStyleRenderer_SetParameters_InvokeStringIntInt_Success(VisualStyleElement element)
    {
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Hot);
        renderer.SetParameters(element.ClassName, element.Part, element.State);
        Assert.Equal(element.ClassName, renderer.Class);
        Assert.Equal(element.Part, renderer.Part);
        Assert.Equal(element.State, renderer.State);
        Assert.Equal(0, renderer.LastHResult);
        Assert.NotEqual(IntPtr.Zero, renderer.Handle);
    }

    [Theory]
    [MemberData(nameof(Ctor_InvalidElement_TestData))]
    public void VisualStyleRenderer_SetParameters_InvalidClassNamePartState_ThrowsArgumentException(VisualStyleElement element)
    {
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Hot);
        Assert.Throws<ArgumentException>(() => renderer.SetParameters(element.ClassName, element.Part, element.State));
    }

    [Theory]
    [MemberData(nameof(Ctor_VisualStyleElement_TestData))]
    public void VisualStyleRenderer_SetParameters_InvokeVisualStyleElement_Success(VisualStyleElement element)
    {
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Hot);
        renderer.SetParameters(element);
        Assert.Equal(element.ClassName, renderer.Class);
        Assert.Equal(element.Part, renderer.Part);
        Assert.Equal(element.State, renderer.State);
        Assert.Equal(0, renderer.LastHResult);
        Assert.NotEqual(IntPtr.Zero, renderer.Handle);
    }

    [Fact]
    public void VisualStyleRenderer_SetParameters_NullElement_ThrowsArgumentNullException()
    {
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Hot);
        Assert.Throws<ArgumentNullException>("element", () => renderer.SetParameters(null));
    }

    [Theory]
    [MemberData(nameof(Ctor_InvalidElement_TestData))]
    public void VisualStyleRenderer_SetParameters_InvalidElement_ThrowsArgumentException(VisualStyleElement element)
    {
        VisualStyleRenderer renderer = new(VisualStyleElement.Button.PushButton.Hot);
        Assert.Throws<ArgumentException>(() => renderer.SetParameters(element));
    }

    [Fact]
    public void VisualStyleRenderer_IsBackgroundPartiallyTransparent_Invoke_ReturnsExpected()
    {
        VisualStyleRenderer renderer = new("BUTTON", 0, 0);
        Assert.False(renderer.IsBackgroundPartiallyTransparent());
    }

    [Fact]
    public void VisualStyleRenderer_GetFont_for_TextFont()
    {
        VisualStyleRenderer renderer = new("TEXTSTYLE", 1, 0);
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);
        using Font font = renderer.GetFont(graphics, FontProperty.TextFont);

        Assert.NotNull(font);
    }

    [Theory]
    [InvalidEnumData<FontProperty>]
    public void VisualStyleRenderer_GetFont_for_InvalidFontProperty(FontProperty value)
    {
        VisualStyleRenderer renderer = new("TEXTSTYLE", 1, 0);
        using Bitmap image = new(10, 10);
        using Graphics graphics = Graphics.FromImage(image);

        Assert.Throws<InvalidEnumArgumentException>("prop", () => renderer.GetFont(graphics, value));
    }
}
