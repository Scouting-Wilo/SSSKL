var builder = DistributedApplication.CreateBuilder(args);

var sql = builder.AddSqlServer("sqlserver").WithDataVolume();
var db = sql.AddDatabase("db");

var storage = builder.AddAzureStorage("storage").RunAsEmulator(c => c.WithDataVolume());
var blobs = storage.AddBlobs("blobs");

var backend = builder.AddDotnetProject("ssskl", "../SSSKL.Web/SSSKL.Web.csproj")
    .WithEndpoint("http", endpoint =>
    {
        endpoint.Port = 5251;
    })
    .WithUrl("/scalar")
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
