// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using System.Globalization;
using Microsoft.DotNet.RemoteExecutor;
using Windows.Win32.System.Com;
using Windows.Win32.System.Variant;
using Windows.Win32.UI.Accessibility;

namespace System.Windows.Forms.Tests.AccessibleObjects;

/// <summary>
///  Tests pattern queries from a separate UI Automation client process.
/// </summary>
public class UiaClientPatternTests
{
    // Scenario: a UIA client sees supported and unsupported patterns on hidden controls.
    [WinFormsTheory]
    [InlineData("Button", (int)UIA_PATTERN_ID.UIA_InvokePatternId, true)]
    [InlineData("CheckBox", (int)UIA_PATTERN_ID.UIA_TogglePatternId, true)]
    [InlineData("RadioButton", (int)UIA_PATTERN_ID.UIA_SelectionItemPatternId, true)]
    [InlineData("TextBox", (int)UIA_PATTERN_ID.UIA_ValuePatternId, true)]
    [InlineData("TextBox", (int)UIA_PATTERN_ID.UIA_TextPatternId, true)]
    [InlineData("ScrollBar", (int)UIA_PATTERN_ID.UIA_RangeValuePatternId, true)]
    [InlineData("ListBox", (int)UIA_PATTERN_ID.UIA_SelectionPatternId, true)]
    [InlineData("ComboBox", (int)UIA_PATTERN_ID.UIA_ExpandCollapsePatternId, true)]
    [InlineData("DataGridView", (int)UIA_PATTERN_ID.UIA_GridPatternId, true)]
    [InlineData("DataGridView", (int)UIA_PATTERN_ID.UIA_TablePatternId, true)]
    [InlineData("CheckBox", (int)UIA_PATTERN_ID.UIA_SelectionPatternId, false)]
    [InlineData("Label", (int)UIA_PATTERN_ID.UIA_TogglePatternId, false)]
    [InlineData("ComboBoxSimple", (int)UIA_PATTERN_ID.UIA_ExpandCollapsePatternId, false)]
    public async Task Client_GetCurrentPattern_ReflectsSupport(string controlType, int patternId, bool expected)
    {
        using Form form = new();
        using Control control = UiaPatternProviderTests.CreateControl(controlType);
        form.Controls.Add(control);
        _ = form.Handle;
        nint handle = control.Handle;
        Assert.False(PInvoke.IsWindowVisible(control));

        RemoteInvokeHandle child = RemoteExecutor.Invoke(
            VerifyPattern,
            handle.ToInt64().ToString(CultureInfo.InvariantCulture),
            patternId.ToString(CultureInfo.InvariantCulture),
            expected.ToString(CultureInfo.InvariantCulture));
        await WaitForClientAsync(child);
    }

    // Scenario: a UIA client observes enabled and read-only properties of hidden controls.
    [WinFormsTheory]
    [InlineData("Enabled", true)]
    [InlineData("Enabled", false)]
    [InlineData("ReadOnly", true)]
    [InlineData("ReadOnly", false)]
    public async Task Client_GetCurrentProperty_ReportsControlState(string property, bool expected)
    {
        using Form form = new();
        using Control control = property switch
        {
            "Enabled" => new Button { Enabled = expected },
            "ReadOnly" => new TextBox { ReadOnly = expected },
            _ => throw new ArgumentOutOfRangeException(nameof(property))
        };
        UIA_PROPERTY_ID propertyId = property switch
        {
            "Enabled" => UIA_PROPERTY_ID.UIA_IsEnabledPropertyId,
            "ReadOnly" => UIA_PROPERTY_ID.UIA_ValueIsReadOnlyPropertyId,
            _ => throw new ArgumentOutOfRangeException(nameof(property))
        };

        form.Controls.Add(control);
        _ = form.Handle;
        nint handle = control.Handle;
        Assert.False(PInvoke.IsWindowVisible(control));

        RemoteInvokeHandle child = RemoteExecutor.Invoke(
            VerifyBooleanProperty,
            handle.ToInt64().ToString(CultureInfo.InvariantCulture),
            ((int)propertyId).ToString(CultureInfo.InvariantCulture),
            expected.ToString(CultureInfo.InvariantCulture));
        await WaitForClientAsync(child);
    }

    // Scenario: a UIA client can write editable text but cannot write read-only text.
    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Client_ValuePattern_EnforcesReadOnly(bool readOnly)
    {
        using Form form = new();
        using TextBox textBox = new() { Text = "initial", ReadOnly = readOnly };
        form.Controls.Add(textBox);
        _ = form.Handle;
        nint handle = textBox.Handle;
        Assert.False(PInvoke.IsWindowVisible(textBox));

        RemoteInvokeHandle child = RemoteExecutor.Invoke(
            VerifyValueWrite,
            handle.ToInt64().ToString(CultureInfo.InvariantCulture),
            readOnly.ToString(CultureInfo.InvariantCulture));
        await WaitForClientAsync(child);
        Assert.Equal(readOnly ? "initial" : "from client", textBox.Text);
    }

