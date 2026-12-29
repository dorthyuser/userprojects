# Fetch study information data from Clinical study API

## What this flow does

This Azure Function app migrates the SAP Cloud Integration flow **Fetch study information data from Clinical study API**.

Route exposed to the sender:
- `http/Study/Fetch`

Sender behavior preserved:
- HTTPS sender equivalent for CPI path `/Study/Fetch`
- Function authorization level is `Function`; API Management and the function key replace CPI role-based access
- Allowed headers configuration is empty (`""`)
- On unhandled failure, the sender receives a generic HTTP 500 response without internal details

## CPI steps and what each became

Integration Process:
1. **Start Message**
   - Entry into the HTTP-triggered Azure Function.
2. **Request Reply – Fetch Study Information**
   - Implemented with `ODataV4Receiver.CallAsync(...)`.
   - Receiver settings come from validated options bound from app settings.
   - Authentication is OAuth2 Client Credentials.
3. **Data Store Write – StoreStudyInformation**
   - Implemented with `DataStore.WriteAsync(...)`.
   - Uses the CPI flow key `Fetch_study_information_data_from_Clinical_study_API`.
4. **End Message**
   - Returns the current exchange to the sender.

Exception Subprocess:
- CPI exception subprocess starts on error and ends with **End Message**.
- Implemented as a `try/catch` in the service.
- The caught exception is stored in `exchange.Properties["CamelExceptionCaught"]`, logged without payload or secrets, and processing returns the exchange unchanged, matching the subprocess end behavior.

## App settings

All settings are read as configuration keys named exactly `Section__Property`.

### Flow parameters
- `FlowParameters__ODataEndpoint`
  - From CPI externalized parameter `OData_Endpoint`
  - No default in code because exported value is a placeholder
- `FlowParameters__DatastoreName`
  - From CPI externalized parameter `DATASTORE_NAME`
  - Default: `DATASTORE_NAME`
- `FlowParameters__CredentialName`
  - From CPI externalized parameter `Credential_Name`
  - Default: empty string
- `FlowParameters__CredentialNameMaterial`
  - From CPI externalized parameter `CREDENTIAL_NAME`
  - No default in code because exported value is a placeholder
- `FlowParameters__ApiResourcePath`
  - From CPI externalized parameter `API_RESOURCE_PATH`
  - No default in code because exported value is a placeholder
- `FlowParameters__UserRole`
  - From CPI externalized parameter `USER_ROLE`
  - Default: `ESBMessaging.send`
- `FlowParameters__HttpEndpoint`
  - From CPI externalized parameter `Http_Endpoint`
  - Default: `/Study/Fetch`

### OAuth2 credential for receiver security material {{CREDENTIAL_NAME}}
- `ClinicalStudyApiOAuthOptions__TokenUrl`
  - From CPI security material `{{CREDENTIAL_NAME}}` token URL
- `ClinicalStudyApiOAuthOptions__ClientId`
  - From CPI security material `{{CREDENTIAL_NAME}}` client ID
- `ClinicalStudyApiOAuthOptions__ClientSecret`
  - From CPI security material `{{CREDENTIAL_NAME}}` client secret
- `ClinicalStudyApiOAuthOptions__Scope`
  - From CPI security material `{{CREDENTIAL_NAME}}` scope
- `ClinicalStudyApiOAuthOptions__CredentialsInHeader`
  - From CPI security material `{{CREDENTIAL_NAME}}` credentials-in-header flag

### Data Store runtime
- `CpiDataStore__ConnectionString`
  - Azure Storage connection string for CPI-compatible data store helper
- `CpiDataStore__TableName`
  - Table name used by CPI-compatible data store helper
- `CpiDataStore__BlobContainerName`
  - Blob container name used by CPI-compatible data store helper

## Security and compliance boundaries

This migration enforces strict controls for PCI DSS, PII, tokenisation, fraud detection, and AML-sensitive data handling:
- No request or response payload logging
- No credential, token, secret, or sensitive header logging
- No exception detail returned to callers
- Configuration secrets are expected as app settings and should be supplied in Azure via Key Vault references
- Data persistence is limited to the CPI-equivalent Data Store behavior configured by the flow
