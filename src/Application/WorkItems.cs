using Enterprise.Domain;

namespace Enterprise.Application;

public interface IWorkItemStore
{
    Task AddAsync(WorkItem item, CancellationToken cancellationToken);
    Task<WorkItem?> FindAsync(Guid id, CancellationToken cancellationToken);
    Task<WorkItem?> CompleteAsync(Guid id, CancellationToken cancellationToken);
}

public sealed record WorkItemView(Guid Id, string Title, string Status)
{
    internal static WorkItemView From(WorkItem item) =>
        new(item.Id, item.Title, item.Status == WorkItemStatus.Open ? "open" : "completed");
}

public sealed class WorkItems(IWorkItemStore store)
{
    public async Task<WorkItemView?> CreateAsync(string? title, CancellationToken cancellationToken)
    {
        var item = WorkItem.Create(title);
        if (item is null)
            return null;

        await store.AddAsync(item, cancellationToken);
        return WorkItemView.From(item);
    }

    public async Task<WorkItemView?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        ToView(await store.FindAsync(id, cancellationToken));

    public async Task<WorkItemView?> CompleteAsync(Guid id, CancellationToken cancellationToken) =>
        ToView(await store.CompleteAsync(id, cancellationToken));

    private static WorkItemView? ToView(WorkItem? item) =>
        item is null ? null : WorkItemView.From(item);
}
