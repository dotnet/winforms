' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.

Imports System.Reflection
Imports System.Runtime.Versioning
Imports FluentAssertions
Imports Xunit

Namespace Microsoft.VisualBasic.Forms.Tests

    Public Class WindowsDesktopTargetingTests

        ''' <summary>
        '''  Scenario: the shipped Visual Basic WinForms application framework assembly declares that it is
        '''  supported only on Windows (Windows 7 / 6.1 or later) and does not declare any assembly-wide
        '''  unsupported platform.
        ''' </summary>
        <Fact>
        Public Sub VisualBasicFormsAssembly_DeclaresWindowsAsOnlySupportedOSPlatform()
            Dim assembly As Assembly = GetType(ApplicationServices.WindowsFormsApplicationBase).Assembly

            assembly.GetName().Name.Should().Be("Microsoft.VisualBasic.Forms")
            assembly.GetCustomAttributes(Of SupportedOSPlatformAttribute)() _
                .Should().ContainSingle() _
                .Which.PlatformName.Should().Be("windows6.1")
            assembly.GetCustomAttributes(Of UnsupportedOSPlatformAttribute)().Should().BeEmpty()
        End Sub

        ''' <summary>
        '''  Scenario: the shipped Visual Basic WinForms application framework assembly is built for the same
        '''  .NET (".NETCoreApp") version as this Windows desktop test assembly, not for .NET Framework or
        '''  .NET Standard.
        ''' </summary>
        <Fact>
        Public Sub VisualBasicFormsAssembly_TargetsCurrentNetCoreApp()
            Dim expected As FrameworkName = GetTargetFramework(GetType(WindowsDesktopTargetingTests).Assembly)
            expected.Identifier.Should().Be(".NETCoreApp")

            Dim actual As FrameworkName = GetTargetFramework(GetType(ApplicationServices.WindowsFormsApplicationBase).Assembly)

            actual.Identifier.Should().Be(".NETCoreApp")
            actual.Version.Should().Be(expected.Version)
        End Sub

        Private Shared Function GetTargetFramework(assembly As Assembly) As FrameworkName
            Dim targetFramework As TargetFrameworkAttribute = assembly.GetCustomAttribute(Of TargetFrameworkAttribute)()
            targetFramework.Should().NotBeNull($"{assembly.GetName().Name} should declare its target framework")

            Return New FrameworkName(targetFramework.FrameworkName)
        End Function

    End Class
End Namespace
