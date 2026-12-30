using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CustomerOrdersFromS4HANAFunction;

public sealed class CustomerOrdersFromS4HANAService(
    ODataV2Receiver oDataV2Receiver,
    IOptions<FlowParametersOptions> flowParametersOptions,
    IOptions<S4HanaCredentialOptions> s4HanaCredentialOptions,
    ILogger<CustomerOrdersFromS4HANAService> logger) : ICustomerOrdersFromS4HANAService
{
    private readonly ODataV2Receiver _oDataV2Receiver = oDataV2Receiver;
    private readonly FlowParametersOptions _flowParameters = flowParametersOptions.Value;
    private readonly S4HanaCredentialOptions _credential = s4HanaCredentialOptions.Value;
    private readonly ILogger<CustomerOrdersFromS4HANAService> _logger = logger;

    public async Task ProcessAsync(CpiExchange exchange, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Processing Customer Orders from S4HANA flow for message {MessageId}", exchange.MessageId);

        exchange.Body = JsonToXmlConverter.Convert(
            exchange.Body,
            "request",
            null,
            null,
            ":");

        exchange.Properties["customerNumber"] = CpiXPath.Evaluate(
            exchange.Body,
            "/request/customerNumber",
            CpiXPath.NamespaceMapping(""));

        await _oDataV2Receiver.CallAsync(
            new ODataV2ReceiverSettings(
                ServiceAddress: _flowParameters.S4HanaSalesOrderAddress,
                Operation: "Query(GET)",
                ResourcePath: CpiSimple.Evaluate("A_SalesOrder", exchange) ?? string.Empty,
                Query: CpiSimple.Evaluate("$filter=SoldToParty eq '${property.customerNumber}'&$expand=to_Item", exchange),
                ContentType: "application/atom+xml",
                Authentication: "Basic",
                User: _credential.User,
                Password: _credential.Password,
                OAuth2: null,
                CsrfProtected: true,
                TimeoutMinutes: 1,
                RequestHeaders: "",
                ResponseHeaders: ""),
            exchange,
            cancellationToken);

        XsltMapping.Apply("SalesOrders_To_Overview.xsl", exchange, XsltOutput.String);

        exchange.Body = XmlToJsonConverter.Convert(
            exchange.Body,
            suppressRootElement: true,
            streaming: true,
            allElementsAsArrays: false,
            arrayPaths:
            [
                "/customerOrders/orders",
                "/customerOrders/orders/items"
            ],
            useNamespaces: false,
            namespaceMapping: null,
            separator: ":");

        exchange.Headers["Content-Type"] = "application/json";
    }
}
