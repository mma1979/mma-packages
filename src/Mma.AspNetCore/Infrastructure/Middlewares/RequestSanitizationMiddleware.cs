namespace Mma.AspNetCore.Infrastructure.Middlewares
{
    public class RequestSanitizationMiddleware : IMiddleware
    {
        public async Task InvokeAsync(HttpContext context, RequestDelegate next)
        {
            // Check if the request has a body and it's a text-based content type (you can modify this based on your requirements)
            if (context.Request.HasTextJsonContentType())
            {
                // Read and sanitize the request body
                var originalBodyStream = context.Request.Body;
                try
                {
                    using (var requestBodyStreamReader = new StreamReader(originalBodyStream))
                    {
                        var requestBody = await requestBodyStreamReader.ReadToEndAsync();
                        var sanitizedRequestBody = SanitizePayload(requestBody);
                        var sanitizedBytes = Encoding.UTF8.GetBytes(sanitizedRequestBody);
                        context.Request.Body = new MemoryStream(sanitizedBytes);
                        context.Request.ContentLength = sanitizedBytes.Length;
                    }

                    // Continue processing the request
                    await next(context);
                }
                finally
                {
                    context.Request.Body = originalBodyStream;
                }
            }
            else
            {
                // If the request doesn't need sanitization, continue processing it
                await next(context);
            }
        }

        private static string SanitizePayload(string payload)
        {
            if (string.IsNullOrEmpty(payload))
            {
                return payload;
            }

            // Neutralize inline script tags without corrupting valid JSON characters such as apostrophes.
            payload = payload.Replace("<script>", "&lt;script&gt;", StringComparison.OrdinalIgnoreCase)
                             .Replace("</script>", "&lt;/script&gt;", StringComparison.OrdinalIgnoreCase);

            return payload;
        }


    }

    public static class HttpRequestExtensions
    {
        // Check if the request content type is JSON
        public static bool HasTextJsonContentType(this HttpRequest request)
        {
            return request.ContentType != null &&
                   request.ContentType.StartsWith("application/json", StringComparison.OrdinalIgnoreCase);
        }
    }
}
