using Azure;
using Azure.Storage.Blobs;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace SSSKL.Infrastructure.Agents;

/// <summary>
/// Readiness probe for the blob container used for images. Checks the container the app actually uses,
/// so a missing container or a revoked managed identity role shows up, not just account reachability.
/// </summary>
public class BlobStorageHealthCheck(BlobServiceClient storage, IConfiguration configuration) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var containerName = configuration.GetSection("Storage")["ContainerName"];
        if (string.IsNullOrWhiteSpace(containerName))
        {
            return HealthCheckResult.Unhealthy("Storage:ContainerName is not configured");
        }

        try
        {
            var exists = await storage.GetBlobContainerClient(containerName).ExistsAsync(cancellationToken);
            return exists.Value
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy($"Blob container '{containerName}' does not exist");
        }
        catch (RequestFailedException ex) when (IsTransient(ex.Status))
        {
            // Azure Storage throttling or a brief outage (503 ServerBusy, 500, 429): images may fail for a
            // moment, but the app still works and the setup is fine, so don't report the instance as down.
            return HealthCheckResult.Degraded($"Blob storage is temporarily unavailable ({ex.Status} {ex.ErrorCode})", ex);
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Blob storage is unreachable", ex);
        }
    }

    private static bool IsTransient(int status) => status is 429 or >= 500;
}
