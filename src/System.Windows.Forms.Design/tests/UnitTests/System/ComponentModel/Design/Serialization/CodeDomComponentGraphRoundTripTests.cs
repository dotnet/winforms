// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.CodeDom.Compiler;
using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Resources;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.VisualBasic;
using Microsoft.CSharp;
using Microsoft.VisualBasic;

namespace System.ComponentModel.Design.Serialization.Tests;

/// <summary>
///  Verifies that designer CodeDOM and resource metadata can reconstruct a component graph.
/// </summary>
public class CodeDomComponentGraphRoundTripTests
{
    private const string RootName = "GeneratedGraph";
    private const string FirstNodeName = "firstNode";
    private const string SecondNodeName = "secondNode";
    private const string FirstValue = "first \"quoted\" value";
    private const string SecondValue = "second value";
    private const string RootNote = "root design note";
    private const string FirstNote = "child design note";
    private const string MissingType = "MissingGraphComponent";
    private const string MissingProperty = "MissingGraphProperty";
    private const string MissingField = "MissingGraphField";

    [StaFact]
    public void ComponentGraph_RoundTrip_PreservesReferencesValuesAndDesignMetadata()
    {
        // Reload the generated statements and design metadata into a fresh component container.
        using InMemoryResourceService resources = new();
        CodeTypeDeclaration declaration = SerializeGraph(resources);

        var fields = declaration.Members.OfType<CodeMemberField>();
        Assert.Equal([FirstNodeName, SecondNodeName], fields.Select(field => field.Name).Order(StringComparer.Ordinal));

        var assignments = GetInitializeStatements(declaration).OfType<CodeAssignStatement>().ToArray();
        foreach (string fieldName in new[] { FirstNodeName, SecondNodeName })
        {
            var construction = Assert.Single(assignments, assignment =>
                assignment.Left is CodeFieldReferenceExpression { TargetObject: CodeThisReferenceExpression } field
                && field.FieldName == fieldName);
            var creation = Assert.IsType<CodeObjectCreateExpression>(construction.Right);
            Assert.Equal(typeof(GraphComponent).FullName, creation.CreateType.BaseType);
        }

        var primaryAssignment = Assert.Single(assignments, assignment =>
            assignment.Left is CodePropertyReferenceExpression
            {
                TargetObject: CodeThisReferenceExpression,
                PropertyName: nameof(GraphComponent.Primary)
            });
        var primaryReference = Assert.IsType<CodeFieldReferenceExpression>(primaryAssignment.Right);
        Assert.IsType<CodeThisReferenceExpression>(primaryReference.TargetObject);
        Assert.Equal(FirstNodeName, primaryReference.FieldName);
        Assert.DoesNotContain(assignments, assignment =>
            assignment.Left is CodePropertyReferenceExpression { PropertyName: nameof(GraphComponent.DesignNote) });

        using ResXResourceReader reader = resources.GetReader();
        Assert.Empty(reader);
        IDictionaryEnumerator metadata = reader.GetMetadataEnumerator();
        Dictionary<string, object?> entries = [];
        while (metadata.MoveNext())
        {
            entries.Add(Assert.IsType<string>(metadata.Key), metadata.Value);
        }

        Assert.Equal(2, entries.Count);
        Assert.Equal(RootNote, entries[$"$this.{nameof(GraphComponent.DesignNote)}"]);
        Assert.Equal(FirstNote, entries[$"{FirstNodeName}.{nameof(GraphComponent.DesignNote)}"]);

        using Container container = new();
        DesignerSerializationManager manager = CreateManager(container, resources);
        using IDisposable session = manager.CreateSession();
        GraphComponent root = DeserializeGraph(manager, declaration);

        Assert.Empty(manager.Errors);
        Assert.Equal(3, container.Components.Count);
        Assert.Same(container.Components[RootName], root);
        Assert.Same(container.Components[FirstNodeName], root.Primary);
        Assert.Same(container.Components[SecondNodeName], root.Secondary);
        AssertGraph(root);
        Assert.Equal(RootNote, root.DesignNote);
        Assert.Equal(FirstNote, root.Primary!.DesignNote);
        Assert.Null(root.Secondary!.DesignNote);
    }

