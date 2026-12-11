// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.ComponentModel;
using System.ComponentModel.Design;
using System.Drawing;

namespace System.Windows.Forms.Design.Tests;

public class InheritedPropertyDescriptorTests
{
    [Fact]
    public void InheritedPropertyDescriptor_GetValue_ReturnsExpected()
    {
        using Control control = new();
        InheritedPropertyDescriptor inheritedPropertyDescriptor = control.GetInheritedPropertyDescriptor(nameof(Control.Size));

        Size size = (Size)inheritedPropertyDescriptor.GetValue(control);
        size.Height.Should().Be(0);

        control.Size = new Size(0, 120);
        size = (Size)inheritedPropertyDescriptor.GetValue(control);
        size.Height.Should().Be(120);
    }

    [Fact]
    public void InheritedPropertyDescriptor_ResetValue_ReturnsExpected()
    {
        using Control control = new();
        InheritedPropertyDescriptor inheritedPropertyDescriptor = control.GetInheritedPropertyDescriptor(nameof(Control.Anchor));

        AnchorStyles anchor = (AnchorStyles)inheritedPropertyDescriptor.GetValue(control);
        anchor.Should().Be(AnchorStyles.Top | AnchorStyles.Left);

        control.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Bottom;
        anchor = (AnchorStyles)inheritedPropertyDescriptor.GetValue(control);
        anchor.Should().Be(AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Bottom);

        inheritedPropertyDescriptor.ResetValue(control);
        anchor = (AnchorStyles)inheritedPropertyDescriptor.GetValue(control);
        anchor.Should().Be(AnchorStyles.Top | AnchorStyles.Left);
    }

    [Fact]
    public void InheritedPropertyDescriptor_SetValue_ReturnsExpected()
    {
        using Control control = new();
        InheritedPropertyDescriptor inheritedPropertyDescriptor = control.GetInheritedPropertyDescriptor(nameof(Control.BackColor));

        Color backColor = (Color)inheritedPropertyDescriptor.GetValue(control);
        backColor.Name.Should().Be("Control");

        inheritedPropertyDescriptor.SetValue(control, Color.Purple);
        backColor = (Color)inheritedPropertyDescriptor.GetValue(control);
        backColor.Name.Should().Be("Purple");
    }

    [Fact]
    public void InheritedPropertyDescriptor_ShouldSerializeValue_ReturnsExpected()
    {
        using Control control = new();
        InheritedPropertyDescriptor inheritedPropertyDescriptor = control.GetInheritedPropertyDescriptor(nameof(Control.Visible));

        inheritedPropertyDescriptor.ShouldSerializeValue(control).Should().BeFalse();

        control.Visible = !control.Visible;
        inheritedPropertyDescriptor.ShouldSerializeValue(control).Should().BeTrue();
    }

    [WinFormsTheory]
    [InlineData(InheritanceLevel.NotInherited, false, true, "default")]
    [InlineData(InheritanceLevel.Inherited, false, false, "inherited")]
    [InlineData(InheritanceLevel.InheritedReadOnly, true, false, "inherited")]
    public void InheritedComponent_Baseline_GovernsResetAndSerialization(
        InheritanceLevel level,
        bool expectedReadOnly,
        bool expectedInitialShouldSerialize,
        string expectedBaseline)
    {
        // A value set by the base class becomes the baseline of an inherited component: it is not serialized
        // again and reset returns to it instead of the declared default. Components added in this designer
        // keep the declared default, and privately inherited components cannot be edited at all.
        using InheritanceDesignSurface context = new();
        InheritanceTestComponent component = context.Add("component", new InheritanceAttribute(level), c => c.Text = "inherited");

        PropertyDescriptor text = TypeDescriptor.GetProperties(component)[nameof(InheritanceTestComponent.Text)];

        text.IsReadOnly.Should().Be(expectedReadOnly);
        (text is InheritedPropertyDescriptor).Should().Be(level == InheritanceLevel.Inherited);
        text.GetValue(component).Should().Be("inherited");
        text.ShouldSerializeValue(component).Should().Be(expectedInitialShouldSerialize);
        text.CanResetValue(component).Should().Be(expectedInitialShouldSerialize);
        if (expectedReadOnly)
        {
            text.Should().NotBeOfType<InheritedPropertyDescriptor>();
            return;
        }

        text.Attributes[typeof(DefaultValueAttribute)].Should().Be(new DefaultValueAttribute(expectedBaseline));

        text.SetValue(component, "local");
        text.ShouldSerializeValue(component).Should().BeTrue();
        text.CanResetValue(component).Should().BeTrue();

        text.ResetValue(component);
        component.Text.Should().Be(expectedBaseline);
        text.ShouldSerializeValue(component).Should().BeFalse();
        text.CanResetValue(component).Should().BeFalse();

        // Changing the value back to the declared default is an explicit override of an inherited value, so
        // it must still be written out; for other components it is simply the default.
        bool isInherited = level == InheritanceLevel.Inherited;
        text.SetValue(component, "default");
        text.ShouldSerializeValue(component).Should().Be(isInherited);
        text.CanResetValue(component).Should().Be(isInherited);
    }

