using Microsoft.AspNetCore.Mvc;

namespace SIPriceUpdateOutFunction;

public interface IInboundService
{
    Task<IActionResult> HandleAsync(string body, string messageIdHeader, string soapActionHeader, CancellationToken cancellationToken);
}
