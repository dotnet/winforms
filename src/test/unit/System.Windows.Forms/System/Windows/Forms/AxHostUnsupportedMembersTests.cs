// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Drawing;
using System.Reflection;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the compatibility behavior of Control members hidden by <see cref="AxHost"/>.
/// </summary>
public class AxHostUnsupportedMembersTests
{
    private const BindingFlags DeclaredInstanceMembers =
        BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly;

    // Scenario: ActiveX hosts hide the bitmap-capture method from IntelliSense.
    [Fact]
    public void AxHost_DrawToBitmap_IsHiddenFromEditorBrowsing()
    {
        MethodInfo? method = typeof(AxHost).GetMethod(nameof(AxHost.DrawToBitmap), DeclaredInstanceMembers);

        Assert.NotNull(method);
        Assert.Equal(EditorBrowsableState.Never, method.GetCustomAttribute<EditorBrowsableAttribute>()?.State);
    }

    // Scenario: A missing bitmap is rejected before the host tries to create a window.
    [WinFormsFact]
    public void AxHost_DrawToBitmap_NullBitmap_ThrowsArgumentNullException()
    {
        using SubAxHost host = new();

        Assert.Throws<ArgumentNullException>("bitmap", () => host.DrawToBitmap(null!, new Rectangle(0, 0, 1, 1)));
        Assert.False(host.IsHandleCreated);
    }

    // Scenario: A negative origin or nonpositive size is rejected before window creation.
    [WinFormsTheory]
    [InlineData(-1, 0, 1, 1)]
    [InlineData(0, -1, 1, 1)]
    [InlineData(0, 0, 0, 1)]
    [InlineData(0, 0, 1, 0)]
    public void AxHost_DrawToBitmap_InvalidBounds_ThrowsArgumentException(int x, int y, int width, int height)
    {
        using SubAxHost host = new();
        using Bitmap bitmap = new(1, 1);

        Assert.Throws<ArgumentException>("targetBounds", () => host.DrawToBitmap(bitmap, new Rectangle(x, y, width, height)));
        Assert.False(host.IsHandleCreated);
    }

    // Scenario: Valid input still attempts the base fallback without promising an ActiveX rendering result.
    [WinFormsFact]
    public void AxHost_DrawToBitmap_ValidInput_AttemptsHandleCreation()
    {
        using SubAxHost host = new();
        using Bitmap bitmap = new(1, 1);

        Assert.Same(
            host.HandleCreationFailure,
            Assert.Throws<InvalidOperationException>(() => host.DrawToBitmap(bitmap, new Rectangle(0, 0, 1, 1))));
    }

    // Scenario: These managed properties remain callable but are hidden from browsing.
    [Theory]
    [InlineData(nameof(AxHost.BackColor))]
    [InlineData(nameof(AxHost.BackgroundImage))]
    [InlineData(nameof(AxHost.BackgroundImageLayout))]
    [InlineData(nameof(AxHost.ImeMode))]
    [InlineData(nameof(AxHost.Cursor))]
    [InlineData(nameof(AxHost.Enabled))]
    [InlineData(nameof(AxHost.Font))]
    [InlineData(nameof(AxHost.ForeColor))]
    [InlineData(nameof(AxHost.RightToLeft))]
    [InlineData(nameof(AxHost.Text))]
    public void AxHost_HiddenProperty_IsNotBrowsable(string propertyName)
    {
        PropertyInfo? property = typeof(AxHost).GetProperty(propertyName, DeclaredInstanceMembers);

        Assert.NotNull(property);
        Assert.Equal(BrowsableAttribute.No, property.GetCustomAttribute<BrowsableAttribute>());
        Assert.Equal(EditorBrowsableState.Never, property.GetCustomAttribute<EditorBrowsableAttribute>()?.State);
    }

