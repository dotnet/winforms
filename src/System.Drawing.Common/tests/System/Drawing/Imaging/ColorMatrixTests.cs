// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// Copyright (C) 2005-2007 Novell, Inc (http://www.novell.com)
//
// Permission is hereby granted, free of charge, to any person obtaining
// a copy of this software and associated documentation files (the
// "Software"), to deal in the Software without restriction, including
// without limitation the rights to use, copy, modify, merge, publish,
// distribute, sublicense, and/or sell copies of the Software, and to
// permit persons to whom the Software is furnished to do so, subject to
// the following conditions:
//
// The above copyright notice and this permission notice shall be
// included in all copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
// EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
// MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
// NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE
// LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION
// OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION
// WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
//
//
// Authors:
//   Jordi Mas i Hernandez (jordi@ximian.com)
//   Sebastien Pouliot  <sebastien@ximian.com>
//

using System.Drawing.Drawing2D;
using System.Reflection;

namespace System.Drawing.Imaging.Tests;

public class ColorMatrixTests
{
    [Fact]
    public void Ctor_Default()
    {
        ColorMatrix cm = new();

        Assert.Equal(1, cm.Matrix00);
        Assert.Equal(1, cm.Matrix11);
        Assert.Equal(1, cm.Matrix22);
        Assert.Equal(1, cm.Matrix33);
        Assert.Equal(1, cm.Matrix44);
        Assert.Equal(0, cm.Matrix01);
        Assert.Equal(0, cm.Matrix02);
        Assert.Equal(0, cm.Matrix03);
        Assert.Equal(0, cm.Matrix04);
        Assert.Equal(0, cm.Matrix10);
        Assert.Equal(0, cm.Matrix12);
        Assert.Equal(0, cm.Matrix13);
        Assert.Equal(0, cm.Matrix14);
        Assert.Equal(0, cm.Matrix20);
        Assert.Equal(0, cm.Matrix21);
        Assert.Equal(0, cm.Matrix23);
        Assert.Equal(0, cm.Matrix24);
        Assert.Equal(0, cm.Matrix30);
        Assert.Equal(0, cm.Matrix31);
        Assert.Equal(0, cm.Matrix32);
        Assert.Equal(0, cm.Matrix34);
        Assert.Equal(0, cm.Matrix40);
        Assert.Equal(0, cm.Matrix41);
        Assert.Equal(0, cm.Matrix42);
        Assert.Equal(0, cm.Matrix43);

        // The indexer must expose the same identity matrix: ones on the diagonal, zeros elsewhere.
        for (int row = 0; row < 5; row++)
        {
            for (int column = 0; column < 5; column++)
            {
                Assert.Equal(row == column ? 1.0f : 0.0f, cm[row, column]);
            }
        }
    }

