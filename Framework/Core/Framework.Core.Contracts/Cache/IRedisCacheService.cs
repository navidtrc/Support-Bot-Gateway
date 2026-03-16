using System;
using System.Threading.Tasks;

namespace Framework.Core.Contracts.Cache;

public interface IRedisCacheService
{
    Task SetAsync<T>(string key, T value, TimeSpan? expiry = null);
    Task<T?> GetAsync<T>(string key);
    Task RemoveAsync(string key);
    Task<T> GetOrCreateAsync<T>(string redisKey, Func<Task<T>> factory);
}