using System;

namespace ReceiveIRTActualsDataFromIRTDuringAClinicalStudyFunction;

public sealed class FlowEscalationException : Exception
{
    public FlowEscalationException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
