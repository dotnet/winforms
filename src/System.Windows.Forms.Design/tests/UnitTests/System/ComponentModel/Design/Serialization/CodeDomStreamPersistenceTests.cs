// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.CodeDom.Compiler;
using System.Reflection;
using Microsoft.CSharp;

namespace System.ComponentModel.Design.Serialization.Tests;

/// <summary>
///  Verifies that designer stores support in-memory operations, not stream persistence.
/// </summary>
public class CodeDomStreamPersistenceTests
{
    // A readable stream is rejected before any attempt to interpret its contents.
    [StaFact]
    public static void LoadStore_ReadableStream_ThrowsPlatformNotSupportedException()
    {
        CodeDomComponentSerializationService service = new();
        using MemoryStream stream = new([1, 2]) { Position = 1 };

        Assert.Throws<PlatformNotSupportedException>(() => service.LoadStore(stream));

        Assert.Equal(1, stream.Position);
    }

    // A new store cannot be persisted, even when the destination is writable.
    [StaFact]
    public static void Save_NewStore_ThrowsPlatformNotSupportedException()
    {
        CodeDomComponentSerializationService service = new();
        using SerializationStore store = service.CreateStore();
        using MemoryStream stream = new();

        Assert.Throws<PlatformNotSupportedException>(() => store.Save(stream));

        Assert.Equal(0, stream.Length);
    }

    // A populated designer copy store cannot be saved, but another design surface can still use it in memory.
    [StaFact]
    public static void DesignerCopy_SaveIsUnsupported_StoreStillCopiesComponent()
    {
        const string SavedText = "Text at copy time";
        using CSharpCodeProvider provider = new();
        using DesignSurface source = new();
        using DesignSurface target = new();
        IDesignerHost sourceHost = LoadSurface(source, provider);
        LoadSurface(target, provider);
        var sourceCopyService = Assert.IsAssignableFrom<IDesignerSerializationService>(
            source.GetService(typeof(IDesignerSerializationService)));
        var targetCopyService = Assert.IsAssignableFrom<IDesignerSerializationService>(
            target.GetService(typeof(IDesignerSerializationService)));
        var original = Assert.IsType<TextComponent>(sourceHost.CreateComponent(typeof(TextComponent), "original"));
        original.Text = SavedText;

        using var store = Assert.IsAssignableFrom<SerializationStore>(sourceCopyService.Serialize(new[] { original }));
        Assert.Empty(store.Errors);
        original.Text = "Text after copy";

        using MemoryStream stream = new();
        Assert.Throws<PlatformNotSupportedException>(() => store.Save(stream));
        Assert.Equal(0, stream.Length);

        var copy = Assert.IsType<TextComponent>(Assert.Single(targetCopyService.Deserialize(store)));
        Assert.NotSame(original, copy);
        Assert.Equal(SavedText, copy.Text);
        Assert.Contains(copy, target.ComponentContainer.Components.Cast<IComponent>());
        Assert.Empty(store.Errors);
    }

    // A custom factory that doesn't register its result must not silently produce an empty copy.
    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public static void Deserialize_UnregisteredFactoryResult_ReportsMissingComponent(bool deserializeToContainer)
    {
        const string ComponentName = "factoryComponent";
        CodeDomComponentSerializationService service = new();
        using Container container = new();
        FactoryComponent component = new();
        container.Add(component, ComponentName);
        using SerializationStore store = service.CreateStore();
        service.Serialize(store, component);
        store.Close();
        Assert.Empty(store.Errors);

        if (deserializeToContainer)
        {
            using Container target = new();
            service.DeserializeTo(store, target);
            Assert.Empty(target.Components);
        }
        else
        {
            Assert.Empty(service.Deserialize(store));
        }

        var error = Assert.IsType<CodeDomSerializerException>(Assert.Single(store.Errors));
        Assert.Contains(ComponentName, error.Message);
    }

    // A committed property edit can be undone and redone using the designer's in-memory stores.
    [StaFact]
    public static void DesignerUndo_CommittedPropertyEdit_RestoresBothValues()
    {
        const string OriginalText = "Original text";
        const string EditedText = "Edited text";
        using CSharpCodeProvider provider = new();
        using DesignSurface surface = new();
        IDesignerHost host = LoadSurface(surface, provider);
        var component = Assert.IsType<TextComponent>(host.RootComponent);
        component.Text = OriginalText;
        PropertyDescriptor? property = TypeDescriptor.GetProperties(component)[nameof(TextComponent.Text)];
        Assert.NotNull(property);
        using TestUndoEngine engine = new(surface);

        using (DesignerTransaction transaction = host.CreateTransaction("Edit text"))
        {
            property.SetValue(component, EditedText);
            transaction.Commit();
        }

        Assert.Equal(EditedText, component.Text);
        Action replay = Assert.Single(engine.UndoActions);
        replay();
        Assert.Equal(OriginalText, component.Text);

        replay();
        Assert.Equal(EditedText, component.Text);
    }

