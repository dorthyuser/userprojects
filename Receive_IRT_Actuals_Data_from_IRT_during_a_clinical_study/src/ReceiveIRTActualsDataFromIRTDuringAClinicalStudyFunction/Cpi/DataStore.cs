using System.Text;
using System.Text.Json;
using Azure;
using Azure.Data.Tables;
using Azure.Identity;
using Azure.Storage.Blobs;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ReceiveIRTActualsDataFromIRTDuringAClinicalStudyFunction;

/// <summary>One Data Store Write step's settings, as the integration flow exports them. Added by the build: never write it.</summary>
public sealed record DataStoreWrite(
    string StoreName,
    string Visibility = "local",
    string? EntryId = null,
    int ExpirationDays = 30,
    int AlertDays = 2,
    bool Encrypt = true,
    bool Overwrite = false,
    bool IncludeHeaders = false);

/// <summary>One Data Store Get step's settings, as exported. Added by the build: never write it.</summary>
public sealed record DataStoreGet(
    string StoreName,
    string Visibility = "local",
    string? EntryId = null,
    bool DeleteOnCompletion = false,
    bool ThrowExceptionOnMissingEntry = true);

/// <summary>One Data Store Select step's settings, as exported. Added by the build: never write it.</summary>
public sealed record DataStoreSelect(
    string StoreName,
    string Visibility = "local",
    int NumberOfPolledMessages = 1,
    bool DeleteOnCompletion = false);

/// <summary>One Data Store Delete step's settings, as exported. Added by the build: never write it.</summary>
public sealed record DataStoreDelete(
    string StoreName,
    string Visibility = "local",
    string? EntryId = null);

/// <summary>
/// CPI's data store on Azure Storage (the design: Table Storage, Blob Storage for a large entry). SAP's rules
/// ("Define Data Store Write Operations"): the entry id is the step's own, else the SapDataStoreId header, else a new
/// id that is then set as the SapDataStoreId header; writing an existing entry without "Overwrite Existing Message" is
/// a DuplicateEntryException; an entry expires after its expiration period (a daily clean-up deletes it); a local
/// store belongs to one integration flow, a global one to all; with "Include Message Headers", the headers are kept
/// too, except Camel* and SAP_* ones. CPI's "Encrypt Stored Message" is met by Azure Storage's encryption at rest.
/// Get ("Define Data Store Get Operations"): the entry (the step's id, else the SapDataStoreId header) becomes the body,
/// its stored headers message headers; a missing or expired entry is an error, or — without "Throw Exception on Missing
/// Entry" — sets the header SAP_DatastoreEntryFound to false and leaves the message as it is (a found entry removes that
/// header). Select ("Define Data Store Select Operations"): up to Number of Polled Messages entries (the
/// SapDataStoreMaxResults header first) as &lt;messages&gt;&lt;message id="…"&gt;content&lt;/message&gt;…&lt;/messages&gt; — in no
/// particular order, as SAP states; none found: &lt;messages/&gt; (SAP's flows test count(/messages/message)). A stored XML
/// declaration is left out of the content, which would not be XML otherwise. Delete: the entry (the step's id, else the
/// SapDataStoreId header). "Delete on Completion": the entries are deleted when the message has been processed
/// successfully — CompleteAsync, which the flow calls when it ends successfully.
/// Not documented, so chosen here and listed as points to confirm with recorded messages: deleting a missing entry is
/// no error; the SAP_DataStoreCreatedAt / SAP_DataStoreExpiresAt headers are not set (their format is not documented).
/// Settings: DataStore__ConnectionString (local runs) or DataStore__TableServiceUri and DataStore__BlobServiceUri
/// (Azure, the function app's managed identity). Added by the build: never write or change it.
/// </summary>
public sealed class DataStore(TableServiceClient tables, BlobServiceClient blobs, ILogger<DataStore> logger)
{
    public const string TableName = "CpiDataStore";
    public const string ContainerName = "cpi-data-store";
    private const int InlineLimit = 30_000;

