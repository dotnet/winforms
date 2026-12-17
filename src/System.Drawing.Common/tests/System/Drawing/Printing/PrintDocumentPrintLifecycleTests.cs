// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.Drawing.Printing.Tests;

/// <summary>
///  Verifies how <see cref="PrintDocument.Print"/> ends a print job that is canceled or fails before any
///  printer device is used.
/// </summary>
/// <remarks>
///  <para>
///   Every test uses <see cref="FailClosedPrintController"/>, which never calls the base controller
///   methods that create a printer DEVMODE handle. If the product ever stopped honoring a cancellation
///   and entered the page loop, the document's QueryPageSettings handler throws, so the test fails without
///   reaching a printer. The document also uses explicit page settings, so page bounds never come from the
///   printer either.
///  </para>
/// </remarks>
public class PrintDocumentPrintLifecycleTests
{
    private const string BeginPrint = "Document.BeginPrint";
    private const string EndPrint = "Document.EndPrint";
    private const string QueryPageSettings = "Document.QueryPageSettings";
    private const string StartPrint = "Controller.OnStartPrint";
    private const string StartPage = "Controller.OnStartPage";
    private const string ControllerEndPrint = "Controller.OnEndPrint";

    public static TheoryData<bool, bool, PrintAction> BeginPrintCanceled_TestData() => new()
    {
        { false, false, PrintAction.PrintToPrinter },
        { false, true, PrintAction.PrintToFile },
        { true, false, PrintAction.PrintToPreview },
        { true, true, PrintAction.PrintToPreview }
    };

    // Scenario: a BeginPrint handler cancels the job. The document must still raise EndPrint with the
    // same canceled arguments, but the controller is never started or ended and no page is queried or
    // printed. The arguments report the action chosen from the controller's preview mode first and the
    // printer's print-to-file setting second.
    [Theory]
    [MemberData(nameof(BeginPrintCanceled_TestData))]
    public void Print_BeginPrintCanceled_RaisesEndPrintWithoutStartingController(
        bool isPreview,
        bool printToFile,
        PrintAction expectedAction)
    {
        PrintRecorder recorder = new();
        FailClosedPrintController controller = new(recorder) { PreviewMode = isPreview };
        using PrintDocument document = recorder.CreateDocument(controller);
        document.PrinterSettings.PrintToFile = printToFile;
        recorder.BeginPrintAction = e => e.Cancel = true;

        document.Print();

        recorder.Hooks.Should().Equal(BeginPrint, EndPrint);
        recorder.DocumentPrintEvents.Should().HaveCount(2);
        PrintEventArgs printEvent = recorder.DocumentPrintEvents[0];
        recorder.DocumentPrintEvents[1].Should().BeSameAs(printEvent);
        printEvent.Cancel.Should().BeTrue();
        printEvent.PrintAction.Should().Be(expectedAction);
        recorder.CancelSeenAtEndPrint.Should().Equal(true);
        controller.PrintEvents.Should().BeEmpty();
    }

    // Scenario: the controller cancels the job while starting it. The document's EndPrint is raised first
    // and the controller's OnEndPrint second, both with the same canceled arguments, and the page loop
    // is never entered.
    [Fact]
    public void Print_ControllerStartPrintCanceled_EndsDocumentThenController()
    {
        PrintRecorder recorder = new();
        FailClosedPrintController controller = new(recorder) { CancelOnStartPrint = true };
        using PrintDocument document = recorder.CreateDocument(controller);

        document.Print();

        recorder.Hooks.Should().Equal(BeginPrint, StartPrint, EndPrint, ControllerEndPrint);
        PrintEventArgs printEvent = recorder.DocumentPrintEvents[0];
        printEvent.Cancel.Should().BeTrue();
        printEvent.PrintAction.Should().Be(PrintAction.PrintToPrinter);
        recorder.DocumentPrintEvents.Should().HaveCount(2).And.OnlyContain(e => ReferenceEquals(e, printEvent));
        controller.PrintEvents.Should().HaveCount(2).And.OnlyContain(e => ReferenceEquals(e, printEvent));
        recorder.CancelSeenAtEndPrint.Should().Equal(true);
        controller.CancelSeenAtStartPrint.Should().Equal(false);
        controller.CancelSeenAtEndPrint.Should().Equal(true);
    }

