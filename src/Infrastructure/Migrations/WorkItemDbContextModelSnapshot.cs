using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Enterprise.Infrastructure.Migrations;

[DbContext(typeof(WorkItemDbContext))]
public sealed class WorkItemDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder) =>
        InitialWorkItemsModel.Build(modelBuilder);
}
