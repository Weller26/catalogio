namespace Catalogio.Api.Data;

public sealed class ItemStatus
{
    public Guid Id { get; set; }
    public Guid? UserId { get; set; }
    public required string Name { get; set; }
    public DateTime CreatedAt { get; set; }
}
