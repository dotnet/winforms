// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Drawing;
using Microsoft.DotNet.RemoteExecutor;

namespace System.Windows.Forms.Tests;

// Application.SetCompatibleTextRenderingDefault and Application.SetDefaultFont are one-shot,
// process-wide settings that are only accepted before the first window handle exists. Each test
// runs in a fresh process so it starts with no handles and does not leak defaults into other tests.
public class ApplicationTextRenderingDefaultsTests
{
    [Theory]
    [BoolData]
    public void Application_SetCompatibleTextRenderingDefault_BeforeAnyHandle_NewControlsUseDefault(bool defaultValue)
    {
        // Scenario: an application picks a text rendering engine during startup. Every control
        // created afterwards follows that choice unless the control explicitly overrides it.
        RemoteExecutor.Invoke(static valueString =>
        {
            bool value = bool.Parse(valueString);

            Application.SetCompatibleTextRenderingDefault(value);

            using Label label = new();
            using Button button = new();
            label.UseCompatibleTextRendering.Should().Be(value);
            button.UseCompatibleTextRendering.Should().Be(value);

            using Label overridden = new() { UseCompatibleTextRendering = !value };
            overridden.UseCompatibleTextRendering.Should().Be(!value);
        }, defaultValue.ToString()).Dispose();
    }

    [Fact]
    public void Application_SetCompatibleTextRenderingDefault_RepeatedBeforeAnyHandle_LastValueWins()
    {
        // Scenario: startup code may change its mind before any window exists; only the final
        // value applies to controls created afterwards. The final value differs from both the
        // first call and the built-in default, so first-write-wins or ignored calls would fail.
        RemoteExecutor.Invoke(static () =>
        {
            Application.SetCompatibleTextRenderingDefault(true);
            Application.SetCompatibleTextRenderingDefault(false);

            using Label label = new();
            label.UseCompatibleTextRendering.Should().BeFalse();
        }).Dispose();
    }

    [Fact]
    public void Application_SetCompatibleTextRenderingDefault_NotCalled_NewControlsUseCompatibleRendering()
    {
        // Scenario: an application that never chooses a rendering engine gets compatible (GDI+)
        // text rendering on controls that support switching engines.
        RemoteExecutor.Invoke(static () =>
        {
            using Label label = new();
            using Button button = new();
            label.UseCompatibleTextRendering.Should().BeTrue();
            button.UseCompatibleTextRendering.Should().BeTrue();
        }).Dispose();
    }

    [Fact]
    public void Application_TextDefaults_AfterFirstControlConstructed_Throw()
    {
        // Scenario: constructing the first control, even without asking for its handle, creates the
        // hidden window that marshals calls to the UI thread, so startup defaults are already locked.
        RemoteExecutor.Invoke(static () =>
        {
            using Font font = new("Arial", 11f, FontStyle.Italic);
            using Control control = new();
            control.IsHandleCreated.Should().BeFalse();
            Font systemDefault = Control.DefaultFont;

            Action setRendering = () => Application.SetCompatibleTextRenderingDefault(false);
            setRendering.Should().Throw<InvalidOperationException>();

            Action setFont = () => Application.SetDefaultFont(font);
            setFont.Should().Throw<InvalidOperationException>();

            Application.DefaultFont.Should().BeNull();
            using Label label = new();
            label.UseCompatibleTextRendering.Should().BeTrue();
            label.Font.Should().BeSameAs(systemDefault);
        }).Dispose();
    }

    [Theory]
    [BoolData]
    public void Application_SetCompatibleTextRenderingDefault_AfterHandleCreated_ThrowsAndKeepsDefault(bool lateValue)
    {
        // Scenario: once a window handle exists the rendering default can no longer change, even to
        // the value already in effect, and the rejected call leaves the established default intact.
        RemoteExecutor.Invoke(static lateValueString =>
        {
            bool late = bool.Parse(lateValueString);

            Application.SetCompatibleTextRenderingDefault(false);

            // Without the auto-installed synchronization context, the control's own window is the
            // first handle, so the rejection below is caused by creating it.
            WindowsFormsSynchronizationContext.AutoInstall = false;
            using Control control = new();
            NativeWindow.AnyHandleCreated.Should().BeFalse();
            control.Handle.Should().NotBe(IntPtr.Zero);
            NativeWindow.AnyHandleCreated.Should().BeTrue();

            Action act = () => Application.SetCompatibleTextRenderingDefault(late);
            act.Should().Throw<InvalidOperationException>()
                .WithMessage($"*{nameof(Application.SetCompatibleTextRenderingDefault)}*");

            using Label label = new();
            label.UseCompatibleTextRendering.Should().BeFalse();
        }, lateValue.ToString()).Dispose();
    }

