# OMS – Order Management System: MVP Implementation Plan

Status: **DRAFT – awaiting approval. No code has been written.**

## 1. Decisions (from your answers)

| Topic | Decision |
|---|---|
| Framework | ASP.NET Core Razor Pages, C#, **.NET 11** (SDK 11.0.100 already installed) |
| UI | Bootstrap 5 (local files via LibMan/wwwroot, no CDN dependency), Bootstrap Icons, Chart.js (all free, MIT) |
| Database | MSSQL Express, `GRIG11\SQLEXPRESS`, DB name `OMS`, **Windows Authentication** (`Trusted_Connection=True`) running as `GRIG11\paul7`. No password is stored anywhere. |
| Auth | ASP.NET Core Identity (cookie auth, hashed passwords, lockout) |
| Data access | EF Core (SQL Server provider) code-first with migrations. DB is created automatically by `Database.Migrate()` on startup. |
| Permissions | **Global modules + per-user company list** (a user has one set of modules that applies to every company they can access). |
| Admin roles | **Super Admin** (everything) and **Company Admin** (flag per user-company link; manages users within that company only). |
| Dashboard | Total sales, order count, date-range filter, daily sales trend chart, sales-by-channel. Initially **placeholder zeros** (see Section 8). |

Connection string:
`Server=GRIG11\SQLEXPRESS;Database=OMS;Trusted_Connection=True;TrustServerCertificate=True;`

## 2. Solution structure

Single project (keeps it simple and self-contained):

```
C:\Claude\OMS\
  PLAN.md
  OMS.sln
  src\OMS.Web\
    Program.cs
    appsettings.json
    Data\            AppDbContext, Migrations, DbSeeder
    Models\          entities (see Section 3)
    Services\        CurrentCompanyService, DashboardService (stub), AccessService
    Security\        Authorization handlers/policies, claims factory
    Pages\
      Account\       Login, Logout, AccessDenied, ChangePassword
      Admin\Companies\   Index, Create, Edit
      Admin\Users\       Index, Create, Edit (company + module access)
      Index.cshtml       Dashboard
      Shared\_Layout, _LoginLayout, _CompanySwitcher partial
    wwwroot\lib\     bootstrap, bootstrap-icons, chart.js
```

## 3. Data model

Identity tables (`AspNetUsers`, `AspNetRoles`, ...) plus:

- **ApplicationUser** (extends `IdentityUser`): `FullName`, `IsActive`, `IsSuperAdmin`, `LastSelectedCompanyId?`, `CreatedAt`.
- **Company**: `Id`, `Code` (unique), `Name`, `Email`, `Phone`, `Address`, `Currency` (default e.g. PHP/SGD/MYR – configurable), `IsActive`, `CreatedAt`.
- **UserCompany** (user ↔ company link): `UserId`, `CompanyId`, `IsCompanyAdmin`. Composite key.
- **Module** (lookup, seeded): `Id`, `Key`, `Name`.
  Seeded keys: `Dashboard`, `Orders`, `Picklists`, `Shipping` (AWB), `Marketplaces`, `Companies` (admin), `Users` (admin). Only `Dashboard` + admin screens are functional in the MVP; the rest are listed so access can already be granted and menu items appear disabled/“coming soon”.
- **UserModule**: `UserId`, `ModuleId`. Composite key.

Not in MVP: Orders/OrderLines tables, marketplace connections (Lazada/Shopee/Shopify), picklists, AWB. Designed so `Orders` can be added later keyed by `CompanyId`.

## 4. Security & multi-company behaviour

1. **Login only** – no public registration; accounts are created by admins.
2. After login, user lands on the dashboard of their **last-used company** (or the first they can access). If they have no active company, they see a “no access” page.
3. **Company switcher** in the top navbar (dropdown listing only companies the user has access to). Selection is stored in `LastSelectedCompanyId` and a `company_id` claim/session value; the switcher is not shown on the login page.
4. **Every query is company-scoped** server-side via `CurrentCompanyService`; the selected company is re-validated against `UserCompany` on each request (never trust the posted ID).
5. Authorization policies:
   - `SuperAdmin` – manage everything.
   - `CompanyAdmin` – `IsCompanyAdmin` in the *currently selected* company.
   - `Module:<Key>` – user has that module (Super Admin implicitly has all).
6. **Company Admin limits**: can only see/edit users linked to companies they administer; can only grant companies they administer and modules they themselves hold; cannot create Super Admins; cannot edit the Companies screen (Super Admin only).
7. Safeguards: cannot deactivate/delete the last Super Admin; deactivating a user blocks login; account lockout after 5 failed attempts; anti-forgery tokens on all forms; HTTPS + secure cookies; security headers.
8. **First Super Admin**: seeded on first run from `dotnet user-secrets` (`Seed:AdminEmail`, `Seed:AdminPassword`) – no password hard-coded in source or committed config. If not set, the app prints how to set it.

