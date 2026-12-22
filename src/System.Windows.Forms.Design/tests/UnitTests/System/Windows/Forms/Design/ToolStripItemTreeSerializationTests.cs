// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.CodeDom.Compiler;
using System.ComponentModel;
using System.ComponentModel.Design;
using System.ComponentModel.Design.Serialization;
using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.VisualBasic;
using Microsoft.CSharp;
using Microsoft.VisualBasic;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Verifies that WinForms designers persist the runtime menu tree, not the editor nodes.
/// </summary>
public class ToolStripItemTreeSerializationTests
{
    private const string MenuName = "menu";
    private const string RootName = "GeneratedMenu";
    private const string FileName = "file";
    private const string HelpName = "help";
    private const string RecentName = "recent";
    private const string ExitName = "exit";
    private const string DocumentName = "document";
    private const string HelpDropDownName = "helpDropDown";
    private const string AboutName = "about";

    [WinFormsFact]
    public void MenuStrip_ReloadTwice_PreservesItemsAndOmitsEditorNodes()
    {
        // Save and reload a menu with nested items, an explicit drop-down, and an unsited editor node.
        using DesignSurface source = new(typeof(MenuDocument));
        AddMenuTree(GetHost(source));
        CodeTypeDeclaration declaration = Serialize(source);

        for (int pass = 0; pass < 2; pass++)
        {
            AssertStatements(declaration);
            using DesignSurface reloaded = new();
            var services = Assert.IsAssignableFrom<IServiceContainer>(reloaded.GetService(typeof(IServiceContainer)));
            services.AddService(typeof(ITypeResolutionService), new MenuTypeResolutionService());
            reloaded.BeginLoad(new MenuLoader(declaration));
            Assert.Empty(reloaded.LoadErrors);
            Assert.True(reloaded.IsLoaded);
            IDesignerHost host = GetHost(reloaded);
            var menu = Assert.IsType<MenuStrip>(host.Container.Components[MenuName]);
            var designer = Assert.IsAssignableFrom<ToolStripDesigner>(host.GetDesigner(menu));
            AssertMenuTree(menu, designer.EditorNode);
            ToolStripMenuItem help = GetItem(menu, 1);
            Assert.Same(host.Container.Components[HelpDropDownName], help.DropDown);
            Assert.Same(help, help.DropDown.OwnerItem);
            Assert.Equal(9, host.Container.Components.Count);

            var item = Assert.IsType<ToolStripMenuItem>(host.Container.Components[FileName]);
            Assert.False(Assert.IsType<bool>(GetProperty(item, nameof(item.Visible)).GetValue(item)));
            Assert.True(Assert.IsType<bool>(GetProperty(item, nameof(item.CheckOnClick)).GetValue(item)));
            Assert.False(Assert.IsType<bool>(GetProperty(item, nameof(item.DoubleClickEnabled)).GetValue(item)));
            declaration = Serialize(reloaded);
        }

        AssertStatements(declaration);
    }

    [WinFormsFact]
    public void MenuStrip_GeneratedCSharp_ConstructsRuntimeMenuWithoutEditorNodes()
    {
        // Compile the C# designer output and run its constructor without a design host.
        AssertGeneratedMenu(visualBasic: false);
    }

    [WinFormsFact]
    public void MenuStrip_GeneratedVisualBasic_ConstructsRuntimeMenuWithoutEditorNodes()
    {
        // Compile the Visual Basic designer output and run its constructor without a design host.
        AssertGeneratedMenu(visualBasic: true);
    }

