// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.ExceptionServices;

namespace System.Windows.Forms.Tests;

public class TaskDialogButtonTests
{
    private const uint TDM_CLICK_BUTTON = PInvokeCore.WM_USER + 102;
    private const uint BCM_GETIDEALSIZE = 0x1601;
    private const uint BCM_GETNOTE = 0x160A;
    private const uint BCM_SETSHIELD = 0x160C;
    private const uint BCM_GETNOTELENGTH = 0x160B;
    private const int ButtonTypeMask = 0xF;
    private const int IDCLOSE = 8;
    private const int IDRETRY = 4;

    // Scenario: A new custom button has no text, is enabled, closes the dialog, shows no
    // shield, is visible and is not bound to any page.
    [Fact]
    public void TaskDialogButton_Ctor_Default()
    {
        TaskDialogButton button = new();

        Assert.Null(button.Text);
        Assert.True(button.Enabled);
        Assert.True(button.AllowCloseDialog);
        Assert.False(button.ShowShieldIcon);
        Assert.True(button.Visible);
        Assert.Null(button.BoundPage);
        Assert.Null(button.Tag);
        Assert.Equal(typeof(TaskDialogButton).FullName, button.ToString());
    }

    // Scenario: The text, enabled and allow-close values passed to the constructor are
    // reflected by the corresponding properties.
    [Theory]
    [InlineData("Save", true, true)]
    [InlineData("Save", false, false)]
    [InlineData("", true, false)]
    [InlineData(null, false, true)]
    public void TaskDialogButton_Ctor_String_Bool_Bool(string? text, bool enabled, bool allowCloseDialog)
    {
        TaskDialogButton button = new(text, enabled, allowCloseDialog);

        Assert.Equal(text, button.Text);
        Assert.Equal(enabled, button.Enabled);
        Assert.Equal(allowCloseDialog, button.AllowCloseDialog);
        Assert.False(button.ShowShieldIcon);
        Assert.True(button.Visible);
    }

    // Scenario: Properties of an unbound custom button can be changed freely and ToString
    // returns the current text.
    [Fact]
    public void TaskDialogButton_Properties_SetUnbound_GetReturnsExpected()
    {
        TaskDialogButton button = new("Initial")
        {
            Text = "Changed",
            Enabled = false,
            AllowCloseDialog = false,
            ShowShieldIcon = true,
            Visible = false
        };

        Assert.Equal("Changed", button.Text);
        Assert.Equal("Changed", button.ToString());
        Assert.False(button.Enabled);
        Assert.False(button.AllowCloseDialog);
        Assert.True(button.ShowShieldIcon);
        Assert.False(button.Visible);
    }

    public static TheoryData<Func<TaskDialogButton>, string> StandardButtons_TestData() => new()
    {
        { () => TaskDialogButton.OK, "OK" },
        { () => TaskDialogButton.Cancel, "Cancel" },
        { () => TaskDialogButton.Abort, "Abort" },
        { () => TaskDialogButton.Retry, "Retry" },
        { () => TaskDialogButton.Ignore, "Ignore" },
        { () => TaskDialogButton.Yes, "Yes" },
        { () => TaskDialogButton.No, "No" },
        { () => TaskDialogButton.Close, "Close" },
        { () => TaskDialogButton.Help, "Help" },
        { () => TaskDialogButton.TryAgain, "TryAgain" },
        { () => TaskDialogButton.Continue, "Continue" }
    };

    // Scenario: Every standard button getter returns a new instance whose text is the
    // result name; separate instances of the same standard button compare equal, and the
    // OS-provided text cannot be replaced.
    [Theory]
    [MemberData(nameof(StandardButtons_TestData))]
    public void TaskDialogButton_StandardButton_NewEqualInstanceWithReadOnlyText(Func<TaskDialogButton> factory, string expectedText)
    {
        TaskDialogButton button = factory();
        TaskDialogButton other = factory();

        Assert.NotSame(button, other);
        Assert.Equal(expectedText, button.Text);
        Assert.Equal(expectedText, button.ToString());
        Assert.True(button.Equals(other));
        Assert.True(button == other);
        Assert.False(button != other);
        Assert.Equal(button.GetHashCode(), other.GetHashCode());
        Assert.True(button.Enabled);
        Assert.True(button.AllowCloseDialog);
        Assert.True(button.Visible);
        Assert.Throws<InvalidOperationException>(() => button.Text = "Other");
        Assert.Equal(expectedText, button.Text);
    }

    // Scenario: Different standard buttons, custom buttons with the same text and a custom
    // button named like a standard button are never equal; a custom button only equals itself.
    [Fact]
    public void TaskDialogButton_Equals_DistinguishesStandardAndCustomButtons()
    {
        TaskDialogButton custom = new("OK");
        TaskDialogButton sameText = new("OK");
        TaskDialogButton? missing = null;
        TaskDialogButton? alsoMissing = null;

        Assert.False(TaskDialogButton.OK == TaskDialogButton.Cancel);
        Assert.True(TaskDialogButton.OK != TaskDialogButton.Cancel);
        Assert.False(custom.Equals(sameText));
        Assert.False(custom == sameText);
        Assert.False(custom.Equals(TaskDialogButton.OK));
        Assert.False(TaskDialogButton.OK.Equals(custom));
        Assert.False(TaskDialogButton.OK.Equals(null));
        Assert.False(TaskDialogButton.OK == missing);
        Assert.True(TaskDialogButton.OK != missing);
        Assert.True(custom.Equals(custom));
#pragma warning disable CS1718 // Comparison made to same variable
        Assert.True(custom == custom);
#pragma warning restore CS1718
        Assert.True(missing == alsoMissing);
    }

