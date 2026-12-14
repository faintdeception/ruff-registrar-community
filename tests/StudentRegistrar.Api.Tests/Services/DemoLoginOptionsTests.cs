using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using StudentRegistrar.Api.Services;
using Xunit;

namespace StudentRegistrar.Api.Tests.Services;

public class DemoLoginOptionsTests
{
    [Theory]
    [InlineData(true, "dreampipe-studios")]
    [InlineData(true, "LIVE-DEMO-STG")]
    [InlineData(false, null)]
    [InlineData(false, "another-tenant")]
    public async Task HostStarts_WhenDemoConfigurationIsSafe(bool enabled, string? subdomain)
    {
        using var host = CreateHost(enabled, subdomain);

        await host.StartAsync();
        await host.StopAsync();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("another-tenant")]
    [InlineData("live-demo-stg ")]
    public async Task HostRejectsEnabledDemo_WhenTenantIsNotStripeProtected(string? subdomain)
    {
        using var host = CreateHost(true, subdomain);

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync());
        Assert.Contains("Stripe-protected demo tenant", exception.Message);
    }

    private static IHost CreateHost(bool enabled, string? subdomain) =>
        new HostBuilder()
            .ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["DemoLogin:Enabled"] = enabled.ToString(),
                    ["DemoLogin:TenantSubdomain"] = subdomain
                }))
            .ConfigureServices((context, services) => services.AddDemoLoginOptions(context.Configuration))
            .Build();
}
