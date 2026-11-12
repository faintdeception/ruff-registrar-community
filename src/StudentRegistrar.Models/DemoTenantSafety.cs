namespace StudentRegistrar.Models;

/// <summary>Financial isolation for the dedicated demo tenants, independent of login configuration.</summary>
public static class DemoTenantSafety
{
    public const string StripeUnavailableMessage = "Stripe operations are disabled for the demo organization.";

    public static bool IsDemoTenant(string? subdomain) =>
        string.Equals(subdomain, "dreampipe-studios", StringComparison.OrdinalIgnoreCase)
        || string.Equals(subdomain, "live-demo-stg", StringComparison.OrdinalIgnoreCase);

    public static void ThrowIfStripeDisabled(string? subdomain)
    {
        if (IsDemoTenant(subdomain))
            throw new InvalidOperationException(StripeUnavailableMessage);
    }
}