    // Scenario: Clicking a button programmatically requires the button to be shown in a
    // task dialog.
    [Fact]
    public void TaskDialogButton_PerformClick_Unbound_ThrowsInvalidOperationException()
    {
        TaskDialogButton button = new("Custom");
        TaskDialogPage page = new();
        page.Buttons.Add(button);

        Assert.Throws<InvalidOperationException>(button.PerformClick);
        Assert.Throws<InvalidOperationException>(TaskDialogButton.OK.PerformClick);
    }

    // Scenario: A command link stores its main text, description and states; a new command
    // link has no text or description.
    [Fact]
    public void TaskDialogCommandLinkButton_Ctor_PropertiesReturnExpected()
    {
        TaskDialogCommandLinkButton empty = new();
        Assert.Null(empty.Text);
        Assert.Null(empty.DescriptionText);
        Assert.True(empty.Enabled);
        Assert.True(empty.AllowCloseDialog);

        TaskDialogCommandLinkButton link = new("Main", "Description", enabled: false, allowCloseDialog: false);
        Assert.Equal("Main", link.Text);
        Assert.Equal("Description", link.DescriptionText);
        Assert.False(link.Enabled);
        Assert.False(link.AllowCloseDialog);

        link.DescriptionText = "Changed";
        Assert.Equal("Changed", link.DescriptionText);
        link.DescriptionText = null;
        Assert.Null(link.DescriptionText);
    }

    // Scenario: Line breaks in button text are normalized so that only a command link
    // description appears on the separate note line.
    [Theory]
    [InlineData("Text", null, "Text")]
    [InlineData("Line1\r\nLine2\nLine3", null, "Line1\rLine2\rLine3")]
    [InlineData("Text", "Description", "Text\nDescription")]
    [InlineData("A\nB", "Description", "A\rB\nDescription")]
    [InlineData("Text", "", "Text\n")]
    [InlineData(null, "Description", null)]
    public void TaskDialogCommandLinkButton_GetResultingText_ReturnsExpected(string? text, string? description, string? expected)
    {
        TaskDialogCommandLinkButton link = new(text, description);

        Assert.Equal(expected, link.GetResultingText());
    }

    // Scenario: A plain custom button only normalizes line breaks in its text.
    [Theory]
    [InlineData("Text", "Text")]
    [InlineData("A\r\nB\nC\rD", "A\rB\rC\rD")]
    [InlineData(null, null)]
    public void TaskDialogButton_GetResultingText_ReturnsExpected(string? text, string? expected)
    {
        TaskDialogButton button = new(text);

        Assert.Equal(expected, button.GetResultingText());
    }

    // Scenario: The button collection rejects null and duplicate entries, including a
    // second instance of the same standard button.
    [Fact]
    public void TaskDialogButtonCollection_Add_NullOrDuplicate_Throws()
    {
        TaskDialogButtonCollection collection = [];
        TaskDialogButton custom = new("Custom");
        collection.Add(custom);
        collection.Add(TaskDialogButton.OK);

        Assert.Throws<ArgumentNullException>("item", () => collection.Add((TaskDialogButton)null!));
        Assert.Throws<ArgumentException>(() => collection.Add(custom));
        Assert.Throws<ArgumentException>(() => collection.Add(TaskDialogButton.OK));
        Assert.Throws<ArgumentException>(() => collection.Insert(0, custom));
        Assert.Equal(new[] { custom, TaskDialogButton.OK }, collection);
    }

    // Scenario: The text overload creates and appends a custom button with the requested
    // states.
    [Fact]
    public void TaskDialogButtonCollection_AddString_CreatesCustomButton()
    {
        TaskDialogButtonCollection collection = [];

        TaskDialogButton button = collection.Add("Custom", enabled: false, allowCloseDialog: false);

        Assert.Same(button, Assert.Single(collection));
        Assert.Equal("Custom", button.Text);
        Assert.False(button.Enabled);
        Assert.False(button.AllowCloseDialog);
        Assert.NotEqual(TaskDialogButton.OK, button);
    }

    // Scenario: A button can belong to only one collection; removing, clearing or replacing
    // it releases ownership so it can be added elsewhere.
    [Fact]
    public void TaskDialogButtonCollection_OwnershipReleasedByRemoveClearAndReplace()
    {
        TaskDialogButtonCollection first = [];
        TaskDialogButtonCollection second = [];
        TaskDialogButton removed = new("Removed");
        TaskDialogButton cleared = new("Cleared");
        TaskDialogButton replaced = new("Replaced");
        TaskDialogButton replacement = new("Replacement");

        first.Add(removed);
        Assert.Throws<InvalidOperationException>(() => second.Add(removed));
        Assert.Empty(second);
        first.Remove(removed);
        second.Add(removed);

        first.Add(cleared);
        Assert.Throws<InvalidOperationException>(() => second.Insert(0, cleared));
        first.Clear();
        second.Add(cleared);

        first.Add(replaced);
        first[0] = replacement;
        Assert.Same(replacement, Assert.Single(first));
        second.Add(replaced);
        Assert.Throws<InvalidOperationException>(() => second.Add(replacement));

        Assert.Equal(new[] { removed, cleared, replaced }, second);
    }

