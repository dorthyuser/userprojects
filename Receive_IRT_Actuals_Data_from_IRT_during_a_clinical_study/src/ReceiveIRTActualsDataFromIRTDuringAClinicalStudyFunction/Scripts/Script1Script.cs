using System;

namespace ReceiveIRTActualsDataFromIRTDuringAClinicalStudyFunction;

public static class Script1Script
{
    public static void ProcessData(CpiExchange message)
    {
        var irtIdentifier = message.Header("IRTIdentifier") ?? string.Empty;
        var protocolID = message.Header("protocolID") ?? string.Empty;
        var subjectID = message.Header("subjectID") ?? string.Empty;
        var visitNumber = message.Header("visitNumber") ?? string.Empty;

        irtIdentifier = JavaCompat.UrlEncode(irtIdentifier).Replace("+", "%20", StringComparison.Ordinal);
        protocolID = JavaCompat.UrlEncode(protocolID).Replace("+", "%20", StringComparison.Ordinal);
        subjectID = JavaCompat.UrlEncode(subjectID);
        visitNumber = JavaCompat.UrlEncode(visitNumber);

        var resourcePath = $"IRTActualsInboundData(IRTIdentifier='{irtIdentifier}',protocolID='{protocolID}',subjectID='{subjectID}',visitNumber='{visitNumber}')";

        message.Properties["resourcePath"] = resourcePath;
    }
}
