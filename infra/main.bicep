// The SAP PI/PO landscape "sap-demo-landscape-3" on Azure (written by AI2Dev, the Bicep deploy): every interface of the branch
// pipo-sap-demo3-bicep of dorthyuser/userprojects, deployed by the workflow as the deployment stack "ai2dev-sap-demo-landscape-3". The platform it stands on
// — Key Vault, the network and its outbound IP, API Management — is the setup's (setup/platform.bicep): read here, never
// changed. The values: main.bicepparam (the platform's outputs and the repository secrets, through the workflow).
targetScope = 'resourceGroup'

param location string = resourceGroup().location

@description('The platform\'s Key Vault: the receivers\' passwords')
param keyVaultName string

@description('The platform\'s subnets by interface tag; {} without the private network')
param subnetIds object = {}


@description('The Service Bus tier')
@allowed([ 'Standard', 'Premium' ])
param serviceBusSku string = 'Standard'

@description('SI_CustomerLookup_Out: its settings from the repository secrets (the empty ones left out)')
@secure()
param settings_si_customerlookup_out object

@description('SI_PriceUpdate_Out: its settings from the repository secrets (the empty ones left out)')
@secure()
param settings_si_priceupdate_out object

var tags = {
  'ai2dev-repo': 'dorthyuser/userprojects'
  'ai2dev-branch': 'pipo-sap-demo3-bicep'
  'ai2dev-landscape': 'sap-demo-landscape-3'
}
var landscapeId = take(uniqueString(resourceGroup().id, 'dorthyuser/userprojects', 'pipo-sap-demo3-bicep'), 8)

// A setting whose repository secret is empty is left out: the code's own default applies
func given(settings object) object => toObject(filter(items(settings), s => !empty(s.value)), s => s.key, s => s.value)

resource workspace 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: 'log-ai2dev-sap-demo-landscape-3-${landscapeId}'
  location: location
  tags: tags
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
  }
}

module serviceBus 'modules/serviceBus.bicep' = {
  name: 'ai2dev-service-bus'
  params: {
    name: 'sb-sap-demo-landscape-3-${landscapeId}'
    location: location
    tags: tags
    sku: serviceBusSku
    queues: [
      { name: 'pipo-si_priceupdate_out', sessions: true, maxDeliveryCount: 2000 }
    ]
    jmsQueues: [  ]
  }
}

// The Logic Apps' Workflow Standard plan (Windows), shared by the landscape's Logic Apps
resource logicAppPlan 'Microsoft.Web/serverfarms@2024-04-01' = {
  name: 'plan-la-sap-demo-landscape-3-${landscapeId}'
  location: location
  tags: tags
  kind: 'elastic'
  sku: { name: 'WS1', tier: 'WorkflowStandard' }
  properties: {
    maximumElasticWorkerCount: 20
    reserved: false
  }
}

// SI_CustomerLookup_Out (folder SI_CustomerLookup_Out): Logic App
var id_si_customerlookup_out = take(uniqueString(resourceGroup().id, 'dorthyuser/userprojects', 'pipo-sap-demo3-bicep', 'SI_CustomerLookup_Out'), 8)
module app_si_customerlookup_out 'modules/logicApp.bicep' = {
  name: 'ai2dev-si-customerlookup-out'
  params: {
    name: 'la-si-customerlookup-out-${id_si_customerlookup_out}'
    location: location
    tags: union(tags, { 'ai2dev-folder': 'SI_CustomerLookup_Out' })
    storageAccountName: 'stlasicustomerlo${id_si_customerlookup_out}'
    workspaceId: workspace.id
    subnetId: subnetIds.?SI_CUSTOMERLOOKUP_OUT ?? ''
    keyVaultName: keyVaultName
    dataStorageAccountName: ''
    planId: logicAppPlan.id
    workflows: [ 'SI_CustomerLookup_Out' ]
    settings: union(given(settings_si_customerlookup_out), {
      Receiver_Password: '@Microsoft.KeyVault(VaultName=${keyVaultName};SecretName=si-customerlookup-out--receiver-password)'
    })
  }
}

// SI_PriceUpdate_Out (folder SI_PriceUpdate_Out): Azure Function
var id_si_priceupdate_out = take(uniqueString(resourceGroup().id, 'dorthyuser/userprojects', 'pipo-sap-demo3-bicep', 'SI_PriceUpdate_Out'), 8)
module app_si_priceupdate_out 'modules/functionApp.bicep' = {
  name: 'ai2dev-si-priceupdate-out'
  params: {
    name: 'fn-si-priceupdate-out-${id_si_priceupdate_out}'
    location: location
    tags: union(tags, { 'ai2dev-folder': 'SI_PriceUpdate_Out' })
    storageAccountName: 'stsipriceupdateo${id_si_priceupdate_out}'
    workspaceId: workspace.id
    subnetId: subnetIds.?SI_PRICEUPDATE_OUT ?? ''
    keyVaultName: keyVaultName
    dataStorageAccountName: ''
    serviceBus: { namespace: serviceBus.outputs.name, queue: 'pipo-si_priceupdate_out' }
    settings: union(given(settings_si_priceupdate_out), {
      StoresOptions__Password: '@Microsoft.KeyVault(VaultName=${keyVaultName};SecretName=si-priceupdate-out--storesoptions--password)'
      AI2DEV_CHECK_TARGETS: '[{"name":"StoresOptions","url":"StoresOptions__Url","user":"StoresOptions__User","password":"StoresOptions__Password"}]'
    })
  }
}

output apps array = [
  { folder: 'SI_CustomerLookup_Out', name: app_si_customerlookup_out.outputs.name, target: 'logicApps' }
  { folder: 'SI_PriceUpdate_Out', name: app_si_priceupdate_out.outputs.name, target: 'azureFunctions' }
]
