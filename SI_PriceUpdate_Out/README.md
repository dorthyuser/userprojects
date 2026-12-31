# SIPriceUpdateOutFunction

Migrates PI/PO interface `interface:|BS_ERP|SI_PriceUpdate_Out|urn:corvane:pricing` to an Azure Functions isolated worker app.

## Behaviour

- Route: `POST /BS_ERP/SI_PriceUpdate_Out`
- Authorization: Function key required
- Sender protocol: plain HTTP
- QoS: EOIO via Service Bus queue `pipo-si_priceupdate_out`, session `PRICES`
- Sender payload handling: request body is the message exactly as sent, regardless of content type
- Sender response after successful enqueue: HTTP 200 with empty body
- Receiver: SOAP endpoint for stores
- Request mapping sequence:
  1. `PriceToStore.xsl`

## App settings

### Required runtime setting
- `ServiceBusConnection`

### Receiver settings
- `Receiver__Url`
- `Receiver__SoapAction`
- `Receiver__User`
- `Receiver__Password`
- `Receiver__TimeoutSeconds`

## Receiver call

The queued XML is mapped with `PriceToStore.xsl`, wrapped in a SOAP envelope, and sent to the receiver with:

- Header `SOAPAction: PriceUpdate`
- Header `X-Message-ID: <original message id>`
- Basic authentication from `Receiver__User` and `Receiver__Password`
- Timeout from `Receiver__TimeoutSeconds`

## Error behaviour

- Invalid XML request: HTTP 500 plain text
- Invalid `X-Message-ID`: HTTP 400 plain text
- Queueing failure: HTTP 500 plain text
- Receiver or mapping failure during EOIO processing: message remains controlled by the in-order queue until successful or operator release

<!-- deploy-guide:start -->
## Deploy to Azure

This interface is deployed together with the other interfaces on this branch, deployed as infrastructure as code (Bicep): `infra/main.bicep`
makes its app, and the workflow `.github/workflows/ai2dev-deploy.yaml` deploys its code (its job: **SI_PriceUpdate_Out**), then checks it.
The setup and the steps: the README at the branch's root.

Its repository variables: `PIPO_PO1_SI_PRICEUPDATE_OUT_Receiver__Url` (Receiver__Url), `PIPO_PO1_SI_PRICEUPDATE_OUT_Receiver__SoapAction` (Receiver__SoapAction), `PIPO_PO1_SI_PRICEUPDATE_OUT_Receiver__User` (Receiver__User), `PIPO_PO1_SI_PRICEUPDATE_OUT_Receiver__TimeoutSeconds` (Receiver__TimeoutSeconds); its passwords are
in Key Vault, the Azure sign-in is shared by the interfaces of this branch (the secrets `PIPO_PO1_AZURE_CLIENT_ID`…).
<!-- deploy-guide:end -->
