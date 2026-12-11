// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace System.ComponentModel.Design.Tests;

/// <summary>
///  Verifies nested designer transaction state and open/close notifications on a real designer host.
/// </summary>
public class DesignerHostNestedTransactionTests
{
    [WinFormsFact]
    public void CreateTransaction_Nested_OpeningHandlersObserveNewTransactionAsCurrent()
    {
        // Each nested open raises Opening then Opened after the new transaction has become the current one.
        using DesignSurface surface = new();
        IDesignerHost host = CreateHost(surface);
        List<string> log = [];
        host.TransactionOpening += (sender, e) =>
        {
            Assert.Same(host, sender);
            log.Add($"Opening:{host.InTransaction}:{host.TransactionDescription}");
        };
        host.TransactionOpened += (sender, e) =>
        {
            Assert.Same(host, sender);
            log.Add($"Opened:{host.InTransaction}:{host.TransactionDescription}");
        };

        DesignerTransaction outer = host.CreateTransaction("Outer");
        DesignerTransaction inner = host.CreateTransaction("Inner");

        log.Should().Equal("Opening:True:Outer", "Opened:True:Outer", "Opening:True:Inner", "Opened:True:Inner");

        inner.Commit();
        outer.Commit();
        host.InTransaction.Should().BeFalse();
    }

    [WinFormsTheory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Close_Nested_HandlersObserveClosingStateAndLastTransaction(bool innerCommit, bool outerCommit)
    {
        // While a transaction closes, the host keeps reporting InTransaction and IsClosingTransaction, exposes
        // the remaining outer description, and flags only the outermost close as the last transaction. Each
        // close reports its own commit or cancel outcome, and the closing flag is cleared afterwards.
        using DesignSurface surface = new();
        IDesignerHost host = CreateHost(surface);
        IDesignerHostTransactionState state = Assert.IsAssignableFrom<IDesignerHostTransactionState>(host);
        DesignerTransaction outer = host.CreateTransaction("Outer");
        DesignerTransaction inner = host.CreateTransaction("Inner");
        List<string> log = [];
        host.TransactionClosing += (sender, e) => log.Add(Describe("Closing", sender, e));
        host.TransactionClosed += (sender, e) => log.Add(Describe("Closed", sender, e));

        Close(inner, innerCommit);

        log.Should().Equal(
            $"Closing:{innerCommit}:False:True:True:Outer",
            $"Closed:{innerCommit}:False:True:True:Outer");
        inner.Committed.Should().Be(innerCommit);
        inner.Canceled.Should().Be(!innerCommit);
        outer.Committed.Should().BeFalse();
        outer.Canceled.Should().BeFalse();
        host.InTransaction.Should().BeTrue();
        host.TransactionDescription.Should().Be("Outer");
        state.IsClosingTransaction.Should().BeFalse();

        log.Clear();
        Close(outer, outerCommit);

        log.Should().Equal(
            $"Closing:{outerCommit}:True:True:True:",
            $"Closed:{outerCommit}:True:True:True:");
        outer.Committed.Should().Be(outerCommit);
        outer.Canceled.Should().Be(!outerCommit);
        host.InTransaction.Should().BeFalse();
        host.TransactionDescription.Should().BeEmpty();
        state.IsClosingTransaction.Should().BeFalse();

        string Describe(string phase, object? sender, DesignerTransactionCloseEventArgs e)
        {
            Assert.Same(host, sender);
            return $"{phase}:{e.TransactionCommitted}:{e.LastTransaction}:{host.InTransaction}:{state.IsClosingTransaction}:{host.TransactionDescription}";
        }
    }

    [WinFormsTheory]
    [BoolData]
    public void Close_OuterBeforeInner_ThrowsWithoutRaisingEventsOrChangingHostState(bool commit)
    {
        // Closing an outer transaction while a nested one is still open is rejected before any close
        // notification, names both transactions, and leaves the nested transaction current and closable.
        using DesignSurface surface = new();
        IDesignerHost host = CreateHost(surface);
        IDesignerHostTransactionState state = Assert.IsAssignableFrom<IDesignerHostTransactionState>(host);
        DesignerTransaction outer = host.CreateTransaction("Outer");
        DesignerTransaction inner = host.CreateTransaction("Inner");
        List<string> log = [];
        host.TransactionClosing += (sender, e) => log.Add($"Closing:{e.TransactionCommitted}:{e.LastTransaction}");
        host.TransactionClosed += (sender, e) => log.Add($"Closed:{e.TransactionCommitted}:{e.LastTransaction}");

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => Close(outer, commit));

        exception.Message.Should().Contain(outer.Description).And.Contain(inner.Description);
        log.Should().BeEmpty();
        host.InTransaction.Should().BeTrue();
        host.TransactionDescription.Should().Be("Inner");
        state.IsClosingTransaction.Should().BeFalse();
        inner.Committed.Should().BeFalse();
        inner.Canceled.Should().BeFalse();

        Close(inner, commit);

        log.Should().Equal($"Closing:{commit}:False", $"Closed:{commit}:False");
        host.InTransaction.Should().BeTrue();
        host.TransactionDescription.Should().Be("Outer");
        state.IsClosingTransaction.Should().BeFalse();
    }

