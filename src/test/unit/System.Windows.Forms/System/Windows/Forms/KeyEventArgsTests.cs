// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

namespace System.Windows.Forms.Tests;

// NB: doesn't require thread affinity
public class KeyEventArgsTests
{
    public static TheoryData<Keys, Keys, int, Keys> KeyDataCases => new()
    {
        { Keys.None, Keys.None, 0, Keys.None },
        { Keys.A, Keys.A, (int)Keys.A, Keys.None },
        { Keys.Control | Keys.A, Keys.A, (int)Keys.A, Keys.Control },
        { Keys.Alt | Keys.A, Keys.A, (int)Keys.A, Keys.Alt },
        { Keys.Shift | Keys.A, Keys.A, (int)Keys.A, Keys.Shift },
        { Keys.Control, Keys.None, 0, Keys.Control },
        { Keys.Alt, Keys.None, 0, Keys.Alt },
        { Keys.Shift, Keys.None, 0, Keys.Shift },
        { Keys.Control | Keys.Alt | Keys.Shift | Keys.A, Keys.A, (int)Keys.A, Keys.Control | Keys.Alt | Keys.Shift },
        { Keys.ShiftKey | Keys.Control, Keys.ShiftKey, (int)Keys.ShiftKey, Keys.Control },
        { Keys.ControlKey | Keys.Alt, Keys.ControlKey, (int)Keys.ControlKey, Keys.Alt },
        { Keys.Menu | Keys.Shift, Keys.Menu, (int)Keys.Menu, Keys.Shift },
        { (Keys)int.MinValue | Keys.A, Keys.A, (int)Keys.A, (Keys)int.MinValue },
        { (Keys)(-1), Keys.KeyCode, 0xFFFF, Keys.Modifiers },
        { Keys.Apps, Keys.Apps, (int)Keys.Apps, Keys.None },
        { (Keys)0xFF, Keys.None, 0xFF, Keys.None },
        { Keys.Control | Keys.Alt | Keys.Shift | Keys.Apps, Keys.Apps, (int)Keys.Apps, Keys.Control | Keys.Alt | Keys.Shift },
    };

    [Theory]
    [MemberData(nameof(KeyDataCases))]
    public static void Ctor_Keys(Keys keyData, Keys expectedKeyCode, int expectedKeyValue, Keys expectedModifiers)
    {
        // A modifier key's virtual code is not a modifier flag, and an unknown code still has a numeric value.
        KeyEventArgs e = new(keyData);
        Assert.Equal(keyData, e.KeyData);
        Assert.Equal(expectedKeyCode, e.KeyCode);
        Assert.Equal(expectedKeyValue, e.KeyValue);
        Assert.Equal(expectedModifiers, e.Modifiers);
        Assert.Equal(expectedModifiers.HasFlag(Keys.Control), e.Control);
        Assert.Equal(expectedModifiers.HasFlag(Keys.Alt), e.Alt);
        Assert.Equal(expectedModifiers.HasFlag(Keys.Shift), e.Shift);
        Assert.False(e.Handled);
        Assert.False(e.SuppressKeyPress);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Handled_Set_GetReturnsExpected(bool value)
    {
        KeyEventArgs e = new(Keys.A)
        {
            SuppressKeyPress = !value,
            Handled = value
        };
        Assert.Equal(value, e.Handled);
        Assert.Equal(!value, e.SuppressKeyPress);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SuppressKeyPress_Set_GetReturnsExpected(bool value)
    {
        KeyEventArgs e = new(Keys.A)
        {
            Handled = !value,
            SuppressKeyPress = value
        };
        Assert.Equal(value, e.SuppressKeyPress);
        Assert.Equal(value, e.Handled);
    }
}
