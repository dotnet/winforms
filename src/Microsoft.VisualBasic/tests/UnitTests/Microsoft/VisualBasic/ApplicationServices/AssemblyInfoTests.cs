// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

namespace Microsoft.VisualBasic.ApplicationServices.Tests;

public class AssemblyInfoTests
{
    [Fact]
    public void Constructor_ArgumentNullException()
    {
        Action action = () => new AssemblyInfo(null);
        action.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [MemberData(nameof(AssemblyProperties_TestData))]
    public void AssemblyProperties(Assembly assembly)
    {
        AssemblyInfo assemblyInfo = new(assembly);
        var assemblyName = assembly.GetName();
        assemblyInfo.AssemblyName.Should().Be(assemblyName.Name);
        assemblyInfo.DirectoryPath.Should().Be(Path.GetDirectoryName(assembly.Location));
        assemblyInfo.CompanyName.Should().Be(GetAttributeValue<AssemblyCompanyAttribute>(assembly, attr => attr.Company));
        assemblyInfo.Copyright.Should().Be(GetAttributeValue<AssemblyCopyrightAttribute>(assembly, attr => attr.Copyright));
        assemblyInfo.Description.Should().Be(GetAttributeValue<AssemblyDescriptionAttribute>(assembly, attr => attr.Description));
        assemblyInfo.ProductName.Should().Be(GetAttributeValue<AssemblyProductAttribute>(assembly, attr => attr.Product));
        assemblyInfo.Title.Should().Be(GetAttributeValue<AssemblyTitleAttribute>(assembly, attr => attr.Title));
        assemblyInfo.Trademark.Should().Be(GetAttributeValue<AssemblyTrademarkAttribute>(assembly, attr => attr.Trademark));
        assemblyInfo.Version.Should().Be(assemblyName.Version);
    }

    public static IEnumerable<TheoryDataRow<Assembly>> AssemblyProperties_TestData()
    {
        yield return new(typeof(object).Assembly);
        yield return new(Assembly.GetExecutingAssembly());
    }

    [Fact]
    public void AssemblyProperties_MissingAttributes_ReturnEmptyStrings()
    {
        // An assembly with no metadata attributes returns empty strings for each optional value.
        AssemblyInfo assemblyInfo = new(CreateDynamicAssembly());

        assemblyInfo.CompanyName.Should().BeEmpty();
        assemblyInfo.Copyright.Should().BeEmpty();
        assemblyInfo.Description.Should().BeEmpty();
        assemblyInfo.ProductName.Should().BeEmpty();
        assemblyInfo.Title.Should().BeEmpty();
        assemblyInfo.Trademark.Should().BeEmpty();
    }

    [Fact]
    public void Trademark_AttributePresent_ReturnsAttributeValue()
    {
        // A supplied trademark is returned instead of the empty fallback.
        const string Trademark = "AssemblyInfo test trademark";
        AssemblyBuilder assembly = CreateDynamicAssembly();
        assembly.SetCustomAttribute(new CustomAttributeBuilder(
            typeof(AssemblyTrademarkAttribute).GetConstructor([typeof(string)]),
            [Trademark]));
        AssemblyInfo assemblyInfo = new(assembly);

        assemblyInfo.Trademark.Should().Be(Trademark);
    }

    [Fact]
    public void LoadedAssemblies()
    {
        // A read-only snapshot stays unchanged when an assembly is later loaded in another context.
        var executingAssembly = Assembly.GetExecutingAssembly();
        AssemblyInfo assemblyInfo = new(executingAssembly);
        IList<Assembly> snapshot = assemblyInfo.LoadedAssemblies;
        snapshot.Should().Contain(executingAssembly);
        Action removeAssembly = () => snapshot.Remove(executingAssembly);
        removeAssembly.Should().Throw<NotSupportedException>();

        AssemblyLoadContext loadContext = new(name: null, isCollectible: true);
        try
        {
            AssemblyBuilder laterAssembly;
            using (loadContext.EnterContextualReflection())
            {
                laterAssembly = CreateDynamicAssembly();
            }

            snapshot.Should().NotContain(assembly => assembly.FullName == laterAssembly.FullName);
            assemblyInfo.LoadedAssemblies.Should().Contain(assembly =>
                assembly.FullName == laterAssembly.FullName && AssemblyLoadContext.GetLoadContext(assembly) == loadContext);
        }
        finally
        {
            loadContext.Unload();
        }
    }

    [Fact]
    public void StackTrace()
    {
        // Reading the same instance from different call sites reports the current stack each time.
        AssemblyInfo assemblyInfo = new(Assembly.GetExecutingAssembly());
        ReadFirstStackTrace(assemblyInfo).Should().Contain(nameof(ReadFirstStackTrace));
        ReadSecondStackTrace(assemblyInfo).Should().Contain(nameof(ReadSecondStackTrace));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string ReadFirstStackTrace(AssemblyInfo assemblyInfo) => assemblyInfo.StackTrace;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string ReadSecondStackTrace(AssemblyInfo assemblyInfo) => assemblyInfo.StackTrace;

    [Fact]
    public void WorkingSet()
    {
        // Property is independent of the actual assembly.
        AssemblyInfo assemblyInfo = new(Assembly.GetExecutingAssembly());
        long workingSet = assemblyInfo.WorkingSet;
        workingSet.Should().BeGreaterThan(0);
    }

    private static string GetAttributeValue<TAttribute>(Assembly assembly, Func<TAttribute, string> getAttributeValue)
        where TAttribute : Attribute
    {
        var attribute = (TAttribute)assembly.GetCustomAttribute(typeof(TAttribute));
        return (attribute is null) ? "" : getAttributeValue(attribute);
    }

    private static AssemblyBuilder CreateDynamicAssembly()
        => AssemblyBuilder.DefineDynamicAssembly(
            new AssemblyName($"{nameof(AssemblyInfoTests)}_{Guid.NewGuid():N}"),
            AssemblyBuilderAccess.RunAndCollect);
}
