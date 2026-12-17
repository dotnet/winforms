// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel;
using System.Drawing;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Formatters.Binary;
using Microsoft.DotNet.RemoteExecutor;

namespace System.Windows.Forms.Tests;

public class ListViewGroupTests
{
    [WinFormsFact]
    public void ListViewGroup_Ctor_Default()
    {
        ListViewGroup group = new();
        Assert.Empty(group.Footer);
        Assert.Equal(HorizontalAlignment.Left, group.FooterAlignment);
        Assert.Equal("ListViewGroup", group.Header);
        Assert.Equal(HorizontalAlignment.Left, group.HeaderAlignment);
        Assert.Empty(group.Subtitle);
        Assert.Empty(group.Items);
        Assert.Same(group.Items, group.Items);
        Assert.Null(group.ListView);
        Assert.Null(group.Name);
        Assert.Null(group.Tag);
        Assert.Equal(ListViewGroupCollapsedState.Default, group.CollapsedState);
        Assert.Empty(group.TaskLink);
        Assert.Empty(group.TitleImageKey);
        Assert.Equal(-1, group.TitleImageIndex);
    }

    [WinFormsTheory]
    [NormalizedStringData]
    public void ListViewGroup_Ctor_String(string header, string expectedHeader)
    {
        ListViewGroup group = new(header);
        Assert.Empty(group.Footer);
        Assert.Equal(HorizontalAlignment.Left, group.FooterAlignment);
        Assert.Equal(expectedHeader, group.Header);
        Assert.Equal(HorizontalAlignment.Left, group.HeaderAlignment);
        Assert.Empty(group.Subtitle);
        Assert.Empty(group.Items);
        Assert.Same(group.Items, group.Items);
        Assert.Null(group.ListView);
        Assert.Null(group.Name);
        Assert.Null(group.Tag);
        Assert.Equal(ListViewGroupCollapsedState.Default, group.CollapsedState);
        Assert.Empty(group.TaskLink);
        Assert.Empty(group.TitleImageKey);
        Assert.Equal(-1, group.TitleImageIndex);
    }

    public static IEnumerable<TheoryDataRow<string, HorizontalAlignment, string>> Ctor_String_HorizontalAlignment_TestData()
    {
        yield return new(null, HorizontalAlignment.Left, string.Empty);
        yield return new(string.Empty, HorizontalAlignment.Right, string.Empty);
        yield return new("reasonable", HorizontalAlignment.Center, "reasonable");
        yield return new("reasonable", HorizontalAlignment.Left - 1, "reasonable");
        yield return new("reasonable", HorizontalAlignment.Center + 1, "reasonable");
    }

    [WinFormsTheory]
    [MemberData(nameof(Ctor_String_HorizontalAlignment_TestData))]
    public void ListViewGroup_Ctor_String_HorizontalAlignment(string header, HorizontalAlignment headerAlignment, string expectedHeader)
    {
        ListViewGroup group = new(header, headerAlignment);
        Assert.Empty(group.Footer);
        Assert.Equal(HorizontalAlignment.Left, group.FooterAlignment);
        Assert.Equal(expectedHeader, group.Header);
        Assert.Equal(headerAlignment, group.HeaderAlignment);
        Assert.Empty(group.Subtitle);
        Assert.Empty(group.Items);
        Assert.Equal(group.Items, group.Items);
        Assert.Null(group.ListView);
        Assert.Null(group.Name);
        Assert.Null(group.Tag);
        Assert.Equal(ListViewGroupCollapsedState.Default, group.CollapsedState);
        Assert.Empty(group.TaskLink);
        Assert.Empty(group.TitleImageKey);
        Assert.Equal(-1, group.TitleImageIndex);
    }

    public static IEnumerable<TheoryDataRow<string, string, string>> Ctor_String_String_TestData()
    {
        yield return new(null, null, string.Empty);
        yield return new(string.Empty, string.Empty, string.Empty);
        yield return new("key", "header", "header");
    }

    [WinFormsTheory]
    [MemberData(nameof(Ctor_String_String_TestData))]
    public void ListViewGroup_Ctor_String_String(string key, string header, string expectedHeader)
    {
        ListViewGroup group = new(key, header);
        Assert.Empty(group.Footer);
        Assert.Equal(HorizontalAlignment.Left, group.FooterAlignment);
        Assert.Equal(expectedHeader, group.Header);
        Assert.Equal(HorizontalAlignment.Left, group.HeaderAlignment);
        Assert.Empty(group.Subtitle);
        Assert.Empty(group.Items);
        Assert.Same(group.Items, group.Items);
        Assert.Null(group.ListView);
        Assert.Equal(key, group.Name);
        Assert.Null(group.Tag);
        Assert.Equal(ListViewGroupCollapsedState.Default, group.CollapsedState);
        Assert.Empty(group.TaskLink);
        Assert.Empty(group.TitleImageKey);
        Assert.Equal(-1, group.TitleImageIndex);
    }

    [WinFormsTheory]
    [InlineData(ListViewGroupCollapsedState.Default)]
    [InlineData(ListViewGroupCollapsedState.Collapsed)]
    [InlineData(ListViewGroupCollapsedState.Expanded)]
    public void ListViewGroup_GetNativeCollapsedState_Succeeds(ListViewGroupCollapsedState collapsedState)
    {
        using ListView listView = new();
        ListViewGroup group = new() { CollapsedState = collapsedState };
        listView.Groups.Add(group);

        Assert.Equal(collapsedState, group.GetNativeCollapsedState());
    }

    [WinFormsFact]
    public void ListViewGroup_GetNativeCollapsedState_NoListView_Throws()
    {
        ListViewGroup group = new();
        Assert.Throws<InvalidOperationException>(() => group.GetNativeCollapsedState());
    }

    [WinFormsTheory]
    [PositiveIntegerData<int>]
    [InlineData(-1)]
    public void ListViewGroup_TitleImageIndex_SetWithoutListView_GetReturnsExpected(int value)
    {
        ListViewGroup group = new()
        {
            TitleImageIndex = value
        };

        Assert.Equal(value, group.TitleImageIndex);

        // Set same.
        group.TitleImageIndex = value;
        Assert.Equal(value, group.TitleImageIndex);
    }

    [WinFormsTheory]
    [PositiveIntegerData<int>]
    [InlineData(-1)]
    public void ListViewGroup_TitleImageIndex_SetWithListView_GetReturnsExpected(int value)
    {
        using ListView listView = new();
        ListViewGroup group = new();
        listView.Groups.Add(group);

        group.TitleImageIndex = value;
        Assert.Equal(value, group.TitleImageIndex);
        Assert.False(listView.IsHandleCreated);

        // Set same.
        group.TitleImageIndex = value;
        Assert.Equal(value, group.TitleImageIndex);
        Assert.False(listView.IsHandleCreated);
    }