    // Scenario: Replacing an item validates the new button like adding does: null, an item
    // owned by another collection or an existing entry are rejected and leave the collection
    // unchanged.
    [Fact]
    public void TaskDialogButtonCollection_SetItem_Invalid_Throws()
    {
        TaskDialogButtonCollection collection = [];
        TaskDialogButtonCollection other = [];
        TaskDialogButton first = new("First");
        TaskDialogButton second = new("Second");
        TaskDialogButton foreign = new("Foreign");
        collection.Add(first);
        collection.Add(second);
        other.Add(foreign);

        Assert.Throws<ArgumentNullException>("item", () => collection[0] = null!);
        Assert.Throws<InvalidOperationException>(() => collection[0] = foreign);
        Assert.Throws<ArgumentException>(() => collection[0] = second);

        collection[0] = first;
        Assert.Equal(new[] { first, second }, collection);
        Assert.Throws<InvalidOperationException>(() => other.Add(first));
    }

    // Scenario: A page always has a button collection; assigning null is rejected.
    [Fact]
    public void TaskDialogPage_Buttons_SetNull_ThrowsArgumentNullException()
    {
        TaskDialogPage page = new();
        TaskDialogButtonCollection buttons = [];
        page.Buttons = buttons;

        Assert.Throws<ArgumentNullException>("value", () => page.Buttons = null!);
        Assert.Same(buttons, page.Buttons);
    }

    // Scenario: Showing a page fails before any window is created when custom buttons and
    // command links are mixed, a visible custom button has no text, or the default button is
    // not part of the page.
    [WinFormsFact]
    public void TaskDialog_ShowDialog_InvalidButtons_ThrowsInvalidOperationException()
    {
        TaskDialogPage mixed = new();
        mixed.Buttons.Add(new TaskDialogButton("Custom"));
        mixed.Buttons.Add(new TaskDialogCommandLinkButton("Link"));
        AssertShowDialogThrows(mixed);

        TaskDialogPage nullText = new();
        nullText.Buttons.Add(new TaskDialogButton());
        AssertShowDialogThrows(nullText);

        TaskDialogPage emptyLink = new();
        emptyLink.Buttons.Add(new TaskDialogCommandLinkButton(string.Empty, "Description"));
        AssertShowDialogThrows(emptyLink);

        TaskDialogPage missingDefault = new() { DefaultButton = new TaskDialogButton("Missing") };
        missingDefault.Buttons.Add(TaskDialogButton.OK);
        AssertShowDialogThrows(missingDefault);

        TaskDialogPage missingStandardDefault = new() { DefaultButton = TaskDialogButton.Cancel };
        missingStandardDefault.Buttons.Add(TaskDialogButton.OK);
        AssertShowDialogThrows(missingStandardDefault);

        static void AssertShowDialogThrows(TaskDialogPage page)
        {
            bool created = false;
            page.Created += (_, _) =>
            {
                // Close an unexpectedly shown dialog so a regression fails instead of hanging.
                created = true;
                CloseUnexpectedDialog(page);
            };

            Assert.Throws<InvalidOperationException>(() => TaskDialog.ShowDialog(page));
            Assert.False(created);
            Assert.Null(page.BoundDialog);
            Assert.All(page.Buttons, button => Assert.Null(button.BoundPage));
        }
    }

    // Scenario: Clicking a standard, custom or command link button raises Click exactly once
    // and returns that same button instance as the dialog result.
    [WinFormsTheory]
    [InlineData(ButtonKind.Standard)]
    [InlineData(ButtonKind.Custom)]
    [InlineData(ButtonKind.CommandLink)]
    public void TaskDialog_ShowDialog_PerformClick_ReturnsClickedButton(ButtonKind kind)
    {
        TaskDialogButton button = CreateButton(kind, "Target");
        TaskDialogButton other = CreateButton(kind == ButtonKind.Standard ? ButtonKind.Custom : kind, "Other");
        TaskDialogPage page = new();
        page.Buttons.Add(other);
        page.Buttons.Add(button);
        int clickCount = 0;
        int otherClickCount = 0;
        object? clickSender = null;
        EventArgs? clickArgs = null;

        // Record instead of asserting: Click is raised from a native callback.
        button.Click += (sender, e) =>
        {
            clickSender = sender;
            clickArgs = e;
            clickCount++;
        };
        other.Click += (_, _) => otherClickCount++;

        TaskDialogButton result = ShowDialog(page, _ => button.PerformClick());

        Assert.Same(button, result);
        Assert.Same(button, clickSender);
        Assert.Same(EventArgs.Empty, clickArgs);
        Assert.Equal(1, clickCount);
        Assert.Equal(0, otherClickCount);
        Assert.Null(button.BoundPage);
    }

