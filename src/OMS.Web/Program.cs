using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Authorization;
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
builder.Services.AddScoped<PicklistService>();
builder.Services.AddScoped<OMS.Web.Services.Carriers.CarrierBookingService>();   // Manual SO (Select Carrier): SPX, SingPost, Parxl, Aramex bookings and AWBs
builder.Services.AddScoped<OMS.Web.Services.Import.ImportRunner>();   // shared Excel import flow (template, review, accept)
builder.Services.AddScoped<CompanyMasterStore>();   // tblCompanyMaster: master company and the app-wide currency
builder.Services.AddScoped<DraftOrderService>();
builder.Services.AddScoped<DraftPurchaseService>();
builder.Services.AddSingleton<OMS.Web.Services.Marketplace.ImportProgressStore>();   // what running imports are doing ("Processing" prompt)
builder.Services.AddScoped<OMS.Web.Services.Marketplace.ImportProgress>();
builder.Services.AddScoped<OMS.Web.Services.Lazada.LazadaClient>();   // Lazada Open Platform through the official LazopSdk; credentials from tblConfigLazada
builder.Services.AddScoped<OMS.Web.Services.Lazada.LazadaRts>();   // RTS (Portal) on SO Overview
builder.Services.AddScoped<OMS.Web.Services.Lazada.LazadaOrderImport>();
builder.Services.AddScoped<OMS.Web.Services.Shopee.ShopeeClient>();   // Shopee Open Platform v2; credentials from tblConfigShopee
builder.Services.AddScoped<OMS.Web.Services.Shopee.ShopeeOrderImport>();
builder.Services.AddScoped<OMS.Web.Services.Shopify.ShopifyClient>();   // Shopify Admin GraphQL API; credentials from tblConfigShopify
builder.Services.AddScoped<OMS.Web.Services.Shopify.ShopifyOrderImport>();
builder.Services.AddScoped<OMS.Web.Services.Marketplace.ZaloraImport>();   // credentials from tblConfigZalora
builder.Services.AddScoped<OMS.Web.Services.Marketplace.WooCommerceImport>();   // tblConfigWooCommerce
builder.Services.AddScoped<OMS.Web.Services.Marketplace.TikTokImport>();   // tblConfigTikTok
builder.Services.AddScoped<OMS.Web.Services.ItemPull.ItemPullService>();   // Web Stores → Pull: portal products into tblItemPortal
builder.Services.AddScoped<IAuthorizationHandler, AccessHandler>();
builder.Services.AddScoped<IDashboardService, SalesDashboardService>();

