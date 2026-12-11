// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.Collections;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Formatters.Binary;

namespace System.ComponentModel.Design.Tests;

public class ExceptionCollectionTests
{
    public static IEnumerable<TheoryDataRow<ArrayList>> Ctor_ArrayList_TestData()
    {
        yield return new(null);
        yield return new(new ArrayList());
        yield return new(new ArrayList { new InvalidOperationException(), new InvalidOperationException(), new InvalidOperationException() });

        Exception shared = new InvalidOperationException();
        yield return new(new ArrayList { new ArgumentException(), shared, new ExceptionCollection(new ArrayList()), shared });
    }

    // Scenario: a designer aggregates the exceptions it collected. Every read of Exceptions returns a
    // fresh list holding the same exception instances in their original order, including duplicates,
    // and neither later changes to the caller's list nor edits to a returned list affect the collection.
    [Theory]
    [MemberData(nameof(Ctor_ArrayList_TestData))]
    public void ExceptionCollection_Ctor_ArrayList(ArrayList exceptions)
    {
        object[] expected = exceptions?.ToArray();
        ExceptionCollection collection = new(exceptions);
        if (exceptions is null)
        {
            Assert.Null(collection.Exceptions);
            return;
        }

        AssertSameInOrder(expected, exceptions);
        ArrayList first = collection.Exceptions;
        Assert.NotSame(exceptions, first);
        AssertSameInOrder(expected, first);

        ArrayList second = collection.Exceptions;
        Assert.NotSame(first, second);
        AssertSameInOrder(expected, second);

        exceptions.Add(new TimeoutException());
        exceptions.Reverse();
        first.Clear();
        first.Add(new TimeoutException());

        AssertSameInOrder(expected, second);
        AssertSameInOrder(expected, collection.Exceptions);
        Assert.Single(first);
    }

    private static void AssertSameInOrder(object[] expected, ArrayList actual)
    {
        Assert.Equal(expected.Length, actual.Count);
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.Same(expected[i], actual[i]);
        }
    }

    public static IEnumerable<TheoryDataRow<ArrayList>> Ctor_InvalidEntries_TestData()
    {
        yield return new(new ArrayList { 1, 2, 3 });
        yield return new(new ArrayList { new InvalidOperationException(), "not an exception" });
        yield return new(new ArrayList { new InvalidOperationException(), null });
        yield return new(new ArrayList { null });
    }

    // Scenario: building a collection from a list that contains anything other than exceptions,
    // including null entries or a mix of valid and invalid items, is rejected for the exceptions argument.
    [Theory]
    [MemberData(nameof(Ctor_InvalidEntries_TestData))]
    public void ExceptionCollection_Ctor_ArguementException(ArrayList exceptions)
    {
        ArgumentException ex = Assert.Throws<ArgumentException>(() => new ExceptionCollection(exceptions));
        Assert.Equal("exceptions", ex.ParamName);
    }

    [Theory]
    [BoolData]
    public void ExceptionCollection_Serialize_ThrowsSerializationException(bool formatterEnabled)
    {
        using BinaryFormatterScope formatterScope = new(enable: formatterEnabled);
        using MemoryStream stream = new();
        BinaryFormatter formatter = new();
        ExceptionCollection collection = new(new ArrayList());
        if (formatterEnabled)
        {
            Assert.Throws<SerializationException>(() => formatter.Serialize(stream, collection));
        }
        else
        {
            Assert.Throws<NotSupportedException>(() => formatter.Serialize(stream, collection));
        }
    }

    // Scenario: the obsolete GetObjectData serialization hook is unsupported whatever the collection holds.
    // It throws even when handed a valid SerializationInfo, and writes nothing into it before throwing.
    [Theory]
    [MemberData(nameof(Ctor_ArrayList_TestData))]
    public void ExceptionCollection_GetObjectData_ThrowsPlatformNotSupportedException(ArrayList exceptions)
    {
        ExceptionCollection collection = new(exceptions);
        SerializationInfo info = new(typeof(ExceptionCollection), new FormatterConverter());

        Assert.Throws<PlatformNotSupportedException>(() => collection.GetObjectData(info, new StreamingContext(StreamingContextStates.All)));
        Assert.Equal(0, info.MemberCount);
        Assert.Throws<PlatformNotSupportedException>(() => collection.GetObjectData(null, default));
    }
}
