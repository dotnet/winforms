// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests item check event data independently of a control.
/// </summary>
public class ItemCheckEventArgsTests
{
    [Theory]
    [InlineData(0, CheckState.Checked, CheckState.Unchecked, CheckState.Indeterminate)]
    [InlineData(-1, (CheckState)3, (CheckState)(-1), CheckState.Checked)]
    [InlineData(int.MaxValue, CheckState.Indeterminate, CheckState.Checked, (CheckState)3)]
    public void Ctor_AndNewValueSetter_PreserveSuppliedIndexAndStates(
        int index,
        CheckState proposed,
        CheckState current,
        CheckState replacement)
    {
        // The arguments preserve supplied values without applying a control's index or state validation.
        ItemCheckEventArgs args = new(index, proposed, current);
        Assert.Equal(index, args.Index);
        Assert.Equal(proposed, args.NewValue);
        Assert.Equal(current, args.CurrentValue);

        args.NewValue = replacement;

        Assert.Equal(index, args.Index);
        Assert.Equal(replacement, args.NewValue);
        Assert.Equal(current, args.CurrentValue);
    }
}