    // Scenario: The designer sees supported events but does not offer AxHost's unsupported Control events.
    [WinFormsFact]
    public void AxHost_BrowsableEvents_ExcludeShadowedControlEvents()
    {
        using SubAxHost host = new();

        EventDescriptorCollection browsableEvents = TypeDescriptor.GetEvents(host, [BrowsableAttribute.Yes]);
        EventInfo[] shadowedEvents =
        [
            .. typeof(AxHost).GetEvents(DeclaredInstanceMembers).Where(e => typeof(Control).GetEvent(e.Name) is not null)
        ];

        Assert.NotNull(browsableEvents[nameof(AxHost.Enter)]);
        Assert.NotEmpty(shadowedEvents);
        Assert.All(shadowedEvents, e =>
        {
            Assert.Equal(BrowsableAttribute.No, e.GetCustomAttribute<BrowsableAttribute>());
            Assert.Equal(EditorBrowsableState.Never, e.GetCustomAttribute<EditorBrowsableAttribute>()?.State);
            Assert.Null(browsableEvents[e.Name]);
        });
        Assert.False(host.IsHandleCreated);
    }

    // Scenario: Removing a handler through AxHost does not unsubscribe it from Control.Click.
    [WinFormsFact]
    public void AxHost_Click_Remove_LeavesControlHandlerSubscribed()
    {
        using SubAxHost host = new();
        Control control = host;
        int callCount = 0;
        EventHandler handler = (_, _) => callCount++;
        control.Click += handler;

        host.Click -= handler;
        host.RaiseClick();

        Assert.Equal(1, callCount);
        Assert.False(host.IsHandleCreated);
    }

    // Scenario: Setting the hidden Boolean property overrides the parent's inherited direction.
    [WinFormsTheory]
    [InlineData(true, RightToLeft.No, RightToLeft.Yes)]
    [InlineData(false, RightToLeft.Yes, RightToLeft.No)]
    public void AxHost_RightToLeft_Set_OverridesInheritedDirection(bool value, RightToLeft parentDirection, RightToLeft expected)
    {
        using Panel parent = new() { RightToLeft = parentDirection };
        using SubAxHost host = new();
        Control control = host;
        parent.Controls.Add(host);
        Assert.Equal(parentDirection, control.RightToLeft);
        Assert.NotEqual(value, host.RightToLeft);

        host.RightToLeft = value;

        Assert.Equal(expected, control.RightToLeft);
        Assert.Equal(value, host.RightToLeft);
        Assert.False(host.IsHandleCreated);
    }

    // Scenario: AxHost.Enabled and Control.Enabled share the same state.
    [WinFormsFact]
    public void AxHost_Enabled_Set_UpdatesControlProperty()
    {
        using SubAxHost host = new();
        Control control = host;

        host.Enabled = false;
        Assert.False(control.Enabled);

        control.Enabled = true;
        Assert.True(host.Enabled);
        Assert.False(host.IsHandleCreated);
    }

    // Scenario: Setting or clearing Text through Control updates the host without raising Control.TextChanged.
    [WinFormsFact]
    public void AxHost_Text_SetThroughControl_DoesNotRaiseTextChanged()
    {
        using SubAxHost host = new();
        Control control = host;
        int callCount = 0;
        control.TextChanged += (_, _) => callCount++;

        control.Text = "Text";
        Assert.Equal("Text", host.Text);
        control.Text = null;
        Assert.Empty(control.Text);
        Assert.Equal(0, callCount);
        Assert.False(host.IsHandleCreated);
    }

    /// <summary>
    ///  Provides an unactivated host so tests do not depend on a registered ActiveX control.
    /// </summary>
    private sealed class SubAxHost() : AxHost("00000000-0000-0000-0000-000000000000")
    {
        public InvalidOperationException HandleCreationFailure { get; } = new("Unexpected handle creation.");

        /// <inheritdoc/>
        protected override void CreateHandle() => throw HandleCreationFailure;

        public void RaiseClick() => OnClick(EventArgs.Empty);
    }
}
