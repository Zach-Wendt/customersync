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

            var customer =
                await response.Content.ReadFromJsonAsync<Customer>();

            var existingCustomers =
                await _db.Customers.ToListAsync();

            if (!existingCustomers.Any(x =>
                    x.ExternalId == customer.Id))
            {
                _db.Customers.Add(new CustomerEntity
                {
                    ExternalId = customer.Id,
                    Name = customer.Name,
                    Email = customer.Email,
                    ImportedDate = DateTime.Now
                });

                await _db.SaveChangesAsync();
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
