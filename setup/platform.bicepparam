using 'platform.bicep'

// The platform of the SAP PI/PO landscape "sap-demo-landscape-3" (written by AI2Dev). Set the values marked ←, then run
// setup/azure-setup.sh: it checks this file first, and tells you what each problem is.

param landscape = 'sap-demo-landscape-3'
param githubRepository = 'dorthyuser/userprojects'
param githubBranch = 'pipo-sap-demo3-bicep'
param credentialName = 'gh-pipo-sap-demo3-bicep'
param identityName = 'id-ai2dev-deploy-sap-demo-landscape-3'

// ← Key Vault for the receivers' passwords: 3–24 letters, digits and -, unique in Azure (an existing vault is used);
//   <abcd>: four letters of your own
param keyVaultName = 'kv-sap-demo-l-<abcd>'
param keyVaultPurgeProtection = false

// ← The private network: one fixed outbound IP for the interfaces' calls — the address the receivers' firewalls allow.
//   vnetName empty: none (the interfaces call out from Azure's shared addresses).
param vnetName = ''
param vnetAddressSpace = '10.40.0.0/16'
param natGatewayName = ''
//   To keep an address the receivers already allow: that public IP's resource ID (az network public-ip list -o table).
//   Empty: a NEW IP is made — the setup script warns, and the receivers must allow it.
param existingPublicIpId = ''
//   One free /27 per interface
param subnets = [
  { tag: 'SI_CUSTOMERLOOKUP_OUT', name: 'snet-si-customerlookup-out', prefix: '10.40.1.0/27', delegation: 'Microsoft.Web/serverFarms' }
  { tag: 'SI_PRICEUPDATE_OUT', name: 'snet-si-priceupdate-out', prefix: '10.40.1.32/27', delegation: 'Microsoft.App/environments' }
]

// ← API Management: the senders keep PI/PO's addresses, with its host. Empty: none.
param apiManagementName = ''
param apiManagementSku = 'Consumption'
param publisherEmail = ''

// Filled by setup/azure-setup.sh — leave them as they are
param ownerObjectId = readEnvironmentVariable('AI2DEV_OWNER_OBJECT_ID', '')
param keyVaultExists = bool(readEnvironmentVariable('AI2DEV_KEY_VAULT_EXISTS', 'false'))
param apiManagementExists = bool(readEnvironmentVariable('AI2DEV_APIM_EXISTS', 'false'))
