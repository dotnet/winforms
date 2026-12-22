// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

// Application.OpenForms is process-wide, so every test asserts relative to a baseline
// snapshot and only inspects the forms it creates.
public class FormCollectionTests
{
    [WinFormsFact]
    public void FormCollection_ShowAndClose_AddsFormOnceAndRemovesIt()
    {
        // Showing a form adds exactly one entry that can be read back by index and through
        // enumeration; closing the form removes that entry again.
        FormCollection forms = Application.OpenForms;
        int baselineCount = forms.Count;

        using Form form = CreateForm();
        Assert.Equal(0, Occurrences(form));
        int occurrencesInFormClosed = -1;
        form.FormClosed += (sender, e) => occurrencesInFormClosed = Occurrences(form);

        form.Show();

        Assert.Equal(baselineCount + 1, forms.Count);
        Assert.Equal(1, Occurrences(form));
        Assert.Same(form, forms[IndexOf(form)]);
        AssertIndexerMatchesEnumeration();

        form.Close();

        // The entry is already gone when FormClosed subscribers run, not only after disposal.
        Assert.Equal(0, occurrencesInFormClosed);
        Assert.True(form.IsDisposed);
        Assert.Equal(baselineCount, forms.Count);
        Assert.Equal(0, Occurrences(form));
    }

    [WinFormsFact]
    public void FormCollection_IntIndexer_FollowsOpenOrderAndReindexesAfterClose()
    {
        // Forms are listed in the order they were opened, and closing an earlier form
        // shifts later forms down so index lookups stay consistent with enumeration.
        FormCollection forms = Application.OpenForms;
        List<Form> baseline = [.. forms.Cast<Form>()];

        using Form first = CreateForm();
        using Form second = CreateForm();
        first.Show();
        second.Show();

        Assert.Equal([.. baseline, first, second], forms.Cast<Form>());
        AssertIndexerMatchesEnumeration();
        Assert.Same(first, forms[baseline.Count]);
        Assert.Same(second, forms[baseline.Count + 1]);

        first.Close();

        Assert.Equal([.. baseline, second], forms.Cast<Form>());
        AssertIndexerMatchesEnumeration();
        Assert.Same(second, forms[baseline.Count]);
    }

    [WinFormsFact]
    public void FormCollection_IntIndexer_OutOfRange_ThrowsArgumentOutOfRangeException()
    {
        // Index lookups outside the current bounds are rejected rather than returning null.
        FormCollection forms = Application.OpenForms;

        Assert.Throws<ArgumentOutOfRangeException>(() => forms[-1]);
        Assert.Throws<ArgumentOutOfRangeException>(() => forms[forms.Count]);
    }

    [WinFormsFact]
    public void FormCollection_StringIndexer_FindsOpenFormCaseInsensitively()
    {
        // Name lookup ignores case, returns null for null or unknown names, and tracks
        // the form's current Name rather than the name it had when it was opened.
        FormCollection forms = Application.OpenForms;
        string name = UniqueName();

        using Form form = CreateForm(name);
        Assert.Null(forms[name]);

        form.Show();

        Assert.Same(form, forms[name]);
        Assert.Same(form, forms[name.ToUpperInvariant()]);
        Assert.Same(form, forms[name.ToLowerInvariant()]);
        Assert.Null(forms[(string?)null]);
        Assert.Null(forms[UniqueName()]);

        string newName = UniqueName();
        form.Name = newName;

        Assert.Null(forms[name]);
        Assert.Same(form, forms[newName]);

        form.Close();

        Assert.Null(forms[newName]);
    }

    [WinFormsFact]
    public void FormCollection_StringIndexer_DuplicateNames_ReturnsEarliestOpenForm()
    {
        // When several open forms share a name, the earliest opened form wins; once it
        // closes, the next form with that name is returned.
        FormCollection forms = Application.OpenForms;
        string name = UniqueName();

        using Form first = CreateForm(name);
        using Form second = CreateForm(name);
        first.Show();
        second.Show();

        Assert.Same(first, forms[name]);

        first.Close();

        Assert.Same(second, forms[name]);
    }

    [WinFormsFact]
    public void FormCollection_HideAndShowAgain_KeepsSingleEntry()
    {
        // Hiding a form keeps it in the collection, and showing it again must not add a
        // second entry for the same form.
        FormCollection forms = Application.OpenForms;
        int baselineCount = forms.Count;

        using Form form = CreateForm();
        form.Show();
        form.Hide();

        Assert.False(form.Visible);
        Assert.Equal(baselineCount + 1, forms.Count);
        Assert.Equal(1, Occurrences(form));

        form.Show();

        Assert.True(form.Visible);
        Assert.Equal(baselineCount + 1, forms.Count);
        Assert.Equal(1, Occurrences(form));
    }

