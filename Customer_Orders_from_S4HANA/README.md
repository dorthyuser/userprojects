# Customer Orders from S4HANA

## What the flow does

This Azure Function migrates the SAP Cloud Integration flow **Customer Orders from S4HANA** to a single .NET 10 isolated Azure Functions app while preserving what the sender and receiver see.

### Route

- CPI HTTPS sender path: `/http/corvane/customer/orders`
- Azure Function route: `/http/corvane/customer/orders`
- Authorization: `Function` key on the Azure Function. API Management and the function key replace CPI role-based access.

### CPI steps and what each became

1. **Start Message**
   - Implemented by the HTTP-triggered Azure Function.
   - Request is converted to `CpiExchange` by `CpiHttpSender.ToExchangeAsync(req, "", ct, "/corvane/customer/orders")`.

2. **JSON to XML Converter** (`JSON to XML`)
   - Implemented in `CustomerOrdersFromS4HANAService` with:
   - `JsonToXmlConverter.Convert(exchange.Body, "request", null, null, ":")`

3. **Content Modifier** (`Read Customer Number`)
   - Implemented in `CustomerOrdersFromS4HANAService`.
   - Sets exchange property:
     - `customerNumber` from XPath `/request/customerNumber`

4. **Request Reply** (`Read Sales Orders`)
   - Implemented with CPI helper `ODataV2Receiver`.
   - Receiver configuration preserved:
     - Service address from parameter `S4HANA_Sales_Order_Address`
     - Resource path `A_SalesOrder`
     - Query `$filter=SoldToParty eq '${property.customerNumber}'&$expand=to_Item`
     - Operation `Query(GET)`
     - Content type `application/atom+xml`
     - Authentication `Basic`
     - CSRF protected `true`
     - Timeout `1` minute

5. **XSLT Mapping** (`Map Sales Orders to Overview`)
   - Implemented with:
   - `XsltMapping.Apply("SalesOrders_To_Overview.xsl", exchange, XsltOutput.String)`

6. **XML to JSON Converter** (`XML to JSON`)
   - Implemented with:
   - `XmlToJsonConverter.Convert(exchange.Body, suppressRootElement: true, streaming: true, allElementsAsArrays: false, arrayPaths: ["/customerOrders/orders", "/customerOrders/orders/items"], useNamespaces: false, namespaceMapping: null, separator: ":")`

7. **Content Modifier** (`Set Content Type`)
   - Implemented in `CustomerOrdersFromS4HANAService`.
   - Sets header:
     - `Content-Type = application/json`

8. **End Message**
   - Function returns `CpiHttpSender.ToResult(exchange)`.

### Error handling

- The service lets failures escape.
- Build-provided exception middleware returns `ErrorResults.Unexpected()`.
- No exception details, payloads, credentials, tokens, PCI/PII data, fraud or AML-sensitive data are exposed to callers.
- Logging excludes request and response bodies and sensitive field values.

## App settings

All settings are read through options classes and must be configured as app settings using `Section__Property` names exactly.

### Flow parameters

#### `FlowParametersOptions`

- `FlowParameters__S4HanaSalesOrderAddress`
  - Source: CPI externalized parameter `S4HANA_Sales_Order_Address`
  - Default from CPI export: `https://erp.ai2dev.com/sap/opu/odata/sap/API_SALES_ORDER_SRV`

- `FlowParameters__S4HanaCredential`
  - Source: CPI externalized parameter `S4HANA_Credential`
  - Default from CPI export: `S4HANA_CPI_SERVICE`

### Basic credential for S/4HANA

#### `S4HanaCredentialOptions`

- `S4HanaCredential__User`
  - Source: CPI security material named by parameter `{{S4HANA_Credential}}`
  - Azure guidance: store as Key Vault reference

- `S4HanaCredential__Password`
  - Source: CPI security material named by parameter `{{S4HANA_Credential}}`
  - Azure guidance: store as Key Vault reference

## Local development settings

`local.settings.json` contains every required setting with an empty value only. Never place real secrets in source control.

## Security boundaries applied

The generated code enforces hard boundaries for PCI DSS, PII, tokenisation, fraud detection, and AML controls by:

- not logging request or response bodies
- not logging customer identifiers or credentials
- not returning internal exception details
- keeping credentials only in configuration-bound options
- preserving the CPI contract without exposing additional fields
