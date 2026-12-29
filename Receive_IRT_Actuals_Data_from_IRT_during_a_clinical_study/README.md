# Receive IRT Actuals Data from IRT during a clinical study

## What the flow does

This Azure Function app migrates the SAP Cloud Integration flow **Receive IRT Actuals Data from IRT during a clinical study** to a single .NET 10 Azure Functions isolated worker application while preserving the sender and receiver contract.

### Route

- HTTPS sender CPI path: `/http/irtactual`
- Azure Function route: `/http/irtactual`
- Authorization: `Function` key required. CPI RoleBased authentication (`{{USER_ROLE}}`) is replaced by Azure API Management authorization and the Azure Function key.

### CPI steps and their Azure implementation

1. **HTTPS Sender**
   - Implemented by `Functions/ReceiveIrtActualsDataFromIrtDuringAClinicalStudyFunctions.cs`
   - Uses `CpiHttpSender.ToExchangeAsync(req, "", ct, "/irtactual")`

2. **JSON to XML Converter**
   - Implemented in `Services/ReceiveIrtActualsDataFromIrtDuringAClinicalStudyService.cs`
   - Converts incoming JSON to XML with:
     - root element `root`
     - no namespaces
     - separator `:`

3. **Content Modifier – Maintain Header Parameters**
   - Extracts these headers from the XML body using XPath:
     - `visitNumber` from `/root/visitNumber`
     - `subjectID` from `/root/subjectID`
     - `protocolID` from `/root/protocolID`
     - `IRTIdentifier` from `/root/IRTIdentifier`

4. **XSLT Mapping**
   - Applies `Mappings/XSLTMapping1.xsl`
   - Output format: `Bytes`

5. **Groovy Script – ResourceEndpoint**
   - Translated to `Scripts/Script1Script.cs`
   - Reads the four headers, applies Java-compatible URL encoding, and sets exchange property `resourcePath` to:
     - `IRTActualsInboundData(IRTIdentifier='...',protocolID='...',subjectID='...',visitNumber='...')`

6. **Request Reply – OData V4 receiver**
   - Uses `ODataV4Receiver`
   - Receiver settings:
     - Service address from `{{Cloud_IRTACTUAL_ENDPOINT}}`
     - Operation `update`
     - Resource path from `${property.resourcePath}`
     - OAuth2 client credentials authentication from `{{CREDENTIAL_NAME}}`
     - Request headers `*`
     - Response headers `*`
     - Timeout 1 minute

7. **Data Store Write – StoreActualsData**
   - Writes the final exchange to CPI-compatible data store emulation
   - Store name from `{{DATASTORE_NAME}}`
   - Visibility `local`
   - Expiration 30 days
   - Alert 2 days
   - Encrypt `true`
   - Overwrite `false`
   - Include headers `false`

8. **Exception Subprocess**
   - Implemented as `try/catch` in the service
   - Any non-cancellation exception is logged without payload or sensitive values
   - The exception subprocess escalates, so the function returns the standard unexpected error response

## App settings

All settings are read through options classes and must be configured as application settings using the exact `Section__Property` names below.

### Flow parameters

From CPI externalized parameters:

- `FlowParameters__CloudIrtaActualEndpoint`
  - Source: CPI parameter `Cloud_IRTACTUAL_ENDPOINT`
  - Required: yes
- `FlowParameters__DataStoreName`
  - Source: CPI parameter `DATASTORE_NAME`
  - Default from CPI export: `DATASTORE_NAME`
- `FlowParameters__HttpEndpoint`
  - Source: CPI parameter `HTTP_ENDPOINT`
  - Default from CPI export: `/irtactual`
- `FlowParameters__CredentialName`
  - Source: CPI parameter `CREDENTIAL_NAME`
  - Required: yes
- `FlowParameters__UserRole`
  - Source: CPI parameter `USER_ROLE`
  - Default from CPI export: `ESBMessaging.send`

### OAuth2 credential

The receiver uses security material named by CPI parameter `{{CREDENTIAL_NAME}}`. In Azure, configure the resolved credential values as app settings:

- `ODataReceiverOAuth2__TokenUrl`
  - Source: CPI security material `{{CREDENTIAL_NAME}}` token URL
- `ODataReceiverOAuth2__ClientId`
  - Source: CPI security material `{{CREDENTIAL_NAME}}` client ID
- `ODataReceiverOAuth2__ClientSecret`
  - Source: CPI security material `{{CREDENTIAL_NAME}}` client secret
- `ODataReceiverOAuth2__Scope`
  - Source: CPI security material `{{CREDENTIAL_NAME}}` scope
- `ODataReceiverOAuth2__CredentialsInHeader`
  - Source: CPI security material `{{CREDENTIAL_NAME}}` credentials-in-header flag

### Data store infrastructure

These settings are required by the CPI-compatible data store helper registered through `AddCpiDataStore(configuration)`:

- Configure the storage settings expected by the shared build-provided CPI data store helper in the target environment.

## Local settings

`local.settings.json` contains all settings read by this project with empty values only. Never place real secrets in local settings committed to source control.

## Security and compliance boundaries

This migration enforces strict controls for PCI DSS, PII, tokenisation, fraud detection, and AML boundaries:

- No request or response payload logging
- No logging of header values, property values, tokens, secrets, identifiers, or personal data
- Exceptions returned to callers contain no internal details
- OAuth2 secrets are configuration-only values and must be supplied via Azure app settings, typically as Key Vault references
- Data exposure is minimized to preserve CPI behavior without adding diagnostic leakage
