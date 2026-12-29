using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ReceiveIRTActualsDataFromIRTDuringAClinicalStudyFunction;

public sealed class ReceiveIrtActualsDataFromIrtDuringAClinicalStudyService(
    IOptions<FlowParametersOptions> flowParametersOptions,
    IOptions<ODataReceiverOAuth2Options> oDataReceiverOAuth2Options,
    ODataV4Receiver oData,
    DataStore dataStore,
    ILogger<ReceiveIrtActualsDataFromIrtDuringAClinicalStudyService> logger) : IReceiveIrtActualsDataFromIrtDuringAClinicalStudyService
{
    private const string FlowKey = "Receive_IRT_Actuals_Data_from_IRT_during_a_clinical_study";
    private readonly FlowParametersOptions _flowParameters = flowParametersOptions.Value;
    private readonly ODataReceiverOAuth2Options _oAuth2Options = oDataReceiverOAuth2Options.Value;

    public async Task ProcessAsync(CpiExchange exchange, CancellationToken cancellationToken)
    {
        try
        {
            exchange.Body = JsonToXmlConverter.Convert(exchange.Body, "root", null, null, ":");

            exchange.Headers["visitNumber"] = CpiXPath.Evaluate(exchange.Body, "/root/visitNumber", CpiXPath.NamespaceMapping(""));
            exchange.Headers["subjectID"] = CpiXPath.Evaluate(exchange.Body, "/root/subjectID", CpiXPath.NamespaceMapping(""));
            exchange.Headers["protocolID"] = CpiXPath.Evaluate(exchange.Body, "/root/protocolID", CpiXPath.NamespaceMapping(""));
            exchange.Headers["IRTIdentifier"] = CpiXPath.Evaluate(exchange.Body, "/root/IRTIdentifier", CpiXPath.NamespaceMapping(""));

            XsltMapping.Apply("XSLTMapping1.xsl", exchange, XsltOutput.Bytes);

            Script1Script.ProcessData(exchange);

            await oData.CallAsync(
                new ODataReceiverSettings(
                    ServiceAddress: _flowParameters.CloudIrtaActualEndpoint,
                    Operation: "update",
                    ResourcePath: CpiSimple.Evaluate("${property.resourcePath}", exchange),
                    Query: null,
                    Authentication: "OAuth2ClientCredentials",
                    User: null,
                    Password: null,
                    OAuth2: new OAuth2ClientCredential(
                        _oAuth2Options.TokenUrl,
                        _oAuth2Options.ClientId,
                        _oAuth2Options.ClientSecret,
                        _oAuth2Options.Scope,
                        _oAuth2Options.CredentialsInHeader),
                    CsrfProtected: false,
                    TimeoutMinutes: 1,
                    RequestHeaders: "*",
                    ResponseHeaders: "*"),
                exchange,
                cancellationToken);

            await dataStore.WriteAsync(
                new DataStoreWrite(
                    StoreName: _flowParameters.DataStoreName,
                    Visibility: "local",
                    EntryId: null,
                    ExpirationDays: 30,
                    AlertDays: 2,
                    Encrypt: true,
                    Overwrite: false,
                    IncludeHeaders: false),
                exchange,
                FlowKey,
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Flow {FlowKey} failed and escalated.", FlowKey);
            exchange.Properties["CamelExceptionCaught"] = ex;
            throw new FlowEscalationException("The integration flow escalated after an exception.", ex);
        }
    }
}
