// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Drawing;
using System.Private.Windows.Graphics;
using System.Private.Windows.Ole;
using Windows.Win32.System.SystemServices;
using Com = Windows.Win32.System.Com;
using DragDropHelper = System.Private.Windows.Ole.DragDropHelper<
    System.Windows.Forms.Ole.WinFormsOleServices,
    System.Windows.Forms.DataFormats.Format>;
using OleDropEffect = Windows.Win32.System.Ole.DROPEFFECT;
using OleIDropTarget = Windows.Win32.System.Ole.IDropTarget;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Verifies how drag images and drop description settings (<see cref="DragEventArgs.DropImageType"/>,
///  <see cref="DragEventArgs.Message"/> and <see cref="DragEventArgs.MessageReplacementToken"/>) flow into the shell
///  drag-and-drop formats, and that malformed descriptions and image ownership never disturb the data being transferred.
/// </summary>
public class DragDropDescriptionTests
{
    private const int MaxDescriptionLength = (int)PInvokeCore.MAX_PATH - 1;

    private static unsafe (DROPIMAGETYPE Type, string Message, string Insert)? ReadDropDescription(DataObject dataObject)
    {
        if (!dataObject.TryGetData(PInvokeCore.CFSTR_DROPDESCRIPTION, autoConvert: false, out DragDropFormat? format))
        {
            return null;
        }

        DROPDESCRIPTION* description = (DROPDESCRIPTION*)PInvokeCore.GlobalLock(format.Medium.hGlobal);
        try
        {
            return (description->type, description->szMessage.ToString(), description->szInsert.ToString());
        }
        finally
        {
            PInvokeCore.GlobalUnlock(format.Medium.hGlobal);
        }
    }

    private static unsafe bool? ReadBooleanFormat(DataObject dataObject, string formatName)
    {
        if (!dataObject.TryGetData(formatName, autoConvert: false, out DragDropFormat? format))
        {
            return null;
        }

        BOOL* value = (BOOL*)PInvokeCore.GlobalLock(format.Medium.hGlobal);
        try
        {
            return *value == true;
        }
        finally
        {
            PInvokeCore.GlobalUnlock(format.Medium.hGlobal);
        }
    }

    [Fact]
    public void DragEventArgs_Clone_CopiesDropFeedbackSettings()
    {
        // The drop target keeps a copy of the handler's last drop feedback; the copy must carry every value so the
        // next drag event can be seeded with it.
        DataObject data = new();
        DragEventArgs original = new(data, 1, 2, 3, DragDropEffects.All, DragDropEffects.Move, DropImageType.Move, "Move to %1", "Documents");

        DragEventArgs clone = original.Clone();

        clone.Should().NotBeSameAs(original);
        clone.Data.Should().BeSameAs(data);
        clone.KeyState.Should().Be(1);
        clone.X.Should().Be(2);
        clone.Y.Should().Be(3);
        clone.AllowedEffect.Should().Be(DragDropEffects.All);
        clone.Effect.Should().Be(DragDropEffects.Move);
        clone.DropImageType.Should().Be(DropImageType.Move);
        clone.Message.Should().Be("Move to %1");
        clone.MessageReplacementToken.Should().Be("Documents");
        clone.Equals(original).Should().BeTrue();
    }

    public static TheoryData<Action<DragEventArgs>> DragEventArgs_FeedbackChange_TheoryData() => new()
    {
        e => e.DropImageType = DropImageType.Copy,
        e => e.Message = "Copy to %1",
        e => e.Message = null,
        e => e.MessageReplacementToken = "Desktop",
        e => e.MessageReplacementToken = null,
        e => e.Effect = DragDropEffects.Copy
    };

    [Theory]
    [MemberData(nameof(DragEventArgs_FeedbackChange_TheoryData))]
    public void DragEventArgs_Equals_FeedbackChange_ReturnsFalse(Action<DragEventArgs> change)
    {
        // Changing any drop feedback value makes the event differ from the remembered one, which is what tells the
        // drop target to publish a new drop description.
        DragEventArgs original = new(new DataObject(), 1, 2, 3, DragDropEffects.All, DragDropEffects.Move, DropImageType.Move, "Move to %1", "Documents");
        DragEventArgs changed = original.Clone();

        change(changed);

        changed.Equals(original).Should().BeFalse();
    }

    [Fact]
    public void DragEventArgs_Equals_NullOrDataless_ReturnsExpected()
    {
        // An event is equal to itself, never equal to null, and two distinct events without data are never
        // considered equal, so a drop description is always republished for them.
        DragEventArgs dataless = new(null, 1, 2, 3, DragDropEffects.All, DragDropEffects.Move, DropImageType.Move, "Move to %1", "Documents");

        dataless.Equals(dataless).Should().BeTrue();
        dataless.Equals(null).Should().BeFalse();
        dataless.Clone().Equals(dataless).Should().BeFalse();
    }

    [Fact]
    public void SetDropDescription_DragEventArgsNullText_StoresEmptyTextAndUpdatesArgs()
    {
        // A handler may leave the message and replacement token null; the description is published with empty
        // text and the event reflects the values that were actually used.
        DataObject dataObject = new();
        DragEventArgs e = new(dataObject, 0, 0, 0, DragDropEffects.Copy, DragDropEffects.Copy, DropImageType.Warning, message: null, messageReplacementToken: null);

        try
        {
            DragDropHelper.SetDropDescription(e);

            e.Message.Should().BeEmpty();
            e.MessageReplacementToken.Should().BeEmpty();
            ReadDropDescription(dataObject).Should().Be((DROPIMAGETYPE.DROPIMAGE_WARNING, string.Empty, string.Empty));
        }
        finally
        {
            DragDropHelper.ReleaseDragDropFormats(dataObject);
        }
    }

    [Fact]
    public void SetDropDescription_DragEventArgsWithoutComVisibleData_DoesNothing()
    {
        // Drop descriptions can only be attached to WinForms data objects. Events carrying other or no data are
        // left untouched instead of failing.
        DragEventArgs withoutData = new(null, 0, 0, 0, DragDropEffects.Copy, DragDropEffects.Copy, DropImageType.Copy, message: null, messageReplacementToken: null);
        DragEventArgs withCustomData = new(new PlainDataObject(), 0, 0, 0, DragDropEffects.Copy, DragDropEffects.Copy, DropImageType.Copy, message: null, messageReplacementToken: null);

        DragDropHelper.SetDropDescription(withoutData);
        DragDropHelper.SetDropDescription(withCustomData);

        withoutData.Message.Should().BeNull();
        withoutData.MessageReplacementToken.Should().BeNull();
        withCustomData.Message.Should().BeNull();
        withCustomData.MessageReplacementToken.Should().BeNull();
    }

    [Fact]
    public void ClearDropDescription_NullDataObject_DoesNotThrow()
    {
        // Clearing the description before any data object was seen is a harmless no-op.
        Action action = () => DragDropHelper.ClearDropDescription(null);
        action.Should().NotThrow();
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void SetDropDescription_LongestAllowedText_RoundTrips(bool longMessage, bool longToken)
    {
        // The shell description fields hold MAX_PATH characters including the terminator, so text one character
        // shorter than MAX_PATH is the longest accepted and must be stored without truncation.
        DataObject dataObject = new();
        string message = longMessage ? new string('m', MaxDescriptionLength) : "Copy to %1";
        string token = longToken ? new string('t', MaxDescriptionLength) : "Documents";

        try
        {
            DragDropHelper.SetDropDescription(dataObject, DROPIMAGETYPE.DROPIMAGE_COPY, message, token);

            ReadDropDescription(dataObject).Should().Be((DROPIMAGETYPE.DROPIMAGE_COPY, message, token));
        }
        finally
        {
            DragDropHelper.ReleaseDragDropFormats(dataObject);
        }
    }

    [Fact]
    public void SetDropDescription_FormatMarkers_StoredVerbatim()
    {
        // The %1 and %% markers are interpreted by the shell when it draws the description, so they are stored
        // exactly as the application supplied them.
        DataObject dataObject = new();

        try
        {
            DragDropHelper.SetDropDescription(dataObject, DROPIMAGETYPE.DROPIMAGE_LABEL, "100%% into %1", "%1 folder");

            ReadDropDescription(dataObject).Should().Be((DROPIMAGETYPE.DROPIMAGE_LABEL, "100%% into %1", "%1 folder"));
        }
        finally
        {
            DragDropHelper.ReleaseDragDropFormats(dataObject);
        }
    }

    [Fact]
    public void SetDropDescription_Replaced_LatestDescriptionAndTextVisibilityWin()
    {
        // A later description replaces the earlier one, and publishing a description also asks the shell to show
        // its text.
        DataObject dataObject = new();

        try
        {
            DragDropHelper.SetDropDescription(dataObject, DROPIMAGETYPE.DROPIMAGE_COPY, "Copy to %1", "Documents");
            DragDropHelper.SetDropDescription(dataObject, DROPIMAGETYPE.DROPIMAGE_LINK, "Create link in %1", "Desktop");

            ReadDropDescription(dataObject).Should().Be((DROPIMAGETYPE.DROPIMAGE_LINK, "Create link in %1", "Desktop"));
            ReadBooleanFormat(dataObject, DataFormatNames.IsShowingText).Should().BeTrue();
            DragDropHelper.IsInDragLoop(dataObject).Should().BeTrue();
        }
        finally
        {
            DragDropHelper.ReleaseDragDropFormats(dataObject);
        }
    }

    public static TheoryData<int, int, int, string> MalformedDropDescription_TheoryData() => new()
    {
        { (int)DROPIMAGETYPE.DROPIMAGE_INVALID - 1, 0, 0, "dropImageType" },
        { (int)DROPIMAGETYPE.DROPIMAGE_NOIMAGE + 1, 0, 0, "dropImageType" },
        { (int)DROPIMAGETYPE.DROPIMAGE_COPY, (int)PInvokeCore.MAX_PATH, 0, "message" },
        { (int)DROPIMAGETYPE.DROPIMAGE_COPY, 0, (int)PInvokeCore.MAX_PATH, "messageReplacementToken" },
        { (int)DROPIMAGETYPE.DROPIMAGE_COPY, (int)PInvokeCore.MAX_PATH + 100, (int)PInvokeCore.MAX_PATH + 100, "message" }
    };

    [Theory]
    [MemberData(nameof(MalformedDropDescription_TheoryData))]
    public void SetDropDescription_Malformed_ThrowsAndLeavesDataUntouched(int dropImageType, int messageLength, int tokenLength, string expectedParamName)
    {
        // A malformed description is rejected before anything is written: the transferred data, its formats and
        // any previously published description are left exactly as they were.
        DataObject dataObject = new();
        dataObject.SetText("payload");

        try
        {
            DragDropHelper.SetDropDescription(dataObject, DROPIMAGETYPE.DROPIMAGE_MOVE, "Move to %1", "Documents");
            string[] formatsBefore = dataObject.GetFormats();

            Action action = () => DragDropHelper.SetDropDescription(
                dataObject,
                (DROPIMAGETYPE)dropImageType,
                new string('m', messageLength),
                new string('t', tokenLength));

            if (expectedParamName == "dropImageType")
            {
                action.Should().Throw<InvalidEnumArgumentException>().WithParameterName(expectedParamName);
            }
            else
            {
                action.Should().Throw<ArgumentOutOfRangeException>().WithParameterName(expectedParamName);
            }

            dataObject.GetFormats().Should().Equal(formatsBefore);
            dataObject.GetText().Should().Be("payload");
            ReadDropDescription(dataObject).Should().Be((DROPIMAGETYPE.DROPIMAGE_MOVE, "Move to %1", "Documents"));
        }
        finally
        {
            DragDropHelper.ReleaseDragDropFormats(dataObject);
        }
    }

    [Theory]
    [MemberData(nameof(MalformedDropDescription_TheoryData))]
    public void SetDropDescription_MalformedOnFreshData_DoesNotEnterDragLoop(int dropImageType, int messageLength, int tokenLength, string expectedParamName)
    {
        // A malformed description on data that has never been dragged is rejected without flagging the data as
        // being in a shell drag loop or adding any drag-and-drop formats next to the application's payload.
        DataObject dataObject = new();
        dataObject.SetText("payload");
        string[] formatsBefore = dataObject.GetFormats();

        Action action = () => DragDropHelper.SetDropDescription(
            dataObject,
            (DROPIMAGETYPE)dropImageType,
            new string('m', messageLength),
            new string('t', tokenLength));

        if (expectedParamName == "dropImageType")
        {
            action.Should().Throw<InvalidEnumArgumentException>().WithParameterName(expectedParamName);
        }
        else
        {
            action.Should().Throw<ArgumentOutOfRangeException>().WithParameterName(expectedParamName);
        }

        dataObject.GetFormats().Should().Equal(formatsBefore);
        dataObject.GetText().Should().Be("payload");
        DragDropHelper.IsInDragLoop(dataObject).Should().BeFalse();
        ReadDropDescription(dataObject).Should().BeNull();
    }

    [Fact]
    public void SetDropDescription_EndOfDragLoop_KeepsTransferredData()
    {
        // Ending the drag loop releases the memory behind the drop description format, while the application's
        // own data stays available to the drop target.
        DataObject dataObject = new();
        dataObject.SetText("payload");

        DragDropHelper.SetDropDescription(dataObject, DROPIMAGETYPE.DROPIMAGE_COPY, "Copy to %1", "Documents");
        DragDropHelper.SetInDragLoop(dataObject, inDragLoop: false);

        dataObject.TryGetData(PInvokeCore.CFSTR_DROPDESCRIPTION, autoConvert: false, out DragDropFormat? description).Should().BeTrue();
        description!.Medium.hGlobal.IsNull.Should().BeTrue();
        dataObject.GetText().Should().Be("payload");
    }

    private static unsafe (HBITMAP Bitmap, Size Size, Point Offset)? ReadDragImage(DataObject dataObject)
    {
        if (!dataObject.TryGetData(DataFormatNames.DragImageBits, autoConvert: false, out DragDropFormat? format))
        {
            return null;
        }

        SHDRAGIMAGE* dragImage = (SHDRAGIMAGE*)PInvokeCore.GlobalLock(format.Medium.hGlobal);
        try
        {
            return (dragImage->hbmpDragImage, dragImage->sizeDragImage, dragImage->ptOffset);
        }
        finally
        {
            PInvokeCore.GlobalUnlock(format.Medium.hGlobal);
        }
    }

    [WinFormsTheory]
    [BoolData]
    public void SetDragImage_Bitmap_PublishesImageAndCallerKeepsBitmap(bool useDefaultDragImage)
    {
        // Setting a drag image publishes the image, cursor offset and default-image choice for the shell, turns on
        // drop description text, and leaves the application's bitmap untouched and still owned by the application.
        DataObject dataObject = new();
        dataObject.SetText("payload");
        using Bitmap bitmap = new(3, 2);
        bitmap.SetPixel(2, 1, Color.Red);

        try
        {
            DragDropHelper.SetDragImage(dataObject, bitmap, new Point(1, 2), useDefaultDragImage);

            (HBITMAP Bitmap, Size Size, Point Offset)? dragImage = ReadDragImage(dataObject);
            dragImage.Should().NotBeNull();
            dragImage!.Value.Bitmap.IsNull.Should().BeFalse();
            dragImage.Value.Size.Should().Be(new Size(3, 2));
            dragImage.Value.Offset.Should().Be(new Point(1, 2));
            ReadBooleanFormat(dataObject, DataFormatNames.IsShowingText).Should().BeTrue();
            ReadBooleanFormat(dataObject, DataFormatNames.UsingDefaultDragImage).Should().Be(useDefaultDragImage);
            DragDropHelper.IsInDragLoop(dataObject).Should().BeTrue();
            dataObject.GetText().Should().Be("payload");

            bitmap.Size.Should().Be(new Size(3, 2));
            bitmap.GetPixel(2, 1).ToArgb().Should().Be(Color.Red.ToArgb());
        }
        finally
        {
            DragDropHelper.ReleaseDragDropFormats(dataObject);
        }
    }

    [WinFormsTheory]
    [BoolData]
    public void SetDragImage_GiveFeedbackEventArgs_UsesEventImageSettings(bool useDefaultDragImage)
    {
        // The feedback event overload publishes the image, offset and default-image choice carried by the event.
        DataObject dataObject = new();
        using Bitmap bitmap = new(4, 3);
        GiveFeedbackEventArgs e = new(DragDropEffects.Copy, useDefaultCursors: false, bitmap, new Point(3, 1), useDefaultDragImage);

        try
        {
            DragDropHelper.SetDragImage(dataObject, e);

            (HBITMAP Bitmap, Size Size, Point Offset)? dragImage = ReadDragImage(dataObject);
            dragImage.Should().NotBeNull();
            dragImage!.Value.Bitmap.IsNull.Should().BeFalse();
            dragImage.Value.Size.Should().Be(new Size(4, 3));
            dragImage.Value.Offset.Should().Be(new Point(3, 1));
            ReadBooleanFormat(dataObject, DataFormatNames.UsingDefaultDragImage).Should().Be(useDefaultDragImage);
            e.DragImage.Should().BeSameAs(bitmap);
        }
        finally
        {
            DragDropHelper.ReleaseDragDropFormats(dataObject);
        }
    }

    [WinFormsFact]
    public void SetDragImage_NullImage_PublishesEmptyImageSize()
    {
        // Without a bitmap the shell receives an empty image size, so no application image is drawn; the shell may
        // still substitute its own placeholder handle.
        DataObject dataObject = new();

        try
        {
            DragDropHelper.SetDragImage(dataObject, dragImage: null, new Point(5, 6), usingDefaultDragImage: false);

            (HBITMAP Bitmap, Size Size, Point Offset)? dragImage = ReadDragImage(dataObject);
            dragImage.Should().NotBeNull();
            dragImage!.Value.Size.Should().Be(Size.Empty);
            dragImage.Value.Offset.Should().Be(new Point(5, 6));
            ReadBooleanFormat(dataObject, DataFormatNames.UsingDefaultDragImage).Should().BeFalse();
        }
        finally
        {
            DragDropHelper.ReleaseDragDropFormats(dataObject);
        }
    }

    [WinFormsFact]
    public void SetDragImage_ConvertsBitmapOnce_PublishedImageStaysValid()
    {
        // Setting the drag image converts the application's bitmap to a native handle exactly once and hands it to
        // the shell's drag image manager. The published image stays a live bitmap of the application's size after the
        // application disposes its bitmap.
        DataObject dataObject = new();

        try
        {
            RecordingBitmap recordingBitmap;
            using (Bitmap bitmap = new(2, 2))
            {
                recordingBitmap = new(bitmap);
                DragDropHelper.SetDragImage(dataObject, recordingBitmap, Point.Empty, usingDefaultDragImage: false);
            }

            recordingBitmap.HandleCount.Should().Be(1);

            (HBITMAP Bitmap, Size Size, Point Offset)? dragImage = ReadDragImage(dataObject);
            dragImage.Should().NotBeNull();
            ((OBJ_TYPE)PInvokeCore.GetObjectType(dragImage!.Value.Bitmap)).Should().Be(OBJ_TYPE.OBJ_BITMAP);
            dragImage.Value.Size.Should().Be(new Size(2, 2));
        }
        finally
        {
            DragDropHelper.ReleaseDragDropFormats(dataObject);
        }
    }

    [WinFormsFact]
    public void SetDragImage_WithDropDescription_BothPublished()
    {
        // A drag image and a drop description can be configured on the same data; neither replaces the other and
        // the description text stays visible on the custom image.
        DataObject dataObject = new();
        using Bitmap bitmap = new(2, 2);

        try
        {
            DragDropHelper.SetDropDescription(dataObject, DROPIMAGETYPE.DROPIMAGE_COPY, "Copy to %1", "Documents");
            DragDropHelper.SetDragImage(dataObject, bitmap, Point.Empty, usingDefaultDragImage: false);

            ReadDropDescription(dataObject).Should().Be((DROPIMAGETYPE.DROPIMAGE_COPY, "Copy to %1", "Documents"));
            ReadDragImage(dataObject).Should().NotBeNull();
            ReadBooleanFormat(dataObject, DataFormatNames.IsShowingText).Should().BeTrue();
        }
        finally
        {
            DragDropHelper.ReleaseDragDropFormats(dataObject);
        }
    }

    public static TheoryData<DropImageType, string?, string?, string, string> DropTargetDragEnter_TheoryData() => new()
    {
        { DropImageType.None, "Nothing to do", string.Empty, "Nothing to do", string.Empty },
        { DropImageType.Copy, "Copy to %1", "Documents", "Copy to %1", "Documents" },
        { DropImageType.Move, "Move to %1", "Documents", "Move to %1", "Documents" },
        { DropImageType.Link, "Create link in %1", "Desktop", "Create link in %1", "Desktop" },
        { DropImageType.Label, "Update metadata in %1", "Document", "Update metadata in %1", "Document" },
        { DropImageType.Warning, null, null, string.Empty, string.Empty },
        { DropImageType.NoImage, "Copy to %1", "Documents", "Copy to %1", "Documents" }
    };

    [WinFormsTheory]
    [MemberData(nameof(DropTargetDragEnter_TheoryData))]
    public unsafe void DropTarget_DragEnter_HandlerDescription_PublishedToData(
        DropImageType dropImageType,
        string? message,
        string? token,
        string expectedMessage,
        string expectedToken)
    {
        // When a DragEnter handler chooses a drop image and text, the drop target publishes them as the shell drop
        // description on the dragged data and still reports the handler's effect.
        DataObject dataObject = new();
        RecordingDropTarget owner = new()
        {
            DragEnterHandler = e =>
            {
                e.Effect = DragDropEffects.Copy;
                e.DropImageType = dropImageType;
                e.Message = message;
                e.MessageReplacementToken = token;
            }
        };

        OleIDropTarget.Interface target = new DropTarget(owner);
        using var native = ComHelpers.GetComScope<Com.IDataObject>(dataObject);

        try
        {
            OleDropEffect effect = OleDropEffect.DROPEFFECT_COPY | OleDropEffect.DROPEFFECT_MOVE;
            target.DragEnter(native, MODIFIERKEYS_FLAGS.MK_LBUTTON, default, &effect).Should().Be(HRESULT.S_OK);

            effect.Should().Be(OleDropEffect.DROPEFFECT_COPY);
            ReadDropDescription(dataObject).Should().Be(((DROPIMAGETYPE)dropImageType, expectedMessage, expectedToken));
        }
        finally
        {
            target.DragLeave();
            DragDropHelper.ReleaseDragDropFormats(dataObject);
        }
    }

    [WinFormsFact]
    public unsafe void DropTarget_DragEnter_NoDropImageType_LeavesDataUntouched()
    {
        // Handlers that do not opt into drop descriptions leave the dragged data without any description and out
        // of the shell drag loop, and leaving the target does not add one.
        DataObject dataObject = new();
        dataObject.SetText("payload");
        string[] formatsBefore = dataObject.GetFormats();
        RecordingDropTarget owner = new() { DragEnterHandler = e => e.Effect = DragDropEffects.Copy };

        OleIDropTarget.Interface target = new DropTarget(owner);
        using var native = ComHelpers.GetComScope<Com.IDataObject>(dataObject);

        OleDropEffect effect = OleDropEffect.DROPEFFECT_COPY;
        target.DragEnter(native, MODIFIERKEYS_FLAGS.MK_LBUTTON, default, &effect).Should().Be(HRESULT.S_OK);
        target.DragLeave().Should().Be(HRESULT.S_OK);

        owner.DragLeaveCount.Should().Be(1);
        dataObject.GetFormats().Should().Equal(formatsBefore);
        DragDropHelper.IsInDragLoop(dataObject).Should().BeFalse();
        ReadDropDescription(dataObject).Should().BeNull();
    }

    [WinFormsFact]
    public unsafe void DropTarget_DragOver_SeedsAndRepublishesOnlyChangedDescription()
    {
        // DragOver handlers start with the previous drop feedback. Unchanged feedback is not republished, while a
        // changed message replaces the published description.
        DataObject dataObject = new();
        RecordingDropTarget owner = new()
        {
            DragEnterHandler = e =>
            {
                e.Effect = DragDropEffects.Move;
                e.DropImageType = DropImageType.Move;
                e.Message = "Move to %1";
                e.MessageReplacementToken = "Documents";
            }
        };

        OleIDropTarget.Interface target = new DropTarget(owner);
        using var native = ComHelpers.GetComScope<Com.IDataObject>(dataObject);
        POINTL point = new() { x = 10, y = 20 };

        try
        {
            OleDropEffect effect = OleDropEffect.DROPEFFECT_MOVE;
            target.DragEnter(native, MODIFIERKEYS_FLAGS.MK_LBUTTON, point, &effect);

            // Reset the published description; a DragOver with identical feedback must not publish it again.
            DragDropHelper.ClearDropDescription(dataObject);

            effect = OleDropEffect.DROPEFFECT_MOVE;
            target.DragOver(MODIFIERKEYS_FLAGS.MK_LBUTTON, point, &effect);

            owner.LastDragOver!.DropImageType.Should().Be(DropImageType.Move);
            owner.LastDragOver.Message.Should().Be("Move to %1");
            owner.LastDragOver.MessageReplacementToken.Should().Be("Documents");
            owner.LastDragOver.Effect.Should().Be(DragDropEffects.Move);
            ReadDropDescription(dataObject).Should().Be((DROPIMAGETYPE.DROPIMAGE_INVALID, string.Empty, string.Empty));

            owner.DragOverHandler = e => e.MessageReplacementToken = "Desktop";
            effect = OleDropEffect.DROPEFFECT_MOVE;
            target.DragOver(MODIFIERKEYS_FLAGS.MK_LBUTTON, point, &effect);

            ReadDropDescription(dataObject).Should().Be((DROPIMAGETYPE.DROPIMAGE_MOVE, "Move to %1", "Desktop"));
        }
        finally
        {
            target.DragLeave();
            DragDropHelper.ReleaseDragDropFormats(dataObject);
        }
    }

    [WinFormsFact]
    public unsafe void DropTarget_DragLeave_ClearsPublishedDescription()
    {
        // Leaving the target resets the shell drop description to its default so the source no longer shows the
        // target's text.
        DataObject dataObject = new();
        RecordingDropTarget owner = new()
        {
            DragEnterHandler = e =>
            {
                e.Effect = DragDropEffects.Copy;
                e.DropImageType = DropImageType.Copy;
                e.Message = "Copy to %1";
                e.MessageReplacementToken = "Documents";
            }
        };

        OleIDropTarget.Interface target = new DropTarget(owner);
        using var native = ComHelpers.GetComScope<Com.IDataObject>(dataObject);

        try
        {
            OleDropEffect effect = OleDropEffect.DROPEFFECT_COPY;
            target.DragEnter(native, MODIFIERKEYS_FLAGS.MK_LBUTTON, default, &effect);
            target.DragLeave().Should().Be(HRESULT.S_OK);

            owner.DragLeaveCount.Should().Be(1);
            ReadDropDescription(dataObject).Should().Be((DROPIMAGETYPE.DROPIMAGE_INVALID, string.Empty, string.Empty));
        }
        finally
        {
            DragDropHelper.ReleaseDragDropFormats(dataObject);
        }
    }

    [WinFormsFact]
    public unsafe void DropTarget_Drop_SeedsFeedbackAndClearsDescription()
    {
        // On drop, the handler sees the last drop feedback, the published description is reset, and the
        // application's data is still delivered with the handler's effect.
        DataObject dataObject = new();
        dataObject.SetText("payload");
        string? droppedText = null;
        RecordingDropTarget owner = new()
        {
            DragEnterHandler = e =>
            {
                e.Effect = DragDropEffects.Link;
                e.DropImageType = DropImageType.Link;
                e.Message = "Create link in %1";
                e.MessageReplacementToken = "Desktop";
            },
            DragDropHandler = e =>
            {
                droppedText = e.Data!.GetData(DataFormats.Text) as string;
                e.Effect = DragDropEffects.Link;
            }
        };

        OleIDropTarget.Interface target = new DropTarget(owner);
        using var native = ComHelpers.GetComScope<Com.IDataObject>(dataObject);

        try
        {
            OleDropEffect effect = OleDropEffect.DROPEFFECT_COPY | OleDropEffect.DROPEFFECT_LINK;
            target.DragEnter(native, MODIFIERKEYS_FLAGS.MK_LBUTTON, default, &effect);

            effect = OleDropEffect.DROPEFFECT_COPY | OleDropEffect.DROPEFFECT_LINK;
            target.Drop(native, default, default, &effect).Should().Be(HRESULT.S_OK);

            effect.Should().Be(OleDropEffect.DROPEFFECT_LINK);
            owner.LastDragDrop!.DropImageType.Should().Be(DropImageType.Link);
            owner.LastDragDrop.Message.Should().Be("Create link in %1");
            owner.LastDragDrop.MessageReplacementToken.Should().Be("Desktop");
            droppedText.Should().Be("payload");
            ReadDropDescription(dataObject).Should().Be((DROPIMAGETYPE.DROPIMAGE_INVALID, string.Empty, string.Empty));
        }
        finally
        {
            DragDropHelper.ReleaseDragDropFormats(dataObject);
        }
    }

    [WinFormsTheory]
    [BoolData]
    public unsafe void DropTarget_NextDrag_AfterLeaveOrDrop_StartsWithoutPreviousFeedback(bool endWithDrop)
    {
        // After a drag that published a description leaves or drops, the next drag over the same target starts
        // with no drop feedback, so a handler that does not opt in publishes nothing on the new data.
        DataObject firstData = new();
        DataObject secondData = new();
        RecordingDropTarget owner = new()
        {
            DragEnterHandler = e =>
            {
                e.Effect = DragDropEffects.Copy;
                e.DropImageType = DropImageType.Copy;
                e.Message = "Copy to %1";
                e.MessageReplacementToken = "Documents";
            }
        };

        OleIDropTarget.Interface target = new DropTarget(owner);

        try
        {
            using (var firstNative = ComHelpers.GetComScope<Com.IDataObject>(firstData))
            {
                OleDropEffect effect = OleDropEffect.DROPEFFECT_COPY;
                target.DragEnter(firstNative, MODIFIERKEYS_FLAGS.MK_LBUTTON, default, &effect);
                if (endWithDrop)
                {
                    effect = OleDropEffect.DROPEFFECT_COPY;
                    target.Drop(firstNative, default, default, &effect);
                }
                else
                {
                    target.DragLeave();
                }
            }

            owner.DragEnterHandler = e => e.Effect = DragDropEffects.Copy;
            using var secondNative = ComHelpers.GetComScope<Com.IDataObject>(secondData);
            OleDropEffect secondEffect = OleDropEffect.DROPEFFECT_COPY;
            target.DragEnter(secondNative, MODIFIERKEYS_FLAGS.MK_LBUTTON, default, &secondEffect);
            secondEffect = OleDropEffect.DROPEFFECT_COPY;
            target.DragOver(MODIFIERKEYS_FLAGS.MK_LBUTTON, default, &secondEffect);
            target.DragLeave();

            owner.LastDragEnter!.DropImageType.Should().Be(DropImageType.Invalid);
            owner.LastDragEnter.Message.Should().BeEmpty();
            owner.LastDragEnter.MessageReplacementToken.Should().BeEmpty();
            owner.LastDragOver!.DropImageType.Should().Be(DropImageType.Invalid);
            owner.LastDragOver.Message.Should().BeEmpty();
            ReadDropDescription(secondData).Should().BeNull();
            DragDropHelper.IsInDragLoop(secondData).Should().BeFalse();
        }
        finally
        {
            DragDropHelper.ReleaseDragDropFormats(firstData);
            DragDropHelper.ReleaseDragDropFormats(secondData);
        }
    }

    private sealed class RecordingDropTarget : IDropTarget
    {
        public Action<DragEventArgs>? DragEnterHandler { get; set; }
        public Action<DragEventArgs>? DragOverHandler { get; set; }
        public Action<DragEventArgs>? DragDropHandler { get; set; }
        public DragEventArgs? LastDragEnter { get; private set; }
        public DragEventArgs? LastDragOver { get; private set; }
        public DragEventArgs? LastDragDrop { get; private set; }
        public int DragLeaveCount { get; private set; }

        public void OnDragEnter(DragEventArgs e)
        {
            LastDragEnter = e.Clone();
            DragEnterHandler?.Invoke(e);
        }

        public void OnDragOver(DragEventArgs e)
        {
            LastDragOver = e.Clone();
            DragOverHandler?.Invoke(e);
        }

        public void OnDragLeave(EventArgs e) => DragLeaveCount++;

        public void OnDragDrop(DragEventArgs e)
        {
            LastDragDrop = e.Clone();
            DragDropHandler?.Invoke(e);
        }
    }

    private sealed class RecordingBitmap(Bitmap bitmap) : IBitmap
    {
        public int HandleCount { get; private set; }

        public Size Size => bitmap.Size;

        public HBITMAP GetHbitmap()
        {
            HandleCount++;
            return ((IBitmap)bitmap).GetHbitmap();
        }
    }

    private sealed class PlainDataObject : IDataObject
    {
        public object? GetData(string format, bool autoConvert) => null;
        public object? GetData(string format) => null;
        public object? GetData(Type format) => null;
        public void SetData(string format, bool autoConvert, object? data) { }
        public void SetData(string format, object? data) { }
        public void SetData(Type format, object? data) { }
        public void SetData(object? data) { }
        public bool GetDataPresent(string format, bool autoConvert) => false;
        public bool GetDataPresent(string format) => false;
        public bool GetDataPresent(Type format) => false;
        public string[] GetFormats(bool autoConvert) => [];
        public string[] GetFormats() => [];
    }
}
