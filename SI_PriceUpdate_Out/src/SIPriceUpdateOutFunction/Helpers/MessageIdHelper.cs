using Azure.Messaging.ServiceBus;

namespace SIPriceUpdateOutFunction;

public static class MessageIdHelper
{
    public static string GetOriginalMessageId(ServiceBusReceivedMessage message)
    {
        if (message.ApplicationProperties.TryGetValue("ai2dev-original-id", out var value) && value is string originalId && !string.IsNullOrWhiteSpace(originalId))
        {
            return originalId;
        }

        return message.MessageId;
    }
}
