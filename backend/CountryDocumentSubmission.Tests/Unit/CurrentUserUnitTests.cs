using System.Security.Claims;
using CountryDocumentSubmission.Api.Enums;
using CountryDocumentSubmission.Api.Security;
using Microsoft.AspNetCore.Http;

namespace CountryDocumentSubmission.Tests.Unit;

public sealed class CurrentUserUnitTests
{
    [Fact]
    public void UnauthenticatedContext_ReturnsNotAuthenticatedAndNoCountries()
    {
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        var currentUser = new HttpContextCurrentUser(accessor);

        Assert.False(currentUser.IsAuthenticated);
        Assert.Empty(currentUser.CountryRoles);
        Assert.Empty(currentUser.GetAccessibleCountries());
        Assert.False(currentUser.HasAnyAccessToCountry("FRD"));
        Assert.False(currentUser.HasRole("FRD", CountryRole.CountryEditor));
    }

    [Fact]
    public void AuthenticatedPrincipal_ParsesIdentityAndCountryScopedRolesCaseInsensitively()
    {
        var claims = new[]
        {
            new Claim(HttpContextCurrentUser.UserDbIdClaimType, "42"),
            new Claim(ClaimTypes.NameIdentifier, "editor-frd-1"),
            new Claim(ClaimTypes.Name, "Elena Vance"),
            new Claim(ClaimTypes.Email, "elena.vance@freedonia.example"),
            new Claim(HttpContextCurrentUser.CountryRoleClaimType, "FRD:CountryEditor"),
            new Claim(HttpContextCurrentUser.CountryRoleClaimType, "SLV:CountryReviewer")
        };

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, DevHeaderAuthenticationHandler.SchemeName));
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = principal } };
        var currentUser = new HttpContextCurrentUser(accessor);

        Assert.True(currentUser.IsAuthenticated);
        Assert.Equal(42, currentUser.UserDbId);
        Assert.Equal("editor-frd-1", currentUser.UserId);
        Assert.Equal("Elena Vance", currentUser.DisplayName);
        Assert.Equal("elena.vance@freedonia.example", currentUser.Email);

        Assert.True(currentUser.HasRole("frd", CountryRole.CountryEditor));
        Assert.False(currentUser.HasRole("FRD", CountryRole.CountryReviewer));
        Assert.True(currentUser.HasRole("SLV", CountryRole.CountryReviewer));
        Assert.False(currentUser.HasAnyAccessToCountry("ELB"));
        Assert.Equal(2, currentUser.GetAccessibleCountries().Count);
    }

    [Fact]
    public void MalformedCountryRoleClaims_AreIgnoredSafely()
    {
        var claims = new[]
        {
            new Claim(HttpContextCurrentUser.UserDbIdClaimType, "1"),
            new Claim(ClaimTypes.NameIdentifier, "editor-frd-1"),
            new Claim(HttpContextCurrentUser.CountryRoleClaimType, "not-a-valid-claim"),
            new Claim(HttpContextCurrentUser.CountryRoleClaimType, "FRD:UnknownRole"),
            new Claim(HttpContextCurrentUser.CountryRoleClaimType, "FRD:CountryEditor")
        };

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, DevHeaderAuthenticationHandler.SchemeName));
        var accessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = principal } };
        var currentUser = new HttpContextCurrentUser(accessor);

        Assert.Single(currentUser.CountryRoles);
        Assert.True(currentUser.HasRole("FRD", CountryRole.CountryEditor));
    }
}
