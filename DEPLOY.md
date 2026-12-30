# Deploy to Azure

Written by AI2Dev at every commit. Every push to `cpi-corvane-customer-and-order-integration` deploys the flows of this branch to Azure Functions with
[`.github/workflows/ai2dev-cpi-deploy.yaml`](.github/workflows/ai2dev-cpi-deploy.yaml): one Function app per flow, in one resource group.

| Flow | Starts | Folder |
|---|---|---|
| Create Sales Order in S4HANA | a sender calls `/http/corvane/salesorder/create` | [Create_Sales_Order_in_S4HANA](Create_Sales_Order_in_S4HANA) |
| Customer Lookup from S4HANA | a sender calls `/http/corvane/customer/lookup` | [Customer_Lookup_from_S4HANA](Customer_Lookup_from_S4HANA) |
| Customer Orders from S4HANA | a sender calls `/http/corvane/customer/orders` | [Customer_Orders_from_S4HANA](Customer_Orders_from_S4HANA) |

## 1. The Azure sign-in

In the repository: Settings → Secrets and variables → Actions → New repository secret. If the repository has these already,
there is nothing to do.

| Secret | What |
|---|---|
| `AZURE_CREDENTIALS` | the service principal as JSON: `{"clientId": "…", "clientSecret": "…", "tenantId": "…", "subscriptionId": "…"}` |
| `AZURE_RG_NAME` | the resource group; created when it is not there |
| `AZURE_REGION` | the region of a new resource group, such as `centralindia` |

Instead of `AZURE_CREDENTIALS`, the four values can be secrets of their own: `AZURE_CLIENT_ID`, `AZURE_CLIENT_SECRET`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`.
The service principal needs **Contributor** on the resource group (on the subscription when the workflow creates it):

```bash
az ad sp create-for-rbac --name ai2dev-cpi-deploy --role Contributor --scopes /subscriptions/<subscription ID>/resourceGroups/<resource group> --json-auth
```

## 2. The flows' own secrets and values

These have no value in the CPI export, and a flow is deployed when its own are set. Secrets go under **Secrets**, variables
under **Variables**:

| Name | Kind | What it is | Flow |
|---|---|---|---|
| `CREATE_SALES_ORDER_IN_S4HANA_S4HanaCredential__User` | variable | app setting `S4HanaCredential__User` | Create Sales Order in S4HANA |
| `CREATE_SALES_ORDER_IN_S4HANA_S4HanaCredential__Password` | secret | app setting `S4HanaCredential__Password` | Create Sales Order in S4HANA |
| `CUSTOMER_LOOKUP_FROM_S4HANA_S4HanaCredentialOptions__User` | variable | app setting `S4HanaCredentialOptions__User` | Customer Lookup from S4HANA |
| `CUSTOMER_LOOKUP_FROM_S4HANA_S4HanaCredentialOptions__Password` | secret | app setting `S4HanaCredentialOptions__Password` | Customer Lookup from S4HANA |
| `CUSTOMER_ORDERS_FROM_S4HANA_S4HanaCredential__User` | variable | app setting `S4HanaCredential__User` | Customer Orders from S4HANA |
| `CUSTOMER_ORDERS_FROM_S4HANA_S4HanaCredential__Password` | secret | app setting `S4HanaCredential__Password` | Customer Orders from S4HANA |

Then run the workflow again: Actions → its last run → Re-run all jobs.

## 3. The senders

A sender changes the address and the login; the message stays as it is. The run's summary shows each flow's address.

| Flow | In CPI | On Azure |
|---|---|---|
| Create Sales Order in S4HANA | `https://<CPI host>/http/corvane/salesorder/create` | `https://<its app>.azurewebsites.net/http/corvane/salesorder/create` |
| Customer Lookup from S4HANA | `https://<CPI host>/http/corvane/customer/lookup` | `https://<its app>.azurewebsites.net/http/corvane/customer/lookup` |
| Customer Orders from S4HANA | `https://<CPI host>/http/corvane/customer/orders` | `https://<its app>.azurewebsites.net/http/corvane/customer/orders` |

The login is the app's function key in the header `x-functions-key` (Azure portal → the Function app → App keys → default).

## What the workflow does

1. Creates or updates the Azure resources (`infra/main.bicep`): a Function app, a storage account and Application Insights per
   flow.
2. Builds and deploys each flow in a job of its own, only when its folder changed. One flow that fails does not stop the
   others. When this is the repository's default branch, *Run workflow* can deploy the unchanged ones too.
3. Checks that each app runs, reaches the systems it calls and gets its OAuth2 tokens. No business data is sent. The run's summary says what was found.

To remove everything from Azure: delete the resource group, when it holds nothing else.

## Values that can be changed

These have a value already. To change one, set a variable (or a secret) of this name:

| Name | Kind | What it is | Flow | Value |
|---|---|---|---|---|
| `CREATE_SALES_ORDER_IN_S4HANA_SalesOrderFlow__S4HanaSalesOrderAddress` | variable | CPI parameter `S4HANA_Sales_Order_Address` | Create Sales Order in S4HANA | `https://erp.ai2dev.com/sap/opu/odata/sap/API_SALES_ORDER_SRV` |
| `CREATE_SALES_ORDER_IN_S4HANA_SalesOrderFlow__SalesOrganization` | variable | CPI parameter `Sales_Organization` | Create Sales Order in S4HANA | `1000` |
| `CREATE_SALES_ORDER_IN_S4HANA_SalesOrderFlow__DistributionChannel` | variable | CPI parameter `Distribution_Channel` | Create Sales Order in S4HANA | `10` |
| `CREATE_SALES_ORDER_IN_S4HANA_SalesOrderFlow__Division` | variable | CPI parameter `Division` | Create Sales Order in S4HANA | `00` |
| `CUSTOMER_LOOKUP_FROM_S4HANA_S4HanaOptions__BusinessPartnerAddress` | variable | app setting `S4HanaOptions__BusinessPartnerAddress` | Customer Lookup from S4HANA | the code's own |
| `CUSTOMER_LOOKUP_FROM_S4HANA_S4HanaOptions__CredentialName` | variable | app setting `S4HanaOptions__CredentialName` | Customer Lookup from S4HANA | the code's own |
| `CUSTOMER_ORDERS_FROM_S4HANA_FlowParameters__S4HanaSalesOrderAddress` | variable | CPI parameter `S4HANA_Sales_Order_Address` | Customer Orders from S4HANA | `https://erp.ai2dev.com/sap/opu/odata/sap/API_SALES_ORDER_SRV` |
| `CUSTOMER_ORDERS_FROM_S4HANA_FlowParameters__S4HanaCredential` | variable | CPI parameter `S4HANA_Credential` | Customer Orders from S4HANA | `S4HANA_CPI_SERVICE` |