    [WinFormsFact]
    public void RootComponent_LoadedValue_IsBaselineEvenWhenNotInherited()
    {
        // The root being designed is always treated as inherited from its base class, so a value it already
        // has when the designer loads is the baseline even though the root is not reported as inherited.
        using InheritanceDesignSurface context = new();
        IComponent root = context.Host.RootComponent;

        PropertyDescriptor text = TypeDescriptor.GetProperties(root)["Text"];

        text.Should().BeOfType<InheritedPropertyDescriptor>();
        text.GetValue(root).Should().Be("inherited");
        text.ShouldSerializeValue(root).Should().BeFalse();
        text.CanResetValue(root).Should().BeFalse();

        text.SetValue(root, "default");
        text.ShouldSerializeValue(root).Should().BeTrue();

        text.ResetValue(root);
        text.GetValue(root).Should().Be("inherited");
        text.ShouldSerializeValue(root).Should().BeFalse();
    }

    [Fact]
    public void InheritedPropertyDescriptor_InheritedValue_IsRecordedAsOriginalValue()
    {
        // The value present when inheritance is captured is kept as the original value and the baseline,
        // independent of later edits.
        BaselineComponent component = new() { Text = "inherited" };
        InheritedPropertyDescriptor text = component.GetInheritedPropertyDescriptor(nameof(BaselineComponent.Text));

        component.Text = "local";

        text.OriginalValue.Should().Be("inherited");
        text.ShouldSerializeValue(component).Should().BeTrue();
        text.ResetValue(component);
        component.Text.Should().Be("inherited");
    }

    [Fact]
    public void InheritedPropertyDescriptor_DefaultStateWithoutDefaultValue_DefersToPropertyMethods()
    {
        // A property at its default state without a declared default has no captured baseline, so the
        // property's own ShouldSerialize and Reset methods keep deciding serialization and reset.
        BaselineComponent component = new();
        InheritedPropertyDescriptor count = component.GetInheritedPropertyDescriptor(nameof(BaselineComponent.Count));

        count.Attributes[typeof(DefaultValueAttribute)].Should().BeNull();
        count.ShouldSerializeValue(component).Should().BeFalse();

        component.Count = 7;
        count.ShouldSerializeValue(component).Should().BeTrue();
        count.CanResetValue(component).Should().BeTrue();

        count.ResetValue(component);
        component.Count.Should().Be(BaselineComponent.DefaultCount);
        count.ShouldSerializeValue(component).Should().BeFalse();
    }

    [Fact]
    public void InheritedPropertyDescriptor_CloneableContentBaseline_DetectsInPlaceChanges()
    {
        // Content values are snapshotted by cloning, so editing the inherited object in place is detected and
        // reset restores the inherited snapshot.
        BaselineComponent component = new();
        component.Settings.Value = 3;
        InheritedPropertyDescriptor settings = component.GetInheritedPropertyDescriptor(nameof(BaselineComponent.Settings));

        settings.ShouldSerializeValue(component).Should().BeFalse();
        settings.CanResetValue(component).Should().BeFalse();

        component.Settings.Value = 4;
        settings.ShouldSerializeValue(component).Should().BeTrue();
        settings.CanResetValue(component).Should().BeTrue();

        settings.ResetValue(component);
        component.Settings.Value.Should().Be(3);
        settings.ShouldSerializeValue(component).Should().BeFalse();
    }

