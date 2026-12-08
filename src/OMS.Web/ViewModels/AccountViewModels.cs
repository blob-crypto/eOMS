using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace OMS.Web.ViewModels;

public class LoginViewModel
{
    public InputModel Input { get; set; } = new();
    [BindNever, ValidateNever] public string? ReturnUrl { get; set; }

    public class InputModel
    {
        [Required, Display(Name = "User ID")] public string UserId { get; set; } = "";
        [Required, DataType(DataType.Password)] public string Password { get; set; } = "";
    }
}

public class ChangePasswordViewModel
{
    public InputModel Input { get; set; } = new();
    [BindNever, ValidateNever] public bool Done { get; set; }

    public class InputModel
    {
        [Required, DataType(DataType.Password), Display(Name = "Current password")] public string Current { get; set; } = "";
        [Required, DataType(DataType.Password), Display(Name = "New password")] public string New { get; set; } = "";
        [DataType(DataType.Password), Display(Name = "Confirm new password"), Compare(nameof(New), ErrorMessage = "Passwords do not match.")] public string Confirm { get; set; } = "";
    }
}