builder.Services.AddAuthorizationBuilder()
    .AddPolicy("SuperAdmin", p => p.AddRequirements(new AccessRequirement("SuperAdmin")))
    .AddPolicy("UserAdmin", p => p.AddRequirements(new AccessRequirement("UserAdmin")))
    .AddPolicy("Dashboard", p => p.AddRequirements(new AccessRequirement("Module", Modules.Dashboard)))
    .AddPolicy("Items", p => p.AddRequirements(new AccessRequirement("Module", Modules.Items)))
    .AddPolicy("ItemBundles", p => p.AddRequirements(new AccessRequirement("Module", Modules.ItemBundles)))
    .AddPolicy("ShipTo", p => p.AddRequirements(new AccessRequirement("Module", Modules.ShipTo)))
    .AddPolicy("Stores", p => p.AddRequirements(new AccessRequirement("Module", Modules.Stores)))
    .AddPolicy("Brands", p => p.AddRequirements(new AccessRequirement("Module", Modules.Brands)))
    .AddPolicy("WebStores", p => p.AddRequirements(new AccessRequirement("Module", Modules.WebStores)))
    .AddPolicy("WebStoreConfig", p => p.AddRequirements(new AccessRequirement("Module", Modules.WebStoreConfig)))
    .AddPolicy("Carriers", p => p.AddRequirements(new AccessRequirement("Module", Modules.Carriers)))
    .AddPolicy("LazadaApi", p => p.AddRequirements(new AccessRequirement("Module", Modules.LazadaApi)))
    .AddPolicy("ShopeeApi", p => p.AddRequirements(new AccessRequirement("Module", Modules.ShopeeApi)))
    .AddPolicy("ShopifyApi", p => p.AddRequirements(new AccessRequirement("Module", Modules.ShopifyApi)))
    .AddPolicy("ZaloraApi", p => p.AddRequirements(new AccessRequirement("Module", Modules.ZaloraApi)))
    .AddPolicy("TikTokApi", p => p.AddRequirements(new AccessRequirement("Module", Modules.TikTokApi)))
    .AddPolicy("Orders", p => p.AddRequirements(new AccessRequirement("Module", Modules.Orders)))
    .AddPolicy("OrdersView", p => p.AddRequirements(new AccessRequirement("Module", Modules.Orders, Modules.OrdersView, Modules.SOAdmin)))
    .AddPolicy("SOAdmin", p => p.AddRequirements(new AccessRequirement("Module", Modules.SOAdmin)))
    // A sales order's View page also opens from SO Overview.
    .AddPolicy("SalesOrderView", p => p.AddRequirements(new AccessRequirement("Module", Modules.Orders, Modules.OrdersView, Modules.SOOverview, Modules.SOAdmin)))
    .AddPolicy("SOOverview", p => p.AddRequirements(new AccessRequirement("Module", Modules.SOOverview)))
    .AddPolicy("SOOverviewRelease", p => p.AddRequirements(new AccessRequirement("Module", Modules.SOOverviewRelease)))
    .AddPolicy("SOOverviewScan", p => p.AddRequirements(new AccessRequirement("Module", Modules.SOOverviewScan)))
    .AddPolicy("SOOverviewMarketplaces", p => p.AddRequirements(new AccessRequirement("Module", Modules.SOOverviewMarketplaces)))
    .AddPolicy("DraftOrders", p => p.AddRequirements(new AccessRequirement("Module", Modules.DraftOrders)))
    .AddPolicy("PurchaseOrders", p => p.AddRequirements(new AccessRequirement("Module", Modules.PurchaseOrders)))
    .AddPolicy("DraftPurchaseOrders", p => p.AddRequirements(new AccessRequirement("Module", Modules.DraftPurchaseOrders)))
    .AddPolicy("CustomerReturns", p => p.AddRequirements(new AccessRequirement("Module", Modules.CustomerReturns)))
    .AddPolicy("ReturnToVendor", p => p.AddRequirements(new AccessRequirement("Module", Modules.ReturnToVendor)))
    .AddPolicy("Suppliers", p => p.AddRequirements(new AccessRequirement("Module", Modules.Suppliers)))
    .AddPolicy("ItemLedger", p => p.AddRequirements(new AccessRequirement("Module", Modules.ItemLedgerReport)))
    .AddPolicy("ItemLedgerInventory", p => p.AddRequirements(new AccessRequirement("Module", Modules.ItemLedgerInventoryReport)))
    .AddPolicy("SalesReport", p => p.AddRequirements(new AccessRequirement("Module", Modules.SalesReport)))
    .AddPolicy("InventoryReport", p => p.AddRequirements(new AccessRequirement("Module", Modules.InventoryReport)))
    .AddPolicy("Adjustments", p => p.AddRequirements(new AccessRequirement("Module", Modules.Adjustments)))
    .AddPolicy("ItemReclass", p => p.AddRequirements(new AccessRequirement("Module", Modules.ItemReclass)))
    .AddPolicy("Transfers", p => p.AddRequirements(new AccessRequirement("Module", Modules.Transfers)))
    .AddPolicy("Roles", p => p.AddRequirements(new AccessRequirement("GlobalModule", Modules.Roles)))
    .AddPolicy("Uom", p => p.AddRequirements(new AccessRequirement("GlobalModule", Modules.Uom)))
    .AddPolicy("Locations", p => p.AddRequirements(new AccessRequirement("GlobalModule", Modules.Locations)))
    .AddPolicy("Bins", p => p.AddRequirements(new AccessRequirement("GlobalModule", Modules.Bins)));

builder.Services.AddControllersWithViews(o =>
{
    // Every page needs a signed-in user unless its controller or action says [AllowAnonymous]; module policies sit on the controllers.
    o.Filters.Add(new AuthorizeFilter(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build()));
    // Razor Pages checked the antiforgery token on every POST by itself; MVC needs this filter for the same protection.
    o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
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
app.MapControllers();   // every controller uses attribute routes that keep the old page URLs
app.Run();
// LazopSdk (Lazada) starts a logger thread that never ends, which would keep the process alive after shutdown: exit explicitly.
Environment.Exit(0);