    [WinFormsTheory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Close_HandlerThrows_PopsTransactionAndClearsClosingState(bool commit, bool throwFromClosing)
    {
        // A failing close handler propagates its exception, but the host still removes the transaction and
        // clears its closing flag for both nested and last closes, so later transactions behave normally.
        using DesignSurface surface = new();
        IDesignerHost host = CreateHost(surface);
        IDesignerHostTransactionState state = Assert.IsAssignableFrom<IDesignerHostTransactionState>(host);
        DesignerTransaction outer = host.CreateTransaction("Outer");
        DesignerTransaction inner = host.CreateTransaction("Inner");
        List<string> log = [];
        DesignerTransactionCloseEventHandler closing = (sender, e) =>
        {
            log.Add($"Closing:{e.LastTransaction}");
            if (throwFromClosing)
            {
                throw new InvalidOperationException("Close handler failure");
            }
        };
        DesignerTransactionCloseEventHandler closed = (sender, e) =>
        {
            log.Add($"Closed:{e.LastTransaction}");
            throw new InvalidOperationException("Close handler failure");
        };
        host.TransactionClosing += closing;
        host.TransactionClosed += closed;
        string[] expectedNested = throwFromClosing ? ["Closing:False"] : ["Closing:False", "Closed:False"];
        string[] expectedLast = throwFromClosing ? ["Closing:True"] : ["Closing:True", "Closed:True"];

        Assert.Throws<InvalidOperationException>(() => Close(inner, commit)).Message.Should().Be("Close handler failure");

        log.Should().Equal(expectedNested);
        inner.Committed.Should().Be(commit);
        inner.Canceled.Should().Be(!commit);
        host.InTransaction.Should().BeTrue();
        host.TransactionDescription.Should().Be("Outer");
        state.IsClosingTransaction.Should().BeFalse();

        // Closing again is a no-op because the failed close already completed.
        log.Clear();
        Close(inner, commit);
        log.Should().BeEmpty();

        Assert.Throws<InvalidOperationException>(() => Close(outer, commit)).Message.Should().Be("Close handler failure");

        log.Should().Equal(expectedLast);
        outer.Committed.Should().Be(commit);
        outer.Canceled.Should().Be(!commit);
        host.InTransaction.Should().BeFalse();
        host.TransactionDescription.Should().BeEmpty();
        state.IsClosingTransaction.Should().BeFalse();

        host.TransactionClosing -= closing;
        host.TransactionClosed -= closed;
        DesignerTransaction next = host.CreateTransaction("Next");
        host.TransactionDescription.Should().Be("Next");
        Close(next, commit);
        host.InTransaction.Should().BeFalse();
    }

    [WinFormsFact]
    public void Dispose_NestedTransactions_CancelsOpenTransactionsInnerFirst()
    {
        // Disposing nested transactions cancels each still-open one from the inside out, flagging only the
        // outermost as last, while disposing an already committed transaction raises nothing.
        using DesignSurface surface = new();
        IDesignerHost host = CreateHost(surface);
        List<string> log = [];
        host.TransactionClosing += (sender, e) => log.Add($"Closing:{host.TransactionDescription}:{e.TransactionCommitted}:{e.LastTransaction}");
        host.TransactionClosed += (sender, e) => log.Add($"Closed:{host.TransactionDescription}:{e.TransactionCommitted}:{e.LastTransaction}");

        DesignerTransaction outer = host.CreateTransaction("Outer");
        DesignerTransaction middle = host.CreateTransaction("Middle");
        DesignerTransaction inner = host.CreateTransaction("Inner");

        inner.Commit();
        ((IDisposable)inner).Dispose();
        ((IDisposable)middle).Dispose();
        ((IDisposable)outer).Dispose();

        log.Should().Equal(
            "Closing:Middle:True:False",
            "Closed:Middle:True:False",
            "Closing:Outer:False:False",
            "Closed:Outer:False:False",
            "Closing::False:True",
            "Closed::False:True");
        inner.Committed.Should().BeTrue();
        inner.Canceled.Should().BeFalse();
        middle.Canceled.Should().BeTrue();
        outer.Canceled.Should().BeTrue();
        host.InTransaction.Should().BeFalse();
    }

    private static IDesignerHost CreateHost(DesignSurface surface)
    {
        IDesignerHost host = Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
        host.CreateComponent(typeof(RootComponent), "root");
        host.RootComponent.Should().BeOfType<RootComponent>();
        host.InTransaction.Should().BeFalse();
        return host;
    }

    private static void Close(DesignerTransaction transaction, bool commit)
    {
        if (commit)
        {
            transaction.Commit();
        }
        else
        {
            transaction.Cancel();
        }
    }

    /// <summary>
    ///  Provides a nonvisual root so the host never activates visual designer services or the clipboard.
    /// </summary>
    [Designer(typeof(RootDesigner), typeof(IRootDesigner))]
    private sealed class RootComponent : Component;

    private sealed class RootDesigner : ComponentDesigner, IRootDesigner
    {
        public ViewTechnology[] SupportedTechnologies => [ViewTechnology.Default];

        public object GetView(ViewTechnology technology) => throw new NotSupportedException();
    }
}
