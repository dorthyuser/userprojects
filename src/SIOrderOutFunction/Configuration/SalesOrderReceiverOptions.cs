using System.ComponentModel.DataAnnotations;

namespace SIOrderOutFunction;

public class SalesOrderReceiverOptions
{
    public const string Section = "SalesOrderReceiver";

    [Required]
    [Url]
    public string Url { get; set; } = string.Empty;

    [Range(1, 600)]
    public int TimeoutSeconds { get; set; }

    [Required]
    public string User { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;

    [Required]
    public string Method { get; set; } = string.Empty;

    [Required]
    public string ContentType { get; set; } = string.Empty;
}