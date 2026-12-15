# SIPriceUpdateOutFunction

## Purpose

Migrates the SAP PI/PO interface `|BS_ERP|SI_PriceUpdate_Out|urn:example:pricing` to an Azure Functions app.

- Sender: HTTP sender channel `CC_Price_HTTP_Sender`
- Route: `POST /BS_ERP/SI_PriceUpdate_Out`
- QoS: EOIO via Service Bus queue `pipo-si_priceupdate_out` with session `PRICES`
- Receiver: SOAP receiver channel `CC_Price_SOAP_Receiver`
- Request mapping: `PriceToStore.xsl`

Behavior preserved:

- Accepts plain HTTP XML body as the message.
- Uses request header `X-Message-ID` when valid; otherwise generates one.
- Enqueues the original XML message for in-order processing.
- Returns HTTP 200 with empty body once queued.
- Processes queued messages one at a time in order and sends mapped XML to the stores SOAP endpoint.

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

Set the values in `src/SIPriceUpdateOutFunction/local.settings.json`.

Secrets must not be stored in source control. In Azure, secret settings should be provided as platform-managed app settings or Key Vault references.

<!-- deploy-guide:start -->
## Deploy to Azure

This interface is part of the landscape on this branch, deployed as infrastructure as code (Bicep): `infra/main.bicep`
makes its app, and the workflow `.github/workflows/ai2dev-landscape.yaml` deploys its code (its job: **SI_PriceUpdate_Out**), then checks it.
The setup and the steps: the README at the branch's root.

Its repository variables: `PIPO4B_SI_PRICEUPDATE_OUT_StoresReceiver__Url` (StoresReceiver__Url), `PIPO4B_SI_PRICEUPDATE_OUT_StoresReceiver__SoapAction` (StoresReceiver__SoapAction), `PIPO4B_SI_PRICEUPDATE_OUT_StoresReceiver__User` (StoresReceiver__User), `PIPO4B_SI_PRICEUPDATE_OUT_StoresReceiver__TimeoutSeconds` (StoresReceiver__TimeoutSeconds); its passwords are
in Key Vault, the Azure sign-in is the landscape's (the secrets `PIPO4B_AZURE_CLIENT_ID`…).
<!-- deploy-guide:end -->
