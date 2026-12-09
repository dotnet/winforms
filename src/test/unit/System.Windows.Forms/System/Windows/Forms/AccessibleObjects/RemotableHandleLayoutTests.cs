// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Accessibility;

namespace System.Windows.Forms.Tests.AccessibleObjects;

public unsafe class RemotableHandleLayoutTests
{
    // wireHWND context markers from wtypes.h ("WdtH" and "WdtR" read as little-endian Int32).
    private const int WDT_INPROC_CALL = 0x48746457;
    private const int WDT_REMOTE_CALL = 0x52746457;

    private const int ExpectedHandleSize = 8;
    private const int ExpectedUnionSize = 4;

    [Fact]
    public void RemotableHandle_TypeMetadata_MatchesGeneratedSequentialLayout()
    {
        // The handle wrapper must remain the tlbimp-generated public sealed ANSI value type with
        // sequential layout, pack 4 and no explicit size so native wire handles keep their legacy shape.
        Type type = typeof(_RemotableHandle);

        type.Assembly.GetName().Name.Should().Be("Accessibility");
        type.Namespace.Should().Be("Accessibility");
        type.IsPublic.Should().BeTrue();
        type.IsValueType.Should().BeTrue();
        type.IsSealed.Should().BeTrue();
        type.IsLayoutSequential.Should().BeTrue();
        type.IsExplicitLayout.Should().BeFalse();
        type.IsAnsiClass.Should().BeTrue();

        StructLayoutAttribute layout = type.StructLayoutAttribute!;
        layout.Value.Should().Be(LayoutKind.Sequential);
        layout.Pack.Should().Be(4);
        layout.Size.Should().Be(0);
        layout.CharSet.Should().Be(CharSet.Ansi);
    }

    [Fact]
    public void RemotableHandle_Fields_AreContextThenUnionInDeclarationOrder()
    {
        // Sequential layout follows declaration order, so the context field must precede the union and
        // there must be no other instance or static fields that could shift or extend the native layout.
        FieldInfo[] fields = GetDeclaredFields(typeof(_RemotableHandle));

        fields.Select(f => f.Name).Should().Equal("fContext", "u");
        fields.Should().OnlyContain(f => f.IsPublic && !f.IsStatic && !f.IsInitOnly);
        fields[0].FieldType.Should().Be<int>();
        fields[1].FieldType.Should().Be<__MIDL_IWinTypes_0009>();
        fields.Should().OnlyContain(f => f.GetCustomAttribute<FieldOffsetAttribute>() == null);
        fields.Should().OnlyContain(f => f.GetCustomAttribute<MarshalAsAttribute>() == null);
    }

    [Fact]
    public void RemotableHandleUnion_TypeMetadata_MatchesGeneratedExplicitLayout()
    {
        // The handle union must remain an explicit-layout ANSI value type with pack 4 and a declared
        // size of 4 bytes, matching the MIDL union of the in-process and remote handle representations.
        Type type = typeof(__MIDL_IWinTypes_0009);

        type.Assembly.Should().BeSameAs(typeof(_RemotableHandle).Assembly);
        type.Namespace.Should().Be("Accessibility");
        type.IsPublic.Should().BeTrue();
        type.IsValueType.Should().BeTrue();
        type.IsSealed.Should().BeTrue();
        type.IsExplicitLayout.Should().BeTrue();
        type.IsLayoutSequential.Should().BeFalse();
        type.IsAnsiClass.Should().BeTrue();

        StructLayoutAttribute layout = type.StructLayoutAttribute!;
        layout.Value.Should().Be(LayoutKind.Explicit);
        layout.Pack.Should().Be(4);
        layout.Size.Should().Be(ExpectedUnionSize);
        layout.CharSet.Should().Be(CharSet.Ansi);
    }

