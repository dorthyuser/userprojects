using System.ComponentModel.DataAnnotations;

namespace CreateSalesOrderInS4HANAFunction;

public sealed class S4HanaCredentialOptions
{
    public const string Section = "S4HanaCredential";

    [Required]
    public string User { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;
}
