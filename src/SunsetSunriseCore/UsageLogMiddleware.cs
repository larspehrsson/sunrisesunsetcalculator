using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace SunsetSunriseCore
{
    /// <summary>Logs who uses the API: IP address, request, result and client program.</summary>
    public class UsageLogMiddleware
    {
        private const int MaxUserAgentLength = 200;

        private readonly RequestDelegate _next;
        private readonly ILogger<UsageLogMiddleware> _logger;

        public UsageLogMiddleware(RequestDelegate next, ILogger<UsageLogMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            // Skip Swagger's files and the random addresses that bots try.
            if (!context.Request.Path.StartsWithSegments("/SunsetSunrise"))
            {
                await _next(context);
                return;
            }

            // Read these first: error handling can change the path.
            var ip = context.Connection.RemoteIpAddress;
            string address = (ip is { IsIPv4MappedToIPv6: true } ? ip.MapToIPv4() : ip)?.ToString() ?? "unknown";
            string method = context.Request.Method;
            string path = context.Request.Path.ToUriComponent();
            string userAgent = Clean(context.Request.Headers.UserAgent.ToString());
            long start = Stopwatch.GetTimestamp();

            await _next(context);

            _logger.LogInformation("{IP} {Method} {Path} -> {Status} in {Milliseconds} ms, \"{UserAgent}\"",
                address, method, path, context.Response.StatusCode,
                (long)Stopwatch.GetElapsedTime(start).TotalMilliseconds, userAgent);
        }

        // The client chooses this text, so keep control characters out of the log.
        private static string Clean(string value) =>
            new(value.Where(c => !char.IsControl(c)).Take(MaxUserAgentLength).ToArray());
    }
}
