using System.ComponentModel.DataAnnotations;

namespace AllInOne.ViewModels;

public class ProfileViewModel
{
    [Display(Name = "Display Name")]
    public string DisplayName { get; set; } = string.Empty;

    [Display(Name = "Email Address")]
    public string Email { get; set; } = string.Empty;

    public string Initial { get; set; } = string.Empty;
}