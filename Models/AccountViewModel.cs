using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace UserListApp.Models;

public sealed class AccountViewModel
{
    [BindNever]
    public bool Registering { get; set; }

    public string? FullName { get; set; }

    [Required(ErrorMessage = "Enter your email address.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [MaxLength(254, ErrorMessage = "Enter an email address using up to 254 characters.")]
    public string Email { get; set; } = "";

    [DisplayFormat(ConvertEmptyStringToNull = false)]
    [MinLength(1, ErrorMessage = "Enter a password.")]
    public string Password { get; set; } = "";
}
