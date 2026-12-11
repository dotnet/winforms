// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.Design;
using System.Reflection;
using Moq;

namespace System.Drawing.Design.Tests;

/// <summary>
///  Tests toolbox identity, host type lookup, and ordered collection operations.
/// </summary>
public class ToolboxItemIdentityAndCollectionTests
{
    private const string Alias = "ToolboxTests.ComponentAlias";

    [Theory]
    [InlineData("Version=1.0.0.0, Culture=neutral, PublicKeyToken=null", true)]
    [InlineData("Version=2.0.0.0, Culture=neutral, PublicKeyToken=null", false)]
    [InlineData("Version=1.0.0.0, Culture=fr, PublicKeyToken=null", false)]
    [InlineData("Version=1.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089", false)]
    public void ToolboxItem_Equality_UsesFullAssemblyIdentity(string assemblyIdentity, bool equal)
    {
        // Distinct items with the same identity share a hash; changing any part of the assembly identity breaks equality.
        ToolboxItem first = new()
        {
            TypeName = "Widgets.Toggle",
            DisplayName = "Toggle switch",
            AssemblyName = new AssemblyName("Widgets, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null")
        };
        ToolboxItem second = new()
        {
            TypeName = first.TypeName,
            DisplayName = first.DisplayName,
            AssemblyName = new AssemblyName($"Widgets, {assemblyIdentity}")
        };

        Assert.Equal(equal, first.Equals(second));
        Assert.Equal(equal, second.Equals(first));
        if (equal)
        {
            Assert.Equal(first.GetHashCode(), second.GetHashCode());
        }

        Assert.Equal("Toggle switch", first.ToString());
    }

    [StaFact]
    public void ToolboxItem_GetType_PrefersHostAssemblyWithoutAddingReference()
    {
        // A type in the host-supplied assembly wins without requesting a name lookup or adding a reference.
        Type componentType = typeof(ToolboxItemIdentityAndCollectionTests);
        Assembly assembly = componentType.Assembly;
        const string AssemblyAlias = "ToolboxTests.AssemblyAlias";
        Mock<ITypeResolutionService> resolver = new(MockBehavior.Strict);
        resolver.Setup(service => service.GetAssembly(It.Is<AssemblyName>(name => name.Name == AssemblyAlias)))
            .Returns(assembly);
        using DesignSurface surface = new();
        var host = surface.GetRequiredService<IDesignerHost>();
        host.AddService(typeof(ITypeResolutionService), resolver.Object);
        ToolboxItem item = new() { AssemblyName = new AssemblyName(AssemblyAlias), TypeName = componentType.FullName! };

        Assert.Same(componentType, item.GetType(host));
    }

    [StaTheory]
    [InlineData(false, typeof(bool))]
    [InlineData(true, typeof(bool))]
    [InlineData(true, null)]
    public void ToolboxItem_GetType_HostLookupAfterAssemblyMiss(bool assemblyFound, Type? expected)
    {
        // An unavailable assembly or absent type delegates to the resolver; a resolver miss stays unresolved.
        string typeName = expected is null ? typeof(ToolboxItem).AssemblyQualifiedName! : Alias;
        AssemblyName assemblyName = typeof(int).Assembly.GetName();
        Mock<ITypeResolutionService> resolver = new(MockBehavior.Strict);
        resolver.Setup(service => service.GetAssembly(It.Is<AssemblyName>(name => name.FullName == assemblyName.FullName)))
            .Returns(assemblyFound ? typeof(int).Assembly : null);
        resolver.Setup(service => service.GetType(typeName)).Returns(expected);
        using DesignSurface surface = new();
        var host = surface.GetRequiredService<IDesignerHost>();
        host.AddService(typeof(ITypeResolutionService), resolver.Object);
        ToolboxItem item = new() { AssemblyName = assemblyName, TypeName = typeName };

        Assert.Same(expected, item.GetType(host));
        resolver.Verify(
            service => service.GetAssembly(It.Is<AssemblyName>(name => name.FullName == assemblyName.FullName)),
            Times.Once());
        resolver.Verify(service => service.GetType(typeName), Times.Once());
    }

