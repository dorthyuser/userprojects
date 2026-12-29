using System.ComponentModel.DataAnnotations;

namespace ReceiveIRTActualsDataFromIRTDuringAClinicalStudyFunction;

public sealed class ODataReceiverOAuth2Options
{
    public const string Section = "ODataReceiverOAuth2";

    [Required]
    public string TokenUrl { get; init; } = string.Empty;

    [Required]
    public string ClientId { get; init; } = string.Empty;

    [Required]
    public string ClientSecret { get; init; } = string.Empty;

    public string? Scope { get; init; }

    public bool CredentialsInHeader { get; init; }
}
