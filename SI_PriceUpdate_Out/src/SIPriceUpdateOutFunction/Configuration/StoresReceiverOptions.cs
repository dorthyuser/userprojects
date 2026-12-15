using System.ComponentModel.DataAnnotations;

namespace SIPriceUpdateOutFunction;

public sealed class StoresReceiverOptions
{
    public const string Section = "StoresReceiver";

    [Required]
    [Url]
    public string Url { get; set; } = string.Empty;

    [Required]
    public string SoapAction { get; set; } = string.Empty;

    [Required]
    public string User { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;

    [Range(1, 300)]
    public int TimeoutSeconds { get; set; }
}
