// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.CodeDom.Compiler;
using System.Globalization;
using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.VisualBasic;
using Microsoft.CSharp;
using Microsoft.VisualBasic;
using Moq;

namespace System.ComponentModel.Design.Serialization.Tests;

/// <summary>
///  Verifies how a type serializer emits and reads initialization code for a root declaration.
/// </summary>
public class RootTypeDeclarationInitializationTests
{
    private const string RootName = "GeneratedRoot";
    private const string DependentName = "zDependent";
    private const string DependencyName = "aDependency";
    private const string InitializeComponent = "InitializeComponent";
    private const string MissingAlias = "Project.MissingRootBase";
    private const string InterfaceAlias = "Project.IRootBase";
    private const string RootAlias = "Project.RootBase";
    private const string AbstractAlias = "Project.AbstractRootBase";

    [StaTheory]
    [BoolData]
    public void Serialize_ComponentConstructor_InitializesFieldsInDependencyOrder(bool visualBasic)
    {
        // The first field depends on a later field; both must be constructed and started before the property write.
        using Container container = new();
        InitializingComponent dependency = new();
        InitializingComponent dependent = new() { Peer = dependency };
        RootComponent root = new() { Child = dependent };
        container.Add(root, RootName);
        container.Add(dependent, DependentName);
        container.Add(dependency, DependencyName);

        using ServiceContainer services = new();
        services.AddService(typeof(ITypeResolutionService), CreateTypeResolver().Object);
        DesignerSerializationManager manager = new(services) { Container = container };
        using IDisposable session = manager.CreateSession();
        CodeTypeDeclaration declaration = GetComponentTypeSerializer(manager).Serialize(manager, root, container.Components);
        Assert.Empty(manager.Errors);

        Assert.Equal(RootName, declaration.Name);
        Assert.Equal(typeof(RootComponent).FullName, Assert.Single(declaration.BaseTypes.Cast<CodeTypeReference>()).BaseType);
        Assert.Collection(
            declaration.Members.OfType<CodeMemberField>(),
            field => AssertComponentField(field, DependentName),
            field => AssertComponentField(field, DependencyName));

        CodeConstructor constructor = Assert.Single(declaration.Members.OfType<CodeConstructor>());
        Assert.Empty(constructor.Parameters);
        var call = Assert.IsType<CodeMethodInvokeExpression>(
            Assert.IsType<CodeExpressionStatement>(Assert.Single(constructor.Statements.Cast<CodeStatement>())).Expression);
        Assert.IsType<CodeThisReferenceExpression>(call.Method.TargetObject);
        Assert.Equal(InitializeComponent, call.Method.MethodName);
        Assert.Empty(call.Parameters);

        CodeMemberMethod initialization = Assert.Single(
            declaration.Members.OfType<CodeMemberMethod>(), method => method.Name == InitializeComponent);
        Assert.Equal(MemberAttributes.Private, initialization.Attributes & MemberAttributes.AccessMask);
        Assert.Empty(initialization.Parameters);
        Assert.Collection(
            GetExecutableStatements(initialization),
            statement => AssertFieldCreation(statement, DependentName, typeof(InitializingComponent)),
            statement => AssertFieldCreation(statement, DependencyName, typeof(InitializingComponent)),
            statement => AssertInitializationCall(statement, DependentName, nameof(ISupportInitialize.BeginInit)),
            statement => AssertInitializationCall(statement, DependencyName, nameof(ISupportInitialize.BeginInit)),
            statement => AssertReferenceAssignment(statement, nameof(InitializingComponent.Peer), DependentName, DependencyName),
            statement => AssertReferenceAssignment(statement, nameof(RootComponent.Child), null, DependentName),
            statement => AssertInitializationCall(statement, DependentName, nameof(ISupportInitialize.EndInit)),
            statement => AssertInitializationCall(statement, DependencyName, nameof(ISupportInitialize.EndInit)));

        AssertCompiledInitialization(declaration, visualBasic);
    }

