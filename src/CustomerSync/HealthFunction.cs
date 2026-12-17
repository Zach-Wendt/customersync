public class HealthFunction
{
    // Change 5 - Health check for the deploy smoke test. Returns no data.
    // Exclude /api/health from Entra sign-in, or the smoke test gets 401.
    [Function("Health")]
    public HttpResponseData Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "health")]
        HttpRequestData req)
    {
        return req.CreateResponse(HttpStatusCode.OK);
    }
}