    /// <param name="flowId">the integration flow's id: a local store is this flow's own</param>
    public async Task WriteAsync(DataStoreWrite step, CpiExchange exchange, string flowId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(step.StoreName) || step.StoreName.Length > 40)
        {
            throw new InvalidOperationException("The data store name must be 1 to 40 characters");
        }

        var entryId = !string.IsNullOrEmpty(step.EntryId) ? step.EntryId : exchange.Header("SapDataStoreId");
        if (string.IsNullOrEmpty(entryId))
        {
            entryId = Guid.NewGuid().ToString();
            exchange.Headers["SapDataStoreId"] = entryId;
        }

        if (entryId.Length > 255)
        {
            throw new InvalidOperationException("The data store entry id must not exceed 255 characters");
        }

        var partition = Key($"{(string.Equals(step.Visibility, "global", StringComparison.OrdinalIgnoreCase) ? "global" : flowId)}|{step.StoreName}");
        var row = Key(entryId);
        var table = tables.GetTableClient(TableName);
        await table.CreateIfNotExistsAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var entity = new TableEntity(partition, row)
        {
            ["StoreName"] = step.StoreName,
            ["EntryId"] = entryId,
            ["MessageId"] = exchange.MessageId,
            ["WrittenAt"] = now,
            ["AlertAt"] = now.AddDays(step.AlertDays),
            ["ExpiresAt"] = now.AddDays(Math.Clamp(step.ExpirationDays, 1, 180))
        };

        // Text up to 30,000 characters in the entry, longer text in a blob; bytes that are not exactly UTF-8 text (a ZIP
        // file) in a blob, byte for byte (BodyBinary)
        var binary = exchange.IsBinary && !exchange.BodyBytes.AsSpan().SequenceEqual(Encoding.UTF8.GetBytes(exchange.Body));
        if (!binary && exchange.Body.Length <= InlineLimit)
        {
            entity["Body"] = exchange.Body;
        }
        else
        {
            var container = blobs.GetBlobContainerClient(ContainerName);
            await container.CreateIfNotExistsAsync(cancellationToken: cancellationToken);
            var blobName = $"{partition}/{row}";
            await container.GetBlobClient(blobName).UploadAsync(binary ? BinaryData.FromBytes(exchange.BodyBytes) : BinaryData.FromString(exchange.Body), overwrite: true, cancellationToken);
            entity["BodyBlob"] = blobName;
            entity["BodyBinary"] = binary;
        }

        if (step.IncludeHeaders)
        {
            var kept = exchange.Headers
                .Where(h => !h.Key.StartsWith("Camel", StringComparison.OrdinalIgnoreCase) && !h.Key.StartsWith("SAP_", StringComparison.OrdinalIgnoreCase))
                .ToDictionary(h => h.Key, h => h.Value);
            entity["Headers"] = JsonSerializer.Serialize(kept);
        }

        try
        {
            if (step.Overwrite)
            {
                await table.UpsertEntityAsync(entity, TableUpdateMode.Replace, cancellationToken);
            }
            else
            {
                await table.AddEntityAsync(entity, cancellationToken);
            }
        }
        catch (RequestFailedException e) when (e.Status == 409)
        {
            throw new DataStoreDuplicateEntryException(step.StoreName, entryId);
        }

