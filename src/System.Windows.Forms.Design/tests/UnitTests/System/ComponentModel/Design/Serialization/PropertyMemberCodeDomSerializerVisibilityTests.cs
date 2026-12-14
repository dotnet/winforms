// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.CodeDom.Compiler;
using Microsoft.CSharp;
using Microsoft.VisualBasic;

namespace System.ComponentModel.Design.Serialization.Tests;

public class PropertyMemberCodeDomSerializerVisibilityTests
{
    private const string TargetName = "target";

    // A freshly constructed object only emits assignments for members whose values must always be
    // written. Hidden members, members equal to their DefaultValue, members whose ShouldSerialize
    // method returns false, read-only members without Content visibility, and Content members whose
    // nested values are all default produce nothing.
    [WinFormsFact]
    public void SerializeProperties_DefaultState_EmitsOnlyMembersThatMustBeSerialized()
    {
        DesignerSerializationManager manager = new(new ServiceContainer());
        using IDisposable session = manager.CreateSession();
        VisibilityWidget widget = new();

        CodeStatementCollection statements = new PropertySerializer().SerializeAll(manager, widget);

        Assert.Empty(manager.Errors);
        Assert.Equal(
            [
                ("target.ResetOnlyText", (object?)VisibilityWidget.DefaultResetOnlyText),
                ("target.VisibleText", VisibilityWidget.DefaultVisibleText)
            ],
            GetAssignments(statements));
    }

    // Once values differ from their defaults, the Visible, DefaultValue and ShouldSerialize members are
    // emitted, while the Hidden member and the read-only non-Content member stay excluded. The nested values
    // of both the read-only and the writable Content members are written through the existing instance;
    // the Content member itself is never assigned (every statement's right side is a primitive literal).
    [WinFormsFact]
    public void SerializeProperties_ChangedState_HonorsVisibilityAndShouldSerializeConventions()
    {
        DesignerSerializationManager manager = new(new ServiceContainer());
        using IDisposable session = manager.CreateSession();
        VisibilityWidget widget = CreateChangedWidget();

        CodeStatementCollection statements = new PropertySerializer().SerializeAll(manager, widget);

        Assert.Empty(manager.Errors);
        Assert.Equal(
            [
                ("target.Caption", (object?)"Custom"),
                ("target.Count", 7),
                ("target.ResetOnlyText", VisibilityWidget.DefaultResetOnlyText),
                ("target.Settings.Name", "Primary"),
                ("target.Settings.Size", 3),
                ("target.VisibleText", "Changed visible"),
                ("target.WritableSettings.Name", "Secondary"),
                ("target.WritableSettings.Size", 4)
            ],
            GetAssignments(statements));
    }

    // The CodeDOM produced for the changed object renders to the expected C# and Visual Basic statements,
    // and the excluded members never appear in the generated source.
    [WinFormsTheory]
    [InlineData("C#")]
    [InlineData("VB")]
    public void SerializeProperties_ChangedState_GeneratesExpectedSource(string language)
    {
        DesignerSerializationManager manager = new(new ServiceContainer());
        using IDisposable session = manager.CreateSession();
        VisibilityWidget widget = CreateChangedWidget();

        CodeStatementCollection statements = new PropertySerializer().SerializeAll(manager, widget);

        using CodeDomProvider provider = language == "C#" ? new CSharpCodeProvider() : new VBCodeProvider();
        string terminator = language == "C#" ? ";" : string.Empty;
        string[] lines = GenerateSource(provider, statements);

        Assert.Equal(
            [
                $"target.Caption = \"Custom\"{terminator}",
                $"target.Count = 7{terminator}",
                $"target.ResetOnlyText = \"reset\"{terminator}",
                $"target.Settings.Name = \"Primary\"{terminator}",
                $"target.Settings.Size = 3{terminator}",
                $"target.VisibleText = \"Changed visible\"{terminator}",
                $"target.WritableSettings.Name = \"Secondary\"{terminator}",
                $"target.WritableSettings.Size = 4{terminator}"
            ],
            lines);
    }

    // Deserializing the generated statements onto a fresh object restores every serialized value. Content
    // values are applied to the nested object the target already owns (a writable Content member keeps its
    // instance and its setter is never called), and the Hidden member keeps its constructor value because
    // it was never written.
    [WinFormsFact]
    public void SerializeProperties_ChangedState_RoundTripsOntoExistingContentObject()
    {
        CodeStatementCollection statements;
        DesignerSerializationManager serializeManager = new(new ServiceContainer());
        using (serializeManager.CreateSession())
        {
            statements = new PropertySerializer().SerializeAll(serializeManager, CreateChangedWidget());
            Assert.Empty(serializeManager.Errors);
        }

        DesignerSerializationManager manager = new(new ServiceContainer());
        using IDisposable session = manager.CreateSession();
        VisibilityWidget restored = new();
        WidgetSettings originalWritableSettings = restored.WritableSettings;
        ((IDesignerSerializationManager)manager).SetName(restored, TargetName);

        new PropertySerializer().DeserializeAll(manager, statements);

        Assert.Empty(manager.Errors);
        Assert.Equal("Custom", restored.Caption);
        Assert.Equal(7, restored.Count);
        Assert.Equal("Changed visible", restored.VisibleText);
        Assert.Equal("Primary", restored.Settings.Name);
        Assert.Equal(3, restored.Settings.Size);
        Assert.Same(originalWritableSettings, restored.WritableSettings);
        Assert.Equal(0, restored.WritableSettingsSetterCalls);
        Assert.Equal("Secondary", restored.WritableSettings.Name);
        Assert.Equal(4, restored.WritableSettings.Size);
        Assert.Equal(VisibilityWidget.DefaultHiddenText, restored.HiddenText);
        Assert.Equal(string.Empty, restored.ReadOnlySettings.Name);
    }

