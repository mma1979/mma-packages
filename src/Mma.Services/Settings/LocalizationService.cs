namespace Mma.Services.Settings
{
    public class LocalizationService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<LocalizationService> _logger;
        private readonly ICacheService _cacheService;

        public LocalizationService(IServiceScopeFactory scopeFactory, ILogger<LocalizationService> logger, ICacheService cacheService)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
            _cacheService = cacheService;
        }

        public string Translate(string key, string language = LanguageCode.Arabic)
        {
            try
            {
                var cacheKey = $"{key}_{language}";
                var cached = _cacheService.Get<string>(cacheKey);
                if (!string.IsNullOrEmpty(cached)) return cached;

                using var scope = _scopeFactory.CreateScope();
                using var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var value = context.Resources
                    .Include(e => e.Language)
                    .FirstOrDefault(e => e.Key == key && e.Language.LanguageCode == language)?.Value;

                if (string.IsNullOrEmpty(value))
                {
                    _logger.LogInformation($"{DateTime.UtcNow} - {nameof(Translate)}({key}): Key nnot found");
                    return key;
                }
                _cacheService.Set(cacheKey, value);
                return value;

            }
            catch (Exception ex)
            {
                _logger.LogError($"{DateTime.UtcNow} - {nameof(Translate)}({key}): {ex.Message}", ex);
                return key;
            }
        }

        public async Task<string> TranslateAsync(string key, string language = LanguageCode.Arabic)
        {
            try
            {
                var cacheKey = $"{key}_{language}";
                var cached = _cacheService.Get<string>(cacheKey);
                if (!string.IsNullOrEmpty(cached)) return cached;

                using var scope = _scopeFactory.CreateScope();
                using var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var value = (await context.Resources
                    .Include(e => e.Language)
                    .FirstOrDefaultAsync(e => e.Key == key && e.Language.LanguageCode == language))?.Value;

                if (string.IsNullOrEmpty(value))
                {
                    _logger.LogInformation($"{DateTime.UtcNow} - {nameof(Translate)}({key}): Key nnot found");
                    return key;
                }
                _cacheService.Set(cacheKey, value);
                return value;

            }
            catch (Exception ex)
            {
                _logger.LogError($"{DateTime.UtcNow} - {nameof(Translate)}({key}): {ex.Message}", ex);
                return key;
            }
        }

        public async Task<string[]> TranslateAsync(string[] keys, string language = LanguageCode.Arabic)
        {
            try
            {
                var cacheKey = $"{string.Join('_', keys)}_{language}_arr";
                var cached = _cacheService.Get<string[]>(cacheKey);
                if (cached != default) return cached;

                using var scope = _scopeFactory.CreateScope();
                using var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

                var found = await context.Resources
                    .AsNoTracking()
                    .Where(e => keys.Contains(e.Key) && e.Language.LanguageCode == language)
                    .Select(e => new { e.Key, e.Value })
                    .ToListAsync();

                var lookup = found
                    .GroupBy(e => e.Key)
                    .ToDictionary(g => g.Key, g => g.First().Value);

                var values = keys.Select(k => lookup.TryGetValue(k, out var val) ? val : k).ToArray();

                if (!values.Any())
                {
                    _logger.LogInformation($"{DateTime.UtcNow} - {nameof(Translate)}([{string.Join(',', keys)}]): Keys not found");
                    return keys;
                }
                _cacheService.Set(cacheKey, values);
                return values;

            }
            catch (Exception ex)
            {
                _logger.LogError($"{DateTime.UtcNow} -{nameof(Translate)}([{string.Join(',', keys)}]): {ex.Message}", ex);
                return keys;
            }
        }

        public async Task<Dictionary<string, string>> TranslateDictAsync(string[] keys, string language = LanguageCode.Arabic)
        {
            try
            {
                var cacheKey = $"{string.Join('_', keys)}_{language}_dict";
                var cached = _cacheService.Get<Dictionary<string, string>>(cacheKey);
                if (cached != default) return cached;

                using var scope = _scopeFactory.CreateScope();
                using var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

                var found = await context.Resources
                    .AsNoTracking()
                    .Where(e => keys.Contains(e.Key) && e.Language.LanguageCode == language)
                    .Select(e => new { e.Key, e.Value })
                    .ToListAsync();

                var lookup = found
                    .GroupBy(e => e.Key)
                    .ToDictionary(g => g.Key, g => g.First().Value);

                var dict = keys.Distinct().ToDictionary(k => k, k => lookup.TryGetValue(k, out var val) ? val : k);
                if (dict.Count <= 0)
                {
                    _logger.LogInformation($"{DateTime.UtcNow} - {nameof(Translate)}([{string.Join(',', keys)}]): Keys not found");
                    return keys.ToDictionary(e => e, e => e);
                }
                _cacheService.Set(cacheKey, dict);
                return dict;

            }
            catch (Exception ex)
            {
                _logger.LogError($"{DateTime.UtcNow} -{nameof(Translate)}([{string.Join(',', keys)}]): {ex.Message}", ex);
                return keys.ToDictionary(e => e, e => e);
            }
        }
    }
}
