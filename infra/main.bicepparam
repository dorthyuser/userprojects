using 'main.bicep'

// The values of the landscape's deploy (written by AI2Dev). The workflow puts them in its environment: the platform's
// from the setup's deployment stack (.github/scripts/ai2dev-platform-env.sh), each interface's settings from the
// repository secrets of this branch. To run it yourself: set the same variables, then the commands in README.md.
param keyVaultName = readEnvironmentVariable('AI2DEV_KEY_VAULT')
param subnetIds = json(readEnvironmentVariable('AI2DEV_SUBNET_IDS', '{}'))
param serviceBusSku = readEnvironmentVariable('AI2DEV_SERVICEBUS_SKU', 'Standard')

param settings_si_customerlookup_out = {
  Receiver_Url: readEnvironmentVariable('PIPO4B_SI_CUSTOMERLOOKUP_OUT_Receiver_Url', '')
  Receiver_SoapAction: readEnvironmentVariable('PIPO4B_SI_CUSTOMERLOOKUP_OUT_Receiver_SoapAction', '')
  Receiver_User: readEnvironmentVariable('PIPO4B_SI_CUSTOMERLOOKUP_OUT_Receiver_User', '')
}

param settings_si_priceupdate_out = {
  StoresReceiver__Url: readEnvironmentVariable('PIPO4B_SI_PRICEUPDATE_OUT_StoresReceiver__Url', '')
  StoresReceiver__SoapAction: readEnvironmentVariable('PIPO4B_SI_PRICEUPDATE_OUT_StoresReceiver__SoapAction', '')
  StoresReceiver__User: readEnvironmentVariable('PIPO4B_SI_PRICEUPDATE_OUT_StoresReceiver__User', '')
  StoresReceiver__TimeoutSeconds: readEnvironmentVariable('PIPO4B_SI_PRICEUPDATE_OUT_StoresReceiver__TimeoutSeconds', '')
}