    // Scenario: A button that does not allow closing raises Click but leaves the dialog open,
    // so the dialog is later closed with the Cancel result instead.
    [WinFormsTheory]
    [InlineData(ButtonKind.Standard)]
    [InlineData(ButtonKind.Custom)]
    [InlineData(ButtonKind.CommandLink)]
    public void TaskDialog_ShowDialog_AllowCloseDialogFalse_KeepsDialogOpen(ButtonKind kind)
    {
        TaskDialogButton button = CreateButton(kind, "Stay");
        button.AllowCloseDialog = false;
        TaskDialogPage page = new();
        page.Buttons.Add(button);
        int clickCount = 0;
        int destroyedCount = 0;
        button.Click += (_, _) => clickCount++;
        page.Destroyed += (_, _) => destroyedCount++;

        TaskDialogButton result = ShowDialog(page, dialog =>
        {
            button.PerformClick();
            button.PerformClick();

            Assert.Equal(2, clickCount);
            Assert.Equal(0, destroyedCount);
            Assert.Same(dialog, page.BoundDialog);
            Assert.Same(page, button.BoundPage);
        });

        Assert.Equal(TaskDialogButton.Cancel, result);
        Assert.NotSame(button, result);
        Assert.Equal(2, clickCount);
        Assert.Equal(1, destroyedCount);
    }

    // Scenario: A Click handler can cancel closing by clearing AllowCloseDialog; a later
    // click after re-allowing closing returns the button.
    [WinFormsFact]
    public void TaskDialog_ShowDialog_ClickHandlerCancelsClose()
    {
        TaskDialogButton button = new("Retry later");
        TaskDialogPage page = new();
        page.Buttons.Add(button);
        int clickCount = 0;
        bool cancel = true;
        button.Click += (_, _) =>
        {
            clickCount++;
            button.AllowCloseDialog = !cancel;
        };

        TaskDialogButton result = ShowDialog(page, dialog =>
        {
            button.PerformClick();
            Assert.Equal(1, clickCount);
            Assert.False(button.AllowCloseDialog);
            Assert.NotNull(page.BoundDialog);
            Assert.False(HasPendingResult(dialog));

            cancel = false;
            button.PerformClick();
            Assert.True(HasPendingResult(dialog));
        });

        Assert.Same(button, result);
        Assert.Equal(2, clickCount);
        Assert.True(button.AllowCloseDialog);
    }

    // Scenario: A shown Help button never closes the dialog; it raises HelpRequest only when
    // its Click is allowed to proceed.
    [WinFormsFact]
    public void TaskDialog_ShowDialog_HelpButton_RaisesHelpRequestOnlyWhenAllowed()
    {
        TaskDialogButton help = TaskDialogButton.Help;
        help.AllowCloseDialog = false;
        TaskDialogPage page = new();
        page.Buttons.Add(TaskDialogButton.OK);
        page.Buttons.Add(help);
        int clickCount = 0;
        int helpCount = 0;
        help.Click += (_, _) => clickCount++;
        page.HelpRequest += (_, _) => helpCount++;

        TaskDialogButton result = ShowDialog(page, _ =>
        {
            help.PerformClick();
            Assert.Equal(1, clickCount);
            Assert.Equal(0, helpCount);

            help.AllowCloseDialog = true;
            help.PerformClick();
            Assert.Equal(2, clickCount);
            Assert.Equal(1, helpCount);
            Assert.NotNull(page.BoundDialog);
        });

        Assert.Equal(TaskDialogButton.Cancel, result);
        Assert.NotSame(help, result);
        Assert.Equal(1, helpCount);
    }

    // Scenario: A hidden Help button is not created natively, so clicking it closes the
    // dialog with that Help instance as the result and no help request.
    [WinFormsFact]
    public void TaskDialog_ShowDialog_HiddenHelpButton_ClosesDialog()
    {
        TaskDialogButton help = TaskDialogButton.Help;
        help.Visible = false;
        TaskDialogPage page = new();
        page.Buttons.Add(TaskDialogButton.OK);
        page.Buttons.Add(help);
        int helpCount = 0;
        page.HelpRequest += (_, _) => helpCount++;

        TaskDialogButton result = ShowDialog(page, _ => help.PerformClick());

        Assert.Same(help, result);
        Assert.Equal(0, helpCount);
    }

    // Scenario: Enabled states set before showing and changed while the dialog is shown are
    // applied to the native custom and command link buttons.
    [WinFormsTheory]
    [InlineData(ButtonKind.Custom)]
    [InlineData(ButtonKind.CommandLink)]
    public void TaskDialog_ShowDialog_Enabled_AppliedToNativeButton(ButtonKind kind)
    {
        TaskDialogButton enabled = CreateButton(kind, "Enabled");
        TaskDialogButton disabled = CreateButton(kind, "Disabled");
        disabled.Enabled = false;
        TaskDialogPage page = new();
        page.Buttons.Add(enabled);
        page.Buttons.Add(disabled);

        ShowDialog(page, dialog =>
        {
            HWND enabledHwnd = FindNativeButton(dialog, "Enabled");
            HWND disabledHwnd = FindNativeButton(dialog, "Disabled");
            Assert.True(PInvoke.IsWindowEnabled(enabledHwnd));
            Assert.False(PInvoke.IsWindowEnabled(disabledHwnd));

            enabled.Enabled = false;
            disabled.Enabled = true;

            Assert.False(enabled.Enabled);
            Assert.True(disabled.Enabled);
            Assert.False(PInvoke.IsWindowEnabled(enabledHwnd));
            Assert.True(PInvoke.IsWindowEnabled(disabledHwnd));
        });

        Assert.False(enabled.Enabled);
        Assert.True(disabled.Enabled);
    }

