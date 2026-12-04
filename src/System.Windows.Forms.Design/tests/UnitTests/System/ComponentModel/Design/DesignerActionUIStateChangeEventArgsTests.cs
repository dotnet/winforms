// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

namespace System.ComponentModel.Design.Tests;

public class DesignerActionUIStateChangeEventArgsTests
{
    public static IEnumerable<TheoryDataRow<object, DesignerActionUIStateChangeType>> Ctor_Object_DesignerActionUIStateChangeType_TestData()
    {
        yield return new(null, DesignerActionUIStateChangeType.Show - 1);
        yield return new(new object(), DesignerActionUIStateChangeType.Show);
    }

    [Theory]
    [MemberData(nameof(Ctor_Object_DesignerActionUIStateChangeType_TestData))]
    public void Ctor_Object_DesignerActionUIStateChangeType(object relatedObject, DesignerActionUIStateChangeType changeType)
    {
        DesignerActionUIStateChangeEventArgs e = new(relatedObject, changeType);
        Assert.Same(relatedObject, e.RelatedObject);
        Assert.Equal(changeType, e.ChangeType);
    }
}
