using System.Globalization;
using System.Security.Claims;
using Catalogio.Api.Authentication;
using Catalogio.Api.Catalog;
using Catalogio.Api.Data;
using Catalogio.Api.Observability;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Npgsql;

namespace Catalogio.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/v1/items")]
public sealed class ItemsController(CatalogioDbContext db, TimeProvider clock, CatalogioMetrics metrics) : ControllerBase
{
    private Guid UserId => Guid.Parse(User.FindFirstValue(JwtRegisteredClaimNames.Sub)!);

    [HttpGet]
    public async Task<ActionResult<ItemResponse[]>> List(CancellationToken cancellationToken)
    {
        var userId = UserId;
        var items = await db.Items.AsNoTracking()
            .Where(item => item.UserId == userId)
            .OrderByDescending(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        return Ok(items.Select(ItemResponse.FromItem).ToArray());
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<ItemResponse>> Get(Guid id, CancellationToken cancellationToken)
    {
        var userId = UserId;
        var item = await db.Items.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id && item.UserId == userId, cancellationToken);

        return item is null ? NotFound(new ApiError("item not found")) : Ok(ItemResponse.FromItem(item));
    }

    [HttpPost]
    [RequestSizeLimit(ApiConfiguration.RequestBodyLimit)]
    public async Task<ActionResult<ItemResponse>> Create(ItemRequest request, CancellationToken cancellationToken)
    {
        var userId = UserId;
        var error = ValidateItem(request) ?? await ValidateReferencesAsync(userId, request, cancellationToken);
        if (error is not null)
        {
            return BadRequest(new ApiError(error));
        }

        var item = new CatalogItem
        {
            UserId = userId,
            Title = request.Title!,
            Description = request.Description,
            StatusId = request.StatusId,
            TypeId = request.TypeId,
            Rating = request.Rating,
            Notes = request.Notes
        };
        db.Items.Add(item);
        error = await SaveAsync(cancellationToken);
        if (error is not null)
        {
            return BadRequest(new ApiError(error));
        }

        metrics.RecordItemCreated();
        return CreatedAtAction(nameof(Get), new { id = item.Id }, ItemResponse.FromItem(item));
    }

    [HttpPut("{id}")]
    [RequestSizeLimit(ApiConfiguration.RequestBodyLimit)]
    public async Task<ActionResult<ItemResponse>> Update(Guid id, ItemRequest request, CancellationToken cancellationToken)
    {
        var error = ValidateItem(request);
        if (error is not null)
        {
            return BadRequest(new ApiError(error));
        }

        var userId = UserId;
        var item = await db.Items
            .SingleOrDefaultAsync(item => item.Id == id && item.UserId == userId, cancellationToken);
        if (item is null)
        {
            return NotFound(new ApiError("item not found"));
        }

        error = await ValidateReferencesAsync(userId, request, cancellationToken);
        if (error is not null)
        {
            return BadRequest(new ApiError(error));
        }

        var entry = db.Entry(item);
        entry.CurrentValues.SetValues(request);
        var now = clock.GetUtcNow().UtcDateTime;
        item.UpdatedAt = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
        entry.State = EntityState.Modified;
        entry.Property(current => current.UserId).IsModified = false;
        entry.Property(current => current.CreatedAt).IsModified = false;

        try
        {
            error = await SaveAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return NotFound(new ApiError("item not found"));
        }

        return error is null ? Ok(ItemResponse.FromItem(item)) : BadRequest(new ApiError(error));
    }

    [HttpDelete("{id}")]
    public async Task<ActionResult<ItemResponse>> Delete(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await db.Items.FromSql($"DELETE FROM items WHERE id = {id} AND user_id = {UserId} RETURNING *")
            .AsNoTracking().ToListAsync(cancellationToken);
        var item = deleted.SingleOrDefault();
        return item is null ? NotFound(new ApiError("item not found")) : Ok(ItemResponse.FromItem(item));
    }

    private static string? ValidateItem(ItemRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            return "title cannot be empty";
        }

        if (request.Title.Contains('\0') || request.Description?.Contains('\0') == true || request.Notes?.Contains('\0') == true)
        {
            return "text fields cannot contain null characters";
        }

        if (request.Rating is double rating && (!double.IsFinite(rating) || rating < 0 || rating > 10))
        {
            return $"rating must be between 0 and 10, got {rating.ToString("F1", CultureInfo.InvariantCulture)}";
        }

        return null;
    }

    private async Task<string?> ValidateReferencesAsync(Guid userId, ItemRequest request, CancellationToken cancellationToken)
    {
        if (request.StatusId is Guid statusId && !await db.ItemStatuses.AnyAsync(
            status => status.Id == statusId && (status.UserId == null || status.UserId == userId), cancellationToken))
        {
            return "invalid status_id";
        }

        if (request.TypeId is Guid typeId && !await db.ItemTypes.AnyAsync(
            type => type.Id == typeId && (type.UserId == null || type.UserId == userId), cancellationToken))
        {
            return "invalid type_id";
        }

        return null;
    }

    private async Task<string?> SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return null;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation, ConstraintName: "items_status_id_fkey" })
        {
            return "invalid status_id";
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation, ConstraintName: "items_type_id_fkey" })
        {
            return "invalid type_id";
        }
    }
}