    // Scenario: A standard button disabled before showing is created disabled natively and can
    // be enabled and disabled again while the dialog is shown.
    [WinFormsFact]
    public void TaskDialog_ShowDialog_StandardButtonEnabled_AppliedToNativeButton()
    {
        TaskDialogButton yes = TaskDialogButton.Yes;
        yes.Enabled = false;
        TaskDialogPage page = new();
        page.Buttons.Add(new TaskDialogButton("Anchor"));
        page.Buttons.Add(yes);

        ShowDialog(page, dialog =>
        {
            HWND yesHwnd = FindOtherNativeButton(dialog, "Anchor");
            Assert.False(PInvoke.IsWindowEnabled(yesHwnd));
            Assert.True(PInvoke.IsWindowEnabled(FindNativeButton(dialog, "Anchor")));

            yes.Enabled = true;
            Assert.True(PInvoke.IsWindowEnabled(yesHwnd));

            yes.Enabled = false;
            Assert.False(PInvoke.IsWindowEnabled(yesHwnd));
        });

        Assert.False(yes.Enabled);
    }

    // Scenario: The default custom button or command link is created with the native default
    // style, while the other button of the same kind is not.
    [WinFormsTheory]
    [InlineData(ButtonKind.Custom, PInvoke.BS_PUSHBUTTON, PInvoke.BS_DEFPUSHBUTTON)]
    [InlineData(ButtonKind.CommandLink, PInvoke.BS_COMMANDLINK, PInvoke.BS_DEFCOMMANDLINK)]
    public void TaskDialog_ShowDialog_DefaultButton_HasNativeDefaultStyle(ButtonKind kind, int normalType, int defaultType)
    {
        TaskDialogButton first = CreateButton(kind, "First");
        TaskDialogButton second = CreateButton(kind, "Second");
        TaskDialogPage page = new() { DefaultButton = second };
        page.Buttons.Add(TaskDialogButton.OK);
        page.Buttons.Add(first);
        page.Buttons.Add(second);

        ShowDialog(page, dialog =>
        {
            Assert.Equal(normalType, GetButtonType(FindNativeButton(dialog, "First")));
            Assert.Equal(defaultType, GetButtonType(FindNativeButton(dialog, "Second")));
        });
    }

    // Scenario: A separate but equal standard button instance is accepted as the default
    // button, so the native standard button, not the custom button, gets the default style.
    [WinFormsFact]
    public void TaskDialog_ShowDialog_EqualStandardDefaultButton_Accepted()
    {
        TaskDialogButton custom = new("Custom");
        TaskDialogPage page = new() { DefaultButton = TaskDialogButton.Cancel };
        page.Buttons.Add(custom);
        page.Buttons.Add(TaskDialogButton.Cancel);

        TaskDialogButton result = ShowDialog(page, dialog =>
        {
            Assert.Equal(PInvoke.BS_PUSHBUTTON, GetButtonType(FindNativeButton(dialog, "Custom")));
            Assert.Equal(PInvoke.BS_DEFPUSHBUTTON, GetButtonType(FindOtherNativeButton(dialog, "Custom")));
        });

        Assert.Same(page.Buttons[1], result);
    }

    // Scenario: Custom button text is shown natively; a command link shows its main text with
    // the description as the separate note.
    [WinFormsFact]
    public void TaskDialog_ShowDialog_CommandLinkTextAndDescription_ShownNatively()
    {
        TaskDialogCommandLinkButton withDescription = new("Install", "Installs the update now.");
        TaskDialogCommandLinkButton withoutDescription = new("Skip");
        TaskDialogPage page = new();
        page.Buttons.Add(withDescription);
        page.Buttons.Add(withoutDescription);

        ShowDialog(page, dialog =>
        {
            Assert.Equal("Installs the update now.", GetNote(FindNativeButton(dialog, "Install")));
            Assert.Equal(string.Empty, GetNote(FindNativeButton(dialog, "Skip")));
        });
    }

    // Scenario: A shield icon requested before showing can be removed and restored while the
    // dialog is shown for standard, custom and command link buttons. The native button
    // receives each shield change, and for push buttons the documented ideal width shows the
    // shield was applied initially, removed and restored.
    [WinFormsTheory]
    [InlineData(ButtonKind.Standard)]
    [InlineData(ButtonKind.Custom)]
    [InlineData(ButtonKind.CommandLink)]
    public void TaskDialog_ShowDialog_ShowShieldIcon_CanChangeWhileShown(ButtonKind kind)
    {
        TaskDialogButton button = CreateButton(kind, "Elevate");
        button.ShowShieldIcon = true;
        TaskDialogPage page = new();
        page.Buttons.Add(button);
        bool isPushButton = kind != ButtonKind.CommandLink;

        ShowDialog(page, dialog =>
        {
            HWND hwnd = Assert.Single(GetNativeButtons(dialog));
            int shieldWidth = isPushButton ? GetIdealWidth(hwnd) : 0;
            ShieldMessageRecorder recorder = new();
            recorder.AssignHandle(hwnd);
            try
            {
                button.ShowShieldIcon = false;
                Assert.False(button.ShowShieldIcon);
                Assert.Equal(new[] { false }, recorder.ShieldStates);
                if (isPushButton)
                {
                    Assert.True(shieldWidth > GetIdealWidth(hwnd));
                }

                button.ShowShieldIcon = true;
                Assert.True(button.ShowShieldIcon);
                Assert.Equal(new[] { false, true }, recorder.ShieldStates);
                if (isPushButton)
                {
                    Assert.Equal(shieldWidth, GetIdealWidth(hwnd));
                }
            }
            finally
            {
                recorder.ReleaseHandle();
            }
        });

        Assert.True(button.ShowShieldIcon);
    }