    public static IEnumerable<TheoryDataRow<float[][]?, Type>> BadCtorParams
    {
        get
        {
            yield return new(null, typeof(NullReferenceException));
            yield return new(Array.Empty<float[]>(), typeof(IndexOutOfRangeException));

            // Four complete rows are not enough: the fifth row is read and does not exist.
            yield return new(
                new float[][]
                {
                    [0.0f, 0.1f, 0.2f, 0.3f, 0.4f],
                    [1.0f, 1.1f, 1.2f, 1.3f, 1.4f],
                    [2.0f, 2.1f, 2.2f, 2.3f, 2.4f],
                    [3.0f, 3.1f, 3.2f, 3.3f, 3.4f]
                },
                typeof(IndexOutOfRangeException));

            // Five rows of only four columns: the fifth column of the first row does not exist.
            yield return new(
                new float[][]
                {
                    [0.0f, 0.1f, 0.2f, 0.3f],
                    [1.0f, 1.1f, 1.2f, 1.3f],
                    [2.0f, 2.1f, 2.2f, 2.3f],
                    [3.0f, 3.1f, 3.2f, 3.3f],
                    [4.0f, 4.1f, 4.2f, 4.3f]
                },
                typeof(IndexOutOfRangeException));

            // Only the last row is short, so the failure happens after the earlier rows were read.
            yield return new(
                new float[][]
                {
                    [0.0f, 0.1f, 0.2f, 0.3f, 0.4f],
                    [1.0f, 1.1f, 1.2f, 1.3f, 1.4f],
                    [2.0f, 2.1f, 2.2f, 2.3f, 2.4f],
                    [3.0f, 3.1f, 3.2f, 3.3f, 3.4f],
                    [4.0f, 4.1f, 4.2f, 4.3f]
                },
                typeof(IndexOutOfRangeException));

            // A missing (null) row cannot be read.
            yield return new(
                new float[][]
                {
                    [0.0f, 0.1f, 0.2f, 0.3f, 0.4f],
                    [1.0f, 1.1f, 1.2f, 1.3f, 1.4f],
                    null!,
                    [3.0f, 3.1f, 3.2f, 3.3f, 3.4f],
                    [4.0f, 4.1f, 4.2f, 4.3f, 4.4f]
                },
                typeof(NullReferenceException));
            yield return new(new float[][] { [0.0f, 0.1f, 0.2f, 0.3f, 0.4f, 0.5f] }, typeof(IndexOutOfRangeException));
            yield return new(
                new float[][]
                {
                    [0.0f],
                    [1.0f],
                    [2.0f],
                    [3.0f],
                    [4.0f],
                    [5.0f]
                },
                typeof(IndexOutOfRangeException));
        }
    }

    public static float[][] IndexedColorMatrix
    {
        get
        {
            return
            [
            [0.0f, 0.1f, 0.2f, 0.3f, 0.4f],
            [1.0f, 1.1f, 1.2f, 1.3f, 1.4f],
            [2.0f, 2.1f, 2.2f, 2.3f, 2.4f],
            [3.0f, 3.1f, 3.2f, 3.3f, 3.4f],
            [4.0f, 4.1f, 4.2f, 4.3f, 4.4f],
        ];
        }
    }

    [Theory]
    [MemberData(nameof(BadCtorParams))]
    public void Ctor_BadValues_ThrowsExpectedException(float[][]? newColorMatrix, Type expectedException)
    {
        Assert.Throws(expectedException, () => new ColorMatrix(newColorMatrix));
    }

    [Fact]
    public void Ctor_TooBigArraySize_MapOnly4and4Elements()
    {
        ColorMatrix cm = new(
        [
            [0.0f, 0.1f, 0.2f, 0.3f, 0.4f, 0.5f],
            [1.0f, 1.1f, 1.2f, 1.3f, 1.4f, 1.5f],
            [2.0f, 2.1f, 2.2f, 2.3f, 2.4f, 2.5f],
            [3.0f, 3.1f, 3.2f, 3.3f, 3.4f, 3.5f],
            [4.0f, 4.1f, 4.2f, 4.3f, 4.4f, 4.5f],
            [5.0f, 5.1f, 5.2f, 5.3f, 5.4f, 5.5f]
        ]);

        Assert.Equal(0.0f, cm.Matrix00);
        Assert.Equal(0.1f, cm.Matrix01);
        Assert.Equal(0.2f, cm.Matrix02);
        Assert.Equal(0.3f, cm.Matrix03);
        Assert.Equal(0.4f, cm.Matrix04);
        Assert.Equal(1.0f, cm.Matrix10);
        Assert.Equal(1.1f, cm.Matrix11);
        Assert.Equal(1.2f, cm.Matrix12);
        Assert.Equal(1.3f, cm.Matrix13);
        Assert.Equal(1.4f, cm.Matrix14);
        Assert.Equal(2.0f, cm.Matrix20);
        Assert.Equal(2.1f, cm.Matrix21);
        Assert.Equal(2.2f, cm.Matrix22);
        Assert.Equal(2.3f, cm.Matrix23);
        Assert.Equal(2.4f, cm.Matrix24);
        Assert.Equal(3.0f, cm.Matrix30);
        Assert.Equal(3.1f, cm.Matrix31);
        Assert.Equal(3.2f, cm.Matrix32);
        Assert.Equal(3.3f, cm.Matrix33);
        Assert.Equal(3.4f, cm.Matrix34);
        Assert.Equal(4.0f, cm.Matrix40);
        Assert.Equal(4.1f, cm.Matrix41);
        Assert.Equal(4.2f, cm.Matrix42);
        Assert.Equal(4.3f, cm.Matrix43);
        Assert.Equal(4.4f, cm.Matrix44);
    }

