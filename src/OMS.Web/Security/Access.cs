using Microsoft.AspNetCore.Authorization;
using OMS.Web.Services;

namespace OMS.Web.Security;

public class AccessRequirement(string kind, string? module = null, params string[] orModules) : IAuthorizationRequirement
{
    public string Kind { get; } = kind;       // "SuperAdmin" | "UserAdmin" | "Module" | "GlobalModule"
    public string? Module { get; } = module;
    /// <summary>Other modules that also pass a "Module" requirement (e.g. view-only access next to full access).</summary>
    public string[] OrModules { get; } = orModules;
}

public class AccessHandler(CurrentUserContext ctx) : AuthorizationHandler<AccessRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, AccessRequirement r)
    {
        await ctx.LoadAsync();
        if (!ctx.IsAuthenticated) return;
        var ok = r.Kind switch
        {
            "SuperAdmin" => ctx.IsSuperAdmin,
            "UserAdmin" => ctx.CanManageUsers,
            "Module" => ctx.CurrentCompany != null && (ctx.HasModule(r.Module!) || r.OrModules.Any(ctx.HasModule)),
            "GlobalModule" => ctx.HasModule(r.Module!),   // company-independent screens
            _ => false
        };
        if (ok) context.Succeed(r);
    }
}

/// <summary>Builds the sign-in principal without touching claims tables (not used in this app).
/// Access is resolved per request by CurrentUserContext.</summary>
public class MinimalClaimsFactory(Microsoft.AspNetCore.Identity.UserManager<OMS.Web.Models.ApplicationUser> um,
    Microsoft.Extensions.Options.IOptions<Microsoft.AspNetCore.Identity.IdentityOptions> options)
    : Microsoft.AspNetCore.Identity.IUserClaimsPrincipalFactory<OMS.Web.Models.ApplicationUser>
{
    public async Task<System.Security.Claims.ClaimsPrincipal> CreateAsync(OMS.Web.Models.ApplicationUser user)
    {
        var o = options.Value.ClaimsIdentity;
        var id = new System.Security.Claims.ClaimsIdentity(Microsoft.AspNetCore.Identity.IdentityConstants.ApplicationScheme, o.UserNameClaimType, o.RoleClaimType);
        id.AddClaim(new System.Security.Claims.Claim(o.UserIdClaimType, await um.GetUserIdAsync(user)));
        id.AddClaim(new System.Security.Claims.Claim(o.UserNameClaimType, (await um.GetUserNameAsync(user))!));
        id.AddClaim(new System.Security.Claims.Claim(o.SecurityStampClaimType, await um.GetSecurityStampAsync(user)));
        return new System.Security.Claims.ClaimsPrincipal(id);
    }
}
