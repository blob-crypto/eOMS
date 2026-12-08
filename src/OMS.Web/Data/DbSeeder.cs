using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Models;

namespace OMS.Web.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider sp, IConfiguration cfg, ILogger logger)
    {
        var db = sp.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();

        var um = sp.GetRequiredService<UserManager<ApplicationUser>>();
        if (await db.Users.AnyAsync(u => u.IsSuperAdmin)) return;

        var userId = cfg["Seed:AdminUserId"] ?? "admin";
        var pwd = cfg["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(pwd))
        {
            logger.LogWarning("No Super Admin exists. Set a password first:  dotnet user-secrets set \"Seed:AdminPassword\" \"<password>\"  (optional: Seed:AdminUserId, default admin), then restart.");
            return;
        }
        var admin = new ApplicationUser { UserName = userId, FullName = "System Administrator", IsSuperAdmin = true, RoleId = AppRole.SuperAdminRole, UpdatedBy = "system" };
        var res = await um.CreateAsync(admin, pwd);
        if (res.Succeeded) logger.LogInformation("Created Super Admin {UserId}", userId);
        else logger.LogError("Could not create Super Admin: {Errors}", string.Join("; ", res.Errors.Select(e => e.Description)));
    }
}
