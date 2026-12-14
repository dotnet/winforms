// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Drawing;
using System.Reflection;

namespace System.Windows.Forms.Tests;

// NB: doesn't require thread affinity
public class CursorsTests
{
    public static IEnumerable<TheoryDataRow<Func<Cursor>>> Cursors_TestData()
    {
        // Identity function to avoid constant casting
        static Func<Cursor> I(Func<Cursor> factory) => factory;

        yield return new(I(() => Cursors.AppStarting));
        yield return new(I(() => Cursors.Arrow));
        yield return new(I(() => Cursors.Cross));
        yield return new(I(() => Cursors.Default));
        yield return new(I(() => Cursors.Hand));
        yield return new(I(() => Cursors.Help));
        yield return new(I(() => Cursors.HSplit));
        yield return new(I(() => Cursors.IBeam));
        yield return new(I(() => Cursors.No));
        yield return new(I(() => Cursors.NoMove2D));
        yield return new(I(() => Cursors.NoMoveHoriz));
        yield return new(I(() => Cursors.NoMoveVert));
        yield return new(I(() => Cursors.PanEast));
        yield return new(I(() => Cursors.PanNE));
        yield return new(I(() => Cursors.PanNorth));
        yield return new(I(() => Cursors.PanNW));
        yield return new(I(() => Cursors.PanSE));
        yield return new(I(() => Cursors.PanSouth));
        yield return new(I(() => Cursors.PanSW));
        yield return new(I(() => Cursors.PanWest));
        yield return new(I(() => Cursors.SizeAll));
        yield return new(I(() => Cursors.SizeNESW));
        yield return new(I(() => Cursors.SizeNS));
        yield return new(I(() => Cursors.SizeNWSE));
        yield return new(I(() => Cursors.SizeWE));
        yield return new(I(() => Cursors.UpArrow));
        yield return new(I(() => Cursors.VSplit));
        yield return new(I(() => Cursors.WaitCursor));
    }

    [Theory]
    [MemberData(nameof(Cursors_TestData))]
    public void Cursors_KnownCursor_Get_ReturnsExpected(Func<Cursor> getCursor)
    {
        Cursor cursor = getCursor();
        Assert.NotEqual(IntPtr.Zero, cursor.Handle);
        Point hotSpot = cursor.HotSpot;
        Assert.True(hotSpot.X >= 0 && hotSpot.X <= cursor.Size.Width);
        Assert.True(hotSpot.Y >= 0 && hotSpot.Y <= cursor.Size.Height);
        Assert.True(cursor.Size == new Size(32, 32) || cursor.Size == new Size(64, 64));
        Assert.Null(cursor.Tag);

        // Cursor statics aren't thread safe. While rare, this can and does fail.
        // Assert.Same(cursor, getCursor());
    }

    [Fact]
    public void Cursors_Properties_Get_NotNull()
    {
        foreach (var property in typeof(Cursors).GetProperties(BindingFlags.Static | BindingFlags.Public))
        {
            object[] tempIndex = null;
            Assert.NotNull((Cursor)property.GetValue(null, tempIndex));
        }
    }

    [Theory]
    [MemberData(nameof(Cursors_TestData))]
    public void Cursors_ToString_KnownCursor_ReturnsExpected(Func<Cursor> getCursor)
    {
        // Regression test for https://github.com/dotnet/winforms/issues/9464
        Cursor cursor = getCursor();
        Assert.NotEqual("[Cursor: System.Windows.Forms.Cursor]", cursor.ToString());
    }
}