        logger.LogInformation("Data store {Store}: entry written", step.StoreName);
    }

    // Entries a Get / Select step with "Delete on Completion" read: deleted when the message completes successfully
    private const string PendingDeletes = "CpiDataStorePendingDeletes";

    /// <summary>The Data Store Get step: the entry becomes the message body (see the class's rules).</summary>
    public async Task GetAsync(DataStoreGet step, CpiExchange exchange, string flowId, CancellationToken cancellationToken)
    {
        var partition = PartitionOf(step.StoreName, step.Visibility, flowId);
        var entryId = EntryIdOf(step.EntryId, exchange, "Get");
        var entity = await ReadAsync(partition, Key(entryId), cancellationToken);
        if (entity is null)
        {
            if (step.ThrowExceptionOnMissingEntry)
            {
                throw new DataStoreEntryNotFoundException(step.StoreName, entryId);
            }

            exchange.Headers["SAP_DatastoreEntryFound"] = "false";
            return;
        }

        exchange.Headers.Remove("SAP_DatastoreEntryFound");
        if (entity.GetString("Headers") is { Length: > 0 } stored && JsonSerializer.Deserialize<Dictionary<string, string?>>(stored) is { } headers)
        {
            foreach (var (name, value) in headers)
            {
                exchange.Headers[name] = value;
            }
        }

        await SetBodyAsync(exchange, entity, cancellationToken);
        if (step.DeleteOnCompletion)
        {
            Pending(exchange).Add((partition, entity.RowKey));
        }

        logger.LogInformation("Data store {Store}: entry read", step.StoreName);
    }

    /// <summary>The Data Store Select step: the entries as &lt;messages&gt; (see the class's rules).</summary>
    public async Task SelectAsync(DataStoreSelect step, CpiExchange exchange, string flowId, CancellationToken cancellationToken)
    {
        var partition = PartitionOf(step.StoreName, step.Visibility, flowId);
        var max = int.TryParse(exchange.Header("SapDataStoreMaxResults"), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var fromHeader) ? fromHeader : step.NumberOfPolledMessages;
        var table = tables.GetTableClient(TableName);
        await table.CreateIfNotExistsAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var body = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        var selected = new List<string>();
        var content = new StringBuilder();
        await foreach (var entity in table.QueryAsync<TableEntity>(e => e.PartitionKey == partition, cancellationToken: cancellationToken))
        {
            if (selected.Count >= Math.Max(1, max))
            {
                break;
            }

            if (entity.GetDateTimeOffset("ExpiresAt") is { } expires && expires < now)
            {
                continue;
            }

            if (entity.GetBoolean("BodyBinary") == true)
            {
                throw new NotSupportedException($"Data store {step.StoreName}: a Select reads an entry of bytes (a ZIP file); how CPI puts bytes into <messages> is not documented, so it is not guessed");
            }

            var text = await TextOfAsync(entity, cancellationToken);
            content.Append("<message id=\"").Append(System.Security.SecurityElement.Escape(entity.GetString("EntryId") ?? entity.RowKey)).Append("\">")
                .Append(WithoutDeclaration(text)).Append("</message>");
            selected.Add(entity.RowKey);
        }

        body.Append(selected.Count == 0 ? "<messages/>" : $"<messages>{content}</messages>");
        exchange.Body = body.ToString();
        if (step.DeleteOnCompletion)
        {
            Pending(exchange).AddRange(selected.Select(row => (partition, row)));
        }

        logger.LogInformation("Data store {Store}: {Count} entries selected", step.StoreName, selected.Count);
    }

    /// <summary>The Data Store Delete step: the entry is deleted (a missing one is no error).</summary>
    public async Task DeleteAsync(DataStoreDelete step, CpiExchange exchange, string flowId, CancellationToken cancellationToken)
    {
        var partition = PartitionOf(step.StoreName, step.Visibility, flowId);
        var entryId = EntryIdOf(step.EntryId, exchange, "Delete");
        await DeleteEntryAsync(partition, Key(entryId), cancellationToken);
        logger.LogInformation("Data store {Store}: entry deleted", step.StoreName);
    }

    /// <summary>The message was processed successfully: the entries read with "Delete on Completion" are deleted.</summary>
    public async Task CompleteAsync(CpiExchange exchange, CancellationToken cancellationToken)
    {
        if (exchange.Properties.TryGetValue(PendingDeletes, out var pending) && pending is List<(string Partition, string Row)> entries)
        {
            foreach (var (partition, row) in entries)
            {
                await DeleteEntryAsync(partition, row, cancellationToken);
            }

            exchange.Properties.Remove(PendingDeletes);
        }
    }

    private static List<(string Partition, string Row)> Pending(CpiExchange exchange)
    {
        if (exchange.Properties.TryGetValue(PendingDeletes, out var existing) && existing is List<(string, string)> list)
        {
            return list;
        }

        var created = new List<(string Partition, string Row)>();
        exchange.Properties[PendingDeletes] = created;
        return created;
    }

    private static string PartitionOf(string storeName, string visibility, string flowId)
    {
        if (string.IsNullOrWhiteSpace(storeName) || storeName.Length > 40)
        {
            throw new InvalidOperationException("The data store name must be 1 to 40 characters");
        }

        return Key($"{(string.Equals(visibility, "global", StringComparison.OrdinalIgnoreCase) ? "global" : flowId)}|{storeName}");
    }

    private static string EntryIdOf(string? stepId, CpiExchange exchange, string operation) =>
        !string.IsNullOrEmpty(stepId) ? stepId
        : exchange.Header("SapDataStoreId") is { Length: > 0 } fromHeader ? fromHeader
        : throw new InvalidOperationException($"Data store {operation}: no entry id (the step's Entry ID and the SapDataStoreId header are both empty)");

    private async Task<TableEntity?> ReadAsync(string partition, string row, CancellationToken cancellationToken)
    {
        var table = tables.GetTableClient(TableName);
        await table.CreateIfNotExistsAsync(cancellationToken);
        var found = await table.GetEntityIfExistsAsync<TableEntity>(partition, row, cancellationToken: cancellationToken);
        return found.HasValue && found.Value is { } entity && !(entity.GetDateTimeOffset("ExpiresAt") is { } expires && expires < DateTimeOffset.UtcNow) ? entity : null;
    }

    private async Task SetBodyAsync(CpiExchange exchange, TableEntity entity, CancellationToken cancellationToken)
    {
        if (entity.GetString("BodyBlob") is { Length: > 0 } blobName)
        {
            var content = await blobs.GetBlobContainerClient(ContainerName).GetBlobClient(blobName).DownloadContentAsync(cancellationToken);
            if (entity.GetBoolean("BodyBinary") == true)
            {
                exchange.BodyBytes = content.Value.Content.ToArray();
            }
            else
            {
                exchange.Body = content.Value.Content.ToString();
            }

            return;
        }

        exchange.Body = entity.GetString("Body") ?? string.Empty;
    }

    private async Task<string> TextOfAsync(TableEntity entity, CancellationToken cancellationToken) =>
        entity.GetString("BodyBlob") is { Length: > 0 } blobName
            ? (await blobs.GetBlobContainerClient(ContainerName).GetBlobClient(blobName).DownloadContentAsync(cancellationToken)).Value.Content.ToString()
            : entity.GetString("Body") ?? string.Empty;

    // An XML declaration (and a byte order mark) at the start of stored XML: not allowed inside <message>
    private static string WithoutDeclaration(string text)
    {
        var trimmed = text.TrimStart('\uFEFF');
        if (trimmed.StartsWith("<?xml", StringComparison.Ordinal))
        {
            var end = trimmed.IndexOf("?>", StringComparison.Ordinal);
            return end >= 0 ? trimmed[(end + 2)..].TrimStart() : trimmed;
        }

        return trimmed;
    }

    private async Task DeleteEntryAsync(string partition, string row, CancellationToken cancellationToken)
    {
        var table = tables.GetTableClient(TableName);
        await table.CreateIfNotExistsAsync(cancellationToken);
        var found = await table.GetEntityIfExistsAsync<TableEntity>(partition, row, cancellationToken: cancellationToken);
        if (!found.HasValue || found.Value is null)
        {
            return;
        }

        if (found.Value.GetString("BodyBlob") is { Length: > 0 } blobName)
        {
            await blobs.GetBlobContainerClient(ContainerName).GetBlobClient(blobName).DeleteIfExistsAsync(cancellationToken: cancellationToken);
        }

        await table.DeleteEntityAsync(partition, row, ETag.All, cancellationToken);
    }

    /// <summary>Deletes the entries past their expiration period (the daily clean-up).</summary>
    public async Task<int> DeleteExpiredAsync(CancellationToken cancellationToken)
    {
        var table = tables.GetTableClient(TableName);
        await table.CreateIfNotExistsAsync(cancellationToken);
        var deleted = 0;
        await foreach (var entity in table.QueryAsync<TableEntity>(e => e.GetDateTimeOffset("ExpiresAt") < DateTimeOffset.UtcNow, cancellationToken: cancellationToken))
        {
            if (entity.TryGetValue("BodyBlob", out var blob) && blob is string blobName)
            {
                await blobs.GetBlobContainerClient(ContainerName).GetBlobClient(blobName).DeleteIfExistsAsync(cancellationToken: cancellationToken);
            }

            await table.DeleteEntityAsync(entity.PartitionKey, entity.RowKey, ETag.All, cancellationToken);
            deleted++;
        }

        return deleted;
    }

    // Table keys may not hold / \ # ? or control characters: those are escaped (%XX), so every id stays one key
    internal static string Key(string value)
    {
        var builder = new System.Text.StringBuilder(value.Length);
        foreach (var c in value)
        {
            if (c is '/' or '\\' or '#' or '?' or '%' || char.IsControl(c))
            {
                builder.Append('%').Append(((int)c).ToString("X2", System.Globalization.CultureInfo.InvariantCulture));
            }
            else
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }
}

