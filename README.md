# sap-demo-landscape-3 — the SAP PI/PO landscape on Azure (Bicep deploy)

Migrated by AI2Dev from the SAP PI/PO export **sap-demo-landscape-3**: 2 interfaces, each in its own folder, deployed
together into one Azure resource group — as **infrastructure as code (Bicep)** — by `.github/workflows/ai2dev-landscape.yaml` on every push to
`pipo-sap-demo3-bicep`.

| Interface | What it does | On Azure | Folder | Replay against PI/PO |
|---|---|---|---|---|
| SI_CustomerLookup_Out | Customer lookup from the CRM | Logic App | [SI_CustomerLookup_Out](SI_CustomerLookup_Out) | not replayed |
| SI_PriceUpdate_Out | Price updates from ERP to the stores, in order | Azure Function | [SI_PriceUpdate_Out](SI_PriceUpdate_Out) | not replayed |

## Put it on Azure: three steps, once

1. **Azure** — someone with Owner on the subscription, in Azure Cloud Shell (Bash). With AI2Dev's **Download setup
   (zip)** (no GitHub access needed): upload `ai2dev-setup-sap-demo-landscape-3.zip` (Cloud Shell → Manage files → Upload), then
   ```bash
   unzip -o ai2dev-setup-sap-demo-landscape-3.zip
   code ai2dev-setup-sap-demo-landscape-3/setup/platform.bicepparam   # set the values marked ← (Key Vault's name, the network, API Management)
   bash ai2dev-setup-sap-demo-landscape-3/setup/azure-setup.sh
   ```
   or from a clone of this branch: `git clone -b pipo-sap-demo3-bicep https://github.com/dorthyuser/userprojects.git && cd userprojects`, set
   the values in `setup/platform.bicepparam`, `bash setup/azure-setup.sh`.
   It checks the values, makes the **platform** — the deployment stack `ai2dev-platform-sap-demo-landscape-3`, protected from deletion:
   the deploy identity (trusted by this branch only), Key Vault, the network and its one outbound IP, API Management —
   asks for the receivers' passwords (typed hidden, twice) into Key Vault, and writes `github-secrets.env` and
   `github-variables.env`.
2. **GitHub** — the repository's owner or an admin: confirm the addresses in `github-variables.env`, set every
   `<replace>`, then `gh secret set -f github-secrets.env -R dorthyuser/userprojects` (the Azure sign-in's three IDs) and
   `gh variable set -f github-variables.env -R dorthyuser/userprojects` (the resource group, the settings), and run the
   workflow again (Actions → AI2Dev landscape → Re-run all jobs). No password goes to GitHub.
3. **The connected systems** — [`setup/sap-connection.md`](setup/sap-connection.md): what the SAP team and the other
   systems' teams configure (allow the outbound IP the setup printed), then the test and the cut-over.

## What the workflow does on each push

1. Reads the platform's values, checks the Bicep files and shows **what the deploy changes** (what-if, in the run's summary).
2. Deploys `infra/main.bicep` as the **deployment stack** `ai2dev-sap-demo-landscape-3`: each interface's app (Functions on Flex
   Consumption, Logic Apps on a Workflow Standard plan — run history on), its storage, Application Insights, its roles,
   Service Bus and the asynchronous interfaces' queues, the subnet when the platform has the network.
3. Builds and deploys each interface's code (one job each).
4. Routes PI/PO's addresses in API Management to the interfaces — SI_CustomerLookup_Out, SI_PriceUpdate_Out; the senders sign in
   with the key of the subscription `ai2dev-pipo-senders`.
5. **The checks — mandatory**: the run fails when one fails, and its summary says what and why. From inside Azure,
   without any business data:

| Check | What it proves |
|---|---|
| 1 Deploy | the stack succeeded, none of its resources failed |
| 2 App | each app runs, its functions or workflows loaded |
| 3 Key Vault | each Key Vault reference resolved — read again first (Azure keeps them up to 24 hours) |
| 4 Receiver | each receiver reached from Azure's outbound IP, TLS fine, its login not refused (the app's own check: a GET, no message) |
| 5 API Mgmt | the gateway answers with the senders' key, and every interface has its route |
| 6 Queue | each asynchronous interface's queue as it needs it; an in-order queue not stopped |