    [WinFormsTheory]
    [InlineData(nameof(Form.ShowInTaskbar))]
    [InlineData(nameof(Form.RightToLeft))]
    [InlineData(nameof(RecreatableForm.RecreateHandle))]
    public void FormCollection_HandleRecreation_KeepsSingleEntry(string trigger)
    {
        // Recreating the native window of an open form, either through a property that
        // requires a new handle or an explicit request, must neither remove the form nor
        // add a duplicate entry.
        FormCollection forms = Application.OpenForms;
        int baselineCount = forms.Count;

        using RecreatableForm form = new() { ShowInTaskbar = false };
        form.Show();
        nint originalHandle = form.Handle;
        int originalIndex = IndexOf(form);

        switch (trigger)
        {
            case nameof(Form.ShowInTaskbar):
                form.ShowInTaskbar = true;
                break;
            case nameof(Form.RightToLeft):
                form.RightToLeft = RightToLeft.Yes;
                break;
            default:
                form.RecreateHandle();
                break;
        }

        Assert.True(form.IsHandleCreated);
        Assert.NotEqual(originalHandle, form.Handle);

        // The form must stay listed while its old window is destroyed, not be removed and re-added.
        Assert.Equal([1], form.OccurrencesWhenHandleDestroyed);
        Assert.Equal(baselineCount + 1, forms.Count);
        Assert.Equal(1, Occurrences(form));
        Assert.Equal(originalIndex, IndexOf(form));

        form.Close();

        Assert.Equal(baselineCount, forms.Count);
        Assert.Equal(0, Occurrences(form));
    }

    [WinFormsFact]
    public void FormCollection_HandleCreatedWithoutShow_DoesNotAddForm()
    {
        // Creating a form's native window without showing it does not make the form an
        // open form, and destroying that window leaves the collection unchanged.
        FormCollection forms = Application.OpenForms;
        int baselineCount = forms.Count;

        Form form = CreateForm();
        try
        {
            Assert.NotEqual(0, (nint)form.Handle);

            Assert.Equal(baselineCount, forms.Count);
            Assert.Equal(0, Occurrences(form));
        }
        finally
        {
            form.Dispose();
        }

        Assert.Equal(baselineCount, forms.Count);
    }

    [WinFormsFact]
    public void FormCollection_DisposeShownFormWithoutClose_RemovesIt()
    {
        // Disposing an open form destroys its window, which removes it from the
        // collection even though Close was never called.
        FormCollection forms = Application.OpenForms;
        int baselineCount = forms.Count;

        Form form = CreateForm();
        try
        {
            form.Show();
            Assert.Equal(1, Occurrences(form));
        }
        finally
        {
            form.Dispose();
        }

        Assert.Equal(baselineCount, forms.Count);
        Assert.Equal(0, Occurrences(form));
    }

    [WinFormsFact]
    public void FormCollection_CloseOwner_RemovesOwnedForms()
    {
        // Closing an owner form also closes the forms it owns, so both disappear from
        // the collection.
        FormCollection forms = Application.OpenForms;
        int baselineCount = forms.Count;

        using Form owner = CreateForm();
        using Form owned = CreateForm();
        int ownedOccurrencesInFormClosed = -1;
        owned.FormClosed += (sender, e) => ownedOccurrencesInFormClosed = Occurrences(owned);
        owner.Show();
        owned.Owner = owner;
        owned.Show();

        Assert.Equal(baselineCount + 2, forms.Count);
        Assert.Equal(1, Occurrences(owned));

        owner.Close();

        Assert.Equal(0, ownedOccurrencesInFormClosed);
        Assert.Equal(baselineCount, forms.Count);
        Assert.Equal(0, Occurrences(owner));
        Assert.Equal(0, Occurrences(owned));
    }

    [WinFormsFact]
    public void FormCollection_ShowDialog_ListsFormOnlyWhileModal()
    {
        // A modal dialog is an open form while its modal loop runs and is removed once
        // the dialog closes, even though the dialog itself is not disposed.
        FormCollection forms = Application.OpenForms;
        int baselineCount = forms.Count;
        int countWhileShown = -1;
        int occurrencesWhileShown = -1;
        Form? lookedUpByName = null;
        string name = UniqueName();

        using Form dialog = CreateForm(name);
        dialog.Shown += (sender, e) =>
        {
            countWhileShown = forms.Count;
            occurrencesWhileShown = Occurrences(dialog);
            lookedUpByName = forms[name];
            dialog.DialogResult = DialogResult.OK;
        };

        Assert.Equal(DialogResult.OK, dialog.ShowDialog());

        Assert.Equal(baselineCount + 1, countWhileShown);
        Assert.Equal(1, occurrencesWhileShown);
        Assert.Same(dialog, lookedUpByName);
        Assert.False(dialog.IsDisposed);
        Assert.Equal(baselineCount, forms.Count);
        Assert.Equal(0, Occurrences(dialog));
        Assert.Null(forms[name]);
    }

    private static Form CreateForm(string? name = null) => new()
    {
        Name = name ?? UniqueName(),
        ShowInTaskbar = false
    };

    private static string UniqueName() => $"OpenForm_{Guid.NewGuid():N}";

    private static int Occurrences(Form form) => Application.OpenForms.Cast<Form>().Count(f => f == form);

    private static int IndexOf(Form form)
    {
        FormCollection forms = Application.OpenForms;
        for (int i = 0; i < forms.Count; i++)
        {
            if (forms[i] == form)
            {
                return i;
            }
        }

        return -1;
    }

    private static void AssertIndexerMatchesEnumeration()
    {
        FormCollection forms = Application.OpenForms;
        List<Form> enumerated = [.. forms.Cast<Form>()];
        Assert.Equal(enumerated.Count, forms.Count);
        for (int i = 0; i < enumerated.Count; i++)
        {
            Assert.Same(enumerated[i], forms[i]);
        }
    }

    private class RecreatableForm : Form
    {
        public List<int> OccurrencesWhenHandleDestroyed { get; } = [];

        public new void RecreateHandle() => base.RecreateHandle();

        protected override void OnHandleDestroyed(EventArgs e)
        {
            base.OnHandleDestroyed(e);
            OccurrencesWhenHandleDestroyed.Add(Occurrences(this));
        }
    }
}
