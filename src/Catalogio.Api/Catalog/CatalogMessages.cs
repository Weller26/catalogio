using System.Text.Json.Serialization;
using Catalogio.Api.Data;

namespace Catalogio.Api.Catalog;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ItemRequest
{
    public string? Title { get; init; }
    public string? Description { get; init; }

    [JsonPropertyName("status_id")]
    public Guid? StatusId { get; init; }

    [JsonPropertyName("type_id")]
    public Guid? TypeId { get; init; }

    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public double? Rating { get; init; }

    public string? Notes { get; init; }
}

public sealed record ItemResponse(
    Guid Id,
    string Title,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Description,
    [property: JsonPropertyName("status_id"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? StatusId,
    [property: JsonPropertyName("type_id"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? TypeId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Rating,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Notes,
    [property: JsonPropertyName("created_at")] DateTime CreatedAt,
    [property: JsonPropertyName("updated_at")] DateTime UpdatedAt)
{
    internal static ItemResponse FromItem(CatalogItem item) =>
        new(item.Id, item.Title, item.Description, item.StatusId, item.TypeId, item.Rating, item.Notes,
            item.CreatedAt, item.UpdatedAt);
}

public sealed class ItemReferenceRequest
{
    public string? Name { get; init; }
}

public sealed record ItemReferenceResponse(
    Guid Id,
    string Name,
    [property: JsonPropertyName("user_id"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? UserId,
    [property: JsonPropertyName("created_at")] DateTime CreatedAt);
