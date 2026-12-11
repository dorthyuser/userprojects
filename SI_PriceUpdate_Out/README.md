# SIPriceUpdateOutFunction

Migrates the SAP PI/PO interface `BS_ERP / SI_PriceUpdate_Out / urn:example:pricing` to an Azure Functions app.

## Behaviour

- Route: `POST /BS_ERP/SI_PriceUpdate_Out`
- Authorization: Function key required
- Quality of service: EOIO via Service Bus queue `pipo-si_priceupdate_out` and session `PRICES`
- Sender payload handling:
  - SOAP sender: the first child element of the SOAP Body is extracted and queued
  - HTTP/REST sender: the request body is queued as-is
- Sender message ID:
  - Read from header `X-Message-ID`
  - Valid pattern: 1 to 100 chars, letters, digits, `.`, `_`, `-`, `:`
  - Missing header: a new GUID-based ID is generated and a warning is logged
- Receiver:
  - SOAP endpoint at the configured stores URL
  - Basic authentication
  - SOAPAction from configuration
  - Header `X-Message-ID` forwarded on every receiver call
- Mapping steps:
  1. `PriceToStore.xsl`

## App settings

Local settings must contain these keys under `Values`:

- `ServiceBusConnection`
- `StoresOptions__Url`
- `StoresOptions__SoapAction`
- `StoresOptions__User`
- `StoresOptions__Password`
- `StoresOptions__TimeoutSeconds`

## Notes

- Secrets are supplied as app settings or Key Vault references resolved by the platform.
- Logs and errors do not expose message payloads, credentials, or other sensitive values.

<!-- deploy-guide:start -->
## Deploy to Azure

This interface is part of the landscape on this branch: the workflow `.github/workflows/ai2dev-landscape.yaml` deploys it with the
others into one resource group (its job: **SI_PriceUpdate_Out**). The setup and the steps: the README at the branch's root.

Its repository secrets: `PIPO3_SI_PRICEUPDATE_OUT_AZURE_SUBNET_ID` (AZURE_SUBNET_ID), `PIPO3_SI_PRICEUPDATE_OUT_ServiceBusConnection` (ServiceBusConnection), `PIPO3_SI_PRICEUPDATE_OUT_StoresOptions__Url` (StoresOptions__Url), `PIPO3_SI_PRICEUPDATE_OUT_StoresOptions__SoapAction` (StoresOptions__SoapAction), `PIPO3_SI_PRICEUPDATE_OUT_StoresOptions__User` (StoresOptions__User), `PIPO3_SI_PRICEUPDATE_OUT_StoresOptions__Password` (StoresOptions__Password), `PIPO3_SI_PRICEUPDATE_OUT_StoresOptions__TimeoutSeconds` (StoresOptions__TimeoutSeconds); the Azure sign-in is the
landscape's (`PIPO3_AZURE_CLIENT_ID`…).
<!-- deploy-guide:end -->
