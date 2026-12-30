// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable enable

using System.ComponentModel;
using System.Globalization;
using System.IO.Pipes;
using System.Windows.Forms;

namespace Microsoft.VisualBasic.ApplicationServices.Tests;

/// <summary>
///  Tests second-instance dispatch without showing or activating application windows.
/// </summary>
public class WindowsFormsApplicationBaseNextInstanceTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

    [WinFormsFact]
    public async Task StartupNextInstance_NoMainForm_DispatchesToApplicationContext()
    {
        // Before a main form is assigned, forwarded arguments must still reach the application's UI context.
        SynchronizationContext? previousContext = SynchronizationContext.Current;
        CultureInfo previousCulture = CultureInfo.CurrentCulture;
        CultureInfo previousUICulture = CultureInfo.CurrentUICulture;
        System.Security.Principal.IPrincipal? previousPrincipal = Thread.CurrentPrincipal;
        SynchronizationContext uiContext = Assert.IsAssignableFrom<SynchronizationContext>(previousContext);
        try
        {
            AsyncOperationManager.SynchronizationContext = uiContext;
            NextInstanceApplication application = new(null);
            int uiThread = Environment.CurrentManagedThreadId;
            int callbackThread = 0;
            SynchronizationContext? callbackContext = null;
            StartupNextInstanceEventArgs? received = null;
            application.StartupNextInstance += (_, args) =>
            {
                callbackThread = Environment.CurrentManagedThreadId;
                callbackContext = SynchronizationContext.Current;
                received = args;
                args.BringToForeground = false;
            };

            await Task.Run(() => Dispatch(application, ["no-main-form"]), TestContext.Current.CancellationToken)
                .WaitAsync(s_timeout, TestContext.Current.CancellationToken);

            Assert.NotNull(received);
            Assert.Equal(new[] { "no-main-form" }, received.CommandLine);
            Assert.False(received.BringToForeground);
            Assert.Equal(uiThread, callbackThread);
            Assert.IsType<WindowsFormsSynchronizationContext>(callbackContext);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previousContext);
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUICulture;
            Thread.CurrentPrincipal = previousPrincipal;
        }
    }

    [WinFormsTheory]
    [InlineData(FormWindowState.Normal)]
    [InlineData(FormWindowState.Minimized)]
    [InlineData(FormWindowState.Maximized)]
    public async Task StartupNextInstance_ForegroundVeto_PreservesHiddenMainForm(FormWindowState windowState)
    {
        // A veto preserves hidden-window state; the minimized row detects unwanted restoration.
        using Form form = new() { WindowState = windowState };
        _ = form.Handle;
        NextInstanceApplication application = new(form);
        int uiThread = Environment.CurrentManagedThreadId;
        int calls = 0;
        int activations = 0;
        form.Activated += (_, _) => activations++;
        application.StartupNextInstance += (sender, args) =>
        {
            Assert.Same(application, sender);
            Assert.Equal(uiThread, Environment.CurrentManagedThreadId);
            Assert.IsType<WindowsFormsSynchronizationContext>(SynchronizationContext.Current);
            Assert.True(args.BringToForeground);
            Assert.Equal(new[] { "file.txt", "" }, args.CommandLine);
            args.BringToForeground = false;
            calls++;
        };

        await Task.Run(() => Dispatch(application, ["file.txt", ""]), TestContext.Current.CancellationToken)
            .WaitAsync(s_timeout, TestContext.Current.CancellationToken);

        Assert.Equal(1, calls);
        Assert.Equal(windowState, form.WindowState);
        Assert.False(form.Visible);
        Assert.Equal(0, activations);
    }

    [WinFormsFact]
    public async Task StartupNextInstance_HandlersShareMutableDecision()
    {
        // Successive handlers see the same event arguments, and the last handler can veto foregrounding.
        using Form form = new() { WindowState = FormWindowState.Minimized };
        _ = form.Handle;
        NextInstanceApplication application = new(form);
        List<StartupNextInstanceEventArgs> received = [];
        application.StartupNextInstance += (_, args) =>
        {
            Assert.True(args.BringToForeground);
            args.BringToForeground = false;
            received.Add(args);
        };
        application.StartupNextInstance += (_, args) =>
        {
            Assert.False(args.BringToForeground);
            args.BringToForeground = true;
            received.Add(args);
        };
        application.StartupNextInstance += (_, args) =>
        {
            Assert.True(args.BringToForeground);
            args.BringToForeground = false;
            received.Add(args);
        };

        await Task.Run(() => Dispatch(application, []), TestContext.Current.CancellationToken)
            .WaitAsync(s_timeout, TestContext.Current.CancellationToken);

        Assert.Equal(3, received.Count);
        Assert.All(received, args => Assert.Same(received[0], args));
        Assert.Empty(received[0].CommandLine);
        Assert.False(received[0].BringToForeground);
        Assert.Equal(FormWindowState.Minimized, form.WindowState);
        Assert.False(form.Visible);
    }

    [WinFormsTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StartupNextInstance_ConcurrentClients_DispatchCompletePayloadsOnUIThread(bool hasMainForm)
    {
        // Overlapping clients deliver intact UI-thread payloads through both form and context dispatch.
        using ThreadStateScope threadState = new();
        using Form form = new() { WindowState = FormWindowState.Minimized };
        if (hasMainForm)
        {
            _ = form.Handle;
        }

        NextInstanceApplication application = new(hasMainForm ? form : null);
        int uiThread = Environment.CurrentManagedThreadId;
        string[][] payloads = [[], [""], ["first", "<&>\""], ["second", "", "tail"], ["large", new string('x', 8192)]];
        List<(StartupNextInstanceEventArgs Args, int Thread, SynchronizationContext? Context, bool DefaultForeground)> received = [];
        TaskCompletionSource allReceived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        application.StartupNextInstance += (_, args) =>
        {
            received.Add((args, Environment.CurrentManagedThreadId, SynchronizationContext.Current, args.BringToForeground));
            args.BringToForeground = false;
            if (received.Count == payloads.Length)
            {
                allReceived.SetResult();
            }
        };

        string pipeName = Guid.NewGuid().ToString();
        dynamic helper = typeof(WindowsFormsApplicationBase).Assembly
            .GetType("Microsoft.VisualBasic.ApplicationServices.SingleInstanceHelpers")!
            .TestAccessor.Dynamic;
        Assert.True((bool)helper.TryCreatePipeServer(pipeName, out NamedPipeServerStream server));
        using (server)
        using (CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken))
        {
            cancellation.CancelAfter(s_timeout);
            using ManualResetEventSlim releaseFirstDispatch = new();
            TaskCompletionSource firstDispatch = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Task listener = helper.WaitForClientConnectionsAsync(
                server, (Action<string[]>)(args =>
                {
                    if (!firstDispatch.Task.IsCompleted)
                    {
                        firstDispatch.SetResult();
                        releaseFirstDispatch.Wait(cancellation.Token);
                    }

                    Dispatch(application, args);
                }), cancellation.Token);
            List<Task> clients = [];
            try
            {
                clients.Add((Task)helper.SendSecondInstanceArgsAsync(pipeName, payloads[0], cancellation.Token));
                await firstDispatch.Task.WaitAsync(s_timeout, TestContext.Current.CancellationToken);
                await clients[0].WaitAsync(s_timeout, TestContext.Current.CancellationToken);

                // The first callback holds the only server instance while later clients try to connect.
                foreach (string[] payload in payloads.Skip(1))
                {
                    Task client = helper.SendSecondInstanceArgsAsync(pipeName, payload, cancellation.Token);
                    clients.Add(client);
                    Assert.False(client.IsCompleted);
                }

                releaseFirstDispatch.Set();

                Task sending = Task.WhenAll(clients);
                Task completed = await Task.WhenAny(sending, listener).WaitAsync(s_timeout, TestContext.Current.CancellationToken);
                await completed;
                await sending.WaitAsync(s_timeout, TestContext.Current.CancellationToken);
                await allReceived.Task.WaitAsync(s_timeout, TestContext.Current.CancellationToken);
            }
            finally
            {
                releaseFirstDispatch.Set();
                await cancellation.CancelAsync();
                try
                {
                    await listener.WaitAsync(s_timeout);
                }
                catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
                {
                }

                try
                {
                    await Task.WhenAll(clients).WaitAsync(s_timeout);
                }
                catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
                {
                }
            }
        }

        Assert.Equal(payloads.Length, received.Count);
        Assert.All(received, item =>
        {
            Assert.Equal(uiThread, item.Thread);
            Assert.IsType<WindowsFormsSynchronizationContext>(item.Context);
            Assert.True(item.DefaultForeground);
            Assert.False(item.Args.BringToForeground);
        });
        foreach (string[] payload in payloads)
        {
            Assert.Single(received, item => item.Args.CommandLine.SequenceEqual(payload));
        }

        Assert.Equal(payloads.Length, received.Select(item => item.Args).Distinct().Count());
        Assert.Equal(FormWindowState.Minimized, form.WindowState);
        Assert.False(form.Visible);
    }

    private static void Dispatch(WindowsFormsApplicationBase application, string[] args)
        => application.TestAccessor.Dynamic.OnStartupNextInstanceMarshallingAdaptor(args);

    /// <summary>
    ///  Assigns a hidden main form without running an application loop or changing thread authentication.
    /// </summary>
    private sealed class NextInstanceApplication : WindowsFormsApplicationBase
    {
        public NextInstanceApplication(Form? form)
            : base(AuthenticationMode.ApplicationDefined)
        {
            if (form is not null)
            {
                MainForm = form;
            }
        }
    }

    /// <summary>
    ///  Restores the caller's thread state after exercising synchronization-context dispatch.
    /// </summary>
    private sealed class ThreadStateScope : IDisposable
    {
        private readonly SynchronizationContext? _context = SynchronizationContext.Current;
        private readonly CultureInfo _culture = CultureInfo.CurrentCulture;
        private readonly CultureInfo _uiCulture = CultureInfo.CurrentUICulture;
        private readonly System.Security.Principal.IPrincipal? _principal = Thread.CurrentPrincipal;

        public void Dispose()
        {
            SynchronizationContext.SetSynchronizationContext(_context);
            CultureInfo.CurrentCulture = _culture;
            CultureInfo.CurrentUICulture = _uiCulture;
            Thread.CurrentPrincipal = _principal;
        }
    }
}
