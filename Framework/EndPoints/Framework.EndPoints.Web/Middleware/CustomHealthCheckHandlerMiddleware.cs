using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;

namespace Framework.EndPoints.Web.Middleware;

public static class CustomHealthCheckHandlerMiddlewareExtensions
{
    public static IApplicationBuilder UseCustomHealthCheck(this IApplicationBuilder builder)
    {
        return builder.UseHealthChecks("/health", new HealthCheckOptions
        {
            ResponseWriter = async (context, report) =>
            {
                context.Response.ContentType = "application/json";
                var result = new
                {
                    status = report.Status.ToString(),
                    checks = report.Entries.Select(entry => new
                    {
                        name = entry.Key,
                        status = entry.Value.Status.ToString(),
                        description = entry.Value.Description,
                        tags = entry.Value.Tags,
                        //data = entry.Value.Data
                    }),
                    totalDuration = report.TotalDuration
                };

                await context.Response.WriteAsync(JsonSerializer.Serialize(result, new JsonSerializerOptions
                {
                    WriteIndented = true
                }));
            }
        });
    }
}