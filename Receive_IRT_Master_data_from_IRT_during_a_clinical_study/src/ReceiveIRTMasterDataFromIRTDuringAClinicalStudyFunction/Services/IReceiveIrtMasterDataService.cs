namespace ReceiveIRTMasterDataFromIRTDuringAClinicalStudyFunction;

public interface IReceiveIrtMasterDataService
{
    Task ProcessAsync(CpiExchange exchange, CancellationToken cancellationToken);
}
