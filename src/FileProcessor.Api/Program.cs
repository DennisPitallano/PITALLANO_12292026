using FileProcessor.Api.Endpoints;
using FileProcessor.Api.Middleware;
using FileProcessor.Api.OpenApi;
using FileProcessor.Api.Services;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
builder.Services.AddOpenApi(options => options.AddDocumentTransformer<ApiKeySecurityTransformer>());
builder.Services.AddSingleton<CsvProcessor>();
builder.Services.AddSingleton<ProcessedFileStore>();
builder.Services.AddSingleton<FileTracker>();

var app = builder.Build();

// Load the history now so a bad path stops the app at startup, not on the first upload
app.Services.GetRequiredService<FileTracker>();

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    // Missing form fields and oversized uploads are the caller's fault, not a 500
    StatusCodeSelector = ex => ex is BadHttpRequestException badRequest
        ? badRequest.StatusCode
        : StatusCodes.Status500InternalServerError
});
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseWhen(
    context => context.Request.Path.StartsWithSegments("/api"),
    api => api.UseMiddleware<ApiKeyMiddleware>());

app.MapHealthChecks("/health");
app.MapFileEndpoints();

app.Run();
