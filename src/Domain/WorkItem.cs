namespace Enterprise.Domain;

public enum WorkItemStatus { Open = 0, Completed = 1 }

public sealed record WorkItem
{
    public const int MaximumTitleLength = 120;
    public Guid Id { get; }
    public string Title { get; }
    public WorkItemStatus Status { get; private init; }

    private WorkItem(Guid id, string title)
    {
        Id = id;
        Title = title;
        Status = WorkItemStatus.Open;
    }

    public static WorkItem? Create(string? title)
    {
        var normalized = title?.Trim();
        return string.IsNullOrEmpty(normalized) || normalized.Length > MaximumTitleLength
            ? null
            : new WorkItem(Guid.NewGuid(), normalized);
    }

    public WorkItem Complete() =>
        Status == WorkItemStatus.Completed ? this : this with { Status = WorkItemStatus.Completed };
}
