using System.Reflection;
using Framework.Core.Contracts.Cache;
using Microsoft.Extensions.Caching.Distributed;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

public class RedisCacheService : IRedisCacheService
{
    private readonly IDistributedCache _cache;

    public RedisCacheService(IDistributedCache cache)
    {
        _cache = cache;
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? expiry = null)
    {
        if (expiry is null)
            expiry = TimeSpan.FromHours(3);
        var options = new DistributedCacheEntryOptions();
        if (expiry.HasValue)
            options.SetAbsoluteExpiration(expiry.Value);

        var json = JsonConvert.SerializeObject(value);
        await _cache.SetStringAsync(key, json, options);
    }

    public async Task<T?> GetAsync<T>(string key)
    {
        var json = await _cache.GetStringAsync(key);
        return json == null
            ? default
            : JsonConvert.DeserializeObject<T>(json, new JsonSerializerSettings
            {
                ConstructorHandling = ConstructorHandling.AllowNonPublicDefaultConstructor,
                ContractResolver = new PrivateSetterContractResolver()
            });
    }

    public async Task RemoveAsync(string key)
    {
        await _cache.RemoveAsync(key);
    }
    
    public async Task<T> GetOrCreateAsync<T>(string redisKey, Func<Task<T>> factory)
    {
        var cached = await GetAsync<T>(redisKey);
        if (cached != null) return cached;

        var data = await factory();
        await SetAsync(redisKey, data, TimeSpan.FromDays(1));
        return data;
    }
}

public class PrivateSetterContractResolver : DefaultContractResolver
{
    protected override JsonProperty CreateProperty(MemberInfo member, MemberSerialization memberSerialization)
    {
        var prop = base.CreateProperty(member, memberSerialization);

        if (!prop.Writable)
        {
            var property = member as PropertyInfo;
            if (property?.GetSetMethod(true) != null)
            {
                prop.Writable = true;
            }
        }

        return prop;
    }
}