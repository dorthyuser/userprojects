using System;

namespace SIPriceUpdateOutFunction;

public sealed class InvalidMessageException(string message) : Exception(message)
{
}