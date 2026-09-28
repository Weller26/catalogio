using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration.EnvironmentVariables;
using Microsoft.Extensions.Configuration.Memory;

namespace Catalogio.Api.Configuration;

internal static partial class DevelopmentEnvironment
{
    internal static void AddSettings(ConfigurationManager configuration, string contentRoot)
    {
        var path = FindEnvFile(contentRoot);
        if (path is null)
        {
            return;
        }

        using var file = new ConfigurationManager();
        using var stream = File.OpenRead(path);
        file.AddIniStream(stream);
        var values = file.AsEnumerable()
            .Where(entry => entry.Value is not null)
            .Select(entry => KeyValuePair.Create<string, string?>(
                NormalizeKey(entry.Key), Expand(entry.Value!, configuration, file)))
            .ToArray();

        var environment = configuration.Sources
            .FirstOrDefault(source => source is EnvironmentVariablesConfigurationSource { Prefix: null or "" });
        var index = environment is null ? configuration.Sources.Count : configuration.Sources.IndexOf(environment);
        configuration.Sources.Insert(index, new MemoryConfigurationSource { InitialData = values });
    }

    private static string? FindEnvFile(string contentRoot)
    {
        for (DirectoryInfo? directory = new DirectoryInfo(contentRoot); directory is not null; directory = directory.Parent)
        {
            var path = Path.Combine(directory.FullName, ".env");
            if (File.Exists(path))
            {
                return path;
            }
        }

        return null;
    }

    private static string Expand(string value, IConfiguration configuration, IConfiguration file)
    {
        if (IsSingleQuoted(value))
        {
            return value[1..^1];
        }

        return VariableReference().Replace(value, match =>
        {
            var name = match.Groups["name"].Value;
            var fileValue = file[name];
            var replacement = configuration[NormalizeKey(name)]
                ?? (fileValue is not null && IsSingleQuoted(fileValue) ? fileValue[1..^1] : fileValue);
            return string.IsNullOrEmpty(replacement) ? match.Groups["fallback"].Value : replacement;
        });
    }

    private static bool IsSingleQuoted(string value) => value.Length >= 2 && value[0] == '\'' && value[^1] == '\'';

    private static string NormalizeKey(string key) => key.Replace("__", ":", StringComparison.Ordinal);

    [GeneratedRegex(@"\$\{(?<name>[A-Za-z_][A-Za-z0-9_]*)(?::-(?<fallback>[^}]*))?\}")]
    private static partial Regex VariableReference();
}
