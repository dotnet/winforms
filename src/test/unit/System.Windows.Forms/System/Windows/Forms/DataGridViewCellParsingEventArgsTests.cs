// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

namespace System.Windows.Forms.Tests;

// NB: doesn't require thread affinity
public class DataGridViewCellParsingEventArgsTests
{
    public static IEnumerable<TheoryDataRow<int, int, object, Type, DataGridViewCellStyle>> Ctor_Int_Int_Object_Type_DataGridViewCellStyle_TestData()
    {
        yield return new(-2, -2, null, null, null);
        yield return new(-1, -1, null, null, null);
        yield return new(0, 0, "value", typeof(string), new DataGridViewCellStyle());
        yield return new(1, 2, "value", typeof(string), new DataGridViewCellStyle());
    }

    [Theory]
    [MemberData(nameof(Ctor_Int_Int_Object_Type_DataGridViewCellStyle_TestData))]
    public void Ctor_Int_Int_Object_Type_DataGridViewCellStyle(int rowIndex, int columnIndex, object value, Type desiredType, DataGridViewCellStyle inheritedCellStyle)
    {
        DataGridViewCellParsingEventArgs e = new(rowIndex, columnIndex, value, desiredType, inheritedCellStyle);
        Assert.Equal(rowIndex, e.RowIndex);
        Assert.Equal(columnIndex, e.ColumnIndex);
        Assert.Equal(value, e.Value);
        Assert.Equal(desiredType, e.DesiredType);
        Assert.Equal(inheritedCellStyle, e.InheritedCellStyle);
        Assert.False(e.ParsingApplied);
    }

    public static IEnumerable<TheoryDataRow<DataGridViewCellStyle>> InheritedCellStyle_TestData()
    {
        yield return new((DataGridViewCellStyle)null);
        yield return new(new DataGridViewCellStyle());
    }

    [Theory]
    [MemberData(nameof(InheritedCellStyle_TestData))]
    public void InheritedCellStyle_Set_GetReturnsExpected(DataGridViewCellStyle value)
    {
        DataGridViewCellParsingEventArgs e = new(1, 2, "value", typeof(string), new DataGridViewCellStyle())
        {
            InheritedCellStyle = value
        };
        Assert.Equal(value, e.InheritedCellStyle);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ParsingApplied_Set_GetReturnsExpected(bool value)
    {
        DataGridViewCellParsingEventArgs e = new(1, 2, "value", typeof(string), new DataGridViewCellStyle())
        {
            ParsingApplied = value
        };
        Assert.Equal(value, e.ParsingApplied);
    }
}
