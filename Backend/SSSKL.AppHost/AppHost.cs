var builder = DistributedApplication.CreateBuilder(args);

// SQL Server by default; `dotnet run --project Backend/SSSKL.AppHost -- --Database:Provider=PostgreSql` (or the
// Database__Provider environment variable) runs the stack on PostgreSQL instead.
var postgres = string.Equals(builder.Configuration["Database:Provider"], "PostgreSql", StringComparison.OrdinalIgnoreCase);
IResourceBuilder<IResourceWithConnectionString> db = postgres
    ? builder.AddPostgres("postgres").WithDataVolume().AddDatabase("db")
    : builder.AddSqlServer("sqlserver").WithDataVolume().AddDatabase("db");

var storage = builder.AddAzureStorage("storage").RunAsEmulator(c => c.WithDataVolume());
var blobs = storage.AddBlobs("blobs");

var backend = builder.AddDotnetProject("ssskl", "../SSSKL.Web/SSSKL.Web.csproj")
    .WithEndpoint("http", endpoint =>
    {
        endpoint.Port = 5251;
    })
    .WithUrl("/scalar")
    .WithEnvironment("Database__Provider", postgres ? "PostgreSql" : "SqlServer")
    .WithReference(db)
    .WithReference(blobs)
    .WaitFor(db)
    .WaitFor(blobs);

// Frontend/Dockerfile is used when publishing.
builder.AddJavaScriptApp("frontend", "../../Frontend", "start")
    .WithReference(backend)
    .WaitFor(backend)
    .WithHttpsEndpoint(port: 4200, env: "PORT")
    .WithExternalHttpEndpoints();

await builder.Build().RunAsync();
