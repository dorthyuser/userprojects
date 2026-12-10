using System;

namespace SICustomerLookupOutFunction;

public class ReceiverCallException : Exception
{
    public ReceiverCallException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}