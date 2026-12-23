// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Reflection;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests how <see cref="TextBox"/> constrains text entry through character casing, read-only mode,
///  password masking and autocomplete configuration on the native edit control.
/// </summary>
public class TextBoxTextEntryConstraintTests
{
    // Setting each casing mode before the handle exists must be stored without creating the handle
    // and must translate into the matching native edit style.
    [WinFormsTheory]
    [EnumData<CharacterCasing>]
    public void TextBox_CharacterCasing_Set_GetReturnsExpectedAndUpdatesCreateParams(CharacterCasing value)
    {
        using CreateParamsTextBox control = new();

        control.CharacterCasing = value;

        control.CharacterCasing.Should().Be(value);
        int style = control.CreateParams.Style;
        ((style & PInvoke.ES_UPPERCASE) != 0).Should().Be(value == CharacterCasing.Upper);
        ((style & PInvoke.ES_LOWERCASE) != 0).Should().Be(value == CharacterCasing.Lower);
        control.IsHandleCreated.Should().BeFalse();
    }

    // Values outside the CharacterCasing enumeration are rejected and the current value is kept.
    [WinFormsTheory]
    [InvalidEnumData<CharacterCasing>]
    public void TextBox_CharacterCasing_SetInvalidValue_ThrowsInvalidEnumArgumentException(CharacterCasing value)
    {
        using TextBox control = new();

        Action act = () => control.CharacterCasing = value;

        act.Should().Throw<InvalidEnumArgumentException>().And.ParamName.Should().Be("value");
        control.CharacterCasing.Should().Be(CharacterCasing.Normal);
    }

    // Changing the casing on a live control recreates the native window once so the new edit style
    // takes effect; setting the same value again does not recreate it.
    [WinFormsTheory]
    [EnumData<CharacterCasing>]
    public void TextBox_CharacterCasing_SetWithHandle_RecreatesHandleWithNativeStyle(CharacterCasing value)
    {
        using TextBox control = new();
        control.Handle.Should().NotBe(IntPtr.Zero);
        int createdCallCount = 0;
        control.HandleCreated += (sender, e) => createdCallCount++;
        int expectedCreatedCallCount = value == CharacterCasing.Normal ? 0 : 1;

        control.CharacterCasing = value;

        control.CharacterCasing.Should().Be(value);
        createdCallCount.Should().Be(expectedCreatedCallCount);
        int style = GetNativeStyle(control);
        ((style & PInvoke.ES_UPPERCASE) != 0).Should().Be(value == CharacterCasing.Upper);
        ((style & PInvoke.ES_LOWERCASE) != 0).Should().Be(value == CharacterCasing.Lower);

        // Set same.
        control.CharacterCasing = value;

        createdCallCount.Should().Be(expectedCreatedCallCount);
    }

    // Characters typed into the native edit control are converted to the configured case.
    [WinFormsTheory]
    [InlineData(CharacterCasing.Normal, "aB1z", "aB1z")]
    [InlineData(CharacterCasing.Upper, "aB1z", "AB1Z")]
    [InlineData(CharacterCasing.Lower, "aB1z", "ab1z")]
    public void TextBox_CharacterCasing_TypedCharacters_AreConvertedByNativeControl(
        CharacterCasing characterCasing,
        string typed,
        string expected)
    {
        using TextBox control = new() { CharacterCasing = characterCasing };
        control.Handle.Should().NotBe(IntPtr.Zero);

        TypeCharacters(control, typed);

        control.Text.Should().Be(expected);
    }

    // A read-only text box rejects typed characters but still accepts text assigned by code;
    // clearing read-only mode allows typing again.
    [WinFormsFact]
    public void TextBox_ReadOnly_TypedCharacters_AreRejectedButProgrammaticTextIsAccepted()
    {
        using TextBox control = new() { ReadOnly = true };
        control.Handle.Should().NotBe(IntPtr.Zero);

        TypeCharacters(control, "x");
        control.Text.Should().BeEmpty();

        control.Text = "abc";
        control.Text.Should().Be("abc");

        control.ReadOnly = false;
        control.Text = string.Empty;
        TypeCharacters(control, "x");

        control.Text.Should().Be("x");
    }

