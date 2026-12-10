// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.CodeDom.Compiler;
using System.Collections;
using System.ComponentModel;
using System.ComponentModel.Design;
using System.ComponentModel.Design.Serialization;
using System.Globalization;
using System.Reflection;
using System.Resources;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.VisualBasic;
using Microsoft.CSharp;
using Microsoft.DotNet.RemoteExecutor;
using Microsoft.VisualBasic;

namespace System.Windows.Forms.Design.Serialization.Tests;

/// <summary>
///  Verifies that designer literals preserve their values in CodeDOM and generated code.
/// </summary>
public class CodeDomLiteralRoundTripTests
{
    private const string FixtureName = "LiteralFixture";
    private const string FixtureNamespace = "LiteralSerialization";
    private const int InlineStringLimit = 200;

    // Direct primitive expressions retain their exact values when the designer reloads them.
    [StaTheory]
    [InlineData(null)]
    [InlineData('\u03A9')]
    [InlineData(int.MaxValue)]
    [InlineData(float.MaxValue)]
    [InlineData(double.Epsilon)]
    public void PrimitiveLiteral_RoundTripsWithoutCast(object? value)
    {
        CodeExpression expression = RoundTripLiteral(value);
        Assert.Equal(value, Assert.IsType<CodePrimitiveExpression>(expression).Value);
    }

    // Non-default integral types use a cast so their signedness and width survive reload.
    [StaTheory]
    [InlineData(sbyte.MinValue)]
    [InlineData(short.MinValue)]
    [InlineData(ushort.MaxValue)]
    [InlineData(uint.MaxValue)]
    [InlineData(long.MaxValue)]
    [InlineData(ulong.MaxValue)]
    public void IntegralLiteral_RoundTripsWithExactType(object value)
    {
        CodeExpression expression = RoundTripLiteral(value);
        var cast = Assert.IsType<CodeCastExpression>(expression);
        Assert.Equal(value.GetType().FullName, cast.TargetType.BaseType);
        Assert.Equal(value, Assert.IsType<CodePrimitiveExpression>(cast.Expression).Value);
    }

    // Signed minimums use fields so VB neither widens their types nor overflows their magnitudes.
    [StaTheory]
    [InlineData(int.MinValue)]
    [InlineData(long.MinValue)]
    public void IntegralLiteral_SignedMinimumUsesNamedConstant(object value)
    {
        AssertStaticField(RoundTripLiteral(value), value.GetType(), nameof(int.MinValue));
    }

    // The cutoff keeps a 200-character string inline and writes the next character count to resources.
    [StaTheory]
    [InlineData(InlineStringLimit, false)]
    [InlineData(InlineStringLimit + 1, true)]
    public void StringLiteral_UsesResourceOnlyAboveInlineLimit(int length, bool usesResource)
    {
        using ServiceContainer services = new();
        using LiteralComponent root = new() { Text = new string('x', length - 1) + "\u03A9" };
        MemoryResourceService resources = new();
        services.AddService(typeof(IResourceService), resources);
        DesignerSerializationManager manager = CreateManager(services);
        CodeStatementCollection statements = new();
        CodeExpression expression;
        using (manager.CreateSession())
        {
            SetResourceContext(manager, root, statements);
            expression = Serialize(manager, root.Text);
            Assert.Empty(manager.Errors);
        }

        if (!usesResource)
        {
            Assert.Equal(root.Text, Assert.IsType<CodePrimitiveExpression>(expression).Value);
            Assert.Empty(statements);
            Assert.Null(resources.Image);
            AssertRoundTrip(manager, root.Text, expression);
            return;
        }

        var declaration = Assert.IsType<CodeVariableDeclarationStatement>(Assert.Single(statements));
        Assert.Equal(typeof(ComponentResourceManager).FullName, declaration.Type.BaseType);
        var invocation = Assert.IsType<CodeMethodInvokeExpression>(expression);
        Assert.Equal(nameof(ResourceManager.GetString), invocation.Method.MethodName);
        var target = Assert.IsType<CodeVariableReferenceExpression>(invocation.Method.TargetObject);
        Assert.Equal(declaration.Name, target.VariableName);
        const string ResourceKey = "$this." + nameof(LiteralComponent.Text);
        Assert.Equal(ResourceKey, Assert.IsType<CodePrimitiveExpression>(Assert.Single(invocation.Parameters)).Value);

        using var reader = resources.GetResourceReader(CultureInfo.InvariantCulture);
        Assert.NotNull(reader);
        DictionaryEntry entry = Assert.Single(reader.Cast<DictionaryEntry>());
        Assert.Equal(ResourceKey, entry.Key);
        Assert.Equal(root.Text, entry.Value);

        using IDisposable session = manager.CreateSession();
        ResourceCodeDomSerializer.Default.Deserialize(manager, statements);
        Assert.Equal(root.Text, CodeDomSerializer.Default.Deserialize(manager, expression));
        Assert.Empty(manager.Errors);
    }

