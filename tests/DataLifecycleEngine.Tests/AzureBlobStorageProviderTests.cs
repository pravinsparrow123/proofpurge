using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Azure;
using Azure.Core;
using Azure.Core.Pipeline;
using Azure.Storage.Blobs;
using DataLifecycleEngine.Core.Storage;
using Xunit;

namespace DataLifecycleEngine.Tests;

public class AzureBlobStorageProviderTests
{
    /// <summary>
    /// Minimal in-memory HttpPipelineTransport simulating Azure Blob REST endpoints
    /// (PUT, HEAD, GET, DELETE) for deterministic offline unit testing.
    /// </summary>
    private sealed class InMemoryBlobTransport : HttpPipelineTransport
    {
        public ConcurrentDictionary<string, (byte[] Data, string? Tier)> Blobs { get; } = new(StringComparer.OrdinalIgnoreCase);

        public override Request CreateRequest() => new InMemoryRequest();

        public override void Process(HttpMessage message) => ProcessAsync(message).GetAwaiter().GetResult();

        public override async ValueTask ProcessAsync(HttpMessage message)
        {
            var req = message.Request;
            string path = req.Uri.Path.TrimStart('/');
            // Strip container name prefix ("testcontainer/...")
            int slash = path.IndexOf('/');
            string blobKey = slash >= 0 ? path[(slash + 1)..] : path;

            if (req.Method == RequestMethod.Put)
            {
                using var ms = new MemoryStream();
                if (req.Content != null)
                {
                    await req.Content.WriteToAsync(ms, message.CancellationToken);
                }
                req.Headers.TryGetValue("x-ms-access-tier", out string? tier);
                Blobs[blobKey] = (ms.ToArray(), tier);
                var resp = new InMemoryResponse(201);
                resp.AddHeader("ETag", "\"0x1\"");
                message.Response = resp;
                return;
            }

            if (req.Method == RequestMethod.Head)
            {
                if (Blobs.TryGetValue(blobKey, out var entry))
                {
                    var resp = new InMemoryResponse(200);
                    resp.AddHeader("Content-Length", entry.Data.Length.ToString());
                    message.Response = resp;
                }
                else
                {
                    var resp404 = new InMemoryResponse(404);
                    resp404.AddHeader("x-ms-error-code", "BlobNotFound");
                    message.Response = resp404;
                }
                return;
            }

            if (req.Method == RequestMethod.Get)
            {
                if (Blobs.TryGetValue(blobKey, out var entry))
                {
                    var resp = new InMemoryResponse(200, new MemoryStream(entry.Data));
                    resp.AddHeader("Content-Length", entry.Data.Length.ToString());
                    message.Response = resp;
                }
                else
                {
                    var resp404 = new InMemoryResponse(404);
                    resp404.AddHeader("x-ms-error-code", "BlobNotFound");
                    message.Response = resp404;
                }
                return;
            }

            if (req.Method == RequestMethod.Delete)
            {
                message.Response = Blobs.TryRemove(blobKey, out _)
                    ? new InMemoryResponse(202)
                    : new InMemoryResponse(404);
                return;
            }

            message.Response = new InMemoryResponse(400);
        }

        private sealed class InMemoryRequest : Request
        {
            private readonly Dictionary<string, List<string>> _headers = new(StringComparer.OrdinalIgnoreCase);
            public override string ClientRequestId { get; set; } = Guid.NewGuid().ToString();
            protected override void SetHeader(string name, string value) => _headers[name] = new List<string> { value };
            protected override void AddHeader(string name, string value)
            {
                if (!_headers.TryGetValue(name, out var list)) _headers[name] = list = new List<string>();
                list.Add(value);
            }
            protected override bool TryGetHeader(string name, out string value)
            {
                if (_headers.TryGetValue(name, out var list) && list.Count > 0) { value = list[0]; return true; }
                value = string.Empty;
                return false;
            }
            protected override bool TryGetHeaderValues(string name, out IEnumerable<string> values)
            {
                if (_headers.TryGetValue(name, out var list)) { values = list; return true; }
                values = Array.Empty<string>();
                return false;
            }
            protected override bool ContainsHeader(string name) => _headers.ContainsKey(name);
            protected override bool RemoveHeader(string name) => _headers.Remove(name);
            protected override IEnumerable<HttpHeader> EnumerateHeaders() =>
                _headers.SelectMany(kv => kv.Value.Select(v => new HttpHeader(kv.Key, v)));
            public override void Dispose() { }
        }

