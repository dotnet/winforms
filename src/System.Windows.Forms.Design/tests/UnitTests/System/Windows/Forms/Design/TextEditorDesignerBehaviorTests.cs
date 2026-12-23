// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing;
using System.Drawing.Design;
using System.Reflection;
using System.Windows.Forms.Design.Behavior;
using Moq;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Exercises text editor sizing, smart tags, and property editing in a designer host.
/// </summary>
public class TextEditorDesignerBehaviorTests
{
    // Scenario: The hosted text box offers vertical resizing only when multiline or not automatically sized.
    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TextBox_MultilineSmartTag_UpdatesResizeRulesAndNotifiesHost(bool multiline, bool autoSize)
    {
        using DesignSurface surface = new(typeof(Form));
        var host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        var textBox = (TextBox)host.CreateComponent(typeof(TextBox));
        var designer = Assert.IsType<TextBoxDesigner>(host.GetDesigner(textBox));
        TypeDescriptor.GetProperties(textBox)[nameof(TextBox.AutoSize)]!.SetValue(textBox, autoSize);
        TypeDescriptor.GetProperties(textBox)[nameof(TextBox.Multiline)]!.SetValue(textBox, multiline);
        textBox.Text = "Keep this text";
        var changes = (IComponentChangeService)surface.GetService(typeof(IComponentChangeService))!;
        List<ComponentChangedEventArgs> notifications = [];
        changes.ComponentChanged += (_, e) =>
        {
            if (ReferenceEquals(e.Component, textBox) && e.Member?.Name == nameof(TextBox.Multiline))
            {
                notifications.Add(e);
            }
        };

        AssertResizeRules(multiline);
        var actions = Assert.IsType<TextBoxActionList>(Assert.Single(designer.ActionLists));
        actions.Multiline = !multiline;
        Assert.Equal(!multiline, textBox.Multiline);
        Assert.Equal(!multiline, actions.Multiline);
        AssertResizeRules(!multiline);
        actions.Multiline = multiline;
        AssertResizeRules(multiline);

        Assert.Equal("Keep this text", textBox.Text);
        Assert.Collection(notifications,
            e => { Assert.Equal(multiline, e.OldValue); Assert.Equal(!multiline, e.NewValue); },
            e => { Assert.Equal(!multiline, e.OldValue); Assert.Equal(multiline, e.NewValue); });

        void AssertResizeRules(bool isMultiline)
        {
            SelectionRules expected = isMultiline || !autoSize
                ? SelectionRules.AllSizeable
                : SelectionRules.LeftSizeable | SelectionRules.RightSizeable;
            Assert.Equal(expected, designer.SelectionRules & SelectionRules.AllSizeable);
        }
    }

    // Scenario: Text baselines retain the border-specific offset in both single-line and multiline mode.
    [WinFormsTheory]
    [InlineData(false, BorderStyle.None, 0)]
    [InlineData(false, BorderStyle.FixedSingle, 2)]
    [InlineData(false, BorderStyle.Fixed3D, 3)]
    [InlineData(true, BorderStyle.None, 0)]
    [InlineData(true, BorderStyle.FixedSingle, 2)]
    [InlineData(true, BorderStyle.Fixed3D, 3)]
    public void TextBox_HostedBaseline_TracksBorderAndMultiline(bool multiline, BorderStyle border, int offset)
    {
        using DesignSurface surface = new(typeof(Form));
        var host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        var textBox = (TextBox)host.CreateComponent(typeof(TextBox));
        textBox.Multiline = multiline;
        textBox.BorderStyle = border;
        var designer = Assert.IsType<TextBoxDesigner>(host.GetDesigner(textBox));

        AssertBaseline(designer, textBox, offset);
        AssertBaseline(designer, textBox, offset);
    }

    // Scenario: Numeric editors allow horizontal resizing unless automatically sized, with a border-specific baseline.
    [WinFormsTheory]
    [InlineData(false, false, BorderStyle.None, -1)]
    [InlineData(false, false, BorderStyle.FixedSingle, 2)]
    [InlineData(false, false, BorderStyle.Fixed3D, 2)]
    [InlineData(false, true, BorderStyle.None, -1)]
    [InlineData(false, true, BorderStyle.FixedSingle, 2)]
    [InlineData(false, true, BorderStyle.Fixed3D, 2)]
    [InlineData(true, false, BorderStyle.None, -1)]
    [InlineData(true, false, BorderStyle.FixedSingle, 2)]
    [InlineData(true, false, BorderStyle.Fixed3D, 2)]
    [InlineData(true, true, BorderStyle.None, -1)]
    [InlineData(true, true, BorderStyle.FixedSingle, 2)]
    [InlineData(true, true, BorderStyle.Fixed3D, 2)]
    public void UpDown_HostedSizingAndBaseline_StayFixedHeight(bool domain, bool autoSize, BorderStyle border, int offset)
    {
        using DesignSurface surface = new(typeof(Form));
        var host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        var control = (UpDownBase)host.CreateComponent(domain ? typeof(DomainUpDown) : typeof(NumericUpDown));
        control.AutoSize = autoSize;
        control.BorderStyle = border;
        var designer = Assert.IsType<UpDownBaseDesigner>(host.GetDesigner(control));

        SelectionRules expected = autoSize
            ? SelectionRules.None
            : SelectionRules.LeftSizeable | SelectionRules.RightSizeable;
        Assert.Equal(expected, designer.SelectionRules & SelectionRules.AllSizeable);
        AssertBaseline(designer, control, offset);
        AssertBaseline(designer, control, offset);
    }

