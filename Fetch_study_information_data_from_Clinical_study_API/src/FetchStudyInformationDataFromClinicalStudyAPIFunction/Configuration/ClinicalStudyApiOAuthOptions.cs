using System.ComponentModel.DataAnnotations;

namespace FetchStudyInformationDataFromClinicalStudyAPIFunction;

public sealed class ClinicalStudyApiOAuthOptions
{
    public const string Section = "ClinicalStudyApiOAuthOptions";

    [Required]
    public string TokenUrl { get; set; } = null!;

    [Required]
    public string ClientId { get; set; } = null!;

    [Required]
    public string ClientSecret { get; set; } = null!;

    public string? Scope { get; set; }

    public bool CredentialsInHeader { get; set; }
}
