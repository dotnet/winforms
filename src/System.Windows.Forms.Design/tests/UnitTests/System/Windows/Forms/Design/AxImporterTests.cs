// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Moq;
using static System.Windows.Forms.Design.AxImporter;

namespace System.Windows.Forms.Design.Tests;

public class AxImporterTests
{
    [Fact]
    public void Constructor_ShouldThrowNotImplementedException()
    {
        Options options = new();

        Action action = () => new AxImporter(options);

        action.Should().Throw<NotImplementedException>()
            .WithMessage(SR.NotImplementedByDesign);
    }

    [StaFact]
    public void Constructor_NullOptions_ThrowsNotImplementedException()
    {
        // The compatibility stub fails before validating a missing options object.
        Action action = () => new AxImporter(null!);

        action.Should().Throw<NotImplementedException>()
            .WithMessage(SR.NotImplementedByDesign);
    }

    [StaFact]
    public void Constructor_ConfiguredOptions_DoesNotResolveReferences()
    {
        // Configured import options do not cause the stub to resolve references.
        Mock<IReferenceResolver> resolver = new(MockBehavior.Strict);
        Options options = new()
        {
            genSources = true,
            outputName = "example.dll",
            references = resolver.Object
        };

        Action action = () => new AxImporter(options);

        action.Should().Throw<NotImplementedException>()
            .WithMessage(SR.NotImplementedByDesign);
        resolver.VerifyNoOtherCalls();
    }
}
