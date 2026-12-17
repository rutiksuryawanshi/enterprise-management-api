using System.Collections.Concurrent;
using Enterprise.Application;
using Enterprise.Domain;

namespace Enterprise.Api;

internal sealed class InMemoryWorkItemStore : IWorkItemStore
{
    private readonly ConcurrentDictionary<Guid, WorkItem> _items = new();

    public Task AddAsync(WorkItem item, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_items.TryAdd(item.Id, item))
            throw new InvalidOperationException("The work item ID is already in use.");

        return Task.CompletedTask;
    }

    public Task<WorkItem?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_items.GetValueOrDefault(id));
    }

    public Task<WorkItem?> CompleteAsync(Guid id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        while (_items.TryGetValue(id, out var current))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var next = current.Complete();
            if (_items.TryUpdate(id, next, current))
                return Task.FromResult<WorkItem?>(next);
        }

        return Task.FromResult<WorkItem?>(null);
    }
}
