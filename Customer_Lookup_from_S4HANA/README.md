# Customer Lookup from S4HANA

## What this flow does

This Azure Function migrates the SAP Cloud Integration flow **Customer Lookup from S4HANA** to a single .NET 10 isolated Azure Functions app while preserving what the sender and receiver see.

### Route

- CPI HTTPS sender path: `/http/corvane/customer/lookup`
- Azure Function route: `/http/corvane/customer/lookup`
- Function authorization: `Function`

### CPI steps and what each became

1. **Start Message**
   - Became the HTTP-triggered Azure Function.

2. **JSON to XML Converter**
   - Implemented with `JsonToXmlConverter.Convert(...)`.
   - Settings preserved:
     - addXMLRootElement = `true`
     - rootElementName = `request`
     - rootElementNamespace = empty
     - useNamespaces = `false`
     - separator = `:`

3. **Content Modifier - Read Customer Number**
   - Reads XPath `/request/customerNumber` from the converted XML body.
   - Stores it in exchange property `customerNumber`.

4. **Request Reply - Read Customer**
   - Implemented with `ODataV2Receiver.CallAsync(...)`.
   - Receiver settings preserved:
     - Service address from parameter `S4HANA_Business_Partner_Address`
     - Resource path `A_BusinessPartner`
     - Query `$filter=BusinessPartner eq '${property.customerNumber}'&$expand=to_BusinessPartnerAddress,to_Customer,to_Customer/to_CustomerSalesArea`
     - Operation `Query(GET)`
     - Content type `application/json`
     - Authentication `Basic`
     - CSRF protected `true`
     - Timeout `1` minute

5. **Router - Customer Found?**
   - Implemented as an XML XPath condition using `CpiXPath.Matches(...)`.
   - Found route condition: `/A_BusinessPartner/A_BusinessPartnerType`
   - Default route: not found branch.

6. **Groovy Script - Build Customer Answer**
   - Translated line by line into `Scripts/BuildCustomerAnswerScript.cs`.
   - Produces the JSON response expected by the webshop and CRM.
   - Sets header `Content-Type` to `application/json`.

7. **Content Modifier - Customer Not Found**
   - Sets headers:
     - `CamelHttpResponseCode` = `404`
     - `Content-Type` = `application/json`
   - Sets body from CPI expression:
     - `{"customerNumber":"${property.customerNumber}","status":"NOT_FOUND"}`

8. **End Message**
   - Returns the exchange as the HTTP response.

### Exception handling

- Unhandled exceptions are logged by middleware and answered with a fixed 500 response.
- No exception details, payloads, customer data, credentials, tokens, or other sensitive values are exposed.
- Logging avoids message bodies and field values to respect PCI DSS, PII, tokenisation, fraud, and AML boundaries.

## App settings

All settings are read as configuration keys named exactly `Section__Property`.

### Flow parameters

1. `S4HanaOptions__BusinessPartnerAddress`
   - Source: CPI externalized parameter `S4HANA_Business_Partner_Address`
   - Default from CPI export: `https://erp.ai2dev.com/sap/opu/odata/sap/API_BUSINESS_PARTNER`

2. `S4HanaOptions__CredentialName`
   - Source: CPI externalized parameter `S4HANA_Credential`
   - Default from CPI export: `S4HANA_CPI_SERVICE`

### Security material for Basic authentication

3. `S4HanaCredentialOptions__User`
   - Source: CPI security material named by parameter `{{S4HANA_Credential}}`, default `S4HANA_CPI_SERVICE`
   - Azure: store as app setting, typically a Key Vault reference

4. `S4HanaCredentialOptions__Password`
   - Source: CPI security material named by parameter `{{S4HANA_Credential}}`, default `S4HANA_CPI_SERVICE`
   - Azure: store as app setting, typically a Key Vault reference

## Local development settings

`local.settings.json` contains these keys with empty values only:

- `S4HanaOptions__BusinessPartnerAddress`
- `S4HanaOptions__CredentialName`
- `S4HanaCredentialOptions__User`
- `S4HanaCredentialOptions__Password`

## Security boundaries applied

- No governed data is logged.
- No secrets are hardcoded.
- Error responses never leak stack traces or backend details.
- API output is limited to the CPI-defined contract only:
  - `customerNumber`
  - `name`
  - `status`
  - `address`
  - `salesAreas`
