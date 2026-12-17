// Program.cs was not supplied; only the parts the changes add are shown

var builder = FunctionsApplication.CreateBuilder(args);

// Change 2 - Fail at startup if this environment has no Customer API URL, so the smoke test catches it
var customerApiUrl = builder.Configuration["CustomerApi:BaseUrl"];
if (string.IsNullOrWhiteSpace(customerApiUrl))
{
    throw new InvalidOperationException("CustomerApi:BaseUrl is not set.");
}

builder.Build().Run();
