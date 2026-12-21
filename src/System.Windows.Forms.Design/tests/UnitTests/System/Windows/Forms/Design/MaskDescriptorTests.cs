// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Globalization;

namespace System.Windows.Forms.Design.Tests;

public class MaskDescriptorTests : IDisposable
{
    private readonly CultureInfo _originalCulture;

    public MaskDescriptorTests()
    {
        _originalCulture = Thread.CurrentThread.CurrentCulture;
    }

    public void Dispose()
    {
        Thread.CurrentThread.CurrentCulture = _originalCulture;
    }

    private class ConcreteMaskDescriptor : MaskDescriptor
    {
        private readonly string? _name;
        private readonly string? _sample;
        private readonly Type? _validatingType;

        public override string? Mask { get; }

        public override string? Name => _name;

        public override string? Sample => _sample;

        public override Type? ValidatingType => _validatingType;

        public ConcreteMaskDescriptor(string? mask, string? name = null, string? sample = null, Type? validatingType = null)
        {
            Mask = mask;
            _name = name;
            _sample = sample;
            _validatingType = validatingType;
        }
    }

    [WinFormsTheory]
    [InlineData("00/00/0000")]
    [InlineData(null)]
    public void Mask_Property_ShouldReturnExpectedValue(string? inputMask)
    {
        ConcreteMaskDescriptor maskDescriptor = new(inputMask);
        string? actualMask = maskDescriptor.Mask;

        actualMask.Should().Be(inputMask);
    }

    [WinFormsTheory]
    [InlineData("en-US")]
    [InlineData("fr-FR")]
    public void Culture_Property_ShouldReflectCurrentThreadCulture(string cultureName)
    {
        CultureInfo newCulture = new(cultureName);
        Thread.CurrentThread.CurrentCulture = newCulture;

        ConcreteMaskDescriptor maskDescriptor = new("00/00/0000");
        var actualCulture = maskDescriptor.Culture;

        actualCulture.Should().Be(newCulture);
    }

    [WinFormsTheory]
    [InlineData("00/00/0000", "Date", "12312000", true, "")]
    [InlineData(null, null, null, false, "Null")]
    [InlineData("", "Empty Mask", "123", false, "Required")]
    [InlineData("00/00/0000", "Date", "InvalidSample", false, "Rejected")]
    [InlineData("00/00/0000", null, "12/31/2000", false, "Required")]
    [InlineData("00/00/0000", "Date", null, false, "Required")]
    [InlineData(null, "Date", "12/31/2000", false, "Required")]
    [InlineData("00/00/0000", "", "12/31/2000", false, "Required")]
    [InlineData("00/00/0000", "Date", "", false, "Required")]
    public void IsValidMaskDescriptor_VariousScenarios(string? mask, string? name, string? sample, bool expectedIsValid, string errorKind)
    {
        // Required properties and rejected mask input return their corresponding diagnostic.
        ConcreteMaskDescriptor? maskDescriptor = errorKind == "Null" ? null : new(mask, name, sample);

        bool isValid = MaskDescriptor.IsValidMaskDescriptor(maskDescriptor, out string validationErrorDescription);

        isValid.Should().Be(expectedIsValid);
        MaskDescriptor.IsValidMaskDescriptor(maskDescriptor).Should().Be(expectedIsValid);
        if (errorKind == "Rejected")
        {
            validationErrorDescription.Should().NotBeEmpty();
        }
        else
        {
            string expectedError = errorKind switch
            {
                "Null" => SR.MaskDescriptorNull,
                "Required" => SR.MaskDescriptorNullOrEmptyRequiredProperty,
                _ => string.Empty
            };
            validationErrorDescription.Should().Be(expectedError);
        }
    }

    [WinFormsTheory]
    [InlineData("A", 0)]
    [InlineData("1A", 1)]
    public void IsValidMaskDescriptor_RejectedCharacter_ReturnsPositionAndReason(string sample, int position)
    {
        // A character that violates the mask identifies its position and expected character kind.
        ConcreteMaskDescriptor descriptor = new("00", "Number", sample);

        MaskDescriptor.IsValidMaskDescriptor(descriptor, out string error).Should().BeFalse();

        string expectedError = string.Format(
            CultureInfo.CurrentCulture,
            SR.MaskedTextBoxTextEditorErrorFormatString,
            position,
            SR.MaskedTextBoxHintDigitExpected);
        error.Should().Be(expectedError);
    }

