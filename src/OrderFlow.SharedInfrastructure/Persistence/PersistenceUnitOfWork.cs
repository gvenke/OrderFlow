using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System;
using System.Collections.Generic;
using System.Text;
using System.Data;


namespace OrderFlow.SharedInfrastructure.Persistence
{
    public class PersistenceUnitOfWork<T>(T context) : IUnitOfWork where T : DbContext
    {
        private IDbContextTransaction? _currentTransaction;

        public async Task<IAsyncDisposable> BeginTransactionAsync(CancellationToken cancellationToken = default)
        {
            if (_currentTransaction is not null)
            {
                return NoopAsyncDisposable.Instance; // Safe no-op for nested calls
            }

            _currentTransaction = await context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

            return new TransactionScopeWrapper(_currentTransaction, () => _currentTransaction = null);
        }

        public async Task CommitTransactionAsync(CancellationToken cancellationToken = default)
        {
            if (_currentTransaction is null) return;
            await _currentTransaction.CommitAsync(cancellationToken);
        }

        public async Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
        {
            if (_currentTransaction is null) return;
            await _currentTransaction.RollbackAsync(cancellationToken);
        }

        public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            await context.SaveChangesAsync(cancellationToken);
        }

        public sealed class TransactionScopeWrapper(
            IDbContextTransaction transaction,
            Action onDisposed) : IAsyncDisposable
        {
            public async ValueTask DisposeAsync()
            {
                await transaction.DisposeAsync();
                onDisposed();
            }
        }

        public sealed class NoopAsyncDisposable : IAsyncDisposable
        {
            public static readonly NoopAsyncDisposable Instance = new();
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }


}
