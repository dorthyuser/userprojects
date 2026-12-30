// One migrated CPI flow on Azure Functions — Flex Consumption, .NET isolated (written by AI2Dev; a module of
// infra/main.bicep): the app, HTTPS only with TLS 1.2, its own storage account (the host's data and the code package)
// and its Application Insights in the flows' shared workspace. Its code comes after, by the workflow. Everything here
// needs Contributor on the resource group and nothing more.
param name string
param location string = resourceGroup().location
param tags object
param storageAccountName string
param workspaceId string

@description('The app settings the code reads')
@secure()
param settings object

@description('The .NET version (Flex Consumption: dotnet-isolated)')
param runtimeVersion string = '10.0'
param maximumInstanceCount int = 100
param instanceMemoryMB int = 2048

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

var storageConnection = 'DefaultEndpointsProtocol=https;AccountName=${storage.name};AccountKey=${storage.listKeys().keys[0].value};EndpointSuffix=${environment().suffixes.storage}'

resource app 'Microsoft.Web/sites@2024-04-01' = {
  name: name
  location: location
  tags: tags
  kind: 'functionapp,linux'
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    siteConfig: {
      minTlsVersion: '1.2'
      appSettings: map(items(union({
        AzureWebJobsStorage: storageConnection
        DEPLOYMENT_STORAGE_CONNECTION_STRING: storageConnection
        APPLICATIONINSIGHTS_CONNECTION_STRING: insights.properties.ConnectionString
      }, settings)), s => { name: s.key, value: string(s.value) })
    }
    functionAppConfig: {
      deployment: {
        storage: {
          type: 'blobContainer'
          value: '${storage.properties.primaryEndpoints.blob}${packageContainer}'
          authentication: {
            type: 'StorageAccountConnectionString'
            storageAccountConnectionStringName: 'DEPLOYMENT_STORAGE_CONNECTION_STRING'
          }
        }
      }
      scaleAndConcurrency: {
        maximumInstanceCount: maximumInstanceCount
        instanceMemoryMB: instanceMemoryMB
      }
      runtime: { name: 'dotnet-isolated', version: runtimeVersion }
    }
  }
  dependsOn: [ package ]
}

output name string = app.name
output hostName string = app.properties.defaultHostName