    private static void AssertGeneratedMenu(bool visualBasic)
    {
        using DesignSurface surface = new(typeof(MenuDocument));
        AddMenuTree(GetHost(surface));
        CodeTypeDeclaration declaration = Serialize(surface);

        using CodeDomProvider provider = visualBasic ? new VBCodeProvider() : new CSharpCodeProvider();
        using StringWriter writer = new(CultureInfo.InvariantCulture);
        CodeCompileUnit unit = new();
        CodeNamespace codeNamespace = new();
        unit.Namespaces.Add(codeNamespace);
        codeNamespace.Types.Add(declaration);
        unit.UserData["AllowLateBound"] = false;
        provider.GenerateCodeFromCompileUnit(unit, writer, new CodeGeneratorOptions());
        string source = writer.ToString();

        MetadataReference[] references =
        [
            .. new[]
            {
                typeof(object).Assembly,
                Assembly.Load("System.Runtime"),
                typeof(Component).Assembly,
                typeof(Size).Assembly,
                typeof(MenuStrip).Assembly,
                typeof(MenuDocument).Assembly
            }.Distinct().Select(assembly => MetadataReference.CreateFromFile(assembly.Location))
        ];

        Compilation compilation = visualBasic
            ? VisualBasicCompilation.Create(
                declaration.Name,
                [VisualBasicSyntaxTree.ParseText(source)],
                references,
                new VisualBasicCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optionStrict: OptionStrict.On))
            : CSharpCompilation.Create(
                declaration.Name,
                [CSharpSyntaxTree.ParseText(source)],
                references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        using MemoryStream image = new();
        var result = compilation.Emit(image, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));

