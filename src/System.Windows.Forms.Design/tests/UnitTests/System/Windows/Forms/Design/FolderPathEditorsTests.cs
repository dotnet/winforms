// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Globalization;
using System.Reflection;

namespace System.Windows.Forms.Design.Tests;

public class FolderPathEditorsTests
{
    [Theory]
    [InlineData("en-US")]
    [InlineData("fr-FR")]
    public void InitialDirectoryEditor_InitializeDialog_SetsLocalizedInitialDirectoryDescription(string uiCulture)
    {
        // The editor for dialog InitialDirectory properties labels the folder browser, in the current UI
        // culture, so the user knows they are picking the folder the dialog starts in.
        using ThreadCultureChange cultureChange = new(newCulture: null, new CultureInfo(uiCulture));

        string description = FolderBrowserAccessor.InitializeAndGetDescription(new InitialDirectoryEditor());

        description.Should().Be(SR.InitialDirectoryEditorLabel);
        description.Should().NotBe(SR.SelectedPathEditorLabel);
        if (uiCulture == "fr-FR")
        {
            description.Should().NotBe(SR.ResourceManager.GetString(nameof(SR.InitialDirectoryEditorLabel), CultureInfo.InvariantCulture));
        }
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("fr-FR")]
    public void SelectedPathEditor_InitializeDialog_SetsLocalizedSelectedPathDescription(string uiCulture)
    {
        // The editor for FolderBrowserDialog.SelectedPath labels the folder browser with its own localized
        // description, distinct from the initial directory editor's label.
        using ThreadCultureChange cultureChange = new(newCulture: null, new CultureInfo(uiCulture));

        string description = FolderBrowserAccessor.InitializeAndGetDescription(new SelectedPathEditor());

        description.Should().Be(SR.SelectedPathEditorLabel);
        description.Should().NotBe(SR.InitialDirectoryEditorLabel);
        if (uiCulture == "fr-FR")
        {
            description.Should().NotBe(SR.ResourceManager.GetString(nameof(SR.SelectedPathEditorLabel), CultureInfo.InvariantCulture));
        }
    }

    // Derives from FolderNameEditor only to reach the protected FolderBrowser type.
    private sealed class FolderBrowserAccessor : FolderNameEditor
    {
        // Invokes InitializeDialog through the base class virtual, which is how EditValue reaches the override.
        public static string InitializeAndGetDescription(FolderNameEditor editor)
        {
            FolderBrowser folderBrowser = new();
            typeof(FolderNameEditor)
                .GetMethod(nameof(InitializeDialog), BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(editor, [folderBrowser]);
            return folderBrowser.Description;
        }
    }
}
