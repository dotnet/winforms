// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms.IntegrationTests.Common;

namespace Microsoft.VisualBasic.IntegrationTests;

public class InteractionTests
{
    [Fact]
    public void AppActivate_ProcessId()
    {
        Process process = StartTestProcess("Interaction.MsgBox");
        try
        {
            Interaction.AppActivate(process.Id);
        }
        catch (ArgumentException)
        {
            // Modal dialog may be closed automatically on build machine.
        }

        EndProcess(process);
    }

    [Fact]
    public void AppActivate_Title_ArgumentException()
    {
        // Exception.ToString() called to verify message is constructed successfully.
        _ = Assert.Throws<ArgumentException>(() => Interaction.AppActivate(GetUniqueName())).ToString();
    }

    [Fact]
    public void InputBox()
    {
        Process process = StartTestProcess("Interaction.InputBox");
        EndProcess(process);
    }

    [Fact]
    public void InputBox_VbHost()
    {
        Process process = StartTestProcess("Interaction.InputBox_VbHost");
        EndProcess(process);
    }

    [Fact]
    public void VBInputBox_ShowDialog()
    {
        Process process = StartTestProcess("VBInputBox.ShowDialog");
        EndProcess(process);
        Assert.True(process.HasExited);
        Assert.NotEqual(2, process.ExitCode);
    }

    [Fact]
    public void MsgBox()
    {
        Process process = StartTestProcess("Interaction.MsgBox");
        try
        {
            TestHelpers.SendEnterKeyToProcess(process);
        }
        catch (ArgumentException)
        {
            // Modal dialog may be closed automatically on build machine.
        }

        EndProcess(process);
    }

    [Fact]
    public void MsgBox_VbHost()
    {
        Process process = StartTestProcess("Interaction.MsgBox_VbHost");
        try
        {
            TestHelpers.SendEnterKeyToProcess(process);
        }
        catch (ArgumentException)
        {
            // Modal dialog may be closed automatically on build machine.
        }

        EndProcess(process);
    }

    // Shell with default arguments starts the fixture minimized without waiting and returns the id of a process
    // that keeps running after Shell has closed its own process and thread handles.
    [Fact]
    public void Shell()
    {
        using ShellFixture fixture = new();
        int processId = Interaction.Shell(fixture.CommandLine);
        using Process process = fixture.GetRunningProcess(processId);

        Assert.Equal(ShellExitCodeBase + (int)AppWinStyle.MinimizedFocus, fixture.ReleaseAndGetExitCode(process));
    }

    // Shell without waiting passes the requested hidden window style to the started process and returns its id
    // while the process is still running.
    [Fact]
    public void Shell_NoWait_ReturnsRunningProcessIdWithRequestedStyle()
    {
        using ShellFixture fixture = new();
        int processId = Interaction.Shell(fixture.CommandLine, AppWinStyle.Hide, Wait: false);
        using Process process = fixture.GetRunningProcess(processId);

        Assert.Equal(ShellExitCodeBase + (int)AppWinStyle.Hide, fixture.ReleaseAndGetExitCode(process));
    }

    // Shell that waits for a process finishing within the timeout stays blocked while the process runs, even for
    // twice the short timeout used by the timeout test, and returns 0 only after the process, started with the
    // requested window style, has exited. With the timeout test, this shows that the same gated process gives
    // different results for a short and a long timeout.
    [Fact]
    public async Task Shell_WaitCompletes_ReturnsZero()
    {
        using ShellFixture fixture = new();
        Task<int> shell = Task.Run(
            () => Interaction.Shell(fixture.CommandLine, AppWinStyle.Hide, Wait: true, Timeout: ProcessExitTimeout),
            TestContext.Current.CancellationToken);

        // Surfaces a Shell failure, or a call that returns before the process starts, instead of waiting for it.
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        int signaled = WaitHandle.WaitAny(
            [fixture.Started, ((IAsyncResult)shell).AsyncWaitHandle, cancellationToken.WaitHandle],
            ProcessExitTimeout);
        cancellationToken.ThrowIfCancellationRequested();
        Assert.NotEqual(WaitHandle.WaitTimeout, signaled);
        if (signaled == 1)
        {
            Assert.Fail($"Shell returned {await shell} before the started process signaled that it was running.");
        }

        using Process process = fixture.FindStartedProcess();
        try
        {
            Task elapsed = await Task.WhenAny(
                shell,
                Task.Delay(TimeSpan.FromMilliseconds(2 * ShortShellTimeout), cancellationToken));
            cancellationToken.ThrowIfCancellationRequested();
            Assert.NotSame(shell, elapsed);
            Assert.False(shell.IsCompleted);

            fixture.Release.Set();
            int result = await shell.WaitAsync(TimeSpan.FromMilliseconds(ProcessExitTimeout), TestContext.Current.CancellationToken);

            Assert.Equal(0, result);
            Assert.True(process.HasExited);
            Assert.True(fixture.Completed.WaitOne(0));
            Assert.Equal(ShellExitCodeBase + (int)AppWinStyle.Hide, process.ExitCode);
        }
        finally
        {
            EndOwnedProcess(process);
        }
    }