    // Setting a custom password character on a live control updates the native mask in place,
    // without recreating the handle or altering the stored text; clearing it removes the password style.
    [WinFormsTheory]
    [InlineData('*')]
    [InlineData('#')]
    [InlineData('\u25CF')]
    public void TextBox_PasswordChar_SetWithHandle_UpdatesNativePasswordCharWithoutRecreatingHandle(char value)
    {
        using TextBox control = new() { Text = "secret" };
        control.Handle.Should().NotBe(IntPtr.Zero);
        int createdCallCount = 0;
        control.HandleCreated += (sender, e) => createdCallCount++;
        int invalidatedCallCount = 0;
        control.Invalidated += (sender, e) => invalidatedCallCount++;

        control.PasswordChar = value;

        control.PasswordChar.Should().Be(value);
        control.Text.Should().Be("secret");
        createdCallCount.Should().Be(0);
        invalidatedCallCount.Should().Be(1);

        // Set same.
        control.PasswordChar = value;

        control.PasswordChar.Should().Be(value);
        invalidatedCallCount.Should().Be(1);

        // Clear the password character.
        control.PasswordChar = '\0';

        control.PasswordChar.Should().Be('\0');
        (GetNativeStyle(control) & PInvoke.ES_PASSWORD).Should().Be(0);
        control.Text.Should().Be("secret");
        createdCallCount.Should().Be(0);
        invalidatedCallCount.Should().Be(2);
    }

    // The system password mode is stored without creating the handle and controls the native
    // password style requested at creation time.
    [WinFormsTheory]
    [BoolData]
    public void TextBox_UseSystemPasswordChar_Set_UpdatesCreateParams(bool value)
    {
        using CreateParamsTextBox control = new();

        control.UseSystemPasswordChar = value;

        control.UseSystemPasswordChar.Should().Be(value);
        ((control.CreateParams.Style & PInvoke.ES_PASSWORD) != 0).Should().Be(value);
        control.IsHandleCreated.Should().BeFalse();
    }

    // The system password character takes precedence over a custom one: enabling it recreates the
    // native window with the system mask, custom characters set meanwhile are deferred, and disabling
    // it restores the most recent custom character. The text itself is preserved throughout.
    [WinFormsFact]
    public void TextBox_UseSystemPasswordChar_SetWithHandle_OverridesCustomPasswordChar()
    {
        using TextBox control = new() { PasswordChar = '#', Text = "secret" };
        control.Handle.Should().NotBe(IntPtr.Zero);
        control.PasswordChar.Should().Be('#');
        int createdCallCount = 0;
        control.HandleCreated += (sender, e) => createdCallCount++;

        control.UseSystemPasswordChar = true;

        control.UseSystemPasswordChar.Should().BeTrue();
        createdCallCount.Should().Be(1);
        (GetNativeStyle(control) & PInvoke.ES_PASSWORD).Should().NotBe(0);
        char systemPasswordChar = control.PasswordChar;
        systemPasswordChar.Should().NotBe('\0');
        systemPasswordChar.Should().NotBe('#');
        control.Text.Should().Be("secret");

        // A custom character set while the system character is in use does not change the native mask.
        char deferredPasswordChar = systemPasswordChar == '*' ? '+' : '*';
        control.PasswordChar = deferredPasswordChar;

        control.PasswordChar.Should().Be(systemPasswordChar);
        createdCallCount.Should().Be(1);

        control.UseSystemPasswordChar = false;

        control.UseSystemPasswordChar.Should().BeFalse();
        createdCallCount.Should().Be(2);
        control.PasswordChar.Should().Be(deferredPasswordChar);
        control.Text.Should().Be("secret");
    }

