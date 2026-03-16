using System.Linq.Expressions;
using Framework.Core.Contracts.ApplicationServices.Events;
using Framework.Core.Contracts.Data.Commands;
using Framework.Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Storage;
using Utilities.Extensions;

namespace dt_bots.Infrastructure.EF.Persistence.Repositories;

public class CommandRepository<TEntity> : CommandRepository<TEntity, long>, ICommandRepository<TEntity>
    where TEntity : AggregateRoot<long>
{
    public CommandRepository(ApplicationDbContext dbContext, IEventDispatcher eventDispatcher) : base(dbContext, eventDispatcher)
    {
    }
}
public class CommandRepository<TEntity, TId> : ICommandRepository<TEntity, TId>
    where TEntity : AggregateRoot<TId>
    where TId : struct,
    IComparable,
    IComparable<TId>,
    IConvertible,
    IEquatable<TId>,
    IFormattable
{
    protected readonly ApplicationDbContext _dbContext;
    private DbSet<TEntity> Entities { get; }
    private IDbContextTransaction _dbContextTransaction;
    private readonly IEventDispatcher _eventDispatcher;

    public CommandRepository(ApplicationDbContext dbContext, IEventDispatcher eventDispatcher)
    {
        _dbContext = dbContext;
        Entities = _dbContext.Set<TEntity>();
        _eventDispatcher = eventDispatcher;
    }

    public IQueryable<TEntity> Get
    {
        get { return Entities.Where(w => w.IsArchived == false); }
    }

    public IQueryable<TEntity> GetAsNoTracking
    {
        get { return Entities.AsNoTracking().Where(w => w.IsArchived == false); }
    }

    public virtual async Task<TEntity?> GetByIdAsync(CancellationToken cancellationToken, TId id)
        => await Entities.FindAsync(id, cancellationToken);

    public virtual IQueryable<TEntity> SqlRaw(string sql) => Entities.FromSqlRaw(sql);

    public virtual async Task AddAsync(TEntity entity, CancellationToken cancellationToken, bool saveNow = false)
    {
        Assert.NotNull(entity, nameof(entity));
        await Entities.AddAsync(entity, cancellationToken).ConfigureAwait(false);
        if (saveNow)
            await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public virtual async Task AddRangeAsync(IEnumerable<TEntity> entities, CancellationToken cancellationToken,
        bool saveNow = false)
    {
        Assert.NotNull(entities, nameof(entities));
        await Entities.AddRangeAsync(entities, cancellationToken).ConfigureAwait(false);
        if (saveNow)
            await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public virtual async Task UpdateAsync(TEntity entity, CancellationToken cancellationToken, bool saveNow = false)
    {
        Assert.NotNull(entity, nameof(entity));
        entity.UpdateLastUpdatedOn();
        Entities.Update(entity);
        if (saveNow)
            await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public virtual void ClearTrackerAsync(EntityState state)
    {
        var entries = _dbContext.ChangeTracker.Entries()
            .Where(e => e.State == state)
            .ToList();

        foreach (var entry in entries)
            entry.State = EntityState.Detached;
    }


    public virtual async Task UpdateRangeAsync(IEnumerable<TEntity> entities, CancellationToken cancellationToken,
        bool saveNow = false)
    {
        Assert.NotNull(entities, nameof(entities));
        foreach (var entity in entities)
            entity.UpdateLastUpdatedOn();
        Entities.UpdateRange(entities);
        if (saveNow)
            await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public virtual async Task DeleteAsync(TEntity entity, CancellationToken cancellationToken, bool saveNow = false)
    {
        Assert.NotNull(entity, nameof(entity));
        Entities.Remove(entity);
        if (saveNow)
            await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public virtual async Task DeleteRangeAsync(IEnumerable<TEntity> entities, CancellationToken cancellationToken,
        bool saveNow = false)
    {
        Assert.NotNull(entities, nameof(entities));
        Entities.RemoveRange(entities);
        if (saveNow)
            await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public int ExecuteUpdate(Expression<Func<TEntity, bool>> predicate,
        Expression<Func<SetPropertyCalls<TEntity>, SetPropertyCalls<TEntity>>> setPropertyAction)
    {
        return Entities
            .Where(predicate)
            .ExecuteUpdate(setPropertyAction);
    }

    public async Task<int> ExecuteUpdateAsync(Expression<Func<TEntity, bool>> predicate,
        Expression<Func<SetPropertyCalls<TEntity>, SetPropertyCalls<TEntity>>> setPropertyAction,
        CancellationToken cancellationToken)
    {
        return await Entities
            .Where(predicate)
            .ExecuteUpdateAsync(setPropertyAction, cancellationToken);
    }

    public virtual void Attach(TEntity entity)
    {
        Assert.NotNull(entity, nameof(entity));
        if (_dbContext.Entry(entity).State == EntityState.Detached)
        {
            Entities.Attach(entity);
        }
    }

    public virtual void Detach(TEntity entity)
    {
        Assert.NotNull(entity, nameof(entity));
        var entry = _dbContext.Entry(entity);
        if (entry != null)
        {
            entry.State = EntityState.Detached;
        }
    }

    public async Task CompleteAsync(CancellationToken cancellationToken)
    {
        var entities = _dbContext.ChangeTracker
            .Entries<AggregateRoot>()
            .Where(e => e.Entity.GetEvents() != null && e.Entity.GetEvents().Any())
            .Select(e => e.Entity)
            .ToList();
        await _dbContext.SaveChangesAsync(cancellationToken);
        foreach (var entity in entities)
        {
            foreach (var domainEvent in entity.GetEvents())
            {
                await _eventDispatcher.PublishDomainEventAsync(domainEvent);
            }

            entity.ClearEvents();
        }
    }

    public virtual async Task LoadCollectionAsync<TProperty>(TEntity entity,
        Expression<Func<TEntity, IEnumerable<TProperty>>> collectionProperty, CancellationToken cancellationToken)
        where TProperty : class
    {
        Attach(entity);

        var collection = _dbContext.Entry(entity).Collection(collectionProperty);
        if (!collection.IsLoaded)
        {
            await collection.LoadAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public virtual void LoadCollection<TProperty>(TEntity entity,
        Expression<Func<TEntity, IEnumerable<TProperty>>> collectionProperty)
        where TProperty : class
    {
        Attach(entity);
        var collection = _dbContext.Entry(entity).Collection(collectionProperty);
        if (!collection.IsLoaded)
        {
            collection.Load();
        }
    }

    public virtual async Task LoadReferenceAsync<TProperty>(TEntity entity,
        Expression<Func<TEntity, TProperty>> referenceProperty, CancellationToken cancellationToken)
        where TProperty : class
    {
        Attach(entity);
        var reference = _dbContext.Entry(entity).Reference(referenceProperty);
        if (!reference.IsLoaded)
        {
            await reference.LoadAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public virtual void LoadReference<TProperty>(TEntity entity, Expression<Func<TEntity, TProperty>> referenceProperty)
        where TProperty : class
    {
        Attach(entity);
        var reference = _dbContext.Entry(entity).Reference(referenceProperty);
        if (!reference.IsLoaded)
        {
            reference.Load();
        }
    }

    public async Task BeginTransactionAsync()
    {
        if (_dbContextTransaction is null)
            _dbContextTransaction = await _dbContext.Database.BeginTransactionAsync();
    }

    public async Task CommitTransactionAsync()
    {
        if (_dbContextTransaction != null)
        {
            await _dbContextTransaction.CommitAsync();
            await _dbContextTransaction.DisposeAsync();
            _dbContextTransaction = null;
        }
    }

    public async Task RollBackAsync()
    {
        if (_dbContextTransaction != null)
        {
            await _dbContextTransaction.RollbackAsync();
            await _dbContextTransaction.DisposeAsync();
            _dbContextTransaction = null;
        }
    }

    public IExecutionStrategy CreateExecutionStrategy()
    {
        return _dbContext.Database.CreateExecutionStrategy();
    }
}