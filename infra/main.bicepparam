using 'main.bicep'

// The values of the deploy (written by AI2Dev at every commit): the workflow puts the GitHub secrets and variables of
// these names in its environment
param location = readEnvironmentVariable('AI2DEV_LOCATION')

param settings_create_sales_order_in_s4hana = {
  S4HanaCredential__User: readEnvironmentVariable('CREATE_SALES_ORDER_IN_S4HANA_S4HanaCredential__User', '')
  S4HanaCredential__Password: readEnvironmentVariable('CREATE_SALES_ORDER_IN_S4HANA_S4HanaCredential__Password', '')
  SalesOrderFlow__S4HanaSalesOrderAddress: readEnvironmentVariable('CREATE_SALES_ORDER_IN_S4HANA_SalesOrderFlow__S4HanaSalesOrderAddress', '')
  SalesOrderFlow__SalesOrganization: readEnvironmentVariable('CREATE_SALES_ORDER_IN_S4HANA_SalesOrderFlow__SalesOrganization', '')
  SalesOrderFlow__DistributionChannel: readEnvironmentVariable('CREATE_SALES_ORDER_IN_S4HANA_SalesOrderFlow__DistributionChannel', '')
  SalesOrderFlow__Division: readEnvironmentVariable('CREATE_SALES_ORDER_IN_S4HANA_SalesOrderFlow__Division', '')
}

param settings_customer_lookup_from_s4hana = {
  S4HanaCredentialOptions__User: readEnvironmentVariable('CUSTOMER_LOOKUP_FROM_S4HANA_S4HanaCredentialOptions__User', '')
  S4HanaCredentialOptions__Password: readEnvironmentVariable('CUSTOMER_LOOKUP_FROM_S4HANA_S4HanaCredentialOptions__Password', '')
  S4HanaOptions__BusinessPartnerAddress: readEnvironmentVariable('CUSTOMER_LOOKUP_FROM_S4HANA_S4HanaOptions__BusinessPartnerAddress', '')
  S4HanaOptions__CredentialName: readEnvironmentVariable('CUSTOMER_LOOKUP_FROM_S4HANA_S4HanaOptions__CredentialName', '')
}

param settings_customer_orders_from_s4hana = {
  FlowParameters__S4HanaSalesOrderAddress: readEnvironmentVariable('CUSTOMER_ORDERS_FROM_S4HANA_FlowParameters__S4HanaSalesOrderAddress', '')
  FlowParameters__S4HanaCredential: readEnvironmentVariable('CUSTOMER_ORDERS_FROM_S4HANA_FlowParameters__S4HanaCredential', '')
  S4HanaCredential__User: readEnvironmentVariable('CUSTOMER_ORDERS_FROM_S4HANA_S4HanaCredential__User', '')
  S4HanaCredential__Password: readEnvironmentVariable('CUSTOMER_ORDERS_FROM_S4HANA_S4HanaCredential__Password', '')
}
