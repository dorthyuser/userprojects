using System.ComponentModel.DataAnnotations;

namespace SICustomerLookupOutFunction;

public class ErpReceiverOptions
{
    public const string Section = "ErpReceiver";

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