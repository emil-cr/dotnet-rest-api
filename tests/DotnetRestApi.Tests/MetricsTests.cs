using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using org.company.api;
using Xunit;

namespace org.company.tests;

public sealed class MetricsTests
{
    [Fact]
    public async Task ExposesAnonymousPrometheusMetricsWithoutChangingApiAuthorization()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
        builder.Services.AddApiMetrics();
        builder.Services.AddTestAuthentication();
        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        await using var app = builder.Build();
        app.UseRouting();
        app.UseApiMetrics();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapApiMetrics();
        app.MapGet("/probe/{id:int}", (int id) => Results.Ok(id))
            .WithMetadata(new ProjectEndpointMetadata("v1", "get"))
            .AllowAnonymous();
        app.MapGet("/protected", () => Results.Ok());
        await app.StartAsync();

        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/probe/1")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/protected")).StatusCode);

        using var response = await client.GetAsync("/metrics");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var metrics = await response.Content.ReadAsStringAsync();
        Assert.Contains("http_server_request_duration_seconds_count", metrics);
        Assert.Contains("http_route=\"/probe/{id:int}\"", metrics);
        Assert.DoesNotContain("http_route=\"/probe/1\"", metrics);
        Assert.DoesNotContain(metrics.Split('\n'), line =>
            line.StartsWith("http_server_request_duration", StringComparison.Ordinal)
            && line.Contains("http_route=\"/metrics\"", StringComparison.Ordinal));
        Assert.Contains("dotnet_gc_", metrics);
        Assert.Contains("service_name=\"dotnet-rest-api\"", metrics);
        Assert.Contains("projects_api_requests_total", metrics);
    }
}
