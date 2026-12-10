> **AI2Dev SAP PI/PO demo branch** (`pipo-demo-customer-lookup-function`): migrated by AI2Dev from SAP PI/PO, deployed to Azure by `.github/workflows/main.yaml` on every push to this branch.
> It reads repository secrets prefixed `PIPO_DEMO_` (the team's other projects keep their own); its subnet secret is `PIPO_DEMO_SUBNET_CUSTOMER`.

# SICustomerLookupOutFunction

## What this interface does

Migrates the SAP PI/PO synchronous interface `BS_CRM / SI_CustomerLookup_Out / urn:example:sales` to an Azure Function.

- Route: `POST BS_CRM/SI_CustomerLookup_Out`
- Sender protocol: HTTP XML
- Receiver protocol: SOAP with Basic authentication
- Request mapping: `CustomerLookupToCustomerRead.xsl`
- Response mapping: `CustomerReadToLookupResult.xsl`
- Fault mapping: none

Behavior preserved:

- Accepts the sender XML payload as-is.
- Applies the request XSLT.
- Calls the ERP SOAP receiver once.
- Extracts the first child element from the SOAP response body.
- Applies the response XSLT.
- Returns HTTP 200 with the mapped XML body.
- On receiver connectivity failure, timeout, invalid XML, SOAP parsing failure, or receiver error status, returns HTTP 500.

## App settings

The following settings are required. In Azure, secret values should be provided as app settings, typically via Key Vault references.

- `ErpReceiver__Url`
- `ErpReceiver__SoapAction`
- `ErpReceiver__User`
- `ErpReceiver__Password`
- `ErpReceiver__TimeoutSeconds`

## Local development

Set the same keys in `src/SICustomerLookupOutFunction/local.settings.json` with empty or local-only values.

## Security

- Do not log request or response bodies.
- Do not log credentials or other secrets.
- Errors returned to callers are sanitized and do not expose stack traces, credentials, or endpoint details.

<!-- deploy-guide:start -->
## Deploy to Azure

`.github/workflows/main.yaml` builds and deploys this Function App (C# .NET 10 Azure Function) on the Flex Consumption plan on
every push to the branch `main` (change `branches:` there for another). It signs in to Azure with OpenID Connect
— no password or key stored in GitHub — as an app registration that trusts this repository's branch and has the
Contributor role on the resource group only.

Repository secrets: `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID` (the app registration and the
subscription), `AZURE_RG_NAME` (the resource group), `AZURE_REGION` (a region with Flex Consumption —
`az functionapp list-flexconsumption-locations`), and optionally `AZURE_SUBNET_ID` (below). Set the sign-in up once,
replacing each `<…>`:

```bash
az group create --name <resource-group> --location <region>
APP_ID=$(az ad app create --display-name <function-app>-deploy --query appId -o tsv)
az ad sp create --id "$APP_ID"
az ad app federated-credential create --id "$APP_ID" --parameters '{"name":"github-deploy","issuer":"https://token.actions.githubusercontent.com","subject":"repo:<owner>/<repository>:ref:refs/heads/main","audiences":["api://AzureADTokenExchange"]}'
az role assignment create --assignee "$APP_ID" --role Contributor --scope "/subscriptions/<subscription-id>/resourceGroups/<resource-group>"
```

Every deploy sets HTTPS only and TLS 1.2 or later, connects Application Insights, and prints the endpoints without
their key.

**App settings.** The code reads `ErpReceiver__Url`, `ErpReceiver__SoapAction`, `ErpReceiver__User`, `ErpReceiver__Password`, `ErpReceiver__TimeoutSeconds`. Each one is set from the repository secret with the
same name; a setting without a secret keeps the value it has in Azure (Function App → Settings → Environment variables).

**Secrets** (passwords, keys of the receiver): keep them in Azure Key Vault and set the repository secret to a Key Vault
reference, for example `@Microsoft.KeyVault(VaultName=<vault>;SecretName=<name>)`. Once, someone who may assign roles
turns on the app's managed identity and gives it "Key Vault Secrets User" on the vault (the deploy itself never assigns a
role):

```bash
PRINCIPAL=$(az functionapp identity assign --name <function-app> --resource-group <resource-group> --query principalId -o tsv)
az role assignment create --assignee-object-id "$PRINCIPAL" --assignee-principal-type ServicePrincipal --role "Key Vault Secrets User" --scope "$(az keyvault show --name <vault> --query id -o tsv)"
```

## Network: on-premises receivers and a fixed outbound IP

With the repository secret `AZURE_SUBNET_ID` — a subnet's resource ID, the subnet delegated to
`Microsoft.App/environments`, /27 or larger — every deploy keeps the app in that subnet. Its calls to private addresses
then go through the network: over a VPN gateway or ExpressRoute to the receivers on-premises. Calls to public
addresses do not: they leave from Azure's own, changing addresses. A receiver that allows one IP only needs a NAT
gateway on the subnet: then every call of the app comes from the NAT gateway's public IP. Both were tested with a
migrated PI/PO interface (private receiver through a VPN gateway; a receiver allowing only the NAT gateway's IP).
When the subnet is in another resource group, the deploy's app registration needs to join it (Network Contributor on
the subnet).

## Call the function

`https://<function-app>.azurewebsites.net/<route>`, HTTPS only, with the function key
as the header `x-functions-key: <key>` (Function App → App keys). For the cut-over, point the PI/PO sender — or the
API Management API in front of it — at this URL.
<!-- deploy-guide:end -->
