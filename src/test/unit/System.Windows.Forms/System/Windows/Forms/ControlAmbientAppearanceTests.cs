// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Drawing;
using Moq;

namespace System.Windows.Forms.Tests;

/// <summary>
///  Tests how unset appearance properties of <see cref="Control"/> resolve through the parent chain and
///  the site's <see cref="AmbientProperties"/>, how explicit overrides stay stable, and how the Reset
///  methods restore inheritance.
/// </summary>
public class ControlAmbientAppearanceTests
{
    // Scenario: a sited child that is parented resolves its unset appearance from the parent, even when
    // the parent has no explicit values, and only falls back to the site's ambient values once it is
    // removed from the parent.
    [WinFormsFact]
    public void Control_UnsetAppearance_ParentTakesPrecedenceOverSiteAmbientProperties()
    {
        using Font ambientFont = CreateFontDifferentFromDefault(sizeOffset: 3f);
        using Font parentFont = new("Arial", 9f);
        AmbientProperties ambient = new()
        {
            BackColor = Color.Red,
            ForeColor = Color.Blue,
            Font = ambientFont,
            Cursor = Cursors.Hand
        };

        using Control explicitParent = new()
        {
            BackColor = Color.Green,
            ForeColor = Color.Yellow,
            Font = parentFont,
            Cursor = Cursors.Cross
        };
        using Control defaultParent = new();
        using Control child = new()
        {
            Site = CreateSite(ambient)
        };

        explicitParent.Controls.Add(child);
        Assert.Equal(Color.Green, child.BackColor);
        Assert.Equal(Color.Yellow, child.ForeColor);
        Assert.Same(parentFont, child.Font);
        Assert.Same(Cursors.Cross, child.Cursor);

        // A parent without explicit values still wins over the child's site.
        defaultParent.Controls.Add(child);
        Assert.Equal(Control.DefaultBackColor, child.BackColor);
        Assert.Equal(Control.DefaultForeColor, child.ForeColor);
        Assert.Same(Control.DefaultFont, child.Font);
        Assert.Same(Cursors.Default, child.Cursor);

        AppearanceChangeCounter counter = new(child);
        defaultParent.Controls.Remove(child);
        Assert.Null(child.Parent);
        Assert.Equal(Color.Red, child.BackColor);
        Assert.Equal(Color.Blue, child.ForeColor);
        Assert.Same(ambientFont, child.Font);
        Assert.Same(Cursors.Hand, child.Cursor);
        Assert.Equal(1, counter.BackColor);
        Assert.Equal(1, counter.ForeColor);
        Assert.Equal(1, counter.Font);
        Assert.Equal(0, counter.RightToLeft);

        // CursorChanged is intentionally not counted: reparenting does not compare cursors.
    }

    // Scenario: an unsited child picks up the ambient values that its parent receives from the parent's
    // site. RightToLeft has no ambient source and keeps its default.
    [WinFormsFact]
    public void Control_UnsetAppearance_InheritsParentSiteAmbientProperties()
    {
        using Font ambientFont = new("Arial", 12f);
        AmbientProperties ambient = new()
        {
            BackColor = Color.Red,
            ForeColor = Color.Blue,
            Font = ambientFont,
            Cursor = Cursors.Hand
        };

        using Control parent = new()
        {
            Site = CreateSite(ambient)
        };
        using Control child = new();
        parent.Controls.Add(child);

        Assert.Null(child.Site);
        Assert.Equal(Color.Red, child.BackColor);
        Assert.Equal(Color.Blue, child.ForeColor);
        Assert.Same(ambientFont, child.Font);
        Assert.Same(Cursors.Hand, child.Cursor);
        Assert.Equal(RightToLeft.No, child.RightToLeft);
    }

