# SURIMI Fisheries Authothiority

The fisheries authority model provides regulations and consumes catches and Fishing Activities. It is used to determine the catch limits for each species and to ensure that the fishing activities are sustainable.

## Blob storage startup

After loading Vault secrets, the service initializes blob storage before it starts listening. If `AWS_ACCESS_KEY_ID` is set, the configured S3 endpoint and bucket must pass the startup bucket check. If that check fails, the process exits without accepting gRPC requests. Check `AWS_S3_ENDPOINT`, `AWS_BUCKET_NAME`, network connectivity, and bucket permissions before restarting. If `AWS_ACCESS_KEY_ID` is not set, the service uses local storage and does not contact S3.

## gRPC message limits

The server accepts and sends gRPC messages up to 100 MiB (104,857,600 bytes). Kestrel's HTTP request body limit is set to the same size plus the 5-byte unary gRPC message header, so large biomass and catch disposition updates are not rejected by Kestrel's default 30,000,000-byte limit. Clients and any reverse proxies must also allow the required message/request sizes.

Biomass and catch updates are reduced directly from protobuf cells to per-grid totals without creating a second cell graph. Catch removal is summed as gross catch minus live discards per cell; grid order and per-grid diagnostics are preserved. Incoming unary messages are still fully buffered/deserialized, so size container memory and client concurrency for simultaneous large requests; the 100 MiB wire limit is not a process memory limit.

## Build Docker image
```bash
dotnet build /t:BuildPushDockerImage -v:detailed
```
