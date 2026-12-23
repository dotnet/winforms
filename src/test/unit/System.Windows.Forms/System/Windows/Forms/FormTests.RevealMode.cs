// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel;
using Microsoft.DotNet.RemoteExecutor;

namespace System.Windows.Forms.Tests;

public partial class FormTests
{
#if NET11_0_OR_GREATER
    [WinFormsFact]
    public void Form_FormRevealMode_Default_ResolvesFromApplication()
    {
        // A form without a local value follows the application default and never reports the
        // unresolved Inherit sentinel, even when the application default is itself Inherit.
        FormRevealMode originalDefault = Application.DefaultFormRevealMode;

        try
        {
            using SubForm form = new();

            Application.SetDefaultFormRevealMode(FormRevealMode.Classic);
            Assert.Equal(FormRevealMode.Classic, form.FormRevealMode);

            Application.SetDefaultFormRevealMode(FormRevealMode.Deferred);
            Assert.Equal(FormRevealMode.Deferred, form.FormRevealMode);

            Application.SetDefaultFormRevealMode(FormRevealMode.Inherit);
            FormRevealMode expected = Application.IsFormRevealDeferred ? FormRevealMode.Deferred : FormRevealMode.Classic;
            Assert.Equal(expected, form.FormRevealMode);
            Assert.NotEqual(FormRevealMode.Inherit, form.FormRevealMode);
        }
        finally
        {
            Application.SetDefaultFormRevealMode(originalDefault);
        }
    }

    [WinFormsTheory]
    [InlineData(FormRevealMode.Classic)]
    [InlineData(FormRevealMode.Deferred)]
    public void Form_FormRevealMode_SetExplicit_OverridesApplicationDefault(FormRevealMode mode)
    {
        // A local value wins over the opposite application default.
        FormRevealMode originalDefault = Application.DefaultFormRevealMode;

        try
        {
            using SubForm form = new();
            FormRevealMode otherMode = mode == FormRevealMode.Classic ? FormRevealMode.Deferred : FormRevealMode.Classic;

            Application.SetDefaultFormRevealMode(otherMode);
            form.FormRevealMode = mode;

            Assert.Equal(mode, form.FormRevealMode);
        }
        finally
        {
            Application.SetDefaultFormRevealMode(originalDefault);
        }
    }

    [WinFormsFact]
    public void Form_FormRevealMode_SetInherit_ClearsLocalOverride()
    {
        // Assigning Inherit removes the local value, so the form is no longer serialized and
        // follows later application default changes again.
        FormRevealMode originalDefault = Application.DefaultFormRevealMode;

        try
        {
            using SubForm form = new();
            PropertyDescriptor property = TypeDescriptor.GetProperties(form)[nameof(Form.FormRevealMode)];

            Application.SetDefaultFormRevealMode(FormRevealMode.Deferred);
            form.FormRevealMode = FormRevealMode.Classic;
            Assert.Equal(FormRevealMode.Classic, form.FormRevealMode);
            Assert.True(property.ShouldSerializeValue(form));

            form.FormRevealMode = FormRevealMode.Inherit;

            Assert.Equal(FormRevealMode.Deferred, form.FormRevealMode);
            Assert.False(property.ShouldSerializeValue(form));

            Application.SetDefaultFormRevealMode(FormRevealMode.Classic);
            Assert.Equal(FormRevealMode.Classic, form.FormRevealMode);
        }
        finally
        {
            Application.SetDefaultFormRevealMode(originalDefault);
        }
    }

    [WinFormsTheory]
    [InlineData(int.MaxValue)]
    [InlineData(-2)]
    [InlineData(2)]
    public void Form_FormRevealMode_InvalidValue_ThrowsInvalidEnumArgumentException(int value)
    {
        // Values outside the enum, including just past either end of its range, are rejected
        // without changing the local value or raising a change notification.
        using SubForm form = new();
        PropertyDescriptor property = TypeDescriptor.GetProperties(form)[nameof(Form.FormRevealMode)];
        form.FormRevealMode = FormRevealMode.Classic;

        int callCount = 0;
        form.FormRevealModeChanged += (sender, e) => callCount++;

        Assert.Throws<InvalidEnumArgumentException>(
            "value",
            () => form.FormRevealMode = (FormRevealMode)value);

        Assert.Equal(FormRevealMode.Classic, form.FormRevealMode);
        Assert.True(property.ShouldSerializeValue(form));
        Assert.Equal(0, callCount);
    }

