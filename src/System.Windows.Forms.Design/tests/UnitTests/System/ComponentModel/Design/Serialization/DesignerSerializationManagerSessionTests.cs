// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;

namespace System.ComponentModel.Design.Serialization.Tests;

/// <summary>
///  Tests the lifetime of serialization-session state and callbacks.
/// </summary>
public class DesignerSerializationManagerSessionTests
{
    [StaFact]
    public void CreateSession_CreatedCallback_CanPopulateSessionState()
    {
        // A newly created session is usable before its creation event returns.
        using ServiceContainer services = new();
        DesignerSerializationManager manager = new(services);
        IDesignerSerializationManager serializationManager = manager;
        object instance = new();
        object context = new();
        InvalidOperationException error = new("Serialization failed.");
        int createdCount = 0;
        manager.SessionCreated += (sender, e) =>
        {
            Assert.Same(manager, sender);
            Assert.Same(EventArgs.Empty, e);
            Assert.Null(serializationManager.Context.Current);
            Assert.Empty(manager.Errors);
            Assert.Null(serializationManager.GetInstance("item"));
            serializationManager.SetName(instance, "item");
            serializationManager.Context.Push(context);
            serializationManager.ReportError(error);
            createdCount++;
        };

        using IDisposable session = manager.CreateSession();

        Assert.Equal(1, createdCount);
        Assert.Same(instance, serializationManager.GetInstance("item"));
        Assert.Equal("item", serializationManager.GetName(instance));
        Assert.Same(context, serializationManager.Context.Current);
        Assert.Same(error, Assert.Single(manager.Errors));
    }

    [StaFact]
    public void CreateSession_NestedAttempt_PreservesActiveSession()
    {
        // Rejecting a nested session must not replace the outer session's state or events.
        using ServiceContainer services = new();
        DesignerSerializationManager manager = new(services);
        IDesignerSerializationManager serializationManager = manager;
        int createdCount = 0;
        int disposedCount = 0;
        int completedCount = 0;
        manager.SessionCreated += (_, _) => createdCount++;
        manager.SessionDisposed += (_, _) => disposedCount++;
        using (IDisposable session = manager.CreateSession())
        {
            serializationManager.SerializationComplete += (_, _) => completedCount++;
            object instance = new();
            object context = new();
            object error = new();
            serializationManager.SetName(instance, "item");
            ContextStack stack = serializationManager.Context;
            stack.Push(context);
            serializationManager.ReportError(error);
            IList errors = manager.Errors;

            Assert.Throws<InvalidOperationException>(manager.CreateSession);

            Assert.Equal(1, createdCount);
            Assert.Equal(0, disposedCount);
            Assert.Equal(0, completedCount);
            Assert.Same(instance, serializationManager.GetInstance("item"));
            Assert.Equal("item", serializationManager.GetName(instance));
            Assert.Same(stack, serializationManager.Context);
            Assert.Same(context, stack.Current);
            Assert.Same(errors, manager.Errors);
            Assert.Same(error, Assert.Single(errors));
        }

        Assert.Equal(1, disposedCount);
        Assert.Equal(1, completedCount);
    }

    [StaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Dispose_CallbackFailures_ClearSessionState(bool failDisposed, bool failComplete)
    {
        // Both completion callbacks see live state, and cleanup runs even when callbacks fail.
        using ServiceContainer services = new();
        DesignerSerializationManager manager = new(services);
        IDesignerSerializationManager serializationManager = manager;
        object instance = new();
        object context = new();
        object error = new();
        object resolved = new();
        InvalidOperationException disposedError = new("SessionDisposed failed.");
        InvalidOperationException completeError = new("SerializationComplete failed.");
        List<string> callbacks = [];
        int resolveCount = 0;
        IDisposable session = manager.CreateSession();
        ContextStack stack = serializationManager.Context;
        IList errors = manager.Errors;
        serializationManager.SetName(instance, "item");
        stack.Push(context);
        serializationManager.ReportError(error);
        serializationManager.ResolveName += (_, e) =>
        {
            resolveCount++;
            e.Value = resolved;
        };
        Assert.Same(resolved, serializationManager.GetInstance("resolved"));
        Assert.Equal(1, resolveCount);

        EventHandler disposed = (sender, e) =>
        {
            AssertLiveState(sender, e);
            callbacks.Add("disposed");
            if (failDisposed)
            {
                throw disposedError;
            }
        };
        manager.SessionDisposed += disposed;
        serializationManager.SerializationComplete += (sender, e) =>
        {
            AssertLiveState(sender, e);
            callbacks.Add("complete");
            if (failComplete)
            {
                throw completeError;
            }
        };

        try
        {
            if (failDisposed || failComplete)
            {
                Exception expected = failComplete ? completeError : disposedError;
                Assert.Same(expected, Assert.Throws<InvalidOperationException>(session.Dispose));
            }
            else
            {
                session.Dispose();
            }
        }
        finally
        {
            manager.SessionDisposed -= disposed;
        }

        Assert.Equal(["disposed", "complete"], callbacks);
        Assert.Equal(3, resolveCount);
        Assert.Throws<InvalidOperationException>(() => serializationManager.Context);
        Assert.Throws<InvalidOperationException>(() => manager.Errors);
        Assert.Throws<InvalidOperationException>(() => serializationManager.GetInstance("item"));
        Assert.Throws<InvalidOperationException>(() => serializationManager.GetName(instance));

        using (IDisposable nextSession = manager.CreateSession())
        {
            Assert.NotSame(stack, serializationManager.Context);
            Assert.Null(serializationManager.Context.Current);
            Assert.NotSame(errors, manager.Errors);
            Assert.Empty(manager.Errors);
            Assert.Null(serializationManager.GetInstance("item"));
            Assert.Null(serializationManager.GetInstance("resolved"));
            Assert.Equal(3, resolveCount);
            Assert.Null(serializationManager.GetName(instance));
            serializationManager.SetName(instance, "item");
            Assert.Same(instance, serializationManager.GetInstance("item"));
        }

        Assert.Equal(["disposed", "complete"], callbacks);

        void AssertLiveState(object? sender, EventArgs e)
        {
            Assert.Same(manager, sender);
            Assert.Same(EventArgs.Empty, e);
            Assert.Same(stack, serializationManager.Context);
            Assert.Same(context, stack.Current);
            Assert.Same(errors, manager.Errors);
            Assert.Same(error, Assert.Single(errors));
            Assert.Same(instance, serializationManager.GetInstance("item"));
            Assert.Equal("item", serializationManager.GetName(instance));
            Assert.Same(resolved, serializationManager.GetInstance("resolved"));
            Assert.Throws<InvalidOperationException>(manager.CreateSession);
        }
    }
}
