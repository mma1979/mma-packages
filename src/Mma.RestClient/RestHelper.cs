using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;

namespace Mma.RestClient
{
    /// <summary>
    /// Asynchronous HTTP client helper for invoking external REST APIs with System.Text.Json deserialization.
    /// </summary>
    public class RestHelper
    {
        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        public string BaseUrl { get; set; }
        public string Token { get; set; }

        public async Task<T> APICaller<T>(string resource, Method method, object body,
                                List<Tuple<string, object>> urlSegments = null,
                                List<Tuple<string, object>> parameters = null,
                                List<Tuple<string, string>> headers = null,
                                List<string> files = null,
                                X509Certificate2 certificate = null)
        {
            RestClientOptions options = certificate != null
                ? new RestClientOptions(BaseUrl)
                {
                    ClientCertificates = new X509CertificateCollection { certificate },
                    RemoteCertificateValidationCallback = (sender, cert, chain, sslPolicyErrors) => sslPolicyErrors == SslPolicyErrors.None
                }
                : new RestClientOptions(BaseUrl);

            using var client = new RestSharp.RestClient(options);

            var request = new RestRequest(resource, method)
            {
                Timeout = TimeSpan.FromMinutes(1)
            };

            if (!string.IsNullOrEmpty(Token))
            {
                request.AddHeader("Authorization", Token);
            }

            if (parameters != null && parameters.Any())
            {
                parameters.ForEach(p => request.AddParameter(p.Item1, p.Item2?.ToString()));
            }

            if (urlSegments != null && urlSegments.Any())
            {
                urlSegments.ForEach(s => request.AddUrlSegment(s.Item1, s.Item2?.ToString()));
            }

            if (headers != null && headers.Any())
            {
                headers.ForEach(h => request.AddHeader(h.Item1, h.Item2));
            }

            if (files != null && files.Any())
            {
                files.ForEach(f => request.AddFile("content", f));
            }

            if (body != null)
            {
                request.RequestFormat = DataFormat.Json;
                request.AddJsonBody(body);
            }

            var response = await client.ExecuteAsync<T>(request).ConfigureAwait(false);

            if (response.StatusCode != HttpStatusCode.OK &&
                    response.StatusCode != HttpStatusCode.BadRequest)
            {
                // Never serialize raw request body into exception messages (may contain credentials/PII).
                string message = $"Error retrieving response from {method}: {BaseUrl}{resource} (HTTP {(int)response.StatusCode}). {response.ErrorException?.Message}";
                throw new HttpRequestException(message, response.ErrorException, response.StatusCode);
            }

            if (string.IsNullOrWhiteSpace(response.Content))
            {
                return default;
            }

            return JsonSerializer.Deserialize<T>(response.Content, SerializerOptions);
        }

        public async Task<T> Delete<T>(string resource, object body = null,
                                List<Tuple<string, object>> urlSegments = null,
                                List<Tuple<string, object>> parameters = null,
                                List<Tuple<string, string>> headers = null,
                                List<string> files = null)
        {
            var res = await APICaller<T>(resource, Method.Delete, body, urlSegments, parameters, headers, files).ConfigureAwait(false);
            return res;
        }

        public async Task<T> Get<T>(string resource, object body = null,
                                List<Tuple<string, object>> urlSegments = null,
                                List<Tuple<string, object>> parameters = null,
                                List<Tuple<string, string>> headers = null,
                                List<string> files = null)
        {
            var res = await APICaller<T>(resource, Method.Get, body, urlSegments, parameters, headers, files).ConfigureAwait(false);
            return res;
        }



        public async Task<T> Post<T>(string resource, object body,
                                List<Tuple<string, object>> urlSegments = null,
                                List<Tuple<string, object>> parameters = null,
                                List<Tuple<string, string>> headers = null,
                                List<string> files = null)
        {
            var res = await APICaller<T>(resource, Method.Post, body, urlSegments, parameters, headers, files).ConfigureAwait(false);
            return res;
        }

        public async Task<T> Put<T>(string resource, object body,
                                List<Tuple<string, object>> urlSegments = null,
                                List<Tuple<string, object>> parameters = null,
                                List<Tuple<string, string>> headers = null,
                                List<string> files = null)
        {
            var res = await APICaller<T>(resource, Method.Put, body, urlSegments, parameters, headers, files).ConfigureAwait(false);
            return res;
        }



    }

    public static class RestHelperExtensions
    {
        public static IServiceCollection AddRestHelper(this IServiceCollection serviceCollection, Action<RestHelper> optionsAction = null, ServiceLifetime contextLifetime = ServiceLifetime.Scoped, ServiceLifetime optionsLifetime = ServiceLifetime.Scoped)
        {
            serviceCollection.TryAdd(
                new ServiceDescriptor(
                    typeof(RestHelper),
                    provider =>
                    {
                        var instance = new RestHelper();
                        optionsAction?.Invoke(instance);
                        return instance;
                    },
                    contextLifetime));

            return serviceCollection;
        }


    }
}