## 5. Screens

1. **Login** – centered card, email + password, remember me, error/lockout messages, branded OMS look.
2. **Companies maintenance** (Super Admin) – searchable/paged list, Create/Edit, activate/deactivate (soft; no hard delete once users are linked), unique code validation.
3. **Users maintenance** (Super Admin; Company Admin scoped) – list with filters (company, active), Create/Edit with:
   - profile (name, email, active), password set / reset,
   - **Company access** checklist (+ “Company Admin” toggle per company),
   - **Module access** checklist (global),
   - Super Admin toggle (Super Admin only).
4. **Dashboard** (selected company) – KPI cards (Total Sales, Orders, Avg Order Value), date-range filter (Today / 7d / 30d / This month / Custom), daily sales chart, sales-by-channel chart (Manual, Lazada, Shopee, Shopify).
5. **Layout** – left sidebar (modules the user holds), top bar (company switcher, user menu with change password/logout), responsive, consistent Bootstrap 5 styling.

## 6. Implementation steps

1. **Scaffold** – `dotnet new sln`, `dotnet new webapp` (Razor Pages, .NET 11) in `src\OMS.Web`; add packages `Microsoft.EntityFrameworkCore.SqlServer`, `Microsoft.AspNetCore.Identity.EntityFrameworkCore`, `Microsoft.EntityFrameworkCore.Design`; install `dotnet-ef` tool. Add `.gitignore`.
2. **Frontend assets** – vendor Bootstrap 5, Bootstrap Icons, Chart.js into `wwwroot\lib`; build `_Layout`, `_LoginLayout`, site CSS theme.
3. **Data layer** – entities, `AppDbContext`, Fluent configuration (indexes, unique `Company.Code`, composite keys), connection string, initial migration, `Database.Migrate()` + seeder for modules and first Super Admin. Verify DB `OMS` is created on `GRIG11\SQLEXPRESS`.
4. **Authentication** – Identity configuration (password rules, lockout, cookie paths), Login/Logout/AccessDenied/ChangePassword pages, `IsActive` check.
5. **Company context** – claims factory, `CurrentCompanyService`, switcher partial + POST handler, no-access page.
6. **Authorization** – policies and handlers (SuperAdmin, CompanyAdmin, Module), apply `[Authorize]` conventions to folders; sidebar built from the user's modules.
7. **Companies maintenance** – list/search/paging, create/edit, activate/deactivate.
8. **Users maintenance** – list/filter, create/edit, password reset, company & module assignment, scoping rules for Company Admins, last-Super-Admin guard.
9. **Dashboard** – `IDashboardService` returning zeroed data (correct shape: totals, daily series, channel series), page + date-range filter + Chart.js charts rendering empty/zero state gracefully.
10. **Polish & hardening** – validation messages, toasts, empty states, error page, security headers, responsive checks.
11. **Verification** – run the app locally and test in the browser: login/lockout, switching companies, a user with 2 companies, a user with 1, Company Admin restrictions, deactivated user/company, direct-URL access to forbidden pages. Add a small xUnit project for the authorization/scoping rules (free).
12. **Docs** – `README.md` with run instructions (`dotnet run`, user-secrets setup, how to reset DB).

## 7. Out of scope for the MVP (planned for later phases)

Manual order entry; Lazada/Shopee/Shopify import and status sync; picklist generation; AWB/label printing; audit log; email password reset; two-factor auth.

## 8. Points to confirm

1. **Dashboard placeholder zeros**: you chose zeros, but a trend chart and channel breakdown will be empty. The charts will render a clean “no data yet” state. If you would prefer, I can add a minimal `Orders` table with demo seed data so the dashboard is visibly working — say the word; otherwise I proceed with zeros.
2. **Company Admin vs “global modules”**: because modules are global per user, a Company Admin of Company A who also belongs to Company B only manages users in A, and can only grant modules they hold themselves. Please confirm this is acceptable.
3. **.NET 11** is very new; if any package is unavailable for it I will tell you before falling back to .NET 10 (which would require installing that SDK).
4. **Currency**: assumed per-company field with a single default; tell me your default currency.
5. **Super Admin account**: provide the email you want for the first Super Admin (the password is set via user-secrets, not stored in the repo).

## 9. Approval

Reply “approved” (with answers to Section 8, or “use your defaults”) and I will start at step 1.
