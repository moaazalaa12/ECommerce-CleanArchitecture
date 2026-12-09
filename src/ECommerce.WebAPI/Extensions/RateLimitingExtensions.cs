using System.Globalization;
using System.Threading.RateLimiting;

namespace ECommerce.WebAPI.Extensions
{
    public static class RateLimitingExtensions
    {
        public static IServiceCollection AddApiRateLimiting(
            this IServiceCollection services)
        {
            services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode =
                    StatusCodes.Status429TooManyRequests;

                options.AddPolicy("auth-login", context =>
                    CreateIpLimiter(
                        context, 10, TimeSpan.FromMinutes(1)));

                options.AddPolicy("auth-email", context =>
                    CreateIpLimiter(
                        context, 3, TimeSpan.FromMinutes(5)));

                options.AddPolicy("auth-verification", context =>
                    CreateIpLimiter(
                        context, 10, TimeSpan.FromMinutes(1)));

                options.AddPolicy("auth-token", context =>
                    CreateIpLimiter(
                        context, 30, TimeSpan.FromMinutes(1)));

                options.OnRejected = async (context, cancellationToken) =>
                {
                    var response = context.HttpContext.Response;

                    if (context.Lease.TryGetMetadata(
                        MetadataName.RetryAfter, out var retryAfter))
                    {
                        response.Headers["Retry-After"] =
                            Math.Ceiling(retryAfter.TotalSeconds)
                                .ToString(CultureInfo.InvariantCulture);
                    }

                    await Results.Problem(
                        statusCode: StatusCodes.Status429TooManyRequests,
                        title: "Too Many Requests",
                        detail: "Rate limit exceeded. Please try again later.",
                        instance: context.HttpContext.Request.Path
                    ).ExecuteAsync(context.HttpContext);
                };
            });

            return services;
        }

        private static RateLimitPartition<string> CreateIpLimiter(
            HttpContext context,
            int permitLimit,
            TimeSpan window)
        {
            var ipAddress = context.Connection.RemoteIpAddress;

            if (ipAddress?.IsIPv4MappedToIPv6 == true)
            {
                ipAddress = ipAddress.MapToIPv4();
            }

            var partitionKey = ipAddress?.ToString() ?? "unknown";

            return RateLimitPartition.GetFixedWindowLimiter(
                partitionKey,
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = window,
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
        }
    }
}
