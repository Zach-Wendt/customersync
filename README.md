# CustomerSync

My changes to CustomerSync, an Azure Function that reads a customer from an internal API and writes it to an
on-premises SQL Server, to get it ready for production.

## Commits

The first commit is the code as it was supplied. Each of the next five commits is one change, numbered in
priority order. A `// Change N` comment marks each edit in the code.

1. Require authentication on the endpoint.
2. Move the database password to Key Vault and set configuration per environment.
3. Check the API response and stop duplicate inserts.
4. Reuse the HTTP client and log failures.
5. Test, scan and deploy one build to Dev, Test and Prod.

## Tests

The supplied code did not include `CustomerDbContext`, `Customer`, the project file or a solution file.
`tests/Stubs.cs` stands in for those types, so the real files in `src/CustomerSync` compile and run.

`tests/Tests` holds the five ranked tests and three of the other cases, ten test cases in all. To run them
(needs the .NET 8 SDK):

```
dotnet test tests/Tests/Tests.csproj
```

The `Tests` workflow runs the same command on GitHub. `azure-pipelines.yml` is the pipeline I propose for Azure
DevOps. It expects the full solution, so it does not run in this repo.
