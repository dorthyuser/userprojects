# SIPriceUpdateOutFunction

Migrates PI/PO interface `interface:|BS_ERP|SI_PriceUpdate_Out|urn:example:pricing` to an Azure Functions app.

## Route

- `POST /BS_ERP/SI_PriceUpdate_Out`

## Behaviour

- Accepts XML messages from ERP.
- If the request is SOAP, the queued payload is the first child element of the SOAP Body.
- If the request is plain HTTP XML, the queued payload is the request body.
- Uses header `X-Message-ID` as sender message ID when valid; otherwise generates one when missing, or rejects invalid values.
- Enqueues to Service Bus queue `pipo-si_priceupdate_out` with session `PRICES` for EOIO processing.
- Returns HTTP 200 with empty body once queued.
- Processes queued messages in order, applies `PriceToStore.xsl`, and sends the mapped XML to the SOAP receiver.

## App settings

### Required runtime setting

- `ServiceBusConnection`

### Receiver settings

- `StoresReceiver__Url`
- `StoresReceiver__SoapAction`
- `StoresReceiver__TimeoutSeconds`
- `StoresReceiver__User`
- `StoresReceiver__Password`

## Receiver contract

- URL from `StoresReceiver__Url`
- SOAPAction from `StoresReceiver__SoapAction`
- Basic authentication with `StoresReceiver__User` and `StoresReceiver__Password`
- Timeout from `StoresReceiver__TimeoutSeconds`
- Sends `X-Message-ID` header on every receiver call

## Local development

Set empty placeholders in `local.settings.json`; never store real secrets there.

<!-- deploy-guide:start -->
## Deploy to Azure

This interface is part of the landscape on this branch: the workflow `.github/workflows/ai2dev-landscape.yaml` deploys it with the
others into one resource group (its job: **SI_PriceUpdate_Out**). The setup and the steps: the README at the branch's root.

Its repository secrets: `PIPO_SAP_DEMO_LANDSCAPE_SI_PRICEUPDATE_OUT_AZURE_SUBNET_ID` (AZURE_SUBNET_ID), `PIPO_SAP_DEMO_LANDSCAPE_SI_PRICEUPDATE_OUT_ServiceBusConnection` (ServiceBusConnection), `PIPO_SAP_DEMO_LANDSCAPE_SI_PRICEUPDATE_OUT_StoresReceiver__Url` (StoresReceiver__Url), `PIPO_SAP_DEMO_LANDSCAPE_SI_PRICEUPDATE_OUT_StoresReceiver__SoapAction` (StoresReceiver__SoapAction), `PIPO_SAP_DEMO_LANDSCAPE_SI_PRICEUPDATE_OUT_StoresReceiver__TimeoutSeconds` (StoresReceiver__TimeoutSeconds), `PIPO_SAP_DEMO_LANDSCAPE_SI_PRICEUPDATE_OUT_StoresReceiver__User` (StoresReceiver__User), `PIPO_SAP_DEMO_LANDSCAPE_SI_PRICEUPDATE_OUT_StoresReceiver__Password` (StoresReceiver__Password); the Azure sign-in is the
landscape's (`PIPO_SAP_DEMO_LANDSCAPE_AZURE_CLIENT_ID`…).
<!-- deploy-guide:end -->
