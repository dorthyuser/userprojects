// The migrated SAP CPI flows of the branch cpi-clinical of dorthyuser/userprojects on Azure (written by AI2Dev at every commit): one
// Function app per flow, deployed by .github/workflows/ai2dev-cpi-deploy.yaml. The values come from the GitHub secrets
// and variables, through main.bicepparam; where none is set, the value CPI has.
targetScope = 'resourceGroup'

param location string = resourceGroup().location

@description('Fetch study information data from Clinical study API: its settings from the GitHub secrets and variables')
@secure()
param settings_fetch_study_information_data object

@description('Receive IRT Actuals Data from IRT during a clinical study: its settings from the GitHub secrets and variables')
@secure()
param settings_receive_irt_actuals_data_from object

@description('Receive IRT Master data from IRT during a clinical study: its settings from the GitHub secrets and variables')
@secure()
param settings_receive_irt_master_data_from_irt object

var tags = {
  'ai2dev-repo': 'dorthyuser/userprojects'
  'ai2dev-branch': 'cpi-clinical'
  'ai2dev-project': 'Clinical_Supply_IRT'
}
var deployId = take(uniqueString(resourceGroup().id, 'dorthyuser/userprojects', 'cpi-clinical'), 8)

// A setting whose secret or variable is not set is left out
func given(settings object) object => toObject(filter(items(settings), s => !empty(s.value)), s => s.key, s => s.value)

resource workspace 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: 'log-cpi-clinical-supply-irt-${deployId}'
  location: location
  tags: tags
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
  }
}

// The flows' data stores and variables: one account for all of them, as a global data store is shared
resource dataStorage 'Microsoft.Storage/storageAccounts@2023-05-01' = {
  name: 'stcpidata${deployId}'
  location: location
  tags: tags
  sku: { name: 'Standard_LRS' }
  kind: 'StorageV2'
  properties: {
    minimumTlsVersion: 'TLS1_2'
    allowBlobPublicAccess: false
    supportsHttpsTrafficOnly: true
  }
}
var dataConnection = 'DefaultEndpointsProtocol=https;AccountName=${dataStorage.name};AccountKey=${dataStorage.listKeys().keys[0].value};EndpointSuffix=${environment().suffixes.storage}'

// Fetch study information data from Clinical study API (folder Fetch_study_information_data_from_Clinical_study_API)
var id_fetch_study_information_data = take(uniqueString(resourceGroup().id, 'dorthyuser/userprojects', 'cpi-clinical', 'Fetch_study_information_data_from_Clinical_study_API'), 8)
module app_fetch_study_information_data 'modules/functionApp.bicep' = {
  name: 'ai2dev-cpi-fetch-study-information-data'
  params: {
    name: 'fn-fetch-study-information-data-${id_fetch_study_information_data}'
    location: location
    tags: union(tags, { 'ai2dev-folder': 'Fetch_study_information_data_from_Clinical_study_API' })
    storageAccountName: 'stfetchstudyinfo${id_fetch_study_information_data}'
    workspaceId: workspace.id
    settings: union({
      // As CPI has them
      FlowParameters__CredentialName: 'CREDENTIAL_NAME'
    }, given(settings_fetch_study_information_data), {
      DataStore__ConnectionString: dataConnection
      AI2DEV_CHECK_TARGETS: '[{"kind":"token","name":"ClinicalStudyApiOAuthOptions","url":"ClinicalStudyApiOAuthOptions__TokenUrl","user":"ClinicalStudyApiOAuthOptions__ClientId","key":"ClinicalStudyApiOAuthOptions__ClientSecret","scope":"ClinicalStudyApiOAuthOptions__Scope","inHeader":"ClinicalStudyApiOAuthOptions__CredentialsInHeader"},{"kind":"system","name":"FlowParameters__ODataEndpoint","url":"FlowParameters__ODataEndpoint"},{"kind":"system","name":"FlowParameters__HttpEndpoint","url":"FlowParameters__HttpEndpoint"}]'
    })
  }
}

