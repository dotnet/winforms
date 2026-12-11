// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;
using System.Globalization;
using Moq;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Exercises MaskedTextBox design-time editing on a real design surface.
/// </summary>
public sealed class MaskedTextBoxHostedDesignerTests
{
    private const string OriginalMask = "00-00";
    private const string DateMask = "00/00/0000";

    [WinFormsFact]
    public void InitializeNewComponent_LeavesDefaultMaskEmpty()
    {
        // Adding a named component must not use the site name as its initial mask or text.
        using DesignSurface surface = new(typeof(RootComponent));
        var (control, designer) = CreateMaskedTextBox(surface);

        Assert.Equal("maskedInput", control.Site!.Name);
        Assert.Equal(nameof(MaskedTextBox.Mask), TypeDescriptor.GetDefaultProperty(control)!.Name);

        designer.InitializeNewComponent(defaultValues: null);

        Assert.Empty(control.Mask);
        Assert.Empty(control.Text);
    }

    [WinFormsFact]
    public void TextDescriptor_HandlesPartialInputWithoutChangingMaskSettings()
    {
        // The property grid omits literals from its value and can write back partial masked input.
        using DesignSurface surface = new(typeof(RootComponent));
        var (control, _) = CreateMaskedTextBox(surface);
        control.Mask = OriginalMask;
        control.TextMaskFormat = MaskFormat.IncludePromptAndLiterals;
        control.Text = "1234";
        control.ResetOnPrompt = false;
        control.ResetOnSpace = false;
        control.SkipLiterals = false;

        PropertyDescriptor text = TypeDescriptor.GetProperties(control)[nameof(MaskedTextBox.Text)]!;
        Assert.Equal("1234", text.GetValue(control));
        Assert.Equal("12-34", control.Text);

        text.SetValue(control, "1_-34");

        Assert.Equal("1_-34", control.Text);
        Assert.Equal("1 34", text.GetValue(control));
        Assert.Equal(OriginalMask, control.Mask);
        Assert.False(control.ResetOnPrompt);
        Assert.False(control.ResetOnSpace);
        Assert.False(control.SkipLiterals);
    }

    [WinFormsFact]
    public void PasswordCharDescriptor_PreservesExplicitValueWhileSystemPasswordIsEnabled()
    {
        // The designer must expose the configured password character for serialization, not the system glyph.
        using DesignSurface surface = new(typeof(RootComponent));
        var (control, _) = CreateMaskedTextBox(surface);
        control.PasswordChar = '#';
        control.UseSystemPasswordChar = true;

        PropertyDescriptor password = TypeDescriptor.GetProperties(control)[nameof(MaskedTextBox.PasswordChar)]!;
        Assert.Equal('#', password.GetValue(control));
        Assert.True(control.UseSystemPasswordChar);

        password.SetValue(control, '!');

        Assert.Equal('!', password.GetValue(control));
        Assert.True(control.UseSystemPasswordChar);
        control.UseSystemPasswordChar = false;
        Assert.Equal('!', control.PasswordChar);
    }

    [WinFormsFact]
    public void SelectionRules_StaysFixedHeightWhenAutoSizeIsDisabled()
    {
        // Attempting to make the control multiline must not introduce vertical sizing handles.
        using DesignSurface surface = new(typeof(RootComponent));
        var (control, designer) = CreateMaskedTextBox(surface);
        control.AutoSize = false;
        control.Multiline = true;

        Assert.False(control.Multiline);
        Assert.Equal(
            SelectionRules.Visible | SelectionRules.Moveable | SelectionRules.LeftSizeable | SelectionRules.RightSizeable,
            designer.SelectionRules);
    }

