using RestaurantOrdering.Api.Hubs;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using RestaurantOrdering.Api.Services;
using RestaurantOrdering.DataAccess.Data;
using RestaurantOrdering.DataAccess.Models;
using System;
using System.Text;
using Microsoft.OpenApi;
using Microsoft.AspNetCore.Mvc;
using RestaurantOrdering.Shared.DTOs;
using RestaurantOrdering.Api.Infrastructure;
using Microsoft.Extensions.Hosting;

namespace RestaurantOrdering.Api;

/// <summary>
/// API entry point
/// </summary>
public class Program
{
    /// <summary>
    /// Configure and start the application
    /// </summary>
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Database
        builder.Services.AddDbContext<ApplicationDbContext>(options =>
            options.UseSqlite(
                builder.Configuration.GetConnectionString("DefaultConnection")));

        // Identity
        builder.Services.AddDataProtection();

        builder.Services
            .AddIdentityCore<ApplicationUser>(options =>
            {
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders();

        // Controllers and Swagger
        builder.Services.AddScoped<IMenuService, MenuService>();
        builder.Services.AddScoped<ITableService, TableService>();
        builder.Services.AddScoped<IAuthService, AuthService>();
        builder.Services.AddScoped<IGuestSessionService, GuestSessionService>();
        builder.Services.AddScoped<IOrderService, OrderService>();
        builder.Services.AddScoped<WaiterCallService>();
        builder.Services.AddSignalR();
        builder.Services.AddSingleton<RestaurantNotifications>();
        builder.Services.AddSingleton<StaffConnectionRegistry>();
        builder.Services.AddControllers().ConfigureApiBehaviorOptions(options =>
        {
            options.InvalidModelStateResponseFactory = context =>
            {
                var messages = context.ModelState.Values
                    .SelectMany(value => value.Errors)
                    .Select(error => error.ErrorMessage)
                    .Where(message => !string.IsNullOrWhiteSpace(message));
                var message = string.Join(" ", messages);
                return new BadRequestObjectResult(new ErrorResponse
                {
                    Message = string.IsNullOrWhiteSpace(message) ? "Invalid request." : message
                });
            };
        });
        builder.Services.AddProblemDetails();
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen(options =>
        {
            options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, "RestaurantOrdering.Api.xml"));
            options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, "RestaurantOrdering.Shared.xml"));
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "RestaurantOrdering API",
                Version = "v1",
                Description = "Staff JWT: POST /api/Auth/login. Guest JWT: POST /api/guest/sessions/join. Protected endpoints require a bearer token. The API supports restaurant menu management, table sessions and order processing."
            });
            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "JWT bearer authentication."
            });

            options.OperationFilter<PublicEndpointOperationFilter>();
            options.AddSecurityRequirement(document =>
                new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference("Bearer", document)] = []
                });
        });

        builder.Services
            .AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                var jwtKey = builder.Configuration["Jwt:Key"]
                    ?? throw new InvalidOperationException("JWT key is not configured.");

                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        // Browser WebSocket and SSE clients send the token in the query string.
                        if (context.Request.Path.StartsWithSegments("/hubs/restaurant") &&
                            context.Request.Query.TryGetValue("access_token", out var token))
                            context.Token = token.ToString();
                        return Task.CompletedTask;
                    },
                    OnTokenValidated = async context =>
                    {
                        if (context.Principal?.IsInRole("Staff") != true) return;
                        if (!Guid.TryParse(context.Principal.FindFirst("staff_token_id")?.Value, out var tokenId))
                        {
                            context.Fail("Staff token is missing its login ID.");
                            return;
                        }
                        var db = context.HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
                        if (!await db.StaffTokens.AsNoTracking().AnyAsync(token => token.Id == tokenId && token.ExpiresAt > DateTime.UtcNow,
                            context.HttpContext.RequestAborted))
                            context.Fail("Staff token has been revoked or has expired.");
                    }
                };

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = builder.Configuration["Jwt:Issuer"],

                    ValidateAudience = true,
                    ValidAudience = builder.Configuration["Jwt:Audience"],

                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,

                    IssuerSigningKey = new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(jwtKey)),

                    ClockSkew = TimeSpan.Zero
                };
            });
        builder.Services.AddAuthorization();

        var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins")
            .Get<string[]>() ?? [];
        builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
            policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

        var app = builder.Build();

        var jwtKey = app.Configuration["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(jwtKey) || Encoding.UTF8.GetByteCount(jwtKey) < 32)
            throw new InvalidOperationException("Jwt:Key must contain at least 32 UTF-8 bytes.");
        using (var scope = app.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await context.Database.MigrateAsync();

            if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing"))
                await DbInitializer.InitializeAsync(scope.ServiceProvider);
        }

        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        app.UseExceptionHandler();
        app.UseHttpsRedirection();

        app.UseCors();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapControllers();
        app.MapHub<RestaurantHub>("/hubs/restaurant", options =>
            options.CloseOnAuthenticationExpiration = true);

        await app.RunAsync();
    }
}