Each app has a check of its own for 4: `Ai2DevCheck` in a Function app, the workflow `ai2dev-check` in a Logic App —
added by AI2Dev, not part of the migrated interface.

## Managing the infrastructure yourself (as with Terraform)

Signed in with `az login`, from a clone of this branch, with the variables `infra/main.bicepparam` reads set (the
platform's: `bash .github/scripts/ai2dev-platform-env.sh` with `RESOURCE_GROUP` and `PLATFORM_STACK=ai2dev-platform-sap-demo-landscape-3`;
each interface's setting under its secret's name):

| Terraform | Bicep | What it does |
|---|---|---|
| `terraform init` | *(nothing; once: `az bicep install`)* | |
| `terraform validate` | `az bicep lint --file infra/main.bicep` | checks the files |
| `terraform plan` | `az deployment group what-if -g <rg> --template-file infra/main.bicep --parameters infra/main.bicepparam` | what would be created, changed, deleted — and what someone changed in the portal |
| `terraform apply` | `az stack group create -n ai2dev-sap-demo-landscape-3 -g <rg> --template-file infra/main.bicep --parameters infra/main.bicepparam --action-on-unmanage deleteResources --deny-settings-mode none` | creates or updates everything |
| `terraform state list` | `az stack group show -n ai2dev-sap-demo-landscape-3 -g <rg> --query "resources[].id"` | what the stack manages |
| `terraform destroy` | `az stack group delete -n ai2dev-sap-demo-landscape-3 -g <rg> --action-on-unmanage deleteAll` | deletes the landscape — the platform stays |

No state file: Azure is the state. The platform has its own stack (`ai2dev-platform-sap-demo-landscape-3`, protected from deletion); delete
it on purpose only — `az stack group delete -n ai2dev-platform-sap-demo-landscape-3 -g <rg> --action-on-unmanage detachAll` keeps its resources,
`deleteAll` deletes them (the outbound IP the receivers allow too).

## The repository secrets and variables

This repository holds other projects too, so every name of this branch starts with `PIPO3B_`. Secrets
are only the Azure sign-in's three IDs (`github-secrets.env`); the resource group and the interfaces' settings are
variables (`github-variables.env`) — nothing secret, and readable to check (Settings → Secrets and variables →
Actions → Variables). The passwords are in neither: they are in Key Vault.

| Name | Kind | For | What |
|---|---|---|---|
| `PIPO3B_AZURE_CLIENT_ID` | secret | the landscape | the deploy's sign-in (client id) |
| `PIPO3B_AZURE_TENANT_ID` | secret | the landscape | the deploy's sign-in (tenant id) |
| `PIPO3B_AZURE_SUBSCRIPTION_ID` | secret | the landscape | the deploy's sign-in (subscription id) |
| `PIPO3B_AZURE_RG_NAME` | variable | the landscape | the resource group |
| `PIPO3B_SI_CUSTOMERLOOKUP_OUT_Receiver_Url` | variable | SI_CustomerLookup_Out | app setting `Receiver_Url` |
| `PIPO3B_SI_CUSTOMERLOOKUP_OUT_Receiver_SoapAction` | variable | SI_CustomerLookup_Out | app setting `Receiver_SoapAction` |
| `PIPO3B_SI_CUSTOMERLOOKUP_OUT_Receiver_User` | variable | SI_CustomerLookup_Out | app setting `Receiver_User` |
| `PIPO3B_SI_PRICEUPDATE_OUT_StoresOptions__Url` | variable | SI_PriceUpdate_Out | app setting `StoresOptions__Url` |
| `PIPO3B_SI_PRICEUPDATE_OUT_StoresOptions__SoapAction` | variable | SI_PriceUpdate_Out | app setting `StoresOptions__SoapAction` |
| `PIPO3B_SI_PRICEUPDATE_OUT_StoresOptions__User` | variable | SI_PriceUpdate_Out | app setting `StoresOptions__User` |
| `PIPO3B_SI_PRICEUPDATE_OUT_StoresOptions__TimeoutSeconds` | variable | SI_PriceUpdate_Out | app setting `StoresOptions__TimeoutSeconds` |
