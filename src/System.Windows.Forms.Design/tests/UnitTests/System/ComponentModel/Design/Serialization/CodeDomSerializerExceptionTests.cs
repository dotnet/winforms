// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#nullable disable

using System.CodeDom;
using System.ComponentModel.Design.Serialization;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Formatters.Binary;
using Moq;

namespace System.Windows.Forms.Design.Serialization.Tests;

public class CodeDomSerializerExceptionTests
{
    public static IEnumerable<TheoryDataRow<string, CodeLinePragma>> Ctor_String_CodeLinePragma_TestData()
    {
        yield return new("Could not load the component.", new CodeLinePragma(fileName: "Widget.Designer.cs", lineNumber: 42));
        yield return new(null, null);
    }

    [Theory]
    [MemberData(nameof(Ctor_String_CodeLinePragma_TestData))]
    public void CodeDomSerializerException_Ctor_String_CodeLinePragma(string message, CodeLinePragma linePragma)
    {
        // A diagnostic with a source location keeps the supplied message instead of using a generic one.
        CodeDomSerializerException exception = new(message, linePragma);
        if (message is null)
        {
            Assert.NotEmpty(exception.Message);
        }
        else
        {
            Assert.Equal(message, exception.Message);
        }

        Assert.Null(exception.InnerException);
        Assert.Same(linePragma, exception.LinePragma);
    }

    public static IEnumerable<TheoryDataRow<Exception, CodeLinePragma>> Ctor_Exception_CodeLinePragma_TestData()
    {
        yield return new(
            new InvalidOperationException("Could not initialize the component."),
            new CodeLinePragma(fileName: "Widget.Designer.cs", lineNumber: 42));
        yield return new(null, null);
    }

    [Theory]
    [MemberData(nameof(Ctor_Exception_CodeLinePragma_TestData))]
    public void CodeDomSerializerException_Ctor_Exception_CodeLinePragma(Exception innerException, CodeLinePragma linePragma)
    {
        // Adding a source location keeps the original exception and its diagnostic message.
        CodeDomSerializerException exception = new(innerException, linePragma);
        if (innerException is null)
        {
            Assert.NotEmpty(exception.Message);
        }
        else
        {
            Assert.Equal(innerException.Message, exception.Message);
        }

        Assert.Same(innerException, exception.InnerException);
        Assert.Same(linePragma, exception.LinePragma);
    }

    public static IEnumerable<TheoryDataRow<string, IDesignerSerializationManager>> Ctor_String_IDesignerSerializationManager_TestData()
    {
        Mock<IDesignerSerializationManager> mockDesignerSerializationManager = new(MockBehavior.Strict);
        yield return new("message", mockDesignerSerializationManager.Object);
        yield return new(null, mockDesignerSerializationManager.Object);
    }

    [Theory]
    [MemberData(nameof(Ctor_String_IDesignerSerializationManager_TestData))]
    public void CodeDomSerializerException_Ctor_String_IDesignerSerializationManager(string message, IDesignerSerializationManager manager)
    {
        CodeDomSerializerException exception = new(message, manager);
        Assert.NotEmpty(exception.Message);
        Assert.Null(exception.InnerException);
        Assert.Null(exception.LinePragma);
    }

    public static IEnumerable<TheoryDataRow<Exception, IDesignerSerializationManager>> Ctor_Exception_IDesignerSerializationManager_TestData()
    {
        Mock<IDesignerSerializationManager> mockDesignerSerializationManager = new(MockBehavior.Strict);
        yield return new(new InvalidOperationException(), mockDesignerSerializationManager.Object);
        yield return new(null, mockDesignerSerializationManager.Object);
    }

    [Theory]
    [MemberData(nameof(Ctor_Exception_IDesignerSerializationManager_TestData))]
    public void CodeDomSerializerException_Ctor_Exception_IDesignerSerializationManager(Exception innerException, IDesignerSerializationManager manager)
    {
        CodeDomSerializerException exception = new(innerException, manager);
        Assert.NotEmpty(exception.Message);
        Assert.Same(innerException, exception.InnerException);
        Assert.Null(exception.LinePragma);
    }

    [Fact]
    public void CodeDomSerializerException_NullManager_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("manager", () => new CodeDomSerializerException("message", (IDesignerSerializationManager)null));
        Assert.Throws<ArgumentNullException>("manager", () => new CodeDomSerializerException(new InvalidOperationException(), (IDesignerSerializationManager)null));
    }

    [Theory]
    [BoolData]
    public void CodeDomSerializerException_Serialize_ThrowsSerializationException(bool formatterEnabled)
    {
        using BinaryFormatterScope formatterScope = new(enable: formatterEnabled);
        using MemoryStream stream = new();
        BinaryFormatter formatter = new();
        CodeDomSerializerException exception = new("message", new CodeLinePragma("fileName.cs", 11));
        if (formatterEnabled)
        {
            Assert.Throws<SerializationException>(() => formatter.Serialize(stream, exception));
        }
        else
        {
            Assert.Throws<NotSupportedException>(() => formatter.Serialize(stream, exception));
        }
    }

    [Fact]
    public void CodeDomSerializerException_GetObjectData_ThrowsPlatformNotSupportedException()
    {
        // Even valid formatter arguments cannot be used to persist the exception.
        CodeDomSerializerException exception = new("message", new CodeLinePragma("fileName.cs", 11));
        SerializationInfo info = new(typeof(CodeDomSerializerException), new FormatterConverter());
        Assert.Throws<PlatformNotSupportedException>(() => exception.GetObjectData(info, default));
        Assert.Throws<PlatformNotSupportedException>(() => exception.GetObjectData(null, default));
    }
}
