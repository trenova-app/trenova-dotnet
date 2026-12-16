# Trenova.Sdk

Use .NET 10. Reference the local project or build a NuGet package with `dotnet pack`.

```csharp
using Trenova.Sdk;

using var api = new TrenovaClient("https://dispatch.example.com",
    Environment.GetEnvironmentVariable("TRENOVA_API_KEY")!);
try
{
    await foreach (var page in api.Customers.ListPagesAsync(new() { Limit = 25 }))
        foreach (var customer in page.Results) Console.WriteLine(customer.Name);
    var shipment = await api.Shipments.CreateAsync(new() { Reference = "PO-12345" }, "import-12345");
    Console.WriteLine(shipment.Id);
}
catch (TrenovaException error)
{
    Console.Error.WriteLine($"{error.Status} {error.Problem}");
}
```

Reuse the client. You can configure the timeout and retries, and pass a cancellation token to each call. Leave an optional nullable field unset to omit it. Use `new(null)` to send explicit null.

## Authentication

Create an API key under **Admin → API keys** in Trenova. Store the token in a secret manager.
Use the gateway origin without a path. The client sends a bearer token over HTTPS.
Keep the key on a trusted server and grant only the permissions your integration needs.

## Development

Run `python3 tests/smoke.py` with Python 3.12 and .NET 10.
The tests use a local HTTP fixture with a dummy credential. Generated operations and models
come from Trenova's OpenAPI contracts. Update those contracts before regenerating the client.

Use Conventional Commits. Once enabled, Release Please proposes the next version and changelog in a pull
request. Merging that PR creates a GitHub release with a downloadable package.

### Maintainer setup

Configure the repository secret `SDK_RELEASE_TOKEN` with write access to contents,
pull requests and issues for this repository. Alternatively, if GitHub Actions is
allowed to create pull requests, set the repository variable `SDK_USE_GITHUB_TOKEN`
to `true`. Run **SDK release** on main after configuration. Verification runs even
when release credentials are absent.
