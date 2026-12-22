// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.Collections;

namespace System.ComponentModel.Design.Serialization.Tests;

public class ObjectStatementCollectionIdentityTests
{
    // Scenario: null owners are rejected by every entry point that takes an owner or a collection of owners.
    [Fact]
    public void ObjectStatementCollection_NullArguments_Throw()
    {
        ObjectStatementCollection statements = new StatementContext().StatementCollection;

        Assert.Throws<ArgumentNullException>("owner", () => statements.Populate((object)null!));
        Assert.Throws<ArgumentNullException>("statementOwners", () => statements.Populate((ICollection)null!));
        Assert.Throws<ArgumentNullException>("statementOwner", () => statements[null!]);
        Assert.Throws<ArgumentNullException>("statementOwner", () => statements.ContainsKey(null!));
    }

    // Scenario: an owner that was never populated has no statement bucket, both before and after other owners
    // are added.
    [Fact]
    public void ObjectStatementCollection_UnpopulatedOwner_HasNoBucket()
    {
        ObjectStatementCollection statements = new StatementContext().StatementCollection;
        object owner = new();

        Assert.Null(statements[owner]);
        Assert.False(statements.ContainsKey(owner));

        statements.Populate(new object());

        Assert.Null(statements[owner]);
        Assert.False(statements.ContainsKey(owner));
    }

    // Scenario: populating an owner creates its bucket lazily on first access; later lookups return that same
    // collection, so statements added through the indexer stay associated with the owner.
    [Fact]
    public void ObjectStatementCollection_PopulatedOwner_ReturnsStableBucket()
    {
        ObjectStatementCollection statements = new StatementContext().StatementCollection;
        object owner = new();

        statements.Populate(owner);

        Assert.True(statements.ContainsKey(owner));
        CodeStatementCollection bucket = Assert.IsType<CodeStatementCollection>(statements[owner]);
        Assert.Empty(bucket);

        CodeCommentStatement statement = new("owner statement");
        bucket.Add(statement);

        Assert.Same(bucket, statements[owner]);
        Assert.Same(statement, Assert.Single(statements[owner]!));
    }

    // Scenario: owners are matched by reference. Distinct objects that compare equal get separate buckets, and
    // an equal object that was not populated does not see another owner's bucket.
    [Fact]
    public void ObjectStatementCollection_EqualDistinctOwners_UseSeparateBuckets()
    {
        ObjectStatementCollection statements = new StatementContext().StatementCollection;
        EqualOwner first = new("same");
        EqualOwner second = new("same");
        EqualOwner unpopulated = new("same");
        Assert.Equal(first, second);
        Assert.Equal(first, unpopulated);

        statements.Populate(first);
        statements.Populate(second);

        CodeStatementCollection firstBucket = statements[first]!;
        CodeStatementCollection secondBucket = statements[second]!;
        Assert.NotSame(firstBucket, secondBucket);

        firstBucket.Add(new CodeCommentStatement("first"));
        Assert.Empty(secondBucket);

        Assert.Null(statements[unpopulated]);
        Assert.False(statements.ContainsKey(unpopulated));
        AssertKeys(statements, first, second);
    }

    // Scenario: boxed value types are owners only through the populated box; a different box holding the same
    // value is a different owner.
    [Fact]
    public void ObjectStatementCollection_BoxedValueOwner_MatchesOnlySameBox()
    {
        ObjectStatementCollection statements = new StatementContext().StatementCollection;
        object boxed = 42;
        object otherBox = 42;

        statements.Populate(boxed);

        Assert.NotNull(statements[boxed]);
        Assert.Null(statements[otherBox]);
        Assert.False(statements.ContainsKey(otherBox));
    }

    // Scenario: populating an owner again before its bucket exists is ignored, so the owner appears once.
    [Fact]
    public void ObjectStatementCollection_PopulateDuplicateBeforeAccess_IsIgnored()
    {
        ObjectStatementCollection statements = new StatementContext().StatementCollection;
        object owner = new();

        statements.Populate(owner);
        statements.Populate(owner);

        AssertKeys(statements, owner);
    }

    // Scenario: once an owner's bucket has been created, populating that owner again is an error and the
    // existing bucket and its statements are kept.
    [Fact]
    public void ObjectStatementCollection_PopulateDuplicateAfterAccess_ThrowsAndKeepsBucket()
    {
        ObjectStatementCollection statements = new StatementContext().StatementCollection;
        object owner = new();
        statements.Populate(owner);
        CodeStatementCollection bucket = statements[owner]!;
        CodeCommentStatement statement = new("kept");
        bucket.Add(statement);

        Assert.Throws<InvalidOperationException>(() => statements.Populate(owner));
        Assert.Throws<InvalidOperationException>(() => statements.Populate(new[] { owner }));

        Assert.Same(bucket, statements[owner]);
        Assert.Same(statement, Assert.Single(bucket));
        AssertKeys(statements, owner);
    }

