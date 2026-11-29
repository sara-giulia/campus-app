namespace CampusMarket.Api.Common.Http;

public static class FormFiles
{
    // One byte more than the limit is enough to know the file is too large, so a big upload is never
    // held in memory. No file → empty content (Photo.Empty).
    public static async Task<byte[]> ReadAtMostAsync(IFormFile? file, long maxBytes, CancellationToken ct)
    {
        if (file is null)
            return [];

        await using var input = file.OpenReadStream();
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while (buffer.Length < maxBytes
               && (read = await input.ReadAsync(chunk.AsMemory(0, (int)Math.Min(chunk.Length, maxBytes - buffer.Length)), ct)) > 0)
            await buffer.WriteAsync(chunk.AsMemory(0, read), ct);

        return buffer.ToArray();
    }
}
