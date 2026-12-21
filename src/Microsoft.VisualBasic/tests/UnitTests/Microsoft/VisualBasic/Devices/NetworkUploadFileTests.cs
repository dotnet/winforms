// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.VisualBasic.Devices.Tests;

/// <summary>
///  Tests the non-UI upload path with test-owned files. Every destination is a file URI or is rejected
///  before a request is created, so no HTTP request is sent.
/// </summary>
public class NetworkUploadFileTests : FileCleanupTestBase
{
    private readonly Network _network = new();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Directory.Delete(TestDirectory, recursive: true);
        }
    }

    [Fact]
    public void UploadFile_FileUri_WritesRawBytesAndReleasesFiles()
    {
        // A successful upload to an owned file URI writes just the source bytes, without HTTP multipart framing.
        byte[] payload = CreatePayload();
        string source = WriteSource(payload);
        string destination = GetTestFilePath();

        _network.UploadFile(source, new Uri(destination));

        AssertReleasedFile(source, payload);
        AssertReleasedFile(destination, payload);
    }

    [Fact]
    public void UploadFile_MissingSource_ThrowsFileNotFound()
    {
        // A missing file in the owned directory fails before creating the destination.
        string source = GetTestFilePath();
        string destination = GetTestFilePath();

        Assert.Throws<FileNotFoundException>(() => _network.UploadFile(source, new Uri(destination)));
        Assert.False(File.Exists(destination));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t")]
    [InlineData("http://[")]
    public void UploadFile_InvalidStringAddress_Throws(string address)
    {
        // Blank addresses and a malformed absolute address are rejected with the address parameter name.
        byte[] payload = CreatePayload();
        string source = WriteSource(payload);

        if (string.IsNullOrWhiteSpace(address))
        {
            Assert.Throws<ArgumentNullException>("address", () => _network.UploadFile(source, address));
        }
        else
        {
            Assert.Throws<ArgumentException>("address", () => _network.UploadFile(source, address));
        }

        AssertReleasedFile(source, payload);
    }

    [Fact]
    public void UploadFile_StringAddressWithoutFileName_ThrowsInvalidOperation()
    {
        // A directory-only string address is rejected rather than being used as the upload destination.
        byte[] payload = CreatePayload();
        string source = WriteSource(payload);
        string address = new Uri(TestDirectory + Path.DirectorySeparatorChar).AbsoluteUri;

        Assert.Throws<InvalidOperationException>(() => _network.UploadFile(source, address));
        AssertReleasedFile(source, payload);
    }

    [Fact]
    public void UploadFile_NullUri_ThrowsArgumentNull()
    {
        // The URI overload rejects a null destination when the source exists and the timeout is valid.
        byte[] payload = CreatePayload();
        string source = WriteSource(payload);

        Assert.Throws<ArgumentNullException>("address", () => _network.UploadFile(source, (Uri)null));
        AssertReleasedFile(source, payload);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void UploadFile_NonpositiveTimeout_ThrowsArgumentException(int timeout)
    {
        // Invalid timeouts fail before any write to the owned file URI, including the usual infinite sentinel.
        byte[] payload = CreatePayload();
        string source = WriteSource(payload);
        string destination = GetTestFilePath();

        Assert.Throws<ArgumentException>("connectionTimeout",
            () => _network.UploadFile(source, new Uri(destination), null, showUI: false, timeout));
        Assert.False(File.Exists(destination));
        AssertReleasedFile(source, payload);
    }

    // Binary bytes and an embedded multipart-like line, so any framing or text conversion is detectable.
    private static byte[] CreatePayload()
        => [0, 0xFF, 0x80, .. "\r\n--not-the-boundary\r\n"u8, 0xFE, 0];

    private string WriteSource(byte[] payload)
    {
        string source = GetTestFilePath() + ".bin";
        File.WriteAllBytes(source, payload);
        return source;
    }

    private static void AssertReleasedFile(string source, byte[] payload)
    {
        using FileStream stream = File.Open(source, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.Equal(payload.LongLength, stream.Length);
        byte[] actual = new byte[payload.Length];
        stream.ReadExactly(actual);
        Assert.Equal(payload, actual);
    }
}