    [StaTheory]
    [InlineData(MissingType)]
    [InlineData(MissingProperty)]
    [InlineData(MissingField)]
    public void ComponentGraph_Deserialize_InvalidAssignmentReportsErrorAndPreservesGraph(string missingSymbol)
    {
        // A bad assignment must leave the existing reference intact and not stop later assignments.
        using InMemoryResourceService resources = new();
        CodeTypeDeclaration declaration = SerializeGraph(resources);
        CodeStatementCollection statements = GetInitializeStatements(declaration);
        CodeThisReferenceExpression rootReference = new();
        string propertyName = missingSymbol == MissingProperty ? MissingProperty : nameof(GraphComponent.Primary);
        CodeExpression value = missingSymbol switch
        {
            MissingType => new CodeObjectCreateExpression(MissingType),
            MissingProperty => new CodePrimitiveExpression(42),
            MissingField => new CodeFieldReferenceExpression(rootReference, MissingField),
            _ => throw new ArgumentOutOfRangeException(nameof(missingSymbol))
        };

        statements.Add(new CodeAssignStatement(new CodePropertyReferenceExpression(rootReference, propertyName), value));
        statements.Add(new CodeAssignStatement(
            new CodePropertyReferenceExpression(rootReference, nameof(GraphComponent.Secondary)),
            new CodeFieldReferenceExpression(rootReference, FirstNodeName)));

        using Container container = new();
        DesignerSerializationManager manager = CreateManager(container, resources);
        using IDisposable session = manager.CreateSession();
        GraphComponent root = DeserializeGraph(manager, declaration);

        var error = Assert.IsType<CodeDomSerializerException>(Assert.Single(manager.Errors));
        Assert.Contains(missingSymbol, error.Message);
        Assert.Equal(3, container.Components.Count);
        var first = Assert.IsType<GraphComponent>(container.Components[FirstNodeName]);
        var second = Assert.IsType<GraphComponent>(container.Components[SecondNodeName]);
        Assert.Same(first, root.Primary);
        Assert.Same(first, root.Secondary);
        Assert.Same(second, first.Primary);
        Assert.Same(first, second.Primary);
        Assert.Equal(FirstValue, first.Value);
        Assert.Equal(SecondValue, second.Value);
    }

    [StaFact]
    public void ComponentGraph_GeneratedCSharp_ReconstructsRuntimeGraph()
    {
        // Compile the C# output and execute its generated constructor.
        using CSharpCodeProvider provider = new();
        AssertCompiledGraph(provider, (name, source, references) => CSharpCompilation.Create(
            name,
            [CSharpSyntaxTree.ParseText(source)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)));
    }

