using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using RestaurantOrdering.Shared.DTOs.Guest;
using RestaurantOrdering.DataAccess.Data;
using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Threading.Tasks;

namespace RestaurantOrdering.Api.Services;

/// <summary>
/// Guest session service
/// </summary>
public class GuestSessionService : IGuestSessionService
{
    private readonly ApplicationDbContext _context;
    private readonly IConfiguration _configuration;

    /// <summary>
    /// Constructor
    /// </summary>
    public GuestSessionService(
        ApplicationDbContext context,
        IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

    /// <inheritdoc />
    public async Task<GuestSessionJoinResponse?> JoinAsync(
        GuestSessionJoinRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.AccessCode) ||
    request.AccessCode.Trim().Length < 6)
        {
            return null;
        }
        var table = await _context.RestaurantTables
            .AsNoTracking()
            .FirstOrDefaultAsync(table =>
                table.AccessCode == request.AccessCode.Trim());

        if (table == null)
            return null;

        var session = await _context.TableSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(session =>
                session.RestaurantTableId == table.Id &&
                session.IsOpen);

        if (session == null)
            return null;

        var joinedAt = DateTime.UtcNow;

        var expirationMinutes = _configuration.GetValue<int>(
            "Jwt:GuestExpirationMinutes", 720);

        var expiresAt = joinedAt.AddMinutes(expirationMinutes);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, $"guest-session-{session.Id}"),
            new(ClaimTypes.Role, "Guest"),
            new("table_session_id", session.Id.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(
                _configuration["Jwt:Key"]!));

        var credentials = new SigningCredentials(
            key,
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _configuration["Jwt:Issuer"],
            audience: _configuration["Jwt:Audience"],
            claims: claims,
            expires: expiresAt,
            signingCredentials: credentials);

        return new GuestSessionJoinResponse
        {
            SessionId = session.Id,
            RestaurantTableId = table.Id,
            TableName = table.Name,
            JoinedAt = joinedAt,
            ExpiresAt = expiresAt,
            Token = new JwtSecurityTokenHandler()
                .WriteToken(token)
        };
    }
}