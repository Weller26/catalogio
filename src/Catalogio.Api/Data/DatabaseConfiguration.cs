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

        if (!environment.IsDevelopment())
        {
            throw new InvalidOperationException("Configure the ConnectionStrings:Catalogio connection string.");
        }

        var password = configuration["CATALOGIO_DB_PASSWORD"];
        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException("Configure CATALOGIO_DB_PASSWORD or the ConnectionStrings:Catalogio connection string.");
        }

        var configuredPort = configuration["CATALOGIO_DB_PORT"];
        var port = 5432;
        if (!string.IsNullOrWhiteSpace(configuredPort) &&
            (!int.TryParse(configuredPort, NumberStyles.None, CultureInfo.InvariantCulture, out port) ||
                port is < 1 or > 65535))
        {
            throw new InvalidOperationException("CATALOGIO_DB_PORT must be an integer from 1 to 65535.");
        }

        return new NpgsqlConnectionStringBuilder
        {
            Host = "127.0.0.1",
            Port = port,
            Database = "catalogio",
            Username = "catalogio",
            Password = password,
            SslMode = SslMode.Disable
        }.ConnectionString;
    }
}
