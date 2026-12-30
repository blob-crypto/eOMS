using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using OMS.Web.Models;

namespace OMS.Web.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<ApplicationUser, AppRole, string>(options)
{
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<UserCompany> UserCompanies => Set<UserCompany>();
    public DbSet<Module> Modules => Set<Module>();
    public DbSet<RoleModule> RoleModules => Set<RoleModule>();
    public DbSet<Item> Items => Set<Item>();
    public DbSet<ShipTo> ShipTos => Set<ShipTo>();
    public DbSet<CompanyStore> CompanyStores => Set<CompanyStore>();
    public DbSet<CompanyWebStore> CompanyWebStores => Set<CompanyWebStore>();
    public DbSet<BrandInfo> Brands => Set<BrandInfo>();
    public DbSet<RemainingQuantity> RemainingQuantities => Set<RemainingQuantity>();
    public DbSet<ReservedQuantity> ReservedQuantities => Set<ReservedQuantity>();
    public DbSet<IssuedQuantity> IssuedQuantities => Set<IssuedQuantity>();
    public DbSet<SalesHeader> SalesHeaders => Set<SalesHeader>();
    public DbSet<ItemLedger> ItemLedgers => Set<ItemLedger>();
    public DbSet<ItemBundle> ItemBundles => Set<ItemBundle>();
    public DbSet<SalesLine> SalesLines => Set<SalesLine>();
    public DbSet<SalesHeaderDraft> SalesHeaderDrafts => Set<SalesHeaderDraft>();
    public DbSet<SalesLineDraft> SalesLineDrafts => Set<SalesLineDraft>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<PurchaseHeader> PurchaseHeaders => Set<PurchaseHeader>();
    public DbSet<PurchaseLine> PurchaseLines => Set<PurchaseLine>();
    public DbSet<PurchaseHeaderDraft> PurchaseHeaderDrafts => Set<PurchaseHeaderDraft>();
    public DbSet<PurchaseLineDraft> PurchaseLineDrafts => Set<PurchaseLineDraft>();
    public DbSet<RtvHeader> RtvHeaders => Set<RtvHeader>();
    public DbSet<RtvLine> RtvLines => Set<RtvLine>();
    public DbSet<RmaHeader> RmaHeaders => Set<RmaHeader>();
    public DbSet<RmaLine> RmaLines => Set<RmaLine>();
    public DbSet<UnitOfMeasure> Uoms => Set<UnitOfMeasure>();
    public DbSet<CountryInfo> Countries => Set<CountryInfo>();
    public DbSet<ItemUom> ItemUoms => Set<ItemUom>();
    public DbSet<Location> Locations => Set<Location>();
    public DbSet<LocationBin> LocationBins => Set<LocationBin>();
    public DbSet<LocationStore> LocationStores => Set<LocationStore>();

    // Dates are stored as datetime, not the provider's datetime2 (user rule, 2026-12-30).
    protected override void ConfigureConventions(ModelConfigurationBuilder c) => c.Properties<DateTime>().HaveColumnType("datetime");

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        // All tables share the "tbl" prefix.
        foreach (var e in b.Model.GetEntityTypes())
            if (e.GetTableName() is { } t) e.SetTableName("tbl" + t);

