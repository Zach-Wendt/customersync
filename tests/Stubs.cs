// Parts the brief did not supply, written to match how the code uses them.
global using System.Net;
global using System.Net.Http.Json;
global using Microsoft.Azure.Functions.Worker;
global using Microsoft.Azure.Functions.Worker.Http;
global using Microsoft.Data.SqlClient;
global using Microsoft.EntityFrameworkCore;
global using Microsoft.Extensions.Configuration;
global using Microsoft.Extensions.Logging;

public class Customer
{
    public int Id { get; set; }
    public string? Name { get; set; }
    public string? Email { get; set; }
}

public class CustomerEntity
{
    public int Id { get; set; }
    public int ExternalId { get; set; }
    public string? Name { get; set; }
    public string? Email { get; set; }
    public DateTime ImportedDate { get; set; }
}

public class CustomerDbContext(DbContextOptions<CustomerDbContext> options) : DbContext(options)
{
    public DbSet<CustomerEntity> Customers => Set<CustomerEntity>();
}