    [Fact]
    public void RemotableHandleUnion_Fields_OverlapAtOffsetZeroAsInt32()
    {
        // Both union arms are 32-bit integers at offset 0 on every architecture; a pointer-sized arm or a
        // nonzero offset would change the wire size and break native callers.
        FieldInfo[] fields = GetDeclaredFields(typeof(__MIDL_IWinTypes_0009));

        // Declaration order doesn't affect an explicit layout, so only the set of names is fixed.
        fields.Select(f => f.Name).Should().BeEquivalentTo("hInproc", "hRemote");
        fields.Should().OnlyContain(f => f.IsPublic && !f.IsStatic && !f.IsInitOnly);
        fields.Should().OnlyContain(f => f.FieldType == typeof(int));
        fields.Should().OnlyContain(f => f.GetCustomAttribute<FieldOffsetAttribute>()!.Value == 0);
        fields.Should().OnlyContain(f => f.GetCustomAttribute<MarshalAsAttribute>() == null);
    }

    [Fact]
    public void RemotableHandle_NativeAndManagedSizes_AreFixedOnEveryArchitecture()
    {
        // The marshaled and in-memory layouts must agree and must not depend on pointer size, because the
        // generated types contain only Int32 fields with pack 4.
        Marshal.SizeOf<_RemotableHandle>().Should().Be(ExpectedHandleSize);
        Marshal.SizeOf(typeof(_RemotableHandle)).Should().Be(ExpectedHandleSize);
        Marshal.SizeOf(default(_RemotableHandle)).Should().Be(ExpectedHandleSize);
        Unsafe.SizeOf<_RemotableHandle>().Should().Be(ExpectedHandleSize);
        sizeof(_RemotableHandle).Should().Be(ExpectedHandleSize);

        Marshal.SizeOf<__MIDL_IWinTypes_0009>().Should().Be(ExpectedUnionSize);
        Marshal.SizeOf(typeof(__MIDL_IWinTypes_0009)).Should().Be(ExpectedUnionSize);
        Unsafe.SizeOf<__MIDL_IWinTypes_0009>().Should().Be(ExpectedUnionSize);
        sizeof(__MIDL_IWinTypes_0009).Should().Be(ExpectedUnionSize);
    }

    [Fact]
    public void RemotableHandle_FieldOffsets_PlaceContextBeforeUnion()
    {
        // Native code reads the context at byte 0 and the handle union at byte 4; both union arms alias the
        // same four bytes.
        Marshal.OffsetOf<_RemotableHandle>(nameof(_RemotableHandle.fContext)).Should().Be(0);
        Marshal.OffsetOf<_RemotableHandle>(nameof(_RemotableHandle.u)).Should().Be(4);
        Marshal.OffsetOf(typeof(_RemotableHandle), nameof(_RemotableHandle.u)).Should().Be(4);

        Marshal.OffsetOf<__MIDL_IWinTypes_0009>(nameof(__MIDL_IWinTypes_0009.hInproc)).Should().Be(0);
        Marshal.OffsetOf<__MIDL_IWinTypes_0009>(nameof(__MIDL_IWinTypes_0009.hRemote)).Should().Be(0);

        _RemotableHandle handle = default;
        byte* start = (byte*)&handle;
        ((byte*)&handle.fContext - start).Should().Be(0);
        ((byte*)&handle.u - start).Should().Be(4);
        ((byte*)&handle.u.hInproc - start).Should().Be(4);
        ((byte*)&handle.u.hRemote - start).Should().Be(4);
    }