    // ListItems is only meaningful for list controls, so a text box rejects it and keeps its source.
    [WinFormsFact]
    public void TextBox_AutoCompleteSource_SetListItems_ThrowsNotSupportedException()
    {
        using TextBox control = new() { AutoCompleteSource = AutoCompleteSource.FileSystem };

        Action act = () => control.AutoCompleteSource = AutoCompleteSource.ListItems;

        act.Should().Throw<NotSupportedException>();
        control.AutoCompleteSource.Should().Be(AutoCompleteSource.FileSystem);
        control.IsHandleCreated.Should().BeFalse();
    }

    // A custom autocomplete source is bound to the native control only for a single-line text box
    // that does not mask its input; multiline and password text boxes never offer suggestions.
    [WinFormsTheory]
    [InlineData(false, '\0', false, true)]
    [InlineData(true, '\0', false, false)]
    [InlineData(false, '*', false, false)]
    [InlineData(false, '\0', true, false)]
    public void TextBox_AutoComplete_CustomSource_BindsOnlyForSingleLineUnmaskedTextBox(
        bool multiline,
        char passwordChar,
        bool useSystemPasswordChar,
        bool expectedBound)
    {
        using TextBox control = new()
        {
            AutoCompleteCustomSource = ["alpha", "beta"],
            AutoCompleteSource = AutoCompleteSource.CustomSource,
            AutoCompleteMode = AutoCompleteMode.SuggestAppend,
            Multiline = multiline,
            PasswordChar = passwordChar,
            UseSystemPasswordChar = useSystemPasswordChar
        };

        control.CreateControl();

        control.IsHandleCreated.Should().BeTrue();
        (GetStringSource(control) is not null).Should().Be(expectedBound);
        control.AutoCompleteMode.Should().Be(AutoCompleteMode.SuggestAppend);
        control.AutoCompleteSource.Should().Be(AutoCompleteSource.CustomSource);
    }

    // Switching a live autocompleting text box to the system password mode releases its custom
    // suggestion source so masked input is never offered as a suggestion.
    [WinFormsFact]
    public void TextBox_AutoComplete_EnablingUseSystemPasswordChar_ReleasesCustomSource()
    {
        using TextBox control = new()
        {
            AutoCompleteCustomSource = ["alpha", "beta"],
            AutoCompleteSource = AutoCompleteSource.CustomSource,
            AutoCompleteMode = AutoCompleteMode.Suggest
        };
        control.CreateControl();
        object? boundStringSource = GetStringSource(control);
        boundStringSource.Should().NotBeNull();
        HasShellAutoComplete(boundStringSource!).Should().BeTrue();

        control.UseSystemPasswordChar = true;

        GetStringSource(control).Should().BeNull();
        HasShellAutoComplete(boundStringSource!).Should().BeFalse();
        control.AutoCompleteMode.Should().Be(AutoCompleteMode.Suggest);
        control.AutoCompleteSource.Should().Be(AutoCompleteSource.CustomSource);
    }