    [Fact]
    public void AccessToNotExistingElement_ThrowsIndexOutOfRangeException()
    {
        ColorMatrix cm = new(
        [
            [0.0f, 0.1f, 0.2f, 0.3f, 0.4f, 0.5f],
            [1.0f, 1.1f, 1.2f, 1.3f, 1.4f, 1.5f],
            [2.0f, 2.1f, 2.2f, 2.3f, 2.4f, 2.5f],
            [3.0f, 3.1f, 3.2f, 3.3f, 3.4f, 3.5f],
            [4.0f, 4.1f, 4.2f, 4.3f, 4.4f, 4.5f],
            [5.0f, 5.1f, 5.2f, 5.3f, 5.4f, 5.5f]
        ]);
        Assert.Throws<IndexOutOfRangeException>(() => _ = cm[5, 5]);
    }

    [Fact]
    public void Ctor_SetValue_ReturnsExpected()
    {
        ColorMatrix cm = new(IndexedColorMatrix);

        Assert.Equal(0.0f, cm.Matrix00);
        Assert.Equal(1.0f, cm.Matrix10);
        Assert.Equal(2.0f, cm.Matrix20);
        Assert.Equal(3.0f, cm.Matrix30);
        Assert.Equal(4.0f, cm.Matrix40);

        Assert.Equal(0.1f, cm.Matrix01);
        Assert.Equal(1.1f, cm.Matrix11);
        Assert.Equal(2.1f, cm.Matrix21);
        Assert.Equal(3.1f, cm.Matrix31);
        Assert.Equal(4.1f, cm.Matrix41);

        Assert.Equal(0.2f, cm.Matrix02);
        Assert.Equal(1.2f, cm.Matrix12);
        Assert.Equal(2.2f, cm.Matrix22);
        Assert.Equal(3.2f, cm.Matrix32);
        Assert.Equal(4.2f, cm.Matrix42);

        Assert.Equal(0.3f, cm.Matrix03);
        Assert.Equal(1.3f, cm.Matrix13);
        Assert.Equal(2.3f, cm.Matrix23);
        Assert.Equal(3.3f, cm.Matrix33);
        Assert.Equal(4.3f, cm.Matrix43);

        Assert.Equal(0.4f, cm.Matrix04);
        Assert.Equal(1.4f, cm.Matrix14);
        Assert.Equal(2.4f, cm.Matrix24);
        Assert.Equal(3.4f, cm.Matrix34);
        Assert.Equal(4.4f, cm.Matrix44);

        for (int i = 0; i < 5; i++)
        {
            for (int j = 0; j < 5; j++)
            {
                Assert.Equal(IndexedColorMatrix[i][j], cm[i, j]);
            }
        }
    }

