using System.ComponentModel.DataAnnotations;

namespace ReceiveIRTMasterDataFromIRTDuringAClinicalStudyFunction;

public sealed class ODataReceiverOAuthOptions
{
    public const string Section = "ODataReceiverOAuthOptions";

    [Required]
    public string TokenUrl { get; set; } = string.Empty;

    [Required]
    public string ClientId { get; set; } = string.Empty;

    [Required]
    public string ClientSecret { get; set; } = string.Empty;

    public string? Scope { get; set; }

    public bool CredentialsInHeader { get; set; }
}
