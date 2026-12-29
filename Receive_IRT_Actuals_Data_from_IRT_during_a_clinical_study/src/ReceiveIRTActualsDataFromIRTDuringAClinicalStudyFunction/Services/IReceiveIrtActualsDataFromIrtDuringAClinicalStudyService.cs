using System.Threading;
using System.Threading.Tasks;

namespace ReceiveIRTActualsDataFromIRTDuringAClinicalStudyFunction;

public interface IReceiveIrtActualsDataFromIrtDuringAClinicalStudyService
{
    Task ProcessAsync(CpiExchange exchange, CancellationToken cancellationToken);
}