    // Shell that waits for a process still running when the timeout elapses returns, only after waiting, the id of
    // that process and leaves it running with the requested window style.
    [Fact]
    public void Shell_WaitTimesOut_ReturnsRunningProcessId()
    {
        using ShellFixture fixture = new();
        Stopwatch stopwatch = Stopwatch.StartNew();
        int processId = Interaction.Shell(fixture.CommandLine, AppWinStyle.Hide, Wait: true, Timeout: ShortShellTimeout);
        stopwatch.Stop();
        using Process process = fixture.GetRunningProcess(processId);

        // The lower bound leaves room for system timer granularity while still detecting a call that does not wait.
        // The generous upper bound tolerates slow machines while still detecting a call that ignores the timeout,
        // and stays well below the fixture process's one-minute limit.
        Assert.InRange(stopwatch.ElapsedMilliseconds, 500, 20_000);
        Assert.False(fixture.Completed.WaitOne(0));
        Assert.Equal(ShellExitCodeBase + (int)AppWinStyle.Hide, fixture.ReleaseAndGetExitCode(process));
    }

    [Fact]
    public void Shell_ArgumentNullException()
    {
        // Exception.ToString() called to verify message is constructed successfully.
        _ = Assert.Throws<ArgumentNullException>(() => Interaction.Shell(null)).ToString();
    }

    // Window styles outside the supported 0-9 range are rejected before any process is started. A missing path is
    // used so that a broken range check surfaces as a different exception instead of launching a process.
    [Theory]
    [InlineData(-1)]
    [InlineData(10)]
    public void Shell_InvalidStyle_ThrowsArgumentException(int style)
    {
        string path = Path.Join(Path.GetTempPath(), GetUniqueName());
        // Exception.ToString() called to verify message is constructed successfully.
        _ = Assert.Throws<ArgumentException>(() => Interaction.Shell(path, (AppWinStyle)style)).ToString();
    }

    // An empty command line cannot be started and is reported as a missing file.
    [Fact]
    public void Shell_EmptyPath_ThrowsFileNotFoundException()
    {
        // Exception.ToString() called to verify message is constructed successfully.
        _ = Assert.Throws<FileNotFoundException>(() => Interaction.Shell(string.Empty, AppWinStyle.Hide)).ToString();
    }

    [Fact]
    public void Shell_FileNotFoundException()
    {
        string path = Path.Join(Path.GetTempPath(), GetUniqueName());
        // Exception.ToString() called to verify message is constructed successfully.
        _ = Assert.Throws<FileNotFoundException>(() => Interaction.Shell(path)).ToString();
    }

    // Windows denies access when asked to run a directory. Shell reports that as an IOException (the Visual Basic
    // "Permission denied" error) rather than as a missing file.
    [Fact]
    public void Shell_AccessDenied_ThrowsIOException()
    {
        string directory = Path.Join(Path.GetTempPath(), $"{GetUniqueName()}.exe");
        Directory.CreateDirectory(directory);
        try
        {
            IOException exception = Assert.Throws<IOException>(() => Interaction.Shell($"\"{directory}\"", AppWinStyle.Hide));
            _ = exception.ToString();
        }
        finally
        {
            Directory.Delete(directory);
        }
    }

    private const int ShellExitCodeBase = 100;
    private const int ShortShellTimeout = 1_000;
    private const int ProcessExitTimeout = 60_000;

    private static readonly string s_exePath = TestHelpers.GetExePath("VisualBasicRuntimeTest");

    // Terminates a process already confirmed to be the one started for a test, if it is still running.
    private static void EndOwnedProcess(Process process)
    {
        if (process.HasExited)
        {
            return;
        }

        try
        {
            process.Kill();
        }
        catch (InvalidOperationException)
        {
        }

        process.WaitForExit(ProcessExitTimeout);
    }