    private static IDesignerHost LoadSurface(DesignSurface surface, CodeDomProvider provider)
    {
        surface.BeginLoad(new TestLoader(provider));
        Assert.Empty(surface.LoadErrors);
        Assert.True(surface.IsLoaded);

        return Assert.IsAssignableFrom<IDesignerHost>(surface.GetService(typeof(IDesignerHost)));
    }

    /// <summary>
    ///  Supplies a minimal CodeDOM document while letting the loader register the real designer services.
    /// </summary>
    private sealed class TestLoader(CodeDomProvider provider) : CodeDomDesignerLoader
    {
        /// <inheritdoc/>
        protected override CodeDomProvider CodeDomProvider => provider;

        /// <inheritdoc/>
        protected override ITypeResolutionService TypeResolutionService { get; } = new TestTypeResolutionService();

        /// <inheritdoc/>
        protected override CodeCompileUnit Parse()
        {
            CodeNamespace codeNamespace = new("CopyAndUndo");
            CodeTypeDeclaration document = new("TestDocument");
            document.BaseTypes.Add(new CodeTypeReference(typeof(TextComponent)));
            document.Members.Add(new CodeMemberMethod { Name = "InitializeComponent", Attributes = MemberAttributes.Private });
            codeNamespace.Types.Add(document);
            CodeCompileUnit unit = new();
            unit.Namespaces.Add(codeNamespace);

            return unit;
        }

        /// <inheritdoc/>
        protected override void Write(CodeCompileUnit unit)
        {
        }
    }

    /// <summary>
    ///  Resolves the fixture component and types referenced by its CodeDOM.
    /// </summary>
    private sealed class TestTypeResolutionService : ITypeResolutionService
    {
        public Assembly? GetAssembly(AssemblyName name) => GetAssembly(name, throwOnError: false);

        public Assembly? GetAssembly(AssemblyName name, bool throwOnError) => Assembly.Load(name);

        public string? GetPathOfAssembly(AssemblyName name) => null;

        public Type? GetType(string name) => GetType(name, throwOnError: false);

        public Type? GetType(string name, bool throwOnError)
            => GetType(name, throwOnError, ignoreCase: false);

        public Type? GetType(string name, bool throwOnError, bool ignoreCase)
            => typeof(TextComponent).Assembly.GetType(name, throwOnError: false, ignoreCase)
                ?? Type.GetType(name, throwOnError, ignoreCase);

        public void ReferenceAssembly(AssemblyName name)
        {
        }
    }

    /// <summary>
    ///  Provides a serializable property on a root that does not require a window.
    /// </summary>
    [Designer(typeof(TestRootDesigner), typeof(IRootDesigner))]
    private sealed class TextComponent : Component
    {
        public string? Text { get; set; }
    }

    /// <summary>
    ///  Supplies a component created by a factory rather than the serialization manager.
    /// </summary>
    [DesignerSerializer(typeof(FactoryComponentSerializer), typeof(CodeDomSerializer))]
    private sealed class FactoryComponent : Component
    {
        public static FactoryComponent Create() => new();
    }

    /// <summary>
    ///  Generates a factory call when the component is copied.
    /// </summary>
    private sealed class FactoryComponentSerializer : CodeDomSerializer
    {
        /// <inheritdoc/>
        public override object Serialize(IDesignerSerializationManager manager, object value)
            => new CodeVariableDeclarationStatement(
                typeof(FactoryComponent),
                manager.GetName(value)!,
                new CodeMethodInvokeExpression(
                    new CodeTypeReferenceExpression(typeof(FactoryComponent)),
                    nameof(FactoryComponent.Create)));
    }

    /// <summary>
    ///  Loads the root without installing clipboard-aware design commands.
    /// </summary>
    private sealed class TestRootDesigner : ComponentDesigner, IRootDesigner
    {
        ViewTechnology[] IRootDesigner.SupportedTechnologies => [ViewTechnology.Default];

        object IRootDesigner.GetView(ViewTechnology technology) => throw new NotSupportedException();
    }

    /// <summary>
    ///  Captures the committed units from the real undo engine for replay.
    /// </summary>
    private sealed class TestUndoEngine(IServiceProvider provider) : UndoEngine(provider)
    {
        public List<Action> UndoActions { get; } = [];

        /// <inheritdoc/>
        protected override void AddUndoUnit(UndoUnit unit) => UndoActions.Add(unit.Undo);
    }
}
