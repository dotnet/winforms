' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.

Imports FluentAssertions
Imports Microsoft.VisualBasic.Devices
Imports Xunit

Namespace Microsoft.VisualBasic.Forms.Tests

    Public Class ComputerInfoDebugViewTests

        <WinFormsFact>
        Public Sub ComputerInfoDebugView_Memory()
            Dim info As New ComputerInfo.ComputerInfoDebugView(New ComputerInfo)
            info.AvailablePhysicalMemory.Should.NotBe(0UI)
            info.AvailableVirtualMemory.Should.NotBe(0UI)
            info.TotalPhysicalMemory.Should.NotBe(0UI)
            info.TotalVirtualMemory.Should.NotBe(0UI)
        End Sub

        ' Scenario: the debugger view reports memory observations consistent with ComputerInfo.
        ' Virtual totals match, while physical totals may change during a virtual machine resize.
        ' Available amounts may change between reads but stay below their totals.
        <WinFormsFact>
        Public Sub ComputerInfoDebugView_Memory_ObservationsAreConsistent()
            Dim realClass As New ComputerInfo
            Dim infoDebugView As New ComputerInfo.ComputerInfoDebugView(realClass)

            Dim totalVirtual As ULong = realClass.TotalVirtualMemory
            infoDebugView.TotalVirtualMemory.Should.Be(totalVirtual)
            infoDebugView.AvailableVirtualMemory.Should.BeInRange(1UL, totalVirtual - 1UL)

            Dim totalPhysicalBefore As ULong = realClass.TotalPhysicalMemory
            Dim debugViewTotalPhysical As ULong = infoDebugView.TotalPhysicalMemory
            Dim totalPhysicalAfter As ULong = realClass.TotalPhysicalMemory
            debugViewTotalPhysical.Should.BeInRange(
                Math.Min(totalPhysicalBefore, totalPhysicalAfter),
                Math.Max(totalPhysicalBefore, totalPhysicalAfter))

            totalPhysicalBefore = realClass.TotalPhysicalMemory
            Dim availablePhysical As ULong = infoDebugView.AvailablePhysicalMemory
            totalPhysicalAfter = realClass.TotalPhysicalMemory
            availablePhysical.Should.BeGreaterThan(0UL)
            availablePhysical.Should.BeLessThan(Math.Max(totalPhysicalBefore, totalPhysicalAfter))
        End Sub

        <WinFormsFact>
        Public Sub ComputerInfoDebugView_Properties()
            Dim realClass As New ComputerInfo
            Dim infoDebugView As New ComputerInfo.ComputerInfoDebugView(realClass)
            infoDebugView.InstalledUICulture.Should.Be(realClass.InstalledUICulture)
            infoDebugView.OSPlatform.Should.Be(realClass.OSPlatform)
            infoDebugView.OSVersion.Should.Be(realClass.OSVersion)
        End Sub

    End Class
End Namespace
