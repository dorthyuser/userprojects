using Azure.Messaging.ServiceBus;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace SIPriceUpdateOutFunction;

/// <summary>
/// The in-order queue's functions (InOrderQueueProcessor): the Service Bus function that takes the session's messages one at a
/// time, and the operator's two calls, with the function app's master key (header x-functions-key):
/// <list type="bullet">
/// <item>GET /inorder-queue/status — running, stopped (at which message, why, since when), draining or busy;</item>
/// <item>POST /inorder-queue/release?action=resend — the stopped message is tried again, then the held ones in order;</item>
/// <item>POST /inorder-queue/release?action=cancel — the stopped message goes to the dead-letter queue for good (reason
/// CancelledByOperator), then the held ones are delivered in order.</item>
/// </list>
/// Added by the build: never write or change it.
/// </summary>
public sealed class InOrderQueueFunctions(InOrderQueueProcessor queue)
{
    [Function("InOrderQueueProcess")]
    public Task ProcessAsync(
        [ServiceBusTrigger("pipo-si_priceupdate_out", Connection = "ServiceBusConnection", AutoCompleteMessages = false, IsSessionsEnabled = true)] ServiceBusReceivedMessage message,
        ServiceBusMessageActions messageActions,
        ServiceBusSessionMessageActions sessionActions,
        CancellationToken cancellationToken) =>
        queue.ProcessAsync(message, messageActions, sessionActions, cancellationToken);

    [Function("InOrderQueueStatus")]
    public async Task<IActionResult> StatusAsync(
        [HttpTrigger(AuthorizationLevel.Admin, "get", Route = "inorder-queue/status")] HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Answer(await queue.StatusAsync(request.HttpContext.RequestAborted));
    }

    [Function("InOrderQueueRelease")]
    public async Task<IActionResult> ReleaseAsync(
        [HttpTrigger(AuthorizationLevel.Admin, "post", Route = "inorder-queue/release")] HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var action = request.Query["action"].ToString();
        if (action.Length > 0 && action != "resend" && action != "cancel")
        {
            return new BadRequestObjectResult("action is resend (the stopped message is tried again) or cancel (it goes to the dead-letter queue for good)");
        }

        return Answer(await queue.ReleaseAsync(action == "cancel", request.HttpContext.RequestAborted));
    }

    private static ObjectResult Answer(InOrderQueueStatus status) =>
        new(status) { StatusCode = status.State == InOrderQueueProcessor.Busy ? 409 : 200 };
}
