// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.IO.Pipes;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Microsoft.VisualBasic.ApplicationServices.Tests;

// These tests drive the complete single-instance election in WindowsFormsApplicationBase.Run.
// Each application runs on its own STA thread, so thread-affine state set by the application
// model (principal, synchronization context) never leaks into the test thread. Each test uses
// a unique application identity, so the named pipe can't collide with any other test or process.
public class WindowsFormsApplicationBaseSingleInstanceTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

    // Matches the second-instance connection timeout in WindowsFormsApplicationBase.Run (2.5 seconds),
    // minus a small margin for timer resolution.
    private static readonly TimeSpan s_minimumSecondInstanceTimeout = TimeSpan.FromSeconds(2);

    private static readonly dynamic s_helpers = typeof(WindowsFormsApplicationBase).Assembly
        .GetType("Microsoft.VisualBasic.ApplicationServices.SingleInstanceHelpers")
        .TestAccessor.Dynamic;

    // Scenario: an app is already running and the user launches it again with new arguments.
    // The running app must own the identity, every later launch must forward its arguments to it
    // on its UI thread in launch order, and the later launches must exit without starting.
    [Fact]
    public void Run_SingleInstance_LaterLaunchesForwardArgumentsToPrimary()
    {
        AppIdentity identity = new();
        using AppInstance primary = new(identity, ["/primary"]);
        primary.WaitUntilShown();

        // The running primary owns the pipe for this identity.
        AssertIdentityOwned(identity.PipeName);

        string[][] launches = [["file1.txt"], ["/open", "file 2.txt", ""], []];
        foreach (string[] commandLine in launches)
        {
            using AppInstance later = new(identity, commandLine);
            later.WaitForExit();

            later.Exception.Should().BeNull();
            later.StartupCount.Should().Be(0);
            later.WasShown.Should().BeFalse();

            NextInstance received = primary.TakeNextInstance();
            received.CommandLine.Should().Equal(commandLine);
            received.BringToForeground.Should().BeTrue();
            received.ThreadId.Should().Be(primary.ThreadId);
        }

        primary.NextInstanceCount.Should().Be(0);
        primary.StartupCount.Should().Be(1);
        primary.StartupCommandLine.Should().Equal("/primary");

        primary.Close();
        primary.Exception.Should().BeNull();
    }

    // Scenario: two different apps (different identities) run at the same time. Both must start
    // as primaries, and a later launch of one app must only reach the primary with its identity.
    [Fact]
    public void Run_SingleInstance_DistinctIdentitiesStartAndReceiveSeparately()
    {
        AppIdentity identityA = new();
        AppIdentity identityB = new();
        identityA.PipeName.Should().NotBe(identityB.PipeName);

        using AppInstance primaryA = new(identityA, []);
        using AppInstance primaryB = new(identityB, []);
        primaryA.WaitUntilShown();
        primaryB.WaitUntilShown();

        using (AppInstance laterA = new(identityA, ["for A"]))
        {
            laterA.WaitForExit();
            laterA.Exception.Should().BeNull();
        }

        primaryA.TakeNextInstance().CommandLine.Should().Equal("for A");

        using (AppInstance laterB = new(identityB, ["for B"]))
        {
            laterB.WaitForExit();
            laterB.Exception.Should().BeNull();
        }

        primaryB.TakeNextInstance().CommandLine.Should().Equal("for B");

        primaryA.NextInstanceCount.Should().Be(0);
        primaryB.NextInstanceCount.Should().Be(0);
        primaryA.StartupCount.Should().Be(1);
        primaryB.StartupCount.Should().Be(1);

        primaryA.Close();
        primaryB.Close();
        primaryA.Exception.Should().BeNull();
        primaryB.Exception.Should().BeNull();
    }

    // Scenario: two launches with the same identity start at the same moment, before either has
    // claimed the identity. Exactly one must become the primary and start its UI; the other must
    // exit without starting and without an error.
    [Fact]
    public void Run_SingleInstance_SimultaneousLaunches_ElectOnePrimary()
    {
        AppIdentity identity = new();
        using Barrier startTogether = new(2);
        using AppInstance launchA = new(identity, ["A"], beforeRun: () => startTogether.SignalAndWait(s_timeout));
        using AppInstance launchB = new(identity, ["B"], beforeRun: () => startTogether.SignalAndWait(s_timeout));

        // The losing launch forwards its arguments and exits, so waiting for any exit identifies it.
        int loserIndex = WaitHandle.WaitAny([launchA.ExitedWaitHandle, launchB.ExitedWaitHandle], s_timeout);
        loserIndex.Should().NotBe(WaitHandle.WaitTimeout, "one of the simultaneous launches should exit");
        AppInstance loser = loserIndex == 0 ? launchA : launchB;
        AppInstance primary = loserIndex == 0 ? launchB : launchA;

        loser.WaitForExit();
        loser.Exception.Should().BeNull();
        loser.StartupCount.Should().Be(0);
        loser.WasShown.Should().BeFalse();

        primary.WaitUntilShown();
        primary.StartupCount.Should().Be(1);
        primary.StartupCommandLine.Should().Equal(primary == launchA ? "A" : "B");

        // The winner owns the identity.
        AssertIdentityOwned(identity.PipeName);

        primary.Close();
        primary.Exception.Should().BeNull();
    }

    // Scenario: the identity's pipe exists but its owner never reads (for example, a hung first
    // instance). A later launch connects, then must give up writing after the bounded timeout with
    // CantStartSingleInstanceException, must not start its own UI, and must close its pipe client.
    [Fact]
    public async Task Run_SingleInstance_PrimaryNotReading_ThrowsCantStartWithinTimeout()
    {
        AppIdentity identity = new();
        TryCreatePipeServer(identity.PipeName, out NamedPipeServerStream blockingServer).Should().BeTrue();
        AppInstance later = null;
        try
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            later = new(identity, ["never delivered"]);
            later.WaitForExit();
            stopwatch.Stop();

            later.Exception.Should().BeOfType<CantStartSingleInstanceException>();
            stopwatch.Elapsed.Should().BeGreaterThanOrEqualTo(s_minimumSecondInstanceTimeout);
            stopwatch.Elapsed.Should().BeLessThan(s_timeout);
            later.StartupCount.Should().Be(0);
            later.WasShown.Should().BeFalse();

            // The failed launch connected and then closed its end. Accepting the connection now fails
            // because the client is gone; it would succeed if the client pipe had been left open.
            using CancellationTokenSource acceptTimeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            acceptTimeout.CancelAfter(s_timeout);
            await blockingServer.Awaiting(server => server.WaitForConnectionAsync(acceptTimeout.Token))
                .Should().ThrowExactlyAsync<IOException>();
        }
        finally
        {
            // Release the pipe first so a launch stuck on it can finish before it is cleaned up.
            blockingServer.Dispose();
            later?.Dispose();
        }
    }

    // Scenario: the identity's only pipe instance is busy with another connection, so a later launch
    // can't even connect. It must give up after the bounded timeout with
    // CantStartSingleInstanceException, must not start its own UI, and must not disturb the
    // existing connection.
    [Fact]
    public async Task Run_SingleInstance_PrimaryBusy_ThrowsCantStartWithinTimeout()
    {
        AppIdentity identity = new();
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        TryCreatePipeServer(identity.PipeName, out NamedPipeServerStream busyServer).Should().BeTrue();
        NamedPipeClientStream occupyingClient = new(".", identity.PipeName, PipeDirection.Out, PipeOptions.Asynchronous);
        AppInstance later = null;
        try
        {
            await occupyingClient.ConnectAsync(cancellationToken);
            await busyServer.WaitForConnectionAsync(cancellationToken);

            Stopwatch stopwatch = Stopwatch.StartNew();
            later = new(identity, ["never delivered"]);
            later.WaitForExit();
            stopwatch.Stop();

            later.Exception.Should().BeOfType<CantStartSingleInstanceException>();
            stopwatch.Elapsed.Should().BeGreaterThanOrEqualTo(s_minimumSecondInstanceTimeout);
            stopwatch.Elapsed.Should().BeLessThan(s_timeout);
            later.StartupCount.Should().Be(0);
            later.WasShown.Should().BeFalse();

            // The existing connection still carries data. The pipe has no buffer, so the read must be
            // pending before the write can complete.
            using CancellationTokenSource readTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            readTimeout.CancelAfter(s_timeout);
            byte[] received = new byte[1];
            Task<int> read = busyServer.ReadAsync(received, readTimeout.Token).AsTask();
            await occupyingClient.WriteAsync(new byte[] { 42 }, readTimeout.Token);
            (await read).Should().Be(1);
            received[0].Should().Be(42);
        }
        finally
        {
            occupyingClient.Dispose();
            if (later is { HasExited: false })
            {
                // The launch is still waiting to connect (its timeout didn't work). Accept and drain its
                // connection so its thread can finish before it is cleaned up.
                using CancellationTokenSource drainTimeout = new(s_timeout);
                try
                {
                    busyServer.Disconnect();
                    await busyServer.WaitForConnectionAsync(drainTimeout.Token);
                    await busyServer.CopyToAsync(Stream.Null, drainTimeout.Token);
                }
                catch (Exception ex) when (ex is IOException or OperationCanceledException or InvalidOperationException)
                {
                    // Best effort only; the join in Dispose reports a launch that still can't finish.
                }
            }

            busyServer.Dispose();
            later?.Dispose();
        }
    }

    // Scenario: the first instance exits normally. Its listener must be released so the next
    // launch with the same identity becomes the new primary instead of failing to start.
    [Fact]
    public void Run_SingleInstance_AfterPrimaryExits_NextLaunchBecomesPrimary()
    {
        AppIdentity identity = new();
        using (AppInstance first = new(identity, ["first"]))
        {
            first.WaitUntilShown();
            first.Close();
            first.Exception.Should().BeNull();
        }

        using AppInstance second = new(identity, ["second"]);
        second.WaitUntilShown();
        second.StartupCount.Should().Be(1);
        second.StartupCommandLine.Should().Equal("second");

        using (AppInstance later = new(identity, ["third"]))
        {
            later.WaitForExit();
            later.Exception.Should().BeNull();
        }

        second.TakeNextInstance().CommandLine.Should().Equal("third");

        second.Close();
        second.Exception.Should().BeNull();
    }

    // Scenario: the elected primary fails to start (no startup form). The failure must reach the
    // caller and the identity's pipe must be released rather than left listening.
    [Fact]
    public void Run_SingleInstance_PrimaryStartupFailure_ReleasesIdentity()
    {
        AppIdentity identity = new();
        using (AppInstance failed = new(identity, [], withMainForm: false))
        {
            failed.WaitForExit();
            failed.Exception.Should().BeOfType<NoStartupFormException>();
            failed.StartupCount.Should().Be(1);
        }

        bool created = TryCreatePipeServer(identity.PipeName, out NamedPipeServerStream pipeServer);
        using (pipeServer)
        {
            created.Should().BeTrue("the failed primary should release its pipe");
        }
    }

    // Verifies that a running primary owns the identity's pipe. A probe server that is unexpectedly
    // created is disposed before the assertion fails.
    private static void AssertIdentityOwned(string pipeName)
    {
        bool created = TryCreatePipeServer(pipeName, out NamedPipeServerStream competingServer);
        using (competingServer)
        {
            created.Should().BeFalse("the primary should own the identity's pipe");
            competingServer.Should().BeNull();
        }
    }

    private static bool TryCreatePipeServer(string pipeName, out NamedPipeServerStream pipeServer)
    {
        bool created = s_helpers.TryCreatePipeServer(pipeName, out NamedPipeServerStream server);
        pipeServer = server;
        return created;
    }

    private readonly record struct NextInstance(string[] CommandLine, bool BringToForeground, int ThreadId);

    // WindowsFormsApplicationBase.Run derives the single-instance pipe name from the assembly that
    // calls it. Calling Run from a dynamic assembly with a fresh GuidAttribute gives every test
    // its own identity.
    private sealed class AppIdentity
    {
        private readonly Action<WindowsFormsApplicationBase, string[]> _run;

        public AppIdentity()
        {
            string guid = Guid.NewGuid().ToString();
            CustomAttributeBuilder guidAttribute = new(
                typeof(GuidAttribute).GetConstructor([typeof(string)]),
                [guid]);

            AssemblyBuilder assemblyBuilder = AssemblyBuilder.DefineDynamicAssembly(
                new AssemblyName($"SingleInstanceTestApp{guid:N}") { Version = new Version(1, 0) },
                AssemblyBuilderAccess.RunAndCollect,
                [guidAttribute]);

            TypeBuilder typeBuilder = assemblyBuilder
                .DefineDynamicModule("SingleInstanceTestApp")
                .DefineType("Launcher", TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed);

            MethodBuilder methodBuilder = typeBuilder.DefineMethod(
                "Run",
                MethodAttributes.Public | MethodAttributes.Static,
                typeof(void),
                [typeof(WindowsFormsApplicationBase), typeof(string[])]);

            // Keep this frame so that Run sees the dynamic assembly as its calling assembly.
            methodBuilder.SetImplementationFlags(MethodImplAttributes.NoInlining);

            ILGenerator il = methodBuilder.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Callvirt, typeof(WindowsFormsApplicationBase).GetMethod(
                nameof(WindowsFormsApplicationBase.Run),
                [typeof(string[])]));
            il.Emit(OpCodes.Ret);

            _run = typeBuilder.CreateType()
                .GetMethod("Run")
                .CreateDelegate<Action<WindowsFormsApplicationBase, string[]>>();

            PipeName = typeof(WindowsFormsApplicationBase).TestAccessor.Dynamic.GetApplicationInstanceID(assemblyBuilder);
            PipeName.Should().Be($"{guid}1.0");
        }

        public string PipeName { get; }

        public void Run(WindowsFormsApplicationBase application, string[] commandLine) => _run(application, commandLine);
    }

    private sealed class TestApplication : WindowsFormsApplicationBase
    {
        private readonly Func<Form> _createMainForm;

        public TestApplication(Func<Form> createMainForm)
        {
            IsSingleInstance = true;
            _createMainForm = createMainForm;
        }

        // The default implementation applies process-wide settings (high DPI mode, visual styles,
        // color mode, default font, splash screen). Skipping it keeps this test process unchanged;
        // single-instance election happens in Run before this method is called.
        protected override bool OnInitialize(ReadOnlyCollection<string> commandLineArgs) => true;

        // Create the form only once this launch has been elected primary, as a generated VB app does,
        // so launches that forward their arguments never create any WinForms state.
        protected override void OnCreateMainForm()
        {
            if (_createMainForm is not null)
            {
                MainForm = _createMainForm();
            }
        }
    }

    // Shown without activation so a primary launch never takes keyboard focus from the user.
    private sealed class NonActivatingForm : Form
    {
        protected override bool ShowWithoutActivation => true;
    }

    // Runs one launch of the application on a dedicated STA thread.
    private sealed class AppInstance : IDisposable
    {
        private readonly Thread _thread;
        private readonly ManualResetEventSlim _shown = new();
        private readonly ManualResetEventSlim _exited = new();
        private readonly BlockingCollection<NextInstance> _nextInstances = [];
        private volatile Form _mainForm;
        private int _startupCount;

        public AppInstance(AppIdentity identity, string[] commandLine, bool withMainForm = true, Action beforeRun = null)
        {
            _thread = new Thread(() =>
            {
                try
                {
                    TestApplication application = new(withMainForm ? CreateMainForm : null);
                    application.Startup += (sender, e) =>
                    {
                        StartupCommandLine = [.. e.CommandLine];
                        Interlocked.Increment(ref _startupCount);
                    };

                    application.StartupNextInstance += (sender, e) =>
                    {
                        _nextInstances.Add(new([.. e.CommandLine], e.BringToForeground, Environment.CurrentManagedThreadId));

                        // Don't let the test app take the foreground from the user.
                        e.BringToForeground = false;
                    };

                    beforeRun?.Invoke();
                    identity.Run(application, commandLine);
                }
                catch (Exception ex)
                {
                    Exception = ex;
                }
                finally
                {
                    _mainForm?.Dispose();
                    _exited.Set();
                }
            })
            {
                IsBackground = true,
                Name = nameof(WindowsFormsApplicationBaseSingleInstanceTests)
            };

            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();
            ThreadId = _thread.ManagedThreadId;
        }

        private Form CreateMainForm()
        {
            Form form = new NonActivatingForm()
            {
                ShowInTaskbar = false,
                StartPosition = FormStartPosition.Manual,
                Location = new(-32000, -32000),
                Size = new(100, 100)
            };

            form.Shown += (sender, e) => _shown.Set();
            _mainForm = form;
            return form;
        }

        public int ThreadId { get; }

        public Exception Exception { get; private set; }

        public int StartupCount => Volatile.Read(ref _startupCount);

        public string[] StartupCommandLine { get; private set; }

        public bool WasShown => _shown.IsSet;

        public int NextInstanceCount => _nextInstances.Count;

        public WaitHandle ExitedWaitHandle => _exited.WaitHandle;

        public bool HasExited => _exited.IsSet;

        public void WaitUntilShown()
        {
            WaitHandle.WaitAny([_shown.WaitHandle, _exited.WaitHandle], s_timeout);
            _shown.IsSet.Should().BeTrue($"the application should show its main form (exception: {Exception})");
        }

        public void WaitForExit() => _thread.Join(s_timeout).Should().BeTrue("the application should exit");

        public NextInstance TakeNextInstance()
        {
            _nextInstances.TryTake(out NextInstance nextInstance, s_timeout).Should().BeTrue("the primary should receive the later launch");
            return nextInstance;
        }

        public void Close()
        {
            _mainForm.BeginInvoke(_mainForm.Close);
            WaitForExit();
        }

        public void Dispose()
        {
            // Close a still-running instance, even when the test failed part way through.
            if (!_exited.IsSet)
            {
                WaitHandle.WaitAny([_shown.WaitHandle, _exited.WaitHandle], s_timeout);
                if (!_exited.IsSet && _mainForm is { IsHandleCreated: true } form)
                {
                    try
                    {
                        form.BeginInvoke(form.Close);
                    }
                    catch (InvalidOperationException)
                    {
                        // The form's handle was destroyed in the meantime; the thread is already exiting.
                    }
                }

                // A thread that can't be stopped is a cleanup failure; its objects stay alive with it.
                _thread.Join(s_timeout).Should().BeTrue("the application thread should exit during cleanup");
            }

            _shown.Dispose();
            _exited.Dispose();
            _nextInstances.Dispose();
        }
    }
}