    [WinFormsFact]
    public void Form_FormRevealMode_InheritApplicationDefault_FollowsDarkMode()
    {
        // When the application reveal default is left at Inherit, a form without a local value resolves
        // to Deferred once the application opts into dark mode (unless high contrast disables dark mode)
        // and to Classic otherwise, while a local value still wins. This runs in a child process so the
        // application color mode change cannot leak into other tests.
        RemoteExecutor.Invoke(() =>
        {
            bool darkModeAvailable = !SystemInformation.HighContrast;
            Assert.Equal(FormRevealMode.Inherit, Application.DefaultFormRevealMode);

            using Form form = new();
            Assert.Equal(FormRevealMode.Classic, form.FormRevealMode);

            Application.SetColorMode(SystemColorMode.Dark);
            Assert.Equal(darkModeAvailable ? FormRevealMode.Deferred : FormRevealMode.Classic, form.FormRevealMode);

            form.FormRevealMode = FormRevealMode.Classic;
            Assert.Equal(FormRevealMode.Classic, form.FormRevealMode);

            form.FormRevealMode = FormRevealMode.Inherit;
            Assert.Equal(darkModeAvailable ? FormRevealMode.Deferred : FormRevealMode.Classic, form.FormRevealMode);
        }).Dispose();
    }

    [WinFormsFact]
    public void Form_FormRevealMode_ShouldSerialize_ResetRoundTrips()
    {
        using SubForm form = new();
        PropertyDescriptor property = TypeDescriptor.GetProperties(form)[nameof(Form.FormRevealMode)];

        Assert.False(property.ShouldSerializeValue(form));

        form.FormRevealMode = FormRevealMode.Classic;
        Assert.True(property.ShouldSerializeValue(form));

        property.ResetValue(form);
        Assert.False(property.ShouldSerializeValue(form));
    }

    [WinFormsFact]
    public void Form_FormRevealModeChanged_RaisedOnlyWhenEffectiveValueChanges()
    {
        using SubForm form = new();
        form.FormRevealMode = FormRevealMode.Classic;

        int callCount = 0;
        object eventSender = null;
        EventArgs eventArgs = null;
        EventHandler handler = (sender, e) =>
        {
            callCount++;
            eventSender = sender;
            eventArgs = e;
        };
        form.FormRevealModeChanged += handler;

        // Changing the effective value raises the event.
        form.FormRevealMode = FormRevealMode.Deferred;
        Assert.Equal(1, callCount);
        Assert.Same(form, eventSender);
        Assert.Same(EventArgs.Empty, eventArgs);

        // Setting the same effective value again does not raise the event.
        form.FormRevealMode = FormRevealMode.Deferred;
        Assert.Equal(1, callCount);

        // After removing the handler no further notifications are raised.
        form.FormRevealModeChanged -= handler;
        form.FormRevealMode = FormRevealMode.Classic;
        Assert.Equal(1, callCount);
    }

    [WinFormsTheory]
    [InlineData(FormRevealMode.Classic)]
    [InlineData(FormRevealMode.Deferred)]
    public void Form_FormRevealModeChanged_LocalValueMatchingApplicationDefault_RaisedOnlyForEffectiveChange(FormRevealMode applicationDefault)
    {
        // Storing or clearing a local value that equals the resolved application default does not
        // change the effective value, so no notification is raised; clearing a different local
        // value through Inherit does change it and is reported.
        FormRevealMode originalDefault = Application.DefaultFormRevealMode;

        try
        {
            Application.SetDefaultFormRevealMode(applicationDefault);
            FormRevealMode otherMode = applicationDefault == FormRevealMode.Classic ? FormRevealMode.Deferred : FormRevealMode.Classic;

            using SubForm form = new();
            PropertyDescriptor property = TypeDescriptor.GetProperties(form)[nameof(Form.FormRevealMode)];
            int callCount = 0;
            form.FormRevealModeChanged += (sender, e) => callCount++;

            form.FormRevealMode = FormRevealMode.Inherit;
            Assert.Equal(applicationDefault, form.FormRevealMode);
            Assert.False(property.ShouldSerializeValue(form));
            Assert.Equal(0, callCount);

            form.FormRevealMode = applicationDefault;
            Assert.Equal(applicationDefault, form.FormRevealMode);
            Assert.True(property.ShouldSerializeValue(form));
            Assert.Equal(0, callCount);

            form.FormRevealMode = FormRevealMode.Inherit;
            Assert.Equal(applicationDefault, form.FormRevealMode);
            Assert.False(property.ShouldSerializeValue(form));
            Assert.Equal(0, callCount);

            form.FormRevealMode = otherMode;
            Assert.Equal(otherMode, form.FormRevealMode);
            Assert.Equal(1, callCount);

            form.FormRevealMode = FormRevealMode.Inherit;
            Assert.Equal(applicationDefault, form.FormRevealMode);
            Assert.False(property.ShouldSerializeValue(form));
            Assert.Equal(2, callCount);
        }
        finally
        {
            Application.SetDefaultFormRevealMode(originalDefault);
        }
    }

