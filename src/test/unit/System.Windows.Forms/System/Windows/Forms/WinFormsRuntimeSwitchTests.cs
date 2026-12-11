// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;
using System.Windows.Forms.Primitives;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
using Microsoft.DotNet.RemoteExecutor;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the defaults and compatibility behavior of WinForms runtime switches.
/// </summary>
public class WinFormsRuntimeSwitchTests
{
    private const string TrackBarModernRenderingSwitch = "System.Windows.Forms.TrackBarModernRendering";
    private const string DataGridViewDarkModeThemingSwitch = "System.Windows.Forms.DataGridViewDarkModeTheming";

    // The entry assembly's framework decides the defaults, which are cached without changing AppContext.
    [Theory]
    [InlineData(null, false, false)]
    [InlineData(".NETCoreApp,Version=v7.0", false, false)]
    [InlineData(".NETCoreApp,Version=v8.0", true, false)]
    [InlineData(".NETCoreApp,Version=v9.0", true, false)]
    [InlineData(".NETCoreApp,Version=v10.0", true, true)]
    [InlineData(".NETCoreApp,Version=v11.0", true, true)]
    public void RuntimeSwitchDefaults_UseEntryAssemblyTargetFramework(
        string? frameworkName,
        bool net8DefaultsEnabled,
        bool net10DefaultsEnabled)
    {
        RemoteExecutor.Invoke(static (framework, net8Defaults, net10Defaults) =>
        {
            SetEntryFramework(framework);
            AppContext.SetSwitch(AppContextSwitchNames.LocalAppContext_DisableCaching, false);
            Assert.Equal(framework.Length == 0 ? null : framework, AppContext.TargetFrameworkName);

            Assert.False(AppContext.TryGetSwitch(TrackBarModernRenderingSwitch, out _));
            Assert.False(AppContext.TryGetSwitch(WinFormsAppContextSwitchNames.ServicePointManagerCheckCrl, out _));
            Assert.False(AppContext.TryGetSwitch(DataGridViewDarkModeThemingSwitch, out _));
            Assert.False(AppContext.TryGetSwitch(WinFormsAppContextSwitchNames.TreeNodeCollectionAddRangeRespectsSortOrder, out _));

            bool trackBarDefault = bool.Parse(net8Defaults);
            bool gridDarkModeDefault = bool.Parse(net10Defaults);
            Assert.Equal(trackBarDefault, LocalAppContextSwitches.TrackBarModernRendering);
            Assert.Equal(trackBarDefault, LocalAppContextSwitches.ServicePointManagerCheckCrl);
            Assert.Equal(gridDarkModeDefault, LocalAppContextSwitches.DataGridViewDarkModeTheming);
            Assert.True(LocalAppContextSwitches.TreeNodeCollectionAddRangeRespectsSortOrder);

            Assert.False(AppContext.TryGetSwitch(TrackBarModernRenderingSwitch, out _));
            Assert.False(AppContext.TryGetSwitch(DataGridViewDarkModeThemingSwitch, out _));

            AppContext.SetSwitch(TrackBarModernRenderingSwitch, !trackBarDefault);
            AppContext.SetSwitch(DataGridViewDarkModeThemingSwitch, !gridDarkModeDefault);
            Assert.Equal(trackBarDefault, LocalAppContextSwitches.TrackBarModernRendering);
            Assert.Equal(gridDarkModeDefault, LocalAppContextSwitches.DataGridViewDarkModeTheming);
        }, frameworkName ?? string.Empty, net8DefaultsEnabled.ToString(), net10DefaultsEnabled.ToString()).Dispose();
    }

    // Explicit settings override old and new framework defaults without changing the other switch.
    [Theory]
    [InlineData(".NETCoreApp,Version=v7.0", true, false)]
    [InlineData(".NETCoreApp,Version=v7.0", false, true)]
    [InlineData(".NETCoreApp,Version=v10.0", true, false)]
    [InlineData(".NETCoreApp,Version=v10.0", false, true)]
    public void RuntimeSwitches_ExplicitSettingsOverrideFrameworkDefaults(
        string frameworkName,
        bool trackBarEnabled,
        bool gridDarkModeEnabled)
    {
        RemoteExecutor.Invoke(static (framework, trackBarValue, gridDarkModeValue) =>
        {
            SetEntryFramework(framework);
            AppContext.SetSwitch(AppContextSwitchNames.LocalAppContext_DisableCaching, false);
            bool trackBar = bool.Parse(trackBarValue);
            bool gridDarkMode = bool.Parse(gridDarkModeValue);
            AppContext.SetSwitch(TrackBarModernRenderingSwitch, trackBar);
            AppContext.SetSwitch(DataGridViewDarkModeThemingSwitch, gridDarkMode);

            Assert.Equal(trackBar, LocalAppContextSwitches.TrackBarModernRendering);
            Assert.Equal(gridDarkMode, LocalAppContextSwitches.DataGridViewDarkModeTheming);
        }, frameworkName, trackBarEnabled.ToString(), gridDarkModeEnabled.ToString()).Dispose();
    }

