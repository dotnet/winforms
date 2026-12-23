// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Printing.Tests;

public class QueryPageSettingsEventArgsTests
{
    // Scenario: construction retains the supplied settings without marking them as accessed.
    [Fact]
    public void Ctor_PageSettings_RetainsReference()
    {
        PageSettings settings = new();
        QueryPageSettingsEventArgs e = new(settings);

        Assert.False(e.PageSettingsChanged);
        Assert.True(ReferenceEquals(settings, e.PageSettings));
    }

    // Scenario: unlike the setter, the constructor retains a null settings reference.
    [Fact]
    public void Ctor_Null_RetainsNull()
    {
        QueryPageSettingsEventArgs e = new(null!);

        Assert.False(e.PageSettingsChanged);
        Assert.True(e.PageSettings is null);
        Assert.True(e.PageSettingsChanged);
    }

    // Scenario: reading settings marks them as accessed again after the flag is reset.
    [Fact]
    public void PageSettings_Get_MarksSettingsChanged()
    {
        PageSettings settings = new();
        QueryPageSettingsEventArgs e = new(settings);

        Assert.True(ReferenceEquals(settings, e.PageSettings));
        Assert.True(e.PageSettingsChanged);
        e.PageSettingsChanged = false;
        Assert.True(ReferenceEquals(settings, e.PageSettings));
        Assert.True(e.PageSettingsChanged);
    }

    // Scenario: assigning replacement or identical settings marks them as changed.
    [Fact]
    public void PageSettings_Set_RetainsReferenceAndMarksSettingsChanged()
    {
        PageSettings original = new();
        PageSettings replacement = new();
        QueryPageSettingsEventArgs e = new(original)
        {
            PageSettings = replacement
        };

        Assert.True(e.PageSettingsChanged);
        Assert.True(ReferenceEquals(replacement, e.PageSettings));

        e.PageSettingsChanged = false;
        e.PageSettings = replacement;
        Assert.True(e.PageSettingsChanged);
        Assert.True(ReferenceEquals(replacement, e.PageSettings));
        Assert.False(ReferenceEquals(original, e.PageSettings));
    }

    // Scenario: each null assignment creates new settings and marks them as changed.
    [Fact]
    public void PageSettings_SetNull_CreatesNewSettings()
    {
        QueryPageSettingsEventArgs e = new(new PageSettings())
        {
            PageSettings = null!
        };

        Assert.True(e.PageSettingsChanged);
        PageSettings first = e.PageSettings;
        Assert.True(first is not null);

        e.PageSettingsChanged = false;
        e.PageSettings = null!;
        Assert.True(e.PageSettingsChanged);
        Assert.True(e.PageSettings is not null);
        Assert.False(ReferenceEquals(first, e.PageSettings));
    }

    // Scenario: cancellation can be set and cleared without accessing page settings.
    [Fact]
    public void Cancel_SetAndClear_PreservesSettingsState()
    {
        PageSettings settings = new();
        QueryPageSettingsEventArgs e = new(settings);

        Assert.False(e.Cancel);
        e.Cancel = true;
        Assert.True(e.Cancel);
        Assert.False(e.PageSettingsChanged);
        e.Cancel = false;
        Assert.False(e.Cancel);
        Assert.False(e.PageSettingsChanged);

        e.PageSettings = settings;
        PrintEventArgs printEvent = e;
        e.Cancel = true;
        Assert.True(printEvent.Cancel);
        Assert.True(e.PageSettingsChanged);
        e.Cancel = false;
        Assert.False(printEvent.Cancel);
        Assert.True(e.PageSettingsChanged);
        Assert.True(ReferenceEquals(settings, e.PageSettings));
    }
}