    // Scenario: While shown, button text, visibility, description and the page button
    // collection cannot change, but Enabled, shield and AllowCloseDialog can; after closing
    // every restriction is released.
    [WinFormsFact]
    public void TaskDialog_ShowDialog_BoundButtonsAndCollection_DenyModification()
    {
        TaskDialogButton custom = new("Custom");
        TaskDialogCommandLinkButton link = new("Link", "Description");
        TaskDialogButton ok = TaskDialogButton.OK;
        TaskDialogPage page = new();
        page.Buttons.Add(ok);
        page.Buttons.Add(link);
        TaskDialogButtonCollection buttons = page.Buttons;

        ShowDialog(page, _ =>
        {
            Assert.Same(page, link.BoundPage);
            Assert.Same(page, ok.BoundPage);
            Assert.Throws<InvalidOperationException>(() => link.Text = "Changed");
            Assert.Throws<InvalidOperationException>(() => link.Visible = false);
            Assert.Throws<InvalidOperationException>(() => link.DescriptionText = "Changed");
            Assert.Throws<InvalidOperationException>(() => ok.Visible = false);
            Assert.Throws<InvalidOperationException>(() => buttons.Add(custom));
            Assert.Throws<InvalidOperationException>(() => buttons.Add("Added"));
            Assert.Throws<InvalidOperationException>(() => buttons.Insert(0, TaskDialogButton.Yes));
            Assert.Throws<InvalidOperationException>(() => buttons.Remove(ok));
            Assert.Throws<InvalidOperationException>(() => buttons.RemoveAt(0));
            Assert.Throws<InvalidOperationException>(() => buttons[0] = TaskDialogButton.No);
            Assert.Throws<InvalidOperationException>(buttons.Clear);
            Assert.Throws<InvalidOperationException>(() => page.Buttons = []);

            link.Enabled = false;
            link.ShowShieldIcon = true;
            link.AllowCloseDialog = false;
        });

        Assert.Equal("Link", link.Text);
        Assert.True(link.Visible);
        Assert.Equal("Description", link.DescriptionText);
        Assert.Same(buttons, page.Buttons);
        Assert.Equal(new[] { ok, link }, buttons);
        Assert.False(link.Enabled);
        Assert.True(link.ShowShieldIcon);
        Assert.False(link.AllowCloseDialog);
        Assert.Null(link.BoundPage);
        Assert.Null(ok.BoundPage);

        link.Text = "Changed";
        link.DescriptionText = "Changed description";
        link.Visible = false;
        buttons.Add(TaskDialogButton.Cancel);
        buttons.Remove(ok);
        page.Buttons = [];
        Assert.Equal("Changed", link.Text);
        Assert.Equal("Changed description", link.DescriptionText);
        Assert.False(link.Visible);
        Assert.Equal(2, buttons.Count);
    }

    // Scenario: A button collection shared with a shown page cannot be shown by another page,
    // and the shown dialog is unaffected by the rejected attempt.
    [WinFormsFact]
    public void TaskDialog_ShowDialog_SharedButtonCollection_ThrowsWhileBound()
    {
        TaskDialogButton button = new("Shared");
        TaskDialogButtonCollection shared = [button];
        TaskDialogPage page = new() { Buttons = shared };
        TaskDialogPage other = new() { Buttons = shared };
        bool otherCreated = false;
        EventHandler closeOther = (_, _) =>
        {
            otherCreated = true;
            CloseUnexpectedDialog(other);
        };
        other.Created += closeOther;

        TaskDialogButton result = ShowDialog(page, _ =>
        {
            Assert.Throws<InvalidOperationException>(() => TaskDialog.ShowDialog(other));
            Assert.Null(other.BoundDialog);
            Assert.Same(page, button.BoundPage);
            button.PerformClick();
        });

        Assert.Same(button, result);
        Assert.False(otherCreated);
        Assert.Null(button.BoundPage);

        other.Created -= closeOther;
        Assert.Same(button, ShowDialog(other, _ => button.PerformClick()));
    }

    // Scenario: An empty button collection shown by one page cannot be shown by another page
    // at the same time, even though no individual button is bound.
    [WinFormsFact]
    public void TaskDialog_ShowDialog_SharedEmptyButtonCollection_ThrowsWhileBound()
    {
        TaskDialogButtonCollection shared = [];
        TaskDialogPage page = new() { Buttons = shared };
        TaskDialogPage other = new() { Buttons = shared };
        bool otherCreated = false;
        EventHandler closeOther = (_, _) =>
        {
            otherCreated = true;
            CloseUnexpectedDialog(other);
        };
        other.Created += closeOther;

        ShowDialog(page, _ =>
        {
            Assert.Throws<InvalidOperationException>(() => TaskDialog.ShowDialog(other));
            Assert.Null(other.BoundDialog);
        });

        Assert.False(otherCreated);
        Assert.Empty(shared);

        other.Created -= closeOther;
        Assert.Equal(TaskDialogButton.Cancel, ShowDialog(other, _ => { }));
    }

