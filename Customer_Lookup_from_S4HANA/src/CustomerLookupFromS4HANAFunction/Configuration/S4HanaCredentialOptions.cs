using System.ComponentModel.DataAnnotations;

namespace CustomerLookupFromS4HANAFunction;

public sealed class S4HanaCredentialOptions
{
    public const string Section = "S4HanaCredentialOptions";

    [Required]
    public string User { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;
}
