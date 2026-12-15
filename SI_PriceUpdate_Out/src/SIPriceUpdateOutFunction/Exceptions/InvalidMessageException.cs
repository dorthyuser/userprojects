using System.Runtime.Serialization;

namespace SIPriceUpdateOutFunction;

[Serializable]
public sealed class InvalidMessageException : Exception
{
    public InvalidMessageException(string message) : base(message)
    {
    }

    public InvalidMessageException(string message, Exception innerException) : base(message, innerException)
    {
    }

    private InvalidMessageException(SerializationInfo info, StreamingContext context) : base(info, context)
    {
    }
}