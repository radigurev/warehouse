using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.IdentityModel.Tokens;
using Warehouse.Auth.AspNetCore.Authorization;
using Warehouse.Auth.AspNetCore.Configuration;
using Warehouse.Correlation;

namespace Warehouse.Auth.AspNetCore;

/// <summary>
/// Extension methods for <see cref="IServiceCollection"/> to register JWT authentication
/// and permission-based authorization primitives.
/// </summary>
public static class AuthServiceCollectionExtensions
{
    /// <summary>
    /// Registers JWT Bearer authentication and permission-based authorization.
    /// </summary>
    public static IServiceCollection AddWarehouseAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        JwtSettings jwtSettings = new()
        {
            SecretKey = configuration["Jwt:SecretKey"]!,
            Issuer = configuration["Jwt:Issuer"]!,
            Audience = configuration["Jwt:Audience"]!,
            AccessTokenExpirationMinutes = configuration.GetValue<int>("Jwt:AccessTokenExpirationMinutes"),
            RefreshTokenExpirationDays = configuration.GetValue<int>("Jwt:RefreshTokenExpirationDays")
        };

        services.Configure<JwtSettings>(configuration.GetSection(JwtSettings.SectionName));

        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = jwtSettings.Issuer,
                ValidAudience = jwtSettings.Audience,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.SecretKey)),
                ClockSkew = TimeSpan.Zero
            };
        });

        services.AddAuthorization();

        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();

        return services;
    }

    /// <summary>
    /// Registers the real-time permission validation service that resolves user permissions
    /// via Redis cache with HTTP fallback to Auth.API.
    /// Must be called after <see cref="AddWarehouseAuthentication"/> and the Redis cache registration.
    /// </summary>
    public static IServiceCollection AddWarehousePermissionValidation(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        string authApiBaseAddress = configuration["PermissionValidation:AuthApiBaseAddress"]
            ?? "http://localhost:5001";

        services.AddCorrelationId();
        services.AddHttpContextAccessor();
        services.AddTransient<BearerTokenForwardingHandler>();

        services.AddHttpClient<IUserPermissionService, UserPermissionService>(client =>
            {
                client.BaseAddress = new Uri(authApiBaseAddress);
            })
            .AddHttpMessageHandler<CorrelationIdDelegatingHandler>()
            .AddHttpMessageHandler<BearerTokenForwardingHandler>()
            .AddStandardResilienceHandler(options =>
            {
                options.Retry.MaxRetryAttempts = 2;
                options.Retry.Delay = TimeSpan.FromMilliseconds(200);
                options.Retry.BackoffType = Polly.DelayBackoffType.Exponential;
                options.Retry.UseJitter = true;

                options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(30);
                options.CircuitBreaker.MinimumThroughput = 5;
                options.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(15);

                options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(5);
                options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(10);
            });

        return services;
    }
}