        private sealed class InMemoryResponse : Response
        {
            private readonly Dictionary<string, List<string>> _headers = new(StringComparer.OrdinalIgnoreCase);
            public InMemoryResponse(int status, Stream? content = null)
            {
                Status = status;
                ContentStream = content ?? Stream.Null;
            }
            public void AddHeader(string name, string value) => _headers[name] = new List<string> { value };
            public override int Status { get; }
            public override string ReasonPhrase => string.Empty;
            public override Stream? ContentStream { get; set; }
            public override string ClientRequestId { get; set; } = string.Empty;
            protected override bool TryGetHeader(string name, out string value)
            {
                if (_headers.TryGetValue(name, out var list) && list.Count > 0) { value = list[0]; return true; }
                value = string.Empty;
                return false;
            }
            protected override bool TryGetHeaderValues(string name, out IEnumerable<string> values)
            {
                if (_headers.TryGetValue(name, out var list)) { values = list; return true; }
                values = Array.Empty<string>();
                return false;
            }
            protected override bool ContainsHeader(string name) => _headers.ContainsKey(name);
            protected override IEnumerable<HttpHeader> EnumerateHeaders() =>
                _headers.SelectMany(kv => kv.Value.Select(v => new HttpHeader(kv.Key, v)));
            public override void Dispose() => ContentStream?.Dispose();
        }
    }

    [Fact]
    public async Task UploadExistsReadDelete_WorksEndToEndWithMockedBlobTransport()
    {
        var transport = new InMemoryBlobTransport();
        var options = new BlobClientOptions { Transport = transport };
        var containerClient = new BlobContainerClient(
            new Uri("https://mockaccount.blob.core.windows.net/testcontainer"),
            options);

        var provider = new AzureBlobStorageProvider(containerClient, basePrefix: "2024", defaultAccessTier: "Cool");

        byte[] payload = Encoding.UTF8.GetBytes("PDF-BINARY-CONTENT");
        await using var uploadStream = new MemoryStream(payload);
        var (location, checksum, size) = await provider.UploadAsync("invoices/inv-001.pdf", uploadStream);

        Assert.Contains("2024/invoices/inv-001.pdf", location);
        Assert.Equal(64, checksum.Length);
        Assert.Equal(payload.Length, size);
        Assert.True(transport.Blobs.ContainsKey("2024/invoices/inv-001.pdf"));
        Assert.Equal("Cool", transport.Blobs["2024/invoices/inv-001.pdf"].Tier);

        Assert.True(await provider.ExistsAsync("invoices/inv-001.pdf"));

        await using var readStream = await provider.OpenReadAsync("invoices/inv-001.pdf");
        using var reader = new StreamReader(readStream);
        Assert.Equal("PDF-BINARY-CONTENT", await reader.ReadToEndAsync());

        Assert.True(await provider.DeleteAsync("invoices/inv-001.pdf"));
        Assert.False(await provider.ExistsAsync("invoices/inv-001.pdf"));
    }

    [Fact]
    public void Create_WithUseDevelopmentStorageTrue_ExpandsToAzuriteWithoutThrowing()
    {
        var provider = AzureBlobStorageProvider.Create("UseDevelopmentStorage=true", null, "invoices", "2024");
        Assert.NotNull(provider);
        Assert.Equal("azure", provider.ProviderName);
        Assert.Equal(
            AzureBlobStorageProvider.AzuriteConnectionString,
            AzureBlobStorageProvider.NormalizeConnectionString("usedevelopmentstorage=true"));
    }
}
