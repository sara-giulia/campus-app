using CampusMarket.Api.Common.Http;
using Microsoft.AspNetCore.Http;

namespace CampusMarket.UnitTests.Common.Http;

public class FormFilesTests
{
    private static byte[] BuildBytes(int length) =>
        Enumerable.Range(0, length).Select(i => (byte)(i % 251)).ToArray();

    private static FormFile BuildFile(Stream stream, long length) => new(stream, 0, length, "file", "photo.png");

    [Fact]
    public async Task Given_NoFile_When_Reading_Then_ReturnsEmptyArray()
    {
        var content = await FormFiles.ReadAtMostAsync(null, 10, CancellationToken.None);

        content.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_FileShorterThanLimit_When_Reading_Then_ReturnsTheWholeFile()
    {
        var bytes = BuildBytes(100);
        var file = BuildFile(new MemoryStream(bytes), bytes.Length);

        var content = await FormFiles.ReadAtMostAsync(file, 1000, CancellationToken.None);

        content.Should().Equal(bytes);
    }

    [Fact]
    public async Task Given_FileLongerThanLimit_When_Reading_Then_CutsAtTheLimit()
    {
        var bytes = BuildBytes(200_000);
        var file = BuildFile(new MemoryStream(bytes), bytes.Length);

        var content = await FormFiles.ReadAtMostAsync(file, 100_001, CancellationToken.None);

        content.Should().Equal(bytes.Take(100_001));
    }

    [Fact]
    public async Task Given_FileOfExactlyTheLimit_When_Reading_Then_ReturnsTheWholeFile()
    {
        var bytes = BuildBytes(500);
        var file = BuildFile(new MemoryStream(bytes), bytes.Length);

        var content = await FormFiles.ReadAtMostAsync(file, 500, CancellationToken.None);

        content.Should().Equal(bytes);
    }

    [Fact]
    public async Task Given_StreamReturningOneBytePerRead_When_Reading_Then_ReturnsTheWholeFile()
    {
        var bytes = BuildBytes(300);
        var file = BuildFile(new OneBytePerReadStream(bytes), bytes.Length);

        var content = await FormFiles.ReadAtMostAsync(file, 1000, CancellationToken.None);

        content.Should().Equal(bytes);
    }

    // A stream that never gives more than one byte per read, like a slow network upload.
    private sealed class OneBytePerReadStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override int Read(byte[] buffer, int offset, int count) => base.Read(buffer, offset, Math.Min(1, count));

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            base.ReadAsync(buffer[..Math.Min(1, buffer.Length)], cancellationToken);

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            base.ReadAsync(buffer, offset, Math.Min(1, count), cancellationToken);
    }
}
