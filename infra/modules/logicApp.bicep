// One migrated interface on Azure Logic Apps Standard (written by AI2Dev; a module of infra/main.bicep), on the
// interfaces' shared Workflow Standard plan (Windows). The site's settings are the ones the CLI deploy proved (10–11 Dec):
// the Workflows extension bundle, the host settings Microsoft gives for .NET 10 local functions, the content share in
// its own storage; HTTPS only, TLS 1.2, FTP off; Application Insights; the workflows' runs kept although they are
// stateless (run history: the portal shows each run's steps); the subnet with all outbound traffic through it when the
// platform has the private network; the app settings the workflow reads; Key Vault secrets for its passwords.
// Its workflows and local functions come after, by the workflow's zip deploy.
param name string
param location string = resourceGroup().location
param tags object
param planId string
param storageAccountName string
param workspaceId string

@description('The subnet (delegated to Microsoft.Web/serverFarms) the app joins; empty: none')
param subnetId string = ''

@description('The app settings the workflow reads (the empty ones left out by main.bicep)')
@secure()
param settings object

@description('The Key Vault the passwords are in (Key Vault references in the settings); empty: none')
param keyVaultName string = ''

@description('A storage account the workflow reads or writes with its identity; empty: none')
param dataStorageAccountName string = ''

@description('The workflows whose runs are kept (run history of stateless workflows)')
param workflows array = []

var blobDataContributor = 'ba92f5b4-2d11-453d-a403-e96b0029c9fe'
var keyVaultSecretsUser = '4633458b-17de-408a-b874-0445c86b69e6'

// The Logic Apps host keeps its state and content share in this account: with its key (Azure Files needs one)
resource storage 'Microsoft.Storage/storageAccounts@2023-05-01' = {
  name: storageAccountName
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

resource insights 'Microsoft.Insights/components@2020-02-02' = {
  name: name
  location: location
  tags: tags
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: workspaceId
  }
}

var storageConnection = 'DefaultEndpointsProtocol=https;AccountName=${storage.name};AccountKey=${storage.listKeys().keys[0].value};EndpointSuffix=${environment().suffixes.storage}'
// The host's settings (the storage key and Application Insights are known only while deploying, so they are listed
// one by one), then the workflows' run history and the workflow's own settings
var runHistory = toObject(workflows, w => 'Workflows.${w}.OperationOptions', w => 'WithStatelessRunHistory')
var workflowSettings = map(items(union(runHistory, settings)), s => { name: s.key, value: s.value })

resource app 'Microsoft.Web/sites@2024-04-01' = {
  name: name
  location: location
  tags: tags
  kind: 'functionapp,workflowapp'
  identity: { type: 'SystemAssigned' }
  properties: {
    serverFarmId: planId
    httpsOnly: true
    virtualNetworkSubnetId: empty(subnetId) ? null : subnetId
    vnetRouteAllEnabled: !empty(subnetId)
    siteConfig: {
      minTlsVersion: '1.2'
      ftpsState: 'Disabled'
      use32BitWorkerProcess: false
      appSettings: concat([
        { name: 'APP_KIND', value: 'workflowApp' }
        { name: 'FUNCTIONS_EXTENSION_VERSION', value: '~4' }
        { name: 'FUNCTIONS_WORKER_RUNTIME', value: 'dotnet' }
        { name: 'FUNCTIONS_INPROC_NET8_ENABLED', value: '1' }
        { name: 'LOGIC_APPS_CUSTOMCODE_DOTNETVERSION', value: 'net10.0' }
        { name: 'AzureWebJobsFeatureFlags', value: 'EnableMultiLanguageWorker' }
        { name: 'AzureFunctionsJobHost__extensionBundle__id', value: 'Microsoft.Azure.Functions.ExtensionBundle.Workflows' }
        { name: 'AzureFunctionsJobHost__extensionBundle__version', value: '[1.*, 2.0.0)' }
        { name: 'AzureWebJobsStorage', value: storageConnection }
        { name: 'WEBSITE_CONTENTAZUREFILECONNECTIONSTRING', value: storageConnection }
        { name: 'WEBSITE_CONTENTSHARE', value: toLower(name) }
        { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: insights.properties.ConnectionString }
      ], workflowSettings)
    }
  }
}

resource vault 'Microsoft.KeyVault/vaults@2023-07-01' existing = if (!empty(keyVaultName)) {
  name: keyVaultName
}

resource passwords 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (!empty(keyVaultName)) {
  name: guid(resourceId('Microsoft.KeyVault/vaults', keyVaultName), app.id, keyVaultSecretsUser)
  scope: vault
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', keyVaultSecretsUser)
    principalId: app.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

resource dataStorage 'Microsoft.Storage/storageAccounts@2023-05-01' existing = if (!empty(dataStorageAccountName)) {
  name: dataStorageAccountName
}

resource dataBlob 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (!empty(dataStorageAccountName)) {
  name: guid(resourceId('Microsoft.Storage/storageAccounts', dataStorageAccountName), app.id, blobDataContributor)
  scope: dataStorage
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', blobDataContributor)
    principalId: app.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

output name string = app.name
output hostName string = app.properties.defaultHostName
output principalId string = app.identity.principalId
