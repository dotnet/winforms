// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;

namespace System.Drawing.Imaging.Effects.Tests;

/// <summary>
///  Tests the values and native consumer contract of curve channels.
/// </summary>
public class CurveChannelTests
{
    // Each adjustment is strong enough to visibly change every channel of at least one fixture pixel.
    private static readonly Dictionary<string, Func<CurveChannel, ColorCurveEffect>> s_curveFactories = new()
    {
        [nameof(BlackSaturationCurveEffect)] = channel => new BlackSaturationCurveEffect(channel, 128),
        [nameof(ContrastCurveEffect)] = channel => new ContrastCurveEffect(channel, 100),
        [nameof(DensityCurveEffect)] = channel => new DensityCurveEffect(channel, 128),
        [nameof(ExposureCurveEffect)] = channel => new ExposureCurveEffect(channel, 128),
        [nameof(HighlightCurveEffect)] = channel => new HighlightCurveEffect(channel, 100),
        [nameof(MidtoneCurveEffect)] = channel => new MidtoneCurveEffect(channel, 100),
        [nameof(ShadowCurveEffect)] = channel => new ShadowCurveEffect(channel, 100),
        [nameof(WhiteSaturationCurveEffect)] = channel => new WhiteSaturationCurveEffect(channel, 128),
    };

    // Pixels whose red, green and blue components all differ and together span dark, middle and light levels, so a
    // curve applied to the wrong component or read from the wrong source component is detected. One pixel is
    // translucent so that a curve which altered alpha would also be detected.
    private static readonly Color[] s_mixedPixels =
    [
        Color.FromArgb(255, 0, 128, 255),
        Color.FromArgb(255, 32, 96, 224),
        Color.FromArgb(255, 64, 192, 16),
        Color.FromArgb(128, 96, 8, 160),
        Color.FromArgb(255, 128, 240, 48),
        Color.FromArgb(255, 160, 64, 200),
        Color.FromArgb(255, 192, 144, 80),
        Color.FromArgb(255, 224, 24, 112),
        Color.FromArgb(255, 255, 176, 136),
    ];

    public static TheoryData<string, CurveChannel> SingleChannelData()
    {
        TheoryData<string, CurveChannel> data = [];
        foreach (string name in s_curveFactories.Keys)
        {
            data.Add(name, CurveChannel.Red);
            data.Add(name, CurveChannel.Green);
            data.Add(name, CurveChannel.Blue);
        }

        return data;
    }

    public static TheoryData<string, int> UndefinedChannelData()
    {
        TheoryData<string, int> data = [];
        foreach (string name in s_curveFactories.Keys)
        {
            data.Add(name, -1);
            data.Add(name, 4);
            data.Add(name, int.MaxValue);
        }

        return data;
    }

    // The shared curve base is abstract and exposes no constructor that code outside the library can call, so only
    // the library's own curve subtypes exist. The public subtypes are exactly the ones exercised by the shared
    // channel tests below, each is concrete and is created from a channel and an adjustment value.
    [Fact]
    public void ColorCurveEffect_IsAbstractWithOnlyKnownPublicSubtypes()
    {
        Type baseType = typeof(ColorCurveEffect);
        baseType.IsAbstract.Should().BeTrue();
        baseType.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Should().NotBeEmpty()
            .And.OnlyContain(c => !c.IsPublic && !c.IsFamily && !c.IsFamilyOrAssembly);

        Type[] subtypes = [.. baseType.Assembly.GetExportedTypes().Where(t => t.IsSubclassOf(baseType))];
        subtypes.Select(t => t.Name).Should().BeEquivalentTo(s_curveFactories.Keys);

        Type[] expectedParameters = [typeof(CurveChannel), typeof(int)];
        foreach (Type subtype in subtypes)
        {
            subtype.IsAbstract.Should().BeFalse(subtype.Name);
            ConstructorInfo[] constructors = subtype.GetConstructors();
            constructors.Should().ContainSingle(subtype.Name);
            constructors[0].GetParameters().Select(p => p.ParameterType)
                .Should().Equal(expectedParameters, subtype.Name);
        }
    }