    [StaFact]
    public void ComponentGraph_GeneratedVisualBasic_ReconstructsRuntimeGraph()
    {
        // Compile the Visual Basic output and execute its generated constructor.
        using VBCodeProvider provider = new();
        AssertCompiledGraph(provider, (name, source, references) => VisualBasicCompilation.Create(
            name,
            [VisualBasicSyntaxTree.ParseText(source)],
            references,
            new VisualBasicCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optionStrict: OptionStrict.On)));
    }

    private static CodeTypeDeclaration SerializeGraph(InMemoryResourceService resources)
    {
        using Container container = new();
        GraphComponent first = new() { Value = FirstValue, DesignNote = FirstNote };
        GraphComponent second = new() { Value = SecondValue, Primary = first };
        first.Primary = second;
        GraphComponent root = new() { Primary = first, Secondary = second, DesignNote = RootNote };
        container.Add(root, RootName);
        container.Add(first, FirstNodeName);
        container.Add(second, SecondNodeName);

        DesignerSerializationManager manager = CreateManager(container, resources);
        using IDisposable session = manager.CreateSession();
        var serializer = GetGraphSerializer(manager);
        CodeTypeDeclaration declaration = serializer.Serialize(manager, root, container.Components);
        Assert.Empty(manager.Errors);

        return declaration;
    }

    private static DesignerSerializationManager CreateManager(Container container, InMemoryResourceService resources)
    {
        ServiceContainer services = new();
        services.AddService(typeof(IResourceService), resources);
        services.AddService(typeof(ITypeResolutionService), new GraphTypeResolutionService());

        return new DesignerSerializationManager(services) { Container = container };
    }

    private static TypeCodeDomSerializer GetGraphSerializer(IDesignerSerializationManager manager)
        => Assert.IsAssignableFrom<TypeCodeDomSerializer>(
            manager.GetSerializer(typeof(GraphComponent), typeof(TypeCodeDomSerializer)));

    private static GraphComponent DeserializeGraph(IDesignerSerializationManager manager, CodeTypeDeclaration declaration)
        => Assert.IsType<GraphComponent>(GetGraphSerializer(manager).Deserialize(manager, declaration));

    private static CodeStatementCollection GetInitializeStatements(CodeTypeDeclaration declaration)
        => Assert.Single(declaration.Members.OfType<CodeMemberMethod>(), method => method.Name == "InitializeComponent").Statements;

    private static void AssertGraph(GraphComponent root)
    {
        var first = Assert.IsType<GraphComponent>(root.Primary);
        var second = Assert.IsType<GraphComponent>(root.Secondary);
        Assert.NotSame(first, second);
        Assert.Same(second, first.Primary);
        Assert.Same(first, second.Primary);
        Assert.Equal(FirstValue, first.Value);
        Assert.Equal(SecondValue, second.Value);
    }

    private static void AssertCompiledGraph(
        CodeDomProvider provider,
        Func<string, string, MetadataReference[], Compilation> compile)
    {
        using InMemoryResourceService resources = new();
        CodeNamespace generatedNamespace = new();
        generatedNamespace.Types.Add(SerializeGraph(resources));
        CodeCompileUnit unit = new();
        unit.Namespaces.Add(generatedNamespace);
        if (provider is VBCodeProvider)
        {
            // Prevent the generated Option Strict directive from overriding the compilation options.
            unit.UserData["AllowLateBound"] = false;
        }

        using StringWriter writer = new(CultureInfo.InvariantCulture);
        provider.GenerateCodeFromCompileUnit(unit, writer, new CodeGeneratorOptions());
        MetadataReference[] references =
        [
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(Assembly.Load("System.Runtime").Location),
            MetadataReference.CreateFromFile(typeof(Component).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(GraphComponent).Assembly.Location)
        ];

        using MemoryStream image = new();
        var result = compile(RootName, writer.ToString(), references)
            .Emit(image, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));

        image.Position = 0;
        AssemblyLoadContext context = new(name: null, isCollectible: true);
        try
        {
            Type generatedType = context.LoadFromStream(image).GetType(RootName, throwOnError: true)!;
            using var root = Assert.IsAssignableFrom<GraphComponent>(Activator.CreateInstance(generatedType, nonPublic: true));
            using GraphComponent? first = root.Primary;
            using GraphComponent? second = root.Secondary;
            AssertGraph(root);
            Assert.Null(root.DesignNote);
            Assert.Null(first!.DesignNote);
        }
        finally
        {
            context.Unload();
        }
    }

    /// <summary>
    ///  An editable nonvisual component that can link to other instances of the same type.
    /// </summary>
    public class GraphComponent : Component
    {
        [DefaultValue(null)]
        public GraphComponent? Primary { get; set; }

        [DefaultValue(null)]
        public GraphComponent? Secondary { get; set; }

        [DefaultValue(null)]
        public string? Value { get; set; }

        [DefaultValue(null)]
        [DesignOnly(true)]
        public string? DesignNote { get; set; }
    }

    /// <summary>
    ///  Resolves the fixture assembly's type names as well as platform types.
    /// </summary>
    private sealed class GraphTypeResolutionService : ITypeResolutionService
    {
        public Assembly? GetAssembly(AssemblyName name)
            => throw new NotSupportedException();

        public Assembly? GetAssembly(AssemblyName name, bool throwOnError)
            => throw new NotSupportedException();

        public string? GetPathOfAssembly(AssemblyName name)
            => throw new NotSupportedException();

        public Type? GetType(string name) => GetType(name, throwOnError: false);

        public Type? GetType(string name, bool throwOnError)
            => GetType(name, throwOnError, ignoreCase: false);

        public Type? GetType(string name, bool throwOnError, bool ignoreCase)
            => Type.GetType(name, throwOnError: false, ignoreCase)
                ?? typeof(GraphComponent).Assembly.GetType(name, throwOnError, ignoreCase);

        public void ReferenceAssembly(AssemblyName name)
            => throw new NotSupportedException();
    }

    /// <summary>
    ///  Stores the designer's invariant ResX metadata without touching the filesystem.
    /// </summary>
    private sealed class InMemoryResourceService : IResourceService, IDisposable
    {
        private readonly MemoryStream _stream = new();

        public IResourceReader? GetResourceReader(CultureInfo info)
        {
            Assert.Equal(CultureInfo.InvariantCulture, info);
            byte[] bytes = _stream.ToArray();

            return bytes.Length == 0 ? null : new ResXResourceReader(new MemoryStream(bytes, writable: false));
        }

        public IResourceWriter GetResourceWriter(CultureInfo info)
        {
            Assert.Equal(CultureInfo.InvariantCulture, info);

            return new ResXResourceWriter(_stream);
        }

        internal ResXResourceReader GetReader()
            => Assert.IsType<ResXResourceReader>(GetResourceReader(CultureInfo.InvariantCulture));

        public void Dispose() => _stream.Dispose();
    }
}
