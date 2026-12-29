# Receive IRT Master data from IRT during a clinical study

## What the flow does

This Azure Function app migrates the SAP Cloud Integration flow **Receive IRT Master data from IRT during a clinical study** to a single .NET 10 Azure Functions isolated worker application while preserving the sender and receiver contract.

### Route

- HTTPS sender CPI path: `/http/irtMaster`
- Azure Function route: `/http/irtMaster`
- Function authorization: `Function`
- Allowed headers runtime configuration: empty string (`""`)

### CPI steps and their implementation

1. **Start Message**
   - Implemented by the HTTP-triggered Azure Function.
   - Request is converted to `CpiExchange` with `CpiHttpSender.ToExchangeAsync(req, "", ct, "/irtMaster")`.

2. **JSON to XML Converter** (`JSON to XML Conversion`)
   - Implemented with `JsonToXmlConverter.Convert(exchange.Body, "root", null, null, ":")`.

3. **Content Modifier** (`MaintianHeaderParameters`)
   - Creates headers from XPath values on the XML body:
     - `identifier` from `/root/identifier`
     - `type` from `/root/type`
     - `protocolID` from `/root/protocolID`
     - `IRTIdentifier` from `/root/IRTIdentifier`

4. **XSLT Mapping** (`XSLT Mapping`)
   - Implemented with `XsltMapping.Apply("XSLTMapping1.xsl", exchange, XsltOutput.Bytes)`.

5. **Groovy Script** (`ResourceEndpoint`)
   - Translated to `Scripts/Script1Script.cs`.
   - Reads the four headers, applies Java-compatible URL encoding, constructs:
     - `MasterData(IRTIdentifier='...',protocolID='...',type='...',identifier='...')`
   - Stores it in exchange property `resourcePath`.

6. **Request Reply** (`UpdateData`)
   - Implemented with `ODataV4Receiver.CallAsync(...)`.
   - Receiver settings:
     - Service address from parameter `ODATA_ENDPOINT`
     - Resource path from `${property.resourcePath}`
     - Operation `update`
     - Authentication `OAuth2ClientCredentials`
     - Credential from parameter `CREDENTIAL_NAME`
     - CSRF protected `false`
     - Timeout `1` minute
     - Request headers `*`
     - Response headers `*`

7. **Data Store Write** (`StoreMasterData`)
   - Implemented with `DataStore.WriteAsync(...)`.
   - Store name from parameter `DATASTORE_NAME`
   - Visibility `local`
   - Expiration days `30`
   - Alert days `2`
   - Encrypt `true`
   - Overwrite `false`
   - Include headers `false`

8. **End Message**
   - Returns the final exchange to the sender with `CpiHttpSender.ToResult(exchange)`.

### Exception subprocess

- The integration process has an exception subprocess with **Error Start** directly to **Escalation End**.
- In this migration, the service catches any non-cancellation exception, logs it without payload or sensitive values, stores it in `exchange.Properties["CamelExceptionCaught"]`, and throws a custom escalation exception.
- The build-provided exception middleware converts that to the fixed 500 response from `ErrorResults.Unexpected()`.

## App settings

All settings are read via options classes and must be configured as app settings using the exact `Section__Property` names below.

### Flow parameters

From CPI externalized parameters:

- `FlowParameters__DataStoreName`
  - CPI parameter: `DATASTORE_NAME`
  - Default from export: `DATASTORE_NAME`
- `FlowParameters__ODataEndpoint`
  - CPI parameter: `ODATA_ENDPOINT`
  - No code default because export contains placeholder `<CLOUD_IRTMASTER_API_ENDPOINT>`
- `FlowParameters__HttpEndpoint`
  - CPI parameter: `HTTP_ENDPOINT`
  - Default from export: `/irtMaster`
- `FlowParameters__CredentialName`
  - CPI parameter: `CREDENTIAL_NAME`
  - No code default because export contains placeholder `<CLOUD_IRTMASTER_API_CREDENTIAL>`
- `FlowParameters__UserRole`
  - CPI parameter: `USER_ROLE`
  - Default from export: `ESBMessaging.send`

### OAuth2 client credentials for receiver security material

The CPI receiver uses security material named by parameter `{{CREDENTIAL_NAME}}` and authentication type `OAuth2ClientCredentials`.

- `ODataReceiverOAuthOptions__TokenUrl`
  - CPI source: security material `{{CREDENTIAL_NAME}}` token URL
- `ODataReceiverOAuthOptions__ClientId`
  - CPI source: security material `{{CREDENTIAL_NAME}}` client ID
- `ODataReceiverOAuthOptions__ClientSecret`
  - CPI source: security material `{{CREDENTIAL_NAME}}` client secret
- `ODataReceiverOAuthOptions__Scope`
  - CPI source: security material `{{CREDENTIAL_NAME}}` scope
- `ODataReceiverOAuthOptions__CredentialsInHeader`
  - CPI source: security material `{{CREDENTIAL_NAME}}` credentials-in-header flag

## Security and compliance boundaries

This migration enforces strict controls for PCI DSS, PII, tokenisation, fraud detection, and AML-sensitive handling:

- request and response bodies are never logged
- header and property values are never logged
- secrets are only read from configuration
- exceptions returned to callers never include stack traces or payload details
- logs use generic operational messages only
- no governed data is persisted outside the CPI-equivalent data store behavior
