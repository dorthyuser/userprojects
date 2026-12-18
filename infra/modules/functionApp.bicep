// One migrated interface on Azure Functions — Flex Consumption, .NET isolated (written by AI2Dev; a module of
// infra/main.bicep). The app gets: HTTPS only and TLS 1.2; its own storage, reached with its managed identity (no
// account key: the storage allows none); Application Insights in the interfaces' shared workspace; the subnet, when the
// platform has the private network (all its calls go out through the NAT gateway's fixed IP); the app settings the
// code reads; and the roles its settings need — Key Vault secrets for the passwords, Blob for a file receiver's storage.
// Its code comes after, by the workflow's zip deploy.
param name string
param location string = resourceGroup().location
param tags object
param storageAccountName string
param workspaceId string

@description('The subnet (delegated to Microsoft.App/environments) the app joins; empty: none')
param subnetId string = ''

@description('The app settings the code reads (the empty ones left out by main.bicep)')
@secure()
param settings object

@description('The Key Vault the passwords are in (Key Vault references in the settings); empty: none')
param keyVaultName string = ''

@description('Service Bus: { namespace, queue } — the queue\'s send/listen rule; queue empty: the namespace\'s rule (JMS queues). {} for none')
param serviceBus object = {}

@description('A storage account the code reads or writes with its identity (a file receiver\'s); empty: none')
param dataStorageAccountName string = ''

@description('The .NET version (Flex Consumption: dotnet-isolated)')
param runtimeVersion string = '10.0'
param maximumInstanceCount int = 100
param instanceMemoryMB int = 2048

var blobDataOwner = 'b7e6dc6d-f1e8-4753-8033-0f276bb0955b'
var blobDataContributor = 'ba92f5b4-2d11-453d-a403-e96b0029c9fe'
var queueDataContributor = '974c5e8b-45b9-4653-ba55-5f855dd0fb88'
var keyVaultSecretsUser = '4633458b-17de-408a-b874-0445c86b69e6'
var packageContainer = 'app-package'

resource storage 'Microsoft.Storage/storageAccounts@2023-05-01' = {
  name: storageAccountName
  location: location
  tags: tags
  sku: { name: 'Standard_LRS' }
  kind: 'StorageV2'
  properties: {
    minimumTlsVersion: 'TLS1_2'
    allowBlobPublicAccess: false
    allowSharedKeyAccess: false
    defaultToOAuthAuthentication: true
    supportsHttpsTrafficOnly: true
  }
}

resource blobs 'Microsoft.Storage/storageAccounts/blobServices@2023-05-01' = {
  parent: storage
  name: 'default'
}

resource package 'Microsoft.Storage/storageAccounts/blobServices/containers@2023-05-01' = {
  parent: blobs
  name: packageContainer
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

resource plan 'Microsoft.Web/serverfarms@2024-04-01' = {
  name: 'plan-${name}'
  location: location
  tags: tags
  kind: 'functionapp'
  sku: { tier: 'FlexConsumption', name: 'FC1' }
  properties: { reserved: true }
}

resource app 'Microsoft.Web/sites@2024-04-01' = {
  name: name
  location: location
  tags: tags
  kind: 'functionapp,linux'
  identity: { type: 'SystemAssigned' }
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    virtualNetworkSubnetId: empty(subnetId) ? null : subnetId
    siteConfig: {
      minTlsVersion: '1.2'
    }
    functionAppConfig: {
      deployment: {
        storage: {
          type: 'blobContainer'
          value: '${storage.properties.primaryEndpoints.blob}${packageContainer}'
          authentication: { type: 'SystemAssignedIdentity' }
        }
      }
      scaleAndConcurrency: {
        maximumInstanceCount: maximumInstanceCount
        instanceMemoryMB: instanceMemoryMB
      }
      runtime: { name: 'dotnet-isolated', version: runtimeVersion }
    }
  }
}

// The app's own storage: the host's (AzureWebJobsStorage) and the code package's, with its identity
resource ownBlob 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storage.id, app.id, blobDataOwner)
  scope: storage
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', blobDataOwner)
    principalId: app.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

resource ownQueue 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storage.id, app.id, queueDataContributor)
  scope: storage
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', queueDataContributor)
    principalId: app.identity.principalId
    principalType: 'ServicePrincipal'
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

// ServiceBusConnection: the queue's send/listen rule (the namespace's for JMS queues) — as the CLI deploy sets it
var withServiceBus = !empty(serviceBus)
var serviceBusRule = withServiceBus ? (empty(serviceBus.queue)
  ? resourceId('Microsoft.ServiceBus/namespaces/authorizationRules', serviceBus.namespace, 'function')
  : resourceId('Microsoft.ServiceBus/namespaces/queues/authorizationRules', serviceBus.namespace, serviceBus.queue, 'function')) : ''

resource appSettings 'Microsoft.Web/sites/config@2024-04-01' = {
  parent: app
  name: 'appsettings'
  properties: union({
    AzureWebJobsStorage__accountName: storage.name
    APPLICATIONINSIGHTS_CONNECTION_STRING: insights.properties.ConnectionString
  }, withServiceBus ? { ServiceBusConnection: listKeys(serviceBusRule, '2024-01-01').primaryConnectionString } : {}, settings)
  dependsOn: [ ownBlob, ownQueue, passwords, dataBlob, package ]
}

output name string = app.name
output hostName string = app.properties.defaultHostName
output principalId string = app.identity.principalId