    // Scenario: An invisible button may have no text, is not created natively, and can still
    // be clicked programmatically to close the dialog with that button.
    [WinFormsTheory]
    [InlineData(ButtonKind.Custom)]
    [InlineData(ButtonKind.CommandLink)]
    public void TaskDialog_ShowDialog_InvisibleButton_ClickableButNotCreated(ButtonKind kind)
    {
        TaskDialogButton visible = CreateButton(kind, "Visible");
        TaskDialogButton hidden = CreateButton(kind, null);
        hidden.Visible = false;
        TaskDialogPage page = new();
        page.Buttons.Add(visible);
        page.Buttons.Add(hidden);
        int clickCount = 0;
        hidden.Click += (_, _) => clickCount++;

        TaskDialogButton result = ShowDialog(page, dialog =>
        {
            FindNativeButton(dialog, "Visible");
            Assert.Equal(1, CountNativeButtons(dialog));
            hidden.PerformClick();
        });

        Assert.Same(hidden, result);
        Assert.Equal(1, clickCount);
    }

    // Scenario: Closing a dialog without a Cancel button returns a hidden placeholder Cancel
    // button that is not part of the page and raises no Click.
    [WinFormsFact]
    public void TaskDialog_Close_WithoutCancelButton_ReturnsPlaceholder()
    {
        TaskDialogButton ok = TaskDialogButton.OK;
        TaskDialogPage page = new();
        page.Buttons.Add(ok);
        int clickCount = 0;
        ok.Click += (_, _) => clickCount++;

        TaskDialogButton result = ShowDialog(page, dialog => dialog.Close(), closeDialog: false);

        Assert.Equal(TaskDialogButton.Cancel, result);
        Assert.DoesNotContain(result, page.Buttons);
        Assert.False(result.Visible);
        Assert.Null(result.BoundPage);
        Assert.Equal(0, clickCount);
    }

    // Scenario: Closing a dialog whose page has a hidden Cancel button returns that exact
    // instance without raising its Click event.
    [WinFormsFact]
    public void TaskDialog_Close_WithHiddenCancelButton_ReturnsPageInstance()
    {
        TaskDialogButton cancel = TaskDialogButton.Cancel;
        cancel.Visible = false;
        TaskDialogPage page = new();
        page.Buttons.Add(TaskDialogButton.OK);
        page.Buttons.Add(cancel);
        int clickCount = 0;
        cancel.Click += (_, _) => clickCount++;

        TaskDialogButton result = ShowDialog(page, dialog => dialog.Close(), closeDialog: false);

        Assert.Same(cancel, result);
        Assert.Equal(0, clickCount);
    }

    // Scenario: When the native dialog reports a click for a standard button ID that the page
    // does not contain, the dialog closes with a hidden placeholder for that result.
    [WinFormsFact]
    public void TaskDialog_ShowDialog_NativeClickOfUnknownStandardId_ReturnsPlaceholder()
    {
        TaskDialogButton ok = TaskDialogButton.OK;
        TaskDialogPage page = new();
        page.Buttons.Add(ok);
        int clickCount = 0;
        ok.Click += (_, _) => clickCount++;

        TaskDialogButton result = ShowDialog(page, dialog =>
        {
            Assert.True(dialog.IsHandleCreated);
            PInvokeCore.SendMessage((HWND)dialog.Handle, TDM_CLICK_BUTTON, (WPARAM)IDRETRY);
        });

        Assert.Equal(TaskDialogButton.Retry, result);
        Assert.DoesNotContain(result, page.Buttons);
        Assert.False(result.Visible);
        Assert.Equal(0, clickCount);
    }

    public enum ButtonKind
    {
        Standard,
        Custom,
        CommandLink
    }

    private static TaskDialogButton CreateButton(ButtonKind kind, string? text) => kind switch
    {
        ButtonKind.Standard => TaskDialogButton.Yes,
        ButtonKind.Custom => new TaskDialogButton(text),
        _ => new TaskDialogCommandLinkButton(text)
    };