    // Scenario: a UIA client distinguishes in-viewport and clipped grid cells.
    [WinFormsFact]
    public async Task Client_GridCells_ReportOffscreenState()
    {
        using DataGridView grid = new()
        {
            Size = new Size(200, 100),
            AllowUserToAddRows = false,
            ColumnHeadersVisible = false,
            RowHeadersVisible = false
        };
        grid.RowTemplate.Height = 40;
        grid.Columns.Add(new DataGridViewTextBoxColumn());
        for (int i = 0; i < 6; i++)
        {
            grid.Rows.Add(i.ToString(CultureInfo.InvariantCulture));
        }

        nint handle = grid.Handle;
        Assert.False(PInvoke.IsWindowVisible(grid));

        RemoteInvokeHandle child = RemoteExecutor.Invoke(
            VerifyGridOffscreen,
            handle.ToInt64().ToString(CultureInfo.InvariantCulture));
        await WaitForClientAsync(child);
    }

    private static async Task WaitForClientAsync(RemoteInvokeHandle child)
    {
        // Keep the UI thread available for the client's queries until child cleanup finishes, even on cancellation.
        Task completion = Task.Run(child.Dispose);
        try
        {
            await completion.WaitAsync(TestContext.Current.CancellationToken);
        }
        finally
        {
            await completion;
        }
    }

    private static unsafe void VerifyPattern(string handleValue, string patternValue, string expectedValue)
    {
        UIA_PATTERN_ID patternId = (UIA_PATTERN_ID)int.Parse(patternValue, CultureInfo.InvariantCulture);
        using ComScope<IUIAutomationElement> element = GetAutomationElement(handleValue);
        Assert.False(element.IsNull);
        AssertWinFormsProvider(element);
        using ComScope<IUnknown> pattern = new(element.Value->GetCurrentPattern(patternId));
        Assert.Equal(bool.Parse(expectedValue), !pattern.IsNull);
    }

    private static unsafe void VerifyBooleanProperty(string handleValue, string propertyValue, string expectedValue)
    {
        UIA_PROPERTY_ID propertyId = (UIA_PROPERTY_ID)int.Parse(propertyValue, CultureInfo.InvariantCulture);
        using ComScope<IUIAutomationElement> element = GetAutomationElement(handleValue);
        Assert.False(element.IsNull);
        AssertWinFormsProvider(element);
        using VARIANT value = element.Value->GetCurrentPropertyValue(propertyId);
        Assert.Equal(bool.Parse(expectedValue), (bool)value);
    }

    private static unsafe void VerifyGridOffscreen(string handleValue)
    {
        using ComScope<IUIAutomationElement> grid = GetAutomationElement(handleValue);
        Assert.False(grid.IsNull);
        AssertWinFormsProvider(grid);
        using ComScope<IUnknown> pattern = new(grid.Value->GetCurrentPattern(UIA_PATTERN_ID.UIA_GridPatternId));
        Assert.False(pattern.IsNull);
        using ComScope<IUIAutomationGridPattern> gridPattern = pattern.Query<IUIAutomationGridPattern>();
        using ComScope<IUIAutomationElement> inViewCell = new(gridPattern.Value->GetItem(0, 0));
        using ComScope<IUIAutomationElement> clippedCell = new(gridPattern.Value->GetItem(5, 0));
        Assert.False(inViewCell.IsNull);
        Assert.False(clippedCell.IsNull);
        using VARIANT inView = inViewCell.Value->GetCurrentPropertyValue(UIA_PROPERTY_ID.UIA_IsOffscreenPropertyId);
        using VARIANT clipped = clippedCell.Value->GetCurrentPropertyValue(UIA_PROPERTY_ID.UIA_IsOffscreenPropertyId);
        Assert.False((bool)inView);
        Assert.True((bool)clipped);
    }

    private static unsafe void VerifyValueWrite(string handleValue, string readOnlyValue)
    {
        const int UiaInvalidOperation = unchecked((int)0x80131509);
        bool readOnly = bool.Parse(readOnlyValue);
        using ComScope<IUIAutomationElement> element = GetAutomationElement(handleValue);
        Assert.False(element.IsNull);
        AssertWinFormsProvider(element);
        using ComScope<IUnknown> pattern = new(element.Value->GetCurrentPattern(UIA_PATTERN_ID.UIA_ValuePatternId));
        Assert.False(pattern.IsNull);
        using ComScope<IUIAutomationValuePattern> valuePattern = pattern.Query<IUIAutomationValuePattern>();
        using BSTR value = new("from client");

        if (readOnly)
        {
            InvalidOperationException? error = null;
            try
            {
                valuePattern.Value->SetValue(value);
            }
            catch (InvalidOperationException exception)
            {
                error = exception;
            }

            Assert.NotNull(error);
            Assert.Equal(UiaInvalidOperation, error.HResult);
        }
        else
        {
            valuePattern.Value->SetValue(value);
        }
    }

    private static unsafe void AssertWinFormsProvider(IUIAutomationElement* element)
    {
        using VARIANT framework = element->GetCurrentPropertyValue(UIA_PROPERTY_ID.UIA_FrameworkIdPropertyId);
        Assert.Equal("WinForm", ((BSTR)framework).ToString());
    }

    private static unsafe ComScope<IUIAutomationElement> GetAutomationElement(string handleValue)
    {
        nint handle = (nint)long.Parse(handleValue, CultureInfo.InvariantCulture);
        Guid classId = new("FF48DBA4-60EF-4201-AA87-54103EEF594E");
        IUIAutomation* automationPointer = null;
        PInvokeCore.CoCreateInstance(in classId, null, CLSCTX.CLSCTX_INPROC_SERVER, out automationPointer).ThrowOnFailure();
        using ComScope<IUIAutomation> automation = new(automationPointer);
        return new(automation.Value->ElementFromHandle((HWND)handle));
    }
}
