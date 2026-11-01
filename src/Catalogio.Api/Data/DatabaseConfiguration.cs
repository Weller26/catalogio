using System.Globalization;
using Npgsql;

namespace Catalogio.Api.Data;

internal static class DatabaseConfiguration
{
    internal static string GetConnectionString(IConfiguration configuration, IHostEnvironment environment)
    {
        var connectionString = configuration.GetConnectionString("Catalogio");
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            return connectionString;
        }

        var password = configuration["DB_PASSWORD"];
        if (environment.IsDevelopment() && string.IsNullOrEmpty(password))
        {
            password = configuration["CATALOGIO_DB_PASSWORD"];
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException("Configure DB_PASSWORD or the ConnectionStrings:Catalogio connection string.");
        }

        var configuredPort = configuration["DB_PORT"] ?? configuration["CATALOGIO_DB_PORT"];
        var port = 5432;
        if (!string.IsNullOrWhiteSpace(configuredPort) &&
            (!int.TryParse(configuredPort, NumberStyles.None, CultureInfo.InvariantCulture, out port) ||
                port is < 1 or > 65535))
        {
            throw new InvalidOperationException("DB_PORT must be an integer from 1 to 65535.");
        }

        var sslMode = configuration["DB_SSL_MODE"];
        if (string.IsNullOrWhiteSpace(sslMode))
        {
            sslMode = "disable";
        }

        return new NpgsqlConnectionStringBuilder
        {
            Host = configuration["DB_HOST"] ?? "127.0.0.1",
            Port = port,
            Database = configuration["DB_NAME"] ?? "catalogio-db",
            Username = configuration["DB_USER"] ?? "postgres",
            Password = password,
            SslMode = Enum.Parse<SslMode>(sslMode.Replace("-", "", StringComparison.Ordinal), ignoreCase: true)
        }.ConnectionString;
    }
}
