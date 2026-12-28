using System.Security.Cryptography;
using System.Text;

namespace FileProcessor.Api.Middleware;

public class ApiKeyMiddleware
{
    public const string HeaderName = "X-Api-Key";

    private readonly RequestDelegate _next;
    private readonly ILogger<ApiKeyMiddleware> _logger;
    private readonly byte[] _apiKey;

    public ApiKeyMiddleware(RequestDelegate next, IConfiguration configuration, ILogger<ApiKeyMiddleware> logger)
    {
        _next = next;
        _logger = logger;

        var apiKey = configuration["ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("ApiKey is not configured.");
        }

        _apiKey = Encoding.UTF8.GetBytes(apiKey);
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var providedKey = context.Request.Headers[HeaderName].ToString();

        // Fixed-time compare so response times don't give the key away
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(providedKey), _apiKey))
        {
            _logger.LogWarning("Rejected {Method} {Path}: missing or invalid API key",
                context.Request.Method, context.Request.Path);

            await Results.Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                detail: $"A valid {HeaderName} header is required.").ExecuteAsync(context);
            return;
        }

        await _next(context);
    }
}
