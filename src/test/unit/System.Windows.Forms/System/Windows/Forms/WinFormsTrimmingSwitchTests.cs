// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Drawing.Design;
using System.Reflection;
using System.Resources;
using System.Xml.Linq;
using Microsoft.DotNet.RemoteExecutor;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests feature switches and trim annotations without publishing a trimmed application.
/// </summary>
public class WinFormsTrimmingSwitchTests
{
    private const string BindingSupportSwitch = "System.Windows.Forms.Binding.IsSupported";
    private const string EditorSupportSwitch = "System.Drawing.Design.UITypeEditor.IsSupported";
    private const string ImageIndexSupportSwitch = "System.Windows.Forms.ImageIndexConverter.IsSupported";

    // These linker-visible names must match the runtime settings, and the first values are retained.
    // Mixed settings give each switch a distinct sequence so a feature cannot read another switch.
    [Theory]
    [InlineData(null)]
    [InlineData("11111111")]
    [InlineData("00000000")]
    [InlineData("01010101")]
    [InlineData("10101010")]
    [InlineData("00110011")]
    [InlineData("00001111")]
    public void FeatureSwitchDefinitions_MatchRuntimeSettingsAndCacheFirstValues(string? settings)
    {
        RemoteExecutor.Invoke(static setting =>
        {
            Type? activeXImpl = typeof(Control).GetNestedType("ActiveXImpl", BindingFlags.NonPublic);
            Assert.NotNull(activeXImpl);

            (Type Type, string PropertyName, string SwitchName, bool DefaultValue)[] switches =
            [
                (typeof(Binding), nameof(Binding.IsSupported), BindingSupportSwitch, true),
                (typeof(UITypeEditor), "IsSupported", EditorSupportSwitch, true),
                (activeXImpl, "IsSupported", "System.Windows.Forms.ActiveXImpl.IsSupported", true),
                (typeof(Control), nameof(Control.AreDesignTimeFeaturesSupported), "System.Windows.Forms.Control.AreDesignTimeFeaturesSupported", true),
                (typeof(MdiWindowDialog), "IsSupported", "System.Windows.Forms.MdiWindowDialog.IsSupported", true),
                (typeof(ImageIndexConverter), "IsSupported", ImageIndexSupportSwitch, true),
                (typeof(TypeConverterHelper), "UseComponentModelRegisteredTypes", "System.Windows.Forms.Primitives.TypeConverterHelper.UseComponentModelRegisteredTypes", false),
                (typeof(Control), nameof(Control.UseComponentModelRegisteredTypes), "System.Windows.Forms.Control.UseComponentModelRegisteredTypes", false)
            ];

            const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            List<(PropertyInfo Property, string SwitchName, bool Enabled)> expectations = [];
            foreach (var (index, (type, propertyName, switchName, defaultValue)) in switches.Index())
            {
                Assert.False(AppContext.TryGetSwitch(switchName, out _), switchName);
                bool enabled = defaultValue;
                if (setting.Length > 0)
                {
                    enabled = setting[index] == '1';
                    AppContext.SetSwitch(switchName, enabled);
                }

                PropertyInfo? property = type.GetProperty(propertyName, flags);
                Assert.NotNull(property);
                var definition = property.GetCustomAttribute<FeatureSwitchDefinitionAttribute>();
                Assert.NotNull(definition);
                Assert.Equal(switchName, definition.SwitchName);
                expectations.Add((property, switchName, enabled));
            }

            foreach (var (property, switchName, enabled) in expectations)
            {
                Assert.True(Assert.IsType<bool>(property.GetValue(null)) == enabled, $"{switchName} should be {enabled}.");
            }

            foreach (var (_, switchName, enabled) in expectations)
            {
                AppContext.SetSwitch(switchName, !enabled);
            }

            foreach (var (property, switchName, enabled) in expectations)
            {
                Assert.True(Assert.IsType<bool>(property.GetValue(null)) == enabled, $"{switchName} should retain {enabled}.");
            }

            Dictionary<string, bool> expected = expectations.ToDictionary(item => item.SwitchName, item => item.Enabled);
            AssertFeatureConsumers(expected[BindingSupportSwitch], expected[EditorSupportSwitch], expected[ImageIndexSupportSwitch]);
        }, settings ?? string.Empty).Dispose();
    }

