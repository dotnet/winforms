// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Xunit;

namespace System.Windows.Forms.Tests;

/// <summary>Tests native font lifetime during TreeView drawing.</summary>
public partial class TreeViewNodeFontDrawingTests
{
    private const int NodeCount = 12;
    // Allow a small one-time process allocation without masking a per-node or per-cycle leak.
    private const uint AllowedGdiGrowth = 2;

    // Scenario: Drawing and scrolling nodes with custom fonts does not leak GDI objects across their lifetimes.
    [WinFormsTheory]
    [InlineData(TreeViewDrawMode.Normal)]
    [InlineData(TreeViewDrawMode.OwnerDrawAll)]
    public void TreeView_NodeFont_RepeatedDrawing_DoesNotGrowGdiHandles(TreeViewDrawMode drawMode)
    {
        Assert.Equal(ApartmentState.STA, Thread.CurrentThread.GetApartmentState());
        Assert.True(Application.UseVisualStyles);
        ExerciseTree(drawMode);
        CollectFinalizers();
        uint baseline = GetGdiObjectCount();

        for (int i = 0; i < 6; i++)
        {
            ExerciseTree(drawMode);
            CollectFinalizers();
            AssertGdiStable(baseline, GetGdiObjectCount(), "tree disposal");
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ExerciseTree(TreeViewDrawMode drawMode)
    {
        using Font firstFont = new(Control.DefaultFont, FontStyle.Bold);
        using Font secondFont = new(Control.DefaultFont, FontStyle.Italic);
        using Panel parent = new() { Size = new Size(200, 150) };
        using TrackingTreeView treeView = new() { Size = parent.Size, DrawMode = drawMode };
        parent.Controls.Add(treeView);
        parent.CreateControl();
        treeView.CreateControl();
        using Bitmap bitmap = new(treeView.Width, treeView.Height);

        treeView.DrawNode += (_, e) =>
        {
            TreeNode node = Assert.IsType<TreeNode>(e.Node);
            treeView.OwnerDrawnNodes.Add(node.Handle);
            e.DrawDefault = true;
        };

        AddNodes(treeView, firstFont);
        PaintAllNodes(treeView, bitmap);
        RemoveNodes(treeView);
        CollectFinalizers();
        uint emptyBaseline = GetGdiObjectCount();

        for (int cycle = 0; cycle < 4; cycle++)
        {
            AddNodes(treeView, firstFont);
            PaintAllNodes(treeView, bitmap);
            uint fullBaseline = GetGdiObjectCount();

            for (int i = 0; i < 10; i++)
            {
                PaintAllNodes(treeView, bitmap);
            }

            AssertGdiStable(fullBaseline, GetGdiObjectCount(), "repainting");

            for (int i = 0; i < 8; i++)
            {
                SetNodeFonts(treeView, i % 2 == 0 ? secondFont : firstFont);
                PaintAllNodes(treeView, bitmap);
            }

            AssertGdiStable(fullBaseline, GetGdiObjectCount(), "font replacement");

            int destroyedCount = 0;
            int createdCount = 0;
            treeView.HandleDestroyed += OnDestroyed;
            treeView.HandleCreated += OnCreated;
            TreeNode selectedNode = treeView.Nodes[NodeCount / 2];
            treeView.SelectedNode = selectedNode;
            for (int i = 0; i < 5; i++)
            {
                Assert.True(treeView.IsHandleCreated);
                treeView.RecreateTreeHandle();
                Assert.True(treeView.IsHandleCreated);
                PaintAllNodes(treeView, bitmap);
                treeView.TopNode = selectedNode;
                Assert.Same(selectedNode, treeView.SelectedNode);
                Assert.Same(selectedNode, treeView.HitTest(selectedNode.Bounds.Location).Node);
            }

            treeView.HandleDestroyed -= OnDestroyed;
            treeView.HandleCreated -= OnCreated;
            Assert.Equal(5, destroyedCount);
            Assert.Equal(5, createdCount);
            AssertGdiStable(fullBaseline, GetGdiObjectCount(), "handle recreation");

            RemoveNodes(treeView);
            CollectFinalizers();
            AssertGdiStable(emptyBaseline, GetGdiObjectCount(), "node removal");

            void OnDestroyed(object? sender, EventArgs e) => destroyedCount++;
            void OnCreated(object? sender, EventArgs e) => createdCount++;
        }
    }

    private static void AddNodes(TreeView treeView, Font font)
    {
        for (int i = 0; i < NodeCount; i++)
        {
            treeView.Nodes.Add(new TreeNode($"Node {i}") { NodeFont = font });
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RemoveNodes(TreeView treeView) => treeView.Nodes.Clear();

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void SetNodeFonts(TreeView treeView, Font font)
    {
        foreach (TreeNode node in treeView.Nodes)
        {
            node.NodeFont = font;
        }
    }

    private static void PaintAllNodes(TrackingTreeView treeView, Bitmap bitmap)
    {
        foreach (TreeNode node in treeView.Nodes)
        {
            treeView.TopNode = node;
            treeView.NativeDrawnNodes.Clear();
            treeView.OwnerDrawnNodes.Clear();
            treeView.SelectedFontStyles.Clear();
            treeView.DrawToBitmap(bitmap, treeView.ClientRectangle);
            Assert.Contains(node.Handle, treeView.NativeDrawnNodes);
            Assert.True(treeView.SelectedFontStyles.TryGetValue(node.Handle, out FontStyle selectedStyle));
            Assert.Equal(node.NodeFont!.Style, selectedStyle);
            if (treeView.DrawMode == TreeViewDrawMode.OwnerDrawAll)
            {
                Assert.Contains(node.Handle, treeView.OwnerDrawnNodes);
            }
        }
    }

    private static void CollectFinalizers()
    {
        // Cached native font handles are released by finalizers after removed nodes become unreachable.
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }

    private static uint GetGdiObjectCount()
    {
        using Process process = Process.GetCurrentProcess();
        uint count = GetGuiResources(process.Handle, 0);
        if (count == 0)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "Failed to get the process GDI object count.");
        }

        return count;
    }

    private static void AssertGdiStable(uint baseline, uint actual, string phase)
        => Assert.True(actual <= baseline + AllowedGdiGrowth, $"GDI objects after {phase}: {baseline} -> {actual}.");

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial uint GetGuiResources(nint process, uint flags);

    [LibraryImport("gdi32.dll")]
    private static partial nint GetCurrentObject(nint deviceContext, uint objectType);

    /// <summary>Records the native item-draw notifications reflected to the tree.</summary>
    private class TrackingTreeView : TreeView
    {
        // WM_REFLECT + WM_NOTIFY, NM_CUSTOMDRAW, and CDDS_ITEMPREPAINT.
        private const int ReflectedNotify = 0x204E;
        private const int CustomDraw = -12;
        private const uint ItemPrePaint = 0x00010001;
        private const uint FontObject = 6;
        private const int NewFont = 2;

        public HashSet<nint> NativeDrawnNodes { get; } = [];
        public HashSet<nint> OwnerDrawnNodes { get; } = [];
        public Dictionary<nint, FontStyle> SelectedFontStyles { get; } = [];

        public void RecreateTreeHandle() => RecreateHandle();

        protected override void WndProc(ref Message m)
        {
#pragma warning disable WFDEV001 // This test project uses the public Message API.
            nint lParam = m.LParam;
            NativeCustomDraw notification = default;
            bool itemPrePaint = false;
            if (m.Msg == ReflectedNotify && lParam != 0)
            {
                NativeHeader header = Marshal.PtrToStructure<NativeHeader>(lParam);
                if (header.Code == CustomDraw)
                {
                    notification = Marshal.PtrToStructure<NativeCustomDraw>(lParam);
                    if (notification.Stage == ItemPrePaint)
                    {
                        itemPrePaint = true;
                        NativeDrawnNodes.Add((nint)notification.Item);
                    }
                }
            }

            base.WndProc(ref m);
            if (itemPrePaint && m.Result == NewFont)
            {
                nint fontHandle = GetCurrentObject(notification.DeviceContext, FontObject);
                using Font font = Font.FromHfont(fontHandle);
                SelectedFontStyles[(nint)notification.Item] = font.Style;
            }
#pragma warning restore WFDEV001
        }
    }

    /// <summary>Contains the native notification header used by custom drawing.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct NativeHeader
    {
        public nint Window;
        public nuint Id;
        public int Code;
    }

    /// <summary>Contains the initial NMCUSTOMDRAW fields needed to identify an item-draw notification.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct NativeCustomDraw
    {
        public NativeHeader Header;
        public uint Stage;
        public nint DeviceContext;
        public Rectangle Bounds;
        public nuint Item;
    }
}
