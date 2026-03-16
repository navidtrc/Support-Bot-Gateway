using System.Linq.Expressions;
using Framework.Core.Contracts.Data.Queries;
using Framework.Core.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Utilities.Extensions;

namespace dt_bots.Infrastructure.EF.Persistence.Repositories;

public class QueryRepository<TEntity> : QueryRepository<TEntity, long>, IQueryRepository<TEntity>
    where TEntity : AggregateRoot<long>
{
    public QueryRepository(ApplicationDbContextReadOnly dbContext) : base(dbContext)
    {
    }
}

public class QueryRepository<TEntity, TId> : IQueryRepository<TEntity, TId>
    where TEntity : AggregateRoot<TId>
    where TId : struct,
    IComparable,
    IComparable<TId>,
    IConvertible,
    IEquatable<TId>,
    IFormattable
{
    protected readonly ApplicationDbContextReadOnly _dbContext;
    private DbSet<TEntity> Entities { get; }
    private IDbContextTransaction _dbContextTransaction;

    public QueryRepository(ApplicationDbContextReadOnly dbContext)
    {
        _dbContext = dbContext;
        Entities = _dbContext.Set<TEntity>();
    }
   
    public IQueryable<TEntity> GetAsNoTracking
    {
        get { return Entities.AsNoTracking().Where(w => w.IsArchived == false); }
    }

    public virtual async Task<TEntity?> GetByIdAsync(CancellationToken cancellationToken, TId id)
        => await Entities.FindAsync(id, cancellationToken);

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
}