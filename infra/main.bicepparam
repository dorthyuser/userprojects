using 'main.bicep'

// The values of the deploy (written by AI2Dev at every commit): the workflow puts the GitHub secrets and variables of
// these names in its environment
param location = readEnvironmentVariable('AI2DEV_LOCATION')

param settings_fetch_study_information_data = {
  ClinicalStudyApiOAuthOptions__TokenUrl: readEnvironmentVariable('FETCH_STUDY_INFORMATION_DATA_ClinicalStudyApiOAuthOptions__TokenUrl', '')
  ClinicalStudyApiOAuthOptions__ClientId: readEnvironmentVariable('FETCH_STUDY_INFORMATION_DATA_ClinicalStudyApiOAuthOptions__ClientId', '')
  ClinicalStudyApiOAuthOptions__ClientSecret: readEnvironmentVariable('FETCH_STUDY_INFORMATION_DATA_ClinicalStudyApiOAuthOptions__ClientSecret', '')
  ClinicalStudyApiOAuthOptions__Scope: readEnvironmentVariable('FETCH_STUDY_INFORMATION_DATA_ClinicalStudyApiOAuthOptions__Scope', '')
  ClinicalStudyApiOAuthOptions__CredentialsInHeader: readEnvironmentVariable('FETCH_STUDY_INFORMATION_DATA_ClinicalStudyApiOAuthOptions__CredentialsInHeader', '')
  FlowParameters__ODataEndpoint: readEnvironmentVariable('FETCH_STUDY_INFORMATION_DATA_FlowParameters__ODataEndpoint', '')
  FlowParameters__DatastoreName: readEnvironmentVariable('FETCH_STUDY_INFORMATION_DATA_FlowParameters__DatastoreName', '')
  FlowParameters__CredentialName: readEnvironmentVariable('FETCH_STUDY_INFORMATION_DATA_FlowParameters__CredentialName', '')
  FlowParameters__CredentialNameMaterial: readEnvironmentVariable('FETCH_STUDY_INFORMATION_DATA_FlowParameters__CredentialNameMaterial', '')
  FlowParameters__ApiResourcePath: readEnvironmentVariable('FETCH_STUDY_INFORMATION_DATA_FlowParameters__ApiResourcePath', '')
  FlowParameters__UserRole: readEnvironmentVariable('FETCH_STUDY_INFORMATION_DATA_FlowParameters__UserRole', '')
  FlowParameters__HttpEndpoint: readEnvironmentVariable('FETCH_STUDY_INFORMATION_DATA_FlowParameters__HttpEndpoint', '')
}

param settings_receive_irt_actuals_data_from = {
  FlowParameters__CloudIrtaActualEndpoint: readEnvironmentVariable('RECEIVE_IRT_ACTUALS_DATA_FROM_FlowParameters__CloudIrtaActualEndpoint', '')
  FlowParameters__DataStoreName: readEnvironmentVariable('RECEIVE_IRT_ACTUALS_DATA_FROM_FlowParameters__DataStoreName', '')
  FlowParameters__HttpEndpoint: readEnvironmentVariable('RECEIVE_IRT_ACTUALS_DATA_FROM_FlowParameters__HttpEndpoint', '')
  FlowParameters__CredentialName: readEnvironmentVariable('RECEIVE_IRT_ACTUALS_DATA_FROM_FlowParameters__CredentialName', '')
  FlowParameters__UserRole: readEnvironmentVariable('RECEIVE_IRT_ACTUALS_DATA_FROM_FlowParameters__UserRole', '')
  ODataReceiverOAuth2__TokenUrl: readEnvironmentVariable('RECEIVE_IRT_ACTUALS_DATA_FROM_ODataReceiverOAuth2__TokenUrl', '')
  ODataReceiverOAuth2__ClientId: readEnvironmentVariable('RECEIVE_IRT_ACTUALS_DATA_FROM_ODataReceiverOAuth2__ClientId', '')
  ODataReceiverOAuth2__ClientSecret: readEnvironmentVariable('RECEIVE_IRT_ACTUALS_DATA_FROM_ODataReceiverOAuth2__ClientSecret', '')
  ODataReceiverOAuth2__Scope: readEnvironmentVariable('RECEIVE_IRT_ACTUALS_DATA_FROM_ODataReceiverOAuth2__Scope', '')
  ODataReceiverOAuth2__CredentialsInHeader: readEnvironmentVariable('RECEIVE_IRT_ACTUALS_DATA_FROM_ODataReceiverOAuth2__CredentialsInHeader', '')
}

param settings_receive_irt_master_data_from_irt = {
  FlowParameters__DataStoreName: readEnvironmentVariable('RECEIVE_IRT_MASTER_DATA_FROM_IRT_FlowParameters__DataStoreName', '')
  FlowParameters__ODataEndpoint: readEnvironmentVariable('RECEIVE_IRT_MASTER_DATA_FROM_IRT_FlowParameters__ODataEndpoint', '')
  FlowParameters__HttpEndpoint: readEnvironmentVariable('RECEIVE_IRT_MASTER_DATA_FROM_IRT_FlowParameters__HttpEndpoint', '')
  FlowParameters__CredentialName: readEnvironmentVariable('RECEIVE_IRT_MASTER_DATA_FROM_IRT_FlowParameters__CredentialName', '')
  FlowParameters__UserRole: readEnvironmentVariable('RECEIVE_IRT_MASTER_DATA_FROM_IRT_FlowParameters__UserRole', '')
  ODataReceiverOAuthOptions__TokenUrl: readEnvironmentVariable('RECEIVE_IRT_MASTER_DATA_FROM_IRT_ODataReceiverOAuthOptions__TokenUrl', '')
  ODataReceiverOAuthOptions__ClientId: readEnvironmentVariable('RECEIVE_IRT_MASTER_DATA_FROM_IRT_ODataReceiverOAuthOptions__ClientId', '')
  ODataReceiverOAuthOptions__ClientSecret: readEnvironmentVariable('RECEIVE_IRT_MASTER_DATA_FROM_IRT_ODataReceiverOAuthOptions__ClientSecret', '')
  ODataReceiverOAuthOptions__Scope: readEnvironmentVariable('RECEIVE_IRT_MASTER_DATA_FROM_IRT_ODataReceiverOAuthOptions__Scope', '')
  ODataReceiverOAuthOptions__CredentialsInHeader: readEnvironmentVariable('RECEIVE_IRT_MASTER_DATA_FROM_IRT_ODataReceiverOAuthOptions__CredentialsInHeader', '')
}
