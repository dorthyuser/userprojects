// The platform of a SAP PI/PO landscape on Azure (written by AI2Dev): what outlives every deploy of the landscape.
// Deployed ONCE by someone with Owner on the subscription — setup/azure-setup.sh makes it the deployment stack
// "ai2dev-platform-<landscape>" with deny-delete, so neither a deploy of the landscape nor its deletion touches it:
//   - the deploy identity GitHub Actions signs in as (OpenID Connect: no password or key anywhere), trusted by ONE
//     branch: Contributor on the resource group, and the right to give the interfaces' apps their data roles only;
//   - Key Vault (Azure RBAC) for the receivers' passwords — the setup script stores them, typed hidden;
//   - optionally the private network: a subnet per interface behind a NAT gateway — ONE fixed outbound IP, the address
//     the receivers' firewalls allow. existingPublicIpId keeps an address they already allow;
//   - optionally API Management (the senders keep PI/PO's addresses) and the file interfaces' storage.
// The values: setup/platform.bicepparam.
targetScope = 'resourceGroup'

@description('The region: the resource group\'s')
param location string = resourceGroup().location

@description('The landscape (the PI/PO export), for the tags')
param landscape string

@description('The GitHub repository (owner/name) and the branch the deploy identity trusts')
param githubRepository string
param githubBranch string

@description('The name of the deploy identity\'s trust (federated credential)')
param credentialName string

@description('The deploy identity (a user-assigned managed identity)')
param identityName string

@description('Key Vault for the receivers\' passwords: 3-24 letters, digits and -, unique in Azure')
@minLength(3)
@maxLength(24)
param keyVaultName string

@description('Key Vault purge protection: once on it stays on (for production)')
param keyVaultPurgeProtection bool = false

@description('Filled by the setup script: an existing vault of this name is used as it is')
param keyVaultExists bool = false

@description('Filled by the setup script: the person running it, who may store the receivers\' passwords')
param ownerObjectId string = ''

@description('The private network: a new VNet\'s name; empty for none')
param vnetName string = ''

@description('The new VNet\'s address space')
param vnetAddressSpace string = '10.40.0.0/16'

@description('The NAT gateway: one fixed outbound IP for the interfaces\' calls; empty for none')
param natGatewayName string = ''

@description('An existing public IP (its resource ID) for the NAT gateway: the address the receivers already allow. Empty: a new one')
param existingPublicIpId string = ''

@description('One subnet per interface: { tag, name, prefix, delegation }')
param subnets array = []

@description('API Management: its name, empty for none')
param apiManagementName string = ''

@description('API Management\'s tier for a new one')
@allowed([ 'Consumption', 'Developer', 'Basic', 'BasicV2', 'Standard', 'StandardV2', 'Premium' ])
param apiManagementSku string = 'Consumption'

@description('A new API Management\'s publisher e-mail')
param publisherEmail string = ''

@description('A new API Management\'s publisher name')
param publisherName string = 'AI2Dev'

@description('Filled by the setup script: an existing API Management of this name is used as it is')
param apiManagementExists bool = false

@description('The file interfaces\' storage account: its name, empty for none')
param storageAccountName string = ''

@description('The file interfaces\' containers')
param containers array = []

@description('Filled by the setup script: an existing storage account of this name is used as it is')
param storageAccountExists bool = false

var tags = {
  'ai2dev-landscape': landscape
  'ai2dev-repo': githubRepository
  'ai2dev-branch': githubBranch
  'ai2dev-part': 'platform'
}

// The roles the deploy may give the apps — these and no other (role definition IDs, the same in every tenant): Key
// Vault Secrets User, Storage Blob Data Owner and Contributor, Storage Queue Data Contributor, Service Bus Data Sender
// and Receiver
var dataRoles = [
  '4633458b-17de-408a-b874-0445c86b69e6'
  'b7e6dc6d-f1e8-4753-8033-0f276bb0955b'
  'ba92f5b4-2d11-453d-a403-e96b0029c9fe'
  '974c5e8b-45b9-4653-ba55-5f855dd0fb88'
  '69a216fc-b8fb-44d8-bc22-1f3c2cd27a39'
  '4f6d3b9b-027b-4f4c-9142-0e5a2a2247e0'
]
var roleList = join(dataRoles, ', ')
var assignCondition = '((!(ActionMatches{\'Microsoft.Authorization/roleAssignments/write\'})) OR (@Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {${roleList}})) AND ((!(ActionMatches{\'Microsoft.Authorization/roleAssignments/delete\'})) OR (@Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {${roleList}}))'
var contributor = 'b24988ac-6180-42a0-ab88-20f7382dd24c'
var rbacAdministrator = 'f58310d9-a9f6-439a-9e8d-f62e7b41a168'
var keyVaultSecretsOfficer = 'b86a8fe4-44ce-4948-aee5-eccb2c155cd7'

// ── The deploy identity, trusted by the branch only ──────────────────────────────────────────────────────────────────
resource identity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: identityName
  location: location
  tags: tags
}

resource trust 'Microsoft.ManagedIdentity/userAssignedIdentities/federatedIdentityCredentials@2023-01-31' = {
  parent: identity
  name: credentialName
  properties: {
    issuer: 'https://token.actions.githubusercontent.com'
    subject: 'repo:${githubRepository}:ref:refs/heads/${githubBranch}'
    audiences: [ 'api://AzureADTokenExchange' ]
  }
}

