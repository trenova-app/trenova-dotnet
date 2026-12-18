using Trenova.Sdk;

if (System.Text.Json.JsonSerializer.Serialize(CustomerStatus.Active) != "\"Active\"")
    throw new Exception("Incorrect status encoding");
using var api = new TrenovaClient(args[0], "fixture");
var count = 0;
await foreach (var page in api.Customers.ListPagesAsync(new() { Limit = 1, Count = false }))
{
    if (page.Offset != count++) throw new Exception("Unexpected page");
}
if (count != 2) throw new Exception("Wrong page count");
var result = await api.Search.SearchRecordsAsync(new() { Resource = ["shipment", "customer"] });
if (result.Order != "recent") throw new Exception("Search failed");
try { await api.Customers.GetAsync("a/b"); throw new Exception("Expected 404"); }
catch (TrenovaException e) when (e.Status == 404) { }
try
{
    await api.Shipments.CreateAsync(new()
    {
        CustomerId = "cus_01M9YAQMZN2E8ZSNFBGC0V295N",
        ServiceTypeId = "svt_01M9YAQMZN2E8ZSNFBGC0V295P",
        BillToCustomerId = new(null),
        Reference = "demo",
        Moves = [],
    });
    throw new Exception("Expected 422");
}
catch (TrenovaException e) when (e.Status == 422) { }
