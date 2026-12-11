namespace Ai2Dev.SICustomerLookupOut.Functions
{
    using System.Collections.Generic;
    using System.Text.Json;
    using System.Threading.Tasks;
    using Microsoft.Azure.Functions.Extensions.Workflows;
    using Microsoft.Azure.Functions.Worker;

    /// <summary>
    /// A mapping step of the workflow: PI/PO's XSLT mapping, run exactly as exported (XsltMapping). mapping: the file
    /// name in Mappings/; parameters: the operation mapping's parameter values as a JSON object ("{}" when none).
    /// Added by AI2Dev's build: never change it.
    /// </summary>
    public class MapXml
    {
        [Function("MapXml")]
        public Task<string> Run([WorkflowActionTrigger] string message, string mapping, string parameters)
        {
            var values = string.IsNullOrWhiteSpace(parameters) ? new Dictionary<string, string>() : JsonSerializer.Deserialize<Dictionary<string, string>>(parameters) ?? new Dictionary<string, string>();
            return Task.FromResult(XsltMapping.Transform(mapping, message, values));
        }
    }
}
