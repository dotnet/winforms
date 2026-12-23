// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.ComponentModel;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms.Design.Behavior;
using Moq;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Tests the order and enabled state of adorners managed by a behavior service.
/// </summary>
public class BehaviorServiceAdornerOrderTests
{
    [WinFormsFact]
    public void Adorners_AddRangeAppendsAndAssociatesInSourceOrder()
    {
        // Both range overloads append in source order without losing the destination service association.
        ISite site = Mock.Of<ISite>();
        using DesignerFrame frame = new(site);
        using BehaviorService service = new(site, frame);
        Adorner first = new();
        Adorner second = new();
        Adorner third = new();
        Adorner fourth = new();
        Adorner fifth = new();
        BehaviorServiceAdornerCollection source = new([fourth, fifth]);

        Assert.Equal(0, service.Adorners.Add(first));
        service.Adorners.AddRange(second, third);
        service.Adorners.AddRange(source);

        Adorner[] expected = [first, second, third, fourth, fifth];
        Assert.Equal(expected, service.Adorners.Cast<Adorner>());
        Assert.All(expected, adorner => Assert.Same(service, adorner.BehaviorService));
        Assert.Equal(new[] { fourth, fifth }, source.Cast<Adorner>());
    }

    [WinFormsFact]
    public void Adorners_PaintInCollectionOrderAndHitTestFromTop()
    {
        // Inserting and removing adorners changes traversal; disabled adorners participate in neither pass.
        ISite site = Mock.Of<ISite>();
        using DesignerFrame frame = new(site);
        using BehaviorService service = new(site, frame);
        List<Adorner> paintOrder = [];
        List<Adorner> hitOrder = [];
        Adorner bottom = new();
        Adorner middle = new();
        Adorner top = new();
        bottom.Glyphs.Add(new RecordingGlyph(bottom, paintOrder, hitOrder, hits: true));
        middle.Glyphs.Add(new RecordingGlyph(middle, paintOrder, hitOrder, hits: false));
        top.Glyphs.Add(new RecordingGlyph(top, paintOrder, hitOrder, hits: true));
        using Bitmap bitmap = new(1, 1);
        using Graphics graphics = Graphics.FromImage(bitmap);
        using PaintEventArgs paintArgs = new(graphics, new Rectangle(0, 0, bitmap.Width, bitmap.Height));
        // Invoke dispatch without creating an overlay HWND or injecting native input.
        var paint = GetDispatch<Action<PaintEventArgs>>(service, "PropagatePaint");
        var hitTest = GetDispatch<Func<Point, bool>>(service, "PropagateHitTest");

        service.Adorners.Add(bottom);
        service.Adorners.Add(top);
        AssertTraversal([bottom, top], [top], passesThrough: false);

        service.Adorners.Insert(1, middle);
        AssertTraversal([bottom, middle, top], [top], passesThrough: false);

        top.Enabled = false;
        AssertTraversal([bottom, middle], [middle, bottom], passesThrough: false);

        service.Adorners.Remove(bottom);
        Assert.Same(service, bottom.BehaviorService);
        AssertTraversal([middle], [middle], passesThrough: true);

        top.Enabled = true;
        AssertTraversal([middle, top], [top], passesThrough: false);

        void AssertTraversal(Adorner[] expectedPaint, Adorner[] expectedHits, bool passesThrough)
        {
            paintOrder.Clear();
            hitOrder.Clear();
            paint(paintArgs);
            Assert.Equal(expectedPaint, paintOrder);
            Assert.Equal(passesThrough, hitTest(Point.Empty));
            Assert.Equal(expectedHits, hitOrder);
        }
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Adorners_InsertOrReplaceAssociatesServiceAndEnabledChangesInvalidate(bool replace)
    {
        // A newly placed adorner refreshes the frame when its enabled state changes, but not on a repeated value.
        ISite site = Mock.Of<ISite>();
        using DesignerFrame frame = new(site) { Visible = false };
        using BehaviorService service = new(site, frame);
        _ = frame.Handle;
        int invalidations = 0;
        frame.Invalidated += (_, _) => invalidations++;
        Adorner adorner = new();
        Assert.True(adorner.Enabled);
        Assert.Null(adorner.BehaviorService);

        if (replace)
        {
            service.Adorners.Add(new Adorner());
            service.Adorners[0] = adorner;
        }
        else
        {
            service.Adorners.Insert(0, adorner);
        }

        Assert.Same(adorner, service.Adorners[0]);
        Assert.Same(service, adorner.BehaviorService);
        int beforeDisable = invalidations;
        adorner.Enabled = false;
        Assert.False(adorner.Enabled);
        Assert.True(invalidations > beforeDisable);

        int afterDisable = invalidations;
        adorner.Enabled = false;
        Assert.Equal(afterDisable, invalidations);

        adorner.Enabled = true;
        Assert.True(adorner.Enabled);
        Assert.True(invalidations > afterDisable);
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Adorners_InsertOrReplaceInStandaloneCollectionPreservesAssociation(bool replace)
    {
        // A standalone collection can reference a live adorner without detaching it from the designer.
        ISite site = Mock.Of<ISite>();
        using DesignerFrame frame = new(site);
        using BehaviorService service = new(site, frame);
        Adorner adorner = new();
        service.Adorners.Add(adorner);
        BehaviorServiceAdornerCollection standalone = new(Array.Empty<Adorner>());

        if (replace)
        {
            standalone.Add(new Adorner());
            standalone[0] = adorner;
        }
        else
        {
            standalone.Insert(0, adorner);
        }

        Assert.Same(adorner, standalone[0]);
        Assert.Same(service, adorner.BehaviorService);
    }

    [Fact]
    public void Adorners_IndexLookupAndOffsetCopyReflectCollectionEdits()
    {
        // Insertion, replacement, and removal preserve the order of the surviving entries.
        Adorner first = new();
        Adorner middle = new();
        Adorner last = new();
        Adorner replacement = new();
        Adorner sentinel = new();
        BehaviorServiceAdornerCollection adorners = new([middle]);
        adorners.Insert(0, first);
        Assert.Throws<ArgumentOutOfRangeException>("index", () => adorners[adorners.Count]);
        Assert.Throws<ArgumentOutOfRangeException>("index", () => adorners[adorners.Count] = replacement);
        adorners.Insert(adorners.Count, last);
        Assert.Equal(new[] { first, middle, last }, adorners.Cast<Adorner>());

        adorners[1] = replacement;
        adorners.Remove(first);

        Assert.Same(replacement, adorners[0]);
        Assert.True(adorners.Contains(last));
        Assert.Equal(1, adorners.IndexOf(last));
        Assert.False(adorners.Contains(middle));
        Assert.Equal(-1, adorners.IndexOf(first));
        Assert.Throws<ArgumentException>(() => adorners.Remove(first));

        Adorner[] destination = [sentinel, sentinel, sentinel, sentinel];
        adorners.CopyTo(destination, 1);
        Assert.Equal(new[] { sentinel, replacement, last, sentinel }, destination);
    }

    [WinFormsTheory]
    [InlineData(-1)]
    [InlineData(2)]
    public void Adorners_InvalidIndicesLeaveCollectionAndCandidateUnchanged(int invalidIndex)
    {
        // Out-of-range operations cannot replace a stored adorner or attach a rejected one.
        ISite site = Mock.Of<ISite>();
        using DesignerFrame frame = new(site);
        using BehaviorService service = new(site, frame);
        Adorner existing = new();
        Adorner candidate = new();
        BehaviorServiceAdornerCollection adorners = service.Adorners;
        adorners.Add(existing);

        Assert.Throws<ArgumentOutOfRangeException>("index", () => adorners[invalidIndex]);
        Assert.Throws<ArgumentOutOfRangeException>("index", () => adorners[invalidIndex] = candidate);
        Assert.Throws<ArgumentOutOfRangeException>("index", () => adorners.Insert(invalidIndex, candidate));
        Assert.Same(existing, Assert.Single(adorners.Cast<Adorner>()));
        Assert.Null(candidate.BehaviorService);
    }

    [Fact]
    public void Adorners_EnumeratorResetReplaysOrderAndRejectsInvalidCurrent()
    {
        // Typed and interface enumeration share a position, and reset returns to the pre-first state.
        Adorner first = new();
        Adorner second = new() { Enabled = false };
        BehaviorServiceAdornerCollection adorners = new([first, second]);
        var enumerator = adorners.GetEnumerator();
        IEnumerator untyped = enumerator;

        Assert.Throws<InvalidOperationException>(() => enumerator.Current);
        Assert.True(enumerator.MoveNext());
        Assert.Same(first, untyped.Current);
        Assert.True(untyped.MoveNext());
        Assert.Same(second, enumerator.Current);
        Assert.False(enumerator.MoveNext());
        Assert.Throws<InvalidOperationException>(() => untyped.Current);

        untyped.Reset();
        Assert.Throws<InvalidOperationException>(() => enumerator.Current);
        Assert.True(untyped.MoveNext());
        Assert.Same(first, enumerator.Current);
        enumerator.Reset();
        Assert.True(enumerator.MoveNext());
        Assert.Same(first, enumerator.Current);
        Assert.True(enumerator.MoveNext());
        Assert.Same(second, enumerator.Current);
        Assert.False(untyped.MoveNext());
    }

    [Fact]
    public void Adorners_EnumeratorRejectsMutationAndEmptyCollectionRemainsEmptyAfterReset()
    {
        // Reset cannot revive an enumerator after a collection edit; an empty pass stays empty after reset.
        BehaviorServiceAdornerCollection adorners = new(Array.Empty<Adorner>());
        var empty = adorners.GetEnumerator();
        Assert.False(empty.MoveNext());
        empty.Reset();
        Assert.False(empty.MoveNext());
        Assert.Throws<InvalidOperationException>(() => empty.Current);

        Adorner adorner = new();
        adorners.Add(adorner);
        var enumerator = adorners.GetEnumerator();
        Assert.True(enumerator.MoveNext());

        adorners.Remove(adorner);

        Assert.Throws<InvalidOperationException>(() => enumerator.MoveNext());
        Assert.Throws<InvalidOperationException>(enumerator.Reset);
    }

    private static T GetDispatch<T>(BehaviorService service, string methodName) where T : Delegate
    {
        var method = typeof(BehaviorService).GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        return method.CreateDelegate<T>(service);
    }

    /// <summary>
    ///  Records visits to its owning adorner and optionally reports a hit.
    /// </summary>
    private sealed class RecordingGlyph(
        Adorner owner,
        List<Adorner> paintOrder,
        List<Adorner> hitOrder,
        bool hits) : Glyph(null)
    {
        /// <inheritdoc/>
        public override Cursor? GetHitTest(Point p)
        {
            hitOrder.Add(owner);
            return hits ? Cursors.Default : null;
        }

        /// <inheritdoc/>
        public override void Paint(PaintEventArgs pe) => paintOrder.Add(owner);
    }
}
