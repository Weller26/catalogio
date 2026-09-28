using System.Text.Json.Serialization;

namespace Catalogio.Api.Authentication;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class Credentials
{
    public string? Email { get; init; }
    public string? Password { get; init; }
}

public sealed record UserResponse(Guid Id, string Email);

public sealed record LoginResponse(UserResponse User, [property: JsonPropertyName("access_token")] string AccessToken);

public sealed record RefreshResponse([property: JsonPropertyName("access_token")] string AccessToken);

public sealed record ApiError(string Error);
