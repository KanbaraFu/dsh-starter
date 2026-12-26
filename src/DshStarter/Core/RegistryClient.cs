using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace DshStarter.Core
{
    public sealed class RegistryClient
    {
        private sealed class CacheEntry
        {
            public string Version;
            public DateTime FetchedUtc;
        }

        private readonly HttpClient _client;
        private readonly object _sync = new object();
        private readonly Dictionary<string, CacheEntry> _cache =
            new Dictionary<string, CacheEntry>(StringComparer.OrdinalIgnoreCase);
        private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(10);

        public RegistryClient()
        {
#if NET48
            try
            {
                System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
            }
            catch
            {
            }
#endif
            _client = new HttpClient();
            _client.Timeout = TimeSpan.FromSeconds(15);
            _client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue(LauncherOptions.AppName, "1.0"));
        }

        public async Task<string> GetLatestVersionAsync(string packageName, bool useCache, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(packageName)) throw new ArgumentException("包名不能为空", "packageName");

            if (useCache)
            {
                lock (_sync)
                {
                    CacheEntry cached;
                    if (_cache.TryGetValue(packageName, out cached) &&
                        DateTime.UtcNow - cached.FetchedUtc < CacheLifetime)
                    {
                        return cached.Version;
                    }
                }
            }

            string url = "https://registry.npmjs.org/" + EscapePackageName(packageName.Trim()) + "/latest";
            using (HttpResponseMessage response = await _client.GetAsync(url, cancellationToken).ConfigureAwait(false))
            {
                if (!response.IsSuccessStatusCode)
                {
                    throw new InvalidOperationException("npm registry 返回 HTTP " + (int)response.StatusCode);
                }
                string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                RegistryPackageInfo info = JsonCompat.Deserialize<RegistryPackageInfo>(json);
                if (info == null || string.IsNullOrWhiteSpace(info.version))
                {
                    throw new InvalidOperationException("npm registry 响应中没有版本号");
                }

                string version = info.version.Trim();
                lock (_sync)
                {
                    _cache[packageName] = new CacheEntry { Version = version, FetchedUtc = DateTime.UtcNow };
                }
                return version;
            }
        }

        public async Task<string> GetTaggedVersionAsync(string packageName, string tag, bool useCache, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(packageName)) throw new ArgumentException("包名不能为空", "packageName");
            if (string.IsNullOrWhiteSpace(tag)) throw new ArgumentException("tag 不能为空", "tag");

            string normalizedPackage = packageName.Trim();
            string normalizedTag = tag.Trim();
            string cacheKey = normalizedPackage + "|" + normalizedTag;

            if (useCache)
            {
                lock (_sync)
                {
                    CacheEntry cached;
                    if (_cache.TryGetValue(cacheKey, out cached) &&
                        DateTime.UtcNow - cached.FetchedUtc < CacheLifetime)
                    {
                        return cached.Version;
                    }
                }
            }

            string url = "https://registry.npmjs.org/-/package/" + EscapePackageName(normalizedPackage) + "/dist-tags";
            using (HttpResponseMessage response = await _client.GetAsync(url, cancellationToken).ConfigureAwait(false))
            {
                if (!response.IsSuccessStatusCode)
                {
                    throw new InvalidOperationException("npm registry 返回 HTTP " + (int)response.StatusCode);
                }
                string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                Dictionary<string, string> tags = JsonCompat.Deserialize<Dictionary<string, string>>(json);
                if (tags == null || tags.Count == 0)
                {
                    throw new InvalidOperationException("npm registry 响应中没有 dist-tags");
                }

                string version = null;
                foreach (KeyValuePair<string, string> pair in tags)
                {
                    if (string.Equals(pair.Key, normalizedTag, StringComparison.OrdinalIgnoreCase))
                    {
                        version = pair.Value;
                        break;
                    }
                }
                if (string.IsNullOrWhiteSpace(version))
                {
                    throw new InvalidOperationException("npm registry 中不存在 dist-tag \"" + normalizedTag + "\"");
                }

                version = version.Trim();
                lock (_sync)
                {
                    _cache[cacheKey] = new CacheEntry { Version = version, FetchedUtc = DateTime.UtcNow };
                }
                return version;
            }
        }

        public void ClearCache()
        {
            lock (_sync) { _cache.Clear(); }
        }

        private static string EscapePackageName(string packageName)
        {
            string escaped = packageName.Replace("/", "%2F");
            return escaped.Replace(" ", "%20");
        }
    }
}
