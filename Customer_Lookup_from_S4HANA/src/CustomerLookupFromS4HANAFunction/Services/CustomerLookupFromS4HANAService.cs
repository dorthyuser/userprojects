using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CustomerLookupFromS4HANAFunction;

public sealed class CustomerLookupFromS4HANAService(
    IOptions<S4HanaOptions> s4HanaOptions,
    IOptions<S4HanaCredentialOptions> s4HanaCredentialOptions,
    ODataV2Receiver oDataV2Receiver,
    ILogger<CustomerLookupFromS4HANAService> logger) : ICustomerLookupFromS4HANAService
{
    private readonly S4HanaOptions _s4HanaOptions = s4HanaOptions.Value;
    private readonly S4HanaCredentialOptions _s4HanaCredentialOptions = s4HanaCredentialOptions.Value;
    private readonly ODataV2Receiver _oDataV2Receiver = oDataV2Receiver;
    private readonly ILogger<CustomerLookupFromS4HANAService> _logger = logger;

    public async Task ProcessAsync(CpiExchange exchange, CancellationToken cancellationToken)
    {
        try
        {
            exchange.Body = JsonToXmlConverter.Convert(exchange.Body, "request", null, null, ":");

            exchange.Properties["customerNumber"] = CpiXPath.Evaluate(
                exchange.Body,
                "/request/customerNumber",
                CpiXPath.NamespaceMapping(""));

            await _oDataV2Receiver.CallAsync(
                new ODataV2ReceiverSettings(
                    ServiceAddress: _s4HanaOptions.BusinessPartnerAddress,
                    Operation: "Query(GET)",
                    ResourcePath: CpiSimple.Evaluate("A_BusinessPartner", exchange) ?? string.Empty,
                    Query: CpiSimple.Evaluate("$filter=BusinessPartner eq '${property.customerNumber}'&$expand=to_BusinessPartnerAddress,to_Customer,to_Customer/to_CustomerSalesArea", exchange),
                    ContentType: "application/json",
                    Authentication: "Basic",
                    User: _s4HanaCredentialOptions.User,
                    Password: _s4HanaCredentialOptions.Password,
                    OAuth2: null,
                    CsrfProtected: true,
                    TimeoutMinutes: 1,
                    RequestHeaders: "",
                    ResponseHeaders: ""),
                exchange,
                cancellationToken);

            if (CpiXPath.Matches(exchange.Body, "/A_BusinessPartner/A_BusinessPartnerType", CpiXPath.NamespaceMapping("")))
            {
                BuildCustomerAnswerScript.ProcessData(exchange);
                return;
            }

            exchange.Headers["CamelHttpResponseCode"] = "404";
            exchange.Headers["Content-Type"] = "application/json";
            exchange.Body = CpiSimple.Evaluate("{\"customerNumber\":\"${property.customerNumber}\",\"status\":\"NOT_FOUND\"}", exchange) ?? string.Empty;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Customer lookup flow failed.");
            exchange.Properties["CamelExceptionCaught"] = ex;
            throw;
        }
    }
}
