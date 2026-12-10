# SIPriceUpdateOutFunction

Migrates the PI/PO interface `interface:|BS_ERP|SI_PriceUpdate_Out|urn:example:pricing` to an Azure Functions isolated worker app.

## Route

- `POST /BS_ERP/SI_PriceUpdate_Out`

## Behaviour

- Accepts XML messages from ERP.
- For SOAP senders, extracts the first child element of the SOAP Body and queues that payload.
- For non-SOAP HTTP senders, queues the request body as-is.
- Uses EOIO semantics through Service Bus queue `pipo-si_priceupdate_out` with session `PRICES`.
- Returns `200` with an empty body once the message is queued.
- Processes queued messages in order, applies `PriceToStore.xsl`, and sends the mapped XML to the stores SOAP endpoint.

## App settings

### Required runtime setting

- `ServiceBusConnection`

### Receiver settings

- `StoresReceiver__Url`
- `StoresReceiver__SoapAction`
- `StoresReceiver__User`
- `StoresReceiver__Password`
- `StoresReceiver__TimeoutSeconds`

## Local development

Set the values in `src/SIPriceUpdateOutFunction/local.settings.json` for local runs only. Do not store secrets in source control.

<!-- deploy-guide:start -->
## Deploy to Azure

This interface is part of the landscape on this branch: the workflow `.github/workflows/ai2dev-landscape.yaml` deploys it with the
others into one resource group (its job: **SI_PriceUpdate_Out**). The setup and the steps: the README at the branch's root.

Its repository secrets: `PIPO_SAP_DEMO_SI_PRICEUPDATE_OUT_AZURE_SUBNET_ID` (AZURE_SUBNET_ID), `PIPO_SAP_DEMO_SI_PRICEUPDATE_OUT_ServiceBusConnection` (ServiceBusConnection), `PIPO_SAP_DEMO_SI_PRICEUPDATE_OUT_StoresReceiver__Url` (StoresReceiver__Url), `PIPO_SAP_DEMO_SI_PRICEUPDATE_OUT_StoresReceiver__SoapAction` (StoresReceiver__SoapAction), `PIPO_SAP_DEMO_SI_PRICEUPDATE_OUT_StoresReceiver__User` (StoresReceiver__User), `PIPO_SAP_DEMO_SI_PRICEUPDATE_OUT_StoresReceiver__Password` (StoresReceiver__Password), `PIPO_SAP_DEMO_SI_PRICEUPDATE_OUT_StoresReceiver__TimeoutSeconds` (StoresReceiver__TimeoutSeconds); the Azure sign-in is the
landscape's (`PIPO_SAP_DEMO_AZURE_CLIENT_ID`…).
<!-- deploy-guide:end -->
