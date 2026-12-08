namespace OMS.Web.Services;

/// <summary>Bootstrap colour of a document status, shared by every grid that shows one (badge "text-bg-{tone}", row "table-{tone}"):
/// OPEN green, RELEASED yellow, COMPLETED and FINALIZED red; anything else grey.</summary>
public static class StatusTone
{
    public static string For(string? status) => status switch
    {
        "OPEN" => "success",
        "RELEASED" => "warning",
        "COMPLETED" or "FINALIZED" => "danger",
        _ => "secondary"
    };
}
