namespace FetchStudyInformationDataFromClinicalStudyAPIFunction;

public interface IFetchStudyInformationDataFromClinicalStudyApiService
{
    Task ProcessAsync(CpiExchange exchange, CancellationToken cancellationToken);
}