    [Fact]
    public void Application_SetDefaultFont_BeforeAnyHandle_NewControlsUseDefaultAndCallerFontStaysAlive()
    {
        // Scenario: an application sets a default font during startup. New controls and forms
        // inherit it, but disposing those controls never disposes the font the caller still owns.
        RemoteExecutor.Invoke(static () =>
        {
            using Font callerFont = new("Arial", 11f, FontStyle.Italic);

            Application.SetDefaultFont(callerFont);

            Control.DefaultFont.FontFamily.Name.Should().Be(callerFont.FontFamily.Name);
            Control.DefaultFont.Style.Should().Be(FontStyle.Italic);

            using (Form form = new())
            using (Button button = new())
            using (Label label = new())
            {
                form.Controls.Add(button);
                form.Controls.Add(label);

                form.Font.Should().BeSameAs(Control.DefaultFont);
                button.Font.Should().BeSameAs(Control.DefaultFont);
                label.Font.Should().BeSameAs(Control.DefaultFont);

                // Create native windows so the controls fully use and then release their fonts.
                form.Handle.Should().NotBe(IntPtr.Zero);
                button.Handle.Should().NotBe(IntPtr.Zero);
                label.Handle.Should().NotBe(IntPtr.Zero);
            }

            // A disposed Font cannot query its native height, so this proves the caller's font
            // remains alive after every control that used it was disposed.
            Action useCallerFont = () => callerFont.GetHeight();
            useCallerFont.Should().NotThrow();
        }).Dispose();
    }

    [Fact]
    public void Application_SetDefaultFont_ReplacedBeforeAnyHandle_LastFontWinsAndEarlierFontStaysAlive()
    {
        // Scenario: startup code replaces its default font before any window exists. The last font
        // wins and the replaced font, still owned by the caller, is not disposed by WinForms.
        RemoteExecutor.Invoke(static () =>
        {
            using Font first = new("Arial", 10f, FontStyle.Bold);
            using Font second = new("Arial", 12f, FontStyle.Italic);

            Application.SetDefaultFont(first);
            Application.SetDefaultFont(second);

            using Control control = new();
            control.Font.Style.Should().Be(FontStyle.Italic);
            control.Font.FontFamily.Name.Should().Be(second.FontFamily.Name);

            Action useFirst = () => first.GetHeight();
            useFirst.Should().NotThrow();
        }).Dispose();
    }

    [Fact]
    public void Application_SetDefaultFont_AfterHandleCreated_ThrowsAndKeepsDefault()
    {
        // Scenario: once a window handle exists, attempts to change the default font are rejected;
        // the established default stays in effect and the rejected font is left untouched.
        RemoteExecutor.Invoke(static () =>
        {
            using Font original = new("Arial", 11f, FontStyle.Italic);
            using Font rejected = new("Arial", 13f, FontStyle.Bold);

            Application.SetDefaultFont(original);

            // Without the auto-installed synchronization context, the control's own window is the
            // first handle, so the rejection below is caused by creating it.
            WindowsFormsSynchronizationContext.AutoInstall = false;
            using Control first = new();
            NativeWindow.AnyHandleCreated.Should().BeFalse();
            first.Handle.Should().NotBe(IntPtr.Zero);
            Font establishedDefault = Control.DefaultFont;
            Font applicationDefault = Application.DefaultFont;

            Action act = () => Application.SetDefaultFont(rejected);
            act.Should().Throw<InvalidOperationException>()
                .WithMessage($"*{nameof(Application.SetDefaultFont)}*");

            Application.DefaultFont.Should().BeSameAs(applicationDefault);
            Control.DefaultFont.Should().BeSameAs(establishedDefault);
            establishedDefault.Style.Should().Be(FontStyle.Italic);
            using Control second = new();
            second.Font.Should().BeSameAs(establishedDefault);

            Action useRejected = () => rejected.GetHeight();
            useRejected.Should().NotThrow();
        }).Dispose();
    }

    [Fact]
    public void Application_SetDefaultFont_NullAfterHandleCreated_ThrowsArgumentNullException()
    {
        // Scenario: argument validation runs before the late-call check, so a null font is reported
        // as a null argument even after a window handle exists.
        RemoteExecutor.Invoke(static () =>
        {
            using Control control = new();
            control.Handle.Should().NotBe(IntPtr.Zero);

            Action act = () => Application.SetDefaultFont(null!);
            act.Should().Throw<ArgumentNullException>().WithParameterName("font");
        }).Dispose();
    }
}
