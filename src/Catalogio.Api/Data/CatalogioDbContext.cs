using Microsoft.EntityFrameworkCore;

namespace Catalogio.Api.Data;

public sealed class CatalogioDbContext(DbContextOptions<CatalogioDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<CatalogItem> Items => Set<CatalogItem>();
    public DbSet<ItemStatus> ItemStatuses => Set<ItemStatus>();
    public DbSet<ItemType> ItemTypes => Set<ItemType>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var users = modelBuilder.Entity<User>();
        users.ToTable("users");
        users.Property(user => user.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
        users.Property(user => user.Email).HasColumnName("email");
        users.Property(user => user.PasswordHash).HasColumnName("password_hash");
        users.Property(user => user.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        users.Property(user => user.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");

        var tokens = modelBuilder.Entity<RefreshToken>();
        tokens.ToTable("refresh_tokens");
        tokens.Property(token => token.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
        tokens.Property(token => token.UserId).HasColumnName("user_id");
        tokens.Property(token => token.TokenHash).HasColumnName("token_hash");
        tokens.Property(token => token.ExpiresAt).HasColumnName("expires_at");
        tokens.Property(token => token.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        tokens.HasOne<User>().WithMany().HasForeignKey(token => token.UserId).OnDelete(DeleteBehavior.Cascade);

        var statuses = modelBuilder.Entity<ItemStatus>();
        statuses.ToTable("item_statuses");
        statuses.Property(status => status.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
        statuses.Property(status => status.UserId).HasColumnName("user_id");
        statuses.Property(status => status.Name).HasColumnName("name").HasMaxLength(100);
        statuses.Property(status => status.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        statuses.HasOne<User>().WithMany().HasForeignKey(status => status.UserId).OnDelete(DeleteBehavior.Cascade);

        var types = modelBuilder.Entity<ItemType>();
        types.ToTable("item_types");
        types.Property(type => type.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
        types.Property(type => type.UserId).HasColumnName("user_id");
        types.Property(type => type.Name).HasColumnName("name").HasMaxLength(100);
        types.Property(type => type.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        types.HasOne<User>().WithMany().HasForeignKey(type => type.UserId).OnDelete(DeleteBehavior.Cascade);

        var items = modelBuilder.Entity<CatalogItem>();
        items.ToTable("items");
        items.Property(item => item.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
        items.Property(item => item.UserId).HasColumnName("user_id");
        items.Property(item => item.Title).HasColumnName("title");
        items.Property(item => item.Description).HasColumnName("description");
        items.Property(item => item.StatusId).HasColumnName("status_id");
        items.Property(item => item.TypeId).HasColumnName("type_id");
        items.Property(item => item.Rating).HasColumnName("rating");
        items.Property(item => item.Notes).HasColumnName("notes");
        items.Property(item => item.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        items.Property(item => item.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");
        items.HasOne<User>().WithMany().HasForeignKey(item => item.UserId).OnDelete(DeleteBehavior.Cascade);
        items.HasOne<ItemStatus>().WithMany().HasForeignKey(item => item.StatusId).OnDelete(DeleteBehavior.SetNull);
        items.HasOne<ItemType>().WithMany().HasForeignKey(item => item.TypeId).OnDelete(DeleteBehavior.SetNull);
    }
}