    // Scenario: when the parent's site supplies different ambient values, unset children follow and get
    // BackColor, ForeColor and Font changed events, while children with explicit values keep them and get
    // no events. Unset children also resolve the new ambient Cursor; the site setter's CursorChanged
    // notification is covered by the existing Site tests and is not counted here.
    [WinFormsFact]
    public void Control_ParentSiteAmbientChange_PropagatesOnlyToUnsetChildren()
    {
        using Font fontA = CreateFontDifferentFromDefault(sizeOffset: 3f);
        using Font fontB = CreateFontDifferentFromDefault(sizeOffset: 6f);
        using Font overrideFont = new("Arial", 9f);
        AmbientProperties ambientA = new()
        {
            BackColor = Color.Red,
            ForeColor = Color.Blue,
            Font = fontA,
            Cursor = Cursors.Hand
        };
        AmbientProperties ambientB = new()
        {
            BackColor = Color.Navy,
            ForeColor = Color.White,
            Font = fontB,
            Cursor = Cursors.IBeam
        };

        using Control parent = new()
        {
            Site = CreateSite(ambientA)
        };
        using Control unsetChild = new();
        using Control overriddenChild = new()
        {
            BackColor = Color.Green,
            ForeColor = Color.Yellow,
            Font = overrideFont,
            Cursor = Cursors.Cross,
            RightToLeft = RightToLeft.Yes
        };
        parent.Controls.Add(unsetChild);
        parent.Controls.Add(overriddenChild);
        Assert.Equal(Color.Red, unsetChild.BackColor);
        Assert.Same(fontA, unsetChild.Font);

        AppearanceChangeCounter unsetCounter = new(unsetChild);
        AppearanceChangeCounter overriddenCounter = new(overriddenChild);

        parent.Site = CreateSite(ambientB);
        Assert.Equal(Color.Navy, unsetChild.BackColor);
        Assert.Equal(Color.White, unsetChild.ForeColor);
        Assert.Same(fontB, unsetChild.Font);
        Assert.Same(Cursors.IBeam, unsetChild.Cursor);
        Assert.Equal(1, unsetCounter.BackColor);
        Assert.Equal(1, unsetCounter.ForeColor);
        Assert.Equal(1, unsetCounter.Font);
        AssertExplicitValuesUnchanged();
        overriddenCounter.AssertNone();

        // Removing the site entirely falls back to the control defaults.
        parent.Site = null;
        Assert.Equal(Control.DefaultBackColor, unsetChild.BackColor);
        Assert.Equal(Control.DefaultForeColor, unsetChild.ForeColor);
        Assert.Same(Control.DefaultFont, unsetChild.Font);
        Assert.Same(Cursors.Default, unsetChild.Cursor);
        Assert.Equal(2, unsetCounter.BackColor);
        Assert.Equal(2, unsetCounter.ForeColor);
        Assert.Equal(2, unsetCounter.Font);
        AssertExplicitValuesUnchanged();
        overriddenCounter.AssertNone();

        void AssertExplicitValuesUnchanged()
        {
            Assert.Equal(Color.Green, overriddenChild.BackColor);
            Assert.Equal(Color.Yellow, overriddenChild.ForeColor);
            Assert.Same(overrideFont, overriddenChild.Font);
            Assert.Same(Cursors.Cross, overriddenChild.Cursor);
            Assert.Equal(RightToLeft.Yes, overriddenChild.RightToLeft);
        }
    }

    // Scenario: a grandchild inherits through an unset intermediate control; an override on the
    // intermediate masks later grandparent changes; resetting the intermediate restores the grandparent's
    // current values, and each transition raises exactly one changed event on the grandchild.
    [WinFormsFact]
    public void Control_UnsetAppearance_InheritsThroughIntermediateAndResetRestoresGrandparentValues()
    {
        using Font grandparentFont = new("Arial", 8f);
        using Font intermediateFont = new("Arial", 10f);
        using Font updatedGrandparentFont = new("Arial", 12f);
        using Control grandparent = new()
        {
            BackColor = Color.Red,
            ForeColor = Color.Blue,
            Font = grandparentFont,
            Cursor = Cursors.Hand,
            RightToLeft = RightToLeft.Yes
        };
        using Control intermediate = new();
        using Control grandchild = new();
        grandparent.Controls.Add(intermediate);
        intermediate.Controls.Add(grandchild);

        Assert.Equal(Color.Red, grandchild.BackColor);
        Assert.Equal(Color.Blue, grandchild.ForeColor);
        Assert.Same(grandparentFont, grandchild.Font);
        Assert.Same(Cursors.Hand, grandchild.Cursor);
        Assert.Equal(RightToLeft.Yes, grandchild.RightToLeft);

        AppearanceChangeCounter intermediateCounter = new(intermediate);
        AppearanceChangeCounter grandchildCounter = new(grandchild);

        intermediate.BackColor = Color.Green;
        intermediate.ForeColor = Color.Yellow;
        intermediate.Font = intermediateFont;
        intermediate.Cursor = Cursors.Cross;
        intermediate.RightToLeft = RightToLeft.No;
        Assert.Equal(Color.Green, grandchild.BackColor);
        Assert.Equal(Color.Yellow, grandchild.ForeColor);
        Assert.Same(intermediateFont, grandchild.Font);
        Assert.Same(Cursors.Cross, grandchild.Cursor);
        Assert.Equal(RightToLeft.No, grandchild.RightToLeft);
        intermediateCounter.AssertAll(1);
        grandchildCounter.AssertAll(1);

        // Grandparent changes are masked by the intermediate override. RightToLeft is left unchanged
        // here so that resetting the intermediate below still changes the effective value.
        grandparent.BackColor = Color.Navy;
        grandparent.ForeColor = Color.White;
        grandparent.Font = updatedGrandparentFont;
        grandparent.Cursor = Cursors.SizeAll;
        Assert.Equal(Color.Green, grandchild.BackColor);
        Assert.Equal(Color.Yellow, grandchild.ForeColor);
        Assert.Same(intermediateFont, grandchild.Font);
        Assert.Same(Cursors.Cross, grandchild.Cursor);
        intermediateCounter.AssertAll(1);
        grandchildCounter.AssertAll(1);

        intermediate.ResetBackColor();
        intermediate.ResetForeColor();
        intermediate.ResetFont();
        intermediate.ResetCursor();
        intermediate.ResetRightToLeft();
        Assert.Equal(Color.Navy, intermediate.BackColor);
        Assert.Equal(Color.Navy, grandchild.BackColor);
        Assert.Equal(Color.White, grandchild.ForeColor);
        Assert.Same(updatedGrandparentFont, grandchild.Font);
        Assert.Same(Cursors.SizeAll, grandchild.Cursor);
        Assert.Equal(RightToLeft.Yes, grandchild.RightToLeft);
        intermediateCounter.AssertAll(2);
        grandchildCounter.AssertAll(2);
    }

