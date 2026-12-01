using Npgsql;

namespace CampusMarket.ML.Retrainer;

// The workflow gets the database as the NEON_DATABASE_URL secret, a postgresql:// URL (the one pg_dump uses in
// db-backup.yml); Npgsql wants key/value pairs. A value that is already key/value is returned as it is.
public static class DatabaseUrl
{
    public static string? ToConnectionString(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();
        if (!trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
            && !trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
            return trimmed;

        var uri = new Uri(trimmed);
        var userInfo = uri.UserInfo.Split(':', 2);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(userInfo[0]),
            Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : null,
            // Neon requires TLS; the URL usually says so too (sslmode=require).
            SslMode = SslMode.Require
        };

        foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            if (parts.Length != 2)
                continue;
            var key = Uri.UnescapeDataString(parts[0]);
            var setting = Uri.UnescapeDataString(parts[1]).Replace("-", string.Empty, StringComparison.Ordinal);
            if (key.Equals("sslmode", StringComparison.OrdinalIgnoreCase) && Enum.TryParse<SslMode>(setting, true, out var sslMode))
                builder.SslMode = sslMode;
            else if (key.Equals("channel_binding", StringComparison.OrdinalIgnoreCase)
                     && Enum.TryParse<ChannelBinding>(setting, true, out var channelBinding))
                builder.ChannelBinding = channelBinding;
        }

        return builder.ConnectionString;
    }
}