    [WinFormsFact]
    public void IsValidMaskDescriptor_IncompleteSampleWithValidatingType_ReturnsError()
    {
        // Type validation rejects a sample missing a required mask position.
        ConcreteMaskDescriptor descriptor = new("00", "Number", "1", typeof(int));
        MaskedTextProvider provider = new("00", CultureInfo.InvariantCulture);
        provider.Set("1").Should().BeTrue();
        provider.MaskCompleted.Should().BeFalse();

        using MaskedTextBox textBox = new("00") { ValidatingType = typeof(int), Text = "1" };
        string? expectedError = null;
        textBox.TypeValidationCompleted += (_, e) =>
        {
            e.IsValidInput.Should().BeFalse();
            expectedError = e.Message;
        };
        textBox.ValidateText();
        expectedError.Should().NotBeNullOrWhiteSpace();
        textBox.IsHandleCreated.Should().BeFalse();

        MaskDescriptor.IsValidMaskDescriptor(descriptor, out string error).Should().BeFalse();
        error.Should().Be(expectedError);
        MaskDescriptor.IsValidMaskDescriptor(descriptor).Should().BeFalse();
    }

    [WinFormsTheory]
    [InlineData("fr-FR", "31122024", true)]
    [InlineData("en-US", "31122024", false)]
    [InlineData("fr-FR", "12312024", false)]
    [InlineData("en-US", "12312024", true)]
    public void IsValidMaskDescriptor_ValidatingType_UsesDescriptorCulture(string cultureName, string sample, bool expected)
    {
        // The same complete date is accepted only when the descriptor's culture can parse it.
        CultureInfo culture = new(cultureName, useUserOverride: false);
        MaskDescriptorTemplate descriptor = new("00/00/0000", "Date", sample, typeof(DateTime), culture, skipValidation: true);

        MaskDescriptor.IsValidMaskDescriptor(descriptor, out string error).Should().Be(expected);
        MaskDescriptor.IsValidMaskDescriptor(descriptor).Should().Be(expected);
        if (expected)
        {
            error.Should().BeEmpty();
            descriptor.Mask.Should().Be("00/00/0000");
            descriptor.Culture.Should().BeSameAs(culture);
            descriptor.ValidatingType.Should().Be(typeof(DateTime));
        }
        else
        {
            error.Should().StartWith(typeof(FormatException).ToString());
        }
    }

    [WinFormsTheory]
    [InlineData("00", "Another name", "13", typeof(int), true)]
    [InlineData("000", "Number", "123", typeof(int), false)]
    [InlineData("00", "Number", "12", typeof(double), false)]
    [InlineData("00", "Number", "12", null, false)]
    public void Equals_ValidDescriptors_UsesMaskAndValidatingType(string mask, string name, string sample, Type? type, bool expected)
    {
        // Valid descriptors ignore display metadata but compare the mask and validating type.
        CultureInfo culture = CultureInfo.InvariantCulture;
        MaskDescriptorTemplate first = new("00", "Number", "12", typeof(int), culture, skipValidation: true);
        MaskDescriptorTemplate second = new(mask, name, sample, type, culture, skipValidation: true);

        MaskDescriptor.IsValidMaskDescriptor(first).Should().BeTrue();
        MaskDescriptor.IsValidMaskDescriptor(second).Should().BeTrue();
        first.Equals(second).Should().Be(expected);
        second.Equals(first).Should().Be(expected);
        if (expected)
        {
            first.GetHashCode().Should().Be(second.GetHashCode());
        }
    }

    [WinFormsFact]
    public void Equals_InvalidDescriptors_UsesReferenceIdentity()
    {
        // Invalid descriptors compare equal only to themselves, even when their fields match.
        ConcreteMaskDescriptor first = new(null, "Number", "12", typeof(int));
        ConcreteMaskDescriptor second = new(null, "Number", "12", typeof(int));

        first.Equals(first).Should().BeTrue();
        first.Equals(second).Should().BeFalse();
        first.Equals(null).Should().BeFalse();
    }

    [WinFormsFact]
    public void Equals_ValidAndInvalidDescriptorsWithMatchingKeys_AreNotEqual()
    {
        // A missing required name prevents equality even when the mask and validating type match.
        ConcreteMaskDescriptor valid = new("00", "Number", "12", typeof(int));
        ConcreteMaskDescriptor invalid = new("00", "", "12", typeof(int));

        MaskDescriptor.IsValidMaskDescriptor(valid).Should().BeTrue();
        MaskDescriptor.IsValidMaskDescriptor(invalid).Should().BeFalse();
        valid.Equals(invalid).Should().BeFalse();
        invalid.Equals(valid).Should().BeFalse();
    }