    // Scenario: an explicit child value that equals the inherited value raises no event but is still a
    // local override: it survives later parent changes, and resetting it raises one event and restores
    // the parent's current value.
    [WinFormsFact]
    public void Control_ExplicitValueEqualToInheritedValue_RemainsStableUntilReset()
    {
        using Font parentFont = new("Arial", 9f);
        using Font equalFont = new("Arial", 9f);
        using Font updatedParentFont = new("Arial", 12f);
        using Control parent = new()
        {
            BackColor = Color.Red,
            ForeColor = Color.Blue,
            Font = parentFont,
            Cursor = Cursors.Hand,
            RightToLeft = RightToLeft.Yes
        };
        using Control child = new();
        parent.Controls.Add(child);
        AppearanceChangeCounter counter = new(child);

        child.BackColor = Color.Red;
        child.ForeColor = Color.Blue;
        child.Font = equalFont;
        child.Cursor = Cursors.Hand;
        child.RightToLeft = RightToLeft.Yes;
        Assert.Same(equalFont, child.Font);
        counter.AssertAll(0);
        AssertShouldSerialize(child, expected: true);

        parent.BackColor = Color.Navy;
        parent.ForeColor = Color.White;
        parent.Font = updatedParentFont;
        parent.Cursor = Cursors.Cross;
        parent.RightToLeft = RightToLeft.No;
        Assert.Equal(Color.Red, child.BackColor);
        Assert.Equal(Color.Blue, child.ForeColor);
        Assert.Same(equalFont, child.Font);
        Assert.Same(Cursors.Hand, child.Cursor);
        Assert.Equal(RightToLeft.Yes, child.RightToLeft);
        counter.AssertAll(0);

        child.ResetBackColor();
        child.ResetForeColor();
        child.ResetFont();
        child.ResetCursor();
        child.ResetRightToLeft();
        Assert.Equal(Color.Navy, child.BackColor);
        Assert.Equal(Color.White, child.ForeColor);
        Assert.Same(updatedParentFont, child.Font);
        Assert.Same(Cursors.Cross, child.Cursor);
        Assert.Equal(RightToLeft.No, child.RightToLeft);
        counter.AssertAll(1);
        AssertShouldSerialize(child, expected: false);
    }

