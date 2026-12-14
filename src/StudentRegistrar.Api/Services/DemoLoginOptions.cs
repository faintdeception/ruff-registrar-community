using Microsoft.Extensions.Options;
using StudentRegistrar.Models;

namespace StudentRegistrar.Api.Services;

public static class DemoLoginOptionsRegistration
{
    public static OptionsBuilder<DemoLoginOptions> AddDemoLoginOptions(
        this IServiceCollection services, IConfiguration configuration) =>
        services.AddOptions<DemoLoginOptions>()
            .Bind(configuration.GetSection(DemoLoginOptions.SectionName))
            .Validate(
                options => !options.Enabled || DemoTenantSafety.IsDemoTenant(options.TenantSubdomain),
                "DemoLogin:TenantSubdomain must identify a Stripe-protected demo tenant when demo login is enabled.")
            .ValidateOnStart();
}

/// <summary>
/// Configuration for the public "click to try" demo login. Disabled unless explicitly enabled
/// and bound to a single tenant subdomain.
/// </summary>
public class DemoLoginOptions
{
    public const string SectionName = "DemoLogin";

    public bool Enabled { get; set; }

    public string? TenantSubdomain { get; set; }

    public DemoLoginAccountOptions Admin { get; set; } = new();

    public DemoLoginAccountOptions Member { get; set; } = new();
}

public class DemoLoginAccountOptions
{
    public string? Username { get; set; }

    /// <summary>
    /// Intentionally public: the account only exists in the demo tenant's realm.
    /// </summary>
    public string? Password { get; set; }

    public bool IsComplete => !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrWhiteSpace(Password);
}