    [StaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Deserialize_DefaultInitialization_SelectsOnlyParameterlessMember(bool componentSerializer, bool includeParameterless)
    {
        // An overload and an unrelated helper must not be interpreted, even if no eligible initializer remains.
        using Container source = new();
        const int RootValue = 11;
        RootComponent root = new() { Value = RootValue };
        source.Add(root, RootName);

        using ServiceContainer services = new();
        services.AddService(typeof(ITypeResolutionService), CreateTypeResolver().Object);
        DesignerSerializationManager writer = new(services) { Container = source };
        TypeCodeDomSerializer serializer;
        CodeTypeDeclaration declaration;
        using (writer.CreateSession())
        {
            serializer = componentSerializer ? GetComponentTypeSerializer(writer) : new TypeCodeDomSerializer();
            declaration = serializer.Serialize(writer, root, members: null);
            Assert.Empty(writer.Errors);
        }

        CodeMemberMethod initialize = componentSerializer
            ? Assert.Single(declaration.Members.OfType<CodeMemberMethod>(), method => method.Name == InitializeComponent)
            : Assert.IsType<CodeConstructor>(Assert.Single(declaration.Members.Cast<CodeTypeMember>()));
        Assert.Empty(initialize.Parameters);
        CodeMemberMethod overload = componentSerializer ? new CodeMemberMethod { Name = InitializeComponent } : new CodeConstructor();
        overload.Parameters.Add(new CodeParameterDeclarationExpression(typeof(int), "value"));
        overload.Statements.Add(AssignRootValue(22));
        declaration.Members.Insert(0, overload);
        declaration.Members.Add(CreateUnselectedMethod());
        if (!includeParameterless)
        {
            declaration.Members.Remove(initialize);
        }

        using Container destination = new();
        DesignerSerializationManager reader = new(services) { Container = destination };
        using IDisposable session = reader.CreateSession();
        var loaded = Assert.IsType<RootComponent>(serializer.Deserialize(reader, declaration));
        Assert.Same(loaded, destination.Components[RootName]);
        Assert.Equal(includeParameterless ? RootValue : 0, loaded.Value);
        int[] expectedWrites = includeParameterless ? [RootValue] : [];
        Assert.Equal(expectedWrites, loaded.ValueWrites);
        Assert.Null(loaded.Child);
        Assert.Empty(reader.Errors);
    }

    [StaFact]
    public void SerializeAndDeserialize_OverridesRouteInitializationAndResolveRootThroughHost()
    {
        // A derived serializer distributes statements, then reads its selected methods in a different order.
        using Container source = new();
        RootComponent root = new() { Value = 11 };
        RootComponent child = new() { Value = 22 };
        source.Add(root, RootName);
        source.Add(child, DependentName);

        var resolver = CreateTypeResolver();
        using ServiceContainer services = new();
        services.AddService(typeof(ITypeResolutionService), resolver.Object);
        DesignerSerializationManager writer = new(services) { Container = source };
        SplitInitializationSerializer serializer = new();
        CodeTypeDeclaration declaration;
        using (writer.CreateSession())
        {
            declaration = serializer.Serialize(writer, root, source.Components);
            Assert.Empty(writer.Errors);
        }

        CodeMemberMethod[] methods = [.. declaration.Members.OfType<CodeMemberMethod>()];
        Assert.Equal(
            [SplitInitializationSerializer.InitializeChild, SplitInitializationSerializer.InitializeRoot],
            methods.Select(method => method.Name));
        CodeMemberMethod childMethod = methods[0];
        CodeMemberMethod rootMethod = methods[1];
        Assert.Collection(
            GetExecutableStatements(childMethod),
            statement => AssertFieldCreation(statement, DependentName, typeof(RootComponent)),
            statement => AssertValueAssignment(statement, child.Value, DependentName));
        AssertValueAssignment(Assert.Single(GetExecutableStatements(rootMethod)), root.Value, owner: null);

        const int LastSelectedValue = 33;
        childMethod.Statements.Add(AssignRootValue(LastSelectedValue));
        declaration.Members.Add(CreateUnselectedMethod());
        declaration.BaseTypes.Clear();
        declaration.BaseTypes.Add(MissingAlias);
        declaration.BaseTypes.Add(InterfaceAlias);
        declaration.BaseTypes.Add(RootAlias);

        using DesignSurface surface = new(services);
        var host = Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
        DesignerSerializationManager reader = new(surface);
        using IDisposable session = reader.CreateSession();
        var loaded = Assert.IsType<RootComponent>(serializer.Deserialize(reader, declaration));

        Assert.Same(loaded, host.RootComponent);
        Assert.Same(loaded, host.Container.Components[RootName]);
        var loadedChild = Assert.IsType<RootComponent>(host.Container.Components[DependentName]);
        Assert.Equal(LastSelectedValue, loaded.Value);
        Assert.Equal([root.Value, LastSelectedValue], loaded.ValueWrites);
        Assert.Equal(child.Value, loadedChild.Value);
        Assert.Null(loaded.Child);
        Assert.Empty(reader.Errors);
        resolver.Verify(service => service.GetType(MissingAlias), Times.Once);
        resolver.Verify(service => service.GetType(InterfaceAlias), Times.Once);
        resolver.Verify(service => service.GetType(RootAlias), Times.Once);
    }

    [StaTheory]
    [InlineData(MissingAlias)]
    [InlineData(InterfaceAlias)]
    [InlineData(AbstractAlias)]
    public void Deserialize_NoConcreteRootBase_ThrowsBeforeCreatingHostComponent(string alias)
    {
        // A base type that is missing, an interface, or abstract cannot become the designer's root.
        using ServiceContainer services = new();
        services.AddService(typeof(ITypeResolutionService), CreateTypeResolver().Object);
        using DesignSurface surface = new(services);
        var host = Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
        DesignerSerializationManager manager = new(surface);
        using IDisposable session = manager.CreateSession();
        CodeTypeDeclaration declaration = new(RootName) { BaseTypes = { alias } };

        TypeCodeDomSerializer serializer = new();
        var error = Assert.Throws<CodeDomSerializerException>(() => serializer.Deserialize(manager, declaration));
        Assert.Contains(alias == AbstractAlias ? typeof(Stream).FullName! : alias, error.Message);
        Assert.Null(host.RootComponent);
        Assert.Empty(host.Container.Components);
    }

    private static TypeCodeDomSerializer GetComponentTypeSerializer(DesignerSerializationManager manager)
        => Assert.IsAssignableFrom<TypeCodeDomSerializer>(manager.GetSerializer(typeof(RootComponent), typeof(TypeCodeDomSerializer)));

    private static Mock<ITypeResolutionService> CreateTypeResolver()
    {
        Mock<ITypeResolutionService> resolver = new();
        resolver.Setup(service => service.GetType(It.IsAny<string>())).Returns((string name) => name switch
        {
            RootAlias => typeof(RootComponent),
            InterfaceAlias => typeof(IDisposable),
            AbstractAlias => typeof(Stream),
            _ when name == typeof(ISupportInitialize).FullName => typeof(ISupportInitialize),
            _ => Type.GetType(name)
        });

        return resolver;
    }

    private static CodeAssignStatement AssignRootValue(int value)
        => new(new CodePropertyReferenceExpression(new CodeThisReferenceExpression(), nameof(RootComponent.Value)), new CodePrimitiveExpression(value));

    private static CodeMemberMethod CreateUnselectedMethod()
        => new()
        {
            Name = "Unselected",
            Statements =
            {
                new CodeAssignStatement(
                    new CodePropertyReferenceExpression(new CodeThisReferenceExpression(), nameof(RootComponent.Child)),
                    new CodeObjectCreateExpression(typeof(InitializingComponent)))
            }
        };

    private static IEnumerable<CodeStatement> GetExecutableStatements(CodeMemberMethod method)
        => method.Statements.Cast<CodeStatement>().Where(statement => statement is not CodeCommentStatement);

    private static void AssertComponentField(CodeMemberField field, string name)
    {
        Assert.Equal(name, field.Name);
        Assert.Equal(typeof(InitializingComponent).FullName, field.Type.BaseType);
        Assert.Equal(MemberAttributes.Private, field.Attributes & MemberAttributes.AccessMask);
    }

    private static void AssertFieldReference(CodeExpression expression, string name)
    {
        var field = Assert.IsType<CodeFieldReferenceExpression>(expression);
        Assert.IsType<CodeThisReferenceExpression>(field.TargetObject);
        Assert.Equal(name, field.FieldName);
    }

    private static void AssertFieldCreation(CodeStatement statement, string name, Type type)
    {
        var assignment = Assert.IsType<CodeAssignStatement>(statement);
        AssertFieldReference(assignment.Left, name);
        var creation = Assert.IsType<CodeObjectCreateExpression>(assignment.Right);
        Assert.Equal(type.FullName, creation.CreateType.BaseType);
    }

    private static void AssertInitializationCall(CodeStatement statement, string name, string methodName)
    {
        var call = Assert.IsType<CodeMethodInvokeExpression>(Assert.IsType<CodeExpressionStatement>(statement).Expression);
        Assert.Equal(methodName, call.Method.MethodName);
        var target = Assert.IsType<CodeCastExpression>(call.Method.TargetObject);
        Assert.Equal(typeof(ISupportInitialize).FullName, target.TargetType.BaseType);
        AssertFieldReference(target.Expression, name);
    }

    private static void AssertReferenceAssignment(CodeStatement statement, string propertyName, string? owner, string value)
    {
        var assignment = Assert.IsType<CodeAssignStatement>(statement);
        AssertPropertyReference(assignment.Left, propertyName, owner);
        AssertFieldReference(assignment.Right, value);
    }

    private static void AssertValueAssignment(CodeStatement statement, int value, string? owner)
    {
        var assignment = Assert.IsType<CodeAssignStatement>(statement);
        AssertPropertyReference(assignment.Left, nameof(RootComponent.Value), owner);
        Assert.Equal(value, Assert.IsType<CodePrimitiveExpression>(assignment.Right).Value);
    }

    private static void AssertPropertyReference(CodeExpression expression, string name, string? owner)
    {
        var property = Assert.IsType<CodePropertyReferenceExpression>(expression);
        Assert.Equal(name, property.PropertyName);
        if (owner is null)
        {
            Assert.IsType<CodeThisReferenceExpression>(property.TargetObject);
        }
        else
        {
            AssertFieldReference(property.TargetObject, owner);
        }
    }

    private static void AssertCompiledInitialization(CodeTypeDeclaration declaration, bool visualBasic)
    {
        CodeNamespace generatedNamespace = new() { Types = { declaration } };
        CodeCompileUnit unit = new() { Namespaces = { generatedNamespace } };
        unit.UserData["AllowLateBound"] = false;
        using CodeDomProvider provider = visualBasic ? new VBCodeProvider() : new CSharpCodeProvider();
        using StringWriter writer = new(CultureInfo.InvariantCulture);
        provider.GenerateCodeFromCompileUnit(unit, writer, new CodeGeneratorOptions());
        string source = writer.ToString();

        Assembly[] assemblies =
        [
            typeof(object).Assembly,
            Assembly.Load("System.Runtime"),
            typeof(Component).Assembly,
            typeof(ISupportInitialize).Assembly,
            typeof(RootComponent).Assembly
        ];
        MetadataReference[] references = [.. assemblies.Distinct().Select(assembly => MetadataReference.CreateFromFile(assembly.Location))];
        Compilation compilation = visualBasic
            ? VisualBasicCompilation.Create(
                RootName, [VisualBasicSyntaxTree.ParseText(source)], references,
                new VisualBasicCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optionStrict: OptionStrict.On))
            : CSharpCompilation.Create(
                RootName, [CSharpSyntaxTree.ParseText(source)], references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        using MemoryStream image = new();
        var result = compilation.Emit(image, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
        image.Position = 0;

        AssemblyLoadContext context = new(name: null, isCollectible: true);
        try
        {
            Type generatedType = context.LoadFromStream(image).GetType(RootName, throwOnError: true)!;
            using var root = Assert.IsAssignableFrom<RootComponent>(Activator.CreateInstance(generatedType, nonPublic: true));
            using var dependent = Assert.IsType<InitializingComponent>(root.Child);
            using var dependency = Assert.IsType<InitializingComponent>(dependent.Peer);
            Assert.NotSame(dependent, dependency);
            Assert.True(dependent.PeerAssignedDuringInitialization);
            Assert.False(dependent.IsInitializing);
            Assert.False(dependency.IsInitializing);
        }
        finally
        {
            context.Unload();
        }
    }

    /// <summary>
    ///  Supplies an editable nonvisual root that generated C# and VB types can inherit.
    /// </summary>
    [Designer(typeof(NonVisualRootDesigner), typeof(IRootDesigner))]
    public class RootComponent : Component
    {
        [DefaultValue(0)]
        public int Value
        {
            get => field;
            set
            {
                field = value;
                ValueWrites.Add(value);
            }
        }

        internal List<int> ValueWrites { get; } = [];

        [DefaultValue(null)]
        public InitializingComponent? Child { get; set; }
    }

    /// <summary>
    ///  Records whether a component and its dependency were initializing when linked.
    /// </summary>
    public class InitializingComponent : Component, ISupportInitialize
    {
        [DefaultValue(null)]
        public InitializingComponent? Peer
        {
            get => field;
            set
            {
                field = value;
                PeerAssignedDuringInitialization = IsInitializing && value is { IsInitializing: true };
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool PeerAssignedDuringInitialization { get; private set; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool IsInitializing { get; private set; }

        void ISupportInitialize.BeginInit() => IsInitializing = true;

        void ISupportInitialize.EndInit() => IsInitializing = false;
    }

    /// <summary>
    ///  Lets the designer host load the root without creating any visual designer services.
    /// </summary>
    private sealed class NonVisualRootDesigner : ComponentDesigner, IRootDesigner
    {
        public ViewTechnology[] SupportedTechnologies => [ViewTechnology.Default];

        public object GetView(ViewTechnology technology)
            => throw new NotSupportedException();
    }

    /// <summary>
    ///  Routes the root and its child to separate methods and loads the root's method first.
    /// </summary>
    private sealed class SplitInitializationSerializer : TypeCodeDomSerializer
    {
        internal const string InitializeRoot = "LoadRoot";
        internal const string InitializeChild = "LoadChild";

        /// <inheritdoc/>
        protected override CodeMemberMethod GetInitializeMethod(IDesignerSerializationManager manager, CodeTypeDeclaration declaration, object value)
            => new() { Name = manager.GetName(value) == declaration.Name ? InitializeRoot : InitializeChild };

        /// <inheritdoc/>
        protected override CodeMemberMethod[] GetInitializeMethods(IDesignerSerializationManager manager, CodeTypeDeclaration declaration)
        {
            CodeMemberMethod[] methods = [.. declaration.Members.OfType<CodeMemberMethod>()];

            return
            [
                methods.Single(method => method.Name == InitializeRoot),
                methods.Single(method => method.Name == InitializeChild)
            ];
        }
    }
}
