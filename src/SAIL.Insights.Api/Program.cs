using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Identity.Web;
using Quartz;
using SAIL.Insights.Api.Jobs;
using SAIL.Insights.Api.Metadata;
using SAIL.Insights.Api.Security;
using SAIL.Insights.Api.Semantic;
using SAIL.Insights.Api.Services;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// ---------------------------------------------------------------- Authentication
// Production: Microsoft Entra ID bearer tokens. Development: optional X-Dev-User personas.
var authMode = config.GetValue("Auth:Mode", "EntraId");
if (authMode == "Development")
{
    if (!builder.Environment.IsDevelopment())
        throw new InvalidOperationException("Auth:Mode=Development is only allowed in the Development environment.");
    builder.Services.AddAuthentication(DevelopmentAuthHandler.SchemeName)
        .AddScheme<AuthenticationSchemeOptions, DevelopmentAuthHandler>(DevelopmentAuthHandler.SchemeName, null);
}
else
{
    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddMicrosoftIdentityWebApi(config.GetSection("AzureAd"));
}
builder.Services.AddAuthorization();

// ---------------------------------------------------------------- Core services
builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddMemoryCache();

var redis = config.GetConnectionString("Redis");
if (!string.IsNullOrWhiteSpace(redis))
    builder.Services.AddStackExchangeRedisCache(o => { o.Configuration = redis; o.InstanceName = "sail-insights:"; });
else
    builder.Services.AddDistributedMemoryCache();

builder.Services.AddSingleton<IMetadataRepository, SqlMetadataRepository>();
builder.Services.AddSingleton<IQueryExecutor, SqlQueryExecutor>();
builder.Services.AddScoped<ISecurityService, SecurityService>();
builder.Services.AddScoped<QueryService>();

builder.Services.AddHttpClient("jennifer", c =>
{
    c.BaseAddress = new Uri(config.GetValue("Jennifer:BaseUrl", "http://localhost:8000/")!);
    c.Timeout = TimeSpan.FromSeconds(config.GetValue("Jennifer:TimeoutSeconds", 60));
});

// ---------------------------------------------------------------- Background processing (Quartz.NET)
builder.Services.AddQuartz(q =>
{
    q.ScheduleJob<SubscriptionDispatchJob>(
        trigger => trigger
            .WithIdentity("subscription-dispatch-trigger")
            .WithCronSchedule(config.GetValue("Jobs:SubscriptionDispatchCron", "0 0/5 * * * ?")!),
        job => job.WithIdentity(SubscriptionDispatchJob.Key));
});
if (config.GetValue("Jobs:Enabled", true))
    builder.Services.AddQuartzHostedService(o => o.WaitForJobsToComplete = true);

builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(config.GetSection("Cors:Origins").Get<string[]>() ?? ["http://localhost:5173"])
    .AllowAnyHeader()
    .AllowAnyMethod()
    .WithExposedHeaders("Content-Disposition")));

var app = builder.Build();

app.UseExceptionHandler();
if (app.Environment.IsDevelopment()) app.MapOpenApi();

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();

app.Run();

public partial class Program;
