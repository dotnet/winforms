// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable enable

namespace Microsoft.VisualBasic.Logging.Tests;

/// <summary>
///  Verifies the events <see cref="Log"/> emits by using an in-memory listener instead of a log file.
/// </summary>
public class LogInMemoryTests
{
    [Fact]
    public void WriteOverloads_ForwardSeverityIdAndMessage()
    {
        // Each overload forwards the matching severity, event ID, and message to the listener.
        using InMemoryLog log = new();
        ArgumentException exception = new("Invalid argument.");

        log.WriteEntry("Default entry");
        log.WriteEntry("Warning entry", severity: TraceEventType.Warning);
        log.WriteEntry("Explicit entry", severity: TraceEventType.Error, id: 3);
        log.WriteException(exception);
        log.WriteException(exception, severity: TraceEventType.Warning, additionalInfo: "Request rejected.");
        log.WriteException(exception, severity: TraceEventType.Warning, additionalInfo: "Retry required.", id: 6);

        Assert.Equal<(TraceEventType Severity, int Id, string? Message)>(
            [
                (TraceEventType.Information, 0, "Default entry"),
                (TraceEventType.Warning, 1, "Warning entry"),
                (TraceEventType.Error, 3, "Explicit entry"),
                (TraceEventType.Error, 2, "Invalid argument."),
                (TraceEventType.Warning, 1, "Invalid argument. Request rejected."),
                (TraceEventType.Warning, 6, "Invalid argument. Retry required."),
            ],
            log.Listener.Events);
    }

    [Theory]
    [InlineData(TraceEventType.Information, 0)]
    [InlineData(TraceEventType.Warning, 1)]
    [InlineData(TraceEventType.Error, 2)]
    [InlineData(TraceEventType.Critical, 3)]
    [InlineData(TraceEventType.Start, 4)]
    [InlineData(TraceEventType.Stop, 5)]
    [InlineData(TraceEventType.Suspend, 6)]
    [InlineData(TraceEventType.Resume, 7)]
    [InlineData(TraceEventType.Verbose, 8)]
    [InlineData(TraceEventType.Transfer, 9)]
    [InlineData(TraceEventType.Information | TraceEventType.Warning, 0)]
    public void WriteEntry_UsesDefaultIdForSeverity(TraceEventType severity, int expectedId)
    {
        // Known severities use their predefined IDs; an unmapped severity uses zero.
        using InMemoryLog log = new();

        log.WriteEntry("Entry", severity);

        Assert.Equal((severity, expectedId, "Entry"), Assert.Single(log.Listener.Events));
    }

    [Fact]
    public void WriteEntry_NullMessageWritesEmptyString()
    {
        // A null entry is emitted with an empty message rather than skipped.
        using InMemoryLog log = new();

        log.WriteEntry(null!, TraceEventType.Verbose, id: -1);

        Assert.Equal((TraceEventType.Verbose, -1, string.Empty), Assert.Single(log.Listener.Events));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void WriteException_OmitsBlankAdditionalInfo(string? additionalInfo)
    {
        // Null and empty additional text leave the exception message unchanged, without a trailing space.
        using InMemoryLog log = new();
        InvalidOperationException exception = new("Operation failed.");

        log.WriteException(exception, TraceEventType.Critical, additionalInfo!);

        Assert.Equal((TraceEventType.Critical, 3, "Operation failed."), Assert.Single(log.Listener.Events));
    }

    [Fact]
    public void WriteException_NullExceptionThrowsWithoutWriting()
    {
        // Each overload rejects a null exception before emitting an event.
        using InMemoryLog log = new();

        Assert.Throws<ArgumentNullException>("ex", () => log.WriteException(null!));
        Assert.Throws<ArgumentNullException>("ex", () => log.WriteException(null!, TraceEventType.Warning, "Details"));
        Assert.Throws<ArgumentNullException>("ex", () => log.WriteException(null!, TraceEventType.Warning, "Details", id: 6));
        Assert.Empty(log.Listener.Events);
    }

    [Fact]
    public void DefaultFileLogWriter_ReturnsNullWhenListenerIsMissing()
    {
        // An unrelated listener does not satisfy the lookup for the default file writer.
        using InMemoryLog log = new();

        Assert.Null(log.DefaultFileLogWriter);
    }

    [Fact]
    public void DefaultFileLogWriter_ThrowsWhenNamedListenerHasWrongType()
    {
        // A listener named FileLog must also have the expected file listener type.
        using InMemoryLog log = new();
        log.Listener.Name = "FileLog";

        Assert.Throws<InvalidCastException>(() => _ = log.DefaultFileLogWriter);
    }

    /// <summary>
    ///  Provides a per-test log that never constructs a file listener.
    /// </summary>
    private sealed class InMemoryLog : Log, IDisposable
    {
        private readonly TraceListener[] _originalListeners;
        private readonly SourceLevels _originalLevel;

        public InMemoryLog() : base(nameof(InMemoryLog))
        {
            _originalListeners = [.. TraceSource.Listeners.Cast<TraceListener>()];
            _originalLevel = TraceSource.Switch.Level;
            TraceSource.Listeners.Clear();
            TraceSource.Listeners.Add(Listener);
            TraceSource.Switch.Level = SourceLevels.All;
        }

        public RecordingTraceListener Listener { get; } = new();

        protected override void InitializeWithDefaultsSinceNoConfigExists()
        {
            // The base initializer constructs a listener that accesses the application's data path.
        }

        public void Dispose()
        {
            TraceSource.Listeners.Clear();
            TraceSource.Listeners.AddRange(_originalListeners);
            TraceSource.Switch.Level = _originalLevel;
            Listener.Dispose();
        }
    }

    /// <summary>
    ///  Records raw trace events without writing to disk or the debugger.
    /// </summary>
    private sealed class RecordingTraceListener : TraceListener
    {
        public List<(TraceEventType Severity, int Id, string? Message)> Events { get; } = [];

        /// <inheritdoc/>
        public override void TraceEvent(
            TraceEventCache? eventCache, string source, TraceEventType eventType, int id, string? message)
            => Events.Add((eventType, id, message));

        /// <inheritdoc/>
        public override void Write(string? message) => throw new NotSupportedException();

        /// <inheritdoc/>
        public override void WriteLine(string? message) => throw new NotSupportedException();
    }
}