    // An empty custom collection binds nothing; adding entries binds the suggestions on the live
    // control. Replacing the collection detaches the old one so its later changes are ignored while
    // changes to the replacement rebind, and assigning null yields a fresh empty collection.
    [WinFormsFact]
    public void TextBox_AutoComplete_CustomSourceChanges_RebindLiveTextBox()
    {
        using TextBox control = new();
        control.Handle.Should().NotBe(IntPtr.Zero);
        int createdCallCount = 0;
        control.HandleCreated += (sender, e) => createdCallCount++;

        control.AutoCompleteSource = AutoCompleteSource.CustomSource;
        control.AutoCompleteMode = AutoCompleteMode.Suggest;

        createdCallCount.Should().Be(1);
        GetStringSource(control).Should().BeNull();

        AutoCompleteStringCollection original = control.AutoCompleteCustomSource;
        original.Add("alpha");

        createdCallCount.Should().Be(2);
        GetStringSource(control).Should().NotBeNull();

        // Replace with a distinct, non-empty collection.
        AutoCompleteStringCollection replacement = ["beta"];
        control.AutoCompleteCustomSource = replacement;

        control.AutoCompleteCustomSource.Should().BeSameAs(replacement);
        createdCallCount.Should().Be(3);
        GetStringSource(control).Should().NotBeNull();

        original.Add("gamma");

        createdCallCount.Should().Be(3);

        replacement.Add("delta");

        createdCallCount.Should().Be(4);
        GetStringSource(control).Should().NotBeNull();

        // Assigning null detaches the replacement and falls back to a new empty collection.
        control.AutoCompleteCustomSource = null;

        AutoCompleteStringCollection current = control.AutoCompleteCustomSource;
        current.Should().NotBeSameAs(replacement);
        current.Count.Should().Be(0);
        createdCallCount.Should().Be(5);
        GetStringSource(control).Should().BeNull();

        replacement.Add("epsilon");

        createdCallCount.Should().Be(5);
        GetStringSource(control).Should().BeNull();
    }

    // Turning a shell-provided source on for a live control recreates the native window exactly once,
    // keeps the configuration and text, and does not create a custom suggestion list; turning the mode
    // off again does not recreate the window. The shell's own suggestion behavior is not observable here.
    [WinFormsTheory]
    [InlineData(AutoCompleteSource.AllSystemSources)]
    [InlineData(AutoCompleteSource.AllUrl)]
    [InlineData(AutoCompleteSource.FileSystem)]
    [InlineData(AutoCompleteSource.FileSystemDirectories)]
    [InlineData(AutoCompleteSource.HistoryList)]
    [InlineData(AutoCompleteSource.RecentlyUsedList)]
    public void TextBox_AutoComplete_ShellSource_SetModeWithHandle_RecreatesHandleOnce(AutoCompleteSource source)
    {
        using TextBox control = new() { Text = "text" };
        control.Handle.Should().NotBe(IntPtr.Zero);
        int createdCallCount = 0;
        control.HandleCreated += (sender, e) => createdCallCount++;

        control.AutoCompleteSource = source;

        createdCallCount.Should().Be(0);

        control.AutoCompleteMode = AutoCompleteMode.SuggestAppend;

        createdCallCount.Should().Be(1);
        control.AutoCompleteSource.Should().Be(source);
        control.AutoCompleteMode.Should().Be(AutoCompleteMode.SuggestAppend);
        control.Text.Should().Be("text");
        GetStringSource(control).Should().BeNull();

        control.AutoCompleteMode = AutoCompleteMode.None;

        createdCallCount.Should().Be(1);
        control.AutoCompleteMode.Should().Be(AutoCompleteMode.None);
    }

    private static int GetNativeStyle(TextBox control)
        => (int)PInvokeCore.GetWindowLong(control, WINDOW_LONG_PTR_INDEX.GWL_STYLE);

    private static object? GetStringSource(TextBox control)
        => control.TestAccessor.Dynamic._stringSource;

    private static unsafe bool HasShellAutoComplete(object stringSource)
    {
        object autoComplete = stringSource.TestAccessor.Dynamic._autoComplete2;

        return Pointer.Unbox(autoComplete) != null;
    }

    private static void TypeCharacters(TextBox control, string text)
    {
        foreach (char c in text)
        {
            PInvokeCore.SendMessage(control, PInvokeCore.WM_CHAR, (WPARAM)c);
        }
    }

    /// <summary>
    ///  Exposes the protected <see cref="TextBox.CreateParams"/> for verifying requested native styles.
    /// </summary>
    private sealed class CreateParamsTextBox : TextBox
    {
        public new CreateParams CreateParams => base.CreateParams;
    }
}
