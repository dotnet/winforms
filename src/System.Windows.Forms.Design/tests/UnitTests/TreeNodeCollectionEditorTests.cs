// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Drawing;
using System.Runtime.ExceptionServices;
using Microsoft.DotNet.RemoteExecutor;
using Windows.Win32;

namespace System.Windows.Forms.Design.Editors.Tests;

public class TreeNodeCollectionEditorTests
{
    [WinFormsFact]
    public void TreeNodeCollectionEditor_Constructor_InitializesProperties()
    {
        Type type = typeof(TreeNode);
        TreeNodeCollectionEditor editor = new(type);
        editor.Should().NotBeNull();
    }

    [WinFormsFact]
    public void TreeNodeCollectionEditor_Property_HelpTopic()
    {
        Type type = typeof(TreeNode);
        TreeNodeCollectionEditor collectionEditor = new(type);
        string helpTopic = collectionEditor.TestAccessor.Dynamic.HelpTopic;
        helpTopic.Should().Be("net.ComponentModel.TreeNodeCollectionEditor");
    }

    [WinFormsFact]
    public void TreeNodeCollectionEditor_CreateCollectionForm_returnExpectedValue()
    {
        Type type = typeof(TreeNode);
        TreeNodeCollectionEditor collectionEditor = new(type);
        Form colletionForm;
        using (new NoAssertContext())
        {
            colletionForm = collectionEditor.TestAccessor.Dynamic.CreateCollectionForm();
        }

        colletionForm.Should().NotBeNull();
    }

    [Fact]
    public void TreeNodeCollectionEditor_PreviewRetainsExplorerStylesWhenImageIndexRecreatesHandle()
    {
        using RemoteInvokeHandle child = RemoteExecutor.Invoke(static () =>
        {
            ExceptionDispatchInfo failure = null;
            Thread thread = new(() =>
            {
                try
                {
                    VerifyPreviewStylesAfterHandleRecreation();
                }
                catch (Exception ex)
                {
                    failure = ExceptionDispatchInfo.Capture(ex);
                }
            });

            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            failure?.Throw();
        });
    }

    private static void VerifyPreviewStylesAfterHandleRecreation()
    {
        Application.EnableVisualStyles();
        using ThemingScope theming = new(Application.UseVisualStyles);
        TreeNodeCollectionEditor editor = new(typeof(TreeNode));
        using NoAssertContext noAssert = new();
        using Bitmap image = new(16, 16);
        using ImageList images = new();
        images.Images.Add(image);
        images.Images.Add(image);
        using Form form = editor.TestAccessor.Dynamic.CreateCollectionForm();
        TreeView preview = Assert.IsType<TreeView>(Assert.Single(form.Controls.Find("treeView1", searchAllChildren: true)));
        preview.ImageList = images;
        int handleCreatedCount = 0;
        preview.HandleCreated += (_, _) => handleCreatedCount++;

        preview.ImageIndex = 1;

        Assert.Equal(1, handleCreatedCount);
        uint styles = (uint)PInvokeCore.SendMessage(preview, PInvoke.TVM_GETEXTENDEDSTYLE);
        Assert.NotEqual(0u, styles & PInvoke.TVS_EX_FADEINOUTEXPANDOS);
    }
}