    // A Content member that returns null cannot have its contents serialized. The failure is reported as an
    // error naming the owner and the member, and the remaining members are still serialized.
    [WinFormsFact]
    public void SerializeProperties_NullContentMember_ReportsErrorAndKeepsOtherMembers()
    {
        DesignerSerializationManager manager = new(new ServiceContainer());
        using IDisposable session = manager.CreateSession();
        NullContentWidget widget = new();
        ((IDesignerSerializationManager)manager).SetName(widget, TargetName);

        CodeStatementCollection statements = new PropertySerializer().SerializeAll(manager, widget);

        CodeDomSerializerException error = Assert.IsType<CodeDomSerializerException>(Assert.Single(manager.Errors));
        Assert.Equal(string.Format(SR.SerializerNullNestedProperty, TargetName, nameof(NullContentWidget.Content)), error.Message);
        Assert.Equal(
            [
                ("target.Before", (object?)"before"),
                ("target.Trailing", "trailing")
            ],
            GetAssignments(statements));
    }

    // A getter that throws prevents only its own member from being serialized. The failure is reported with
    // the member name and the original exception message, and members sorted after it are still emitted.
    [WinFormsFact]
    public void SerializeProperties_ThrowingGetter_ReportsErrorAndKeepsOtherMembers()
    {
        DesignerSerializationManager manager = new(new ServiceContainer());
        using IDisposable session = manager.CreateSession();

        CodeStatementCollection statements = new PropertySerializer().SerializeAll(manager, new ThrowingGetterWidget());

        CodeDomSerializerException error = Assert.IsType<CodeDomSerializerException>(Assert.Single(manager.Errors));
        Assert.StartsWith(string.Format(SR.SerializerPropertyGenFailed, nameof(ThrowingGetterWidget.Broken), string.Empty)[..^1], error.Message);
        Assert.Contains(ThrowingGetterWidget.GetterMessage, error.Message);
        Assert.Equal(
            [
                ("target.Before", (object?)"before"),
                ("target.Trailing", "trailing")
            ],
            GetAssignments(statements));
    }

    // When a setter throws while loading, the original exception is reported instead of the reflection
    // wrapper and the following assignments are still applied. With a line pragma the error is wrapped
    // in a CodeDomSerializerException that carries the source location.
    [WinFormsTheory]
    [BoolData]
    public void DeserializeStatements_ThrowingSetter_ReportsErrorAndAppliesOtherAssignments(bool withLinePragma)
    {
        DesignerSerializationManager manager = new(new ServiceContainer());
        using IDisposable session = manager.CreateSession();
        ThrowingSetterWidget widget = new();
        ((IDesignerSerializationManager)manager).SetName(widget, TargetName);

        CodeVariableReferenceExpression target = new(TargetName);
        CodeAssignStatement brokenAssignment = new(new CodePropertyReferenceExpression(target, nameof(ThrowingSetterWidget.Broken)), new CodePrimitiveExpression("value"));
        CodeLinePragma linePragma = new("Widget.Designer.cs", 12);
        if (withLinePragma)
        {
            brokenAssignment.LinePragma = linePragma;
        }

        CodeStatementCollection statements =
        [
            new CodeAssignStatement(new CodePropertyReferenceExpression(target, nameof(ThrowingSetterWidget.Before)), new CodePrimitiveExpression("before")),
            brokenAssignment,
            new CodeAssignStatement(new CodePropertyReferenceExpression(target, nameof(ThrowingSetterWidget.After)), new CodePrimitiveExpression("after"))
        ];

        new PropertySerializer().DeserializeAll(manager, statements);

        object? error = Assert.Single(manager.Errors);
        if (withLinePragma)
        {
            CodeDomSerializerException wrapped = Assert.IsType<CodeDomSerializerException>(error);
            Assert.Same(linePragma, wrapped.LinePragma);
            Assert.Equal(ThrowingSetterWidget.SetterMessage, Assert.IsType<InvalidOperationException>(wrapped.InnerException).Message);
        }
        else
        {
            Assert.Equal(ThrowingSetterWidget.SetterMessage, Assert.IsType<InvalidOperationException>(error).Message);
        }

        Assert.Equal("before", widget.Before);
        Assert.Equal("after", widget.After);
    }

