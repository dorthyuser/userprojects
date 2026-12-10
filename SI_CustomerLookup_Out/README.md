# SICustomerLookupOut — Azure Logic Apps Standard

Migrated by AI2Dev from the SAP PI/PO interface **Customer lookup from the CRM**
(BS_CRM · SI_CustomerLookup_Out, urn:example:sales).

| PI/PO | Here |
|---|---|
| Sender channel (HTTP) | the workflow `SI_CustomerLookup_Out`: its HTTP request trigger (POST) |
| Operation mapping (XSLT) | the local function `MapXml`: PI/PO's XSLT, unchanged, run by .NET's XslCompiledTransform |
| Receiver channel (SOAP) | the HTTP action `Call_the_receiver` (called once, no retry, as PI/PO) |
| Synchronous (BE) | request and answer in one run (a stateless workflow) |

- Request mapping: `Artifacts/Maps/CustomerLookupToCustomerRead.xsl`
- Response mapping: `Artifacts/Maps/CustomerReadToLookupResult.xsl`

## How it runs

- `SI_CustomerLookup_Out/workflow.json` — the workflow: read map, call the receiver, map the answer. A failed
  step or receiver answers **500**, with nothing of the receiver's error in it — as PI/PO raises a system error.
- `Functions/` — the local functions (.NET 10 custom code): `MapXml` runs the XSLT files embedded from
  `Functions/Mappings/`; `SoapBody` and `SoapEnvelope` read and write the SOAP envelope. Build them before
  running or deploying: `dotnet build Functions/Functions.csproj -c Release` (the .NET 10 SDK) writes `lib/custom/`.
- `Artifacts/Maps/` — the same XSLT files, where Logic Apps keeps maps (a step can be switched to Transform XML; on
  Windows hosting only).

## App settings

| Setting | PI/PO's value | |
|---|---|---|
| `Receiver_Url` | `https://erp.example.com/sap/bc/srt/customer_read` |  |
| `Receiver_SoapAction` | `CustomerRead` |  |
| `Receiver_User` | `PI_SERVICE` |  |
| `Receiver_Password` | (the channel's password) | secret: a Key Vault reference in Azure |

Also: `APP_KIND=workflowapp`, `FUNCTIONS_WORKER_RUNTIME=dotnet`, `FUNCTIONS_INPROC_NET8_ENABLED=1`,
`LOGIC_APPS_CUSTOMCODE_DOTNETVERSION=net10.0`, `AzureWebJobsFeatureFlags=EnableMultiLanguageWorker` (Microsoft's settings for a
Logic App with .NET 10 local functions: the host keeps its own settings, and `LOGIC_APPS_CUSTOMCODE_DOTNETVERSION` gives the local functions' .NET).

## Hosting

Logic Apps Standard on a Workflow Service Plan (WS1 and up), App Service Environment v3, or the hybrid model. One
Logic App can hold the workflows of many interfaces: they share the plan.

The sender calls the trigger's URL (with its signature): in the Azure portal, the workflow's **Overview → Workflow
URL**, or `listCallbackUrl` of the workflow's trigger.

<!-- deploy-guide:start -->
## Deploy to Azure

This interface is part of the landscape on this branch: the workflow `.github/workflows/ai2dev-landscape.yaml` deploys it with the
others into one resource group (its job: **SI_CustomerLookup_Out**). The setup and the steps: the README at the branch's root.

Its repository secrets: `PIPO_SAP_DEMO_LANDSCAPE_SI_CUSTOMERLOOKUP_OUT_AZURE_SUBNET_ID` (AZURE_SUBNET_ID), `PIPO_SAP_DEMO_LANDSCAPE_SI_CUSTOMERLOOKUP_OUT_Receiver_Url` (Receiver_Url), `PIPO_SAP_DEMO_LANDSCAPE_SI_CUSTOMERLOOKUP_OUT_Receiver_SoapAction` (Receiver_SoapAction), `PIPO_SAP_DEMO_LANDSCAPE_SI_CUSTOMERLOOKUP_OUT_Receiver_User` (Receiver_User), `PIPO_SAP_DEMO_LANDSCAPE_SI_CUSTOMERLOOKUP_OUT_Receiver_Password` (Receiver_Password); the Azure sign-in is the
landscape's (`PIPO_SAP_DEMO_LANDSCAPE_AZURE_CLIENT_ID`…).
<!-- deploy-guide:end -->