/// <summary>
/// CPI's variables (a Write Variables step writes them; a Content Modifier reads them as "persisted variables" or
/// "global persisted variables"), on Table Storage next to the data store. SAP's rules ("Define Write Variables"): a
/// local variable belongs to its integration flow, a global one is shared by every flow; a variable expires 400 days
/// after the last successful processing of the flow that writes it (each write starts the 400 days again, and so does
/// ExtendAsync, which the flow calls when it ends successfully); reading a variable that does not exist or has expired
/// gives the Content Modifier entry's Default when it has one (SAP: "Define Content Modifier"), else it is a processing
/// error. Values are kept as text. Added by the build: never write or change it.
/// </summary>
public sealed class CpiVariables(TableServiceClient tables)
{
    public const string TableName = "CpiVariables";
    public static readonly TimeSpan Retention = TimeSpan.FromDays(400);

    /// <param name="flowId">the writing integration flow's id: a local variable is this flow's own</param>
    public async Task WriteAsync(string name, string? value, bool global, string flowId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new InvalidOperationException("A variable needs a name");
        }

        var table = tables.GetTableClient(TableName);
        await table.CreateIfNotExistsAsync(cancellationToken);
        var entity = new TableEntity(Partition(global, flowId), DataStore.Key(name))
        {
            ["Name"] = name,
            ["Value"] = value ?? string.Empty,
            ["Writer"] = flowId,
            ["ExpiresAt"] = DateTimeOffset.UtcNow.Add(Retention)
        };
        await table.UpsertEntityAsync(entity, TableUpdateMode.Replace, cancellationToken);
    }

    /// <param name="flowId">the reading integration flow's id (a local variable is read from this flow's own)</param>
    /// <param name="defaultValue">the Content Modifier entry's Default: given when the variable is not found (null or empty: none)</param>
    public async Task<string> ReadAsync(string name, bool global, string flowId, CancellationToken cancellationToken, string? defaultValue = null)
    {
        var table = tables.GetTableClient(TableName);
        await table.CreateIfNotExistsAsync(cancellationToken);
        var found = await table.GetEntityIfExistsAsync<TableEntity>(Partition(global, flowId), DataStore.Key(name), cancellationToken: cancellationToken);
        if (!found.HasValue || found.Value is null || found.Value.GetDateTimeOffset("ExpiresAt") is { } expires && expires < DateTimeOffset.UtcNow)
        {
            return !string.IsNullOrEmpty(defaultValue) ? defaultValue : throw new CpiVariableNotFoundException(name, global);
        }

        return found.Value.GetString("Value") ?? string.Empty;
    }

    /// <summary>The flow ended successfully: the 400 days of every variable it writes start again (SAP).</summary>
    public async Task ExtendAsync(string flowId, CancellationToken cancellationToken)
    {
        var table = tables.GetTableClient(TableName);
        await table.CreateIfNotExistsAsync(cancellationToken);
        var until = DateTimeOffset.UtcNow.Add(Retention);
        await foreach (var entity in table.QueryAsync<TableEntity>(e => e.GetString("Writer") == flowId, cancellationToken: cancellationToken))
        {
            entity["ExpiresAt"] = until;
            await table.UpdateEntityAsync(entity, entity.ETag, TableUpdateMode.Merge, cancellationToken);
        }
    }

    private static string Partition(bool global, string flowId) => global ? "global" : DataStore.Key(flowId);
}