    private static VisibilityWidget CreateChangedWidget()
    {
        VisibilityWidget widget = new()
        {
            HiddenText = "Changed hidden",
            VisibleText = "Changed visible",
            Count = 7,
            Caption = "Custom"
        };

        widget.Settings.Name = "Primary";
        widget.Settings.Size = 3;
        widget.WritableSettings.Name = "Secondary";
        widget.WritableSettings.Size = 4;
        widget.ReadOnlySettings.Name = "Ignored";
        return widget;
    }

    private static (string Target, object? Value)[] GetAssignments(CodeStatementCollection statements)
        => [.. statements.Cast<CodeStatement>().Select(statement =>
        {
            CodeAssignStatement assignment = Assert.IsType<CodeAssignStatement>(statement);
            return (Describe(assignment.Left), Assert.IsType<CodePrimitiveExpression>(assignment.Right).Value);
        })];

    private static string Describe(CodeExpression expression) => expression switch
    {
        CodeVariableReferenceExpression variable => variable.VariableName,
        CodePropertyReferenceExpression property => $"{Describe(property.TargetObject)}.{property.PropertyName}",
        _ => throw new InvalidOperationException($"Unexpected expression {expression.GetType().Name}.")
    };

    private static string[] GenerateSource(CodeDomProvider provider, CodeStatementCollection statements)
    {
        using StringWriter writer = new();
        CodeGeneratorOptions options = new();
        foreach (CodeStatement statement in statements)
        {
            provider.GenerateCodeFromStatement(statement, writer, options);
        }

        return writer.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private sealed class PropertySerializer : CodeDomSerializer
    {
        public CodeStatementCollection SerializeAll(IDesignerSerializationManager manager, object value)
        {
            // Resolving the object's CodeDomSerializer registers the CodeDOM serialization provider, which also
            // supplies member serializers, exactly as happens when a designer serializes its root component.
            Assert.NotNull(manager.GetSerializer(value.GetType(), typeof(CodeDomSerializer)));
            SetExpression(manager, value, new CodeVariableReferenceExpression(TargetName));
            CodeStatementCollection statements = [];
            SerializeProperties(manager, statements, value, [DesignOnlyAttribute.No]);
            return statements;
        }

        public void DeserializeAll(IDesignerSerializationManager manager, CodeStatementCollection statements)
        {
            foreach (CodeStatement statement in statements)
            {
                DeserializeStatement(manager, statement);
            }
        }
    }

    public sealed class VisibilityWidget
    {
        public const string DefaultHiddenText = "hidden";
        public const string DefaultVisibleText = "visible";
        public const string DefaultCaption = "caption";
        public const string DefaultResetOnlyText = "reset";

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string HiddenText { get; set; } = DefaultHiddenText;

        public string VisibleText { get; set; } = DefaultVisibleText;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        [DefaultValue(5)]
        public int Count { get; set; } = 5;

        public string Caption { get; set; } = DefaultCaption;

        private bool ShouldSerializeCaption() => Caption != DefaultCaption;

        private void ResetCaption() => Caption = DefaultCaption;

        // A Reset method alone does not tell the serializer that the current value is the default.
        public string ResetOnlyText { get; set; } = DefaultResetOnlyText;

        private void ResetResetOnlyText() => ResetOnlyText = DefaultResetOnlyText;

        public WidgetSettings ReadOnlySettings { get; } = new();

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public WidgetSettings Settings { get; } = new();

        private WidgetSettings _writableSettings = new();

        // Read-only (private setter) and not Content, so the counter itself is never serialized.
        public int WritableSettingsSetterCalls { get; private set; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public WidgetSettings WritableSettings
        {
            get => _writableSettings;
            set
            {
                WritableSettingsSetterCalls++;
                _writableSettings = value;
            }
        }
    }

    public sealed class WidgetSettings
    {
        [DefaultValue("")]
        public string Name { get; set; } = string.Empty;

        [DefaultValue(0)]
        public int Size { get; set; }
    }

    public sealed class NullContentWidget
    {
        public string Before { get; set; } = "before";

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public WidgetSettings? Content => null;

        // Sorts after the failing member, so it proves serialization continues past the error.
        public string Trailing { get; set; } = "trailing";
    }

    public sealed class ThrowingGetterWidget
    {
        public const string GetterMessage = "Getter failure";

        public string Before { get; set; } = "before";

        public string Broken
        {
            get => throw new InvalidOperationException(GetterMessage);
            set { }
        }

        // Sorts after the failing member, so it proves serialization continues past the error.
        public string Trailing { get; set; } = "trailing";
    }

    public sealed class ThrowingSetterWidget
    {
        public const string SetterMessage = "Setter failure";

        public string? Before { get; set; }

        public string? Broken
        {
            get => null;
            set => throw new InvalidOperationException(SetterMessage);
        }

        public string? After { get; set; }
    }
}
