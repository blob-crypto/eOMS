using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Models;

namespace OMS.Web.Data;

/// <summary>The stock store looks users up by NormalizedUserName/NormalizedEmail columns, which this schema does not have.
/// The User ID is the primary key (case-insensitive collation), so look up by that instead.</summary>
public class AppUserStore(AppDbContext context, IdentityErrorDescriber? describer = null)
    : UserStore<ApplicationUser, AppRole, AppDbContext>(context, describer)
{
    public override Task<ApplicationUser?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Users.FirstOrDefaultAsync(u => u.Id == normalizedUserName, cancellationToken);
    }

    public override Task<ApplicationUser?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail, cancellationToken);
    }
}
