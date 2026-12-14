using System.Buffers.Text;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;

namespace Mma.RestClient
{
    public class RestHelper
    {
        public string BaseUrl { get; set; }
        public string Token { get; set; }


        public Task<T> APICaller<T>(string resource, Method method, object body,
                                List<Tuple<string, object>> urlSegments = null,
                                List<Tuple<string, object>> parameters = null,
                                List<Tuple<string, string>> headers = null,
                                List<string> files = null,
                                X509Certificate2 certificate = null)
        {

            RestSharp.RestClient client;
            if (certificate != null)
            {
                var options = new RestClientOptions(BaseUrl)
                {
                    ClientCertificates = new X509CertificateCollection { certificate },
                    RemoteCertificateValidationCallback = (sender, cert, chain, sslPolicyErrors) => sslPolicyErrors == SslPolicyErrors.None
                };
                client = new RestSharp.RestClient(options);
            }
            else
            {
                client = new RestSharp.RestClient(BaseUrl);
            }


            var request = new RestRequest(resource, method);
            request.Timeout = TimeSpan.FromMinutes(1);

            if (!string.IsNullOrEmpty(Token))
            {
                request.AddHeader("Authorization", Token);
            }

            if (parameters != null && parameters.Any())
            {
                parameters.ForEach(p => request.AddParameter(p.Item1, p.Item2.ToString()));
            }

            if (urlSegments != null && urlSegments.Any())
            {
                urlSegments.ForEach(s => request.AddUrlSegment(s.Item1, s.Item2.ToString()));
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
            var response = client.Execute<T>(request);


            if (response.StatusCode != HttpStatusCode.OK &&
                    response.StatusCode != HttpStatusCode.BadRequest)
            {
                string message = $"Error retrieving response from {method}: {BaseUrl}{resource} -- {JsonConvert.SerializeObject(body)}.  Check inner details for more info. -- {response.ErrorException?.Message}";


                var exception = new Exception(message, response.ErrorException);
                throw exception;
            }

            var result = JsonConvert.DeserializeObject<T>(response.Content);
            return Task.FromResult(result);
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