    [WinFormsTheory]
    [InlineData(FormRevealMode.Classic)]
    [InlineData(FormRevealMode.Deferred)]
    public void Form_FormRevealMode_OwnedForm_DoesNotInheritFromOwner(FormRevealMode ownerMode)
    {
        // An owned form resolves its reveal mode from the application default, not from its owner,
        // and changing the owner's value does not notify the owned form.
        FormRevealMode originalDefault = Application.DefaultFormRevealMode;

        try
        {
            FormRevealMode applicationDefault = ownerMode == FormRevealMode.Classic ? FormRevealMode.Deferred : FormRevealMode.Classic;
            Application.SetDefaultFormRevealMode(applicationDefault);

            using SubForm owner = new() { FormRevealMode = ownerMode };
            using SubForm owned = new();
            int callCount = 0;
            owned.FormRevealModeChanged += (sender, e) => callCount++;

            owned.Owner = owner;

            Assert.Same(owner, owned.Owner);
            Assert.Equal(ownerMode, owner.FormRevealMode);
            Assert.Equal(applicationDefault, owned.FormRevealMode);

            owner.FormRevealMode = applicationDefault;
            owner.FormRevealMode = ownerMode;

            Assert.Equal(applicationDefault, owned.FormRevealMode);
            Assert.Equal(0, callCount);
        }
        finally
        {
            Application.SetDefaultFormRevealMode(originalDefault);
        }
    }

    [WinFormsTheory]
    [InlineData(FormRevealMode.Classic)]
    [InlineData(FormRevealMode.Deferred)]
    public void Form_FormRevealMode_NonTopLevelChildForm_DoesNotInheritFromParent(FormRevealMode parentMode)
    {
        // A non-top-level form hosted in another form's control collection resolves its reveal mode
        // from the application default, not from its parent form, and parent changes do not notify it.
        FormRevealMode originalDefault = Application.DefaultFormRevealMode;

        try
        {
            FormRevealMode applicationDefault = parentMode == FormRevealMode.Classic ? FormRevealMode.Deferred : FormRevealMode.Classic;
            Application.SetDefaultFormRevealMode(applicationDefault);

            using SubForm parent = new() { FormRevealMode = parentMode };
            using SubForm child = new() { TopLevel = false };
            int callCount = 0;
            child.FormRevealModeChanged += (sender, e) => callCount++;

            parent.Controls.Add(child);

            Assert.Same(parent, child.Parent);
            Assert.Equal(parentMode, parent.FormRevealMode);
            Assert.Equal(applicationDefault, child.FormRevealMode);

            parent.FormRevealMode = applicationDefault;
            parent.FormRevealMode = parentMode;

            Assert.Equal(applicationDefault, child.FormRevealMode);
            Assert.Equal(0, callCount);
        }
        finally
        {
            Application.SetDefaultFormRevealMode(originalDefault);
        }
    }

    [WinFormsFact]
    public void Form_FormRevealMode_Deferred_ShowDoesNotRemainCloaked()
    {
        FormRevealMode originalDefault = Application.DefaultFormRevealMode;

        try
        {
            Application.SetDefaultFormRevealMode(FormRevealMode.Deferred);

            using SubForm form = new();
            Assert.Equal(FormRevealMode.Deferred, form.FormRevealMode);

            form.Show();

            // A deferred form is cloaked while it paints its first frame and is revealed from the
            // posted OnShown callback; pump the message queue so that reveal runs. Regardless of
            // whether the DWM cloak actually engaged in this environment, the form must never be
            // left cloaked once shown.
            Application.DoEvents();

            Assert.True(form.Visible);
            Assert.False(form.DeferredAppearanceCloaked);
        }
        finally
        {
            Application.SetDefaultFormRevealMode(originalDefault);
        }
    }
#endif
}
