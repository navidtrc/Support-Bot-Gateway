using dt_bots.Infrastructure.EF.Extensions;
using dt_bots.WebApi.Grpc.Endpoints;
using dt_bots.WebApi.WebExtensions;
using Framework.EndPoints.Web.Middleware;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

var envName = Environment.GetEnvironmentVariable("ENV_NAME");

if ("KUBER-DEV".Equals(envName, StringComparison.OrdinalIgnoreCase))
    builder.Configuration.AddJsonFile("config/appsettings.json");

builder.WebHost.ConfigureKestrel((context, options) =>
{
    var grpcPort = Convert.ToInt32(builder.Configuration["Url:GrpcPort"]);

    options.ListenAnyIP(grpcPort, listenOptions => { listenOptions.Protocols = HttpProtocols.Http2; });
    Log.Information("Listening for gRPC on port {grpcPort}", grpcPort);
});

builder.AddMicroservice();

var app = builder.Build();


app.UseCustomExceptionHandler();

await app.InitialiseDatabaseAsync();

app.MapGrpcService<CompanyGrpcService>();

if (!app.Environment.IsProduction())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
//app.UseCors();
//app.UseCustomHealthChecks();
app.UseHttpsRedirection();
//app.UseAuthentication();
//app.UseAuthorization();
app.UseSerilogRequestLogging();
app.MapControllers();
app.Run();