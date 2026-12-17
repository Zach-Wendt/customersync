public class CustomerSyncFunction
{
    private readonly CustomerDbContext _db;
    private readonly IConfiguration _configuration;

    public CustomerSyncFunction(
        CustomerDbContext db,
        IConfiguration configuration)
    {
        _db = db;
        _configuration = configuration;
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

            using var client = new HttpClient();

            // Change 2 - Base URL comes from config
            var baseUrl = _configuration["CustomerApi:BaseUrl"];

            var response = await client.GetAsync(
                $"{baseUrl}/api/customers/{customerId}");

            // Change 3 - Check the API response before using it
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return req.CreateResponse(HttpStatusCode.NotFound);
            }

            if (!response.IsSuccessStatusCode)
            {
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
        catch
        {
            var result =
                req.CreateResponse(HttpStatusCode.InternalServerError);

            await result.WriteStringAsync(
                "An error occurred.");

            return result;
        }
    }
}