    /// <summary>
    ///  Shows <paramref name="page"/>, runs <paramref name="onCreated"/> once the dialog is
    ///  created and then closes the dialog unless <paramref name="closeDialog"/> is
    ///  <see langword="false"/>. Exceptions from the callback are captured and rethrown after
    ///  the native dialog has returned.
    /// </summary>
    /// <remarks>
    ///  <para>
    ///   If the dialog has no pending result afterwards, it is ended with the native EndDialog,
    ///   which does not depend on the button click handling under test, and the test fails
    ///   instead of hanging.
    ///  </para>
    /// </remarks>
    private static TaskDialogButton ShowDialog(TaskDialogPage page, Action<TaskDialog> onCreated, bool closeDialog = true)
    {
        bool created = false;
        bool endedByFallback = false;
        ExceptionDispatchInfo? failure = null;

        void OnCreated(object? sender, EventArgs e)
        {
            created = true;
            TaskDialog? dialog = page.BoundDialog;
            HWND hwnd = dialog is not null && dialog.IsHandleCreated ? (HWND)dialog.Handle : HWND.Null;
            try
            {
                Assert.NotNull(dialog);
                Assert.False(hwnd.IsNull);
                onCreated(dialog);
            }
            catch (Exception ex)
            {
                failure = ExceptionDispatchInfo.Capture(ex);
            }
            finally
            {
                try
                {
                    if (closeDialog)
                    {
                        dialog?.Close();
                    }
                }
                catch (Exception ex)
                {
                    failure ??= ExceptionDispatchInfo.Capture(ex);
                }
                finally
                {
                    // Independently of button click handling, end a dialog that has no pending
                    // result so a regression fails instead of hanging.
                    if (dialog is not null && !hwnd.IsNull)
                    {
                        bool hasResult = true;
                        try
                        {
                            hasResult = HasPendingResult(dialog);
                        }
                        catch (Exception ex)
                        {
                            failure ??= ExceptionDispatchInfo.Capture(ex);
                            hasResult = false;
                        }

                        if (!hasResult)
                        {
                            endedByFallback = true;
                            PInvoke.EndDialog(hwnd, IDCLOSE);
                        }
                    }
                }
            }
        }

        page.Created += OnCreated;
        TaskDialogButton result;
        try
        {
            result = TaskDialog.ShowDialog(page);
        }
        finally
        {
            page.Created -= OnCreated;
        }

        failure?.Throw();
        Assert.True(created);
        Assert.False(endedByFallback, "The dialog was not closed by the test and was ended by the cleanup fallback.");
        Assert.Null(page.BoundDialog);
        return result;
    }

    /// <summary>
    ///  Returns whether the dialog has committed a result button that it will return once the
    ///  native dialog closes.
    /// </summary>
    private static bool HasPendingResult(TaskDialog dialog) => dialog.TestAccessor.Dynamic._resultButton is not null;

    /// <summary>
    ///  Ends a dialog that a test expected not to be shown, without depending on the button
    ///  click handling under test.
    /// </summary>
    private static void CloseUnexpectedDialog(TaskDialogPage page)
    {
        if (page.BoundDialog is { IsHandleCreated: true } dialog)
        {
            PInvoke.EndDialog((HWND)dialog.Handle, IDCLOSE);
        }
    }

    /// <summary>
    ///  Records the shield states sent to a native button. Messages are only recorded here
    ///  because this runs inside native message dispatch.
    /// </summary>
    private sealed class ShieldMessageRecorder : NativeWindow
    {
        public List<bool> ShieldStates { get; } = [];

        protected override void WndProc(ref Message m)
        {
            if ((uint)m.Msg == BCM_SETSHIELD)
            {
                ShieldStates.Add(m.LParam != 0);
            }

            base.WndProc(ref m);
        }
    }

    private static HWND FindNativeButton(TaskDialog dialog, string text) =>
        Assert.Single(GetNativeButtons(dialog), button => PInvokeCore.GetWindowText(button) == text);

    /// <summary>
    ///  Finds the only native button whose text is not <paramref name="excludedText"/>. Standard
    ///  button text is localized, so standard buttons are located by elimination.
    /// </summary>
    private static HWND FindOtherNativeButton(TaskDialog dialog, string excludedText) =>
        Assert.Single(GetNativeButtons(dialog), button => PInvokeCore.GetWindowText(button) != excludedText);

    private static int CountNativeButtons(TaskDialog dialog) => GetNativeButtons(dialog).Count;

    private static unsafe List<HWND> GetNativeButtons(TaskDialog dialog)
    {
        Assert.True(dialog.IsHandleCreated);
        List<HWND> buttons = [];

        // Only collect inside the native callback; assertions are made by the callers.
        PInvokeCore.EnumChildWindows((HWND)dialog.Handle, child =>
        {
            char* className = stackalloc char[16];
            int length = PInvoke.GetClassName(child, className, 16);
            if (new ReadOnlySpan<char>(className, length).SequenceEqual("Button"))
            {
                buttons.Add(child);
            }

            return true;
        });

        return buttons;
    }

    private static unsafe int GetIdealWidth(HWND pushButton)
    {
        global::Windows.Win32.Foundation.SIZE size = default;
        Assert.NotEqual(0, (int)PInvokeCore.SendMessage(pushButton, BCM_GETIDEALSIZE, 0, (LPARAM)(&size)));
        return size.cx;
    }

    private static int GetButtonType(HWND button) =>
        (int)PInvokeCore.GetWindowLong(button, WINDOW_LONG_PTR_INDEX.GWL_STYLE) & ButtonTypeMask;

    private static unsafe string GetNote(HWND button)
    {
        int length = (int)PInvokeCore.SendMessage(button, BCM_GETNOTELENGTH);
        char[] buffer = new char[length + 1];
        uint size = (uint)buffer.Length;
        fixed (char* b = buffer)
        {
            Assert.NotEqual(0, (int)PInvokeCore.SendMessage(button, BCM_GETNOTE, (WPARAM)(nuint)(&size), (LPARAM)b));
        }

        return new string(buffer, 0, length);
    }
}
