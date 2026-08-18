using API.Extensions;
using API.Middleware;
using API.Services;
using Application;
using Application.Interfaces;
using Core.Common;
using Infrastructure;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.AddDmsSerilog();

builder.Services.Configure<AuthSettings>(
    builder.Configuration.GetSection(AuthSettings.SectionName));

// CurrentUserService lives in the API project because it reads HttpContext;
// Infrastructure depends only on the ICurrentUserService abstraction in Core.
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration)
    .AddJwtAuthentication(builder.Configuration, builder.Environment)
    .AddDmsCors(builder.Configuration)
    .AddDmsPerformance()
    .AddDmsControllers()
    .AddDmsSwagger();

var app = builder.Build();

// Schema first: seeding writes rows, and rows need the columns to exist.
await app.MigrateDatabaseAsync();
await app.SeedDatabaseAsync();

// Correlation first: everything downstream, including the error handler and the
// request-logging summary, uses its id.
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseDmsRequestLogging();
app.UseResponseCompression();
app.UseMiddleware<ExceptionMiddleware>();

// Fills the empty body that the framework returns for 401/403/404-route/405 so the
// client never has to special-case a response without the standard error contract.
app.UseStatusCodePages(async statusCodeContext =>
{
    var response = statusCodeContext.HttpContext.Response;

    if (response.ContentLength.HasValue || response.HasStarted)
    {
        return;
    }

    response.ContentType = "application/json";

    var message = response.StatusCode switch
    {
        StatusCodes.Status401Unauthorized => "Authentication is required to access this resource.",
        StatusCodes.Status403Forbidden => "You do not have permission to perform this action.",
        StatusCodes.Status404NotFound => "The requested endpoint does not exist.",
        StatusCodes.Status405MethodNotAllowed => "That HTTP method is not supported for this endpoint.",
        _ => "The request could not be completed."
    };

    await response.WriteAsJsonAsync(
        ApiErrorResponse.Create(message, statusCodeContext.HttpContext.TraceIdentifier));
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseCors(CorsServiceExtensions.PolicyName);
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

try
{
    Log.Information("DMS API starting in {Environment}", app.Environment.EnvironmentName);
    app.Run();
}
catch (Exception ex)
{
    // Without this a startup failure — a bad connection string, an invalid JWT
    // key — dies before any sink is flushed and leaves nothing to diagnose.
    Log.Fatal(ex, "DMS API terminated unexpectedly during startup");
    throw;
}
finally
{
    Log.CloseAndFlush();
}
