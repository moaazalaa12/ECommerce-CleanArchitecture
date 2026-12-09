using ECommerce.Application;
using ECommerce.Application.Interfaces.Notifications;
using ECommerce.Infrastructure;
using ECommerce.Infrastructure.BackgroundJobs;
using ECommerce.Infrastructure.Identity;
using ECommerce.Infrastructure.Persistence.Seeders;
using ECommerce.WebAPI.Extensions;
using ECommerce.WebAPI.Handlers;
using ECommerce.WebAPI.Hubs;
using ECommerce.WebAPI.Services;
using Hangfire;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;

var builder = WebApplication.CreateBuilder(args);

// 1. API Controllers
builder.Services.AddControllers();

// 2. Clean Architecture Layers
builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration);

// 3. JWT Configuration
var jwtSettings = builder.Configuration
    .GetSection("JwtSettings")
    .Get<JwtSettings>()
    ?? throw new InvalidOperationException(
        "JwtSettings configuration is missing.");

if (string.IsNullOrWhiteSpace(jwtSettings.Key) ||
    string.IsNullOrWhiteSpace(jwtSettings.Issuer) ||
    string.IsNullOrWhiteSpace(jwtSettings.Audience) ||
    jwtSettings.DurationInMinutes <= 0 ||
    jwtSettings.RefreshTokenDurationInDays <= 0)
{
    throw new InvalidOperationException(
        "Invalid JWT configuration.");
}

var keyBytes = Convert.FromBase64String(jwtSettings.Key);

if (keyBytes.Length < 32)
{
    throw new InvalidOperationException(
        "JWT signing key must be at least 256 bits.");
}

builder.Services.AddSingleton(Options.Create(jwtSettings));

// 4. Authentication & Authorization
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme =
        JwtBearerDefaults.AuthenticationScheme;

    options.DefaultChallengeScheme =
        JwtBearerDefaults.AuthenticationScheme;

    options.DefaultScheme =
        JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.MapInboundClaims = false;

    options.TokenValidationParameters =
        new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSettings.Issuer,

            ValidateAudience = true,
            ValidAudience = jwtSettings.Audience,

            ValidateLifetime = true,

            ValidateIssuerSigningKey = true,
            IssuerSigningKey =
                new SymmetricSecurityKey(keyBytes),

            ValidAlgorithms =
                new[] { SecurityAlgorithms.HmacSha256 },

            NameClaimType = ClaimTypes.Name,
            RoleClaimType = ClaimTypes.Role,

            ClockSkew = TimeSpan.Zero
        };

    // SignalR Authentication
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var accessToken =
                context.Request.Query["access_token"];

            var path = context.HttpContext.Request.Path;

            if (!string.IsNullOrEmpty(accessToken) &&
                path.StartsWithSegments("/hubs/notifications"))
            {
                context.Token = accessToken;
            }

            return Task.CompletedTask;
        }
    };
});

builder.Services.AddAuthorization();

// 5. Global Exception Handling
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// 6. Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// 7. Data Protection
builder.Services.AddDataProtection();

// 8. SignalR & CORS
builder.Services.AddSignalR();

builder.Services.AddCors(options =>
{
    options.AddPolicy("SignalRPolicy", policy =>
    {
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

builder.Services.AddScoped<IRealtimeNotifier,SignalRRealtimeNotifier>();
builder.Services.AddApiRateLimiting();

var app = builder.Build();

// 9. Hangfire
using (var scope = app.Services.CreateScope())
{
    var recurringJobManager = scope.ServiceProvider
        .GetRequiredService<IRecurringJobManager>();

    recurringJobManager.AddOrUpdate<StockReservationCleanupJob>(
        "stock-reservation-cleanup",
        job => job.ExecuteAsync(),
        "*/5 * * * *");
}
// 10. Swagger Middleware
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// 11. Middleware Pipeline
app.UseExceptionHandler();

app.UseHttpsRedirection();

app.UseRouting();

app.UseCors("SignalRPolicy");

app.UseRateLimiter();

app.UseAuthentication();

app.UseAuthorization();

// Hangfire Dashboard
if (app.Environment.IsDevelopment())
{
    app.UseHangfireDashboard("/hangfire");
}

// 12. Endpoints
app.MapControllers();
app.MapHub<NotificationHub>(
    "/hubs/notifications", options =>
    {
        options.CloseOnAuthenticationExpiration = true;
});

// 13. Role Seeding
using (var scope = app.Services.CreateScope())
{
    var roleSeeder = scope.ServiceProvider
        .GetRequiredService<RoleSeeder>();

    await roleSeeder.SeedAsync();

    if (app.Environment.IsDevelopment())
    {
        var adminSeeder = scope.ServiceProvider
            .GetRequiredService<AdminSeeder>();

        await adminSeeder.SeedAsync();
    }
}

app.Run();