' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.

Imports System.ComponentModel
Imports System.IO
Imports System.Reflection
Imports System.Runtime.Serialization
Imports FluentAssertions
Imports Microsoft.VisualBasic.ApplicationServices
Imports Xunit

Imports VbUtils = Microsoft.VisualBasic.CompilerServices.ExceptionUtils

Namespace Microsoft.VisualBasic.Forms.Tests

    Public Class ApplicationServicesExceptionsTests
        Private Const Test1Message As String = "Test1"
        Private Const TestMessage As String = "Test"
        Private ReadOnly _innerException As New DirectoryNotFoundException

        ' Creates the exception through its public (message) or (message, inner) constructor.
        Private Shared Function CreateException(exceptionType As Type, ParamArray args As Object()) As Exception
            Return DirectCast(Activator.CreateInstance(exceptionType, args), Exception)
        End Function

        ' Mirrors the runtime's fallback message for a null message, which names the exception
        ' type, without hardcoding the localized text.
        Private Shared Function RuntimeFallbackMessage(exceptionType As Type) As String
            ' A plain Exception is created only to read the runtime's own fallback text.
#Disable Warning CA2201 ' Do not raise reserved exception types
            Return New Exception(message:=Nothing).Message _
                .Replace(GetType(Exception).FullName, exceptionType.FullName)
#Enable Warning CA2201
        End Function

        ' Each constructor keeps its intended message, and the inner exception constructor keeps
        ' the exact inner exception instance (or none when Nothing is passed).
        <WinFormsFact>
        Public Sub NewCantStartSingleInstanceException()

            Dim ex As New CantStartSingleInstanceException()
            Dim expected As String =
                VbUtils.GetResourceString(SR.AppModel_SingleInstanceCantConnect)
            expected.Should.NotBeNullOrEmpty()
            ex.Message.Should.Be(expected)
            ex.InnerException.Should.Be(Nothing)

            ex = New CantStartSingleInstanceException(TestMessage)
            ex.Message.Should.Be(TestMessage)
            ex.InnerException.Should.Be(Nothing)

            ex = New CantStartSingleInstanceException(Test1Message, _innerException)
            ex.Message.Should.Be(Test1Message)
            ex.InnerException.Should.BeSameAs(_innerException)
            ex.GetBaseException().Should.BeSameAs(_innerException)

            ex = New CantStartSingleInstanceException(Test1Message, inner:=Nothing)
            ex.Message.Should.Be(Test1Message)
            ex.InnerException.Should.Be(Nothing)
        End Sub

        ' Each constructor keeps its intended message, and the inner exception constructor keeps
        ' the exact inner exception instance (or none when Nothing is passed).
        <WinFormsFact>
        Public Sub NewNoStartupFormException()
            Dim ex As New NoStartupFormException()
            Dim expected As String =
                VbUtils.GetResourceString(SR.AppModel_NoStartupForm)
            expected.Should.NotBeNullOrEmpty()
            ex.Message.Should.Be(expected)
            ex.InnerException.Should.Be(Nothing)

            ex = New NoStartupFormException(TestMessage)
            ex.Message.Should.Be(TestMessage)
            ex.InnerException.Should.Be(Nothing)

            ex = New NoStartupFormException(Test1Message, _innerException)
            ex.Message.Should.Be(Test1Message)
            ex.InnerException.Should.BeSameAs(_innerException)
            ex.GetBaseException().Should.BeSameAs(_innerException)

            ex = New NoStartupFormException(Test1Message, inner:=Nothing)
            ex.Message.Should.Be(Test1Message)
            ex.InnerException.Should.Be(Nothing)
        End Sub

        ' Passing a null message does not fall back to the type's own default text; it follows
        ' the standard Exception contract, while an inner exception is still preserved.
        <WinFormsTheory>
        <InlineData(GetType(CantStartSingleInstanceException))>
        <InlineData(GetType(NoStartupFormException))>
        Public Sub New_NullMessage_UsesRuntimeFallbackMessage(exceptionType As Type)
            Dim expected As String = RuntimeFallbackMessage(exceptionType)
            expected.Should.Contain(exceptionType.FullName)

            Dim ex As Exception = CreateException(exceptionType, New Object() {Nothing})
            ex.Should.BeOfType(exceptionType)
            ex.Message.Should.Be(expected)
            ex.InnerException.Should.Be(Nothing)

            ex = CreateException(exceptionType, Nothing, _innerException)
            ex.Should.BeOfType(exceptionType)
            ex.Message.Should.Be(expected)
            ex.InnerException.Should.BeSameAs(_innerException)
        End Sub

        ' An explicitly empty message is kept as empty rather than replaced by any default text.
        <WinFormsTheory>
        <InlineData(GetType(CantStartSingleInstanceException))>
        <InlineData(GetType(NoStartupFormException))>
        Public Sub New_EmptyMessage_KeepsEmptyMessage(exceptionType As Type)
            Dim ex As Exception = CreateException(exceptionType, String.Empty)
            ex.Should.BeOfType(exceptionType)
            ex.Message.Should.BeEmpty()
            ex.InnerException.Should.Be(Nothing)

            ex = CreateException(exceptionType, String.Empty, _innerException)
            ex.Should.BeOfType(exceptionType)
            ex.Message.Should.BeEmpty()
            ex.InnerException.Should.BeSameAs(_innerException)
        End Sub

        ' The legacy serialization constructor remains protected and is marked obsolete, as a warning,
        ' with the SYSLIB0051 diagnostic, so it is a compatibility surface only. It is inspected by
        ' reflection and not invoked, because binary serialization is not supported on .NET.
        <WinFormsTheory>
        <InlineData(GetType(CantStartSingleInstanceException))>
        <InlineData(GetType(NoStartupFormException))>
        Public Sub LegacySerializationConstructor_IsProtectedAndObsolete(exceptionType As Type)
            exceptionType.BaseType.Should.Be(GetType(Exception))
            exceptionType.GetCustomAttribute(Of SerializableAttribute)().Should.NotBeNull()
            exceptionType.GetCustomAttribute(Of EditorBrowsableAttribute)().State _
                .Should.Be(EditorBrowsableState.Never)

            Dim ctor As ConstructorInfo = exceptionType.GetConstructor(
                BindingFlags.Instance Or BindingFlags.NonPublic,
                binder:=Nothing,
                types:={GetType(SerializationInfo), GetType(StreamingContext)},
                modifiers:=Nothing)

            ctor.Should.NotBeNull()
            ctor.GetParameters().Select(Function(p) p.ParameterType).Should.Equal(
                GetType(SerializationInfo), GetType(StreamingContext))
            ctor.IsFamily.Should.BeTrue()
            Dim obsoleteInfo As ObsoleteAttribute = ctor.GetCustomAttribute(Of ObsoleteAttribute)()
            obsoleteInfo.DiagnosticId.Should.Be("SYSLIB0051")
            ' A warning rather than an error, so existing derived types still compile.
            obsoleteInfo.IsError.Should.BeFalse()
            ctor.GetCustomAttribute(Of EditorBrowsableAttribute)().State _
                .Should.Be(EditorBrowsableState.Advanced)
        End Sub

    End Class
End Namespace
