# SIPriceUpdateOutFunction

Migrates the PI/PO interface `interface:|BS_ERP|SI_PriceUpdate_Out|urn:example:pricing`.

## Route

- `POST /BS_ERP/SI_PriceUpdate_Out`

## Behaviour

- Accepts XML from the ERP sender.
- For SOAP senders, unwraps the first child element of the SOAP Body and queues that XML payload.
- For non-SOAP HTTP senders, queues the request body as-is.
- Enforces EOIO through Service Bus queue `pipo-si_priceupdate_out` with session `PRICES`.
- Applies mapping `PriceToStore.xsl` during queued delivery.
- Sends the mapped XML to the stores SOAP receiver.
- Returns HTTP 200 with empty body once the message is queued.

## App settings

### Required

- `ServiceBusConnection`
- `StoresReceiver__Url`
- `StoresReceiver__SoapAction`
- `StoresReceiver__User`
- `StoresReceiver__Password`
- `StoresReceiver__TimeoutSeconds`

## Receiver

- URL comes from `StoresReceiver__Url`
- SOAPAction comes from `StoresReceiver__SoapAction`
- Basic authentication uses `StoresReceiver__User` and `StoresReceiver__Password`
- Timeout comes from `StoresReceiver__TimeoutSeconds`

## Local development

Set all required settings in `src/SIPriceUpdateOutFunction/local.settings.json`.

<!-- deploy-guide:start -->
## Deploy to Azure

This interface is part of the landscape on this branch, deployed as infrastructure as code (Bicep): `infra/main.bicep`
makes its app, and the workflow `.github/workflows/ai2dev-landscape.yaml` deploys its code (its job: **SI_PriceUpdate_Out**), then checks it.
The setup and the steps: the README at the branch's root.

Its repository variables: `PIPO4B_SI_PRICEUPDATE_OUT_StoresReceiver__Url` (StoresReceiver__Url), `PIPO4B_SI_PRICEUPDATE_OUT_StoresReceiver__SoapAction` (StoresReceiver__SoapAction), `PIPO4B_SI_PRICEUPDATE_OUT_StoresReceiver__User` (StoresReceiver__User), `PIPO4B_SI_PRICEUPDATE_OUT_StoresReceiver__TimeoutSeconds` (StoresReceiver__TimeoutSeconds); its passwords are
in Key Vault, the Azure sign-in is the landscape's (the secrets `PIPO4B_AZURE_CLIENT_ID`…).
<!-- deploy-guide:end -->