    // Defined values use field names and retain the runtime formatter's name for aliased flags.
    [StaTheory]
    [InlineData(SignedValue.Negative, nameof(SignedValue.Negative))]
    [InlineData(AliasedFlags.First, null)]
    public void EnumLiteral_NamedValueUsesField(Enum value, string? fieldName)
    {
        AssertStaticField(RoundTripLiteral(value), value.GetType(), fieldName ?? value.ToString());
    }

    // Unnamed enum values, including zero without a named flag, use their exact underlying bits.
    [StaTheory]
    [InlineData((SignedValue)(-2), -2)]
    [InlineData((SignedFlags)0, (sbyte)0)]
    [InlineData((UnsignedFlags)(1UL << 63), 1UL << 63)]
    public void EnumLiteral_UnnamedValueUsesNumericCast(Enum value, object underlyingValue)
    {
        CodeExpression expression = RoundTripLiteral(value);
        AssertEnumNumericCast(expression, value.GetType(), underlyingValue);
    }

    // Unnamed enum minimums use the same VB-safe operands as primitive minimums.
    [StaTheory]
    [InlineData((SignedValue)int.MinValue, typeof(int))]
    [InlineData((LongSignedValue)long.MinValue, typeof(long))]
    public void EnumLiteral_SignedMinimumUsesNamedNumericOperand(Enum value, Type underlyingType)
    {
        var cast = Assert.IsType<CodeCastExpression>(RoundTripLiteral(value));
        Assert.Equal(value.GetType().FullName, cast.TargetType.BaseType);
        AssertStaticField(cast.Expression, underlyingType, nameof(int.MinValue));
    }

    // Flag combinations retain both named fields and any remaining unnamed bits.
    [StaTheory]
    [InlineData(SignedFlags.Low | SignedFlags.Sign, nameof(SignedFlags.Low), nameof(SignedFlags.Sign), null)]
    [InlineData(UnsignedFlags.Low | UnsignedFlags.High, nameof(UnsignedFlags.Low), nameof(UnsignedFlags.High), null)]
    [InlineData(UnsignedFlags.Low | (UnsignedFlags)(1UL << 63), nameof(UnsignedFlags.Low), null, 1UL << 63)]
    public void EnumLiteral_FlagCombinationUsesBitwiseOr(Enum value, string fieldName, string? secondName, object? unnamedBits)
    {
        CodeExpression expression = RoundTripLiteral(value);
        Type enumType = value.GetType();
        var cast = Assert.IsType<CodeCastExpression>(expression);
        Assert.Equal(enumType.FullName, cast.TargetType.BaseType);
        var combination = Assert.IsType<CodeBinaryOperatorExpression>(cast.Expression);
        Assert.Equal(CodeBinaryOperatorType.BitwiseOr, combination.Operator);
        CodeExpression[] terms = [combination.Left, combination.Right];
        var field = Assert.Single(terms.OfType<CodeFieldReferenceExpression>(), term => term.FieldName == fieldName);
        AssertStaticField(field, enumType, fieldName);
        CodeExpression otherTerm = ReferenceEquals(field, combination.Left) ? combination.Right : combination.Left;
        if (secondName is not null)
        {
            AssertStaticField(otherTerm, enumType, secondName);
        }
        else
        {
            AssertEnumNumericCast(otherTerm, enumType, unnamedBits);
        }
    }

