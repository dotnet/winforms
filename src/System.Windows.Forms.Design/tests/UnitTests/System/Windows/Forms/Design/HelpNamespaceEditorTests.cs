// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Globalization;
using System.Reflection;

namespace System.Windows.Forms.Design.Tests;

public class HelpNamespaceEditorTests
{
    [Theory]
    [InlineData("en-US")]
    [InlineData("fr-FR")]
    public void HelpNamespaceEditor_InitializeDialog_SetsLocalizedHelpFileFilterAndTitle(string uiCulture)
    {
        // The HelpProvider.HelpNamespace editor replaces the generic filter and title of its base file name
        // editor with the help file filter and title localized for the current UI culture. The dialog is
        // initialized through the base class virtual, which is how the editor's EditValue reaches it.
        using ThreadCultureChange cultureChange = new(newCulture: null, new CultureInfo(uiCulture));
        HelpNamespaceEditor editor = new();
        using OpenFileDialog openFileDialog = new();

        typeof(FileNameEditor)
            .GetMethod("InitializeDialog", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(editor, [openFileDialog]);

        openFileDialog.Filter.Should().Be(SR.HelpProviderEditorFilter);
        openFileDialog.Title.Should().Be(SR.HelpProviderEditorTitle);

        if (uiCulture == "fr-FR")
        {
            openFileDialog.Filter.Should().NotBe(SR.ResourceManager.GetString(nameof(SR.HelpProviderEditorFilter), CultureInfo.InvariantCulture));
            openFileDialog.Title.Should().NotBe(SR.ResourceManager.GetString(nameof(SR.HelpProviderEditorTitle), CultureInfo.InvariantCulture));
        }
    }
}
