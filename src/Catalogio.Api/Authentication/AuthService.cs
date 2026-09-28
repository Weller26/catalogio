using System.Security.Cryptography;
using System.Text;
using Catalogio.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using BCryptHasher = BCrypt.Net.BCrypt;

namespace Catalogio.Api.Authentication;

public sealed class AuthService(CatalogioDbContext db, JwtTokens jwt, TimeProvider time)
{
    internal static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromHours(24);
    private const int PasswordWorkFactor = 12;
    private static readonly string DummyPasswordHash =
        BCryptHasher.HashPassword(RandomNumberGenerator.GetHexString(32), PasswordWorkFactor);

    internal async Task<UserResponse?> RegisterAsync(string email, string password, CancellationToken cancellationToken)
    {
        var user = new User { Email = email, PasswordHash = BCryptHasher.HashPassword(password, PasswordWorkFactor) };
        db.Users.Add(user);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "users_email_key" })
        {
            return null;
        }

        return new UserResponse(user.Id, user.Email);
    }

    internal async Task<(LoginResponse Response, string RefreshToken)?> LoginAsync(
        string email,
        string password,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Email == email, cancellationToken);

        var passwordMatches = VerifyPassword(password, user?.PasswordHash ?? DummyPasswordHash);
        if (user is null || !passwordMatches)
        {
            return null;
        }

        var now = time.GetUtcNow().UtcDateTime;
        var accessToken = jwt.Issue(user.Id, now);
        var refreshToken = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = HashRefreshToken(refreshToken),
            ExpiresAt = now.Add(RefreshTokenLifetime)
        });
        await db.SaveChangesAsync(cancellationToken);

        return (new LoginResponse(new UserResponse(user.Id, user.Email), accessToken), refreshToken);
    }

    internal async Task<string?> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var hash = HashRefreshToken(refreshToken);
        var session = await db.RefreshTokens
            .Where(token => token.TokenHash.SequenceEqual(hash))
            .Select(token => new { token.UserId, token.ExpiresAt })
            .SingleOrDefaultAsync(cancellationToken);
        var now = time.GetUtcNow().UtcDateTime;

        return session is not null && session.ExpiresAt > now ? jwt.Issue(session.UserId, now) : null;
    }

    internal Task RevokeAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var hash = HashRefreshToken(refreshToken);
        return db.RefreshTokens.Where(token => token.TokenHash.SequenceEqual(hash)).ExecuteDeleteAsync(cancellationToken);
    }

    internal Task<UserResponse?> GetUserAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Users.Where(user => user.Id == userId)
            .Select(user => new UserResponse(user.Id, user.Email))
            .SingleOrDefaultAsync(cancellationToken);

    private static byte[] HashRefreshToken(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    private static bool VerifyPassword(string password, string hash)
    {
        try
        {
            return BCryptHasher.Verify(password, hash);
        }
        catch (BCrypt.Net.SaltParseException)
        {
            return false;
        }
    }
}
