// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.DotNet.RemoteExecutor;

namespace System.Windows.Forms.Tests;

// Application.UseWaitCursor is process-wide state that also touches every open form, so each test runs in its
// own process and restores the property when it finishes.
public class ApplicationUseWaitCursorTests
{
    [WinFormsFact]
    public void Application_UseWaitCursor_Default_IsFalse()
    {
        // A fresh application starts without the wait cursor.
        RemoteExecutor.Invoke(() =>
        {
            Assert.False(Application.UseWaitCursor);
        }).Dispose();
    }

    [WinFormsFact]
    public void Application_UseWaitCursor_Set_AppliesToOpenFormsAndNestedChildren()
    {
        // Turning the wait cursor on and off updates every open form and all of its nested child controls, and is
        // reflected by Application.UseWaitCursor. Forms that were never shown, and controls outside any open form,
        // are not in Application.OpenForms and keep their own setting. A cursor the application set explicitly is
        // hidden by the wait cursor and comes back when the wait cursor is turned off.
        RemoteExecutor.Invoke(() =>
        {
            using Form first = CreateForm();
            using Panel panel = new();
            using Button nestedButton = new();
            panel.Controls.Add(nestedButton);
            first.Controls.Add(panel);

            using Form second = CreateForm();
            second.Cursor = Cursors.Cross;
            using Button secondButton = new();
            second.Controls.Add(secondButton);

            using Form neverShown = CreateForm();
            using Control standalone = new();

            try
            {
                first.Show();
                second.Show();
                Assert.Equal(2, Application.OpenForms.Count);

                Application.UseWaitCursor = true;

                Assert.True(Application.UseWaitCursor);
                foreach (Control control in new Control[] { first, panel, nestedButton, second, secondButton })
                {
                    Assert.True(control.UseWaitCursor);
                    Assert.Same(Cursors.WaitCursor, control.Cursor);
                }

                Assert.False(neverShown.UseWaitCursor);
                Assert.False(standalone.UseWaitCursor);
                Assert.Same(Cursors.Default, neverShown.Cursor);

                // Setting the same value again keeps the state unchanged.
                Application.UseWaitCursor = true;
                Assert.True(Application.UseWaitCursor);
                Assert.True(first.UseWaitCursor);
                Assert.True(nestedButton.UseWaitCursor);

                Application.UseWaitCursor = false;

                Assert.False(Application.UseWaitCursor);
                foreach (Control control in new Control[] { first, panel, nestedButton })
                {
                    Assert.False(control.UseWaitCursor);
                    Assert.Same(Cursors.Default, control.Cursor);
                }

                foreach (Control control in new Control[] { second, secondButton })
                {
                    Assert.False(control.UseWaitCursor);
                    Assert.Same(Cursors.Cross, control.Cursor);
                }

                // Clearing again is harmless.
                Application.UseWaitCursor = false;
                Assert.False(Application.UseWaitCursor);
                Assert.False(second.UseWaitCursor);
            }
            finally
            {
                Application.UseWaitCursor = false;
            }
        }).Dispose();
    }

    [WinFormsFact]
    public void Application_UseWaitCursor_SetFalse_OverridesWaitCursorSetDirectlyOnOpenForm()
    {
        // A form can opt into the wait cursor by itself without changing the application-wide value, but setting
        // Application.UseWaitCursor to false resets every open form, including that one.
        RemoteExecutor.Invoke(() =>
        {
            using Form form = CreateForm();
            using Button button = new();
            form.Controls.Add(button);

            try
            {
                form.Show();
                form.UseWaitCursor = true;

                Assert.False(Application.UseWaitCursor);
                Assert.True(form.UseWaitCursor);
                Assert.True(button.UseWaitCursor);

                Application.UseWaitCursor = false;

                Assert.False(Application.UseWaitCursor);
                Assert.False(form.UseWaitCursor);
                Assert.False(button.UseWaitCursor);
                Assert.Same(Cursors.Default, form.Cursor);
            }
            finally
            {
                Application.UseWaitCursor = false;
            }
        }).Dispose();
    }

    [WinFormsFact]
    public void Application_UseWaitCursor_True_AppliesToFormsOpenedLater()
    {
        // While the wait cursor is on, a form picks it up when it is first shown (not when it is constructed), whether
        // it was created before or after the wait cursor was turned on. Once the wait cursor is turned off, forms
        // shown afterwards do not use it, whether they were created before or after it was turned off.
        RemoteExecutor.Invoke(() =>
        {
            using Form createdBefore = CreateForm();
            using Button createdBeforeButton = new();
            createdBefore.Controls.Add(createdBeforeButton);

            try
            {
                Application.UseWaitCursor = true;

                using Form createdWhileOn = CreateForm();
                using Form shownAfterReset = CreateForm();

                // Not open yet, so neither the setter nor construction applies the wait cursor.
                Assert.False(createdBefore.UseWaitCursor);
                Assert.False(createdWhileOn.UseWaitCursor);
                Assert.False(shownAfterReset.UseWaitCursor);

                createdBefore.Show();
                Assert.True(createdBefore.UseWaitCursor);
                Assert.True(createdBeforeButton.UseWaitCursor);
                Assert.Same(Cursors.WaitCursor, createdBefore.Cursor);

                createdWhileOn.Show();
                Assert.True(createdWhileOn.UseWaitCursor);

                Application.UseWaitCursor = false;
                Assert.False(createdBefore.UseWaitCursor);
                Assert.False(createdWhileOn.UseWaitCursor);

                using Form createdAfterReset = CreateForm();
                shownAfterReset.Show();
                createdAfterReset.Show();

                Assert.False(Application.UseWaitCursor);
                Assert.False(shownAfterReset.UseWaitCursor);
                Assert.False(createdAfterReset.UseWaitCursor);
                Assert.Same(Cursors.Default, createdAfterReset.Cursor);
            }
            finally
            {
                Application.UseWaitCursor = false;
            }
        }).Dispose();
    }

    [WinFormsFact]
    public void Application_UseWaitCursor_Set_AppliesToHiddenOpenFormsButNotClosedForms()
    {
        // A form that was shown and then hidden is still an open form and follows the application-wide wait cursor.
        // A form that was closed has left Application.OpenForms and is no longer updated.
        RemoteExecutor.Invoke(() =>
        {
            using Form hidden = CreateForm();
            using Form closed = CreateForm();

            try
            {
                hidden.Show();
                hidden.Hide();
                closed.Show();
                closed.Close();

                Assert.False(hidden.Visible);
                Assert.Contains(hidden, Application.OpenForms.Cast<Form>());
                Assert.DoesNotContain(closed, Application.OpenForms.Cast<Form>());

                Application.UseWaitCursor = true;

                Assert.True(hidden.UseWaitCursor);
                Assert.False(closed.UseWaitCursor);

                Application.UseWaitCursor = false;

                Assert.False(hidden.UseWaitCursor);
                Assert.False(closed.UseWaitCursor);
            }
            finally
            {
                Application.UseWaitCursor = false;
            }
        }).Dispose();
    }

    private static Form CreateForm() => new()
    {
        ShowInTaskbar = false
    };
}
