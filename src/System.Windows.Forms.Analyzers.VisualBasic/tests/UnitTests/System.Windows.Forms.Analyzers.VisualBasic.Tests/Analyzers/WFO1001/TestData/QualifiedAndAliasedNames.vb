Imports System
Imports System.Diagnostics.CodeAnalysis
Imports System.Reflection.Metadata
Imports WinForms = System.Windows.Forms

Namespace Contoso.DataTransfer

    Friend Class GlobalQualified
        Implements Global.System.Windows.Forms.IDataObject

        Public Function GetData(format As String, autoConvert As Boolean) As Object Implements Global.System.Windows.Forms.IDataObject.GetData
            Return Nothing
        End Function

        Public Function GetData(format As String) As Object Implements Global.System.Windows.Forms.IDataObject.GetData
            Return Nothing
        End Function

        Public Function GetData(format As Type) As Object Implements Global.System.Windows.Forms.IDataObject.GetData
            Return Nothing
        End Function

        Public Function GetDataPresent(format As String, autoConvert As Boolean) As Boolean Implements Global.System.Windows.Forms.IDataObject.GetDataPresent
            Return False
        End Function

        Public Function GetDataPresent(format As String) As Boolean Implements Global.System.Windows.Forms.IDataObject.GetDataPresent
            Return False
        End Function

        Public Function GetDataPresent(format As Type) As Boolean Implements Global.System.Windows.Forms.IDataObject.GetDataPresent
            Return False
        End Function

        Public Function GetFormats(autoConvert As Boolean) As String() Implements Global.System.Windows.Forms.IDataObject.GetFormats
            Return New String() {"thing1"}
        End Function

        Public Function GetFormats() As String() Implements Global.System.Windows.Forms.IDataObject.GetFormats
            Return New String() {"thing1"}
        End Function

        Public Sub SetData(format As String, autoConvert As Boolean, data As Object) Implements Global.System.Windows.Forms.IDataObject.SetData
        End Sub

        Public Sub SetData(format As String, data As Object) Implements Global.System.Windows.Forms.IDataObject.SetData
        End Sub

        Public Sub SetData(format As Type, data As Object) Implements Global.System.Windows.Forms.IDataObject.SetData
        End Sub

        Public Sub SetData(data As Object) Implements Global.System.Windows.Forms.IDataObject.SetData
        End Sub
    End Class

    Friend Class NamespaceAliasQualified
        Implements WinForms.IDataObject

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
    End Class

    Friend Class NamespaceAliasTyped
        Implements WinForms.ITypedDataObject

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

        Public Function TryGetData(Of T)(<DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)> ByRef data As T) As Boolean Implements WinForms.ITypedDataObject.TryGetData
            Throw New NotImplementedException()
        End Function

        Public Function TryGetData(Of T)(format As String, <DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)> ByRef data As T) As Boolean Implements WinForms.ITypedDataObject.TryGetData
            Throw New NotImplementedException()
        End Function

        Public Function TryGetData(Of T)(format As String, autoConvert As Boolean, <DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)> ByRef data As T) As Boolean Implements WinForms.ITypedDataObject.TryGetData
            Throw New NotImplementedException()
        End Function

        Public Function TryGetData(Of T)(format As String, resolver As Func(Of TypeName, Type), autoConvert As Boolean, <DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)> ByRef data As T) As Boolean Implements WinForms.ITypedDataObject.TryGetData
            Throw New NotImplementedException()
        End Function
    End Class

End Namespace
