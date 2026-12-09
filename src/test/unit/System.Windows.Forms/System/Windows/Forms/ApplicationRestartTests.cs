// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Reflection;
using Microsoft.DotNet.RemoteExecutor;

namespace System.Windows.Forms.Tests;

// Application.Restart exits the application and starts a new process, so every test runs it in a
// separate RemoteExecutor process and never in the test runner itself. Disposing the handle waits for
// that process with RemoteExecutor's timeout and verifies that it succeeded.
public class ApplicationRestartTests
{
    private const int ERROR_BAD_EXE_FORMAT = 193;

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Application_Restart_ExitsApplicationThenLaunchesExecutablePath(int formCount)
    {
        // Called from a running message loop, Restart first exits the application: it raises FormClosing for every
        // open form (newest first), then FormClosed for each of them, then asks the application's message loop to
        // exit (ApplicationContext.ThreadExit). Only after that request does it start Application.ExecutablePath;
        // the loop itself finishes once the call returns. The executable path is redirected to a test-owned file
        // that is not a valid program, so the launch is attempted against that exact file and fails
        // deterministically without starting any process. That file is only created in ThreadExit, so a launch
        // attempted before the exit request would fail with a different error.
        RemoteExecutor.Invoke(static formCountString =>
        {
            int formCount = int.Parse(formCountString);
            string fakeExecutable = RedirectExecutablePath();
            List<Form> forms = [];

            try
            {
                List<string> events = [];
                for (int i = 0; i < formCount; i++)
                {
                    Form form = new() { Text = $"Form{i}", ShowInTaskbar = false };
                    form.FormClosing += (sender, e) =>
                    {
                        Assert.Equal(CloseReason.ApplicationExitCall, e.CloseReason);
                        events.Add($"Closing:{((Form)sender!).Text}");
                    };

                    form.FormClosed += (sender, e) =>
                    {
                        Assert.Equal(CloseReason.ApplicationExitCall, e.CloseReason);
                        events.Add($"Closed:{((Form)sender!).Text}");
                    };

                    forms.Add(form);
                    form.Show();
                }

                Assert.Equal(formCount, Application.OpenForms.Count);

                using ApplicationContext context = new();
                bool threadExited = false;
                Exception? fixtureException = null;
                context.ThreadExit += (sender, e) =>
                {
                    threadExited = true;
                    events.Add("ThreadExit");

                    // An exception here would stop the message loop from exiting, so it is reported after Run.
                    try
                    {
                        CreateInvalidExecutable(fakeExecutable);
                    }
                    catch (Exception ex)
                    {
                        fixtureException = ex;
                    }
                };

                Exception? restartException = null;
                bool restartCalledInLoop = false;
                bool exitedByRestart = false;
                EventHandler? idleHandler = null;
                idleHandler = (sender, e) =>
                {
                    Application.Idle -= idleHandler;
                    restartCalledInLoop = Application.MessageLoop;
                    try
                    {
                        Application.Restart();
                    }
                    catch (Exception ex)
                    {
                        restartException = ex;
                    }
                    finally
                    {
                        exitedByRestart = threadExited;

                        // If Restart did not exit the application, end the loop here instead of hanging until the
                        // RemoteExecutor timeout; the assertions below then report the failure.
                        if (!threadExited)
                        {
                            context.ExitThread();
                        }
                    }
                };

                Application.Idle += idleHandler;
                Application.Run(context);

                Assert.True(restartCalledInLoop);
                Assert.Null(fixtureException);
                Assert.True(exitedByRestart);
                Assert.False(Application.MessageLoop);
                Assert.All(forms, form =>
                {
                    Assert.True(form.IsDisposed);
                    Assert.False(form.IsHandleCreated);
                });
                Win32Exception exception = Assert.IsType<Win32Exception>(restartException);
                Assert.Equal(ERROR_BAD_EXE_FORMAT, exception.NativeErrorCode);

                List<string> expectedEvents = [];
                for (int i = formCount - 1; i >= 0; i--)
                {
                    expectedEvents.Add($"Closing:Form{i}");
                }

                for (int i = formCount - 1; i >= 0; i--)
                {
                    expectedEvents.Add($"Closed:Form{i}");
                }

                expectedEvents.Add("ThreadExit");
                Assert.Equal(expectedEvents, events);
                Assert.Empty(Application.OpenForms);
            }
            finally
            {
                foreach (Form form in forms)
                {
                    form.Dispose();
                }

                File.Delete(fakeExecutable);
            }
        }, formCount.ToString()).Dispose();
    }

    [Fact]
    public void Application_Restart_NoEntryAssembly_ThrowsNotSupportedExceptionWithoutClosingForms()
    {
        // Without an entry assembly (for example, when hosted by unmanaged code) Restart is not supported. It must
        // fail before exiting the application: open forms are not asked to close and stay open. The executable
        // path is still redirected to an invalid file so that a regression could never start a real process.
        RemoteExecutor.Invoke(static () =>
        {
            string fakeExecutable = RedirectExecutablePath();
            try
            {
                CreateInvalidExecutable(fakeExecutable);

                using Form form = new() { ShowInTaskbar = false };
                int closingCount = 0;
                form.FormClosing += (sender, e) => closingCount++;
                form.Show();

                Assembly? entryAssembly = Assembly.GetEntryAssembly();
                Assembly.SetEntryAssembly(null);
                try
                {
                    Assert.Null(Assembly.GetEntryAssembly());
                    Assert.Throws<NotSupportedException>(Application.Restart);
                }
                finally
                {
                    Assembly.SetEntryAssembly(entryAssembly);
                }

                Assert.Equal(0, closingCount);
                Assert.Same(form, Assert.Single(Application.OpenForms.Cast<Form>()));
                Assert.True(form.Visible);
                Assert.False(form.IsDisposed);
            }
            finally
            {
                File.Delete(fakeExecutable);
            }
        }).Dispose();
    }

    private static string RedirectExecutablePath()
    {
        string fakeExecutable = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.exe");
        typeof(Application).TestAccessor.Dynamic.s_executablePath = fakeExecutable;
        Assert.Equal(fakeExecutable, Application.ExecutablePath);
        return fakeExecutable;
    }

    // An empty file is rejected by CreateProcess with ERROR_BAD_EXE_FORMAT, whereas a missing file fails with
    // ERROR_FILE_NOT_FOUND.
    private static void CreateInvalidExecutable(string path) => File.WriteAllBytes(path, []);
}
