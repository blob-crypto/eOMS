using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Security;
using OMS.Web.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Default"),
        s => s.MigrationsHistoryTable("tblEFMigrationsHistory")));

builder.Services.AddIdentity<ApplicationUser, AppRole>(o =>
{
    o.Password.RequiredLength = 8;
    o.Password.RequireNonAlphanumeric = false;
    o.User.RequireUniqueEmail = false;
}).AddEntityFrameworkStores<AppDbContext>()
  .AddUserStore<AppUserStore>()
  // Only the data-protection token provider (used for admin password resets); no email/phone/authenticator (2FA) providers.
  .AddTokenProvider<Microsoft.AspNetCore.Identity.DataProtectorTokenProvider<ApplicationUser>>(TokenOptions.DefaultProvider);

builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Account/Login";
    o.AccessDeniedPath = "/Account/AccessDenied";
    o.Cookie.HttpOnly = true;
    o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.ExpireTimeSpan = TimeSpan.FromHours(8);
    o.SlidingExpiration = true;
});

builder.Services.AddScoped<IUserClaimsPrincipalFactory<ApplicationUser>, MinimalClaimsFactory>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<CurrentUserContext>();
builder.Services.AddScoped<UomService>();
builder.Services.AddSingleton<ImageStore>();
builder.Services.AddSingleton<DraftStore>();
builder.Services.AddScoped<InventoryService>();
builder.Services.AddScoped<DraftOrderService>();
builder.Services.AddScoped<DraftPurchaseService>();
builder.Services.AddScoped<IAuthorizationHandler, AccessHandler>();
builder.Services.AddSingleton<IDashboardService, PlaceholderDashboardService>();

builder.Services.AddAuthorizationBuilder()
    .AddPolicy("SuperAdmin", p => p.AddRequirements(new AccessRequirement("SuperAdmin")))
    .AddPolicy("UserAdmin", p => p.AddRequirements(new AccessRequirement("UserAdmin")))
    .AddPolicy("Dashboard", p => p.AddRequirements(new AccessRequirement("Module", Modules.Dashboard)))
    .AddPolicy("Items", p => p.AddRequirements(new AccessRequirement("Module", Modules.Items)))
    .AddPolicy("ShipTo", p => p.AddRequirements(new AccessRequirement("Module", Modules.ShipTo)))
    .AddPolicy("Stores", p => p.AddRequirements(new AccessRequirement("Module", Modules.Stores)))
    .AddPolicy("WebStores", p => p.AddRequirements(new AccessRequirement("Module", Modules.WebStores)))
    .AddPolicy("Orders", p => p.AddRequirements(new AccessRequirement("Module", Modules.Orders)))
    .AddPolicy("DraftOrders", p => p.AddRequirements(new AccessRequirement("Module", Modules.DraftOrders)))
    .AddPolicy("PurchaseOrders", p => p.AddRequirements(new AccessRequirement("Module", Modules.PurchaseOrders)))
    .AddPolicy("DraftPurchaseOrders", p => p.AddRequirements(new AccessRequirement("Module", Modules.DraftPurchaseOrders)))
    .AddPolicy("Suppliers", p => p.AddRequirements(new AccessRequirement("Module", Modules.Suppliers)))
    .AddPolicy("Adjustments", p => p.AddRequirements(new AccessRequirement("Module", Modules.Adjustments)))
    .AddPolicy("Transfers", p => p.AddRequirements(new AccessRequirement("Module", Modules.Transfers)))
    .AddPolicy("Roles", p => p.AddRequirements(new AccessRequirement("GlobalModule", Modules.Roles)))
    .AddPolicy("Uom", p => p.AddRequirements(new AccessRequirement("GlobalModule", Modules.Uom)))
    .AddPolicy("Locations", p => p.AddRequirements(new AccessRequirement("GlobalModule", Modules.Locations)))
    .AddPolicy("Bins", p => p.AddRequirements(new AccessRequirement("GlobalModule", Modules.Bins)));

builder.Services.AddRazorPages(o =>
{
    o.Conventions.AuthorizeFolder("/");
    o.Conventions.AllowAnonymousToPage("/Account/Login");
    o.Conventions.AllowAnonymousToPage("/Account/AccessDenied");
    o.Conventions.AllowAnonymousToPage("/Error");
    o.Conventions.AuthorizePage("/Index", "Dashboard");
    o.Conventions.AuthorizeFolder("/Admin/Companies", "SuperAdmin");
    o.Conventions.AuthorizeFolder("/Admin/Roles", "Roles");
    o.Conventions.AuthorizeFolder("/Admin/Uom", "Uom");
    o.Conventions.AuthorizeFolder("/Admin/Locations", "Locations");
    o.Conventions.AuthorizeFolder("/Admin/Bins", "Bins");
    o.Conventions.AuthorizeFolder("/Items", "Items");
    o.Conventions.AuthorizeFolder("/ShipTo", "ShipTo");
    o.Conventions.AuthorizeFolder("/Stores", "Stores");
    o.Conventions.AuthorizeFolder("/WebStores", "WebStores");
    o.Conventions.AuthorizeFolder("/Adjustments", "Adjustments");
    o.Conventions.AuthorizeFolder("/Transfers", "Transfers");
    o.Conventions.AuthorizeFolder("/SalesOrders", "Orders");
    o.Conventions.AuthorizeFolder("/DraftOrders", "DraftOrders");
    o.Conventions.AuthorizeFolder("/SOOverview", "Orders");
    o.Conventions.AuthorizeFolder("/PurchaseOrders", "PurchaseOrders");
    o.Conventions.AuthorizeFolder("/DraftPurchaseOrders", "DraftPurchaseOrders");
    o.Conventions.AuthorizeFolder("/Suppliers", "Suppliers");
    o.Conventions.AuthorizeFolder("/Admin/Users", "UserAdmin");
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    await DbSeeder.SeedAsync(scope.ServiceProvider, app.Configuration, app.Logger);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.Use(async (ctx, next) =>
{
    var h = ctx.Response.Headers;
    h["X-Content-Type-Options"] = "nosniff";
    h["X-Frame-Options"] = "DENY";
    h["Referrer-Policy"] = "same-origin";
    h["Content-Security-Policy"] = "default-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; frame-ancestors 'none'; form-action 'self'";
    await next();
});

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();

// Sign out users who were deactivated while logged in.
app.Use(async (ctx, next) =>
{
    if (ctx.User.Identity?.IsAuthenticated == true)
    {
        var cu = await ctx.RequestServices.GetRequiredService<CurrentUserContext>().LoadAsync();
        if (!cu.IsAuthenticated)
        {
            await ctx.RequestServices.GetRequiredService<SignInManager<ApplicationUser>>().SignOutAsync();
            ctx.Response.Redirect("/Account/Login");
            return;
        }
    }
    await next();
});

app.UseAuthorization();
app.MapRazorPages();
app.Run();