    // Scenario: checking membership creates the owner's bucket, so populating that owner again afterwards is
    // treated as a duplicate of an existing bucket and rejected.
    [Fact]
    public void ObjectStatementCollection_PopulateDuplicateAfterContainsKey_Throws()
    {
        ObjectStatementCollection statements = new StatementContext().StatementCollection;
        object owner = new();
        statements.Populate(owner);

        Assert.True(statements.ContainsKey(owner));
        Assert.Throws<InvalidOperationException>(() => statements.Populate(owner));
        AssertKeys(statements, owner);
    }

    // Scenario: populating from a collection adds owners in order and ignores repeated references, while
    // equal-but-distinct owners are each added.
    [Fact]
    public void ObjectStatementCollection_PopulateCollection_AddsDistinctReferencesInOrder()
    {
        ObjectStatementCollection statements = new StatementContext().StatementCollection;
        EqualOwner first = new("same");
        EqualOwner second = new("same");
        object third = new();

        statements.Populate(new object[] { first, second, first, third, second });

        AssertKeys(statements, first, second, third);
    }

    // Scenario: a null entry in the owner collection stops population; owners before it remain registered and
    // owners after it are not.
    [Fact]
    public void ObjectStatementCollection_PopulateCollectionWithNull_ThrowsAfterEarlierOwners()
    {
        ObjectStatementCollection statements = new StatementContext().StatementCollection;
        object before = new();
        object after = new();

        Assert.Throws<ArgumentNullException>("owner", () => statements.Populate(new[] { before, null, after }));

        Assert.True(statements.ContainsKey(before));
        Assert.False(statements.ContainsKey(after));
    }

    // Scenario: enumeration yields each owner with its bucket in population order, creating buckets on demand
    // and returning the same collections the indexer returns. Both enumerator surfaces agree.
    [Fact]
    public void ObjectStatementCollection_Enumerate_ReturnsOwnersAndBuckets()
    {
        ObjectStatementCollection statements = new StatementContext().StatementCollection;
        object first = new();
        object second = new();
        statements.Populate(first);
        statements.Populate(second);
        CodeStatementCollection secondBucket = statements[second]!;

        IDictionaryEnumerator enumerator = statements.GetEnumerator();

        Assert.True(enumerator.MoveNext());
        Assert.Same(first, enumerator.Key);
        CodeStatementCollection firstBucket = Assert.IsType<CodeStatementCollection>(enumerator.Value);
        Assert.Empty(firstBucket);
        Assert.Same(firstBucket, statements[first]);
        Assert.Equal(enumerator.Entry, Assert.IsType<DictionaryEntry>(enumerator.Current));

        Assert.True(enumerator.MoveNext());
        Assert.Same(second, enumerator.Key);
        Assert.Same(secondBucket, enumerator.Value);

        Assert.False(enumerator.MoveNext());

        DictionaryEntry[] entries = ((IEnumerable)statements).Cast<DictionaryEntry>().ToArray();
        Assert.Equal(2, entries.Length);
        Assert.Same(first, entries[0].Key);
        Assert.Same(firstBucket, entries[0].Value);
        Assert.Same(second, entries[1].Key);
        Assert.Same(secondBucket, entries[1].Value);
    }

    // Scenario: the enumerator has no current entry before MoveNext or for an empty collection; Reset returns
    // it to the first owner.
    [Fact]
    public void ObjectStatementCollection_Enumerator_InvalidPositionsThrowAndResetRestarts()
    {
        ObjectStatementCollection empty = new StatementContext().StatementCollection;
        IDictionaryEnumerator emptyEnumerator = empty.GetEnumerator();
        Assert.False(emptyEnumerator.MoveNext());
        Assert.Throws<InvalidOperationException>(() => emptyEnumerator.Entry);

        ObjectStatementCollection statements = new StatementContext().StatementCollection;
        object owner = new();
        statements.Populate(owner);
        IDictionaryEnumerator enumerator = statements.GetEnumerator();

        Assert.Throws<InvalidOperationException>(() => enumerator.Entry);
        Assert.Throws<InvalidOperationException>(() => enumerator.Current);
        Assert.Throws<InvalidOperationException>(() => enumerator.Key);
        Assert.Throws<InvalidOperationException>(() => enumerator.Value);

        Assert.True(enumerator.MoveNext());
        Assert.False(enumerator.MoveNext());

        enumerator.Reset();
        Assert.True(enumerator.MoveNext());
        Assert.Same(owner, enumerator.Key);
    }

    // Scenario: adding a new owner invalidates an existing enumerator, while repeated population of a known
    // owner and on-demand bucket creation do not.
    [Fact]
    public void ObjectStatementCollection_Enumerator_InvalidatedOnlyByNewOwner()
    {
        ObjectStatementCollection statements = new StatementContext().StatementCollection;
        object first = new();
        object second = new();
        statements.Populate(first);
        statements.Populate(second);

        IDictionaryEnumerator enumerator = statements.GetEnumerator();
        statements.Populate(first);
        _ = statements[second];
        Assert.True(enumerator.MoveNext());
        Assert.Same(first, enumerator.Key);

        statements.Populate(new object());
        Assert.Throws<InvalidOperationException>(() => enumerator.Entry);
    }

