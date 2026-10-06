using System.Security.Claims;
using System.Text;
using Catalogio.Api.Authentication;
using Catalogio.Api.Catalog;
using Catalogio.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Npgsql;

namespace Catalogio.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/v1")]
public sealed class ItemReferencesController(CatalogioDbContext db) : ControllerBase
{
    private Guid UserId => Guid.Parse(User.FindFirstValue(JwtRegisteredClaimNames.Sub)!);

    [HttpGet("item-types")]
    public async Task<ActionResult<ItemReferenceResponse[]>> ListTypes(CancellationToken cancellationToken)
    {
        var userId = UserId;
        var types = await db.ItemTypes
            .Where(type => type.UserId == null || type.UserId == userId)
            .OrderBy(type => type.CreatedAt)
            .Select(type => new ItemReferenceResponse(type.Id, type.Name, type.UserId, type.CreatedAt))
            .ToArrayAsync(cancellationToken);

        return Ok(types);
    }

    [HttpPost("item-types")]
    [RequestSizeLimit(ApiConfiguration.RequestBodyLimit)]
    public async Task<ActionResult<ItemReferenceResponse>> CreateType(ItemReferenceRequest request, CancellationToken cancellationToken)
    {
        var error = ValidateName(request.Name);
        if (error is not null)
        {
            return BadRequest(new ApiError(error));
        }

        var type = new ItemType { UserId = UserId, Name = request.Name! };
        db.ItemTypes.Add(type);
        if (!await TrySaveAsync("uq_item_types_user_name", cancellationToken))
        {
            return Conflict(new ApiError("item type already exists"));
        }

        return StatusCode(StatusCodes.Status201Created,
            new ItemReferenceResponse(type.Id, type.Name, type.UserId, type.CreatedAt));
    }

    [HttpDelete("item-types/{id}")]
    public async Task<ActionResult<ItemReferenceResponse>> DeleteType(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await db.ItemTypes.FromSql($"DELETE FROM item_types WHERE id = {id} AND user_id = {UserId} RETURNING *")
            .AsNoTracking().ToListAsync(cancellationToken);
        var type = deleted.SingleOrDefault();
        return type is null
            ? NotFound(new ApiError("item type not found"))
            : Ok(new ItemReferenceResponse(type.Id, type.Name, type.UserId, type.CreatedAt));
    }

    [HttpGet("item-statuses")]
    public async Task<ActionResult<ItemReferenceResponse[]>> ListStatuses(CancellationToken cancellationToken)
    {
        var userId = UserId;
        var statuses = await db.ItemStatuses
            .Where(status => status.UserId == null || status.UserId == userId)
            .OrderBy(status => status.CreatedAt)
            .Select(status => new ItemReferenceResponse(status.Id, status.Name, status.UserId, status.CreatedAt))
            .ToArrayAsync(cancellationToken);

        return Ok(statuses);
    }

    [HttpPost("item-statuses")]
    [RequestSizeLimit(ApiConfiguration.RequestBodyLimit)]
    public async Task<ActionResult<ItemReferenceResponse>> CreateStatus(ItemReferenceRequest request, CancellationToken cancellationToken)
    {
        var error = ValidateName(request.Name);
        if (error is not null)
        {
            return BadRequest(new ApiError(error));
        }

        var status = new ItemStatus { UserId = UserId, Name = request.Name! };
        db.ItemStatuses.Add(status);
        if (!await TrySaveAsync("uq_item_statuses_user_name", cancellationToken))
        {
            return Conflict(new ApiError("item status already exists"));
        }

        return StatusCode(StatusCodes.Status201Created,
            new ItemReferenceResponse(status.Id, status.Name, status.UserId, status.CreatedAt));
    }

    [HttpDelete("item-statuses/{id}")]
    public async Task<ActionResult<ItemReferenceResponse>> DeleteStatus(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await db.ItemStatuses.FromSql($"DELETE FROM item_statuses WHERE id = {id} AND user_id = {UserId} RETURNING *")
            .AsNoTracking().ToListAsync(cancellationToken);
        var status = deleted.SingleOrDefault();
        return status is null
            ? NotFound(new ApiError("item status not found"))
            : Ok(new ItemReferenceResponse(status.Id, status.Name, status.UserId, status.CreatedAt));
    }

    private static string? ValidateName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "name cannot be empty";
        }

        if (name.Contains('\0'))
        {
            return "name cannot contain null characters";
        }

        return name.EnumerateRunes().Count() > 100 ? "name must not exceed 100 characters" : null;
    }

    private async Task<bool> TrySaveAsync(string uniqueIndex, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation } postgres && postgres.ConstraintName == uniqueIndex)
        {
            return false;
        }
    }
}