    [Fact]
    public void MatrixElement_SetValues_ReturnsExpected()
    {
        ColorMatrix cm = new()
        {
            Matrix00 = 1,
            Matrix01 = 2,
            Matrix02 = 3,
            Matrix03 = 4,
            Matrix04 = 5,
            Matrix10 = 6,
            Matrix11 = 7,
            Matrix12 = 8,
            Matrix13 = 9,
            Matrix14 = 10,
            Matrix20 = 11,
            Matrix21 = 12,
            Matrix22 = 13,
            Matrix23 = 14,
            Matrix24 = 15,
            Matrix30 = 16,
            Matrix31 = 17,
            Matrix32 = 18,
            Matrix33 = 19,
            Matrix34 = 20,
            Matrix40 = 21,
            Matrix41 = 22,
            Matrix42 = 23,
            Matrix43 = 24,
            Matrix44 = 25
        };

        Assert.Equal(1, cm.Matrix00);
        Assert.Equal(2, cm.Matrix01);
        Assert.Equal(3, cm.Matrix02);
        Assert.Equal(4, cm.Matrix03);
        Assert.Equal(5, cm.Matrix04);
        Assert.Equal(6, cm.Matrix10);
        Assert.Equal(7, cm.Matrix11);
        Assert.Equal(8, cm.Matrix12);
        Assert.Equal(9, cm.Matrix13);
        Assert.Equal(10, cm.Matrix14);
        Assert.Equal(11, cm.Matrix20);
        Assert.Equal(12, cm.Matrix21);
        Assert.Equal(13, cm.Matrix22);
        Assert.Equal(14, cm.Matrix23);
        Assert.Equal(15, cm.Matrix24);
        Assert.Equal(16, cm.Matrix30);
        Assert.Equal(17, cm.Matrix31);
        Assert.Equal(18, cm.Matrix32);
        Assert.Equal(19, cm.Matrix33);
        Assert.Equal(20, cm.Matrix34);
        Assert.Equal(21, cm.Matrix40);
        Assert.Equal(22, cm.Matrix41);
        Assert.Equal(23, cm.Matrix42);
        Assert.Equal(24, cm.Matrix43);
        Assert.Equal(25, cm.Matrix44);
    }

    [Fact]
    public void MatrixElementByIndexer_SetValue_ReturnsExpetecd()
    {
        // Writing every element through the indexer into a default (identity) matrix must replace each
        // element and surface through the matching MatrixRC property.
        ColorMatrix cm = new();

        for (int i = 0; i < 5; i++)
        {
            for (int j = 0; j < 5; j++)
            {
                cm[i, j] = IndexedColorMatrix[i][j];
            }
        }

        for (int i = 0; i < 5; i++)
        {
            for (int j = 0; j < 5; j++)
            {
                Assert.Equal(IndexedColorMatrix[i][j], cm[i, j]);
                Assert.Equal(IndexedColorMatrix[i][j], GetElementProperty(i, j).GetValue(cm));
            }
        }
    }

    public static IEnumerable<TheoryDataRow<int, int>> AllElements()
    {
        for (int row = 0; row < 5; row++)
        {
            for (int column = 0; column < 5; column++)
            {
                yield return new(row, column);
            }
        }
    }

    [Theory]
    [MemberData(nameof(AllElements))]
    public void Indexer_And_MatrixProperty_AddressSameElement(int row, int column)
    {
        // Each this[row, column] slot must map to exactly the MatrixRC property with the same row and
        // column, in both directions, without disturbing any of the other 24 elements.
        PropertyInfo property = GetElementProperty(row, column);

        ColorMatrix viaIndexer = new();
        viaIndexer[row, column] = 42.5f;
        Assert.Equal(42.5f, property.GetValue(viaIndexer));
        AssertOtherElementsAreIdentity(viaIndexer, row, column);

        ColorMatrix viaProperty = new();
        property.SetValue(viaProperty, -7.25f);
        Assert.Equal(-7.25f, viaProperty[row, column]);
        AssertOtherElementsAreIdentity(viaProperty, row, column);
    }

    public static TheoryData<int, int> InvalidIndexes => new()
    {
        { -1, 0 },
        { 5, 0 },
        { 0, -1 },
        { 0, 5 },
        { -1, -1 },
        { 5, 5 },
        { int.MinValue, 0 },
        { int.MaxValue, 0 },
        { 0, int.MinValue },
        { 0, int.MaxValue },
        { 1, 5 },
        { 1, -1 },
        { -1, 6 }
    };

