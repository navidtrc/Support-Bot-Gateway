using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Framework.Core.Contracts.Data.Commands;
using Framework.Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace Framework.Core.Contracts.Data.Queries;

/// <summary>
/// تعریف کوئری‌های پایه مورد نیاز در سامانه در این Interface قرار می‌گیرد.
/// </summary>
public interface IQueryRepository<TEntity> : IQueryRepository<TEntity, long>
    where TEntity : AggregateRoot<long>;

public interface IQueryRepository<TEntity, TId>
    where TEntity : AggregateRoot<TId>
    where TId : struct,
    IComparable,
    IComparable<TId>,
    IConvertible,
    IEquatable<TId>,
    IFormattable
{
    IQueryable<TEntity> GetAsNoTracking { get; }
    
    Task<TEntity> GetByIdAsync(CancellationToken cancellationToken, TId id);
    void Attach(TEntity entity);
    void Detach(TEntity entity);
    void LoadCollection<TProperty>(TEntity entity, Expression<Func<TEntity, IEnumerable<TProperty>>> collectionProperty)
        where TProperty : class;

    Task LoadCollectionAsync<TProperty>(TEntity entity,
        Expression<Func<TEntity, IEnumerable<TProperty>>> collectionProperty, CancellationToken cancellationToken)
        where TProperty : class;

    void LoadReference<TProperty>(TEntity entity, Expression<Func<TEntity, TProperty>> referenceProperty)
        where TProperty : class;

    Task LoadReferenceAsync<TProperty>(TEntity entity, Expression<Func<TEntity, TProperty>> referenceProperty,
        CancellationToken cancellationToken) where TProperty : class;
}