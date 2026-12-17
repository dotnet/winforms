// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

namespace System.Windows.Forms.Tests;

// NB: doesn't require thread affinity
public class KeyPressEventArgsTests
{
    [Theory]
    [InlineData('\0')]
    [InlineData('a')]
    [InlineData(char.MaxValue)]
    public static void Ctor_Char(char keyChar)
    {
        // The constructor preserves the supplied UTF-16 code unit without marking it handled.
        KeyPressEventArgs e = new(keyChar);
        Assert.Equal(keyChar, e.KeyChar);
        Assert.False(e.Handled);
    }

    [Theory]
    [InlineData('\0', false)]
    [InlineData('\0', true)]
    [InlineData('a', false)]
    [InlineData('a', true)]
    [InlineData(char.MaxValue, false)]
    [InlineData(char.MaxValue, true)]
    public static void KeyChar_Set_GetReturnsExpected(char value, bool handled)
    {
        // Replacing a character does not change whether the event is handled.
        KeyPressEventArgs e = new('b')
        {
            Handled = handled
        };
        Assert.Equal('b', e.KeyChar);
        e.KeyChar = value;

        Assert.Equal(value, e.KeyChar);
        Assert.Equal(handled, e.Handled);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public static void Handled_Set_GetReturnsExpected(bool value)
    {
        // Handled can be set and reset without changing the character.
        KeyPressEventArgs e = new('a')
        {
            Handled = !value
        };
        Assert.Equal(!value, e.Handled);
        e.Handled = value;

        Assert.Equal(value, e.Handled);
        Assert.Equal('a', e.KeyChar);
    }
}
