using Microsoft.EntityFrameworkCore;
using RestaurantOrdering.Api.Hubs;
using RestaurantOrdering.DataAccess.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using RestaurantOrdering.Shared.DTOs.Staff;
using RestaurantOrdering.DataAccess.Models;
using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Threading.Tasks;

namespace RestaurantOrdering.Api.Services;

/// <summary>
/// Staff authentication service
/// </summary>
public class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IConfiguration _configuration;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly ApplicationDbContext _context;
    private readonly StaffConnectionRegistry _connections;

    /// <summary>
    /// Constructor
    /// </summary>
    public AuthService(
        UserManager<ApplicationUser> userManager,
        IConfiguration configuration, SignInManager<ApplicationUser> signInManager,
        ApplicationDbContext context, StaffConnectionRegistry connections)
    {
        _userManager = userManager;
        _configuration = configuration;
        _signInManager = signInManager;
        _context = context;
        _connections = connections;
    }

    /// <inheritdoc />
    public async Task<StaffLoginResponse?> LoginAsync(StaffLoginRequest request)
    {
        var user = await _userManager.FindByEmailAsync(request.Email);

        if (user == null ||
            !(await _signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true)).Succeeded)
        {
            return null;
        }

        if (!await _userManager.IsInRoleAsync(user, "Staff"))
        {
            return null;
        }

        var expirationMinutes = _configuration.GetValue<int>(
            "Jwt:ExpirationMinutes", 120);

        var expiresAt = DateTime.UtcNow.AddMinutes(expirationMinutes);

        var tokenId = Guid.NewGuid();
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Email, user.Email!),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Role, "Staff"),
            new("staff_token_id", tokenId.ToString())
        };

        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(_configuration["Jwt:Key"]!));

        var credentials = new SigningCredentials(
            key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _configuration["Jwt:Issuer"],
            audience: _configuration["Jwt:Audience"],
            claims: claims,
            expires: expiresAt,
            signingCredentials: credentials);

        // Expired login records are no longer needed. Each login has its own token.
        await _context.StaffTokens.Where(entry => entry.ExpiresAt <= DateTime.UtcNow).ExecuteDeleteAsync();
        _context.StaffTokens.Add(new StaffToken { Id = tokenId, ExpiresAt = expiresAt });
        await _context.SaveChangesAsync();

        return new StaffLoginResponse
        {
            Token = new JwtSecurityTokenHandler().WriteToken(token),
            ExpiresAt = expiresAt,
            Email = user.Email!,
            FullName = user.FullName
        };
    }
    /// <inheritdoc />
    public async Task LogoutAsync(Guid tokenId)
    {
        await _context.StaffTokens.Where(token => token.Id == tokenId).ExecuteDeleteAsync();
        _connections.Disconnect(tokenId);
    }
}