resource deployContributor 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(resourceGroup().id, identity.id, contributor)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', contributor)
    principalId: identity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

resource deployDataRoles 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(resourceGroup().id, identity.id, rbacAdministrator)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', rbacAdministrator)
    principalId: identity.properties.principalId
    principalType: 'ServicePrincipal'
    condition: assignCondition
    conditionVersion: '2.0'
  }
}

// ── Key Vault ────────────────────────────────────────────────────────────────────────────────────────────────────────
resource newKeyVault 'Microsoft.KeyVault/vaults@2023-07-01' = if (!keyVaultExists) {
  name: keyVaultName
  location: location
  tags: tags
  properties: {
    tenantId: subscription().tenantId
    sku: { family: 'A', name: 'standard' }
    enableRbacAuthorization: true
    enableSoftDelete: true
    softDeleteRetentionInDays: 90
    enablePurgeProtection: keyVaultPurgeProtection ? true : null
    publicNetworkAccess: 'Enabled'
  }
}

resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' existing = {
  name: keyVaultName
}

resource passwordsOfficer 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (!empty(ownerObjectId)) {
  name: guid(keyVault.id, ownerObjectId, keyVaultSecretsOfficer)
  scope: keyVault
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', keyVaultSecretsOfficer)
    principalId: ownerObjectId
    principalType: 'User'
  }
  dependsOn: [ newKeyVault ]
}

// ── The private network: a subnet per interface behind one NAT gateway (one fixed outbound IP) ───────────────────────
var withNetwork = !empty(vnetName)
var withNat = withNetwork && !empty(natGatewayName)
var newPublicIp = withNat && empty(existingPublicIpId)
var publicIpId = newPublicIp ? resourceId('Microsoft.Network/publicIPAddresses', 'pip-${natGatewayName}') : existingPublicIpId

resource natIp 'Microsoft.Network/publicIPAddresses@2024-05-01' = if (newPublicIp) {
  name: 'pip-${natGatewayName}'
  location: location
  tags: tags
  sku: { name: 'Standard' }
  properties: {
    publicIPAllocationMethod: 'Static'
    publicIPAddressVersion: 'IPv4'
  }
}

resource nat 'Microsoft.Network/natGateways@2024-05-01' = if (withNat) {
  name: withNat ? natGatewayName : 'none'
  location: location
  tags: tags
  sku: { name: 'Standard' }
  properties: {
    idleTimeoutInMinutes: 4
    publicIpAddresses: [ { id: publicIpId } ]
  }
  dependsOn: [ natIp ]
}

resource vnet 'Microsoft.Network/virtualNetworks@2024-05-01' = if (withNetwork) {
  name: withNetwork ? vnetName : 'none'
  location: location
  tags: tags
  properties: {
    addressSpace: { addressPrefixes: [ vnetAddressSpace ] }
    subnets: [for s in subnets: {
      name: s.name
      properties: {
        addressPrefix: s.prefix
        delegations: [ { name: 'delegation', properties: { serviceName: s.delegation } } ]
        natGateway: withNat ? { id: resourceId('Microsoft.Network/natGateways', natGatewayName) } : null
      }
    }]
  }
  dependsOn: [ nat ]
}

// ── API Management (the senders' addresses) ──────────────────────────────────────────────────────────────────────────
var withApiManagement = !empty(apiManagementName)

resource newApiManagement 'Microsoft.ApiManagement/service@2024-05-01' = if (withApiManagement && !apiManagementExists) {
  name: withApiManagement ? apiManagementName : 'none'
  location: location
  tags: tags
  sku: {
    name: apiManagementSku
    capacity: apiManagementSku == 'Consumption' ? 0 : 1
  }
  properties: {
    publisherEmail: publisherEmail
    publisherName: publisherName
  }
}

resource apiManagement 'Microsoft.ApiManagement/service@2024-05-01' existing = if (withApiManagement) {
  name: withApiManagement ? apiManagementName : 'none'
}

// ── The file interfaces' storage (an optional resource keeps a well-formed name: Azure checks it even when it is off) ─────────────────────────────────────────────────────────────────────────────────────
var withStorage = !empty(storageAccountName)

resource newStorage 'Microsoft.Storage/storageAccounts@2023-05-01' = if (withStorage && !storageAccountExists) {
  name: withStorage ? storageAccountName : 'none'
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

resource fileContainers 'Microsoft.Storage/storageAccounts/blobServices/containers@2023-05-01' = [for c in (withStorage ? containers : []): if (withStorage) {
  name: '${withStorage ? storageAccountName : 'none'}/default/${c}'
  dependsOn: [ newStorage ]
}]

// ── What the landscape's deploy and the setup script read ────────────────────────────────────────────────────────────
output clientId string = identity.properties.clientId
output tenantId string = subscription().tenantId
output subscriptionId string = subscription().subscriptionId
output keyVaultName string = keyVaultName
output natIp string = withNat ? reference(publicIpId, '2024-05-01').ipAddress : ''
output newPublicIp bool = newPublicIp
output subnetIds object = withNetwork ? toObject(subnets, s => s.tag, s => resourceId('Microsoft.Network/virtualNetworks/subnets', vnetName, s.name)) : {}
output apiManagementName string = apiManagementName
output gatewayUrl string = withApiManagement ? apiManagement!.properties.gatewayUrl : ''
output storageAccountName string = storageAccountName
