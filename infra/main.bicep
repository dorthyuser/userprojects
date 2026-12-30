// The migrated SAP CPI flows of the branch cpi-corvane-customer-and-order-integration of dorthyuser/userprojects on Azure (written by AI2Dev at every commit): one
// Function app per flow, deployed by .github/workflows/ai2dev-cpi-deploy.yaml. The values come from the GitHub secrets
// and variables, through main.bicepparam; where none is set, the value CPI has.
targetScope = 'resourceGroup'

param location string = resourceGroup().location

@description('Create Sales Order in S4HANA: its settings from the GitHub secrets and variables')
@secure()
param settings_create_sales_order_in_s4hana object

@description('Customer Lookup from S4HANA: its settings from the GitHub secrets and variables')
@secure()
param settings_customer_lookup_from_s4hana object

@description('Customer Orders from S4HANA: its settings from the GitHub secrets and variables')
@secure()
param settings_customer_orders_from_s4hana object

var tags = {
  'ai2dev-repo': 'dorthyuser/userprojects'
  'ai2dev-branch': 'cpi-corvane-customer-and-order-integration'
  'ai2dev-project': 'Corvane_Customer_and_Order_Integration'
}
var deployId = take(uniqueString(resourceGroup().id, 'dorthyuser/userprojects', 'cpi-corvane-customer-and-order-integration'), 8)

// A setting whose secret or variable is not set is left out
func given(settings object) object => toObject(filter(items(settings), s => !empty(s.value)), s => s.key, s => s.value)

resource workspace 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: 'log-cpi-corvane-customer-and-order-int-${deployId}'
  location: location
  tags: tags
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
  }
}

// Create Sales Order in S4HANA (folder Create_Sales_Order_in_S4HANA)
var id_create_sales_order_in_s4hana = take(uniqueString(resourceGroup().id, 'dorthyuser/userprojects', 'cpi-corvane-customer-and-order-integration', 'Create_Sales_Order_in_S4HANA'), 8)
module app_create_sales_order_in_s4hana 'modules/functionApp.bicep' = {
  name: 'ai2dev-cpi-create-sales-order-in-s4hana'
  params: {
    name: 'fn-create-sales-order-in-s4hana-${id_create_sales_order_in_s4hana}'
    location: location
    tags: union(tags, { 'ai2dev-folder': 'Create_Sales_Order_in_S4HANA' })
    storageAccountName: 'stcreatesalesord${id_create_sales_order_in_s4hana}'
    workspaceId: workspace.id
    settings: union(given(settings_create_sales_order_in_s4hana), {
      AI2DEV_CHECK_TARGETS: '[{"kind":"system","name":"SalesOrderFlow__S4HanaSalesOrderAddress","url":"SalesOrderFlow__S4HanaSalesOrderAddress"}]'
    })
  }
}

// Customer Lookup from S4HANA (folder Customer_Lookup_from_S4HANA)
var id_customer_lookup_from_s4hana = take(uniqueString(resourceGroup().id, 'dorthyuser/userprojects', 'cpi-corvane-customer-and-order-integration', 'Customer_Lookup_from_S4HANA'), 8)
module app_customer_lookup_from_s4hana 'modules/functionApp.bicep' = {
  name: 'ai2dev-cpi-customer-lookup-from-s4hana'
  params: {
    name: 'fn-customer-lookup-from-s4hana-${id_customer_lookup_from_s4hana}'
    location: location
    tags: union(tags, { 'ai2dev-folder': 'Customer_Lookup_from_S4HANA' })
    storageAccountName: 'stcustomerlookup${id_customer_lookup_from_s4hana}'
    workspaceId: workspace.id
    settings: union(given(settings_customer_lookup_from_s4hana), {
      AI2DEV_CHECK_TARGETS: '[{"kind":"system","name":"S4HanaOptions__BusinessPartnerAddress","url":"S4HanaOptions__BusinessPartnerAddress"}]'
    })
  }
}

// Customer Orders from S4HANA (folder Customer_Orders_from_S4HANA)
var id_customer_orders_from_s4hana = take(uniqueString(resourceGroup().id, 'dorthyuser/userprojects', 'cpi-corvane-customer-and-order-integration', 'Customer_Orders_from_S4HANA'), 8)
module app_customer_orders_from_s4hana 'modules/functionApp.bicep' = {
  name: 'ai2dev-cpi-customer-orders-from-s4hana'
  params: {
    name: 'fn-customer-orders-from-s4hana-${id_customer_orders_from_s4hana}'
    location: location
    tags: union(tags, { 'ai2dev-folder': 'Customer_Orders_from_S4HANA' })
    storageAccountName: 'stcustomerorders${id_customer_orders_from_s4hana}'
    workspaceId: workspace.id
    settings: union(given(settings_customer_orders_from_s4hana), {
      AI2DEV_CHECK_TARGETS: '[{"kind":"system","name":"FlowParameters__S4HanaSalesOrderAddress","url":"FlowParameters__S4HanaSalesOrderAddress"}]'
    })
  }
}

output apps array = [
  { folder: 'Create_Sales_Order_in_S4HANA', name: app_create_sales_order_in_s4hana.outputs.name, address: 'https://${app_create_sales_order_in_s4hana.outputs.hostName}' }
  { folder: 'Customer_Lookup_from_S4HANA', name: app_customer_lookup_from_s4hana.outputs.name, address: 'https://${app_customer_lookup_from_s4hana.outputs.hostName}' }
  { folder: 'Customer_Orders_from_S4HANA', name: app_customer_orders_from_s4hana.outputs.name, address: 'https://${app_customer_orders_from_s4hana.outputs.hostName}' }
]
