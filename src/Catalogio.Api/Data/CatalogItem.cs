namespace Catalogio.Api.Data;

public sealed class CatalogItem
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public required string Title { get; set; }
    public string? Description { get; set; }
    public Guid? StatusId { get; set; }
    public Guid? TypeId { get; set; }
    public double? Rating { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