    // For every public curve subtype, a single-channel effect reports the requested channel and applies exactly the
    // all-channel curve to that one component, leaving the other two components and alpha of every pixel unchanged.
    // The all-channel reference is checked to preserve alpha and to change each of red, green and blue, so the
    // comparison is meaningful.
    [Theory]
    [MemberData(nameof(SingleChannelData))]
    public void ApplyEffect_EachCurveSubtypeSingleChannel_AdjustsOnlySelectedComponent(
        string effectName,
        CurveChannel channel)
    {
        Color[] curved = ApplyToMixedPixels(effectName, CurveChannel.All);
        bool redChanged = false, greenChanged = false, blueChanged = false;
        for (int i = 0; i < s_mixedPixels.Length; i++)
        {
            curved[i].A.Should().Be(s_mixedPixels[i].A, $"{effectName} with All should preserve alpha");
            redChanged |= curved[i].R != s_mixedPixels[i].R;
            greenChanged |= curved[i].G != s_mixedPixels[i].G;
            blueChanged |= curved[i].B != s_mixedPixels[i].B;
        }

        redChanged.Should().BeTrue($"{effectName} with All should change red");
        greenChanged.Should().BeTrue($"{effectName} with All should change green");
        blueChanged.Should().BeTrue($"{effectName} with All should change blue");

        Color[] actual = ApplyToMixedPixels(effectName, channel);

        for (int i = 0; i < s_mixedPixels.Length; i++)
        {
            Color input = s_mixedPixels[i];
            Color expected = channel switch
            {
                CurveChannel.Red => Color.FromArgb(input.A, curved[i].R, input.G, input.B),
                CurveChannel.Green => Color.FromArgb(input.A, input.R, curved[i].G, input.B),
                _ => Color.FromArgb(input.A, input.R, input.G, curved[i].B),
            };

            actual[i].Should().Be(expected, $"{effectName} on {channel} for input {input}");
        }
    }

    // For every public curve subtype, a channel value outside the enumeration is not rejected: it is reported back
    // unchanged and GDI+ applies the curve to every color component, exactly like CurveChannel.All.
    [Theory]
    [MemberData(nameof(UndefinedChannelData))]
    public void ApplyEffect_EachCurveSubtypeUndefinedChannel_MatchesAllChannels(string effectName, int channelValue)
    {
        Color[] expected = ApplyToMixedPixels(effectName, CurveChannel.All);

        Color[] actual = ApplyToMixedPixels(effectName, (CurveChannel)channelValue);

        actual.Should().Equal(expected, $"{effectName} with channel value {channelValue}");
    }

    // Each named channel must retain its native numeric value and survive the shared curve-effect constructor.
    [Theory]
    [InlineData(CurveChannel.All, 0)]
    [InlineData(CurveChannel.Red, 1)]
    [InlineData(CurveChannel.Green, 2)]
    [InlineData(CurveChannel.Blue, 3)]
    public void CurveChannel_ValidValue_IsAccepted(CurveChannel channel, int expectedValue)
    {
        ((int)channel).Should().Be(expectedValue);

        using ContrastCurveEffect effect = new(channel, 25);
        effect.Channel.Should().Be(channel);
    }

    private static Color[] ApplyToMixedPixels(string effectName, CurveChannel channel)
    {
        using Bitmap bitmap = new(s_mixedPixels.Length, 1, PixelFormat.Format32bppArgb);
        for (int i = 0; i < s_mixedPixels.Length; i++)
        {
            bitmap.SetPixel(i, 0, s_mixedPixels[i]);
        }

        using ColorCurveEffect effect = s_curveFactories[effectName](channel);
        effect.Channel.Should().Be(channel);
        bitmap.ApplyEffect(effect);

        Color[] result = new Color[s_mixedPixels.Length];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = bitmap.GetPixel(i, 0);
        }

        return result;
    }
}
