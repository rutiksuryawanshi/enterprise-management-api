using Enterprise.Application;
using Enterprise.Domain;
using Microsoft.EntityFrameworkCore;

namespace Enterprise.Infrastructure;

public sealed class SqlWorkItemStore(WorkItemDbContext db) : IWorkItemStore
{
    public async Task AddAsync(WorkItem item, CancellationToken cancellationToken)
    {
        db.WorkItems.Add(item);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<WorkItem?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        db.WorkItems.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, cancellationToken);

    public async Task<WorkItem?> CompleteAsync(Guid id, CancellationToken cancellationToken)
    {
        // A single conditional UPDATE is the concurrency boundary. Concurrent retries
        // either advance the row once or read that it is already complete. Nothing can
        // reopen or delete an item through this API.
        await db.WorkItems
            .Where(item => item.Id == id && item.Status == WorkItemStatus.Open)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Status, WorkItemStatus.Completed),
                cancellationToken);

        return await FindAsync(id, cancellationToken);
    }
}
