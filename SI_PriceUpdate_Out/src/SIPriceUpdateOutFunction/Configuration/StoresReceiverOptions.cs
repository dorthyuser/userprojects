using System.ComponentModel.DataAnnotations;

namespace SIPriceUpdateOutFunction;

public sealed class StoresReceiverOptions
{
    public const string Section = "StoresReceiver";

    [Required]
    [Url]
    public string Url { get; init; } = string.Empty;

    [Required]
    public string SoapAction { get; init; } = string.Empty;

    [Range(1, 300)]
    public int TimeoutSeconds { get; init; }

    [Required]
    public string User { get; init; } = string.Empty;

    [Required]
    public string Password { get; init; } = string.Empty;
}