        // Table names are singular nouns. (The loop above gives DbSet-style plurals; override them here.)
        b.Entity<Company>().ToTable("tblCompany");
        b.Entity<UserCompany>().ToTable("tblUserCompany");
        b.Entity<Module>().ToTable("tblModule");
        b.Entity<RoleModule>().ToTable("tblRoleModule");
        b.Entity<Item>().ToTable("tblItem");
        b.Entity<ShipTo>().ToTable("tblCompanyShipTo");
        b.Entity<CompanyStore>().ToTable("tblCompanyStore").HasKey(s => s.StoreId);
        b.Entity<CompanyWebStore>().ToTable("tblCompanyWebStore").HasKey(s => s.WebStoreId);
        b.Entity<BrandInfo>().ToTable("tblBrand").HasKey(x => new { x.CompanyId, x.Brand });
        // The user's own table; HostURL is nchar(10) there.
        b.Entity<RemainingQuantity>().ToTable("tblQuantityRemaining").HasKey(x => new { x.CompanyId, x.ItemNo, x.LocationId, x.BinCode, x.LotNo, x.CustomerLotRef });
        b.Entity<ReservedQuantity>().ToTable("tblQuantityReserved").HasKey(x => x.ReservedId);
        b.Entity<ReservedQuantity>().HasIndex(x => new { x.CompanyId, x.DocumentNo });
        b.Entity<IssuedQuantity>().ToTable("tblQuantityIssued").HasKey(x => x.ReservedId);
        b.Entity<IssuedQuantity>().Property(x => x.ReservedId).ValueGeneratedNever();   // copied from tblQuantityReserved
        b.Entity<IssuedQuantity>().HasIndex(x => new { x.CompanyId, x.DocumentNo });
        b.Entity<ItemLedger>().ToTable("tblItemLedger").HasKey(x => x.LedgerId);
        b.Entity<SalesHeader>().ToTable("tblSalesHeader").HasKey(x => x.DocumentNo);   // one number sequence for all companies
        b.Entity<SalesHeader>().HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<SalesHeader>().HasOne<CompanyWebStore>().WithMany().HasForeignKey(x => x.WebStoreId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<SalesHeader>().Property(x => x.Status).IsConcurrencyToken();
        b.Entity<SalesLine>().ToTable("tblSalesLine").HasKey(x => new { x.CompanyId, x.DocumentNo, x.DocumentLineNo });
        b.Entity<SalesLine>().HasOne(x => x.Header).WithMany(h => h.Lines).HasForeignKey(x => x.DocumentNo).OnDelete(DeleteBehavior.Cascade);
        b.Entity<SalesLine>().HasOne<Item>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ItemNo }).OnDelete(DeleteBehavior.Restrict);
        b.Entity<SalesHeaderDraft>().ToTable("tblSalesHeaderDraft").HasKey(x => x.DocumentNo);   // one number sequence for all companies
        b.Entity<SalesHeaderDraft>().HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<SalesHeaderDraft>().HasOne<CompanyWebStore>().WithMany().HasForeignKey(x => x.WebStoreId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<SalesHeaderDraft>().Property(x => x.Status).IsConcurrencyToken();
        b.Entity<SalesLineDraft>().ToTable("tblSalesLineDraft").HasKey(x => new { x.CompanyId, x.DocumentNo, x.DocumentLineNo });
        b.Entity<SalesLineDraft>().HasOne(x => x.Header).WithMany(h => h.Lines).HasForeignKey(x => x.DocumentNo).OnDelete(DeleteBehavior.Cascade);
        // No link from draft lines to tblItem: a draft line may name a bundle, which need not be an item.
        b.Entity<Supplier>().ToTable("tblCompanySupplier").HasKey(x => new { x.CompanyId, x.SupplierId });
        b.Entity<Supplier>().HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<PurchaseHeader>().ToTable("tblPurchaseHeader").HasKey(x => x.DocumentNo);   // one number sequence for all companies
        b.Entity<PurchaseHeader>().HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<PurchaseHeader>().Property(x => x.Status).IsConcurrencyToken();
        b.Entity<PurchaseLine>().ToTable("tblPurchaseLine").HasKey(x => new { x.CompanyId, x.DocumentNo, x.DocumentLineNo });
        b.Entity<PurchaseLine>().HasOne(x => x.Header).WithMany(h => h.Lines).HasForeignKey(x => x.DocumentNo).OnDelete(DeleteBehavior.Cascade);
        b.Entity<PurchaseLine>().HasOne<Item>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ItemNo }).OnDelete(DeleteBehavior.Restrict);
        b.Entity<PurchaseHeaderDraft>().ToTable("tblPurchaseHeaderDraft").HasKey(x => x.DocumentNo);   // one number sequence for all companies
        b.Entity<PurchaseHeaderDraft>().HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<PurchaseHeaderDraft>().Property(x => x.Status).IsConcurrencyToken();
        b.Entity<PurchaseLineDraft>().ToTable("tblPurchaseLineDraft").HasKey(x => new { x.CompanyId, x.DocumentNo, x.DocumentLineNo });
        b.Entity<PurchaseLineDraft>().HasOne(x => x.Header).WithMany(h => h.Lines).HasForeignKey(x => x.DocumentNo).OnDelete(DeleteBehavior.Cascade);
        b.Entity<PurchaseLineDraft>().HasOne<Item>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ItemNo }).OnDelete(DeleteBehavior.Restrict);
        b.Entity<RtvHeader>().ToTable("tblRTVHeader").HasKey(x => x.DocumentNo);   // one number sequence for all companies
        b.Entity<RtvHeader>().HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<RtvHeader>().Property(x => x.Status).IsConcurrencyToken();
        b.Entity<RtvLine>().ToTable("tblRTVLine").HasKey(x => new { x.CompanyId, x.DocumentNo, x.DocumentLineNo });
        b.Entity<RtvLine>().HasOne(x => x.Header).WithMany(h => h.Lines).HasForeignKey(x => x.DocumentNo).OnDelete(DeleteBehavior.Cascade);
        b.Entity<RtvLine>().HasOne<Item>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ItemNo }).OnDelete(DeleteBehavior.Restrict);
        b.Entity<RmaHeader>().ToTable("tblRMAHeader").HasKey(x => x.DocumentNo);
        b.Entity<RmaHeader>().HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<RmaHeader>().Property(x => x.Status).IsConcurrencyToken();
        b.Entity<RmaHeader>().HasIndex(x => new { x.CompanyId, x.SalesDocumentNo });
        b.Entity<RmaLine>().ToTable("tblRMALine").HasKey(x => new { x.CompanyId, x.DocumentNo, x.DocumentLineNo });
        b.Entity<RmaLine>().HasOne(x => x.Header).WithMany(h => h.Lines).HasForeignKey(x => x.DocumentNo).OnDelete(DeleteBehavior.Cascade);
        b.Entity<RmaLine>().HasOne<Item>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ItemNo }).OnDelete(DeleteBehavior.Restrict);
        // Friendlier names for the Identity tables.
        b.Entity<ApplicationUser>().ToTable("tblUser");
        b.Entity<AppRole>().ToTable("tblRole");
        b.Entity<IdentityUserLogin<string>>().ToTable("tblUserLogin");
        b.Entity<IdentityUserToken<string>>().ToTable("tblUserToken");
        b.Entity<AppRole>(e =>
        {
            e.Ignore(r => r.Name);   // same value as Id
            e.Ignore(r => r.NormalizedName);
            e.Ignore(r => r.ConcurrencyStamp);
            e.Property(r => r.Id).HasColumnName("RoleId").HasMaxLength(100);
        });
        b.Entity<ApplicationUser>(e =>
        {
            e.Ignore(u => u.UserName);   // same value as Id
            // Not stored: lookups use the UserId key; no email/phone confirmation, 2FA, lockout or concurrency stamp.
            e.Ignore(u => u.NormalizedUserName); e.Ignore(u => u.NormalizedEmail);
            e.Ignore(u => u.EmailConfirmed); e.Ignore(u => u.PhoneNumberConfirmed);
            e.Ignore(u => u.ConcurrencyStamp); e.Ignore(u => u.TwoFactorEnabled);
            e.Ignore(u => u.LockoutEnd); e.Ignore(u => u.LockoutEnabled); e.Ignore(u => u.AccessFailedCount);
            e.Property(u => u.Id).HasColumnName("UserId").HasMaxLength(50);
        });
        // A user has one role (tblUser.RoleId); the many-to-many user-roles table is not used.
        b.Ignore<IdentityUserRole<string>>();
        b.Entity<ApplicationUser>().HasOne(u => u.Role).WithMany().HasForeignKey(u => u.RoleId).OnDelete(DeleteBehavior.Restrict);
        // Claims tables are not used.
        b.Ignore<IdentityUserClaim<string>>();
        b.Ignore<IdentityRoleClaim<string>>();
        // "Address1, Address2, City, State, <Country PostalCode>" with empty parts skipped.
        b.Entity<Company>().Property(c => c.FullAddress).HasComputedColumnSql(
            "ISNULL(CAST(CONCAT_WS(', ', NULLIF(Address1, ''), NULLIF(Address2, ''), NULLIF(City, ''), NULLIF(State, ''), NULLIF(CONCAT_WS(' ', NULLIF(Country, ''), NULLIF(PostalCode, '')), '')) AS nvarchar(500)), N'')").HasMaxLength(500);
        b.Entity<UserCompany>().HasKey(x => new { x.UserId, x.CompanyId });
        b.Entity<UserCompany>().HasOne(x => x.User).WithMany(u => u.Companies).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<UserCompany>().HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<RoleModule>().HasKey(x => new { x.RoleId, x.ModuleId });
        b.Entity<RoleModule>().HasOne(x => x.Role).WithMany(r => r.Modules).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<RoleModule>().HasOne(x => x.Module).WithMany().HasForeignKey(x => x.ModuleId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<Item>().HasKey(i => new { i.CompanyId, i.ItemNo });
        b.Entity<Item>().HasOne(i => i.Company).WithMany().HasForeignKey(i => i.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ShipTo>().HasKey(s => new { s.CompanyId, s.ShipToId });
        b.Entity<ShipTo>().HasOne(s => s.Company).WithMany().HasForeignKey(s => s.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<CountryInfo>().ToTable("tblCountry").HasKey(c => new { c.Country, c.CountryCode });
        b.Entity<CountryInfo>().HasIndex(c => c.CountryCode).IsUnique();
        // A barcode identifies one item per company; blank (legacy) barcodes are not constrained.
        b.Entity<Item>().HasIndex(i => new { i.CompanyId, i.Barcode }).IsUnique().HasFilter("[Barcode] <> N''");
        b.Entity<Location>().ToTable("tblLocation").HasKey(l => l.LocationId);
        b.Entity<LocationBin>().ToTable("tblLocationBin").HasKey(x => new { x.LocationId, x.BinCode });
        b.Entity<LocationBin>().HasOne<Location>().WithMany(l => l.Bins).HasForeignKey(x => x.LocationId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<LocationStore>().ToTable("tblLocationStore").HasKey(x => new { x.LocationId, x.StoreId });
        b.Entity<LocationStore>().HasOne<Location>().WithMany().HasForeignKey(x => x.LocationId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<LocationStore>().HasOne<CompanyStore>().WithMany().HasForeignKey(x => x.StoreId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<ItemBundle>().ToTable("tblItemBundle").HasKey(x => new { x.StoreId, x.WebStoreId, x.BundleItemNo, x.ItemNo }).HasName("PK_tblItemBundle_1");
        b.Entity<ItemUom>().ToTable("tblItemUOM").HasKey(x => new { x.CompanyId, x.ItemNo, x.UOM });
        b.Entity<ItemUom>().HasOne<Item>().WithMany(i => i.Conversions).HasForeignKey(x => new { x.CompanyId, x.ItemNo }).OnDelete(DeleteBehavior.Cascade);
        b.Entity<ItemUom>().HasOne<UnitOfMeasure>().WithMany().HasForeignKey(x => x.UOM).OnDelete(DeleteBehavior.Restrict);
        b.Entity<UnitOfMeasure>().ToTable("tblUOM").HasKey(u => u.UOM);
        b.Entity<Item>().HasOne<UnitOfMeasure>().WithMany().HasForeignKey(i => i.UOM).OnDelete(DeleteBehavior.Restrict);
        var uomSeed = new DateTime(2026, 1, 1);
        UnitOfMeasure U(string code, string desc) => new() { UOM = code, Description = desc, UpdatedOn = uomSeed, UpdatedBy = "system" };
        b.Entity<UnitOfMeasure>().HasData(
            U("PCS", "Piece"), U("DOZ", "Dozen"),
            U("KG", "Kilogram"), U("G", "Gram"), U("LB", "Pound"),
            U("L", "Litre"), U("ML", "Millilitre"),
            U("M", "Metre"), U("CM", "Centimetre"));
        b.Entity<Module>().HasData(
            new Module { ModuleId = "DSH001", ModuleGroup = "Dashboard", Name = "Dashboard", IsAvailable = true },
            new Module { ModuleId = "ORD001", ModuleGroup = "Outgoing", Name = "Sales Orders", IsAvailable = true },
            new Module { ModuleId = "ORD002", ModuleGroup = "Outgoing", Name = "Sales Orders (view only)", IsAvailable = true },
            new Module { ModuleId = "SOV001", ModuleGroup = "Outgoing", Name = "SO Overview", IsAvailable = true },
            new Module { ModuleId = "SOV002", ModuleGroup = "Outgoing", Name = "SO Overview - Release", IsAvailable = true },
            new Module { ModuleId = "SOV003", ModuleGroup = "Outgoing", Name = "SO Overview - Re-Open", IsAvailable = true },
            new Module { ModuleId = "SOV004", ModuleGroup = "Outgoing", Name = "SO Overview - Scan", IsAvailable = true },
            new Module { ModuleId = "SOV005", ModuleGroup = "Outgoing", Name = "SO Overview - Portals", IsAvailable = true },
            new Module { ModuleId = "DSO001", ModuleGroup = "Outgoing", Name = "Draft Sales Orders", IsAvailable = true },
            new Module { ModuleId = "PCK001", ModuleGroup = "Outgoing", Name = "Picklists" },
            new Module { ModuleId = "SHP001", ModuleGroup = "Outgoing", Name = "Shipping (AWB)" },
            new Module { ModuleId = "MKT001", ModuleGroup = "Outgoing", Name = "Portals" },
            new Module { ModuleId = "CMP001", ModuleGroup = "Admin", Name = "Companies", IsAdmin = true, IsAvailable = true },
            new Module { ModuleId = "ITM001", ModuleGroup = "Inventory", Name = "Items", IsAvailable = true },
            new Module { ModuleId = "BDL001", ModuleGroup = "Inventory", Name = "Item Bundles", IsAvailable = true },
            new Module { ModuleId = "SHT001", ModuleGroup = "Setup", Name = "Ship-To", IsAvailable = true },
            new Module { ModuleId = "STR001", ModuleGroup = "Setup", Name = "Stores", IsAvailable = true },
            new Module { ModuleId = "WST001", ModuleGroup = "Setup", Name = "Web Stores", IsAvailable = true },
            new Module { ModuleId = "WSC001", ModuleGroup = "Setup", Name = "Web Store Config", IsAvailable = true },
            new Module { ModuleId = "CAR001", ModuleGroup = "Setup", Name = "Carriers", IsAvailable = true },
            new Module { ModuleId = "LZA001", ModuleGroup = "API", Name = "Lazada API", IsAvailable = true },
            new Module { ModuleId = "SPA001", ModuleGroup = "API", Name = "Shopee API", IsAvailable = true },
            new Module { ModuleId = "SFY001", ModuleGroup = "API", Name = "Shopify API", IsAvailable = true },
            new Module { ModuleId = "ZLA001", ModuleGroup = "API", Name = "Zalora API", IsAvailable = true },
            new Module { ModuleId = "TTK001", ModuleGroup = "API", Name = "TikTok API", IsAvailable = true },
            new Module { ModuleId = "BRD001", ModuleGroup = "Setup", Name = "Brands", IsAvailable = true },
            new Module { ModuleId = "ADJ001", ModuleGroup = "Warehouse", Name = "Inventory Adjustments", IsAvailable = true },
            new Module { ModuleId = "TRF001", ModuleGroup = "Warehouse", Name = "Inventory Transfers", IsAvailable = true },
            new Module { ModuleId = "RCL001", ModuleGroup = "Warehouse", Name = "Item Reclass", IsAvailable = true },
            new Module { ModuleId = "ROL001", ModuleGroup = "Admin", Name = "Roles", IsAvailable = true },
            new Module { ModuleId = "UOM001", ModuleGroup = "Admin", Name = "Units of measure", IsAvailable = true },
            new Module { ModuleId = "LOC001", ModuleGroup = "Admin", Name = "Locations", IsAvailable = true },
            new Module { ModuleId = "BIN001", ModuleGroup = "Admin", Name = "Bins", IsAvailable = true },
            new Module { ModuleId = "USR001", ModuleGroup = "Admin", Name = "Users", IsAdmin = true, IsAvailable = true },
            new Module { ModuleId = "DPO001", ModuleGroup = "Incoming", Name = "Draft Purchase Orders", IsAvailable = true },
            new Module { ModuleId = "PUR001", ModuleGroup = "Incoming", Name = "Purchase Orders", IsAvailable = true },
            new Module { ModuleId = "SUP001", ModuleGroup = "Setup", Name = "Suppliers", IsAvailable = true },
            new Module { ModuleId = "RPT001", ModuleGroup = "Reports", Name = "Item Ledger", IsAvailable = true },
            new Module { ModuleId = "RPT002", ModuleGroup = "Reports", Name = "Item Ledger Inventory", IsAvailable = true },
            new Module { ModuleId = "RPT003", ModuleGroup = "Reports", Name = "Sales Report", IsAvailable = true },
            new Module { ModuleId = "RPT004", ModuleGroup = "Reports", Name = "Inventory Report", IsAvailable = true },
            new Module { ModuleId = "SOA001", ModuleGroup = "Outgoing", Name = "SO Admin", IsAvailable = true },
            new Module { ModuleId = "RTV001", ModuleGroup = "Outgoing", Name = "Return to Vendor", IsAvailable = true },
            new Module { ModuleId = "RMA001", ModuleGroup = "Incoming", Name = "Customer Returns (RMA)", IsAvailable = true });

        ApplyColumnDefaults(b);
        // No column in the database allows NULL, including the Identity ones and the optional text fields (stored as '').
        foreach (var property in b.Model.GetEntityTypes().SelectMany(e => e.GetProperties())) property.IsNullable = false;
        // Exception to the default-true rule for bits: a new bin is inactive until switched on.
        var activeBin = b.Entity<LocationBin>().Property(x => x.IsActiveBin).Metadata;
        activeBin.SetDefaultValue(false); activeBin.ValueGenerated = ValueGenerated.Never;
        // Likewise an item is not over-sized unless marked (also for rows that exist when the column is added).
        var overSized = b.Entity<Item>().Property(x => x.IsOverSized).Metadata;
        overSized.SetDefaultValue(false); overSized.ValueGenerated = ValueGenerated.Never;
        // A bundle component is not the primary one unless marked.
        var primary = b.Entity<ItemBundle>().Property(x => x.IsPrimary).Metadata;
        primary.SetDefaultValue(false); primary.ValueGenerated = ValueGenerated.Never;
        // No expiry is stored as 1900-01-01, matching the hand-made table's default.
        b.Entity<RemainingQuantity>().Property(x => x.ExpirationDate).HasDefaultValueSql("'01-Jan-1900'");
        // Part of the key (so ApplyColumnDefaults skips it), but rows inserted outside the app still get ''.
        var lotRef = b.Entity<RemainingQuantity>().Property(x => x.CustomerLotRef).Metadata;
        lotRef.SetDefaultValue(""); lotRef.ValueGenerated = ValueGenerated.Never;
        b.Entity<ItemLedger>().Property(x => x.ExpirationDate).HasDefaultValueSql("'01-Jan-1900'");
        b.Entity<ReservedQuantity>().Property(x => x.ExpirationDate).HasDefaultValueSql("'01-Jan-1900'");
        b.Entity<IssuedQuantity>().Property(x => x.ExpirationDate).HasDefaultValueSql("'01-Jan-1900'");
        b.Entity<SalesHeader>().Property(x => x.PostingDate).HasDefaultValueSql("'01-Jan-1900'");
        var awb = b.Entity<SalesHeader>().Property(x => x.IsAWBCreated).Metadata;   // false, not the default-true of other bits
        awb.SetDefaultValue(false); awb.ValueGenerated = ValueGenerated.Never;
        b.Entity<SalesHeaderDraft>().Property(x => x.PostingDate).HasDefaultValueSql("'01-Jan-1900'");
        foreach (var date in new[] { nameof(PurchaseHeaderBase.PostingDate), nameof(PurchaseHeaderBase.ExpectedDate) })
        {
            b.Entity<PurchaseHeader>().Property<DateTime>(date).HasDefaultValueSql("'01-Jan-1900'");
            b.Entity<PurchaseHeaderDraft>().Property<DateTime>(date).HasDefaultValueSql("'01-Jan-1900'");
        }
        b.Entity<PurchaseLine>().Property(x => x.ExpirationDate).HasDefaultValueSql("'01-Jan-1900'");
        b.Entity<RtvLine>().Property(x => x.ExpirationDate).HasDefaultValueSql("'01-Jan-1900'");
        b.Entity<RtvHeader>().Property(x => x.PostingDate).HasDefaultValueSql("'01-Jan-1900'");
        b.Entity<RmaLine>().Property(x => x.ExpirationDate).HasDefaultValueSql("'01-Jan-1900'");
        b.Entity<RmaHeader>().Property(x => x.PostingDate).HasDefaultValueSql("'01-Jan-1900'");
        var adHocReturn = b.Entity<RtvHeader>().Property(x => x.IsAdHoc).Metadata;
        adHocReturn.SetDefaultValue(false); adHocReturn.ValueGenerated = ValueGenerated.Never;
        b.Entity<SalesLineDraft>().Property(x => x.ExpirationDate).HasDefaultValueSql("'01-Jan-1900'");
        var adHocPurchase = new[] { b.Entity<PurchaseHeader>().Property(x => x.IsAdHoc).Metadata, b.Entity<PurchaseHeaderDraft>().Property(x => x.IsAdHoc).Metadata };
        foreach (var flag in adHocPurchase) { flag.SetDefaultValue(false); flag.ValueGenerated = ValueGenerated.Never; }
    }

    /// <summary>Database defaults for every non-key, non-foreign-key, non-computed column: text '', bit 1, numbers 0, dates GETDATE().
    /// ValueGenerated.Never makes EF always send the value it holds, so a false bit or an explicit value is never replaced by the default;
    /// the defaults apply to rows inserted outside the app.</summary>
    private static void ApplyColumnDefaults(ModelBuilder b)
    {
        foreach (var entity in b.Model.GetEntityTypes())
        foreach (var p in entity.GetProperties())
        {
            if (p.IsPrimaryKey() || p.IsForeignKey() || p.GetComputedColumnSql() != null) continue;
            var t = Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType;
            if (t == typeof(string)) p.SetDefaultValue("");
            else if (t == typeof(bool)) p.SetDefaultValue(true);
            else if (t == typeof(int) || t == typeof(long) || t == typeof(short)) p.SetDefaultValue(Convert.ChangeType(0, t));
            else if (t == typeof(decimal)) p.SetDefaultValue(0m);
            else if (t == typeof(DateTime) || t == typeof(DateTimeOffset)) p.SetDefaultValueSql("GETDATE()");
            else continue;
            p.ValueGenerated = ValueGenerated.Never;
        }
    }

    // Text columns default to '', so never store NULL from the app: normalise before saving.
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        FillSalesLineWebStore();
        NumberSalesLines();
        EmptyInsteadOfNull();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        FillSalesLineWebStore();
        NumberSalesLines();
        EmptyInsteadOfNull();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>tblSalesLine.WebStoreId always follows its order: set on every new or changed line, whichever screen or import saves it.</summary>
    private void FillSalesLineWebStore()
    {
        foreach (var entry in ChangeTracker.Entries<SalesLine>().Where(e => e.State is EntityState.Added or EntityState.Modified).ToList())
        {
            var line = entry.Entity;
            var header = line.Header ?? SalesHeaders.Find(line.DocumentNo);
            if (header != null) line.WebStoreId = header.WebStoreId;
        }
    }

    /// <summary>tblSalesLine.PortalLineNo counts an order's ordered lines 1, 2, 3 ... in line number order (the child lines of one bundle share
    /// a number); redone for every order whose lines are added, changed or removed, so a removed line leaves no gap.</summary>
    private void NumberSalesLines()
    {
        var changed = ChangeTracker.Entries<SalesLine>().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToList();
        foreach (var order in changed.GroupBy(e => (e.Entity.CompanyId, e.Entity.DocumentNo)))
        {
            var (companyId, documentNo) = order.Key;
            var saved = SalesLines.Where(l => l.CompanyId == companyId && l.DocumentNo == documentNo);
            var numbers = saved.AsNoTracking().Select(l => l.DocumentLineNo).ToHashSet();
            var lines = order.Where(e => e.State != EntityState.Deleted).ToDictionary(e => e.Entity.DocumentLineNo, e => e.Entity);
            numbers.ExceptWith(order.Where(e => e.State == EntityState.Deleted).Select(e => e.Entity.DocumentLineNo));
            numbers.UnionWith(lines.Keys);
            // The order's other saved lines may move up or down too.
            var others = numbers.Where(n => !lines.ContainsKey(n)).ToList();
            if (others.Count > 0)
                foreach (var line in saved.Where(l => others.Contains(l.DocumentLineNo)).ToList()) lines[line.DocumentLineNo] = line;
            var position = 0;
            var bundles = new Dictionary<(int, string), int>();
            foreach (var n in numbers.Order())
            {
                var line = lines[n];
                if (string.IsNullOrEmpty(line.BundleItemNo) || line.PortalLineNo == 0) { line.PortalLineNo = ++position; continue; }
                var key = (line.PortalLineNo, line.BundleItemNo);
                if (!bundles.TryGetValue(key, out var shared)) bundles[key] = shared = ++position;
                line.PortalLineNo = shared;
            }
        }
    }

    private void EmptyInsteadOfNull()
    {
        foreach (var entry in ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified))
        foreach (var prop in entry.Properties)
            if (prop.CurrentValue == null && prop.Metadata.ClrType == typeof(string) && prop.Metadata.GetDefaultValue() is "")
                prop.CurrentValue = "";
    }
}
