# Deploy to Azure

Written by AI2Dev at every commit. Every push to `cpi-clinical` deploys the flows of this branch to Azure Functions with
[`.github/workflows/ai2dev-cpi-deploy.yaml`](.github/workflows/ai2dev-cpi-deploy.yaml): one Function app per flow, in one resource group.

| Flow | Starts | Folder |
|---|---|---|
| Fetch study information data from Clinical study API | a sender calls `/http/Study/Fetch` | [Fetch_study_information_data_from_Clinical_study_API](Fetch_study_information_data_from_Clinical_study_API) |
| Receive IRT Actuals Data from IRT during a clinical study | a sender calls `/http/irtactual` | [Receive_IRT_Actuals_Data_from_IRT_during_a_clinical_study](Receive_IRT_Actuals_Data_from_IRT_during_a_clinical_study) |
| Receive IRT Master data from IRT during a clinical study | a sender calls `/http/irtMaster` | [Receive_IRT_Master_data_from_IRT_during_a_clinical_study](Receive_IRT_Master_data_from_IRT_during_a_clinical_study) |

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
| `FETCH_STUDY_INFORMATION_DATA_ClinicalStudyApiOAuthOptions__TokenUrl` | variable | app setting `ClinicalStudyApiOAuthOptions__TokenUrl` | Fetch study information data from Clinical study API |
| `FETCH_STUDY_INFORMATION_DATA_ClinicalStudyApiOAuthOptions__ClientId` | variable | app setting `ClinicalStudyApiOAuthOptions__ClientId` | Fetch study information data from Clinical study API |
| `FETCH_STUDY_INFORMATION_DATA_ClinicalStudyApiOAuthOptions__ClientSecret` | secret | app setting `ClinicalStudyApiOAuthOptions__ClientSecret` | Fetch study information data from Clinical study API |
| `FETCH_STUDY_INFORMATION_DATA_FlowParameters__ODataEndpoint` | variable | CPI parameter `OData_Endpoint` (in CPI `<Cloud_StudyAPIEndpoint>`, to fill in) | Fetch study information data from Clinical study API |
| `FETCH_STUDY_INFORMATION_DATA_FlowParameters__CredentialNameMaterial` | variable | app setting `FlowParameters__CredentialNameMaterial` | Fetch study information data from Clinical study API |
| `FETCH_STUDY_INFORMATION_DATA_FlowParameters__ApiResourcePath` | variable | CPI parameter `API_RESOURCE_PATH` (in CPI `<API_RESOURCE_PATH>`, to fill in) | Fetch study information data from Clinical study API |
| `RECEIVE_IRT_ACTUALS_DATA_FROM_FlowParameters__CloudIrtaActualEndpoint` | variable | app setting `FlowParameters__CloudIrtaActualEndpoint` | Receive IRT Actuals Data from IRT during a clinical study |
| `RECEIVE_IRT_ACTUALS_DATA_FROM_ODataReceiverOAuth2__TokenUrl` | variable | app setting `ODataReceiverOAuth2__TokenUrl` | Receive IRT Actuals Data from IRT during a clinical study |
| `RECEIVE_IRT_ACTUALS_DATA_FROM_ODataReceiverOAuth2__ClientId` | variable | app setting `ODataReceiverOAuth2__ClientId` | Receive IRT Actuals Data from IRT during a clinical study |
| `RECEIVE_IRT_ACTUALS_DATA_FROM_ODataReceiverOAuth2__ClientSecret` | secret | app setting `ODataReceiverOAuth2__ClientSecret` | Receive IRT Actuals Data from IRT during a clinical study |
| `RECEIVE_IRT_MASTER_DATA_FROM_IRT_FlowParameters__ODataEndpoint` | variable | CPI parameter `ODATA_ENDPOINT` (in CPI `<CLOUD_IRTMASTER_API_ENDPOINT>`, to fill in) | Receive IRT Master data from IRT during a clinical study |
| `RECEIVE_IRT_MASTER_DATA_FROM_IRT_ODataReceiverOAuthOptions__TokenUrl` | variable | app setting `ODataReceiverOAuthOptions__TokenUrl` | Receive IRT Master data from IRT during a clinical study |
| `RECEIVE_IRT_MASTER_DATA_FROM_IRT_ODataReceiverOAuthOptions__ClientId` | variable | app setting `ODataReceiverOAuthOptions__ClientId` | Receive IRT Master data from IRT during a clinical study |
| `RECEIVE_IRT_MASTER_DATA_FROM_IRT_ODataReceiverOAuthOptions__ClientSecret` | secret | app setting `ODataReceiverOAuthOptions__ClientSecret` | Receive IRT Master data from IRT during a clinical study |

Then run the workflow again: Actions → its last run → Re-run all jobs.

## 3. The senders

A sender changes the address and the login; the message stays as it is. The run's summary shows each flow's address.

| Flow | In CPI | On Azure |
|---|---|---|
| Fetch study information data from Clinical study API | `https://<CPI host>/http/Study/Fetch` | `https://<its app>.azurewebsites.net/http/Study/Fetch` |
| Receive IRT Actuals Data from IRT during a clinical study | `https://<CPI host>/http/irtactual` | `https://<its app>.azurewebsites.net/http/irtactual` |
| Receive IRT Master data from IRT during a clinical study | `https://<CPI host>/http/irtMaster` | `https://<its app>.azurewebsites.net/http/irtMaster` |