    // Scenario: an exception thrown by a BeginPrint handler escapes Print unchanged. Nothing else runs:
    // no EndPrint is raised and the controller is never started or ended.
    [Fact]
    public void Print_BeginPrintThrows_PropagatesWithoutEndPrintOrController()
    {
        PrintRecorder recorder = new();
        FailClosedPrintController controller = new(recorder);
        using PrintDocument document = recorder.CreateDocument(controller);
        InvalidOperationException failure = new("BeginPrint failed.");
        recorder.BeginPrintAction = _ => throw failure;

        Action print = document.Print;

        print.Should().Throw<InvalidOperationException>().Which.Should().BeSameAs(failure);
        recorder.Hooks.Should().Equal(BeginPrint);
        controller.PrintEvents.Should().BeEmpty();
    }

    // Scenario: an exception thrown while the controller starts the job escapes Print unchanged. The job
    // is abandoned before the page loop, and neither the document's EndPrint nor the controller's
    // OnEndPrint runs because the start step is not protected by a finally block.
    [Fact]
    public void Print_ControllerStartPrintThrows_PropagatesWithoutEndPrint()
    {
        PrintRecorder recorder = new();
        InvalidOperationException failure = new("OnStartPrint failed.");
        FailClosedPrintController controller = new(recorder) { StartPrintException = failure };
        using PrintDocument document = recorder.CreateDocument(controller);

        Action print = document.Print;

        print.Should().Throw<InvalidOperationException>().Which.Should().BeSameAs(failure);
        recorder.Hooks.Should().Equal(BeginPrint, StartPrint);
        recorder.DocumentPrintEvents.Should().ContainSingle();
        controller.PrintEvents.Should().ContainSingle()
            .Which.Should().BeSameAs(recorder.DocumentPrintEvents[0]);
        controller.CancelSeenAtStartPrint.Should().Equal(false);
    }

    // Scenario: after BeginPrint cancels the job, an exception thrown by the EndPrint handler escapes
    // Print unchanged, and the controller is still never started or ended.
    [Fact]
    public void Print_EndPrintThrowsAfterBeginPrintCanceled_PropagatesWithoutController()
    {
        PrintRecorder recorder = new();
        FailClosedPrintController controller = new(recorder);
        using PrintDocument document = recorder.CreateDocument(controller);
        InvalidOperationException failure = new("EndPrint failed.");
        recorder.BeginPrintAction = e => e.Cancel = true;
        recorder.EndPrintAction = _ => throw failure;

        Action print = document.Print;

        print.Should().Throw<InvalidOperationException>().Which.Should().BeSameAs(failure);
        recorder.Hooks.Should().Equal(BeginPrint, EndPrint);
        controller.PrintEvents.Should().BeEmpty();
    }

    // Scenario: a document whose job was canceled can be printed again. Each call starts a fresh
    // lifecycle with new, initially uncanceled arguments, so the previous cancellation does not leak.
    [Fact]
    public void Print_CalledAgainAfterCancellation_StartsFreshLifecycle()
    {
        PrintRecorder recorder = new();
        FailClosedPrintController controller = new(recorder) { CancelOnStartPrint = true };
        using PrintDocument document = recorder.CreateDocument(controller);
        recorder.BeginPrintAction = e => e.Cancel = true;

        document.Print();

        recorder.BeginPrintAction = null;
        document.Print();

        recorder.Hooks.Should().Equal(
            BeginPrint, EndPrint,
            BeginPrint, StartPrint, EndPrint, ControllerEndPrint);
        recorder.CancelSeenAtBeginPrint.Should().Equal(false, false);
        recorder.DocumentPrintEvents[2].Should().NotBeSameAs(recorder.DocumentPrintEvents[0]);
        PrintEventArgs secondPrintEvent = recorder.DocumentPrintEvents[2];
        controller.PrintEvents.Should().HaveCount(2).And.OnlyContain(e => ReferenceEquals(e, secondPrintEvent));
        controller.CancelSeenAtStartPrint.Should().Equal(false);
        recorder.CancelSeenAtEndPrint.Should().Equal(true, true);
    }

