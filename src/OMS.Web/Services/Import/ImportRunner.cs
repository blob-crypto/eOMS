using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using OMS.Web.ViewModels;

namespace OMS.Web.Services.Import;

/// <summary>The import flow shared by the import screens (as on Bins and Items): download a template, upload a file, review every row
/// (any error blocks the whole import), then accept. The reviewed rows travel in a data-protected hidden field and are checked again on
/// accept, against the current company. Renders <c>Views/Shared/Import.cshtml</c>.</summary>
public class ImportRunner(CurrentUserContext cu, IDataProtectionProvider dp)
{
    private async Task<ImportViewModel> NewAsync(IImporter imp, string backUrl, string backLabel)
    {
        await cu.LoadAsync();
        return new ImportViewModel { Importer = imp, Company = cu.CurrentCompany!, BackUrl = backUrl, BackLabel = backLabel };
    }

    public async Task<IActionResult> PageAsync(Controller c, IImporter imp, string backUrl, string backLabel) =>
        c.View("Import", await NewAsync(imp, backUrl, backLabel));

    public IActionResult Template(Controller c, IImporter imp) =>
        c.File(ExcelImport.Template(imp.SheetName, imp.Columns), ExcelImport.ContentType, imp.TemplateFileName);

    public async Task<IActionResult> PreviewAsync(Controller c, IImporter imp, IFormFile? file, string backUrl, string backLabel)
    {
        var vm = await NewAsync(imp, backUrl, backLabel);
        var (rows, error) = await ExcelImport.ReadAsync(file, imp.Columns, imp.MaxRows);
        if (rows == null) { vm.FileError = error; return c.View("Import", vm); }
        vm.Check = await imp.CheckAsync(vm.Company.CompanyId, rows);
        vm.Payload = dp.CreateProtector(imp.Purpose).Protect(JsonSerializer.Serialize(new Payload(vm.Company.CompanyId, rows)));
        return c.View("Import", vm);
    }

    public async Task<IActionResult> AcceptAsync(Controller c, IImporter imp, string? payload, string backUrl, string backLabel)
    {
        var vm = await NewAsync(imp, backUrl, backLabel);
        Payload? data;
        try { data = JsonSerializer.Deserialize<Payload>(dp.CreateProtector(imp.Purpose).Unprotect(payload ?? "")); }
        catch (Exception) { data = null; }
        if (data == null || data.Rows.Count == 0) { vm.FileError = "The reviewed data expired or is invalid. Upload the file again."; return c.View("Import", vm); }
        // Reviewed for one company: never import it into another (company switched in a second tab).
        if (data.CompanyId != vm.Company.CompanyId) { vm.FileError = "The selected company changed since the file was reviewed. Upload the file again."; return c.View("Import", vm); }
        vm.Check = await imp.CheckAsync(vm.Company.CompanyId, data.Rows);   // the data may have changed since the review
        vm.Payload = payload;
        if (vm.Check.HasErrors) return c.View("Import", vm);
        var (message, errors) = await imp.SaveAsync(vm.Company.CompanyId, cu.User!.Id, vm.Check);
        if (message == null) { vm.Check.GeneralErrors.AddRange(errors); return c.View("Import", vm); }
        c.TempData["Message"] = message;
        c.TempData["IsError"] = false;
        return c.LocalRedirect(ReturnTo.From(c.Request) ?? backUrl);
    }

    private record Payload(string CompanyId, List<ImportRaw> Rows);
}