The login is the app's function key in the header `x-functions-key` (Azure portal → the Function app → App keys → default).

## What the workflow does

1. Creates or updates the Azure resources (`infra/main.bicep`): a Function app, a storage account and Application Insights per
   flow, and one storage account for the flows' data stores.
2. Builds and deploys each flow in a job of its own, only when its folder changed. One flow that fails does not stop the
   others. When this is the repository's default branch, *Run workflow* can deploy the unchanged ones too.
3. Checks that each app runs, reaches the systems it calls and gets its OAuth2 tokens. No business data is sent. The run's summary says what was found.

To remove everything from Azure: delete the resource group, when it holds nothing else.

## Values that can be changed

These have a value already. To change one, set a variable (or a secret) of this name:

| Name | Kind | What it is | Flow | Value |
|---|---|---|---|---|
| `FETCH_STUDY_INFORMATION_DATA_ClinicalStudyApiOAuthOptions__Scope` | variable | app setting `ClinicalStudyApiOAuthOptions__Scope` | Fetch study information data from Clinical study API | the code's own |
| `FETCH_STUDY_INFORMATION_DATA_ClinicalStudyApiOAuthOptions__CredentialsInHeader` | variable | app setting `ClinicalStudyApiOAuthOptions__CredentialsInHeader` | Fetch study information data from Clinical study API | the code's own |
| `FETCH_STUDY_INFORMATION_DATA_FlowParameters__DatastoreName` | variable | CPI parameter `DATASTORE_NAME` | Fetch study information data from Clinical study API | `DATASTORE_NAME` |
| `FETCH_STUDY_INFORMATION_DATA_FlowParameters__CredentialName` | variable | CPI parameter `CREDENTIAL_NAME` | Fetch study information data from Clinical study API | a credential's name in CPI: its login has settings of its own |
| `FETCH_STUDY_INFORMATION_DATA_FlowParameters__UserRole` | variable | CPI parameter `USER_ROLE` | Fetch study information data from Clinical study API | `ESBMessaging.send` |
| `FETCH_STUDY_INFORMATION_DATA_FlowParameters__HttpEndpoint` | variable | CPI parameter `Http_Endpoint` | Fetch study information data from Clinical study API | `/Study/Fetch` |
| `RECEIVE_IRT_ACTUALS_DATA_FROM_FlowParameters__DataStoreName` | variable | CPI parameter `DATASTORE_NAME` | Receive IRT Actuals Data from IRT during a clinical study | `DATASTORE_NAME` |
| `RECEIVE_IRT_ACTUALS_DATA_FROM_FlowParameters__HttpEndpoint` | variable | CPI parameter `HTTP_ENDPOINT` | Receive IRT Actuals Data from IRT during a clinical study | `/irtactual` |
| `RECEIVE_IRT_ACTUALS_DATA_FROM_FlowParameters__CredentialName` | variable | CPI parameter `CREDENTIAL_NAME` | Receive IRT Actuals Data from IRT during a clinical study | a credential's name in CPI: its login has settings of its own |
| `RECEIVE_IRT_ACTUALS_DATA_FROM_FlowParameters__UserRole` | variable | CPI parameter `USER_ROLE` | Receive IRT Actuals Data from IRT during a clinical study | `ESBMessaging.send` |
| `RECEIVE_IRT_ACTUALS_DATA_FROM_ODataReceiverOAuth2__Scope` | variable | app setting `ODataReceiverOAuth2__Scope` | Receive IRT Actuals Data from IRT during a clinical study | the code's own |
| `RECEIVE_IRT_ACTUALS_DATA_FROM_ODataReceiverOAuth2__CredentialsInHeader` | variable | app setting `ODataReceiverOAuth2__CredentialsInHeader` | Receive IRT Actuals Data from IRT during a clinical study | the code's own |
| `RECEIVE_IRT_MASTER_DATA_FROM_IRT_FlowParameters__DataStoreName` | variable | CPI parameter `DATASTORE_NAME` | Receive IRT Master data from IRT during a clinical study | `DATASTORE_NAME` |
| `RECEIVE_IRT_MASTER_DATA_FROM_IRT_FlowParameters__HttpEndpoint` | variable | CPI parameter `HTTP_ENDPOINT` | Receive IRT Master data from IRT during a clinical study | `/irtMaster` |
| `RECEIVE_IRT_MASTER_DATA_FROM_IRT_FlowParameters__CredentialName` | variable | CPI parameter `CREDENTIAL_NAME` | Receive IRT Master data from IRT during a clinical study | a credential's name in CPI: its login has settings of its own |
| `RECEIVE_IRT_MASTER_DATA_FROM_IRT_FlowParameters__UserRole` | variable | CPI parameter `USER_ROLE` | Receive IRT Master data from IRT during a clinical study | `ESBMessaging.send` |
| `RECEIVE_IRT_MASTER_DATA_FROM_IRT_ODataReceiverOAuthOptions__Scope` | variable | app setting `ODataReceiverOAuthOptions__Scope` | Receive IRT Master data from IRT during a clinical study | the code's own |
| `RECEIVE_IRT_MASTER_DATA_FROM_IRT_ODataReceiverOAuthOptions__CredentialsInHeader` | variable | app setting `ODataReceiverOAuthOptions__CredentialsInHeader` | Receive IRT Master data from IRT during a clinical study | the code's own |