    // Scenario: resetting a color or RightToLeft override that equals the inherited value raises no
    // changed event, and the child follows the parent again afterwards. Resetting an equal Font or Cursor
    // override currently raises one event, because those setters compare against the new local value
    // rather than the resolved value.
    [WinFormsFact]
    public void Control_ResetOverrideEqualToInheritedValue_RestoresInheritance()
    {
        using Font parentFont = new("Arial", 9f);
        using Font updatedParentFont = new("Arial", 12f);
        using Control parent = new()
        {
            BackColor = Color.Red,
            ForeColor = Color.Blue,
            Font = parentFont,
            Cursor = Cursors.Hand,
            RightToLeft = RightToLeft.Yes
        };
        using Control child = new()
        {
            BackColor = Color.Red,
            ForeColor = Color.Blue,
            Font = parentFont,
            Cursor = Cursors.Hand,
            RightToLeft = RightToLeft.Yes
        };
        parent.Controls.Add(child);
        AppearanceChangeCounter counter = new(child);

        child.ResetBackColor();
        child.ResetForeColor();
        child.ResetRightToLeft();
        child.ResetFont();
        child.ResetCursor();
        Assert.Equal(Color.Red, child.BackColor);
        Assert.Equal(Color.Blue, child.ForeColor);
        Assert.Equal(RightToLeft.Yes, child.RightToLeft);
        Assert.Same(parentFont, child.Font);
        Assert.Same(Cursors.Hand, child.Cursor);
        Assert.Equal(0, counter.BackColor);
        Assert.Equal(0, counter.ForeColor);
        Assert.Equal(0, counter.RightToLeft);
        Assert.Equal(1, counter.Font);
        Assert.Equal(1, counter.Cursor);
        AssertShouldSerialize(child, expected: false);

        parent.BackColor = Color.Navy;
        parent.ForeColor = Color.White;
        parent.RightToLeft = RightToLeft.No;
        parent.Font = updatedParentFont;
        parent.Cursor = Cursors.Cross;
        Assert.Equal(Color.Navy, child.BackColor);
        Assert.Equal(Color.White, child.ForeColor);
        Assert.Equal(RightToLeft.No, child.RightToLeft);
        Assert.Same(updatedParentFont, child.Font);
        Assert.Same(Cursors.Cross, child.Cursor);
        Assert.Equal(1, counter.BackColor);
        Assert.Equal(1, counter.ForeColor);
        Assert.Equal(1, counter.RightToLeft);
        Assert.Equal(2, counter.Font);
        Assert.Equal(2, counter.Cursor);
    }

    // Scenario: on an unparented sited control, explicit values override the site's ambient values and
    // the Reset methods restore them with one changed event each. RightToLeft has no ambient source and
    // resets to its default.
    [WinFormsFact]
    public void Control_ResetOnSitedControl_RestoresSiteAmbientValues()
    {
        using Font ambientFont = new("Arial", 12f);
        using Font overrideFont = new("Arial", 9f);
        AmbientProperties ambient = new()
        {
            BackColor = Color.Red,
            ForeColor = Color.Blue,
            Font = ambientFont,
            Cursor = Cursors.Hand
        };
        using Control control = new()
        {
            Site = CreateSite(ambient)
        };
        AppearanceChangeCounter counter = new(control);

        control.BackColor = Color.Green;
        control.ForeColor = Color.Yellow;
        control.Font = overrideFont;
        control.Cursor = Cursors.Cross;
        control.RightToLeft = RightToLeft.Yes;
        Assert.Equal(Color.Green, control.BackColor);
        Assert.Equal(Color.Yellow, control.ForeColor);
        Assert.Same(overrideFont, control.Font);
        Assert.Same(Cursors.Cross, control.Cursor);
        Assert.Equal(RightToLeft.Yes, control.RightToLeft);
        counter.AssertAll(1);

        control.ResetBackColor();
        control.ResetForeColor();
        control.ResetFont();
        control.ResetCursor();
        control.ResetRightToLeft();
        Assert.Equal(Color.Red, control.BackColor);
        Assert.Equal(Color.Blue, control.ForeColor);
        Assert.Same(ambientFont, control.Font);
        Assert.Same(Cursors.Hand, control.Cursor);
        Assert.Equal(RightToLeft.No, control.RightToLeft);
        counter.AssertAll(2);
        AssertShouldSerialize(control, expected: false);
    }

    // Scenario: ambient properties that leave values unset (empty colors, null font and cursor) fall back
    // to the control defaults for those values only.
    [WinFormsFact]
    public void Control_PartialSiteAmbientProperties_UnsetValuesUseDefaults()
    {
        AmbientProperties ambient = new()
        {
            ForeColor = Color.Blue
        };
        using Control control = new()
        {
            Site = CreateSite(ambient)
        };

        Assert.Equal(Color.Blue, control.ForeColor);
        Assert.Equal(Control.DefaultBackColor, control.BackColor);
        Assert.Same(Control.DefaultFont, control.Font);
        Assert.Same(Cursors.Default, control.Cursor);
    }

