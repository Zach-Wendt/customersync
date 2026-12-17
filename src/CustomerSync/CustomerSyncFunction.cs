public class CustomerSyncFunction
{
    private readonly CustomerDbContext _db;
    private readonly IConfiguration _configuration;
    // Change 4 - Shared HTTP client and logger (see Program.cs)
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<CustomerSyncFunction> _logger;

    public CustomerSyncFunction(
        CustomerDbContext db,
        IConfiguration configuration,
        IHttpClientFactory httpClientFactory,
        ILogger<CustomerSyncFunction> logger)
    {
        _db = db;
        _configuration = configuration;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    [Function("SyncCustomer")]
    public async Task<HttpResponseData> Run(
        // Change 1 - Require authentication (also enable Entra ID on the Function App, for the caller's app only)
        [HttpTrigger(
            AuthorizationLevel.Function,
            "post",
            Route = "customers/{customerId}")]
        HttpRequestData req,
        int customerId)
    {
        try
        {
            if (!_configuration.GetValue<bool>(
                    "Processing:EnableCustomerSync"))
            {
                var disabled =
                    req.CreateResponse(HttpStatusCode.ServiceUnavailable);

                await disabled.WriteStringAsync(
                    "Customer synchronization is disabled.");

                return disabled;
            }

            // Change 4 - Pooled client with timeouts and retries
            // Change 2 - Base URL comes from config
            var client = _httpClientFactory.CreateClient("CustomerApi");

            var response = await client.GetAsync(
                $"api/customers/{customerId}");

            // Change 3 - Check the API response before using it
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return req.CreateResponse(HttpStatusCode.NotFound);
            }

            if (!response.IsSuccessStatusCode)
            {
                // Change 4 - Log why the call failed
                _logger.LogWarning(
                    "Customer API returned {StatusCode} for customer {CustomerId}",
                    (int)response.StatusCode, customerId);

                return req.CreateResponse(HttpStatusCode.BadGateway);
            }

            // Change 3 - An empty or malformed body throws, so treat it as bad data
            Customer? customer;
            try
            {
                customer = await response.Content.ReadFromJsonAsync<Customer>();
            }
            catch (System.Text.Json.JsonException)
            {
                customer = null;
            }

            if (customer is null || customer.Id != customerId)
            {
                // Change 4 - Log why the data was rejected
                _logger.LogWarning(
                    "Customer API returned unusable data for customer {CustomerId}", customerId);

                return req.CreateResponse(HttpStatusCode.BadGateway);
            }

            // Change 3 - Query one row instead of loading the whole table
            var exists = await _db.Customers
                .AnyAsync(x => x.ExternalId == customer.Id);

            if (!exists)
            {
                _db.Customers.Add(new CustomerEntity
                {
                    ExternalId = customer.Id,
                    Name = customer.Name,
                    Email = customer.Email,
                    // Change 3 - Use UTC
                    ImportedDate = DateTime.UtcNow
                });

                try
                {
                    await _db.SaveChangesAsync();
                }
                // Change 3 - A concurrent call inserted it first (unique index), so this is success
                catch (DbUpdateException ex) when (
                    ex.InnerException is SqlException { Number: 2601 or 2627 })
                {
                }
            }

            var result =
                req.CreateResponse(HttpStatusCode.OK);

            await result.WriteStringAsync(
                "Customer processed.");

            return result;
        }
        // Change 4 - Log the error, with the ID only (no personal data)
        catch (Exception ex)
        {
            _logger.LogError(ex, "Customer sync failed for customer {CustomerId}", customerId);

            var result =
                req.CreateResponse(HttpStatusCode.InternalServerError);

            await result.WriteStringAsync(
                "An error occurred.");

            return result;
        }
    }
}