    // Owns the named events that gate the VisualBasicRuntimeTest "Interaction.Shell" mode. The started process
    // creates an event named after its own process id, sets Started, waits for Release, sets Completed and exits
    // with ShellExitCodeBase plus the window style it was started with.
    private sealed class ShellFixture : IDisposable
    {
        // The child apphost uses its architecture-specific variable ahead of DOTNET_ROOT when one is set.
        private static readonly string[] s_dotNetRootVariables =
        [
            "DOTNET_ROOT",
            $"DOTNET_ROOT_{RuntimeInformation.ProcessArchitecture.ToString().ToUpperInvariant()}"
        ];

        private readonly string _eventName = $@"Local\{GetUniqueName()}";
        private readonly string[] _previousDotNetRoots = Array.ConvertAll(s_dotNetRootVariables, Environment.GetEnvironmentVariable);

        public ShellFixture()
        {
            // The shared framework directory is <root>\shared\Microsoft.NETCore.App\<version>.
            string dotNetRoot = Path.GetFullPath(Path.Join(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", ".."));
            Assert.True(
                Directory.Exists(Path.Join(dotNetRoot, "host", "fxr")),
                $"{dotNetRoot} is not a .NET installation root.");

            Started = new EventWaitHandle(initialState: false, EventResetMode.ManualReset, $"{_eventName}.Started");
            Release = new EventWaitHandle(initialState: false, EventResetMode.ManualReset, $"{_eventName}.Release");
            Completed = new EventWaitHandle(initialState: false, EventResetMode.ManualReset, $"{_eventName}.Completed");
            CommandLine = $"\"{s_exePath}\" Interaction.Shell {_eventName}";

            // Shell starts the fixture with this process's environment, so point it at the .NET installation that runs
            // this test, as TestHelpers.StartProcess does for the other launched test processes. Dispose restores the
            // previous values.
            foreach (string variable in s_dotNetRootVariables)
            {
                Environment.SetEnvironmentVariable(variable, dotNetRoot);
            }
        }

        public EventWaitHandle Started { get; }

        public EventWaitHandle Release { get; }

        public EventWaitHandle Completed { get; }

        public string CommandLine { get; }

        // Confirms that the returned id belongs to the process started for this fixture. That process cannot exit
        // before Release is set (or its one-minute limit elapses), and only a confirmed process is ever terminated
        // by cleanup.
        public Process GetRunningProcess(int processId)
        {
            Assert.NotEqual(0, processId);
            Assert.True(Started.WaitOne(ProcessExitTimeout));
            Process process = OpenIfOwned(Process.GetProcessById(processId));
            Assert.NotNull(process);
            return process;
        }

        // Finds the process started for this fixture when Shell does not return its id. Call only after Started
        // has been observed.
        public Process FindStartedProcess()
        {
            Assert.True(Started.WaitOne(0));
            Process owned = null;
            foreach (Process candidate in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(s_exePath)))
            {
                if (owned is null)
                {
                    owned = OpenIfOwned(candidate);
                }
                else
                {
                    candidate.Dispose();
                }
            }

            Assert.NotNull(owned);
            return owned;
        }

        public int ReleaseAndGetExitCode(Process process)
        {
            try
            {
                Release.Set();
                Assert.True(process.WaitForExit(ProcessExitTimeout));
                Assert.True(Completed.WaitOne(0));
                return process.ExitCode;
            }
            finally
            {
                EndOwnedProcess(process);
            }
        }

        // Setting Release lets any fixture process that is still waiting exit on its own.
        public void Dispose()
        {
            for (int i = 0; i < s_dotNetRootVariables.Length; i++)
            {
                Environment.SetEnvironmentVariable(s_dotNetRootVariables[i], _previousDotNetRoots[i]);
            }

            Release.Set();
            Started.Dispose();
            Release.Dispose();
            Completed.Dispose();
        }

        // Takes a handle to the process before checking for the identity event that only the live process started
        // for this fixture holds open. A recycled process id therefore can never be mistaken for that process.
        private Process OpenIfOwned(Process process)
        {
            try
            {
                _ = process.SafeHandle;
                if (EventWaitHandle.TryOpenExisting($"{_eventName}.Process.{process.Id}", out EventWaitHandle identity))
                {
                    identity.Dispose();
                    return process;
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
            {
            }

            process.Dispose();
            return null;
        }
    }

    private static Process StartTestProcess(string arguments)
    {
        ProcessStartInfo startInfo = new() { FileName = s_exePath, Arguments = arguments };
        return TestHelpers.StartProcess(startInfo);
    }

    private static void EndProcess(Process process)
    {
        TestHelpers.EndProcess(process, 1000);
    }

    private static string GetUniqueName() => Guid.NewGuid().ToString("D");
}