    [Theory]
    [MemberData(nameof(InvalidIndexes))]
    public void Indexer_InvalidIndex_ThrowsIndexOutOfRangeException(int row, int column)
    {
        // Rows and columns outside 0..4 must be rejected by both the getter and the setter, including
        // combinations whose flattened offset (row * 5 + column) would still land inside the matrix.
        ColorMatrix cm = new(IndexedColorMatrix);

        Assert.Throws<IndexOutOfRangeException>(() => _ = cm[row, column]);
        Assert.Throws<IndexOutOfRangeException>(() => cm[row, column] = 99.0f);

        // A rejected write must not modify any element.
        for (int i = 0; i < 5; i++)
        {
            for (int j = 0; j < 5; j++)
            {
                Assert.Equal(IndexedColorMatrix[i][j], cm[i, j]);
            }
        }
    }

    [Fact]
    public void Ctor_JaggedArray_CopiesValues()
    {
        // The matrix takes a snapshot of the source array; later changes to the array must not leak in.
        float[][] source = IndexedColorMatrix;
        ColorMatrix cm = new(source);

        source[0][0] = 100.0f;
        source[4][4] = 100.0f;
        source[2] = [9.0f, 9.0f, 9.0f, 9.0f, 9.0f];

        Assert.Equal(0.0f, cm.Matrix00);
        Assert.Equal(4.4f, cm.Matrix44);
        Assert.Equal(2.0f, cm.Matrix20);
        Assert.Equal(2.4f, cm.Matrix24);
    }

    public static TheoryData<float> SpecialValues => new()
    {
        float.NaN,
        float.PositiveInfinity,
        float.NegativeInfinity,
        float.MaxValue,
        float.MinValue,
        float.Epsilon,
        -0.0f,
        -1.0f
    };

    [Theory]
    [MemberData(nameof(SpecialValues))]
    public void Elements_SpecialFloatValues_RoundTrip(float value)
    {
        // Elements are stored as raw floats with no clamping or normalization.
        float[][] values = Enumerable.Range(0, 5).Select(_ => Enumerable.Repeat(value, 5).ToArray()).ToArray();
        ColorMatrix fromArray = new(values);

        ColorMatrix viaIndexer = new();
        viaIndexer[2, 3] = value;

        for (int row = 0; row < 5; row++)
        {
            for (int column = 0; column < 5; column++)
            {
                Assert.Equal(BitConverter.SingleToInt32Bits(value), BitConverter.SingleToInt32Bits(fromArray[row, column]));
            }
        }

        Assert.Equal(BitConverter.SingleToInt32Bits(value), BitConverter.SingleToInt32Bits(viaIndexer.Matrix23));
    }

#if NET9_0_OR_GREATER
    [Fact]
    public void Ctor_ReadOnlySpan_IsRowMajorAndMatchesJaggedArray()
    {
        // The span constructor takes 25 values in row-major order, so it must produce the same matrix as the
        // equivalent jagged array.
        float[] flat = IndexedColorMatrix.SelectMany(row => row).ToArray();
        ColorMatrix fromSpan = new(flat.AsSpan());
        ColorMatrix fromJagged = new(IndexedColorMatrix);

        for (int row = 0; row < 5; row++)
        {
            for (int column = 0; column < 5; column++)
            {
                Assert.Equal(fromJagged[row, column], fromSpan[row, column]);
                Assert.Equal(IndexedColorMatrix[row][column], GetElementProperty(row, column).GetValue(fromSpan));
            }
        }

        // The values are copied, so mutating the source afterwards has no effect.
        flat[0] = 100.0f;
        flat[24] = 100.0f;
        Assert.Equal(0.0f, fromSpan.Matrix00);
        Assert.Equal(4.4f, fromSpan.Matrix44);
    }

