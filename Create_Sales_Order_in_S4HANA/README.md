# Create Sales Order in S4HANA

## What this flow does

This Azure Function migrates the SAP Cloud Integration flow **Create Sales Order in S4HANA** and preserves the HTTPS sender contract at:

- **Route:** `/http/corvane/salesorder/create`
- **Authorization:** Function key required

### CPI steps and what each became

1. **HTTPS Sender**
   - Became the HTTP-triggered Azure Function.
   - Uses `CpiHttpSender.ToExchangeAsync(req, "", ct, "/corvane/salesorder/create")`.

2. **JSON to XML Converter**
   - Became `JsonToXmlConverter.Convert(exchange.Body, "request", null, null, ":")`.

3. **Content Modifier - Set Order Number and Sales Area**
   - `webOrderNumber` property from XPath `/request/orderNumber`
   - `salesOrganization` property from parameter `Sales_Organization`
   - `distributionChannel` property from parameter `Distribution_Channel`
   - `division` property from parameter `Division`

4. **XSLT Mapping - Map Web Order to Sales Order**
   - Became `XsltMapping.Apply("WebOrder_To_SalesOrder.xsl", exchange, XsltOutput.String)`.

5. **Request Reply - OData V2 receiver**
   - Became `ODataV2Receiver.CallAsync(...)` against S/4HANA `A_SalesOrder` with Basic authentication and CSRF protection.

6. **Groovy Script - Build Order Confirmation**
   - Translated to `Scripts/BuildOrderConfirmationScript.cs`.
   - Builds the webshop confirmation JSON from the S/4HANA OData XML response.

7. **End Message**
   - Returns the final exchange to the sender.

### Exception subprocess

If any step in the main integration process fails:

1. The exception is logged.
2. Property `CamelExceptionCaught` is set.
3. Content Modifier **Order Not Created** runs:
   - Header `CamelHttpResponseCode` = `422`
   - Header `Content-Type` = `application/json`
   - Body expression:
     `{"orderNumber":"${property.webOrderNumber}","status":"NOT_CREATED","message":"SAP S/4HANA did not accept the order"}`
4. End Message returns that response to the sender.

## Route

- `POST /http/corvane/salesorder/create`

The function also accepts the standard HTTP methods configured by the platform template, matching the migration rules.

## App settings

All settings are read via options classes using `Section__Property` names.

### Flow parameters

From CPI externalized parameters:

- `SalesOrderFlow__S4HanaSalesOrderAddress`
  - From parameter `S4HANA_Sales_Order_Address`
  - Default: `https://erp.ai2dev.com/sap/opu/odata/sap/API_SALES_ORDER_SRV`
- `SalesOrderFlow__SalesOrganization`
  - From parameter `Sales_Organization`
  - Default: `1000`
- `SalesOrderFlow__DistributionChannel`
  - From parameter `Distribution_Channel`
  - Default: `10`
- `SalesOrderFlow__Division`
  - From parameter `Division`
  - Default: `00`

### Receiver credential

The CPI receiver credential name comes from parameter `S4HANA_Credential`, whose exported default is `S4HANA_CPI_SERVICE`.
This migration binds that concrete credential as options:

- `S4HanaCredential__User`
  - From security material `S4HANA_CPI_SERVICE` username
- `S4HanaCredential__Password`
  - From security material `S4HANA_CPI_SERVICE` password

In Azure, secret settings should be Key Vault references.

## Security and data handling

This implementation applies strict PCI DSS, PII, tokenisation, fraud detection, and AML boundaries:

- No request or response payload logging
- No credential or secret logging
- No field-value logging for order, customer, payment, or identity data
- Error responses are fixed and minimal
- Sensitive data is only passed through as required by the CPI contract
