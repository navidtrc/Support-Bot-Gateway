using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore.Storage;

namespace Framework.Core.Contracts.Data.Commands;

public interface IUnitOfWork
{
    Task BeginTransactionAsync();
    Task CommitTransactionAsync();
    Task RollBackAsync();
    IExecutionStrategy CreateExecutionStrategy();
    Task CompleteAsync(CancellationToken cancellationToken);
}
