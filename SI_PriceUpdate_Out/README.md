# SIPriceUpdateOutFunction

Migrates PI/PO interface `interface:|BS_ERP|SI_PriceUpdate_Out|urn:corvane:pricing`.

## Route

- `POST /BS_ERP/SI_PriceUpdate_Out`

## Behaviour

- Accepts plain HTTP XML from ERP.
- Reads sender message ID from header `X-Message-ID`.
- If the header is missing, generates a new message ID and logs a warning.
- Validates message ID format when provided.
- Enqueues the XML message to Service Bus queue `pipo-si_priceupdate_out` with session `PRICES` for EOIO processing.
- Returns `200` with empty body when the message is queued.
- Returns sender-visible plain-text errors for invalid requests or queueing failures.
- In ordered processing, applies mapping `PriceToStore.xsl`.
- Sends the mapped payload to the stores SOAP receiver.
- Receiver calls include header `X-Message-ID` and SOAPAction from configuration.
- Receiver acceptance is any `2xx` status.
- Any delivery failure returns `InOrderOutcome.Failed(...)` so the in-order queue stops and retries/release behaviour remains controlled by the build-provided queue processor.

## App settings

- `ServiceBusConnection`
- `Receiver__Url`
- `Receiver__SoapAction`
- `Receiver__User`
- `Receiver__Password`
- `Receiver__TimeoutSeconds`

## Receiver

SOAP receiver channel `CC_Price_SOAP_Receiver`:

- Basic authentication
- SOAPAction from configuration
- SOAP 1.1 envelope with mapped payload inside the SOAP Body

<!-- deploy-guide:start -->
## Deploy to Azure

This interface is deployed together with the other interfaces on this branch, deployed as infrastructure as code (Bicep): `infra/main.bicep`
makes its app, and the workflow `.github/workflows/ai2dev-deploy.yaml` deploys its code (its job: **SI_PriceUpdate_Out**), then checks it.
The setup and the steps: the README at the branch's root.

Its repository variables: `PIPO_PO1_SI_PRICEUPDATE_OUT_Receiver__Url` (Receiver__Url), `PIPO_PO1_SI_PRICEUPDATE_OUT_Receiver__SoapAction` (Receiver__SoapAction), `PIPO_PO1_SI_PRICEUPDATE_OUT_Receiver__User` (Receiver__User), `PIPO_PO1_SI_PRICEUPDATE_OUT_Receiver__TimeoutSeconds` (Receiver__TimeoutSeconds); its passwords are
in Key Vault, the Azure sign-in is shared by the interfaces of this branch (the secrets `PIPO_PO1_AZURE_CLIENT_ID`…).
<!-- deploy-guide:end -->
