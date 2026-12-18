// The interfaces' Service Bus (written by AI2Dev; a module of infra/main.bicep): one namespace, and for each
// asynchronous interface (PI/PO's EO and EOIO) its queue as the CLI deploy makes it — duplicate detection over 7 days
// (the sender's message ID), sessions for EOIO (in order), a one-minute lock, 14 days to live, expired messages kept in
// the dead-letter queue — with a send/listen rule "function" its Function connects with. JMS queues (a JMS sender or
// receiver channel) get the namespace's rule. Sessions and duplicate detection are fixed when a queue is made: Azure
// refuses to change them on an existing queue, and this never deletes one (its messages would be lost).
param name string
param location string = resourceGroup().location
param tags object

@allowed([ 'Standard', 'Premium' ])
param sku string = 'Standard'

@description('The interfaces\' queues: { name, sessions, maxDeliveryCount }')
param queues array = []

@description('The JMS channels\' queues (names)')
param jmsQueues array = []

resource namespace 'Microsoft.ServiceBus/namespaces@2024-01-01' = {
  name: name
  location: location
  tags: tags
  sku: {
    name: sku
    tier: sku
    capacity: sku == 'Premium' ? 1 : null
  }
  properties: {
    minimumTlsVersion: '1.2'
  }
}

resource queue 'Microsoft.ServiceBus/namespaces/queues@2024-01-01' = [for q in queues: {
  parent: namespace
  name: q.name
  properties: {
    requiresDuplicateDetection: true
    duplicateDetectionHistoryTimeWindow: 'P7D'
    requiresSession: q.sessions
    maxDeliveryCount: q.maxDeliveryCount
    lockDuration: 'PT1M'
    defaultMessageTimeToLive: 'P14D'
    deadLetteringOnMessageExpiration: true
  }
}]

resource queueRule 'Microsoft.ServiceBus/namespaces/queues/authorizationRules@2024-01-01' = [for (q, i) in queues: {
  parent: queue[i]
  name: 'function'
  properties: { rights: [ 'Listen', 'Send' ] }
}]

resource jmsQueue 'Microsoft.ServiceBus/namespaces/queues@2024-01-01' = [for q in jmsQueues: {
  parent: namespace
  name: q
  properties: {
    defaultMessageTimeToLive: 'P14D'
  }
}]

resource namespaceRule 'Microsoft.ServiceBus/namespaces/authorizationRules@2024-01-01' = if (!empty(jmsQueues)) {
  parent: namespace
  name: 'function'
  properties: { rights: [ 'Listen', 'Send' ] }
}

output name string = namespace.name
