using System.Text.Json.Serialization;
using Kilnmark.Api.Endpoints;
using Kilnmark.Api.Errors;
using Kilnmark.Api.Repositories;
using Kilnmark.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new()
    {
        Title = "Kilnmark",
        Version = "v1",
        Description = "Pottery studio kiln catalog and firing queue API."
    });
});
builder.Services.AddProblemDetails();

builder.Services.AddSingleton<InMemoryKilnStore>();
builder.Services.AddSingleton<IKilnStore>(sp => sp.GetRequiredService<InMemoryKilnStore>());
builder.Services.AddSingleton<KilnService>();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? ["*"];
        if (origins.Length == 1 && origins[0] == "*")
        {
            policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
        }
        else
        {
            policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().AllowCredentials();
        }
    });
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    app.Services.GetRequiredService<IKilnStore>().SeedDemo();
}

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var feature = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>();
        var exception = feature?.Error;

        var (status, title) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Not Found"),
            ValidationException => (StatusCodes.Status400BadRequest, "Validation Error"),
            ConflictException => (StatusCodes.Status409Conflict, "Conflict"),
            _ => (StatusCodes.Status500InternalServerError, "Server Error")
        };

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new
        {
            title,
            detail = exception?.Message ?? "An unexpected error occurred.",
            status
        });
    });
});

app.UseCors();

app.MapGet("/", () => Results.Ok(new
{
    service = "Kilnmark",
    version = "1.0.0",
    docs = "/swagger",
    health = "/health"
}))
.ExcludeFromDescription();

app.MapGet("/health", () => Results.Ok(new
{
    status = "ok",
    service = "Kilnmark",
    env = app.Environment.EnvironmentName
}))
.WithTags("Health")
.WithName("Health");

app.MapKilnEndpoints();

app.Run();

public partial class Program;
