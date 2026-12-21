// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Globalization;
using System.Runtime.InteropServices;

namespace Microsoft.VisualBasic.Devices.Tests;

public class ComputerInfoTests
{
    [Fact]
    public void Properties()
    {
        ComputerInfo info = new();
        CultureInfo.InstalledUICulture.Should().Be(info.InstalledUICulture);
        Environment.OSVersion.Platform.ToString().Should().Be(info.OSPlatform);
        Environment.OSVersion.Version.ToString().Should().Be(info.OSVersion);
    }

    [Fact]
    public void Memory()
    {
        ComputerInfo info = new();
        info.AvailablePhysicalMemory.Should().NotBe(0u);
        info.AvailableVirtualMemory.Should().NotBe(0u);
        info.TotalPhysicalMemory.Should().NotBe(0u);
        info.TotalVirtualMemory.Should().NotBe(0u);
    }

    // Scenario: each memory getter takes a fresh native snapshot, so available amounts may change
    // between reads but stay below their totals. The process address space is fixed, while physical
    // memory can be resized on a running virtual machine, so each available physical reading is
    // bracketed by total readings taken just before and after it.
    [Fact]
    public void Memory_SnapshotsAreBoundedByTotals()
    {
        ComputerInfo info = new();
        ulong totalVirtual = info.TotalVirtualMemory;

        for (int i = 0; i < 3; i++)
        {
            ulong totalPhysicalBefore = info.TotalPhysicalMemory;
            ulong availablePhysical = info.AvailablePhysicalMemory;
            ulong totalPhysicalAfter = info.TotalPhysicalMemory;

            availablePhysical.Should().BeGreaterThan(0u);
            availablePhysical.Should().BeLessThan(Math.Max(totalPhysicalBefore, totalPhysicalAfter));
            info.AvailableVirtualMemory.Should().BeInRange(1u, totalVirtual - 1);
        }

        info.TotalVirtualMemory.Should().Be(totalVirtual);
        new ComputerInfo().TotalVirtualMemory.Should().Be(totalVirtual);
    }

    // Scenario: total virtual memory is the user-mode address space of the calling process, so it exceeds
    // 4 GB only in a 64-bit process.
    [Fact]
    public void TotalVirtualMemory_MatchesProcessAddressSpace()
    {
        ulong totalVirtual = new ComputerInfo().TotalVirtualMemory;
        const ulong FourGigabytes = 1UL << 32;

        if (Environment.Is64BitProcess)
        {
            totalVirtual.Should().BeGreaterThan(FourGigabytes);
        }
        else
        {
            totalVirtual.Should().BeLessThanOrEqualTo(FourGigabytes);
        }
    }

    [Fact]
    public void OSFullName()
    {
        ComputerInfo info = new();
        string fullName = info.OSFullName;
        fullName.Should().NotBeNullOrEmpty();
        RuntimeInformation.OSDescription.Should().Be(fullName);
    }
}
