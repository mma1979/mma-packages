namespace Mma.AspNetCore.Infrastructure.Helpers
{
    public class PermissionsHelper
    {
        private readonly AppSettings _appSettings;
        private readonly IHttpContextAccessor _contextAccessor;
        private readonly RestHelper _restHelper;

        public PermissionsHelper(IOptions<AppSettings> options, IHttpContextAccessor contextAccessor, RestHelper restHelper)
        {
            _appSettings = options.Value;
            _contextAccessor = contextAccessor;
            _restHelper = restHelper;
        }

        /// <summary>
        /// Retrieves effective permissions for the currently authenticated user from the AccessControl API
        /// (works with both JWE and JWT without client-side token decryption).
        /// </summary>
        public async Task<T> GetMyPermissionsAsync<T>()
        {
            var token = _contextAccessor.HttpContext?.Request.Cookies["Token"]
                ?? _contextAccessor.HttpContext?.Request.Headers.Authorization.ToString().Replace("Bearer ", string.Empty, StringComparison.OrdinalIgnoreCase);

            var headers = string.IsNullOrWhiteSpace(token)
                ? null
                : new List<Tuple<string, object>> { Tuple.Create<string, object>("Authorization", $"Bearer {token}") };

            return await _restHelper.Get<T>(_appSettings.APIEndPoint, "api/v1/AccessControl/me", headers).ConfigureAwait(false);
        }
    }
}
