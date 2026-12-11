Imports System
Imports Lookalike = Contoso.System.Windows.Forms
Imports WinForms = System.Windows.Forms

Namespace Contoso.System.Windows.Forms

    Friend Interface IDataObject
        Sub DoStuff()
    End Interface

    Friend Interface ITypedDataObject
        Sub DoTypedStuff()
    End Interface

End Namespace

Namespace Contoso.Consumers

    Friend Class LookalikeOnly
        Implements Lookalike.IDataObject

        Public Sub DoStuff() Implements Lookalike.IDataObject.DoStuff
        End Sub
    End Class

    Friend Class RealWithLookalikeTyped
        Implements WinForms.IDataObject, Lookalike.ITypedDataObject

        Public Function GetData(format As String, autoConvert As Boolean) As Object Implements WinForms.IDataObject.GetData
            Return Nothing
        End Function

        Public Function GetData(format As String) As Object Implements WinForms.IDataObject.GetData
            Return Nothing
        End Function

        Public Function GetData(format As Type) As Object Implements WinForms.IDataObject.GetData
            Return Nothing
        End Function

        Public Function GetDataPresent(format As String, autoConvert As Boolean) As Boolean Implements WinForms.IDataObject.GetDataPresent
            Return False
        End Function

        Public Function GetDataPresent(format As String) As Boolean Implements WinForms.IDataObject.GetDataPresent
            Return False
        End Function

        Public Function GetDataPresent(format As Type) As Boolean Implements WinForms.IDataObject.GetDataPresent
            Return False
        End Function

        Public Function GetFormats(autoConvert As Boolean) As String() Implements WinForms.IDataObject.GetFormats
            Return New String() {"thing1"}
        End Function

        Public Function GetFormats() As String() Implements WinForms.IDataObject.GetFormats
            Return New String() {"thing1"}
        End Function

        Public Sub SetData(format As String, autoConvert As Boolean, data As Object) Implements WinForms.IDataObject.SetData
        End Sub

        Public Sub SetData(format As String, data As Object) Implements WinForms.IDataObject.SetData
        End Sub

        Public Sub SetData(format As Type, data As Object) Implements WinForms.IDataObject.SetData
        End Sub

        Public Sub SetData(data As Object) Implements WinForms.IDataObject.SetData
        End Sub

        Public Sub DoTypedStuff() Implements Lookalike.ITypedDataObject.DoTypedStuff
        End Sub
    End Class

End Namespace
