# OMS – Order Management System (MVP)

ASP.NET Core Razor Pages (.NET 11), Bootstrap 5, EF Core, SQL Server Express (Windows Authentication).

## Run
```powershell
cd src\OMS.Web
dotnet user-secrets set "Seed:AdminPassword" "<choose a password>"   # only needed before first run
dotnet user-secrets set "Seed:AdminUserId" "admin"                      # optional (default: admin)
dotnet run --launch-profile https
```
Open https://localhost:7235. On first start the `OMS` database is created on `GRIG11\SQLEXPRESS` and the Super Admin is seeded.
To trust the dev certificate: `dotnet dev-certs https --trust`.

## Access model
- **Super Admin**: all companies, all modules, Companies + Users screens.
- **Company Admin** (flag per user/company): manages users of their own companies only; can grant only companies they administer and roles whose modules they hold themselves.
- **Roles** (Admin > Roles, Super Admin only) bundle modules. Users are assigned roles, and a role applies in every company the user can access. Companies are a per-user list. Users switch company after login via the top bar.

## Notes
- Dashboard currently returns zeros (`PlaceholderDashboardService`); replace with real order queries when Orders exist.
- Charts are small built-in SVG (no external libraries).