    // Scenario: when an owner is serialized to an expression, its statements go to that owner's bucket only if
    // that exact instance was populated, whether the serializer writes them to the context stack or returns
    // them. An equal but unpopulated object's statements go to the surrounding statement collection, and the
    // context stack is restored afterwards.
    [Theory]
    [InlineData(StatementOutput.WriteToContext)]
    [InlineData(StatementOutput.ReturnStatement)]
    [InlineData(StatementOutput.ReturnCollection)]
    public void SerializeToExpression_StatementContext_RoutesStatementsByOwnerIdentity(StatementOutput output)
    {
        DesignerSerializationManager serializationManager = new();
        using IDisposable session = serializationManager.CreateSession();
        IDesignerSerializationManager manager = serializationManager;
        manager.AddSerializationProvider(new EqualOwnerSerializerProvider(output));
        ExpressionProbe probe = new();
        EqualOwner populated = new("same");
        EqualOwner unpopulated = new("same");
        CodeStatementCollection outer = [];
        StatementContext statementContext = new();
        statementContext.StatementCollection.Populate(populated);

        manager.Context.Push(outer);
        manager.Context.Push(statementContext);
        try
        {
            CodeExpression? populatedExpression = probe.SerializeToExpressionProbe(manager, populated);
            Assert.Same(statementContext, manager.Context.Current);
            Assert.Empty(outer);

            CodeExpression? unpopulatedExpression = probe.SerializeToExpressionProbe(manager, unpopulated);
            Assert.Same(statementContext, manager.Context.Current);

            if (output != StatementOutput.WriteToContext)
            {
                Assert.Null(populatedExpression);
                Assert.Null(unpopulatedExpression);
            }
            else
            {
                Assert.IsType<CodePrimitiveExpression>(populatedExpression);
                Assert.IsType<CodePrimitiveExpression>(unpopulatedExpression);
            }
        }
        finally
        {
            manager.Context.Pop();
            manager.Context.Pop();
        }

        CodeCommentStatement owned = Assert.IsType<CodeCommentStatement>(Assert.Single(statementContext.StatementCollection[populated]!));
        Assert.Same(populated, owned.UserData[typeof(EqualOwner)]);
        CodeCommentStatement surrounding = Assert.IsType<CodeCommentStatement>(Assert.Single(outer));
        Assert.Same(unpopulated, surrounding.UserData[typeof(EqualOwner)]);
        Assert.False(statementContext.StatementCollection.ContainsKey(unpopulated));
        Assert.Empty(serializationManager.Errors);
    }

    private static void AssertKeys(ObjectStatementCollection statements, params object[] expected)
    {
        object[] keys = ((IEnumerable)statements).Cast<DictionaryEntry>().Select(entry => entry.Key).ToArray();
        Assert.Equal(expected.Length, keys.Length);
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.Same(expected[i], keys[i]);
        }
    }

    private sealed class EqualOwner(string value)
    {
        public string Value { get; } = value;

        public override bool Equals(object? obj) => obj is EqualOwner other && other.Value == Value;

        public override int GetHashCode() => Value.GetHashCode();
    }

    public enum StatementOutput
    {
        WriteToContext,
        ReturnStatement,
        ReturnCollection
    }

    private sealed class EqualOwnerSerializer(StatementOutput output) : CodeDomSerializer
    {
        public override object Serialize(IDesignerSerializationManager manager, object value)
        {
            CodeCommentStatement statement = new(((EqualOwner)value).Value);
            statement.UserData[typeof(EqualOwner)] = value;
            switch (output)
            {
                case StatementOutput.ReturnStatement:
                    return statement;
                case StatementOutput.ReturnCollection:
                    return new CodeStatementCollection { statement };
            }

            CodeStatementCollection statements = Assert.IsType<CodeStatementCollection>(manager.Context[typeof(CodeStatementCollection)]);
            statements.Add(statement);
            return new CodePrimitiveExpression(((EqualOwner)value).Value);
        }
    }

    private sealed class EqualOwnerSerializerProvider(StatementOutput output) : IDesignerSerializationProvider
    {
        private readonly EqualOwnerSerializer _serializer = new(output);

        public object? GetSerializer(IDesignerSerializationManager manager, object? currentSerializer, Type? objectType, Type serializerType) =>
            objectType == typeof(EqualOwner) && serializerType == typeof(CodeDomSerializer) ? _serializer : null;
    }

    private sealed class ExpressionProbe : CodeDomSerializer
    {
        public CodeExpression? SerializeToExpressionProbe(IDesignerSerializationManager manager, object value) =>
            SerializeToExpression(manager, value);
    }
}