/// <summary>The variable does not exist or has expired (SAP: a message processing error at runtime).</summary>
public sealed class CpiVariableNotFoundException(string name, bool global)
    : Exception($"The {(global ? "global" : "local")} variable {name} does not exist or has expired");

/// <summary>The entry is not in the store, or has expired (a Get with "Throw Exception on Missing Entry").</summary>
public sealed class DataStoreEntryNotFoundException(string store, string entryId)
    : Exception($"The data store {store} holds no entry with this id ({entryId.Length} characters)");

/// <summary>An entry with this id is already in the store and the step does not overwrite (CPI's DuplicateEntryException).</summary>
public sealed class DataStoreDuplicateEntryException(string store, string entryId)
    : Exception($"The data store {store} already holds an entry with this id ({entryId.Length} characters)");

/// <summary>The daily clean-up of expired data store entries. Added by the build: never write or change it.</summary>
public sealed class DataStoreCleanupFunctions(DataStore store, ILogger<DataStoreCleanupFunctions> logger)
{
    [Function("DataStoreCleanup")]
    public async Task Run([TimerTrigger("0 30 2 * * *")] TimerInfo timer, CancellationToken cancellationToken)
    {
        var deleted = await store.DeleteExpiredAsync(cancellationToken);
        logger.LogInformation("Data store clean-up: {Count} expired entries deleted", deleted);
    }
}

/// <summary>Registers the data store with its storage clients. Added by the build: never write or change it.</summary>
public static class DataStoreRegistration
{
    public static IServiceCollection AddCpiDataStore(this IServiceCollection services, IConfiguration configuration)
    {
        var connection = configuration["DataStore:ConnectionString"];
        if (!string.IsNullOrEmpty(connection))
        {
            services.AddSingleton(new TableServiceClient(connection));
            services.AddSingleton(new BlobServiceClient(connection));
        }
        else
        {
            var tableUri = configuration["DataStore:TableServiceUri"]
                ?? throw new InvalidOperationException("Set DataStore__ConnectionString, or DataStore__TableServiceUri and DataStore__BlobServiceUri");
            var blobUri = configuration["DataStore:BlobServiceUri"]
                ?? throw new InvalidOperationException("Set DataStore__BlobServiceUri");
            var identity = new DefaultAzureCredential();
            services.AddSingleton(new TableServiceClient(new Uri(tableUri), identity));
            services.AddSingleton(new BlobServiceClient(new Uri(blobUri), identity));
        }

        services.AddSingleton<DataStore>();
        services.AddSingleton<CpiVariables>();
        return services;
    }
}