    [WinFormsTheory]
    [InlineData(DialogResult.OK, true, DateMask, typeof(DateTime))]
    [InlineData(DialogResult.OK, false, DateMask, null)]
    [InlineData(DialogResult.Cancel, true, OriginalMask, typeof(int))]
    public void SetMask_LocalizedPresetCommitsOnlyOnAccept(
        DialogResult result,
        bool useValidatingType,
        string expectedMask,
        Type? expectedValidatingType)
    {
        // The smart tag previews a localized date preset without changing the original until accepted.
        using DesignSurface surface = new(typeof(RootComponent));
        var (control, designer) = CreateMaskedTextBox(surface);
        CultureInfo culture = CultureInfo.GetCultureInfo("fr-FR");
        control.Culture = culture;
        control.Mask = OriginalMask;
        control.ValidatingType = typeof(int);

        Mock<ITypeDiscoveryService> discovery = new();
        discovery.Setup(service => service.GetTypes(typeof(MaskDescriptor), false)).Returns(Array.Empty<Type>());
        Mock<IUIService> ui = new(MockBehavior.Strict);
        ui.Setup(service => service.ShowDialog(It.IsAny<Form>())).Returns((Form form) =>
        {
            var dialog = Assert.IsType<MaskDesignerDialog>(form);
            ListView list = dialog.TestAccessor.Dynamic._listViewCannedMasks;
            // Ensure disposal removes the hidden dialog's OpenForms entry after raising Load.
            _ = dialog.Handle;
            _ = list.Handle;
            dialog.TestAccessor.Dynamic.OnLoad(EventArgs.Empty);
            string separator = culture.DateTimeFormat.DateSeparator;
            string sample = $"28{separator}11{separator}2005";
            ListViewItem preset = Assert.Single(list.Items.Cast<ListViewItem>(), item => item.SubItems[1].Text == sample);
            preset.Selected = true;

            MaskedTextBox preview = dialog.TestAccessor.Dynamic._maskedTextBox;
            Assert.Equal(DateMask, preview.Mask);
            Assert.Equal(culture, preview.Culture);
            Assert.Equal(typeof(DateTime), preview.ValidatingType);
            Assert.Equal(OriginalMask, control.Mask);
            Assert.Equal(typeof(int), control.ValidatingType);

            CheckBox useType = dialog.TestAccessor.Dynamic._checkBoxUseValidatingType;
            useType.Checked = useValidatingType;
            var button = Assert.IsType<Button>(result == DialogResult.OK ? dialog.AcceptButton : dialog.CancelButton);
            button.TestAccessor.Dynamic.OnClick(EventArgs.Empty);

            Assert.Equal(result, dialog.DialogResult);
            return dialog.DialogResult;
        });

        var services = (IServiceContainer)surface.GetService(typeof(IServiceContainer))!;
        services.AddService(typeof(ITypeDiscoveryService), discovery.Object);
        services.AddService(typeof(IUIService), ui.Object);

        var actionList = Assert.IsType<MaskedTextBoxDesignerActionList>(Assert.Single(designer.ActionLists));
        actionList.SetMask();

        ui.Verify(service => service.ShowDialog(It.IsAny<Form>()), Times.Once);
        Assert.Equal(expectedMask, control.Mask);
        Assert.Equal(expectedValidatingType, control.ValidatingType);
        Assert.Equal(culture, control.Culture);
    }

    [WinFormsFact]
    public void MaskDialog_ReportsRejectedSampleWithoutChangingDesignedControl()
    {
        // Invalid preview input displays the reason; the next valid entry clears the error.
        using DesignSurface surface = new(typeof(RootComponent));
        var (control, _) = CreateMaskedTextBox(surface);
        control.Mask = OriginalMask;
        control.RejectInputOnFirstFailure = true;
        using MaskDesignerDialog dialog = new(control, helpService: null);
        MaskedTextBox preview = dialog.TestAccessor.Dynamic._maskedTextBox;
        ErrorProvider errors = dialog.TestAccessor.Dynamic._errorProvider;

        preview.Text = "x";

        string expectedError = string.Format(
            CultureInfo.CurrentCulture,
            SR.MaskedTextBoxTextEditorErrorFormatString,
            0,
            SR.MaskedTextBoxHintDigitExpected);
        Assert.Equal(expectedError, errors.GetError(preview));
        Assert.False(preview.MaskCompleted);

        preview.TestAccessor.Dynamic.OnKeyDown(new KeyEventArgs(Keys.D1));
        preview.Text = "1234";

        Assert.True(preview.MaskCompleted);
        Assert.Empty(errors.GetError(preview));
        Assert.Equal(OriginalMask, control.Mask);
        Assert.Equal(0, control.MaskedTextProvider!.AssignedEditPositionCount);
    }

    private static (MaskedTextBox Control, MaskedTextBoxDesigner Designer) CreateMaskedTextBox(DesignSurface surface)
    {
        var host = (IDesignerHost)surface.GetService(typeof(IDesignerHost))!;
        var control = (MaskedTextBox)host.CreateComponent(typeof(MaskedTextBox), "maskedInput");
        return (control, Assert.IsType<MaskedTextBoxDesigner>(host.GetDesigner(control)));
    }

    /// <summary>
    ///  Provides a root that does not require a document designer.
    /// </summary>
    [Designer(typeof(RootDesigner), typeof(IRootDesigner))]
    private sealed class RootComponent : Component;

    /// <summary>
    ///  Hosts components without the document designer's command services.
    /// </summary>
    private sealed class RootDesigner : ComponentDesigner, IRootDesigner
    {
        public ViewTechnology[] SupportedTechnologies => [];

        public object GetView(ViewTechnology technology) => throw new NotSupportedException();
    }
}
