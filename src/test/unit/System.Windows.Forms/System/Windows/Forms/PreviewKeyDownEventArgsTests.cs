// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

namespace System.Windows.Forms.Tests;

// NB: doesn't require thread affinity
public class PreviewKeyDownEventArgsTests
{
    [Theory]
    [MemberData(nameof(KeyEventArgsTests.KeyDataCases), MemberType = typeof(KeyEventArgsTests))]
    public static void Ctor_Keys(Keys keyData, Keys expectedKeyCode, int expectedKeyValue, Keys expectedModifiers)
    {
        // The preview retains the raw key data while exposing the key code and modifiers separately.
        PreviewKeyDownEventArgs e = new(keyData);
        Assert.Equal(keyData, e.KeyData);
        Assert.Equal(expectedKeyCode, e.KeyCode);
        Assert.Equal(expectedKeyValue, e.KeyValue);
        Assert.Equal(expectedModifiers, e.Modifiers);
        Assert.Equal(expectedModifiers.HasFlag(Keys.Control), e.Control);
        Assert.Equal(expectedModifiers.HasFlag(Keys.Alt), e.Alt);
        Assert.Equal(expectedModifiers.HasFlag(Keys.Shift), e.Shift);
        Assert.False(e.IsInputKey);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public static void IsInputKey_Set_GetReturnsExpected(bool value)
    {
        // A handler can opt in to input handling and can also clear a previous opt-in.
        PreviewKeyDownEventArgs e = new(Keys.A)
        {
            IsInputKey = !value
        };

        e.IsInputKey = value;

        Assert.Equal(value, e.IsInputKey);
    }
}