    [Fact]
    public void InheritedPropertyDescriptor_NonCloneableContent_DefersToPropertyMethods()
    {
        // A content value that cannot be snapshotted has no reliable baseline, so serialization falls back to
        // the property's own ShouldSerialize method rather than comparing against a shared live instance.
        BaselineComponent component = new();
        component.Plain.Value = 3;
        InheritedPropertyDescriptor plain = component.GetInheritedPropertyDescriptor(nameof(BaselineComponent.Plain));

        plain.Attributes[typeof(DefaultValueAttribute)].Should().BeNull();
        plain.ShouldSerializeValue(component).Should().BeTrue();

        component.Plain.Value = 0;
        plain.ShouldSerializeValue(component).Should().BeFalse();
    }

    [Theory]
    [InlineData(nameof(BaselineComponent.LockedContent), true)]
    [InlineData(nameof(BaselineComponent.LockedLabel), false)]
    public void InheritedPropertyDescriptor_ReadOnlyProperty_SerializesOnlyChangedContent(string propertyName, bool serializesWhenChanged)
    {
        // A read-only inherited property can only be serialized through its contents, so it is written only
        // when its own ShouldSerialize method reports a change and it is marked as content.
        BaselineComponent component = new();
        InheritedPropertyDescriptor property = component.GetInheritedPropertyDescriptor(propertyName);

        property.IsReadOnly.Should().BeTrue();
        property.ShouldSerializeValue(component).Should().BeFalse();

        component.LockedChanged = true;
        property.ShouldSerializeValue(component).Should().Be(serializesWhenChanged);
    }

    [Fact]
    public void InheritedPropertyDescriptor_ComponentCollection_OriginalValueIsSnapshot()
    {
        // The inherited items of a component collection are copied when inheritance is captured, so items
        // added in the derived designer are not mistaken for inherited ones.
        using Component inherited = new();
        using Component added = new();
        BaselineComponent component = new();
        component.Components.Add(inherited);
        InheritedPropertyDescriptor components = component.GetInheritedPropertyDescriptor(nameof(BaselineComponent.Components));

        component.Components.Add(added);

        components.SerializationVisibility.Should().Be(DesignerSerializationVisibility.Content);
        components.OriginalValue.Should().BeOfType<object[]>().Which.Should().Equal(inherited);
    }

    /// <summary>
    ///  Exposes the property shapes whose inherited baselines are captured differently.
    /// </summary>
    private sealed class BaselineComponent : Component
    {
        public const int DefaultCount = 5;

        [DefaultValue("default")]
        public string Text { get; set; } = "default";

        public int Count { get; set; } = DefaultCount;

        private bool ShouldSerializeCount() => Count != DefaultCount;

        private void ResetCount() => Count = DefaultCount;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public CloneableSettings Settings { get; set; } = new();

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public PlainSettings Plain { get; set; } = new();

        private bool ShouldSerializePlain() => Plain.Value != 0;

        [Browsable(false)]
        public bool LockedChanged { get; set; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public PlainSettings LockedContent { get; } = new();

        private bool ShouldSerializeLockedContent() => LockedChanged;

        public string LockedLabel => "label";

        private bool ShouldSerializeLockedLabel() => LockedChanged;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
        public List<Component> Components { get; } = [];
    }

    private sealed class CloneableSettings : ICloneable
    {
        public int Value { get; set; }

        public object Clone() => new CloneableSettings { Value = Value };

        public override bool Equals(object obj) => obj is CloneableSettings other && other.Value == Value;

        public override int GetHashCode() => Value;
    }

    private sealed class PlainSettings
    {
        public int Value { get; set; }
    }
}
