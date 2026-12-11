// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.Serialization;

namespace System.Drawing.Design.Tests;

/// <summary>
///  Verifies that the public formatter interface does not persist toolbox items.
/// </summary>
public class ToolboxItemFormatterTests
{
    [StaFact]
    public void GetObjectData_WithValidSerializationInfo_ThrowsPlatformNotSupportedException()
    {
        // A toolbox item cannot be persisted through ISerializable even with valid metadata.
        ISerializable item = new ToolboxItem { DisplayName = "Toolbox item" };
        SerializationInfo info = new(typeof(ToolboxItem), new FormatterConverter());

        Assert.Throws<PlatformNotSupportedException>(() => item.GetObjectData(info, default));
        Assert.Equal(0, info.MemberCount);
    }

    [StaFact]
    public void GetObjectData_WithSerializeOverride_ThrowsWithoutCallingOverride()
    {
        // A derived item's protected serialization hook does not enable public formatter persistence.
        CustomToolboxItem item = new();
        SerializationInfo info = new(typeof(CustomToolboxItem), new FormatterConverter());

        Assert.Throws<PlatformNotSupportedException>(() => ((ISerializable)item).GetObjectData(info, default));
        Assert.False(item.SerializeCalled);
        Assert.Equal(0, info.MemberCount);
    }

    /// <summary>
    ///  Detects dispatch to the protected formatter compatibility hook.
    /// </summary>
    private sealed class CustomToolboxItem : ToolboxItem
    {
        public bool SerializeCalled { get; private set; }

        protected override void Serialize(SerializationInfo info, StreamingContext context)
            => SerializeCalled = true;
    }
}