    // Scenario: a translucent ambient BackColor is used only by controls that support transparent back
    // colors; other controls fall back to the default back color.
    [WinFormsTheory]
    [BoolData]
    public void Control_BackColor_TranslucentSiteAmbient_UsedOnlyWhenTransparencySupported(bool supportsTransparency)
    {
        Color translucent = Color.FromArgb(128, Color.Red);
        AmbientProperties ambient = new()
        {
            BackColor = translucent
        };
        using TransparencyControl control = new(supportsTransparency)
        {
            Site = CreateSite(ambient)
        };

        Assert.Equal(supportsTransparency ? translucent : Control.DefaultBackColor, control.BackColor);
    }

    // Scenario: a transparent parent BackColor is inherited only by children that support transparent back
    // colors. Other children use the default back color and do not consult their site's ambient color.
    [WinFormsTheory]
    [BoolData]
    public void Control_BackColor_TransparentParent_InheritedOnlyWhenTransparencySupported(bool supportsTransparency)
    {
        AmbientProperties ambient = new()
        {
            BackColor = Color.Red
        };
        using TransparencyControl parent = new(supportsTransparency: true)
        {
            BackColor = Color.Transparent
        };
        using TransparencyControl child = new(supportsTransparency)
        {
            Site = CreateSite(ambient)
        };
        Assert.Equal(Color.Red, child.BackColor);

        parent.Controls.Add(child);
        Assert.Equal(supportsTransparency ? Color.Transparent : Control.DefaultBackColor, child.BackColor);
    }

    // A positive point-size offset keeps the font unequal to the default without depending on DPI.
    private static Font CreateFontDifferentFromDefault(float sizeOffset)
        => new(Control.DefaultFont.FontFamily, Control.DefaultFont.SizeInPoints + sizeOffset, GraphicsUnit.Point);

    private static ISite CreateSite(AmbientProperties ambientProperties)
    {
        Mock<ISite> site = new();
        site
            .Setup(s => s.GetService(typeof(AmbientProperties)))
            .Returns(ambientProperties);

        return site.Object;
    }

    private static void AssertShouldSerialize(Control control, bool expected)
    {
        PropertyDescriptorCollection properties = TypeDescriptor.GetProperties(control);
        Assert.Equal(expected, properties[nameof(Control.BackColor)]!.ShouldSerializeValue(control));
        Assert.Equal(expected, properties[nameof(Control.ForeColor)]!.ShouldSerializeValue(control));
        Assert.Equal(expected, properties[nameof(Control.Font)]!.ShouldSerializeValue(control));
        Assert.Equal(expected, properties[nameof(Control.Cursor)]!.ShouldSerializeValue(control));
        Assert.Equal(expected, properties[nameof(Control.RightToLeft)]!.ShouldSerializeValue(control));
    }

    /// <summary>
    ///  A control that can opt in to <see cref="ControlStyles.SupportsTransparentBackColor"/>.
    /// </summary>
    private sealed class TransparencyControl : Control
    {
        public TransparencyControl(bool supportsTransparency)
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor, supportsTransparency);
        }
    }

    /// <summary>
    ///  Counts the appearance changed events raised by a control.
    /// </summary>
    private sealed class AppearanceChangeCounter
    {
        public AppearanceChangeCounter(Control control)
        {
            control.BackColorChanged += (sender, e) => BackColor += Count(sender, e);
            control.ForeColorChanged += (sender, e) => ForeColor += Count(sender, e);
            control.FontChanged += (sender, e) => Font += Count(sender, e);
            control.CursorChanged += (sender, e) => Cursor += Count(sender, e);
            control.RightToLeftChanged += (sender, e) => RightToLeft += Count(sender, e);

            int Count(object? sender, EventArgs e)
            {
                Assert.Same(control, sender);
                Assert.Same(EventArgs.Empty, e);

                return 1;
            }
        }

        public int BackColor { get; private set; }

        public int ForeColor { get; private set; }

        public int Font { get; private set; }

        public int Cursor { get; private set; }

        public int RightToLeft { get; private set; }

        public void AssertNone() => AssertAll(0);

        public void AssertAll(int expected)
        {
            Assert.Equal(expected, BackColor);
            Assert.Equal(expected, ForeColor);
            Assert.Equal(expected, Font);
            Assert.Equal(expected, Cursor);
            Assert.Equal(expected, RightToLeft);
        }
    }
}