    [WinFormsTheory]
    [InlineData("", "", "", typeof(object), false)]
    [InlineData("00/00/0000", "Date", "12/31/2000", typeof(DateTime), true)]
    [InlineData("DifferentType", "", "", typeof(object), false)]
    public void Equals_VariousScenarios(string mask2, string name2, string sample2, Type type2, bool expected)
    {
        string mask1 = "00/00/0000";
        string name1 = "Date";
        string sample1 = "12/31/2000";
        Type type1 = typeof(DateTime);

        ConcreteMaskDescriptor descriptor1 = new(mask: mask1, name: name1, sample: sample1, validatingType: type1);

        object descriptor2 = mask2 != "DifferentType"
            ? new ConcreteMaskDescriptor(mask: mask2, name: name2, sample: sample2, validatingType: type2)
            : new object();

        bool result = descriptor1.Equals(descriptor2);

        result.Should().Be(expected, $"because the comparison should result in {expected}.");
    }

    [WinFormsTheory]
    [InlineData("00/00/0000", "Date", "12/31/2000", typeof(DateTime), true, "Identical descriptors should produce the same hash code.")]
    [InlineData("000-00-0000", "SSN", "123-45-6789", typeof(DateTime), false, "Descriptors with different masks should produce different hash codes.")]
    [InlineData("00/00/0000", "Date", "12/31/2000", typeof(string), false, "Descriptors with different validating types should produce different hash codes.")]
    public void GetHashCode_VariousScenarios(string mask2, string name2, string sample2, Type type2, bool shouldMatch, string reason, string culture1 = "", string culture2 = "")
    {
        try
        {
            string mask1 = "00/00/0000";
            string name1 = "Date";
            string sample1 = "12/31/2000";
            Type type1 = typeof(DateTime);

            if (!string.IsNullOrEmpty(culture1))
            {
                Thread.CurrentThread.CurrentCulture = new(culture1);
            }

            ConcreteMaskDescriptor descriptor1 = new(mask: mask1, name: name1, sample: sample1, validatingType: type1);

            Thread.CurrentThread.CurrentCulture = _originalCulture;

            if (!string.IsNullOrEmpty(culture2))
            {
                Thread.CurrentThread.CurrentCulture = new(culture2);
            }

            ConcreteMaskDescriptor descriptor2 = new(mask: mask2, name: name2, sample: sample2, validatingType: type2);

            if (shouldMatch)
            {
                descriptor1.GetHashCode().Should().Be(descriptor2.GetHashCode(), reason);
            }
            else
            {
                descriptor1.GetHashCode().Should().NotBe(descriptor2.GetHashCode(), reason);
            }
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = _originalCulture;
        }
    }

    [WinFormsTheory]
    [InlineData("00/00/0000", "Date", "12/31/2000", typeof(DateTime), "System.Windows.Forms.Design.Tests.MaskDescriptorTests+ConcreteMaskDescriptor<Name=Date, Mask=00/00/0000, ValidatingType=System.DateTime")]
    [InlineData(null, null, null, null, "System.Windows.Forms.Design.Tests.MaskDescriptorTests+ConcreteMaskDescriptor<Name=null, Mask=null, ValidatingType=null")]
    [InlineData("", "", "", null, "System.Windows.Forms.Design.Tests.MaskDescriptorTests+ConcreteMaskDescriptor<Name=, Mask=, ValidatingType=null")]
    [InlineData("L", "Letter", "A", typeof(char), "System.Windows.Forms.Design.Tests.MaskDescriptorTests+ConcreteMaskDescriptor<Name=Letter, Mask=L, ValidatingType=System.Char")]
    [InlineData(null, "NameOnly", null, null, "System.Windows.Forms.Design.Tests.MaskDescriptorTests+ConcreteMaskDescriptor<Name=NameOnly, Mask=null, ValidatingType=null")]
    [InlineData("00/00/0000", null, "12/31/2000", null, "System.Windows.Forms.Design.Tests.MaskDescriptorTests+ConcreteMaskDescriptor<Name=null, Mask=00/00/0000, ValidatingType=null")]
    [InlineData("00/00/0000", "Date", null, typeof(DateTime), "System.Windows.Forms.Design.Tests.MaskDescriptorTests+ConcreteMaskDescriptor<Name=Date, Mask=00/00/0000, ValidatingType=System.DateTime")]
    public void ConcreteMaskDescriptor_ToString_ShouldReturnExpectedFormat(string? mask, string? name, string? sample, Type? validatingType, string expectedOutput)
    {
        ConcreteMaskDescriptor descriptor = new(mask, name, sample, validatingType);
        string actualOutput = descriptor.ToString();
        actualOutput.Should().Be(expectedOutput);
    }
}
