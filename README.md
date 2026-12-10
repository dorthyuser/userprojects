# sap-demo-landscape — the SAP PI/PO landscape on Azure

Migrated by AI2Dev from the SAP PI/PO export **sap-demo-landscape**: 2 interfaces, each in its own folder, deployed
together into one Azure resource group by `.github/workflows/ai2dev-landscape.yaml` on every push to `pipo-sap-2`.

| Interface | What it does | On Azure | Folder | Replay against PI/PO |
|---|---|---|---|---|
| SI_CustomerLookup_Out | Customer lookup from the CRM | Logic App | [SI_CustomerLookup_Out](SI_CustomerLookup_Out) | not replayed |
| SI_PriceUpdate_Out | Price updates from ERP to the stores, in order | Azure Function | [SI_PriceUpdate_Out](SI_PriceUpdate_Out) | not replayed |

## Put it on Azure: three steps, once

1. **Azure** — someone with Owner on the subscription: open Azure Cloud Shell (Bash), upload or clone this branch, set
   the values at the top of [`setup/azure-setup.sh`](setup/azure-setup.sh) and run `bash setup/azure-setup.sh`. It makes the
   deploy identity (trusted by this branch only), Key Vault — it asks for the receivers' passwords, typed hidden — and
   what the interfaces need, and writes `github-secrets.env`.
2. **GitHub** — the repository's owner or an admin: set the `<replace>` values in `github-secrets.env` (each
   interface's README says what its settings are), then `gh secret set -f github-secrets.env -R dorthyuser/userprojects`, or add
   each one under Settings → Secrets and variables → Actions. Then run the workflow again (Actions → AI2Dev landscape
   → Re-run all jobs). No password goes to GitHub: the password secrets are references to Key Vault.
3. **The connected systems** — [`setup/sap-connection.md`](setup/sap-connection.md): what the SAP team and the other
   systems' teams configure, the network (a fixed IP, a VPN, ExpressRoute or RISE), then the test and the cut-over.

Until step 2 is done, the workflow stops after its first check with a note, and deploys nothing.

## What the workflow does on each push

- **Each interface** in its own job: Azure Functions on Flex Consumption, Logic Apps on the landscape's Workflow Standard
  plan; HTTPS only, TLS 1.2, Application Insights; the settings from the secrets below; its managed identity and the
  roles its settings need (Key Vault, Blob, Storage queues); the private network when the setup made one (one fixed
  outbound IP); Service Bus queues for the asynchronous interfaces (exactly once; in order with sessions); for a file
  sender, the Event Grid subscription that starts it when a file arrives.
- **API Management** at the end: PI/PO's addresses with API Management's host — SI_CustomerLookup_Out, SI_PriceUpdate_Out —
  go to their interfaces; the senders sign in with the key of the subscription `ai2dev-pipo-senders`.

## The repository secrets

This repository holds other projects too, so every secret of this branch starts with `PIPO_SAP_DEMO_LANDSCAPE_`; the
setup writes them all into `github-secrets.env`.

| Secret | For | What |
|---|---|---|
| `PIPO_SAP_DEMO_LANDSCAPE_AZURE_CLIENT_ID` | the landscape | azure client id |
| `PIPO_SAP_DEMO_LANDSCAPE_AZURE_TENANT_ID` | the landscape | azure tenant id |
| `PIPO_SAP_DEMO_LANDSCAPE_AZURE_SUBSCRIPTION_ID` | the landscape | azure subscription id |
| `PIPO_SAP_DEMO_LANDSCAPE_AZURE_RG_NAME` | the landscape | azure rg name |
| `PIPO_SAP_DEMO_LANDSCAPE_AZURE_REGION` | the landscape | azure region |
| `PIPO_SAP_DEMO_LANDSCAPE_AZURE_LOGICAPP_PLAN` | the landscape | azure logicapp plan |
| `PIPO_SAP_DEMO_LANDSCAPE_AZURE_SERVICEBUS_SKU` | the landscape | azure servicebus sku |
| `PIPO_SAP_DEMO_LANDSCAPE_AZURE_SERVICEBUS_NAMESPACE` | the landscape | azure servicebus namespace |
| `PIPO_SAP_DEMO_LANDSCAPE_AZURE_APIM_NAME` | the landscape | API Management (optional) |
| `PIPO_SAP_DEMO_LANDSCAPE_SI_CUSTOMERLOOKUP_OUT_AZURE_SUBNET_ID` | SI_CustomerLookup_Out | its subnet (optional: the private network) |
| `PIPO_SAP_DEMO_LANDSCAPE_SI_CUSTOMERLOOKUP_OUT_Receiver_Url` | SI_CustomerLookup_Out | app setting `Receiver_Url` |
| `PIPO_SAP_DEMO_LANDSCAPE_SI_CUSTOMERLOOKUP_OUT_Receiver_SoapAction` | SI_CustomerLookup_Out | app setting `Receiver_SoapAction` |
| `PIPO_SAP_DEMO_LANDSCAPE_SI_CUSTOMERLOOKUP_OUT_Receiver_User` | SI_CustomerLookup_Out | app setting `Receiver_User` |
| `PIPO_SAP_DEMO_LANDSCAPE_SI_CUSTOMERLOOKUP_OUT_Receiver_Password` | SI_CustomerLookup_Out | a Key Vault reference (secret `si-customerlookup-out--receiver-password`) |
| `PIPO_SAP_DEMO_LANDSCAPE_SI_PRICEUPDATE_OUT_AZURE_SUBNET_ID` | SI_PriceUpdate_Out | its subnet (optional: the private network) |
| `PIPO_SAP_DEMO_LANDSCAPE_SI_PRICEUPDATE_OUT_ServiceBusConnection` | SI_PriceUpdate_Out | leave unset (the deploy makes it) |
| `PIPO_SAP_DEMO_LANDSCAPE_SI_PRICEUPDATE_OUT_StoresReceiver__Url` | SI_PriceUpdate_Out | app setting `StoresReceiver__Url` |
| `PIPO_SAP_DEMO_LANDSCAPE_SI_PRICEUPDATE_OUT_StoresReceiver__SoapAction` | SI_PriceUpdate_Out | app setting `StoresReceiver__SoapAction` |
| `PIPO_SAP_DEMO_LANDSCAPE_SI_PRICEUPDATE_OUT_StoresReceiver__TimeoutSeconds` | SI_PriceUpdate_Out | app setting `StoresReceiver__TimeoutSeconds` |
| `PIPO_SAP_DEMO_LANDSCAPE_SI_PRICEUPDATE_OUT_StoresReceiver__User` | SI_PriceUpdate_Out | app setting `StoresReceiver__User` |
| `PIPO_SAP_DEMO_LANDSCAPE_SI_PRICEUPDATE_OUT_StoresReceiver__Password` | SI_PriceUpdate_Out | a Key Vault reference (secret `si-priceupdate-out--storesreceiver--password`) |