    [StaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ToolboxItem_GetType_HostWithoutResolverFallsBackToRuntime(bool missingAssembly, bool missingType)
    {
        // Without a host resolver, lookup can use the named assembly or fall back to CLR name resolution.
        Type expected = missingAssembly ? typeof(int) : typeof(ToolboxItemIdentityAndCollectionTests);
        using DesignSurface surface = new();
        var host = surface.GetRequiredService<IDesignerHost>();
        ToolboxItem item = new()
        {
            AssemblyName = missingAssembly ? new AssemblyName("ToolboxTests.MissingAssembly") : expected.Assembly.GetName(),
            TypeName = missingType ? Alias : expected.FullName!
        };

        Assert.Same(missingType ? null : expected, item.GetType(host));
    }

    [StaFact]
    public void ToolboxItem_GetType_HostLookupWithoutAssemblyKeepsResolverMiss()
    {
        // The resolver's miss stays final for a non-reference lookup, even for a CLR-resolvable name.
        string typeName = typeof(int).FullName!;
        Mock<ITypeResolutionService> resolver = new(MockBehavior.Strict);
        resolver.Setup(service => service.GetType(typeName)).Returns((Type?)null);
        using DesignSurface surface = new();
        var host = surface.GetRequiredService<IDesignerHost>();
        host.AddService(typeof(ITypeResolutionService), resolver.Object);
        ToolboxItem item = new() { TypeName = typeName };

        Assert.Null(item.GetType(host));
        resolver.Verify(service => service.GetType(typeName), Times.Once());
    }

    [StaTheory]
    [InlineData(Alias, typeof(bool))]
    [InlineData("System.Int32", null)]
    public void ToolboxItem_GetType_ReferencesExplicitAssemblyBeforeResolvingName(string typeName, Type? expected)
    {
        // A reference request registers the named assembly before lookup, even when the resolver finds no type.
        AssemblyName assemblyName = typeof(bool).Assembly.GetName();
        Mock<ITypeResolutionService> resolver = new(MockBehavior.Strict);
        MockSequence sequence = new();
        resolver.InSequence(sequence).Setup(service => service.ReferenceAssembly(assemblyName));
        resolver.InSequence(sequence).Setup(service => service.GetType(typeName)).Returns(expected);
        using DesignSurface surface = new();
        var host = surface.GetRequiredService<IDesignerHost>();
        host.AddService(typeof(ITypeResolutionService), resolver.Object);

        Assert.Same(expected, new LookupToolboxItem().ResolveWithReference(host, assemblyName, typeName));
        resolver.Verify(service => service.ReferenceAssembly(assemblyName), Times.Once());
        resolver.Verify(service => service.GetType(typeName), Times.Once());
    }

    [StaTheory]
    [InlineData(Alias, typeof(bool), typeof(bool))]
    [InlineData("System.Int32", null, typeof(int))]
    [InlineData(Alias, null, null)]
    public void ToolboxItem_GetType_ReferencesResolvedAssemblyOnlyOnSuccess(string typeName, Type? serviceResult, Type? expected)
    {
        // Without an explicit assembly, reference the resolved type's assembly only after finding a type.
        Mock<ITypeResolutionService> resolver = new(MockBehavior.Strict);
        MockSequence sequence = new();
        resolver.InSequence(sequence).Setup(service => service.GetType(typeName)).Returns(serviceResult);
        if (expected is not null)
        {
            string assemblyIdentity = expected.Assembly.FullName!;
            resolver.InSequence(sequence).Setup(
                service => service.ReferenceAssembly(It.Is<AssemblyName>(name => name.FullName == assemblyIdentity)));
        }

        using DesignSurface surface = new();
        var host = surface.GetRequiredService<IDesignerHost>();
        host.AddService(typeof(ITypeResolutionService), resolver.Object);

        Assert.Same(expected, new LookupToolboxItem().ResolveWithReference(host, null, typeName));
        resolver.Verify(service => service.GetType(typeName), Times.Once());
        resolver.Verify(service => service.ReferenceAssembly(It.IsAny<AssemblyName>()), expected is null ? Times.Never() : Times.Once());
    }

    [Fact]
    public void ToolboxItemCollection_ConstructorsAndCopyTo_PreserveOrderAndReferences()
    {
        // Both constructors retain the original sequence, and copying at an offset leaves the surrounding slots alone.
        ToolboxItem first = new() { DisplayName = "First" };
        ToolboxItem second = new() { DisplayName = "Second" };
        ToolboxItem sentinel = new();
        ToolboxItem[] source = [first, second];
        ToolboxItemCollection original = new(source);
        source[0] = sentinel;
        ToolboxItemCollection copy = new(original);

        foreach (ToolboxItemCollection collection in new[] { original, copy })
        {
            Assert.Equal(2, collection.Count);
            Assert.Same(first, collection[0]);
            Assert.Same(second, collection[1]);
            Assert.Collection(collection.Cast<ToolboxItem>(), item => Assert.Same(first, item), item => Assert.Same(second, item));

            ToolboxItem[] destination = [sentinel, sentinel, sentinel, sentinel];
            collection.CopyTo(destination, 1);
            Assert.Same(sentinel, destination[0]);
            Assert.Same(first, destination[1]);
            Assert.Same(second, destination[2]);
            Assert.Same(sentinel, destination[3]);
        }
    }

    [Fact]
    public void ToolboxItemCollection_Lookup_FindsFirstEqualItem()
    {
        // Lookup uses value equality and returns the first matching index even with multiple equal items.
        ToolboxItem first = new() { DisplayName = "Other" };
        ToolboxItem match = new() { DisplayName = "Match" };
        ToolboxItem duplicate = new() { DisplayName = "Match" };
        ToolboxItem probe = new() { DisplayName = "Match" };
        ToolboxItem[] items = [first, match, duplicate];
        ToolboxItemCollection collection = new(items);

        Assert.True(collection.Contains(probe));
        Assert.Equal(1, collection.IndexOf(probe));
    }

    [Fact]
    public void ToolboxItemCollection_EmptyCollection_CopiesNoItemsAndHasNoFirstItem()
    {
        // Empty collections can copy to the end of a destination, but have no item at index zero.
        ToolboxItemCollection collection = new(Array.Empty<ToolboxItem>());
        ToolboxItem sentinel = new();
        ToolboxItem[] destination = [sentinel];

        Assert.Empty(collection);
        Assert.Throws<ArgumentOutOfRangeException>(() => collection[0]);
        collection.CopyTo(destination, destination.Length);
        Assert.Same(sentinel, destination[0]);
    }

    [Fact]
    public void ToolboxItemCollection_InvalidIndexOrCopyRange_Throws()
    {
        // An invalid index or insufficient copy space fails instead of returning or dropping items.
        ToolboxItem[] items = [new(), new()];
        ToolboxItemCollection collection = new(items);
        ToolboxItem[] destination = new ToolboxItem[2];

        Assert.Throws<ArgumentOutOfRangeException>(() => collection[-1]);
        Assert.Throws<ArgumentOutOfRangeException>(() => collection[collection.Count]);
        Assert.Throws<ArgumentOutOfRangeException>(() => collection.CopyTo(destination, -1));
        Assert.Throws<ArgumentException>(() => collection.CopyTo(destination, 1));
    }

    /// <summary>
    ///  Exposes the reference-adding type lookup without creating components.
    /// </summary>
    private sealed class LookupToolboxItem : ToolboxItem
    {
        public Type? ResolveWithReference(IDesignerHost host, AssemblyName? assemblyName, string typeName)
            => GetType(host, assemblyName, typeName, reference: true);
    }
}