        image.Position = 0;
        AssemblyLoadContext context = new(name: null, isCollectible: true);
        try
        {
            Type type = context.LoadFromStream(image).GetType(declaration.Name, throwOnError: true)!;
            using var root = Assert.IsAssignableFrom<MenuDocument>(Activator.CreateInstance(type, nonPublic: true));
            using var menu = GetGeneratedComponent<MenuStrip>(type, root, MenuName);
            using var explicitDropDown = GetGeneratedComponent<ToolStripDropDownMenu>(type, root, HelpDropDownName);
            AssertMenuTree(menu);
            ToolStripMenuItem file = GetItem(menu, 0);
            ToolStripMenuItem help = GetItem(menu, 1);

            Assert.Same(explicitDropDown, help.DropDown);
            Assert.False(file.Available);
            Assert.True(file.CheckOnClick);
            Assert.False(file.DoubleClickEnabled);
            Assert.False(help.CheckOnClick);
            Assert.True(help.DoubleClickEnabled);
            Assert.True(help.Available);
        }
        finally
        {
            context.Unload();
        }
    }

    private static T GetGeneratedComponent<T>(Type type, MenuDocument root, string name) where T : Component
    {
        FieldInfo? field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.NotNull(field);

        return Assert.IsType<T>(field.GetValue(root));
    }

    [WinFormsFact]
    public void MenuItemSerializer_UnsitedDesignMenu_OmitsDummyItem()
    {
        // The helper item on an unsited design menu is not a persistable ToolStripMenuItem.
        using MenuStrip designMenu = new();
        using ToolStripMenuItem dummy = new("Design context menu");
        designMenu.Items.Add(dummy);
        designMenu.PerformLayout();
        Assert.Same(designMenu, dummy.GetCurrentParent());

        DesignerSerializationManager manager = new();
        using IDisposable session = manager.CreateSession();
        var serializer = Assert.IsType<ToolStripMenuItemCodeDomSerializer>(
            manager.GetSerializer(typeof(ToolStripMenuItem), typeof(CodeDomSerializer)));
        Assert.Null(serializer.Serialize(manager, dummy));
        Assert.Empty(manager.Errors);
    }

    private static void AddMenuTree(IDesignerHost host)
    {
        host.RootComponent!.Site!.Name = RootName;
        // Dispose the explicit drop-down before the host tears down its owner's designer.
        var explicitDropDown = (ToolStripDropDownMenu)host.CreateComponent(typeof(ToolStripDropDownMenu), HelpDropDownName);
        var menu = (MenuStrip)host.CreateComponent(typeof(MenuStrip), MenuName);
        var file = CreateItem(host, FileName, "File");
        var help = CreateItem(host, HelpName, "Help");
        var recent = CreateItem(host, RecentName, "Recent");
        var exit = CreateItem(host, ExitName, "Exit");
        var document = CreateItem(host, DocumentName, "Document");
        var about = CreateItem(host, AboutName, "About");

        GetProperty(file, nameof(file.Visible)).SetValue(file, false);
        GetProperty(file, nameof(file.CheckOnClick)).SetValue(file, true);
        GetProperty(help, nameof(help.DoubleClickEnabled)).SetValue(help, true);
        GetProperty(help, nameof(help.DropDown)).SetValue(help, explicitDropDown);
        menu.Items.AddRange([file, help]);
        file.DropDownItems.AddRange([recent, new DesignerToolStripControlHost(new ToolStrip()), exit]);
        recent.DropDownItems.Add(document);
        explicitDropDown.Items.Add(about);
    }

    private static ToolStripMenuItem CreateItem(IDesignerHost host, string name, string text)
    {
        var item = (ToolStripMenuItem)host.CreateComponent(typeof(ToolStripMenuItem), name);
        item.Text = text;

        return item;
    }

    private static IDesignerHost GetHost(DesignSurface surface)
        => Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));

    private static PropertyDescriptor GetProperty(ToolStripMenuItem item, string name)
        => Assert.IsAssignableFrom<PropertyDescriptor>(TypeDescriptor.GetProperties(item)[name]);

    private static TypeCodeDomSerializer GetSerializer(IDesignerSerializationManager manager)
        => Assert.IsAssignableFrom<TypeCodeDomSerializer>(manager.GetSerializer(typeof(MenuDocument), typeof(TypeCodeDomSerializer)));

    private static CodeTypeDeclaration Serialize(DesignSurface surface)
    {
        IDesignerHost host = GetHost(surface);
        DesignerSerializationManager manager = new(surface) { Container = host.Container };
        using IDisposable session = manager.CreateSession();
        CodeTypeDeclaration declaration = GetSerializer(manager).Serialize(manager, host.RootComponent!, host.Container.Components);
        Assert.Empty(manager.Errors);

        return declaration;
    }

    private static void AssertStatements(CodeTypeDeclaration declaration)
    {
        CodeStatementCollection statements = Assert.Single(
            declaration.Members.OfType<CodeMemberMethod>(), method => method.Name == "InitializeComponent").Statements;
        CodeMethodInvokeExpression[] additions = statements.OfType<CodeExpressionStatement>()
            .Select(statement => statement.Expression)
            .OfType<CodeMethodInvokeExpression>()
            .Where(call => call.Method is { MethodName: "AddRange", TargetObject: CodePropertyReferenceExpression })
            .ToArray();

        Assert.Equal(4, additions.Length);
        AssertAddition(MenuName, nameof(MenuStrip.Items), FileName, HelpName);
        AssertAddition(FileName, nameof(ToolStripMenuItem.DropDownItems), RecentName, ExitName);
        AssertAddition(RecentName, nameof(ToolStripMenuItem.DropDownItems), DocumentName);
        AssertAddition(HelpDropDownName, nameof(ToolStripDropDownMenu.Items), AboutName);

        AssertSetting(nameof(ToolStripMenuItem.Visible), FileName, false);
        AssertSetting(nameof(ToolStripMenuItem.CheckOnClick), FileName, true);
        AssertSetting(nameof(ToolStripMenuItem.DoubleClickEnabled), HelpName, true);
        var reference = Assert.IsType<CodeFieldReferenceExpression>(
            GetAssignment(nameof(ToolStripMenuItem.DropDown), out string owner));
        Assert.Equal(HelpName, owner);
        Assert.Equal(HelpDropDownName, reference.FieldName);

        void AssertAddition(string fieldName, string propertyName, params string[] expectedItems)
        {
            var addition = Assert.Single(additions, call =>
                call.Method.TargetObject is CodePropertyReferenceExpression property
                && property.PropertyName == propertyName
                && property.TargetObject is CodeFieldReferenceExpression field
                && field.FieldName == fieldName);
            var items = Assert.IsType<CodeArrayCreateExpression>(Assert.Single(addition.Parameters.Cast<CodeExpression>()));
            Assert.Equal(expectedItems, items.Initializers.Cast<CodeExpression>()
                .Select(expression => Assert.IsType<CodeFieldReferenceExpression>(expression).FieldName));
        }

        CodeExpression GetAssignment(string propertyName, out string fieldName)
        {
            var assignment = Assert.Single(statements.OfType<CodeAssignStatement>(),
                statement => statement.Left is CodePropertyReferenceExpression property
                    && property.PropertyName == propertyName
                    && property.TargetObject is CodeFieldReferenceExpression);
            var target = Assert.IsType<CodePropertyReferenceExpression>(assignment.Left);
            fieldName = Assert.IsType<CodeFieldReferenceExpression>(target.TargetObject).FieldName;

            return assignment.Right;
        }

        void AssertSetting(string propertyName, string expectedOwner, bool expectedValue)
        {
            CodeExpression value = GetAssignment(propertyName, out string actualOwner);
            Assert.Equal(expectedOwner, actualOwner);
            Assert.Equal(expectedValue, Assert.IsType<CodePrimitiveExpression>(value).Value);
        }
    }

    private static void AssertMenuTree(MenuStrip menu, DesignerToolStripControlHost? editorNode = null)
    {
        AssertItems(menu, ["File", "Help"], editorNode);
        ToolStripMenuItem file = GetItem(menu, 0);
        ToolStripMenuItem help = GetItem(menu, 1);
        Assert.True(file.DropDown.IsAutoGenerated);
        AssertItems(file.DropDown, ["Recent", "Exit"]);
        Assert.Same(file, file.DropDown.OwnerItem);
        ToolStripMenuItem recent = GetItem(file.DropDown, 0);
        AssertItems(recent.DropDown, ["Document"]);
        Assert.Same(recent, recent.DropDown.OwnerItem);
        Assert.Empty(GetItem(file.DropDown, 1).DropDownItems);
        Assert.False(help.DropDown.IsAutoGenerated);
        AssertItems(help.DropDown, ["About"]);
    }

    private static ToolStripMenuItem GetItem(ToolStrip owner, int index)
        => Assert.IsType<ToolStripMenuItem>(owner.Items[index]);

    private static void AssertItems(ToolStrip owner, string[] labels, DesignerToolStripControlHost? editorNode = null)
    {
        // A reload can create its own editor node; only that exact unsited instance may appear.
        Assert.Equal(labels.Length + (editorNode is null ? 0 : 1), owner.Items.Count);
        if (editorNode is not null)
        {
            Assert.Same(editorNode, owner.Items[labels.Length]);
            Assert.Null(editorNode.Site);
        }

        for (int index = 0; index < labels.Length; index++)
        {
            ToolStripMenuItem item = GetItem(owner, index);
            Assert.Equal(labels[index], item.Text);
            Assert.Same(owner, item.Owner);
        }
    }

    /// <summary>
    ///  A nonvisual root that avoids activating the Form designer and its clipboard commands.
    /// </summary>
    [Designer(typeof(MenuDocumentDesigner), typeof(IRootDesigner))]
    public class MenuDocument : Component;

    /// <summary>
    ///  Hosts the menu components without creating a design view.
    /// </summary>
    private sealed class MenuDocumentDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    /// <summary>
    ///  Opens an existing in-memory designer declaration on a fresh surface.
    /// </summary>
    private sealed class MenuLoader(CodeTypeDeclaration declaration) : BasicDesignerLoader
    {
        protected override void PerformLoad(IDesignerSerializationManager manager)
        {
            Assert.IsType<MenuDocument>(GetSerializer(manager).Deserialize(manager, declaration));
            SetBaseComponentClassName(declaration.Name);
        }

        protected override void PerformFlush(IDesignerSerializationManager serializationManager) => throw new NotSupportedException();
    }

    /// <summary>
    ///  Resolves the test root and WinForms types from unqualified CodeDOM names.
    /// </summary>
    private sealed class MenuTypeResolutionService : ITypeResolutionService
    {
        public Type? GetType(string name) => GetType(name, throwOnError: false);

        public Type? GetType(string name, bool throwOnError) => GetType(name, throwOnError, ignoreCase: false);

        public Type? GetType(string name, bool throwOnError, bool ignoreCase)
            => typeof(MenuDocument).Assembly.GetType(name, throwOnError: false, ignoreCase)
                ?? typeof(MenuStrip).Assembly.GetType(name, throwOnError: false, ignoreCase)
                ?? typeof(Size).Assembly.GetType(name, throwOnError: false, ignoreCase)
                ?? Type.GetType(name, throwOnError, ignoreCase);

        public Assembly? GetAssembly(AssemblyName name) => GetAssembly(name, throwOnError: false);

        public Assembly? GetAssembly(AssemblyName name, bool throwOnError)
            => throw new NotSupportedException();

        public string? GetPathOfAssembly(AssemblyName name) => throw new NotSupportedException();

        public void ReferenceAssembly(AssemblyName name) => throw new NotSupportedException();
    }
}