    // Scenario: The designer hooks both editor children before or after handle creation and restores them on disposal.
    [WinFormsTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void UpDown_ChildWindowTargets_SurviveRecreationAndRestore(bool domain, bool createHandleFirst)
    {
        using UpDownBase control = domain ? new DomainUpDown() : new NumericUpDown();
        Control[] children = control.Controls.Cast<Control>().ToArray();
        Assert.Equal(2, children.Length);
        Assert.Single(children.OfType<TextBox>());
        IWindowTarget[] originalTargets = children.Select(child => child.WindowTarget).ToArray();
        if (createHandleFirst)
        {
            CreateHandles();
        }

        Mock<ISite> site = new();
        site.Setup(s => s.DesignMode).Returns(true);
        site.Setup(s => s.GetService(typeof(IDesignerHost))).Returns(new Mock<IDesignerHost>().Object);
        control.Site = site.Object;
        using UpDownBaseDesigner designer = new();
        designer.Initialize(control);
        CreateHandles();
        IWindowTarget[] hookedTargets = children.Select(child => child.WindowTarget).ToArray();
        for (int i = 0; i < children.Length; i++)
        {
            Assert.NotSame(originalTargets[i], hookedTargets[i]);
        }

        typeof(Control).GetMethod("RecreateHandle", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(control, null);
        CreateHandles();
        for (int i = 0; i < children.Length; i++)
        {
            Assert.Same(hookedTargets[i], children[i].WindowTarget);
        }

        designer.Dispose();
        for (int i = 0; i < children.Length; i++)
        {
            Assert.Same(originalTargets[i], children[i].WindowTarget);
            Assert.False(children[i].IsDisposed);
        }

        void CreateHandles()
        {
            _ = control.Handle;
            foreach (Control child in children)
            {
                _ = child.Handle;
            }
        }
    }

    // Scenario: Dismissal commits text, Ctrl+Enter removes its newline, Escape cancels, and the next edit starts cleanly.
    [WinFormsTheory]
    [InlineData(Keys.None, "replacement\r\nsecond line", "replacement\r\nsecond line")]
    [InlineData(Keys.None, "", "")]
    [InlineData(Keys.Escape, "replacement\r\nsecond line", "original")]
    [InlineData(Keys.Escape, "", "original")]
    [InlineData(Keys.Control | Keys.Enter, "replacement\r\n", "replacement")]
    [InlineData(Keys.Control | Keys.Enter, "first\r\nsecond\r\n", "first\r\nsecond")]
    public void TextPropertyEditor_AcceptOrCancel_PreservesTextAndResetsSession(
        Keys dismissalKey, string replacement, string expected)
    {
        using DesignSurface surface = new(typeof(Form));
        var host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        var textBox = (TextBox)host.CreateComponent(typeof(TextBox));
        PropertyDescriptor text = TypeDescriptor.GetProperties(textBox)[nameof(TextBox.Text)]!;
        var editor = Assert.IsType<MultilineStringEditor>(text.GetEditor(typeof(UITypeEditor)));
        text.SetValue(textBox, "original");
        Mock<IWindowsFormsEditorService> service = new(MockBehavior.Strict);
        Mock<IServiceProvider> provider = new(MockBehavior.Strict);
        provider.Setup(p => p.GetService(typeof(IWindowsFormsEditorService))).Returns(service.Object);
        Control? editorControl = null;
        Keys nextKey = dismissalKey;
        string nextText = replacement;
        string initialText = "original";
        service.Setup(s => s.CloseDropDown());
        service.Setup(s => s.DropDownControl(It.IsAny<Control>())).Callback<Control>(control =>
        {
            editorControl = control;
            _ = control.Handle;
            Assert.Equal(initialText, control.Text);
            control.Text = nextText;
            if (nextKey == Keys.Escape)
            {
                typeof(Control).GetMethod("ProcessDialogKey", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(control, [Keys.Escape]);
            }
            else if (nextKey == (Keys.Control | Keys.Enter))
            {
                typeof(Control).GetMethod("OnKeyDown", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(control, [new KeyEventArgs(nextKey)]);
            }
        });

        try
        {
            object? result = editor.EditValue(null, provider.Object, text.GetValue(textBox));
            Assert.Equal(expected, result);
            _ = textBox.Handle;
            textBox.Select(1, 2);
            Assert.Equal(1, textBox.SelectionStart);
            Assert.Equal(2, textBox.SelectionLength);
            text.SetValue(textBox, result);
            Assert.Equal(expected, textBox.Text);
            Assert.Equal(0, textBox.SelectionStart);
            Assert.Equal(0, textBox.SelectionLength);
            Assert.Equal(string.Empty, editorControl!.Text);

            nextKey = Keys.None;
            nextText = "accepted next time";
            initialText = expected;
            result = editor.EditValue(null, provider.Object, text.GetValue(textBox));
            Assert.Equal(nextText, result);
            text.SetValue(textBox, result);
            Assert.Equal(nextText, textBox.Text);
            Assert.Equal(string.Empty, editorControl.Text);
            service.Verify(s => s.DropDownControl(It.IsAny<Control>()), Times.Exactly(2));
            service.Verify(s => s.CloseDropDown(),
                dismissalKey == (Keys.Control | Keys.Enter) ? Times.Once() : Times.Never());
        }
        finally
        {
            editorControl?.Dispose();
        }
    }

    private static void AssertBaseline(ControlDesigner designer, Control control, int offset)
    {
        var baseline = Assert.Single(designer.SnapLines.Cast<SnapLine>(),
            line => line.SnapLineType == SnapLineType.Baseline);
        Assert.Equal(SnapLinePriority.Medium, baseline.Priority);
        Assert.Equal(DesignerUtils.GetTextBaseline(control, ContentAlignment.TopLeft) + offset, baseline.Offset);
    }
}