    // Test scopes can read the resolved default and change a switch repeatedly without it being cached.
    [Fact]
    public void RuntimeSwitches_CachingDisabled_PublishDefaultsAndObserveOverrides()
    {
        RemoteExecutor.Invoke(static () =>
        {
            AppContext.SetSwitch(AppContextSwitchNames.LocalAppContext_DisableCaching, true);
            const string respectSortOrder = WinFormsAppContextSwitchNames.TreeNodeCollectionAddRangeRespectsSortOrder;
            const string moveText = "System.Windows.Forms.TreeView.MoveTreeViewTextLocationOnePixel";

            Assert.False(AppContext.TryGetSwitch(respectSortOrder, out _));
            Assert.False(AppContext.TryGetSwitch(moveText, out _));

            Assert.True(LocalAppContextSwitches.TreeNodeCollectionAddRangeRespectsSortOrder);
            Assert.False(LocalAppContextSwitches.MoveTreeViewTextLocationOnePixel);
            Assert.True(AppContext.TryGetSwitch(respectSortOrder, out bool sortDefault));
            Assert.True(AppContext.TryGetSwitch(moveText, out bool moveTextDefault));
            Assert.True(sortDefault);
            Assert.False(moveTextDefault);

            AppContext.SetSwitch(respectSortOrder, false);
            AppContext.SetSwitch(moveText, true);
            Assert.False(LocalAppContextSwitches.TreeNodeCollectionAddRangeRespectsSortOrder);
            Assert.True(LocalAppContextSwitches.MoveTreeViewTextLocationOnePixel);

            AppContext.SetSwitch(respectSortOrder, true);
            AppContext.SetSwitch(moveText, false);
            Assert.True(LocalAppContextSwitches.TreeNodeCollectionAddRangeRespectsSortOrder);
            Assert.False(LocalAppContextSwitches.MoveTreeViewTextLocationOnePixel);
        }).Dispose();
    }

    // The opt-out keeps the legacy native sibling order even though managed nodes remain sorted.
    [WinFormsTheory]
    [InlineData(true, "23468")]
    [InlineData(false, "43628")]
    public void TreeNodeCollection_AddRange_SwitchControlsNativeSiblingOrder(bool enabled, string expectedNativeOrder)
    {
        using TreeNodeCollectionAddRangeRespectsSortOrderScope scope = new(enabled);
        using TreeView tree = new() { Visible = false, Sorted = true };
        tree.Nodes.AddRange([new("4"), new("6"), new("8")]);
        _ = tree.Handle;

        tree.Nodes.AddRange([new("3"), new("2")]);

        Assert.False(tree.Visible);
        Assert.Equal("23468", string.Concat(tree.Nodes.Cast<TreeNode>().Select(node => node.Text)));

        LRESULT item = PInvokeCore.SendMessage(tree, PInvoke.TVM_GETNEXTITEM, (WPARAM)PInvoke.TVGN_ROOT);
        foreach (char expected in expectedNativeOrder)
        {
            TreeNode? node = TreeNode.FromHandle(tree, item);
            Assert.NotNull(node);
            Assert.Equal(expected.ToString(), node.Text);
            item = PInvokeCore.SendMessage(tree, PInvoke.TVM_GETNEXTITEM, (WPARAM)PInvoke.TVGN_NEXT, (LPARAM)(nint)item);
        }

        Assert.Equal(nint.Zero, (nint)item);
    }

    private static void SetEntryFramework(string framework)
    {
        if (framework.Length == 0)
        {
            Assembly.SetEntryAssembly(null);
            return;
        }

        CSharpCompilation compilation = CSharpCompilation.Create(
            "EntryFrameworkFixture",
            [CSharpSyntaxTree.ParseText($"""[assembly: System.Runtime.Versioning.TargetFramework("{framework}")]""")],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        using MemoryStream image = new();
        EmitResult result = compilation.Emit(image);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
        Assembly.SetEntryAssembly(Assembly.Load(image.ToArray()));
    }
}
