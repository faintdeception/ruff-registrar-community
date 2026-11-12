using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using StudentRegistrar.Api.Services;
using StudentRegistrar.Api.Services.Infrastructure;
using Xunit;

namespace StudentRegistrar.Api.Tests.Services;

public class DemoAccountGuardMiddlewareTests
{
    private static DemoLoginOptions Options() => new()
    {
        Enabled = true,
        Admin = new DemoLoginAccountOptions { Username = "demo-admin", Password = "x" },
        Member = new DemoLoginAccountOptions { Username = "demo-member", Password = "x" }
    };

    private static DefaultHttpContext Context(string method, string path, string? username)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        if (username is not null)
        {
            context.User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim("preferred_username", username)], "test"));
        }

        return context;
    }

    [Theory]
    [InlineData("POST", "/api/tenant-billing/cancel-at-period-end")]
    [InlineData("PUT", "/api/tenant-settings/initial-invite-password")]
    [InlineData("POST", "/api/tenant-payment-connect/onboarding-link")]
    [InlineData("POST", "/api/tenant-stripe-payments/checkout-session")]
    [InlineData("POST", "/api/payments")]
    [InlineData("PUT", "/api/payments/abc")]
    [InlineData("DELETE", "/api/payments/abc")]
    [InlineData("PUT", "/api/tenant-home-content")]
    [InlineData("POST", "/api/users")]
    [InlineData("PUT", "/api/users/abc")]
    [InlineData("DELETE", "/api/users/abc")]
    [InlineData("POST", "/api/users/abc/email-change-requests")]
    [InlineData("POST", "/api/AccountHolders/bulk-import")]
    [InlineData("POST", "/api/AccountHolders")]
    [InlineData("POST", "/api/educators/invite")]
    [InlineData("POST", "/api/courseinstructors")]
    [InlineData("POST", "/api/courses/4c191500-15c7-41b1-b123-a16a1d888db1/instructors")]
    [InlineData("DELETE", "/api/courses/4c191500-15c7-41b1-b123-a16a1d888db1/instructors/1")]
    [InlineData("DELETE", "/api/users/me/sync")]
    public void Blocks_SensitiveWrites_ForDemoAccounts(string method, string path)
    {
        Assert.True(DemoAccountGuardMiddleware.IsBlocked(Context(method, path, "demo-admin"), Options()));
        Assert.True(DemoAccountGuardMiddleware.IsBlocked(Context(method, path, "DEMO-MEMBER"), Options()));
    }

    [Theory]
    [InlineData("GET", "/api/users")]
    [InlineData("GET", "/api/tenant-billing")]
    [InlineData("POST", "/api/users/me/sync")]
    [InlineData("POST", "/api/courses")]
    [InlineData("POST", "/api/enrollments")]
    [InlineData("PUT", "/api/students/abc")]
    [InlineData("POST", "/api/educators")]
    [InlineData("POST", "/api/accountholders/me/students")]
    [InlineData("POST", "/api/tenant-settings-other")]
    public void Allows_NormalUse_ForDemoAccounts(string method, string path)
    {
        Assert.False(DemoAccountGuardMiddleware.IsBlocked(Context(method, path, "demo-admin"), Options()));
    }

    [Fact]
    public void Allows_OtherUsers_AndAnonymous()
    {
        Assert.False(DemoAccountGuardMiddleware.IsBlocked(Context("POST", "/api/users", "real-admin"), Options()));
        Assert.False(DemoAccountGuardMiddleware.IsBlocked(Context("POST", "/api/users", null), Options()));
    }

    [Theory]
    [InlineData("Administrator")]
    [InlineData("Educator")]
    [InlineData("Instructor")]
    public void Blocks_ElevatedDemoAccount_OnReadsAndWrites(string role)
    {
        var context = Context("GET", "/api/courses", "demo-member");
        ((ClaimsIdentity)context.User.Identity!).AddClaim(new Claim(ClaimTypes.Role, role));
        Assert.True(DemoAccountGuardMiddleware.IsBlocked(context, Options()));
    }

    [Fact]
    public void Allows_Everything_WhenDemoDisabled()
    {
        var options = Options();
        options.Enabled = false;

        Assert.False(DemoAccountGuardMiddleware.IsBlocked(Context("POST", "/api/users", "demo-admin"), options));
    }

    [Fact]
    public async Task InvokeAsync_RejectsEducatorInvitesBeforeTheEndpointRuns()
    {
        var context = Context("POST", "/api/educators/invite", "demo-admin");
        context.Response.Body = new MemoryStream();
        var endpointCalled = false;
        var middleware = new DemoAccountGuardMiddleware(_ =>
        {
            endpointCalled = true;
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(context, Microsoft.Extensions.Options.Options.Create(Options()));

        Assert.False(endpointCalled);
        Assert.Equal(StatusCodes.Status403Forbidden, context.Response.StatusCode);
    }
}
