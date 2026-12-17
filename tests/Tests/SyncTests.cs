using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

// The five ranked tests from README section 3, run against src/CustomerSync/CustomerSyncFunction.cs.
public class SyncTests
{
    const int Id = 42;
    static readonly string Json = $$"""{"id":{{Id}},"name":"Ann Lee","email":"ann@example.com"}""";

    static HttpResponseMessage Api(HttpStatusCode code, string body = "") =>
        new(code) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };

    static CustomerDbContext Db(string name, params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<CustomerDbContext>().UseInMemoryDatabase(name).AddInterceptors(interceptors).Options);

    static async Task<(HttpStatusCode Status, ListLogger<CustomerSyncFunction> Log, FakeApi Api)> Run(
        CustomerDbContext db, Func<HttpResponseMessage> api, bool enabled = true)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["Processing:EnableCustomerSync"] = enabled.ToString() }).Build();
        var fake = new FakeApi(api);
        var log = new ListLogger<CustomerSyncFunction>();
        var res = await new CustomerSyncFunction(db, config, fake, log).Run(new FakeRequest(), Id);
        return (res.StatusCode, log, fake);
    }

    [Fact] // Test 1
    public async Task New_customer_is_inserted_with_utc_date()
    {
        var db = Db(nameof(New_customer_is_inserted_with_utc_date));
        var (status, _, _) = await Run(db, () => Api(HttpStatusCode.OK, Json));
        Assert.Equal(HttpStatusCode.OK, status);
        var row = Assert.Single(db.Customers);
        Assert.Equal(Id, row.ExternalId);
        Assert.Equal(DateTimeKind.Utc, row.ImportedDate.Kind);
    }

    [Fact] // Test 2
    public async Task Existing_customer_is_not_inserted_again()
    {
        var db = Db(nameof(Existing_customer_is_not_inserted_again));
        db.Customers.Add(new CustomerEntity { ExternalId = Id });
        await db.SaveChangesAsync();
        var (status, _, _) = await Run(db, () => Api(HttpStatusCode.OK, Json));
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Single(db.Customers);
    }

    [Fact] // Test 3
    public async Task Duplicate_key_is_success_other_db_errors_are_500()
    {
        var dup = new DbUpdateException("dup", Sql.Error(2601));
        var (status, _, _) = await Run(Db("t3a", new FailSave(dup)), () => Api(HttpStatusCode.OK, Json));
        Assert.Equal(HttpStatusCode.OK, status);

        var other = new DbUpdateException("other", Sql.Error(547));
        var (status2, log, _) = await Run(Db("t3b", new FailSave(other)), () => Api(HttpStatusCode.OK, Json));
        Assert.Equal(HttpStatusCode.InternalServerError, status2);
        Assert.Contains(log.Entries, e => e.Level == LogLevel.Error && e.Error == other);
    }

    [Theory] // Test 4
    [InlineData(HttpStatusCode.NotFound, HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.InternalServerError, HttpStatusCode.BadGateway)]
    public async Task Api_error_writes_nothing(HttpStatusCode api, HttpStatusCode expected)
    {
        var db = Db("t4" + api);
        var (status, _, _) = await Run(db, () => Api(api));
        Assert.Equal(expected, status);
        Assert.Empty(db.Customers);
    }

    [Theory] // Test 5
    [InlineData("")]
    [InlineData("{not json")]
    [InlineData("""{"id":7,"name":"x","email":"y"}""")]
    public async Task Unusable_api_body_is_502_with_warning(string body)
    {
        var db = Db("t5" + body);
        var (status, log, _) = await Run(db, () => Api(HttpStatusCode.OK, body));
        Assert.Equal(HttpStatusCode.BadGateway, status);
        Assert.Contains(log.Entries, e => e.Level == LogLevel.Warning);
        Assert.Empty(db.Customers);
    }

    [Fact] // Other: sync disabled
    public async Task Disabled_returns_503_without_calling_api()
    {
        var (status, _, api) = await Run(Db("off"), () => Api(HttpStatusCode.OK, Json), enabled: false);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, status);
        Assert.Equal(0, api.Calls);
    }

    [Fact] // Other: timeout, and logs carry no personal data
    public async Task Timeout_is_500_logged_without_name_or_email()
    {
        var (status, log, _) = await Run(Db("timeout"), () => throw new TaskCanceledException("timed out"));
        Assert.Equal(HttpStatusCode.InternalServerError, status);
        Assert.Contains(log.Entries, e => e.Level == LogLevel.Error);
        Assert.DoesNotContain(log.Entries, e => e.Message.Contains("Ann") || e.Message.Contains("@"));
    }
}
