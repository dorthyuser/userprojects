using 'main.bicep'

// The values of the interfaces' deploy (written by AI2Dev). The workflow puts them in its environment: the platform's
// from the setup's deployment stack (.github/scripts/ai2dev-platform-env.sh), each interface's settings from the
// repository secrets of this branch. To run it yourself: set the same variables, then the commands in README.md.
param keyVaultName = readEnvironmentVariable('AI2DEV_KEY_VAULT')
param subnetIds = json(readEnvironmentVariable('AI2DEV_SUBNET_IDS', '{}'))
param serviceBusSku = readEnvironmentVariable('AI2DEV_SERVICEBUS_SKU', 'Standard')

param settings_si_customerlookup_out = {
  Receiver_Url: readEnvironmentVariable('PIPO_PO1_SI_CUSTOMERLOOKUP_OUT_Receiver_Url', '')
  Receiver_SoapAction: readEnvironmentVariable('PIPO_PO1_SI_CUSTOMERLOOKUP_OUT_Receiver_SoapAction', '')
  Receiver_User: readEnvironmentVariable('PIPO_PO1_SI_CUSTOMERLOOKUP_OUT_Receiver_User', '')
}

param settings_si_priceupdate_out = {
  Receiver__Url: readEnvironmentVariable('PIPO_PO1_SI_PRICEUPDATE_OUT_Receiver__Url', '')
  Receiver__SoapAction: readEnvironmentVariable('PIPO_PO1_SI_PRICEUPDATE_OUT_Receiver__SoapAction', '')
  Receiver__User: readEnvironmentVariable('PIPO_PO1_SI_PRICEUPDATE_OUT_Receiver__User', '')
  Receiver__TimeoutSeconds: readEnvironmentVariable('PIPO_PO1_SI_PRICEUPDATE_OUT_Receiver__TimeoutSeconds', '')
}