    // Compile and run the generated C# and VB to check the emitted literals independently of the designer.
    [StaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void LiteralExpressions_CompileAndPreserveValues(bool visualBasic)
    {
        using ServiceContainer services = new();
        using LiteralComponent root = new() { Text = LongText };
        MemoryResourceService resources = new();
        services.AddService(typeof(IResourceService), resources);
        DesignerSerializationManager manager = CreateManager(services);
        CodeMemberMethod method = new()
        {
            Name = "GetValues",
            Attributes = MemberAttributes.Public | MemberAttributes.Static,
            ReturnType = new CodeTypeReference(typeof(object[]))
        };

        using (manager.CreateSession())
        {
            SetResourceContext(manager, root, method.Statements);
            CodeExpression[] values = [.. GetCompilationValues().Select(value => Serialize(manager, value))];
            method.Statements.Add(new CodeMethodReturnStatement(new CodeArrayCreateExpression(typeof(object), values)));
            Assert.Empty(manager.Errors);
        }

        CodeTypeDeclaration fixture = new(FixtureName);
        fixture.Members.Add(method);
        CodeNamespace codeNamespace = new(FixtureNamespace);
        codeNamespace.Types.Add(fixture);
        CodeCompileUnit unit = new();
        unit.Namespaces.Add(codeNamespace);
        unit.UserData["AllowLateBound"] = false;
        using CodeDomProvider provider = visualBasic ? new VBCodeProvider() : new CSharpCodeProvider();
        using StringWriter source = new(CultureInfo.InvariantCulture);
        provider.GenerateCodeFromCompileUnit(unit, source, new CodeGeneratorOptions());
        Assert.NotNull(resources.Image);

        RemoteExecutor.Invoke(
            static (language, encodedSource, encodedResources) => CompileAndCheck(language, encodedSource, encodedResources),
            visualBasic.ToString(),
            Convert.ToBase64String(Encoding.UTF8.GetBytes(source.ToString())),
            Convert.ToBase64String(resources.Image)).Dispose();
    }

    private static DesignerSerializationManager CreateManager(ServiceContainer services)
    {
        LiteralSerializationManager manager = new(services);
        ((IDesignerSerializationManager)manager).AddSerializationProvider(new CodeDomSerializationProvider());

        return manager;
    }

    private static CodeExpression Serialize(DesignerSerializationManager manager, object? value)
    {
        var serializer = Assert.IsAssignableFrom<CodeDomSerializer>(manager.GetSerializer(value?.GetType(), typeof(CodeDomSerializer)));
        object? result = value is null
            ? Assert.IsType<PrimitiveCodeDomSerializer>(serializer).Serialize(manager, null)
            : serializer.Serialize(manager, value);

        return Assert.IsAssignableFrom<CodeExpression>(result);
    }

    private static CodeExpression RoundTripLiteral(object? value)
    {
        using ServiceContainer services = new();
        DesignerSerializationManager manager = CreateManager(services);
        CodeExpression expression;
        using (manager.CreateSession())
        {
            expression = Serialize(manager, value);
            Assert.Empty(manager.Errors);
        }

        AssertRoundTrip(manager, value, expression);
        return expression;
    }

    private static void AssertRoundTrip(DesignerSerializationManager manager, object? expected, CodeExpression expression)
    {
        using IDisposable session = manager.CreateSession();
        object? actual = CodeDomSerializer.Default.Deserialize(manager, expression);
        Assert.Equal(expected?.GetType(), actual?.GetType());
        Assert.Equal(expected, actual);
        Assert.Empty(manager.Errors);
    }

    private static void AssertStaticField(CodeExpression expression, Type targetType, string name)
    {
        var field = Assert.IsType<CodeFieldReferenceExpression>(expression);
        Assert.Equal(name, field.FieldName);
        var target = Assert.IsType<CodeTypeReferenceExpression>(field.TargetObject);
        Assert.Equal(targetType.FullName, target.Type.BaseType);
    }

    private static void AssertEnumNumericCast(CodeExpression expression, Type enumType, object? underlyingValue)
    {
        var cast = Assert.IsType<CodeCastExpression>(expression);
        Assert.Equal(enumType.FullName, cast.TargetType.BaseType);
        Assert.Equal(underlyingValue, Assert.IsType<CodePrimitiveExpression>(cast.Expression).Value);
    }

    private static void SetResourceContext(IDesignerSerializationManager manager, LiteralComponent root, CodeStatementCollection statements)
    {
        CodeThisReferenceExpression owner = new();
        manager.SetName(root, FixtureName);
        manager.Context.Push(statements);
        manager.Context.Push(new RootContext(owner, root));
        manager.Context.Push(new ExpressionContext(
            new CodePropertyReferenceExpression(owner, nameof(LiteralComponent.Text)), typeof(string), root));
    }

    private static string LongText => new string('x', InlineStringLimit) + "\u03A9";

    private static object?[] GetCompilationValues() =>
    [
        null,
        true,
        "\0\"\\\r\n\u03A9",
        '\u03A9',
        int.MinValue,
        float.MaxValue,
        double.Epsilon,
        sbyte.MinValue,
        short.MinValue,
        ushort.MaxValue,
        uint.MaxValue,
        long.MinValue,
        ulong.MaxValue,
        SignedValue.Negative,
        AliasedFlags.First,
        (SignedValue)(-2),
        (SignedValue)int.MinValue,
        (LongSignedValue)long.MinValue,
        (SignedFlags)0,
        SignedFlags.Low | SignedFlags.Sign,
        UnsignedFlags.Low | UnsignedFlags.High,
        UnsignedFlags.Low | (UnsignedFlags)(1UL << 63),
        LongText
    ];

    private static void CompileAndCheck(string language, string encodedSource, string encodedResources)
    {
        string source = Encoding.UTF8.GetString(Convert.FromBase64String(encodedSource));
        byte[] resources = Convert.FromBase64String(encodedResources);
        string coreLib = typeof(object).Assembly.Location;
        MetadataReference[] references =
        [
            MetadataReference.CreateFromFile(coreLib),
            MetadataReference.CreateFromFile(Path.Join(Path.GetDirectoryName(coreLib), "System.Runtime.dll")),
            MetadataReference.CreateFromFile(typeof(ComponentResourceManager).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Strings).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(CodeDomLiteralRoundTripTests).Assembly.Location)
        ];

        Compilation compilation = bool.Parse(language)
            ? VisualBasicCompilation.Create(
                FixtureName,
                [VisualBasicSyntaxTree.ParseText(source)],
                references,
                new VisualBasicCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            : CSharpCompilation.Create(
                FixtureName,
                [CSharpSyntaxTree.ParseText(source)],
                references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        string fixtureTypeName = $"{FixtureNamespace}.{FixtureName}";
        using MemoryStream image = new();
        var result = compilation.Emit(image, manifestResources:
            [new ResourceDescription($"{fixtureTypeName}.resources", () => new MemoryStream(resources), isPublic: true)]);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));

        Assembly assembly = Assembly.Load(image.ToArray());
        var fixture = assembly.GetType(fixtureTypeName, throwOnError: true)!;
        var method = fixture.GetMethod("GetValues", BindingFlags.Public | BindingFlags.Static);
        Assert.NotNull(method);
        var values = Assert.IsType<object[]>(method.Invoke(null, null));
        Assert.Equal<object?>(GetCompilationValues(), values);
    }

