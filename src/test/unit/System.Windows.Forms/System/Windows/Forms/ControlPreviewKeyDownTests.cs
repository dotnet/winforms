// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests the effect of preview handlers on input-key classification.
/// </summary>
public class ControlPreviewKeyDownTests
{
    [WinFormsTheory]
    [InlineData((int)PInvokeCore.WM_KEYDOWN, false, PreProcessControlState.MessageNotNeeded)]
    [InlineData((int)PInvokeCore.WM_KEYDOWN, true, PreProcessControlState.MessageNeeded)]
    [InlineData((int)PInvokeCore.WM_SYSKEYDOWN, false, PreProcessControlState.MessageNotNeeded)]
    [InlineData((int)PInvokeCore.WM_SYSKEYDOWN, true, PreProcessControlState.MessageNeeded)]
    public static void PreProcessControlMessage_PreviewKeyDown_ClassifiesNavigationKey(
        int messageId,
        bool isInputKey,
        PreProcessControlState expected)
    {
        // A navigation key is classified as input only when the preview handler opts in.
        using PreviewKeyControl control = new();
        int previewCount = 0;
        control.PreviewKeyDown += (sender, e) =>
        {
            previewCount++;
            Assert.Same(control, sender);
            Assert.Equal(Keys.Right | Keys.Control, e.KeyData);
            Assert.Equal(Keys.Right, e.KeyCode);
            Assert.False(e.IsInputKey);
            e.IsInputKey = isInputKey;
        };

        Message message = new() { Msg = messageId, WParam = (nint)Keys.Right };
        PreProcessControlState actual = Control.PreProcessControlMessageInternal(
            control, ref message, previewModifiers: Keys.Control);

        Assert.Equal(expected, actual);
        Assert.Equal(1, previewCount);
        Assert.Equal(isInputKey ? 0 : 1, control.PreProcessMessageCallCount);
        Assert.Equal(isInputKey ? 0 : 1, control.IsInputKeyCallCount);
        Assert.False(control.IsHandleCreated);
    }

    /// <summary>
    ///  Leaves general message preprocessing unhandled so the test only exercises key classification.
    /// </summary>
    private sealed class PreviewKeyControl : Control
    {
        public int PreProcessMessageCallCount { get; private set; }

        public int IsInputKeyCallCount { get; private set; }

        /// <inheritdoc/>
        public override bool PreProcessMessage(ref Message msg)
        {
            PreProcessMessageCallCount++;

            return false;
        }

        /// <inheritdoc/>
        protected override bool IsInputKey(Keys keyData)
        {
            IsInputKeyCallCount++;
            Assert.Equal(Keys.Right | Keys.Control, keyData);

            return base.IsInputKey(keyData);
        }
    }
}
