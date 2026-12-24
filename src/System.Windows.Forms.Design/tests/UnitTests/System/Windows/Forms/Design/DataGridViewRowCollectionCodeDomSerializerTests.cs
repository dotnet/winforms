// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.ComponentModel;
using System.ComponentModel.Design.Serialization;

namespace System.Windows.Forms.Design.Tests;

public class DataGridViewRowCollectionCodeDomSerializerTests
{
    [WinFormsFact]
    public void DataGridViewRowCollectionCodeDomSerializer_ResolvedFromRowCollectionAttribute()
    {
        // DataGridViewRowCollection names this serializer in its DesignerSerializerAttribute, so the
        // serialization manager must find it (despite its private constructor) for the Rows property.
        DesignerSerializationManager manager = new();
        using (manager.CreateSession())
        {
            object? serializer = manager.GetSerializer(typeof(DataGridViewRowCollection), typeof(CodeDomSerializer));

            serializer.Should().BeOfType<DataGridViewRowCollectionCodeDomSerializer>();
        }
    }

    [WinFormsTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DataGridViewRowCollectionCodeDomSerializer_Serialize_EmitsNoStatements(bool hasAddNewRow)
    {
        // The designer never persists grid rows. With a column and AllowUserToAddRows, the grid owns only the
        // runtime add-new placeholder row; serializing the Rows property must still produce an empty statement
        // collection so that placeholder row is not written to InitializeComponent.
        using DataGridView dataGridView = new() { AllowUserToAddRows = true };
        if (hasAddNewRow)
        {
            dataGridView.Columns.Add("Column1", "Column1");
        }

        DataGridViewRowCollection rows = dataGridView.Rows;
        rows.Count.Should().Be(hasAddNewRow ? 1 : 0);
        if (hasAddNewRow)
        {
            rows[0].IsNewRow.Should().BeTrue();
        }

        PropertyDescriptor rowsProperty = TypeDescriptor.GetProperties(dataGridView)[nameof(DataGridView.Rows)]!;
        CodePropertyReferenceExpression rowsExpression = new(new CodeThisReferenceExpression(), nameof(DataGridView.Rows));

        DesignerSerializationManager manager = new();
        using (manager.CreateSession())
        {
            IDesignerSerializationManager serializationManager = manager;
            serializationManager.Context.Push(rowsProperty);
            serializationManager.Context.Push(new ExpressionContext(rowsExpression, typeof(DataGridViewRowCollection), dataGridView, rows));

            object? result = DataGridViewRowCollectionCodeDomSerializer.DefaultSerializer.Serialize(serializationManager, rows);

            result.Should().BeOfType<CodeStatementCollection>().Which.Count.Should().Be(0);
        }
    }
}