    // The formatter feature definition follows the current runtime setting without invoking the formatter.
    [Fact]
    public void BinaryFormatterFeatureSwitch_MatchesCurrentSetting()
    {
        RemoteExecutor.Invoke(static () =>
        {
            const string switchName = "System.Runtime.Serialization.EnableUnsafeBinaryFormatterSerialization";
            PropertyInfo? property = typeof(FeatureSwitches).GetProperty(
                nameof(FeatureSwitches.EnableUnsafeBinaryFormatterSerialization),
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.NotNull(property);
            var definition = property.GetCustomAttribute<FeatureSwitchDefinitionAttribute>();
            Assert.NotNull(definition);
            Assert.Equal(switchName, definition.SwitchName);

            AppContext.SetSwitch(switchName, false);
            Assert.False(FeatureSwitches.EnableUnsafeBinaryFormatterSerialization);
            AppContext.SetSwitch(switchName, true);
            Assert.True(FeatureSwitches.EnableUnsafeBinaryFormatterSerialization);
        }).Dispose();
    }

    // Disabling PictureBox's legacy WebRequest path selects the same switch used by the linker's substitutions.
    [Theory]
    [InlineData(null, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void PictureBox_WebRequestSubstitutions_MatchRuntimeGuard(bool? enabled, bool expected)
    {
        RemoteExecutor.Invoke(static (setting, expectedValue) =>
        {
            const string switchName = "System.Windows.Forms.PictureBox.UseWebRequest";
            Assert.False(AppContext.TryGetSwitch(switchName, out _));
            if (setting.Length > 0)
            {
                AppContext.SetSwitch(switchName, bool.Parse(setting));
            }

            Type pictureBox = typeof(PictureBox);
            MethodInfo? guard = pictureBox.GetMethod("UseWebRequest", BindingFlags.Static | BindingFlags.NonPublic, Type.EmptyTypes);
            MethodInfo? startLoad = pictureBox.GetMethod("StartLoadViaWebRequest", BindingFlags.Instance | BindingFlags.NonPublic, Type.EmptyTypes);
            Assert.NotNull(guard);
            Assert.NotNull(startLoad);
            Assert.Equal(bool.Parse(expectedValue), Assert.IsType<bool>(guard.Invoke(null, null)));
            Assert.Equal(typeof(void), startLoad.ReturnType);

            using Stream? stream = pictureBox.Assembly.GetManifestResourceStream("ILLink.Substitutions.xml");
            Assert.NotNull(stream);
            XElement? linker = XDocument.Load(stream).Root;
            Assert.NotNull(linker);
            XElement assembly = Assert.Single(
                linker.Elements("assembly"),
                element => (string?)element.Attribute("fullname") == pictureBox.Assembly.GetName().Name);
            XElement substitutions = Assert.Single(
                assembly.Elements("type"),
                element => (string?)element.Attribute("fullname") == pictureBox.FullName);
            Assert.Equal(switchName, (string?)substitutions.Attribute("feature"));
            Assert.Equal("false", (string?)substitutions.Attribute("featurevalue"));
            Assert.False((bool?)substitutions.Attribute("featuredefault") ?? false);

            XElement guardStub = AssertStub(substitutions, guard);
            Assert.Equal("false", (string?)guardStub.Attribute("value"));
            AssertStub(substitutions, startLoad);
        }, enabled?.ToString() ?? string.Empty, expected.ToString()).Dispose();
    }

    // Reflective JSON serialization warns trim-aware callers for both public overloads.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void DataObject_SetDataAsJson_RequiresUnreferencedCode(int parameterCount)
    {
        MethodInfo method = Assert.Single(
            typeof(DataObject).GetMethods(),
            method => method.Name == nameof(DataObject.SetDataAsJson)
                && method.IsGenericMethodDefinition
                && method.GetParameters().Length == parameterCount);

        var diagnostic = method.GetCustomAttribute<RequiresUnreferencedCodeAttribute>();
        Assert.NotNull(diagnostic);
        Assert.Contains("System.Text.Json", diagnostic.Message);
    }

    // A resource binder's dynamically resolved type needs its public parameterless constructor preserved.
    [Fact]
    public void ResXSerializationBinder_BindToType_RequiresPublicParameterlessConstructor()
    {
        MethodInfo? method = typeof(ResXSerializationBinder).GetMethod(nameof(ResXSerializationBinder.BindToType));
        Assert.NotNull(method);
        var requirement = method.GetParameters()[1].GetCustomAttribute<DynamicallyAccessedMembersAttribute>();
        Assert.NotNull(requirement);
        Assert.Equal(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor, requirement.MemberTypes);
    }

    private static XElement AssertStub(XElement substitutions, MethodInfo method)
    {
        string signature = $"{method.ReturnType.FullName} {method.Name}()";
        XElement stub = Assert.Single(
            substitutions.Elements("method"),
            element => (string?)element.Attribute("signature") == signature);
        Assert.Equal("stub", (string?)stub.Attribute("body"));

        return stub;
    }

    private static void AssertFeatureConsumers(bool bindingsSupported, bool editorSupported, bool imageIndexSupported)
    {
        using Control control = new();
        ImageIndexConverter converter = new();

        if (bindingsSupported)
        {
            Assert.Empty(control.DataBindings);
        }
        else
        {
            Assert.Throws<NotSupportedException>(() => control.DataBindings);
        }

        if (editorSupported)
        {
            Assert.Equal(UITypeEditorEditStyle.None, new UITypeEditor().GetEditStyle());
        }
        else
        {
            Assert.Throws<NotSupportedException>(() => new UITypeEditor());
        }

        if (imageIndexSupported)
        {
            Assert.Equal(-1, Assert.IsType<int>(Assert.Single(converter.GetStandardValues(null))));
        }
        else
        {
            Assert.Throws<NotSupportedException>(() => converter.GetStandardValues(null));
        }

        control.ResetBindings();
        Assert.False(control.IsHandleCreated);
    }
}
