using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using Scalar.AspNetCore;
using Weather.Api;
using Weather.Api.Endpoints;
using Weather.Data;
using Weather.Eccodes;
using Weather.Rendering;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddWeatherData(builder.Configuration);
builder.Services.AddSingleton<FieldRenderer>();
builder.Services.AddSingleton<ColorScaleCatalog>();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));

var app = builder.Build();

EccodesLibrary.Configure(app.Services.GetRequiredService<IOptions<WeatherOptions>>().Value.EccodesLibraryPath);

app.UseExceptionHandler();
app.UseCors();

// Interfejs webowy serwowany przez API (uruchomienie bez Dockera); w Dockerze robi to nginx.
if (app.Configuration["StaticFiles"] is { Length: > 0 } staticFiles)
{
    app.UseFileServer(new FileServerOptions
    {
        FileProvider = new PhysicalFileProvider(Path.GetFullPath(staticFiles, app.Environment.ContentRootPath)),
    });
}

app.MapOpenApi("/api/openapi/{documentName}.json");
app.MapScalarApiReference("/api/docs", o => o.WithOpenApiRoutePattern("/api/openapi/{documentName}.json"));

app.MapGroup("/api")
    .MapMetadataEndpoints()
    .MapFieldEndpoints();

app.Run();

public partial class Program;
