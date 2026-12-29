namespace ReceiveIRTMasterDataFromIRTDuringAClinicalStudyFunction;

public static class Script1Script
{
    public static void ProcessData(CpiExchange message)
    {
        var irtIdentifier = message.Header("IRTIdentifier") is null or "" ? "" : message.Header("IRTIdentifier");
        var protocolID = message.Header("protocolID") is null or "" ? "" : message.Header("protocolID");
        var type = message.Header("type") is null or "" ? "" : message.Header("type");
        var identifier = message.Header("identifier") is null or "" ? "" : message.Header("identifier");

        irtIdentifier = JavaCompat.UrlEncode(irtIdentifier).Replace("+", "%20", StringComparison.Ordinal);
        protocolID = JavaCompat.UrlEncode(protocolID).Replace("+", "%20", StringComparison.Ordinal);
        type = JavaCompat.UrlEncode(type);
        identifier = JavaCompat.UrlEncode(identifier);

        var resourcePath = $"MasterData(IRTIdentifier='{irtIdentifier}',protocolID='{protocolID}',type='{type}',identifier='{identifier}')";

        message.Properties["resourcePath"] = resourcePath;
    }
}
