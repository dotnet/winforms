// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.CodeDom.Compiler;
using System.Collections;
using System.ComponentModel;
using System.ComponentModel.Design;
using System.ComponentModel.Design.Serialization;
using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Resources;
using System.Runtime.ExceptionServices;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.VisualBasic;
using Microsoft.CSharp;
using Microsoft.DotNet.RemoteExecutor;
using Microsoft.VisualBasic;
using Moq;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Verifies that generated initialization preserves control parentage and balances layout.
/// </summary>
public class ControlGraphLayoutSerializationTests
{
    private const string GeneratedType = "GeneratedControlGraph";
    private const string ParentName = "parentPanel";
    private const string LeafName = "leafLabel";
    private const string SiblingName = "siblingLabel";
    private const string InheritedName = "privateBaseChild";
    private const string LeafText = "Auto-sized child";

    // The root always brackets initialization; a non-root does so only for eligible children.
    [StaTheory]
    [InlineData(ChildKind.None, false, false)]
    [InlineData(ChildKind.Unsited, false, false)]
    [InlineData(ChildKind.InheritedReadOnly, false, false)]
    [InlineData(ChildKind.Sited, true, false)]
    [InlineData(ChildKind.AutoSized, true, true)]
    [InlineData(ChildKind.DesignerRequested, true, true)]
    public void Serialize_EmitsLayoutCallsForEligibleControls(ChildKind kind, bool suspendParent, bool performParent)
    {
        using DesignSurface surface = CreateSurface();
        var host = Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
        var root = Assert.IsType<GraphRoot>(host.RootComponent);
        using LayoutFixtureControl parent = new() { Kind = kind };
        using Label child = new() { AutoSize = kind == ChildKind.AutoSized };
        TypeDescriptionProvider? provider = null;
        try
        {
            if (kind == ChildKind.InheritedReadOnly)
            {
                // The inherited parent must already contain its base child when the designer snapshots Controls.
                provider = TypeDescriptor.AddAttributes(child, InheritanceAttribute.InheritedReadOnly);
                parent.Controls.Add(child);
            }

            host.Container.Add(parent, ParentName);
            Assert.IsType<LayoutFixtureDesigner>(host.GetDesigner(parent));
            if (kind != ChildKind.None)
            {
                if (kind != ChildKind.Unsited)
                {
                    host.Container.Add(child, LeafName);
                }

                if (kind != ChildKind.InheritedReadOnly)
                {
                    parent.Controls.Add(child);
                }
            }

            CodeStatementCollection statements = GetStatements(Serialize(surface, host, root));
            AssertLayoutCalls(statements, controlName: null, suspend: true, perform: false);
            AssertLayoutCalls(statements, ParentName, suspendParent, performParent);
            AssertLayoutCalls(statements, LeafName, suspend: false, perform: false);
            if (suspendParent)
            {
                AssertAdds(statements, ParentName, LeafName);
            }
            else
            {
                Assert.Empty(CollectionCalls(statements, ParentName));
            }
        }
        finally
        {
            if (provider is not null)
            {
                TypeDescriptor.RemoveProvider(provider, child);
            }
        }
    }

    // In a localized graph, only emitted children get named hierarchy entries and additions.
    [StaFact]
    public void Serialize_MixedGraph_PreservesLayoutOrderAndHierarchyResources()
    {
        using MemoryStream resourceImage = new();
        using ServiceContainer services = new();
        services.AddService(typeof(IResourceService), new HierarchyResourceService(resourceImage));
        AssertGraphStatements(SerializeMixedGraph(services));

        using ResXResourceReader reader = new(new MemoryStream(resourceImage.ToArray()));
        Dictionary<string, object?> hierarchy = reader.Cast<DictionaryEntry>()
            .Where(entry => Assert.IsType<string>(entry.Key).StartsWith(">>", StringComparison.Ordinal))
            .ToDictionary(entry => Assert.IsType<string>(entry.Key), entry => entry.Value, StringComparer.Ordinal);

        Assert.Equal(14, hierarchy.Count);
        Assert.Equal(GeneratedType, hierarchy[">>$this.Name"]);
        Assert.Equal(typeof(GraphRoot).AssemblyQualifiedName, hierarchy[">>$this.Type"]);
        AssertHierarchyEntry(hierarchy, ParentName, typeof(Control), "$this", 1);
        AssertHierarchyEntry(hierarchy, SiblingName, typeof(Label), "$this", 0);
        AssertHierarchyEntry(hierarchy, LeafName, typeof(Label), ParentName, 0);
    }