    /// <summary>
    ///  Resolves the enums defined in the test assembly as well as framework types.
    /// </summary>
    private sealed class LiteralSerializationManager(IServiceProvider services) : DesignerSerializationManager(services)
    {
        /// <inheritdoc/>
        protected override Type? GetType(string? typeName)
            => typeName is not null
                ? typeof(CodeDomLiteralRoundTripTests).Assembly.GetType(typeName) ?? base.GetType(typeName)
                : base.GetType(typeName);
    }

    /// <summary>
    ///  Supplies a named property to the resource serialization context without creating a designer host.
    /// </summary>
    private sealed class LiteralComponent : Component
    {
        public string Text { get; init; } = string.Empty;
    }

    /// <summary>
    ///  Reads and writes the invariant resource image in memory.
    /// </summary>
    private sealed class MemoryResourceService : IResourceService
    {
        private MemoryStream? _stream;

        public byte[]? Image => _stream?.ToArray();

        public IResourceReader? GetResourceReader(CultureInfo info)
        {
            Assert.Equal(CultureInfo.InvariantCulture, info);
            return Image is { } image ? new ResourceReader(new MemoryStream(image)) : null;
        }

        public IResourceWriter GetResourceWriter(CultureInfo info)
        {
            Assert.Equal(CultureInfo.InvariantCulture, info);
            Assert.Null(_stream);
            _stream = new MemoryStream();
            return new ResourceWriter(_stream);
        }
    }

    /// <summary>
    ///  A signed enum with a defined negative value but no member at the lower boundary.
    /// </summary>
    public enum SignedValue
    {
        Negative = -1
    }

    /// <summary>
    ///  A 64-bit enum without a member at the lower boundary.
    /// </summary>
    public enum LongSignedValue : long
    {
        None = 0
    }

    /// <summary>
    ///  Flags whose combination crosses the sign bit of an eight-bit backing type.
    /// </summary>
    [Flags]
    public enum SignedFlags : sbyte
    {
        Low = 1,
        Sign = sbyte.MinValue
    }

    /// <summary>
    ///  Flags with both a named high bit and room for unnamed bits.
    /// </summary>
    [Flags]
    public enum UnsignedFlags : ulong
    {
        Low = 1,
        High = 1UL << 62
    }

    /// <summary>
    ///  Flags with more than one name for the same bit.
    /// </summary>
    [Flags]
    public enum AliasedFlags
    {
        First = 1,
        Alias = First
    }
}