// Receive IRT Actuals Data from IRT during a clinical study (folder Receive_IRT_Actuals_Data_from_IRT_during_a_clinical_study)
var id_receive_irt_actuals_data_from = take(uniqueString(resourceGroup().id, 'dorthyuser/userprojects', 'cpi-clinical', 'Receive_IRT_Actuals_Data_from_IRT_during_a_clinical_study'), 8)
module app_receive_irt_actuals_data_from 'modules/functionApp.bicep' = {
  name: 'ai2dev-cpi-receive-irt-actuals-data-from'
  params: {
    name: 'fn-receive-irt-actuals-data-from-${id_receive_irt_actuals_data_from}'
    location: location
    tags: union(tags, { 'ai2dev-folder': 'Receive_IRT_Actuals_Data_from_IRT_during_a_clinical_study' })
    storageAccountName: 'streceiveirtactu${id_receive_irt_actuals_data_from}'
    workspaceId: workspace.id
    settings: union({
      // As CPI has them
      FlowParameters__CredentialName: 'CREDENTIAL_NAME'
    }, given(settings_receive_irt_actuals_data_from), {
      DataStore__ConnectionString: dataConnection
      AI2DEV_CHECK_TARGETS: '[{"kind":"token","name":"ODataReceiverOAuth2","url":"ODataReceiverOAuth2__TokenUrl","user":"ODataReceiverOAuth2__ClientId","key":"ODataReceiverOAuth2__ClientSecret","scope":"ODataReceiverOAuth2__Scope","inHeader":"ODataReceiverOAuth2__CredentialsInHeader"},{"kind":"system","name":"FlowParameters__CloudIrtaActualEndpoint","url":"FlowParameters__CloudIrtaActualEndpoint"},{"kind":"system","name":"FlowParameters__HttpEndpoint","url":"FlowParameters__HttpEndpoint"}]'
    })
  }
}

// Receive IRT Master data from IRT during a clinical study (folder Receive_IRT_Master_data_from_IRT_during_a_clinical_study)
var id_receive_irt_master_data_from_irt = take(uniqueString(resourceGroup().id, 'dorthyuser/userprojects', 'cpi-clinical', 'Receive_IRT_Master_data_from_IRT_during_a_clinical_study'), 8)
module app_receive_irt_master_data_from_irt 'modules/functionApp.bicep' = {
  name: 'ai2dev-cpi-receive-irt-master-data-from-irt'
  params: {
    name: 'fn-receive-irt-master-data-from-irt-${id_receive_irt_master_data_from_irt}'
    location: location
    tags: union(tags, { 'ai2dev-folder': 'Receive_IRT_Master_data_from_IRT_during_a_clinical_study' })
    storageAccountName: 'streceiveirtmast${id_receive_irt_master_data_from_irt}'
    workspaceId: workspace.id
    settings: union({
      // As CPI has them
      FlowParameters__CredentialName: 'CREDENTIAL_NAME'
    }, given(settings_receive_irt_master_data_from_irt), {
      DataStore__ConnectionString: dataConnection
      AI2DEV_CHECK_TARGETS: '[{"kind":"token","name":"ODataReceiverOAuthOptions","url":"ODataReceiverOAuthOptions__TokenUrl","user":"ODataReceiverOAuthOptions__ClientId","key":"ODataReceiverOAuthOptions__ClientSecret","scope":"ODataReceiverOAuthOptions__Scope","inHeader":"ODataReceiverOAuthOptions__CredentialsInHeader"},{"kind":"system","name":"FlowParameters__ODataEndpoint","url":"FlowParameters__ODataEndpoint"},{"kind":"system","name":"FlowParameters__HttpEndpoint","url":"FlowParameters__HttpEndpoint"}]'
    })
  }
}

output apps array = [
  { folder: 'Fetch_study_information_data_from_Clinical_study_API', name: app_fetch_study_information_data.outputs.name, address: 'https://${app_fetch_study_information_data.outputs.hostName}' }
  { folder: 'Receive_IRT_Actuals_Data_from_IRT_during_a_clinical_study', name: app_receive_irt_actuals_data_from.outputs.name, address: 'https://${app_receive_irt_actuals_data_from.outputs.hostName}' }
  { folder: 'Receive_IRT_Master_data_from_IRT_during_a_clinical_study', name: app_receive_irt_master_data_from_irt.outputs.name, address: 'https://${app_receive_irt_master_data_from_irt.outputs.hostName}' }
]