    [Fact]
    public void RemotableHandle_OffsetOfUnknownField_Throws()
    {
        // Only the generated field names exist; asking for a field that a hand edit might introduce or rename
        // must fail rather than report a layout.
        Action handle = () => Marshal.OffsetOf<_RemotableHandle>("hInproc");
        Action union = () => Marshal.OffsetOf<__MIDL_IWinTypes_0009>("fContext");

        handle.Should().Throw<ArgumentException>();
        union.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void RemotableHandle_IsBlittableAndUnmanaged()
    {
        // The types contain no references, so they can be pinned and passed to native code without copying.
        RuntimeHelpers.IsReferenceOrContainsReferences<_RemotableHandle>().Should().BeFalse();
        RuntimeHelpers.IsReferenceOrContainsReferences<__MIDL_IWinTypes_0009>().Should().BeFalse();

        _RemotableHandle value = new() { fContext = WDT_INPROC_CALL };
        GCHandle pinned = GCHandle.Alloc(value, GCHandleType.Pinned);
        try
        {
            Marshal.ReadInt32(pinned.AddrOfPinnedObject()).Should().Be(WDT_INPROC_CALL);
        }
        finally
        {
            pinned.Free();
        }
    }

    public static TheoryData<int, int> ContextAndHandleValues => new()
    {
        { WDT_INPROC_CALL, 0x00010010 },
        { WDT_REMOTE_CALL, 0x00020020 },
        { 0, 0 },
        { -1, int.MinValue },
        { int.MaxValue, -1 },
        { int.MinValue, int.MaxValue }
    };

    [Theory]
    [MemberData(nameof(ContextAndHandleValues))]
    public void RemotableHandle_StructureToPtr_WritesContextThenHandleBits(int context, int handleValue)
    {
        // Marshaling a handle to native memory must write exactly eight bytes, the context then the handle,
        // with sign bits preserved and no bytes beyond the structure touched.
        const byte Sentinel = 0xCC;

        // Guard the fixed-size buffer so a layout regression fails cleanly instead of overrunning the stack.
        Marshal.SizeOf<_RemotableHandle>().Should().Be(ExpectedHandleSize);
        int bufferSize = ExpectedHandleSize + 4;
        byte* buffer = stackalloc byte[bufferSize];
        new Span<byte>(buffer, bufferSize).Fill(Sentinel);

        _RemotableHandle value = new() { fContext = context, u = new() { hInproc = handleValue } };
        Marshal.StructureToPtr(value, (nint)buffer, fDeleteOld: false);

        Marshal.ReadInt32((nint)buffer, 0).Should().Be(context);
        Marshal.ReadInt32((nint)buffer, 4).Should().Be(handleValue);
        new Span<byte>(buffer + ExpectedHandleSize, 4).ToArray().Should().OnlyContain(b => b == Sentinel);
    }

    [Theory]
    [MemberData(nameof(ContextAndHandleValues))]
    public void RemotableHandle_PtrToStructure_ReadsContextAndAliasedHandle(int context, int handleValue)
    {
        // A native wire handle read back into managed code exposes the same bits through both union arms.
        Marshal.SizeOf<_RemotableHandle>().Should().Be(ExpectedHandleSize);
        Unsafe.SizeOf<_RemotableHandle>().Should().Be(ExpectedHandleSize);
        byte* buffer = stackalloc byte[ExpectedHandleSize];
        Marshal.WriteInt32((nint)buffer, 0, context);
        Marshal.WriteInt32((nint)buffer, 4, handleValue);

        _RemotableHandle value = Marshal.PtrToStructure<_RemotableHandle>((nint)buffer);

        value.fContext.Should().Be(context);
        value.u.hInproc.Should().Be(handleValue);
        value.u.hRemote.Should().Be(handleValue);
        Unsafe.As<_RemotableHandle, long>(ref value).Should().Be(*(long*)buffer);
    }

    [Theory]
    [MemberData(nameof(ContextAndHandleValues))]
    public void RemotableHandleUnion_WritingOneArm_IsVisibleThroughTheOther(int remote, int inproc)
    {
        // The in-process and remote handle fields share storage, so the last write wins for both arms.
        Unsafe.SizeOf<__MIDL_IWinTypes_0009>().Should().Be(ExpectedUnionSize);
        __MIDL_IWinTypes_0009 union = new() { hRemote = remote };
        union.hInproc.Should().Be(remote);

        union.hInproc = inproc;
        union.hRemote.Should().Be(inproc);
        Unsafe.As<__MIDL_IWinTypes_0009, int>(ref union).Should().Be(inproc);
    }

    private static FieldInfo[] GetDeclaredFields(Type type) =>
        [.. type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .OrderBy(f => f.MetadataToken)];
}