    // Both language providers must generate executable initialization that keeps the base child once.
    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Serialize_MixedGraph_GeneratedCodeRestoresChildren(bool visualBasic)
    {
        CodeNamespace codeNamespace = new();
        codeNamespace.Types.Add(SerializeMixedGraph());
        CodeCompileUnit unit = new();
        unit.Namespaces.Add(codeNamespace);
        unit.UserData["AllowLateBound"] = false;
        using CodeDomProvider provider = visualBasic ? new VBCodeProvider() : new CSharpCodeProvider();
        using StringWriter source = new(CultureInfo.InvariantCulture);
        provider.GenerateCodeFromCompileUnit(unit, source, new CodeGeneratorOptions());

        using RemoteInvokeHandle invocation = RemoteExecutor.Invoke(
            static (language, encodedSource) => CompileAndAssertGraphOnSta(language, encodedSource),
            visualBasic.ToString(),
            Convert.ToBase64String(Encoding.UTF8.GetBytes(source.ToString())));
    }

    // A delegated load failure must still resume pending layout on every suspended control.
    [StaFact]
    public void Deserialize_DelegateThrows_ResumesLayoutForAllControls()
    {
        using Container container = new();
        using Control first = new();
        using Control second = new();
        using Component nonControl = new();
        container.Add(first);
        container.Add(nonControl);
        container.Add(second);

        int firstLayouts = 0;
        int secondLayouts = 0;
        first.Layout += (_, _) => firstLayouts++;
        second.Layout += (_, _) => secondLayouts++;

        Mock<IDesignerSerializationManager> manager = new();
        Mock<CodeDomSerializer> serializer = new();
        object code = new();
        InvalidOperationException failure = new("Load failed.");
        manager.Setup(m => m.GetService(typeof(IContainer))).Returns(container);
        manager.Setup(m => m.GetSerializer(typeof(Component), typeof(CodeDomSerializer))).Returns(serializer.Object);
        serializer.Setup(s => s.Deserialize(manager.Object, code)).Returns(() =>
        {
            first.PerformLayout();
            second.PerformLayout();
            Assert.Equal(0, firstLayouts);
            Assert.Equal(0, secondLayouts);
            throw failure;
        });

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(
            () => new ControlCodeDomSerializer().Deserialize(manager.Object, code)));
        Assert.Equal(1, firstLayouts);
        Assert.Equal(1, secondLayouts);
    }

    private static DesignSurface CreateSurface(IServiceProvider? services = null)
    {
        DesignSurface surface = new(services);
        surface.BeginLoad(typeof(GraphRoot));
        Assert.Empty(surface.LoadErrors);
        Assert.True(surface.IsLoaded);

        return surface;
    }

    private static CodeTypeDeclaration SerializeMixedGraph(IServiceProvider? services = null)
    {
        using DesignSurface surface = CreateSurface(services);
        var host = Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
        var root = Assert.IsType<GraphRoot>(host.RootComponent);
        root.Localizable = services is not null;
        TypeDescriptionProvider inherited = TypeDescriptor.AddAttributes(root.BaseChild, InheritanceAttribute.InheritedReadOnly);
        using Control parent = new();
        using Label leaf = new() { AutoSize = true, Text = LeafText };
        using Label sibling = new();
        using NestedContainer nested = new(parent);
        using Label nestedChild = new();
        try
        {
            host.Container.Add(root.BaseChild, InheritedName);
            host.Container.Add(parent, ParentName);
            host.Container.Add(sibling, SiblingName);
            host.Container.Add(leaf, LeafName);
            nested.Add(nestedChild, "implementationChild");
            parent.Controls.Add(leaf);
            root.Controls.Add(parent);
            root.Controls.Add(sibling);
            root.Controls.SetChildIndex(sibling, 0);
            root.Controls.SetChildIndex(parent, 1);

            // The nested site is a design-time detail, not an independently generated component.
            parent.Controls.Add(nestedChild);
            return Serialize(surface, host, root);
        }
        finally
        {
            TypeDescriptor.RemoveProvider(inherited, root.BaseChild);
        }
    }

    private static CodeTypeDeclaration Serialize(DesignSurface surface, IDesignerHost host, GraphRoot root)
    {
        DesignerSerializationManager manager = new(surface) { Container = host.Container };
        using IDisposable session = manager.CreateSession();
        ((IDesignerSerializationManager)manager).SetName(root, GeneratedType);
        var serializer = Assert.IsAssignableFrom<TypeCodeDomSerializer>(
            manager.GetSerializer(typeof(GraphRoot), typeof(TypeCodeDomSerializer)));
        CodeTypeDeclaration declaration = serializer.Serialize(manager, root, host.Container.Components);
        Assert.Empty(manager.Errors);

        return declaration;
    }

    private static CodeStatementCollection GetStatements(CodeTypeDeclaration declaration)
        => Assert.Single(declaration.Members.OfType<CodeMemberMethod>(), method => method.Name == "InitializeComponent").Statements;

    private static void AssertGraphStatements(CodeTypeDeclaration declaration)
    {
        Assert.Equal(
            [LeafName, ParentName, SiblingName],
            declaration.Members.OfType<CodeMemberField>().Select(field => field.Name).Order(StringComparer.Ordinal));
        CodeStatementCollection statements = GetStatements(declaration);
        AssertLayoutCalls(statements, controlName: null, suspend: true, perform: false);
        AssertLayoutCalls(statements, ParentName, suspend: true, perform: true);
        AssertLayoutCalls(statements, LeafName, suspend: false, perform: false);
        AssertLayoutCalls(statements, SiblingName, suspend: false, perform: false);
        AssertAdds(statements, ParentName, LeafName);
        AssertAdds(statements, controlName: null, SiblingName, ParentName);

        var parentLayout = LayoutCalls(statements, ParentName).ToArray();
        var rootLayout = LayoutCalls(statements, controlName: null).ToArray();
        int parentResume = parentLayout[1].Index;
        Assert.True(parentLayout[2].Index < rootLayout[1].Index, "The child container must finish layout before the root resumes.");
        var attachParent = Assert.Single(MethodCalls(statements), item =>
            IsCollectionCall(item.Call, controlName: null)
            && item.Call.Method.MethodName == nameof(Control.ControlCollection.Add)
            && IsControlReference(item.Call.Parameters[0], ParentName));
        Assert.InRange(attachParent.Index, parentLayout[0].Index + 1, parentResume - 1);

        var autoSizeAssignment = Assert.Single(statements.Cast<CodeStatement>().OfType<CodeAssignStatement>(),
            assignment => assignment.Left is CodePropertyReferenceExpression property
                && property.PropertyName == nameof(Control.AutoSize)
                && IsControlReference(property.TargetObject, LeafName));
        Assert.InRange(statements.IndexOf(autoSizeAssignment), parentLayout[0].Index + 1, parentResume - 1);

        CodeMethodInvokeExpression[] moves = [.. CollectionCalls(statements, controlName: null)
            .Where(call => call.Method.MethodName == nameof(Control.ControlCollection.SetChildIndex))];
        Assert.Collection(moves, move => AssertMove(move, ParentName), move => AssertMove(move, SiblingName));
    }

    private static void AssertLayoutCalls(CodeStatementCollection statements, string? controlName, bool suspend, bool perform)
    {
        var calls = LayoutCalls(statements, controlName).ToArray();
        if (!suspend)
        {
            Assert.Empty(calls);
            return;
        }

        Assert.Equal(perform ? 3 : 2, calls.Length);
        Assert.Equal(nameof(Control.SuspendLayout), calls[0].Call.Method.MethodName);
        Assert.Empty(calls[0].Call.Parameters);
        Assert.Equal(nameof(Control.ResumeLayout), calls[1].Call.Method.MethodName);
        var resumeArgument = Assert.IsType<CodePrimitiveExpression>(Assert.Single(calls[1].Call.Parameters));
        Assert.False(Assert.IsType<bool>(resumeArgument.Value));

        if (perform)
        {
            Assert.Equal(nameof(Control.PerformLayout), calls[2].Call.Method.MethodName);
            Assert.Empty(calls[2].Call.Parameters);
            Assert.Equal(calls[1].Index + 1, calls[2].Index);
        }

        foreach ((CodeMethodInvokeExpression call, int index) in MethodCalls(statements))
        {
            if (IsCollectionCall(call, controlName))
            {
                Assert.InRange(index, calls[0].Index + 1, calls[1].Index - 1);
            }
        }
    }

    private static void AssertAdds(CodeStatementCollection statements, string? controlName, params string[] expectedChildren)
    {
        CodeMethodInvokeExpression[] adds = [.. CollectionCalls(statements, controlName)
            .Where(call => call.Method.MethodName is nameof(Control.ControlCollection.Add) or nameof(Control.ControlCollection.AddRange))];
        Assert.Equal(expectedChildren.Length, adds.Length);
        for (int i = 0; i < expectedChildren.Length; i++)
        {
            Assert.Equal(nameof(Control.ControlCollection.Add), adds[i].Method.MethodName);
            AssertControlReference(Assert.Single(adds[i].Parameters.Cast<CodeExpression>()), expectedChildren[i]);
        }
    }

    private static void AssertMove(CodeMethodInvokeExpression move, string name)
    {
        Assert.Equal(2, move.Parameters.Count);
        AssertControlReference(move.Parameters[0], name);
        Assert.Equal(0, Assert.IsType<CodePrimitiveExpression>(move.Parameters[1]).Value);
    }

    private static IEnumerable<(CodeMethodInvokeExpression Call, int Index)> MethodCalls(CodeStatementCollection statements)
        => statements.Cast<CodeStatement>()
            .Select((statement, index) => (Statement: statement, Index: index))
            .Where(item => item.Statement is CodeExpressionStatement { Expression: CodeMethodInvokeExpression })
            .Select(item => ((CodeMethodInvokeExpression)((CodeExpressionStatement)item.Statement).Expression, item.Index));

    private static IEnumerable<(CodeMethodInvokeExpression Call, int Index)> LayoutCalls(CodeStatementCollection statements, string? controlName)
        => MethodCalls(statements)
            .Where(call => IsControlReference(call.Call.Method.TargetObject, controlName)
                && call.Call.Method.MethodName is nameof(Control.SuspendLayout) or nameof(Control.ResumeLayout) or nameof(Control.PerformLayout));

    private static IEnumerable<CodeMethodInvokeExpression> CollectionCalls(CodeStatementCollection statements, string? controlName)
        => MethodCalls(statements).Select(item => item.Call).Where(call => IsCollectionCall(call, controlName));

    private static bool IsCollectionCall(CodeMethodInvokeExpression call, string? controlName)
        => call.Method.TargetObject is CodePropertyReferenceExpression { PropertyName: nameof(Control.Controls) } property
            && IsControlReference(property.TargetObject, controlName);

    private static bool IsControlReference(CodeExpression? expression, string? controlName)
        => controlName is null
            ? expression is CodeThisReferenceExpression
            : expression is CodeFieldReferenceExpression { TargetObject: CodeThisReferenceExpression } field
                && field.FieldName == controlName;

    private static void AssertControlReference(CodeExpression expression, string name)
    {
        var field = Assert.IsType<CodeFieldReferenceExpression>(expression);
        Assert.IsType<CodeThisReferenceExpression>(field.TargetObject);
        Assert.Equal(name, field.FieldName);
    }

    private static void AssertHierarchyEntry(
        Dictionary<string, object?> hierarchy, string name, Type type, string parent, int index)
    {
        Assert.Equal(name, hierarchy[$">>{name}.Name"]);
        Assert.Equal(type.AssemblyQualifiedName, hierarchy[$">>{name}.Type"]);
        Assert.Equal(parent, hierarchy[$">>{name}.Parent"]);
        Assert.Equal(index, hierarchy[$">>{name}.ZOrder"]);
    }

    private static void CompileAndAssertGraphOnSta(string language, string encodedSource)
    {
        ExceptionDispatchInfo? failure = null;
        Thread thread = new(() =>
        {
            try
            {
                CompileAndAssertGraph(language, encodedSource);
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }

    private static void CompileAndAssertGraph(string language, string encodedSource)
    {
        string source = Encoding.UTF8.GetString(Convert.FromBase64String(encodedSource));
        MetadataReference[] references = [.. new[]
        {
            typeof(object).Assembly,
            Assembly.Load("System.Runtime"),
            typeof(Component).Assembly,
            typeof(Control).Assembly,
            typeof(Point).Assembly,
            typeof(Font).Assembly,
            typeof(GraphRoot).Assembly
        }.Distinct().Select(assembly => MetadataReference.CreateFromFile(assembly.Location))];

        Compilation compilation = bool.Parse(language)
            ? VisualBasicCompilation.Create(
                GeneratedType,
                [VisualBasicSyntaxTree.ParseText(source)],
                references,
                new VisualBasicCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optionStrict: OptionStrict.On))
            : CSharpCompilation.Create(
                GeneratedType,
                [CSharpSyntaxTree.ParseText(source)],
                references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        using MemoryStream image = new();
        var result = compilation.Emit(image);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));

        Type generatedType = Assembly.Load(image.ToArray()).GetType(GeneratedType, throwOnError: true)!;
        using var root = Assert.IsAssignableFrom<GraphRoot>(Activator.CreateInstance(generatedType, nonPublic: true));
        Assert.Collection(root.Controls.Cast<Control>(),
            child => Assert.IsType<Label>(child),
            child =>
            {
                var leaf = Assert.IsType<Label>(Assert.Single(child.Controls.Cast<Control>()));
                Assert.Same(child, leaf.Parent);
                Assert.Equal(LeafText, leaf.Text);
                Assert.True(leaf.AutoSize);
            },
            child => Assert.Same(root.BaseChild, child));
    }

    /// <summary>
    ///  Identifies which branch makes a non-root container eligible for layout serialization.
    /// </summary>
    public enum ChildKind
    {
        None,
        Unsited,
        InheritedReadOnly,
        Sited,
        AutoSized,
        DesignerRequested
    }

    /// <summary>
    ///  Provides a control root with an existing private child supplied by its base constructor.
    /// </summary>
    [Designer(typeof(GraphRootDesigner), typeof(IRootDesigner))]
    public class GraphRoot : Control
    {
        private readonly Label _baseChild = new();

        public GraphRoot() => Controls.Add(_baseChild);

        internal Control BaseChild => _baseChild;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Localizable { get; set; }
    }

    /// <summary>
    ///  Enables the standard control designer's property filtering without creating a designer view.
    /// </summary>
    public sealed class GraphRootDesigner : ControlDesigner, IRootDesigner
    {
        public ViewTechnology[] SupportedTechnologies => [];

        public object GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    /// <summary>
    ///  Supplies a container whose designer can report inherited state or request an extra layout pass.
    /// </summary>
    [Designer(typeof(LayoutFixtureDesigner))]
    private sealed class LayoutFixtureControl : Control
    {
        internal ChildKind Kind { get; init; }
    }

    /// <summary>
    ///  Supplies designer state independently of the child controls' runtime properties.
    /// </summary>
    public sealed class LayoutFixtureDesigner : ControlDesigner
    {
        protected override InheritanceAttribute? InheritanceAttribute
            => Control is LayoutFixtureControl { Kind: ChildKind.InheritedReadOnly }
                ? InheritanceAttribute.Inherited
                : base.InheritanceAttribute;

        internal override bool SerializePerformLayout
            => Control is LayoutFixtureControl { Kind: ChildKind.DesignerRequested };
    }

    /// <summary>
    ///  Supplies an in-memory writer for the invariant hierarchy data.
    /// </summary>
    private sealed class HierarchyResourceService(MemoryStream image) : IResourceService
    {
        public IResourceReader? GetResourceReader(CultureInfo info) => null;

        public IResourceWriter GetResourceWriter(CultureInfo info)
        {
            Assert.Equal(CultureInfo.InvariantCulture, info);
            return new ResXResourceWriter(image);
        }
    }
}
