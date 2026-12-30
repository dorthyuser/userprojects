using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CreateSalesOrderInS4HANAFunction;

public sealed class CreateSalesOrderInS4HANAService(
    IOptions<SalesOrderFlowOptions> flowOptions,
    IOptions<S4HanaCredentialOptions> credentialOptions,
    ODataV2Receiver oDataV2Receiver,
    ILogger<CreateSalesOrderInS4HANAService> logger) : ICreateSalesOrderInS4HANAService
{
    private readonly SalesOrderFlowOptions _flowOptions = flowOptions.Value;
    private readonly S4HanaCredentialOptions _credentialOptions = credentialOptions.Value;

    public async Task ProcessAsync(CpiExchange exchange, CancellationToken cancellationToken)
    {
        try
        {
            exchange.Body = JsonToXmlConverter.Convert(exchange.Body, "request", null, null, ":");

            exchange.Properties["webOrderNumber"] = CpiXPath.Evaluate(
                exchange.Body,
                "/request/orderNumber",
                CpiXPath.NamespaceMapping(""));
            exchange.Properties["salesOrganization"] = _flowOptions.SalesOrganization;
            exchange.Properties["distributionChannel"] = _flowOptions.DistributionChannel;
            exchange.Properties["division"] = _flowOptions.Division;

            XsltMapping.Apply("WebOrder_To_SalesOrder.xsl", exchange, XsltOutput.String);

            await oDataV2Receiver.CallAsync(
                new ODataV2ReceiverSettings(
                    ServiceAddress: _flowOptions.S4HanaSalesOrderAddress,
                    Operation: "Create(POST)",
                    ResourcePath: "A_SalesOrder",
                    Query: null,
                    ContentType: "application/json",
                    Authentication: "Basic",
                    User: _credentialOptions.User,
                    Password: _credentialOptions.Password,
                    OAuth2: null,
                    CsrfProtected: true,
                    TimeoutMinutes: 1,
                    RequestHeaders: "",
                    ResponseHeaders: ""),
                exchange,
                cancellationToken);

            BuildOrderConfirmationScript.ProcessData(exchange);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Flow execution failed for Create Sales Order in S4HANA.");
            exchange.Properties["CamelExceptionCaught"] = exception;
            HandleExceptionSubprocess(exchange);
        }
    }

    private static void HandleExceptionSubprocess(CpiExchange exchange)
    {
        exchange.Headers["CamelHttpResponseCode"] = "422";
        exchange.Headers["Content-Type"] = "application/json";
        exchange.Body = CpiSimple.Evaluate("{\"orderNumber\":\"${property.webOrderNumber}\",\"status\":\"NOT_CREATED\",\"message\":\"SAP S/4HANA did not accept the order\"}", exchange) ?? string.Empty;
    }
}
