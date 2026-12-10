namespace SICustomerLookupOutFunction;

public class ProcessingResult
{
    public int StatusCode { get; set; }

    public string ContentType { get; set; } = string.Empty;

    public string Body { get; set; } = string.Empty;
}