    [Fact]
    public void Ctor_ParamsSpan_AcceptsInlineValues()
    {
        // Callers can list the 25 elements inline through the params span overload.
        ColorMatrix cm = new(
            1, 2, 3, 4, 5,
            6, 7, 8, 9, 10,
            11, 12, 13, 14, 15,
            16, 17, 18, 19, 20,
            21, 22, 23, 24, 25);

        Assert.Equal(1, cm.Matrix00);
        Assert.Equal(5, cm.Matrix04);
        Assert.Equal(6, cm.Matrix10);
        Assert.Equal(19, cm.Matrix33);
        Assert.Equal(21, cm.Matrix40);
        Assert.Equal(25, cm.Matrix44);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(24)]
    [InlineData(26)]
    [InlineData(36)]
    public void Ctor_ReadOnlySpan_WrongLength_ThrowsArgumentOutOfRangeException(int length)
    {
        // Anything other than exactly 25 values is rejected before any element is read.
        float[] values = new float[length];

        AssertExtensions.Throws<ArgumentOutOfRangeException>(
            "newColorMatrix",
            () => new ColorMatrix(new ReadOnlySpan<float>(values)));
    }
#endif

    [Fact]
    public void ColorMatrix_RowsAreSourceChannelsAndFifthRowIsTranslation()
    {
        // Rows are source channels (R, G, B, A, constant) and columns are output channels (R, G, B, A, unused).
        // Moving source red into output green, halving alpha and adding a constant 0.25 to blue through the
        // fifth (translation) row must produce a half-transparent green-plus-dim-blue pixel from opaque red.
        // Blue and alpha use different factors so a swapped output channel would be detected.
        ColorMatrix cm = new()
        {
            Matrix00 = 0,
            Matrix01 = 1,
            Matrix11 = 0,
            Matrix22 = 0,
            Matrix33 = 0.5f,
            Matrix42 = 0.25f
        };

        Color result = ApplyToSinglePixel(cm, Color.FromArgb(255, 255, 0, 0));

        Assert.InRange(result.A, 126, 129);
        Assert.InRange(result.R, 0, 1);
        Assert.InRange(result.G, 254, 255);
        Assert.InRange(result.B, 62, 66);
    }

    [Fact]
    public void ColorMatrix_FourthColumnDrivesAlphaFromColorChannels()
    {
        // The fourth column is the alpha output. Deriving alpha from half of the source blue channel (row 2)
        // and clearing the source-alpha contribution must make an opaque red pixel fully transparent, while an
        // opaque blue pixel becomes half transparent and keeps full blue (so alpha and blue are distinguishable).
        ColorMatrix cm = new()
        {
            Matrix33 = 0,
            Matrix23 = 0.5f
        };

        Assert.Equal(0, ApplyToSinglePixel(cm, Color.FromArgb(255, 255, 0, 0)).A);

        Color blue = ApplyToSinglePixel(cm, Color.FromArgb(255, 0, 0, 255));
        Assert.InRange(blue.A, 126, 129);
        Assert.InRange(blue.B, 254, 255);
        Assert.InRange(blue.R, 0, 1);
        Assert.InRange(blue.G, 0, 1);
    }

    private static Color ApplyToSinglePixel(ColorMatrix matrix, Color source)
    {
        using Bitmap input = new(1, 1, PixelFormat.Format32bppArgb);
        input.SetPixel(0, 0, source);

        using Bitmap output = new(1, 1, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(output);
        graphics.CompositingMode = CompositingMode.SourceCopy;

        using ImageAttributes attributes = new();
        attributes.SetColorMatrix(matrix);
        graphics.DrawImage(input, new Rectangle(0, 0, 1, 1), 0, 0, 1, 1, GraphicsUnit.Pixel, attributes);

        return output.GetPixel(0, 0);
    }

    private static PropertyInfo GetElementProperty(int row, int column)
    {
        PropertyInfo? property = typeof(ColorMatrix).GetProperty($"Matrix{row}{column}");
        Assert.NotNull(property);
        return property;
    }

    private static void AssertOtherElementsAreIdentity(ColorMatrix cm, int changedRow, int changedColumn)
    {
        for (int row = 0; row < 5; row++)
        {
            for (int column = 0; column < 5; column++)
            {
                if (row == changedRow && column == changedColumn)
                {
                    continue;
                }

                float expected = row == column ? 1.0f : 0.0f;
                Assert.Equal(expected, cm[row, column]);
                Assert.Equal(expected, GetElementProperty(row, column).GetValue(cm));
            }
        }
    }
}
