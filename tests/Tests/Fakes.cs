using System.Reflection;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;

class FakeRequest() : HttpRequestData(new Mock<FunctionContext>().Object)
{
    public override Stream Body => Stream.Null;
    public override HttpHeadersCollection Headers => new();
    public override IReadOnlyCollection<IHttpCookie> Cookies => [];
    public override Uri Url => new("http://localhost/api/customers/42");
    public override IEnumerable<ClaimsIdentity> Identities => [];
    public override string Method => "POST";
    public override HttpResponseData CreateResponse() => new FakeResponse(FunctionContext);
}

class FakeResponse(FunctionContext ctx) : HttpResponseData(ctx)
{
    public override HttpStatusCode StatusCode { get; set; }
    public override HttpHeadersCollection Headers { get; set; } = new();
    public override Stream Body { get; set; } = new MemoryStream();
    public override HttpCookies Cookies => throw new NotSupportedException();
}

// Stands in for the Customer API.
class FakeApi(Func<HttpResponseMessage> respond) : HttpMessageHandler, IHttpClientFactory
{
    public int Calls;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
    {
        Calls++;
        return Task.FromResult(respond());
    }
    public HttpClient CreateClient(string name) => new(this, false) { BaseAddress = new("https://api.test/") };
}

record LogEntry(LogLevel Level, string Message, Exception? Error);

class ListLogger<T> : ILogger<T>
{
    public List<LogEntry> Entries = [];
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel level) => true;
    public void Log<TState>(LogLevel level, EventId id, TState state, Exception? ex, Func<TState, Exception?, string> fmt)
        => Entries.Add(new(level, fmt(state, ex), ex));
}

// Makes SaveChanges fail the way SQL Server does.
class FailSave(Exception ex) : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData e, InterceptionResult<int> r, CancellationToken ct = default) => throw ex;
}

static class Sql
{
    // SqlException has no public constructor, so build one by reflection.
    public static SqlException Error(int number)
    {
        const BindingFlags any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
        var ctor = typeof(SqlError).GetConstructors(any).OrderByDescending(c => c.GetParameters().Length).First();
        var ints = 0;
        var args = ctor.GetParameters().Select(p => p.ParameterType switch
        {
            var t when t == typeof(int) => (object)(ints++ == 0 ? number : 0),
            var t when t == typeof(uint) => 0u,
            var t when t == typeof(byte) => (byte)0,
            var t when t == typeof(string) => "test",
            _ => null,
        }).ToArray();
        var error = (SqlError)ctor.Invoke(args);
        var errors = (SqlErrorCollection)Activator.CreateInstance(typeof(SqlErrorCollection), true)!;
        typeof(SqlErrorCollection).GetMethod("Add", any)!.Invoke(errors, [error]);
        var create = typeof(SqlException).GetMethods(any).First(m => m.Name == "CreateException"
            && m.GetParameters().Select(p => p.ParameterType).SequenceEqual([typeof(SqlErrorCollection), typeof(string)]));
        return (SqlException)create.Invoke(null, [errors, "16.0.0"])!;
    }
}