    /// <summary>
    ///  Records the document events raised during <see cref="PrintDocument.Print"/>, in order.
    /// </summary>
    private sealed class PrintRecorder
    {
        public List<string> Hooks { get; } = [];

        public List<PrintEventArgs> DocumentPrintEvents { get; } = [];

        public List<bool> CancelSeenAtBeginPrint { get; } = [];

        public List<bool> CancelSeenAtEndPrint { get; } = [];

        public Action<PrintEventArgs>? BeginPrintAction { get; set; }

        public Action<PrintEventArgs>? EndPrintAction { get; set; }

        public PrintDocument CreateDocument(PrintController controller)
        {
            PrintDocument document = new() { PrintController = controller };

            // Explicit paper size and orientation keep page bounds managed, so even a page loop that builds
            // its page event before raising QueryPageSettings never reads them from the printer.
            document.DefaultPageSettings.PaperSize = new PaperSize("Test", width: 850, height: 1100);
            document.DefaultPageSettings.Landscape = false;

            document.BeginPrint += (sender, e) =>
            {
                Hooks.Add(BeginPrint);
                DocumentPrintEvents.Add(e);
                CancelSeenAtBeginPrint.Add(e.Cancel);
                BeginPrintAction?.Invoke(e);
            };

            document.EndPrint += (sender, e) =>
            {
                Hooks.Add(EndPrint);
                DocumentPrintEvents.Add(e);
                CancelSeenAtEndPrint.Add(e.Cancel);
                EndPrintAction?.Invoke(e);
            };

            // Fail closed: if the page loop is ever entered, throw before page bounds are read from the
            // printer. Throwing, rather than canceling, also stops a loop that ignores cancellation.
            document.QueryPageSettings += (sender, e) =>
            {
                Hooks.Add(QueryPageSettings);

                throw new InvalidOperationException("The page loop must not be reached.");
            };

            return document;
        }
    }

    /// <summary>
    ///  A print controller that records its hooks and never touches a printer device.
    /// </summary>
    /// <remarks>
    ///  <para>
    ///   The base <see cref="PrintController.OnStartPrint(PrintDocument, PrintEventArgs)"/> creates a DEVMODE
    ///   handle for the configured printer, so it is intentionally never called. Starting a page throws as a
    ///   second guard so that reaching the page loop can never produce output.
    ///  </para>
    /// </remarks>
    private sealed class FailClosedPrintController(PrintRecorder recorder) : PrintController
    {
        public bool PreviewMode { get; init; }

        public bool CancelOnStartPrint { get; init; }

        public Exception? StartPrintException { get; init; }

        public List<PrintEventArgs> PrintEvents { get; } = [];

        public List<bool> CancelSeenAtStartPrint { get; } = [];

        public List<bool> CancelSeenAtEndPrint { get; } = [];

        public override bool IsPreview => PreviewMode;

        public override void OnStartPrint(PrintDocument document, PrintEventArgs e)
        {
            recorder.Hooks.Add(StartPrint);
            PrintEvents.Add(e);
            CancelSeenAtStartPrint.Add(e.Cancel);
            if (StartPrintException is not null)
            {
                throw StartPrintException;
            }

            if (CancelOnStartPrint)
            {
                e.Cancel = true;
            }
        }

        public override Graphics? OnStartPage(PrintDocument document, PrintPageEventArgs e)
        {
            recorder.Hooks.Add(StartPage);

            throw new InvalidOperationException("The page loop must not be reached.");
        }

        public override void OnEndPrint(PrintDocument document, PrintEventArgs e)
        {
            recorder.Hooks.Add(ControllerEndPrint);
            PrintEvents.Add(e);
            CancelSeenAtEndPrint.Add(e.Cancel);
        }
    }
}
