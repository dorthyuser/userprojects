using Azure.Messaging.ServiceBus;

namespace SIPriceUpdateOutFunction;

public static class MessageHeaderHelper
{
    public static string GetOriginalMessageId(ServiceBusReceivedMessage message)
    {
        if (message.ApplicationProperties.TryGetValue("ai2dev-original-id", out var originalId)
            && originalId is string originalIdValue
            && !string.IsNullOrWhiteSpace(originalIdValue))
        {
            return originalIdValue;
        }

        return message.MessageId;
    }
}