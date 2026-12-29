namespace ReceiveIRTMasterDataFromIRTDuringAClinicalStudyFunction;

public sealed class FlowEscalationException : Exception
{
    public FlowEscalationException(string message, Exception? innerException = null) : base(message, innerException)
    {
    }
}
