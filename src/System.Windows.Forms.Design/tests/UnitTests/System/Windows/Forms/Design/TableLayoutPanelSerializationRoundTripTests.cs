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
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.VisualBasic;
using Microsoft.CSharp;
using Microsoft.VisualBasic;

namespace System.Windows.Forms.Design.Tests;

/// <summary>
///  Verifies that generated designer code and layout resources preserve table layout.
/// </summary>
public class TableLayoutPanelSerializationRoundTripTests
{
    private const string RootName = "GeneratedTable";
    private const string TableName = "table";
    private const string SpanningName = "spanning";
    private const string AutomaticName = "automatic";
    private const string ColumnOnlyName = "columnOnly";
    private const string RowOnlyName = "rowOnly";
    private const string SettingsKey = $"{TableName}.{nameof(TableLayoutPanel.LayoutSettings)}";
    private static readonly CultureInfo s_loadLanguage = CultureInfo.GetCultureInfo("fr-FR");

    [StaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Serialize_TableLayout_RoundTripsCodeAndWinResSettings(bool localizable, bool visualBasic)
    {
        // Check explicit, automatic, and partially assigned cells in either generated language, with styles in code or resources.
        using LayoutResourceService resources = new();
        CodeTypeDeclaration declaration = SerializeTable(localizable, resources);
        AssertInitializeStatements(declaration, localizable);

        Dictionary<string, object?> entries = resources.ReadEntries(CultureInfo.InvariantCulture);
        Assert.DoesNotContain(SettingsKey, resources.ReadEntries(s_loadLanguage).Keys);
        TableLayoutSettings? settings = null;
        if (localizable)
        {
            settings = Assert.IsType<TableLayoutSettings>(entries[SettingsKey]);
            Assert.Equal(0, settings.GetColumn(SpanningName));
            Assert.Equal(1, settings.GetRow(SpanningName));
            Assert.Equal(2, settings.GetColumnSpan(SpanningName));
            Assert.Equal(3, settings.GetRowSpan(SpanningName));
            Assert.Equal(3, settings.GetColumn(ColumnOnlyName));
            Assert.Equal(-1, settings.GetRow(ColumnOnlyName));
            Assert.Equal(-1, settings.GetColumn(RowOnlyName));
            Assert.Equal(2, settings.GetRow(RowOnlyName));
            Assert.Equal(-1, settings.GetColumn(AutomaticName));
            Assert.Equal(-1, settings.GetRow(AutomaticName));
        }
        else
        {
            Assert.DoesNotContain(SettingsKey, entries.Keys);
        }

        using MemoryStream image = new();
        Compile(declaration, visualBasic, image);
        AssemblyLoadContext context = new(name: null, isCollectible: true);
        try
        {
            Type generatedType = context.LoadFromStream(image).GetType(declaration.Name, throwOnError: true)!;
            using var root = Assert.IsAssignableFrom<SerializationRoot>(Activator.CreateInstance(generatedType, nonPublic: true));
            using TableLayoutPanel table = GetField<TableLayoutPanel>(root, TableName);
            Control spanning = GetField<Control>(root, SpanningName);
            Control automatic = GetField<Control>(root, AutomaticName);
            Control columnOnly = GetField<Control>(root, ColumnOnlyName);
            Control rowOnly = GetField<Control>(root, RowOnlyName);

            AssertPlacement(table, spanning, automatic, columnOnly, rowOnly);
            if (settings is not null)
            {
                Assert.Empty(table.ColumnStyles);
                Assert.Empty(table.RowStyles);

                // WinRes, not the generated code, applies the settings resource to the named children.
                table.SetCellPosition(spanning, new TableLayoutPanelCellPosition(column: 1, row: 0));
                table.SetRowSpan(spanning, 1);
                table.SetColumnSpan(spanning, 1);
                table.SetColumn(columnOnly, -1);
                table.SetRow(rowOnly, -1);
                table.LayoutSettings = settings;

                AssertPlacement(table, spanning, automatic, columnOnly, rowOnly);
            }

            Assert.Equal(
                [(SizeType.Absolute, 41f), (SizeType.Percent, 58.5f), (SizeType.AutoSize, 0f)],
                table.ColumnStyles.Cast<ColumnStyle>().Select(style => (style.SizeType, style.Width)));
            Assert.Equal(
                [(SizeType.Percent, 67.5f), (SizeType.Absolute, 22f)],
                table.RowStyles.Cast<RowStyle>().Select(style => (style.SizeType, style.Height)));
        }
        finally
        {
            context.Unload();
        }
    }

    private static CodeTypeDeclaration SerializeTable(bool localizable, LayoutResourceService resources)
    {
        using ServiceContainer services = new();
        services.AddService(typeof(IResourceService), resources);
        using DesignSurface surface = new(services);
        surface.BeginLoad(typeof(SerializationRoot));
        Assert.Empty(surface.LoadErrors);
        var host = Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
        var root = Assert.IsType<SerializationRoot>(host.RootComponent);
        Assert.IsAssignableFrom<ISite>(root.Site).Name = RootName;
        root.Localizable = localizable;
        root.LoadLanguage = localizable ? s_loadLanguage : CultureInfo.InvariantCulture;

        var automatic = Assert.IsType<Label>(host.CreateComponent(typeof(Label), AutomaticName));
        var rowOnly = Assert.IsType<Label>(host.CreateComponent(typeof(Label), RowOnlyName));
        var columnOnly = Assert.IsType<Label>(host.CreateComponent(typeof(Label), ColumnOnlyName));
        var spanning = Assert.IsType<Label>(host.CreateComponent(typeof(Label), SpanningName));
        using TableLayoutPanel table = new() { ColumnCount = 4, RowCount = 4 };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 41));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58.5f));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 67.5f));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        table.Controls.Add(spanning, column: 0, row: 1);
        table.Controls.Add(automatic);
        table.Controls.Add(columnOnly, column: 3, row: -1);
        table.Controls.Add(rowOnly, column: -1, row: 2);
        table.SetColumnSpan(spanning, 2);
        table.SetRowSpan(spanning, 3);

        // Site the preconfigured table after parenting its children so designer drop handling does not place the automatic cell.
        host.Container.Add(table, TableName);

        DesignerSerializationManager manager = new(host);
        using IDisposable session = manager.CreateSession();
        var serializer = Assert.IsAssignableFrom<TypeCodeDomSerializer>(
            manager.GetSerializer(typeof(SerializationRoot), typeof(TypeCodeDomSerializer)));
        CodeTypeDeclaration declaration = serializer.Serialize(manager, root, host.Container.Components);
        Assert.Empty(manager.Errors);
        Assert.Equal(RootName, declaration.Name);

        return declaration;
    }

    private static void AssertInitializeStatements(CodeTypeDeclaration declaration, bool localizable)
    {
        CodeStatementCollection statements = Assert.Single(
            declaration.Members.OfType<CodeMemberMethod>(), method => method.Name == "InitializeComponent").Statements;
        var calls = statements
            .OfType<CodeExpressionStatement>()
            .Select(statement => statement.Expression)
            .OfType<CodeMethodInvokeExpression>()
            .ToArray();
        CodeMethodInvokeExpression[] adds = [.. calls.Where(call => IsTableCollectionAdd(call, nameof(TableLayoutPanel.Controls)))];
        Assert.Collection(
            adds,
            call => AssertAdd(call, SpanningName, 0, 1),
            call => AssertAdd(call, AutomaticName),
            call => AssertAdd(call, ColumnOnlyName, 3, -1),
            call => AssertAdd(call, RowOnlyName, -1, 2));
        Assert.Equal(localizable ? 0 : 3, calls.Count(call => IsTableCollectionAdd(call, nameof(TableLayoutPanel.ColumnStyles))));
        Assert.Equal(localizable ? 0 : 2, calls.Count(call => IsTableCollectionAdd(call, nameof(TableLayoutPanel.RowStyles))));
        Assert.DoesNotContain(statements.OfType<CodeAssignStatement>(), statement =>
            statement.Left is CodePropertyReferenceExpression { PropertyName: nameof(TableLayoutPanel.LayoutSettings) });
    }

    private static bool IsTableCollectionAdd(CodeMethodInvokeExpression call, string propertyName)
        => call.Method.MethodName == nameof(TableLayoutControlCollection.Add)
            && call.Method.TargetObject is CodePropertyReferenceExpression property
            && property.PropertyName == propertyName
            && property.TargetObject is CodeFieldReferenceExpression { FieldName: TableName, TargetObject: CodeThisReferenceExpression };

    private static void AssertAdd(CodeMethodInvokeExpression call, string childName, params int[] coordinates)
    {
        var child = Assert.IsType<CodeFieldReferenceExpression>(call.Parameters[0]);
        Assert.IsType<CodeThisReferenceExpression>(child.TargetObject);
        Assert.Equal(childName, child.FieldName);
        Assert.Equal(coordinates, call.Parameters.Cast<CodeExpression>().Skip(1).Select(expression =>
            Assert.IsType<int>(Assert.IsType<CodePrimitiveExpression>(expression).Value)));
    }

    private static void AssertPlacement(TableLayoutPanel table, Control spanning, Control automatic, Control columnOnly, Control rowOnly)
    {
        Assert.Equal(4, table.ColumnCount);
        Assert.Equal(4, table.RowCount);
        Assert.Equal<Control>([spanning, automatic, columnOnly, rowOnly], table.Controls.Cast<Control>());
        Assert.Equal(new TableLayoutPanelCellPosition(column: 0, row: 1), table.GetCellPosition(spanning));
        Assert.Equal(2, table.GetColumnSpan(spanning));
        Assert.Equal(3, table.GetRowSpan(spanning));
        Assert.Equal(new TableLayoutPanelCellPosition(column: -1, row: -1), table.GetCellPosition(automatic));
        Assert.Equal(new TableLayoutPanelCellPosition(column: 3, row: -1), table.GetCellPosition(columnOnly));
        Assert.Equal(new TableLayoutPanelCellPosition(column: -1, row: 2), table.GetCellPosition(rowOnly));
        foreach (Control child in new[] { automatic, columnOnly, rowOnly })
        {
            Assert.Equal(1, table.GetColumnSpan(child));
            Assert.Equal(1, table.GetRowSpan(child));
        }
    }

    private static T GetField<T>(SerializationRoot root, string name)
        => Assert.IsAssignableFrom<T>(root.GetType()
            .GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .GetValue(root));

    private static void Compile(CodeTypeDeclaration declaration, bool visualBasic, MemoryStream image)
    {
        using CodeDomProvider provider = visualBasic ? new VBCodeProvider() : new CSharpCodeProvider();
        CodeNamespace generatedNamespace = new();
        generatedNamespace.Types.Add(declaration);
        CodeCompileUnit unit = new();
        unit.Namespaces.Add(generatedNamespace);
        unit.UserData["AllowLateBound"] = false;

        using StringWriter writer = new(CultureInfo.InvariantCulture);
        provider.GenerateCodeFromCompileUnit(unit, writer, new CodeGeneratorOptions());
        string source = writer.ToString();
        MetadataReference[] references =
        [
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(Assembly.Load("System.Runtime").Location),
            MetadataReference.CreateFromFile(typeof(Component).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Point).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Control).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(SerializationRoot).Assembly.Location)
        ];

        Compilation compilation = visualBasic
            ? VisualBasicCompilation.Create("GeneratedTable", [VisualBasicSyntaxTree.ParseText(source)], references,
                new VisualBasicCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optionStrict: OptionStrict.On))
            : CSharpCompilation.Create("GeneratedTable", [CSharpSyntaxTree.ParseText(source)], references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var result = compilation.Emit(image, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(result.Success, $"{string.Join(Environment.NewLine, result.Diagnostics)}{Environment.NewLine}{source}");
        image.Position = 0;
    }

    /// <summary>
    ///  Exposes the designer's localization switch without creating a Form root.
    /// </summary>
    [Designer(typeof(SerializationRootDesigner), typeof(IRootDesigner))]
    public class SerializationRoot : Component
    {
        [DesignOnly(true)]
        [DefaultValue(false)]
        public bool Localizable { get; set; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public CultureInfo LoadLanguage { get; set; } = CultureInfo.InvariantCulture;
    }

    /// <summary>
    ///  Hosts the design surface without installing commands or opening any windows.
    /// </summary>
    private sealed class SerializationRootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    /// <summary>
    ///  Round-trips designer resources through a real ResX writer and reader in memory.
    /// </summary>
    private sealed class LayoutResourceService : IResourceService, IDisposable
    {
        private readonly Dictionary<CultureInfo, MemoryStream> _streams = [];

        public IResourceReader? GetResourceReader(CultureInfo info)
        {
            byte[]? content = _streams.GetValueOrDefault(info)?.ToArray();

            return content is { Length: > 0 } ? new ResXResourceReader(new MemoryStream(content, writable: false)) : null;
        }

        public IResourceWriter GetResourceWriter(CultureInfo info)
        {
            MemoryStream stream = new();
            if (_streams.Remove(info, out MemoryStream? existing))
            {
                existing.Dispose();
            }

            _streams.Add(info, stream);
            return new ResXResourceWriter(stream);
        }

        internal Dictionary<string, object?> ReadEntries(CultureInfo culture)
        {
            using IResourceReader? reader = GetResourceReader(culture);

            return reader?.Cast<DictionaryEntry>().ToDictionary(entry => Assert.IsType<string>(entry.Key), entry => entry.Value) ?? [];
        }

        public void Dispose()
        {
            foreach (MemoryStream stream in _streams.Values)
            {
                stream.Dispose();
            }
        }
    }
}
