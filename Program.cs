using MomentumGroves.Data.TrainingImages;
using MomentumGroves.Data;
using MomentumGroves.Service;
using Microsoft.AspNetCore.Mvc.Controllers;
using MomentumGroves.Repositories;
using MomentumGroves.Configuration;

MomentumGroves.Helper.DotEnvLoader.Load(Path.Combine(Directory.GetCurrentDirectory(), ".env"));
var migrate = args.FirstOrDefault() == "migrate-sqlite";
var migrateImages = args.FirstOrDefault() == "migrate-training-images";
var builder = WebApplication.CreateBuilder(migrate || migrateImages ? [] : args);
if (migrate)
{
    Environment.ExitCode = SqliteDataMigration.Run(args[1..], builder.Configuration);
    return;
}

builder.Services.AddApplicationServices();

var app = builder.Build();

if (migrateImages)
{
    Environment.ExitCode = await TrainingImageMigration.RunAsync(app.Services, args[1..]);
    return;
}

app.Services.GetRequiredService<PersonalDatabase>().InitializePostgres();
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

var mobileSyncPort = app.Configuration.GetValue<int?>("MobileSync:Port");
if (mobileSyncPort is int port)
{
    app.Use(async (context, next) =>
    {
        if (context.Connection.LocalPort == port && context.Connection.LocalIpAddress is { } ip &&
            !System.Net.IPAddress.IsLoopback(ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip))
        {
            var path = context.Request.Path;
            var method = context.Request.Method;
            var syncRequest =
                (HttpMethods.IsPost(method) && path == "/api/mobile/foods/import") ||
                ((HttpMethods.IsPost(method) || HttpMethods.IsGet(method)) && path == "/api/mobile/training/sync") ||
                (HttpMethods.IsGet(method) && path.StartsWithSegments("/TrainingImages"));
            if (!context.Request.IsHttps || !syncRequest)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
        }

        await next();
    });
}
else
{
    app.UseHttpsRedirection();
}

app.UseStaticFiles();
app.UseRouting();
app.Use(async (context, next) =>
{
    var action = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
    if (action is null ||
        action.ControllerTypeInfo.AsType() == typeof(MomentumGroves.Controllers.DatabaseInitializationController) ||
        !context.RequestServices.GetRequiredService<DatabaseInitializationService>().GetStatus().RequiresLocalSetup)
    {
        await next();
        return;
    }

    var route = action.AttributeRouteInfo?.Template;
    var isApi = route?.Split('/').Contains("api", StringComparer.OrdinalIgnoreCase) == true;
    if (!isApi && HttpMethods.IsGet(context.Request.Method))
    {
        var setupUrl = context.RequestServices.GetRequiredService<LinkGenerator>()
            .GetPathByAction(context, "Index", "DatabaseInitialization")!;
        context.Response.Redirect(setupUrl);
        return;
    }

    context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
    await context.Response.WriteAsJsonAsync(new
        { message = "Create the local databases in Momentum Groves setup first." });
});
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");

if (!app.Environment.IsEnvironment("Testing"))
{
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = "http://localhost:5000",
            UseShellExecute = true
        });
    });
}

app.Run();
