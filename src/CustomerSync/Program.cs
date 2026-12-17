// Program.cs was not supplied; only the parts the changes add are shown

var builder = FunctionsApplication.CreateBuilder(args);

// Change 4 - Logs and traces to Application Insights
builder.Services.AddOpenTelemetry()
    .UseFunctionsWorkerDefaults()
    .UseAzureMonitorExporter();

// Change 2 - Fail at startup if this environment has no Customer API URL, so the smoke test catches it
var customerApiUrl = builder.Configuration["CustomerApi:BaseUrl"];
if (string.IsNullOrWhiteSpace(customerApiUrl))
{
    throw new InvalidOperationException("CustomerApi:BaseUrl is not set.");
}

// Change 4 - Customer API client: pooled, with timeout, retry and circuit breaker
builder.Services
    .AddHttpClient("CustomerApi", client =>
    {
        client.BaseAddress = new Uri(customerApiUrl.TrimEnd('/') + "/");
    })
    .AddStandardResilienceHandler();

builder.Build().Run();