    [WinFormsTheory]
    [PositiveIntegerData<int>]
    [InlineData(-1)]
    public void ListViewGroup_TitleImageIndex_SetWithListViewWithHandle_GetReturnsExpected(int value)
    {
        using ListView listView = new();
        ListViewGroup group = new();
        listView.Groups.Add(group);
        Assert.NotEqual(IntPtr.Zero, listView.Handle);
        int invalidatedCallCount = 0;
        listView.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        listView.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        listView.HandleCreated += (sender, e) => createdCallCount++;

        group.TitleImageIndex = value;
        Assert.Equal(value, group.TitleImageIndex);
        Assert.True(listView.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);

        // Set same.
        group.TitleImageIndex = value;
        Assert.Equal(value, group.TitleImageIndex);
        Assert.True(listView.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    // Need to verify test once RE fixed.
    [WinFormsFact(Skip = "Crash with AbandonedMutexException. See: https://github.com/dotnet/arcade/issues/5325")]
    public unsafe void ListViewGroup_TitleImageIndex_GetGroupInfo_Success()
    {
        // Run this from another thread as we call Application.EnableVisualStyles.
        using RemoteInvokeHandle invokerHandle = RemoteExecutor.Invoke(() =>
        {
            var data = new (int, int)[] { (-1, -1), (0, 0), (1, 1), (2, -1) };
            foreach ((int Index, int Expected) value in data)
            {
                Application.EnableVisualStyles();

                using ListView listView = new();

                using ImageList groupImageList = new();
                groupImageList.Images.Add(new Bitmap(10, 10));
                groupImageList.Images.Add(new Bitmap(20, 20));
                listView.GroupImageList = groupImageList;
                Assert.Equal(groupImageList.Handle,
                    PInvokeCore.SendMessage(listView, PInvoke.LVM_SETIMAGELIST, (WPARAM)PInvoke.LVSIL_GROUPHEADER, groupImageList.Handle));

                ListViewGroup group = new();
                listView.Groups.Add(group);

                Assert.NotEqual(IntPtr.Zero, listView.Handle);
                group.TitleImageIndex = value.Index;

                Assert.Equal(1, (int)PInvokeCore.SendMessage(listView, PInvoke.LVM_GETGROUPCOUNT));
                LVGROUP lvgroup = new()
                {
                    cbSize = (uint)sizeof(LVGROUP),
                    mask = LVGROUP_MASK.LVGF_TITLEIMAGE | LVGROUP_MASK.LVGF_GROUPID,
                };

                Assert.Equal(1, PInvokeCore.SendMessage(listView, PInvoke.LVM_GETGROUPINFOBYINDEX, 0, ref lvgroup));
                Assert.Equal(value.Expected, lvgroup.iTitleImage);
                Assert.True(lvgroup.iGroupId >= 0);
            }
        });

        // verify the remote process succeeded
        Assert.Equal(RemoteExecutor.SuccessExitCode, invokerHandle.ExitCode);
    }

    [WinFormsFact]
    public void ListViewGroup_TitleImageIndex_SetInvalid_ThrowsArgumentOutOfRangeException()
    {
        Random random = new();
        int value = random.Next(2, int.MaxValue) * -1;
        ListViewGroup group = new();
        Assert.Throws<ArgumentOutOfRangeException>("value", () => group.TitleImageIndex = value);
    }

    [WinFormsTheory]
    [NormalizedStringData]
    public void ListViewGroup_TitleImageIndex_SetTitleImageKey_GetReturnsExpected(string key, string expected)
    {
        ListViewGroup group = new()
        {
            TitleImageIndex = 0
        };

        Assert.Equal(0, group.TitleImageIndex);

        // verify TitleImageIndex resets to default once TitleImageKey is set
        group.TitleImageKey = key;
        Assert.Equal(expected, group.TitleImageKey);
        Assert.Equal(ImageList.Indexer.DefaultIndex, group.TitleImageIndex);
    }

    [WinFormsTheory]
    [NormalizedStringData]
    [InlineData("te\0xt", "te\0xt")]
    public void ListViewGroup_TitleImageKey_SetWithoutListView_GetReturnsExpected(string value, string expected)
    {
        ListViewGroup group = new()
        {
            TitleImageKey = value
        };

        Assert.Equal(expected, group.TitleImageKey);

        // Set same.
        group.TitleImageKey = value;
        Assert.Equal(expected, group.TitleImageKey);
    }

    [WinFormsTheory]
    [NormalizedStringData]
    [InlineData("te\0xt", "te\0xt")]
    public void ListViewGroup_TitleImageKey_SetWithListView_GetReturnsExpected(string value, string expected)
    {
        using ListView listView = new();
        ListViewGroup group = new();
        listView.Groups.Add(group);

        group.TitleImageKey = value;
        Assert.Equal(expected, group.TitleImageKey);
        Assert.False(listView.IsHandleCreated);

        // Set same.
        group.TitleImageKey = value;
        Assert.Equal(expected, group.TitleImageKey);
        Assert.False(listView.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("header", "header")]
    [InlineData("te\0xt", "te\0xt")]
    [InlineData("ListViewGroup", "ListViewGroup")]
    public void ListViewGroup_TitleImageKey_SetWithListViewWithHandle_GetReturnsExpected(string value, string expected)
    {
        using ListView listView = new();
        ListViewGroup group = new();
        listView.Groups.Add(group);
        Assert.NotEqual(IntPtr.Zero, listView.Handle);
        int invalidatedCallCount = 0;
        listView.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        listView.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        listView.HandleCreated += (sender, e) => createdCallCount++;

        group.TitleImageKey = value;
        Assert.Equal(expected, group.TitleImageKey);
        Assert.True(listView.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);

        // Set same.
        group.TitleImageKey = value;
        Assert.Equal(expected, group.TitleImageKey);
        Assert.True(listView.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    // Need to verify test once RE fixed.
    [WinFormsFact(Skip = "Crash with AbandonedMutexException. See: https://github.com/dotnet/arcade/issues/5325")]
    public unsafe void ListViewGroup_TitleImageKey_GetGroupInfo_Success()
    {
        // Run this from another thread as we call Application.EnableVisualStyles.
        using RemoteInvokeHandle invokerHandle = RemoteExecutor.Invoke(() =>
        {
            var data = new (string, int)[] { (null, -1), (string.Empty, -1), ("text", 0), ("te\0t", 0) };
            foreach ((string Key, int ExpectedIndex) value in data)
            {
                Application.EnableVisualStyles();

                using ListView listView = new();

                using ImageList groupImageList = new();
                groupImageList.Images.Add(value.Key, new Bitmap(10, 10));
                listView.GroupImageList = groupImageList;
                Assert.Equal(groupImageList.Handle,
                    PInvokeCore.SendMessage(listView, PInvoke.LVM_SETIMAGELIST, (WPARAM)PInvoke.LVSIL_GROUPHEADER, groupImageList.Handle));

                ListViewGroup group = new();
                listView.Groups.Add(group);

                Assert.NotEqual(IntPtr.Zero, listView.Handle);
                group.TitleImageKey = value.Key;

                Assert.Equal(1, (int)PInvokeCore.SendMessage(listView, PInvoke.LVM_GETGROUPCOUNT));
                LVGROUP lvgroup = new()
                {
                    cbSize = (uint)sizeof(LVGROUP),
                    mask = LVGROUP_MASK.LVGF_TITLEIMAGE | LVGROUP_MASK.LVGF_GROUPID
                };

                Assert.Equal(1, PInvokeCore.SendMessage(listView, PInvoke.LVM_GETGROUPINFOBYINDEX, 0, ref lvgroup));
                Assert.Equal(value.ExpectedIndex, lvgroup.iTitleImage);
                Assert.True(lvgroup.iGroupId >= 0);
            }
        });

        // verify the remote process succeeded
        Assert.Equal(RemoteExecutor.SuccessExitCode, invokerHandle.ExitCode);
    }

    [WinFormsTheory]
    [PositiveIntegerData<int>]
    [InlineData(-1)]
    public void ListViewGroup_TitleImageKey_SetTitleImageIndex_GetReturnsExpected(int value)
    {
        ListViewGroup group = new()
        {
            TitleImageKey = "key"
        };

        Assert.Equal("key", group.TitleImageKey);

        // verify TitleImageKey resets to default once TitleImageIndex is set
        group.TitleImageIndex = value;
        Assert.Equal(value, group.TitleImageIndex);
        Assert.Equal(ImageList.Indexer.DefaultKey, group.TitleImageKey);
    }

    [WinFormsTheory]
    [NormalizedStringData]
    [InlineData("te\0xt", "te\0xt")]
    public void ListViewGroup_Subtitle_SetWithoutListView_GetReturnsExpected(string value, string expected)
    {
        ListViewGroup group = new()
        {
            Subtitle = value
        };

        Assert.Equal(expected, group.Subtitle);

        // Set same.
        group.Subtitle = value;
        Assert.Equal(expected, group.Subtitle);
    }

    [WinFormsTheory]
    [NormalizedStringData]
    [InlineData("te\0xt", "te\0xt")]
    public void ListViewGroup_Subtitle_SetWithListView_GetReturnsExpected(string value, string expected)
    {
        using ListView listView = new();
        ListViewGroup group = new();
        listView.Groups.Add(group);

        group.Subtitle = value;
        Assert.Equal(expected, group.Subtitle);
        Assert.False(listView.IsHandleCreated);

        // Set same.
        group.Subtitle = value;
        Assert.Equal(expected, group.Subtitle);
        Assert.False(listView.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("header", "header")]
    [InlineData("te\0xt", "te\0xt")]
    [InlineData("ListViewGroup", "ListViewGroup")]
    public void ListViewGroup_Subtitle_SetWithListViewWithHandle_GetReturnsExpected(string value, string expected)
    {
        using ListView listView = new();
        ListViewGroup group = new();
        listView.Groups.Add(group);
        Assert.NotEqual(IntPtr.Zero, listView.Handle);
        int invalidatedCallCount = 0;
        listView.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        listView.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        listView.HandleCreated += (sender, e) => createdCallCount++;

        group.Subtitle = value;
        Assert.Equal(expected, group.Subtitle);
        Assert.True(listView.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);

        // Set same.
        group.Subtitle = value;
        Assert.Equal(expected, group.Subtitle);
        Assert.True(listView.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    public static IEnumerable<object[]> Property_TypeString_GetGroupInfo_TestData()
    {
        yield return new object[] { null, string.Empty };
        yield return new object[] { string.Empty, string.Empty };
        yield return new object[] { "text", "text" };
        yield return new object[] { "te\0t", "te" };
    }

    [WinFormsFact(Skip = "Crash with AbandonedMutexException. See: https://github.com/dotnet/arcade/issues/5325")]
    public unsafe void ListViewGroup_Subtitle_GetGroupInfo_Success()
    {
        // Run this from another thread as we call Application.EnableVisualStyles.
        using RemoteInvokeHandle invokerHandle = RemoteExecutor.Invoke(() =>
        {
            // This needs to be initialized out of the loop.
            char* buffer = stackalloc char[256];

            foreach (object[] data in Property_TypeString_GetGroupInfo_TestData())
            {
                string value = (string)data[0];
                string expected = (string)data[1];

                Application.EnableVisualStyles();

                using ListView listView = new();
                ListViewGroup group = new();
                listView.Groups.Add(group);

                Assert.NotEqual(IntPtr.Zero, listView.Handle);
                group.Subtitle = value;

                Assert.Equal(1, (int)PInvokeCore.SendMessage(listView, PInvoke.LVM_GETGROUPCOUNT));

                LVGROUP lvgroup = new()
                {
                    cbSize = (uint)sizeof(LVGROUP),
                    mask = LVGROUP_MASK.LVGF_SUBTITLE | LVGROUP_MASK.LVGF_GROUPID,
                    pszSubtitle = buffer,
                    cchSubtitle = 256
                };

                Assert.Equal(1, PInvokeCore.SendMessage(listView, PInvoke.LVM_GETGROUPINFOBYINDEX, 0, ref lvgroup));
                Assert.Equal(expected, new string(lvgroup.pszSubtitle));
                Assert.True(lvgroup.iGroupId >= 0);
            }
        });

        // verify the remote process succeeded
        Assert.Equal(RemoteExecutor.SuccessExitCode, invokerHandle.ExitCode);
    }

    [WinFormsTheory]
    [NormalizedStringData]
    [InlineData("te\0xt", "te\0xt")]
    public void ListViewGroup_Footer_SetWithoutListView_GetReturnsExpected(string value, string expected)
    {
        ListViewGroup group = new()
        {
            Footer = value
        };

        Assert.Equal(expected, group.Footer);

        // Set same.
        group.Footer = value;
        Assert.Equal(expected, group.Footer);
    }

    [WinFormsTheory]
    [NormalizedStringData]
    [InlineData("te\0xt", "te\0xt")]
    public void ListViewGroup_Footer_SetWithListView_GetReturnsExpected(string value, string expected)
    {
        using ListView listView = new();
        ListViewGroup group = new();
        listView.Groups.Add(group);

        group.Footer = value;
        Assert.Equal(expected, group.Footer);
        Assert.False(listView.IsHandleCreated);

        // Set same.
        group.Footer = value;
        Assert.Equal(expected, group.Footer);
        Assert.False(listView.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("header", "header")]
    [InlineData("te\0xt", "te\0xt")]
    [InlineData("ListViewGroup", "ListViewGroup")]
    public void ListViewGroup_Footer_SetWithListViewWithHandle_GetReturnsExpected(string value, string expected)
    {
        using ListView listView = new();
        ListViewGroup group = new();
        listView.Groups.Add(group);
        Assert.NotEqual(IntPtr.Zero, listView.Handle);
        int invalidatedCallCount = 0;
        listView.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        listView.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        listView.HandleCreated += (sender, e) => createdCallCount++;

        group.Footer = value;
        Assert.Equal(expected, group.Footer);
        Assert.True(listView.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);

        // Set same.
        group.Footer = value;
        Assert.Equal(expected, group.Footer);
        Assert.True(listView.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    [WinFormsFact(Skip = "Crash with AbandonedMutexException. See: https://github.com/dotnet/arcade/issues/5325")]
    public unsafe void ListViewGroup_Footer_GetGroupInfo_Success()
    {
        // Run this from another thread as we call Application.EnableVisualStyles.
        using RemoteInvokeHandle invokerHandle = RemoteExecutor.Invoke(() =>
        {
            char* buffer = stackalloc char[256];

            foreach (object[] data in Property_TypeString_GetGroupInfo_TestData())
            {
                string value = (string)data[0];
                string expected = (string)data[1];

                Application.EnableVisualStyles();

                using ListView listView = new();
                ListViewGroup group = new();
                listView.Groups.Add(group);

                Assert.NotEqual(IntPtr.Zero, listView.Handle);
                group.Footer = value;

                Assert.Equal(1, (int)PInvokeCore.SendMessage(listView, PInvoke.LVM_GETGROUPCOUNT));
                LVGROUP lvgroup = new()
                {
                    cbSize = (uint)sizeof(LVGROUP),
                    mask = LVGROUP_MASK.LVGF_FOOTER | LVGROUP_MASK.LVGF_GROUPID | LVGROUP_MASK.LVGF_ALIGN,
                    pszFooter = buffer,
                    cchFooter = 256
                };

                Assert.Equal(1, PInvokeCore.SendMessage(listView, PInvoke.LVM_GETGROUPINFOBYINDEX, 0, ref lvgroup));
                Assert.Equal(expected, new string(lvgroup.pszFooter));
                Assert.True(lvgroup.iGroupId >= 0);
                Assert.Equal(LIST_VIEW_GROUP_ALIGN_FLAGS.LVGA_HEADER_LEFT | LIST_VIEW_GROUP_ALIGN_FLAGS.LVGA_FOOTER_LEFT, lvgroup.uAlign);
            }
        });

        // verify the remote process succeeded
        Assert.Equal(RemoteExecutor.SuccessExitCode, invokerHandle.ExitCode);
    }

    public static IEnumerable<TheoryDataRow<string, HorizontalAlignment, string>> Alignment_Set_TestData()
    {
        foreach (HorizontalAlignment value in Enum.GetValues(typeof(HorizontalAlignment)))
        {
            yield return new(null, value, string.Empty);
            yield return new(string.Empty, value, string.Empty);
            yield return new("text", value, "text");
        }
    }

    [WinFormsTheory]
    [MemberData(nameof(Alignment_Set_TestData))]
    public void ListViewGroup_FooterAlignment_SetWithoutListView_GetReturnsExpected(string footer, HorizontalAlignment value, string expectedFooter)
    {
        ListViewGroup group = new()
        {
            Footer = footer,
            FooterAlignment = value
        };

        Assert.Equal(value, group.FooterAlignment);
        Assert.Equal(expectedFooter, group.Footer);

        // Set same.
        group.FooterAlignment = value;
        Assert.Equal(value, group.FooterAlignment);
        Assert.Equal(expectedFooter, group.Footer);
    }

    [WinFormsTheory]
    [MemberData(nameof(Alignment_Set_TestData))]
    public void ListViewGroup_FooterAlignment_SetWithListView_GetReturnsExpected(string footer, HorizontalAlignment value, string expectedFooter)
    {
        using ListView listView = new();
        ListViewGroup group = new()
        {
            Footer = footer
        };

        listView.Groups.Add(group);

        group.FooterAlignment = value;
        Assert.Equal(value, group.FooterAlignment);
        Assert.Equal(expectedFooter, group.Footer);
        Assert.False(listView.IsHandleCreated);

        // Set same.
        group.FooterAlignment = value;
        Assert.Equal(value, group.FooterAlignment);
        Assert.Equal(expectedFooter, group.Footer);
        Assert.False(listView.IsHandleCreated);
    }

    [WinFormsTheory]
    [MemberData(nameof(Alignment_Set_TestData))]
    public void ListViewGroup_FooterAlignment_SetWithListViewWithHandle_GetReturnsExpected(string footer, HorizontalAlignment value, string expectedFooter)
    {
        using ListView listView = new();
        ListViewGroup group = new()
        {
            Footer = footer
        };

        listView.Groups.Add(group);
        Assert.NotEqual(IntPtr.Zero, listView.Handle);
        int invalidatedCallCount = 0;
        listView.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        listView.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        listView.HandleCreated += (sender, e) => createdCallCount++;

        group.FooterAlignment = value;
        Assert.Equal(value, group.FooterAlignment);
        Assert.Equal(expectedFooter, group.Footer);
        Assert.True(listView.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);

        // Set same.
        group.FooterAlignment = value;
        Assert.Equal(value, group.FooterAlignment);
        Assert.Equal(expectedFooter, group.Footer);
        Assert.True(listView.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    public static IEnumerable<TheoryDataRow<string, HorizontalAlignment, int>> FooterAlignment_GetGroupInfo_TestData()
    {
        yield return new(string.Empty, HorizontalAlignment.Left, 0x00000008 | (int)LIST_VIEW_GROUP_ALIGN_FLAGS.LVGA_HEADER_LEFT);
        yield return new(string.Empty, HorizontalAlignment.Center, 0x00000010 | (int)LIST_VIEW_GROUP_ALIGN_FLAGS.LVGA_HEADER_LEFT);
        yield return new(string.Empty, HorizontalAlignment.Right, 0x00000020 | (int)LIST_VIEW_GROUP_ALIGN_FLAGS.LVGA_HEADER_LEFT);

        yield return new("footer", HorizontalAlignment.Left, 0x00000008 | (int)LIST_VIEW_GROUP_ALIGN_FLAGS.LVGA_HEADER_LEFT);
        yield return new("footer", HorizontalAlignment.Center, 0x00000010 | (int)LIST_VIEW_GROUP_ALIGN_FLAGS.LVGA_HEADER_LEFT);
        yield return new("footer", HorizontalAlignment.Right, 0x00000020 | (int)LIST_VIEW_GROUP_ALIGN_FLAGS.LVGA_HEADER_LEFT);
    }

    [WinFormsTheory(Skip = "Crash with AbandonedMutexException. See: https://github.com/dotnet/arcade/issues/5325")]
    [MemberData(nameof(FooterAlignment_GetGroupInfo_TestData))]
    public unsafe void ListView_FooterAlignment_GetGroupInfo_Success(string footerParam, HorizontalAlignment valueParam, int expectedAlignParam)
    {
        // Run this from another thread as we call Application.EnableVisualStyles.
        RemoteExecutor.Invoke((footer, valueString, expectedAlignString) =>
        {
            HorizontalAlignment value = (HorizontalAlignment)Enum.Parse(typeof(HorizontalAlignment), valueString);
            int expectedAlign = int.Parse(expectedAlignString);

            Application.EnableVisualStyles();
            using ListView listView = new();
            ListViewGroup group1 = new()
            {
                Footer = footer
            };

            listView.Groups.Add(group1);

            Assert.NotEqual(IntPtr.Zero, listView.Handle);
            group1.FooterAlignment = value;

            Assert.Equal(1, (int)PInvokeCore.SendMessage(listView, PInvoke.LVM_GETGROUPCOUNT));
            char* buffer = stackalloc char[256];
            LVGROUP lvgroup = new()
            {
                cbSize = (uint)sizeof(LVGROUP),
                mask = LVGROUP_MASK.LVGF_FOOTER | LVGROUP_MASK.LVGF_GROUPID | LVGROUP_MASK.LVGF_ALIGN,
                pszFooter = buffer,
                cchFooter = 256
            };

            Assert.Equal(1, PInvokeCore.SendMessage(listView, PInvoke.LVM_GETGROUPINFOBYINDEX, 0, ref lvgroup));
            Assert.Equal(footer, new string(lvgroup.pszFooter));
            Assert.True(lvgroup.iGroupId >= 0);
            Assert.Equal(expectedAlign, (int)lvgroup.uAlign);
        }, footerParam, valueParam.ToString(), expectedAlignParam.ToString()).Dispose();
    }

    [WinFormsTheory]
    [InvalidEnumData<HorizontalAlignment>]
    public void ListViewGroup_FooterAlignment_SetInvalid_ThrowsInvalidEnumArgumentException(HorizontalAlignment value)
    {
        ListViewGroup group = new();
        Assert.Throws<InvalidEnumArgumentException>("value", () => group.FooterAlignment = value);
    }

    [WinFormsTheory]
    [NormalizedStringData]
    [InlineData("te\0xt", "te\0xt")]
    public void ListViewGroup_Header_SetWithoutListView_GetReturnsExpected(string value, string expected)
    {
        ListViewGroup group = new()
        {
            Header = value
        };

        Assert.Equal(expected, group.Header);

        // Set same.
        group.Header = value;
        Assert.Equal(expected, group.Header);
    }

    [WinFormsTheory]
    [NormalizedStringData]
    [InlineData("te\0xt", "te\0xt")]
    public void ListViewGroup_Header_SetWithListView_GetReturnsExpected(string value, string expected)
    {
        using ListView listView = new();
        ListViewGroup group = new();
        listView.Groups.Add(group);

        group.Header = value;
        Assert.Equal(expected, group.Header);
        Assert.False(listView.IsHandleCreated);

        // Set same.
        group.Header = value;
        Assert.Equal(expected, group.Header);
        Assert.False(listView.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("header", "header")]
    [InlineData("te\0xt", "te\0xt")]
    [InlineData("ListViewGroup", "ListViewGroup")]
    public void ListViewGroup_Header_SetWithListViewWithHandle_GetReturnsExpected(string value, string expected)
    {
        using ListView listView = new();
        ListViewGroup group = new();
        listView.Groups.Add(group);
        Assert.NotEqual(IntPtr.Zero, listView.Handle);
        int invalidatedCallCount = 0;
        listView.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        listView.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        listView.HandleCreated += (sender, e) => createdCallCount++;

        group.Header = value;
        Assert.Equal(expected, group.Header);
        Assert.True(listView.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);

        // Set same.
        group.Header = value;
        Assert.Equal(expected, group.Header);
        Assert.True(listView.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    [WinFormsFact(Skip = "Crash with AbandonedMutexException. See: https://github.com/dotnet/arcade/issues/5325")]
    public unsafe void ListViewGroup_Header_GetGroupInfo_Success()
    {
        // Run this from another thread as we call Application.EnableVisualStyles.
        using RemoteInvokeHandle invokerHandle = RemoteExecutor.Invoke(() =>
        {
            char* buffer = stackalloc char[256];

            foreach (object[] data in Property_TypeString_GetGroupInfo_TestData())
            {
                string value = (string)data[0];
                string expected = (string)data[1];

                Application.EnableVisualStyles();

                using ListView listView = new();
                ListViewGroup group = new();
                listView.Groups.Add(group);

                Assert.NotEqual(IntPtr.Zero, listView.Handle);
                group.Header = value;

                Assert.Equal(1, (int)PInvokeCore.SendMessage(listView, PInvoke.LVM_GETGROUPCOUNT));

                LVGROUP lvgroup = new()
                {
                    cbSize = (uint)sizeof(LVGROUP),
                    mask = LVGROUP_MASK.LVGF_HEADER | LVGROUP_MASK.LVGF_GROUPID | LVGROUP_MASK.LVGF_ALIGN,
                    pszHeader = buffer,
                    cchHeader = 256
                };

                Assert.Equal(1, PInvokeCore.SendMessage(listView, PInvoke.LVM_GETGROUPINFOBYINDEX, 0, ref lvgroup));
                Assert.Equal(expected, new string(lvgroup.pszHeader));
                Assert.True(lvgroup.iGroupId >= 0);
                Assert.Equal(LIST_VIEW_GROUP_ALIGN_FLAGS.LVGA_HEADER_LEFT | LIST_VIEW_GROUP_ALIGN_FLAGS.LVGA_FOOTER_LEFT, lvgroup.uAlign);
            }
        });

        // verify the remote process succeeded
        Assert.Equal(RemoteExecutor.SuccessExitCode, invokerHandle.ExitCode);
    }

    [WinFormsTheory]
    [MemberData(nameof(Alignment_Set_TestData))]
    public void ListViewGroup_HeaderAlignment_SetWithoutListView_GetReturnsExpected(string header, HorizontalAlignment value, string expectedHeader)
    {
        ListViewGroup group = new()
        {
            Header = header,
            HeaderAlignment = value
        };

        Assert.Equal(value, group.HeaderAlignment);
        Assert.Equal(expectedHeader, group.Header);

        // Set same.
        group.HeaderAlignment = value;
        Assert.Equal(value, group.HeaderAlignment);
        Assert.Equal(expectedHeader, group.Header);
    }

    [WinFormsTheory]
    [MemberData(nameof(Alignment_Set_TestData))]
    public void ListViewGroup_HeaderAlignment_SetWithListView_GetReturnsExpected(string header, HorizontalAlignment value, string expectedHeader)
    {
        using ListView listView = new();
        ListViewGroup group = new()
        {
            Header = header
        };

        listView.Groups.Add(group);

        group.HeaderAlignment = value;
        Assert.Equal(value, group.HeaderAlignment);
        Assert.Equal(expectedHeader, group.Header);
        Assert.False(listView.IsHandleCreated);

        // Set same.
        group.HeaderAlignment = value;
        Assert.Equal(value, group.HeaderAlignment);
        Assert.Equal(expectedHeader, group.Header);
        Assert.False(listView.IsHandleCreated);
    }

    [WinFormsTheory]
    [MemberData(nameof(Alignment_Set_TestData))]
    public void ListViewGroup_HeaderAlignment_SetWithListViewWithHandle_GetReturnsExpected(string header, HorizontalAlignment value, string expectedHeader)
    {
        using ListView listView = new();
        ListViewGroup group = new()
        {
            Header = header
        };

        listView.Groups.Add(group);
        Assert.NotEqual(IntPtr.Zero, listView.Handle);
        int invalidatedCallCount = 0;
        listView.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        listView.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        listView.HandleCreated += (sender, e) => createdCallCount++;

        group.HeaderAlignment = value;
        Assert.Equal(value, group.HeaderAlignment);
        Assert.Equal(expectedHeader, group.Header);
        Assert.True(listView.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);

        // Set same.
        group.HeaderAlignment = value;
        Assert.Equal(value, group.HeaderAlignment);
        Assert.Equal(expectedHeader, group.Header);
        Assert.True(listView.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    public static IEnumerable<TheoryDataRow<string, HorizontalAlignment, int>> HeaderAlignment_GetGroupInfo_TestData()
    {
        yield return new(string.Empty, HorizontalAlignment.Left, 0x00000001 | (int)LIST_VIEW_GROUP_ALIGN_FLAGS.LVGA_FOOTER_LEFT);
        yield return new(string.Empty, HorizontalAlignment.Center, 0x00000002 | (int)LIST_VIEW_GROUP_ALIGN_FLAGS.LVGA_FOOTER_LEFT);
        yield return new(string.Empty, HorizontalAlignment.Right, 0x00000004 | (int)LIST_VIEW_GROUP_ALIGN_FLAGS.LVGA_FOOTER_LEFT);

        yield return new("header", HorizontalAlignment.Left, 0x00000001 | (int)LIST_VIEW_GROUP_ALIGN_FLAGS.LVGA_FOOTER_LEFT);
        yield return new("header", HorizontalAlignment.Center, 0x00000002 | (int)LIST_VIEW_GROUP_ALIGN_FLAGS.LVGA_FOOTER_LEFT);
        yield return new("header", HorizontalAlignment.Right, 0x00000004 | (int)LIST_VIEW_GROUP_ALIGN_FLAGS.LVGA_FOOTER_LEFT);
    }

    [WinFormsTheory(Skip = "Crash with AbandonedMutexException. See: https://github.com/dotnet/arcade/issues/5325")]
    [MemberData(nameof(HeaderAlignment_GetGroupInfo_TestData))]
    public unsafe void ListView_HeaderAlignment_GetGroupInfo_Success(string headerParam, HorizontalAlignment valueParam, int expectedAlignParam)
    {
        // Run this from another thread as we call Application.EnableVisualStyles.
        RemoteExecutor.Invoke((header, valueString, expectedAlignString) =>
        {
            HorizontalAlignment value = (HorizontalAlignment)Enum.Parse(typeof(HorizontalAlignment), valueString);
            int expectedAlign = int.Parse(expectedAlignString);

            Application.EnableVisualStyles();
            using ListView listView = new();
            ListViewGroup group1 = new()
            {
                Header = header
            };

            listView.Groups.Add(group1);

            Assert.NotEqual(IntPtr.Zero, listView.Handle);
            group1.HeaderAlignment = value;

            Assert.Equal(1, (int)PInvokeCore.SendMessage(listView, PInvoke.LVM_GETGROUPCOUNT));
            char* buffer = stackalloc char[256];
            LVGROUP lvgroup = new()
            {
                cbSize = (uint)sizeof(LVGROUP),
                mask = LVGROUP_MASK.LVGF_HEADER | LVGROUP_MASK.LVGF_GROUPID | LVGROUP_MASK.LVGF_ALIGN,
                pszHeader = buffer,
                cchHeader = 256
            };

            Assert.Equal(1, PInvokeCore.SendMessage(listView, PInvoke.LVM_GETGROUPINFOBYINDEX, 0, ref lvgroup));
            Assert.Equal(header, new string(lvgroup.pszHeader));
            Assert.True(lvgroup.iGroupId >= 0);
            Assert.Equal(expectedAlign, (int)lvgroup.uAlign);
        }, headerParam, valueParam.ToString(), expectedAlignParam.ToString()).Dispose();
    }

    [WinFormsTheory]
    [InvalidEnumData<HorizontalAlignment>]
    public void ListViewGroup_HeaderAlignment_SetInvalid_ThrowsInvalidEnumArgumentException(HorizontalAlignment value)
    {
        ListViewGroup group = new();
        Assert.Throws<InvalidEnumArgumentException>("value", () => group.HeaderAlignment = value);
    }

    public static IEnumerable<TheoryDataRow<ListViewGroupCollapsedState, ListViewGroupCollapsedState>> CollapsedState_TestData()
    {
        yield return new(ListViewGroupCollapsedState.Default, ListViewGroupCollapsedState.Default);
        yield return new(ListViewGroupCollapsedState.Expanded, ListViewGroupCollapsedState.Expanded);
        yield return new(ListViewGroupCollapsedState.Collapsed, ListViewGroupCollapsedState.Collapsed);
    }

    [WinFormsTheory]
    [MemberData(nameof(CollapsedState_TestData))]
    public void ListViewGroup_Collapse_SetWithoutListView_GetReturnsExpected(ListViewGroupCollapsedState value, ListViewGroupCollapsedState expected)
    {
        ListViewGroup group = new()
        {
            CollapsedState = value
        };

        Assert.Equal(expected, group.CollapsedState);

        // Set same.
        group.CollapsedState = value;
        Assert.Equal(expected, group.CollapsedState);
    }

    [WinFormsTheory]
    [MemberData(nameof(CollapsedState_TestData))]
    public void ListViewGroup_Collapse_SetWithListView_GetReturnsExpected(ListViewGroupCollapsedState value, ListViewGroupCollapsedState expected)
    {
        using ListView listView = new();
        ListViewGroup group = new()
        {
            CollapsedState = value
        };

        listView.Groups.Add(group);

        Assert.Equal(expected, group.CollapsedState);
        Assert.Equal(group.CollapsedState, listView.Groups[0].CollapsedState);
        Assert.False(listView.IsHandleCreated);

        // Set same.
        group.CollapsedState = value;
        Assert.Equal(expected, group.CollapsedState);
        Assert.Equal(group.CollapsedState, listView.Groups[0].CollapsedState);
        Assert.False(listView.IsHandleCreated);
    }

    [WinFormsTheory]
    [MemberData(nameof(CollapsedState_TestData))]
    public void ListViewGroup_Collapse_SetWithListViewWithHandle_GetReturnsExpected(ListViewGroupCollapsedState value, ListViewGroupCollapsedState expected)
    {
        using ListView listView = new();
        ListViewGroup group = new()
        {
            CollapsedState = value
        };

        listView.Groups.Add(group);
        Assert.NotEqual(IntPtr.Zero, listView.Handle);
        int invalidatedCallCount = 0;
        listView.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        listView.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        listView.HandleCreated += (sender, e) => createdCallCount++;

        Assert.Equal(expected, group.CollapsedState);
        Assert.True(listView.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);

        // Set same.
        group.CollapsedState = value;
        Assert.Equal(expected, group.CollapsedState);
        Assert.True(listView.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    [WinFormsFact(Skip = "Crash with AbandonedMutexException. See: https://github.com/dotnet/arcade/issues/5325")]
    public unsafe void ListViewGroup_Collapse_GetGroupInfo_Success()
    {
        // Run this from another thread as we call Application.EnableVisualStyles.
        using RemoteInvokeHandle invokerHandle = RemoteExecutor.Invoke(() =>
        {
            foreach (TheoryDataRow<ListViewGroupCollapsedState, ListViewGroupCollapsedState> row in CollapsedState_TestData())
            {
                var (value, expectedCollapsedState) = row.Data;
                Application.EnableVisualStyles();

                using ListView listView = new();
                ListViewGroup group = new();
                listView.Groups.Add(group);

                Assert.NotEqual(IntPtr.Zero, listView.Handle);
                group.CollapsedState = value;

                Assert.Equal(1, (int)PInvokeCore.SendMessage(listView, PInvoke.LVM_GETGROUPCOUNT));
                LVGROUP lvgroup = new()
                {
                    cbSize = (uint)sizeof(LVGROUP),
                    mask = LVGROUP_MASK.LVGF_STATE | LVGROUP_MASK.LVGF_GROUPID,
                    stateMask = LIST_VIEW_GROUP_STATE_FLAGS.LVGS_COLLAPSIBLE | LIST_VIEW_GROUP_STATE_FLAGS.LVGS_COLLAPSED
                };

                Assert.Equal(1, (int)PInvokeCore.SendMessage(listView, PInvoke.LVM_GETGROUPINFOBYINDEX, 0, ref lvgroup));
                Assert.True(lvgroup.iGroupId >= 0);
                Assert.Equal(expectedCollapsedState, group.CollapsedState);
                if (expectedCollapsedState == ListViewGroupCollapsedState.Default)
                {
                    Assert.Equal(LIST_VIEW_GROUP_STATE_FLAGS.LVGS_NORMAL, lvgroup.state);
                }
                else if (expectedCollapsedState == ListViewGroupCollapsedState.Expanded)
                {
                    Assert.Equal(LIST_VIEW_GROUP_STATE_FLAGS.LVGS_COLLAPSIBLE, lvgroup.state);
                }
                else
                {
                    Assert.Equal(LIST_VIEW_GROUP_STATE_FLAGS.LVGS_COLLAPSIBLE | LIST_VIEW_GROUP_STATE_FLAGS.LVGS_COLLAPSED, lvgroup.state);
                }
            }
        });

        // verify the remote process succeeded
        Assert.Equal(RemoteExecutor.SuccessExitCode, invokerHandle.ExitCode);
    }

    [WinFormsTheory]
    [InvalidEnumData<ListViewGroupCollapsedState>]
    public void ListViewGroup_CollapsedState_SetInvalid_ThrowsInvalidEnumArgumentException(ListViewGroupCollapsedState value)
    {
        ListViewGroup group = new();
        Assert.Throws<InvalidEnumArgumentException>("value", () => group.CollapsedState = value);
    }

    [WinFormsTheory]
    [StringWithNullData]
    public void ListViewGroup_Name_Set_GetReturnsExpected(string value)
    {
        ListViewGroup group = new()
        {
            Name = value
        };

        Assert.Same(value, group.Name);

        // Set same.
        group.Name = value;
        Assert.Same(value, group.Name);
    }

    [WinFormsTheory]
    [NormalizedStringData]
    [InlineData("te\0xt", "te\0xt")]
    public void ListViewGroup_Task_SetWithoutListView_GetReturnsExpected(string value, string expected)
    {
        ListViewGroup group = new()
        {
            TaskLink = value
        };

        Assert.Equal(expected, group.TaskLink);

        // Set same.
        group.TaskLink = value;
        Assert.Equal(expected, group.TaskLink);
    }

    [WinFormsTheory]
    [NormalizedStringData]
    [InlineData("te\0xt", "te\0xt")]
    public void ListViewGroup_Task_SetWithListView_GetReturnsExpected(string value, string expected)
    {
        using ListView listView = new();
        ListViewGroup group = new();
        listView.Groups.Add(group);

        group.TaskLink = value;
        Assert.Equal(expected, group.TaskLink);
        Assert.False(listView.IsHandleCreated);

        // Set same.
        group.TaskLink = value;
        Assert.Equal(expected, group.TaskLink);
        Assert.False(listView.IsHandleCreated);
    }

    [WinFormsTheory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("header", "header")]
    [InlineData("te\0xt", "te\0xt")]
    [InlineData("ListViewGroup", "ListViewGroup")]
    public void ListViewGroup_Task_SetWithListViewWithHandle_GetReturnsExpected(string value, string expected)
    {
        using ListView listView = new();
        ListViewGroup group = new();
        listView.Groups.Add(group);
        Assert.NotEqual(IntPtr.Zero, listView.Handle);
        int invalidatedCallCount = 0;
        listView.Invalidated += (sender, e) => invalidatedCallCount++;
        int styleChangedCallCount = 0;
        listView.StyleChanged += (sender, e) => styleChangedCallCount++;
        int createdCallCount = 0;
        listView.HandleCreated += (sender, e) => createdCallCount++;

        group.TaskLink = value;
        Assert.Equal(expected, group.TaskLink);
        Assert.True(listView.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);

        // Set same.
        group.TaskLink = value;
        Assert.Equal(expected, group.TaskLink);
        Assert.True(listView.IsHandleCreated);
        Assert.Equal(0, invalidatedCallCount);
        Assert.Equal(0, styleChangedCallCount);
        Assert.Equal(0, createdCallCount);
    }

    [WinFormsFact(Skip = "Crash with AbandonedMutexException. See: https://github.com/dotnet/arcade/issues/5325")]
    public unsafe void ListViewGroup_Task_GetGroupInfo_Success()
    {
        // Run this from another thread as we call Application.EnableVisualStyles.
        using RemoteInvokeHandle invokerHandle = RemoteExecutor.Invoke(() =>
        {
            // This needs to be outside the loop.
            char* buffer = stackalloc char[256];

            foreach (object[] data in Property_TypeString_GetGroupInfo_TestData())
            {
                string value = (string)data[0];
                string expected = (string)data[1];

                Application.EnableVisualStyles();

                using ListView listView = new();
                ListViewGroup group = new();
                listView.Groups.Add(group);

                Assert.NotEqual(IntPtr.Zero, listView.Handle);
                group.TaskLink = value;

                Assert.Equal(1, (int)PInvokeCore.SendMessage(listView, PInvoke.LVM_GETGROUPCOUNT));
                LVGROUP lvgroup = new()
                {
                    cbSize = (uint)sizeof(LVGROUP),
                    mask = LVGROUP_MASK.LVGF_TASK | LVGROUP_MASK.LVGF_GROUPID,
                    pszTask = buffer,
                    cchTask = 256
                };

                Assert.Equal(1, PInvokeCore.SendMessage(listView, PInvoke.LVM_GETGROUPINFOBYINDEX, 0, ref lvgroup));
                Assert.Equal(expected, new string(lvgroup.pszTask));
                Assert.True(lvgroup.iGroupId >= 0);
            }
        });

        // Verify the remote process succeeded.
        Assert.Equal(RemoteExecutor.SuccessExitCode, invokerHandle.ExitCode);
    }

    [WinFormsTheory]
    [StringWithNullData]
    public void ListViewGroup_Tag_Set_GetReturnsExpected(string value)
    {
        ListViewGroup group = new()
        {
            Tag = value
        };

        Assert.Same(value, group.Tag);

        // Set same.
        group.Tag = value;
        Assert.Same(value, group.Tag);
    }

    public static IEnumerable<TheoryDataRow<ListViewGroup>> Serialize_Deserialize_TestData()
    {
        yield return new(new ListViewGroup());
        yield return new(new ListViewGroup("header", HorizontalAlignment.Center) { Name = "name", Tag = "tag" });

        ListViewGroup groupWithEmptyItems = new();
        Assert.Empty(groupWithEmptyItems.Items);
        yield return new(groupWithEmptyItems);

        ListViewGroup groupWithItems = new();
        groupWithItems.Items.Add(new ListViewItem("text"));
        yield return new(groupWithItems);
    }

    [WinFormsTheory]
    [MemberData(nameof(Serialize_Deserialize_TestData))]
    public void ListViewGroup_Serialize_Deserialize_Success(ListViewGroup group)
    {
        using BinaryFormatterScope formatterScope = new(enable: true);
        using MemoryStream stream = new();
#pragma warning disable SYSLIB0011 // Type or member is obsolete
        // cs/binary-formatter-without-binder
        BinaryFormatter formatter = new(); // CodeQL [SM04191] : This is a test. Safe use because the deserialization process is performed on trusted data and the types are controlled and validated.
        formatter.Serialize(stream, group);
        stream.Seek(0, SeekOrigin.Begin);

        // cs/dangerous-binary-deserialization
        ListViewGroup result = Assert.IsType<ListViewGroup>(formatter.Deserialize(stream)); // CodeQL [SM03722] : Deserialization is performed on trusted data and the types are controlled and validated.
#pragma warning restore SYSLIB0011
        Assert.Equal(group.Header, result.Header);
        Assert.Equal(group.HeaderAlignment, result.HeaderAlignment);
        Assert.Equal(group.Items.Cast<ListViewItem>().Select(i => i.Text), result.Items.Cast<ListViewItem>().Select(i => i.Text));
        Assert.Equal(group.Name, result.Name);
        Assert.Equal(group.Tag, result.Tag);
    }

    [WinFormsTheory]
    [NormalizedStringData]
    public void ListViewGroup_ToString_Invoke_ReturnsExpected(string header, string expected)
    {
        ListViewGroup group = new(header);
        Assert.Equal(expected, group.ToString());
    }

    [WinFormsFact]
    public void ListViewGroup_ISerializableGetObjectData_InvokeSimple_Success()
    {
        ListViewGroup group = new();
        ISerializable iSerializable = group;
        SerializationInfo info = new(typeof(ListViewGroup), new FormatterConverter());
        StreamingContext context = default;

        iSerializable.GetObjectData(info, context);
        Assert.Equal("ListViewGroup", info.GetString("Header"));
        Assert.Equal(HorizontalAlignment.Left, info.GetValue("HeaderAlignment", typeof(HorizontalAlignment)));
        Assert.Throws<SerializationException>(() => info.GetString("Name"));
        Assert.Null(info.GetValue("Tag", typeof(object)));
        Assert.Throws<SerializationException>(() => info.GetInt32("ItemsCount"));
    }

    [WinFormsFact]
    public void ListViewGroup_ISerializableGetObjectData_InvokeWithEmptyItems_Success()
    {
        ListViewGroup group = new();
        Assert.Empty(group.Items);

        ISerializable iSerializable = group;
        SerializationInfo info = new(typeof(ListViewGroup), new FormatterConverter());
        StreamingContext context = default;

        iSerializable.GetObjectData(info, context);
        Assert.Equal("ListViewGroup", info.GetString("Header"));
        Assert.Equal(HorizontalAlignment.Left, info.GetValue("HeaderAlignment", typeof(HorizontalAlignment)));
        Assert.Throws<SerializationException>(() => info.GetString("Name"));
        Assert.Null(info.GetValue("Tag", typeof(object)));
        Assert.Throws<SerializationException>(() => info.GetInt32("ItemsCount"));
    }

    [WinFormsFact]
    public void ListViewGroup_ISerializableGetObjectData_InvokeWithItems_Success()
    {
        ListViewGroup group = new();
        group.Items.Add(new ListViewItem("text"));

        ISerializable iSerializable = group;
        SerializationInfo info = new(typeof(ListViewGroup), new FormatterConverter());
        StreamingContext context = default;

        iSerializable.GetObjectData(info, context);
        Assert.Equal("ListViewGroup", info.GetString("Header"));
        Assert.Equal(HorizontalAlignment.Left, info.GetValue("HeaderAlignment", typeof(HorizontalAlignment)));
        Assert.Throws<SerializationException>(() => info.GetString("Name"));
        Assert.Null(info.GetValue("Tag", typeof(object)));
        Assert.Equal(1, info.GetInt32("ItemsCount"));
        Assert.Equal("text", ((ListViewItem)info.GetValue("Item0", typeof(ListViewItem))).Text);
    }

    [WinFormsFact]
    public void ListViewGroup_ISerializableGetObjectData_NullInfo_ThrowsArgumentNullException()
    {
        ListViewGroup group = new();
        ISerializable iSerializable = group;
        StreamingContext context = default;
        Assert.Throws<ArgumentNullException>("info", () => iSerializable.GetObjectData(null, context));
    }

    [WinFormsFact]
    public void ListViewGroup_InvokeAdd_DoesNotAddTreeViewItemToList()
    {
        using ListView listView = new();
        ListViewItem listViewItem = new();
        ListViewItem listViewItemGroup = new();
        ListViewGroup listViewGroup = new();
        var accessor = KeyboardToolTipStateMachine.Instance.TestAccessor;
        listView.Groups.Add(listViewGroup);
        listView.Items.Add(listViewItem);
        listViewGroup.Items.Add(listViewItemGroup);

        Assert.True(accessor.IsToolTracked(listViewItem));
        Assert.False(accessor.IsToolTracked(listViewItemGroup));
    }

    [WinFormsFact]
    public void ListViewGroup_InvokeRemove_DoesNotRemoveTreeViewItemFromList()
    {
        using ListView listView = new();
        ListViewItem listViewItem = new();
        ListViewGroup listViewGroup = new();
        var accessor = KeyboardToolTipStateMachine.Instance.TestAccessor;
        listView.Groups.Add(listViewGroup);
        listView.Items.Add(listViewItem);
        listViewGroup.Items.Add(listViewItem);

        Assert.True(accessor.IsToolTracked(listViewItem));

        listViewGroup.Items.Remove(listViewItem);
        Assert.True(accessor.IsToolTracked(listViewItem));
    }

    [WinFormsFact]
    public void ListViewGroup_Items_AddDetachedItems_SetsGroupAndKeepsOrder()
    {
        // A group that is not in any ListView owns the items added to it, in the order they were added.
        ListViewGroup group = new();
        ListViewItem first = new("first");
        ListViewItem second = new("second");

        Assert.Same(first, group.Items.Add(first));
        Assert.Same(second, group.Items.Add(second));
        ListViewItem third = group.Items.Add("third");

        Assert.Equal([first, second, third], group.Items.Cast<ListViewItem>());
        Assert.Same(group, first.Group);
        Assert.Same(group, second.Group);
        Assert.Same(group, third.Group);
        Assert.Equal("third", third.Text);
        Assert.Equal(1, group.Items.IndexOf(second));
        Assert.Null(group.ListView);
        Assert.Null(first.ListView);
    }

    [WinFormsFact]
    public void ListViewGroup_Items_AddItemFromOtherGroup_TransfersMembership()
    {
        // Adding an item that belongs to another detached group moves it; the source group keeps its other items.
        ListViewGroup source = new();
        ListViewGroup target = new();
        ListViewItem moved = new("moved");
        ListViewItem remaining = new("remaining");
        source.Items.Add(moved);
        source.Items.Add(remaining);

        target.Items.Add(moved);

        Assert.Same(target, moved.Group);
        Assert.Same(source, remaining.Group);
        Assert.Equal([remaining], source.Items.Cast<ListViewItem>());
        Assert.Equal([moved], target.Items.Cast<ListViewItem>());
    }

    [WinFormsFact]
    public void ListViewGroup_Items_InsertDetachedItems_PlacesAtIndexAndTransfersMembership()
    {
        // Insert places items at the start, middle and end, and moves an item out of its previous group.
        ListViewGroup source = new();
        ListViewGroup group = new();
        ListViewItem start = new("start");
        ListViewItem middle = new("middle");
        ListViewItem end = new("end");
        ListViewItem existing = new("existing");
        group.Items.Add(existing);
        source.Items.Add(middle);

        Assert.Same(start, group.Items.Insert(0, start));
        Assert.Same(end, group.Items.Insert(group.Items.Count, end));
        Assert.Same(middle, group.Items.Insert(1, middle));

        Assert.Equal([start, middle, existing, end], group.Items.Cast<ListViewItem>());
        Assert.Same(group, start.Group);
        Assert.Same(group, middle.Group);
        Assert.Same(group, end.Group);
        Assert.Empty(source.Items);
    }

    [WinFormsTheory]
    [InlineData(-1)]
    [InlineData(2)]
    public void ListViewGroup_Items_InsertInvalidIndex_ThrowsAndLeavesMembershipUnchanged(int index)
    {
        // An out-of-range insert is rejected before the item joins the group.
        ListViewGroup group = new();
        ListViewItem existing = new("existing");
        ListViewItem item = new("item");
        group.Items.Add(existing);

        Assert.Throws<ArgumentOutOfRangeException>("index", () => group.Items.Insert(index, item));

        Assert.Null(item.Group);
        Assert.Equal([existing], group.Items.Cast<ListViewItem>());
    }

    [WinFormsFact]
    public void ListViewGroup_Items_AddRangeArray_AppendsInOrderAndTransfersMembership()
    {
        // AddRange appends items in array order and removes each one from the group it previously belonged to.
        ListViewGroup firstSource = new();
        ListViewGroup secondSource = new();
        ListViewGroup target = new();
        ListViewItem existing = new("existing");
        ListViewItem fromFirst = new("fromFirst");
        ListViewItem fromSecond = new("fromSecond");
        ListViewItem ungrouped = new("ungrouped");
        ListViewItem staysInFirst = new("staysInFirst");
        target.Items.Add(existing);
        firstSource.Items.Add(fromFirst);
        firstSource.Items.Add(staysInFirst);
        secondSource.Items.Add(fromSecond);

        target.Items.AddRange([fromFirst, ungrouped, fromSecond]);

        Assert.Equal([existing, fromFirst, ungrouped, fromSecond], target.Items.Cast<ListViewItem>());
        Assert.Same(target, fromFirst.Group);
        Assert.Same(target, ungrouped.Group);
        Assert.Same(target, fromSecond.Group);
        Assert.Equal([staysInFirst], firstSource.Items.Cast<ListViewItem>());
        Assert.Same(firstSource, staysInFirst.Group);
        Assert.Empty(secondSource.Items);
    }

    [WinFormsFact]
    public void ListViewGroup_Items_AddRangeOtherGroupItems_MovesAllItemsInOrder()
    {
        // AddRange with another group's item collection snapshots it, appends every item after the existing ones and empties the source.
        ListViewGroup source = new();
        ListViewGroup target = new();
        ListViewItem existing = new("existing");
        ListViewItem first = new("first");
        ListViewItem second = new("second");
        ListViewItem third = new("third");
        target.Items.Add(existing);
        source.Items.AddRange([first, second, third]);

        target.Items.AddRange(source.Items);

        Assert.Equal([existing, first, second, third], target.Items.Cast<ListViewItem>());
        Assert.Empty(source.Items);
        Assert.Same(target, existing.Group);
        Assert.Same(target, first.Group);
        Assert.Same(target, second.Group);
        Assert.Same(target, third.Group);
    }

    [WinFormsFact]
    public void ListViewGroup_Items_AddRangeNull_ThrowsArgumentNullException()
    {
        // Null ranges are rejected for both AddRange overloads without changing the group.
        ListViewGroup group = new();

        Assert.Throws<ArgumentNullException>("items", () => group.Items.AddRange((ListViewItem[])null));
        Assert.Throws<ArgumentNullException>("items", () => group.Items.AddRange((ListView.ListViewItemCollection)null));
        Assert.Empty(group.Items);
    }

    [WinFormsFact]
    public void ListViewItem_Group_SetDetachedGroups_UpdatesGroupItems()
    {
        // Assigning ListViewItem.Group moves the item between detached groups, ignores repeated assignments and null clears it.
        ListViewGroup first = new();
        ListViewGroup second = new();
        ListViewItem constructed = new("constructed", first);
        ListViewItem item = new("item");

        Assert.Equal([constructed], first.Items.Cast<ListViewItem>());

        item.Group = first;
        Assert.Same(first, item.Group);
        Assert.Equal([constructed, item], first.Items.Cast<ListViewItem>());

        item.Group = second;
        Assert.Same(second, item.Group);
        Assert.Equal([constructed], first.Items.Cast<ListViewItem>());
        Assert.Equal([item], second.Items.Cast<ListViewItem>());

        // Assigning the current group again must not add a second entry.
        item.Group = second;
        Assert.Equal([item], second.Items.Cast<ListViewItem>());

        item.Group = null;
        Assert.Null(item.Group);
        Assert.Empty(second.Items);

        item.Group = null;
        Assert.Null(item.Group);
        Assert.Equal([constructed], first.Items.Cast<ListViewItem>());
        Assert.Same(first, constructed.Group);
    }

    [WinFormsFact]
    public void ListViewGroup_Items_RemoveDetachedItems_ClearsGroupAndKeepsRemainingOrder()
    {
        // Remove, RemoveAt and RemoveByKey detach only the targeted item and keep the remaining items in order.
        ListViewGroup group = new();
        ListViewItem first = new("first") { Name = "first" };
        ListViewItem second = new("second") { Name = "second" };
        ListViewItem third = new("third") { Name = "third" };
        ListViewItem fourth = new("fourth") { Name = "fourth" };
        ListViewItem fifth = new("fifth") { Name = "fifth" };
        group.Items.AddRange([first, second, third, fourth, fifth]);

        group.Items.Remove(second);
        Assert.Null(second.Group);
        Assert.Equal([first, third, fourth, fifth], group.Items.Cast<ListViewItem>());

        group.Items.RemoveAt(0);
        Assert.Null(first.Group);
        Assert.Equal([third, fourth, fifth], group.Items.Cast<ListViewItem>());

        // The key match is case-insensitive and removes the middle survivor.
        group.Items.RemoveByKey("FOURTH");
        Assert.Null(fourth.Group);
        Assert.Equal([third, fifth], group.Items.Cast<ListViewItem>());
        Assert.Same(group, third.Group);
        Assert.Same(group, fifth.Group);
    }

    [WinFormsFact]
    public void ListViewGroup_Items_RemoveNonMember_LeavesBothGroupsUnchanged()
    {
        // Removing an item that belongs to a different group must not detach it from that group, and lookups still find only members.
        ListViewGroup group = new();
        ListViewGroup other = new();
        ListViewItem member = new("member") { Name = "member" };
        ListViewItem otherMember = new("otherMember");
        ListViewItem ungrouped = new("ungrouped");
        group.Items.Add(member);
        other.Items.Add(otherMember);

        group.Items.Remove(otherMember);
        group.Items.Remove(ungrouped);
        group.Items.RemoveByKey("missing");

        Assert.True(group.Items.Contains(member));
        Assert.Equal(0, group.Items.IndexOf(member));
        Assert.True(group.Items.ContainsKey("MEMBER"));
        Assert.False(group.Items.Contains(otherMember));
        Assert.Equal(-1, group.Items.IndexOf(otherMember));
        Assert.False(group.Items.ContainsKey("missing"));
        Assert.Same(other, otherMember.Group);
        Assert.Equal([otherMember], other.Items.Cast<ListViewItem>());
        Assert.Null(ungrouped.Group);
        Assert.Equal([member], group.Items.Cast<ListViewItem>());
        Assert.Same(group, member.Group);
    }

    [WinFormsTheory]
    [InlineData(-1)]
    [InlineData(1)]
    public void ListViewGroup_Items_RemoveAtInvalidIndex_ThrowsAndLeavesMembershipUnchanged(int index)
    {
        // An out-of-range RemoveAt is rejected and the existing member stays in the group.
        ListViewGroup group = new();
        ListViewItem member = new("member");
        group.Items.Add(member);

        Assert.Throws<ArgumentOutOfRangeException>("index", () => group.Items.RemoveAt(index));

        Assert.Same(group, member.Group);
        Assert.Equal([member], group.Items.Cast<ListViewItem>());
    }

    [WinFormsFact]
    public void ListViewGroup_Items_ClearSingleItem_DetachesItem()
    {
        // Clearing a detached group with one item empties it and clears the item's group; clearing again is a no-op.
        ListViewGroup group = new();
        ListViewItem item = new("item");
        group.Items.Add(item);

        group.Items.Clear();

        Assert.Empty(group.Items);
        Assert.Null(item.Group);

        group.Items.Clear();
        Assert.Empty(group.Items);
    }

    [WinFormsFact]
    public void ListViewGroup_Items_SetIndexerToCurrentItem_KeepsMembership()
    {
        // Assigning the item already stored at an index keeps the same membership and order.
        ListViewGroup group = new();
        ListViewItem first = new("first");
        ListViewItem second = new("second");
        group.Items.AddRange([first, second]);

        group.Items[1] = second;

        Assert.Equal([first, second], group.Items.Cast<ListViewItem>());
        Assert.Same(group, first.Group);
        Assert.Same(group, second.Group);
    }
}
