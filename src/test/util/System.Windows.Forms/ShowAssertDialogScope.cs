// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Windows.Forms.Primitives;

namespace System;

/// <summary>
///  Scope for enabling / disabling the ShowAssertDialog Switch.
///  Use in a <see langword="using"/> statement.
/// </summary>
public readonly ref struct ShowAssertDialogScope
{
    private readonly AppContextSwitchScope _switchScope;

    public ShowAssertDialogScope(bool enable)
    {
        // Prevent multiple ShowAssertDialogScopes from running simultaneously. Using Monitor to allow recursion on
        // the same thread.
        Monitor.Enter(typeof(ShowAssertDialogScope));
        _switchScope = new(WinFormsAppContextSwitchNames.ShowAssertDialog, GetDefaultValue, enable);
    }

    public void Dispose()
    {
        try
        {
            _switchScope.Dispose();
        }
        finally
        {
            Monitor.Exit(typeof(ShowAssertDialogScope));
        }
    }

    public static bool GetDefaultValue() =>
        typeof(LocalAppContextSwitches).TestAccessor
            .CreateDelegate<Func<string, bool>>("GetSwitchDefaultValue")(WinFormsAppContextSwitchNames.ShowAssertDialog);
}
