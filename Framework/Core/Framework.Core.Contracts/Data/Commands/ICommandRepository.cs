using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Framework.Core.Domain.Entities;
using Framework.Core.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace Framework.Core.Contracts.Data.Commands;

public interface ICommandRepository<TEntity> : ICommandRepository<TEntity, long>
    where TEntity : AggregateRoot<long>;

public interface ICommandRepository<TEntity, TId> : IUnitOfWork
    where TEntity : AggregateRoot<TId>
    where TId : struct,
    IComparable,
    IComparable<TId>,
    IConvertible,
    IEquatable<TId>,
    IFormattable
{
    Task AddAsync(TEntity entity, CancellationToken cancellationToken, bool saveNow = false);
    Task AddRangeAsync(IEnumerable<TEntity> entities, CancellationToken cancellationToken, bool saveNow = false);

    int ExecuteUpdate(Expression<Func<TEntity, bool>> predicate,
        Expression<Func<SetPropertyCalls<TEntity>, SetPropertyCalls<TEntity>>> setPropertyAction);

    Task<int> ExecuteUpdateAsync(Expression<Func<TEntity, bool>> predicate,
        Expression<Func<SetPropertyCalls<TEntity>, SetPropertyCalls<TEntity>>> setPropertyAction,
        CancellationToken cancellationToken);

    Task UpdateAsync(TEntity entity, CancellationToken cancellationToken, bool saveNow = false);
    Task UpdateRangeAsync(IEnumerable<TEntity> entities, CancellationToken cancellationToken, bool saveNow = false);

    Task DeleteAsync(TEntity entity, CancellationToken cancellationToken,bool saveNow = false); 
    Task DeleteRangeAsync(IEnumerable<TEntity> entities, CancellationToken cancellationToken, bool saveNow = false);
        
    void ClearTrackerAsync(EntityState state);

    IQueryable<TEntity> Get { get; }
    IQueryable<TEntity> GetAsNoTracking { get; }
    IQueryable<TEntity> SqlRaw(string sql);
    void Attach(TEntity entity);
    void Detach(TEntity entity);
    Task<TEntity> GetByIdAsync(CancellationToken cancellationToken, TId id);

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