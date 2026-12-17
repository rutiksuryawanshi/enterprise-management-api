using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Enterprise.Infrastructure.Migrations;

[DbContext(typeof(WorkItemDbContext))]
[Migration("20261217170000_InitialWorkItems")]
public sealed class InitialWorkItems : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "WorkItems",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Status = table.Column<int>(type: "int", nullable: false),
                Title = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WorkItems", row => row.Id);
                table.CheckConstraint("CK_WorkItems_Status", "[Status] IN (0, 1)");
            });
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable(name: "WorkItems");

    protected override void BuildTargetModel(ModelBuilder modelBuilder) =>
        InitialWorkItemsModel.Build(modelBuilder);
}

internal static class InitialWorkItemsModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        modelBuilder.HasAnnotation("ProductVersion", "10.0.16")
            .HasAnnotation("Relational:MaxIdentifierLength", 128);
        modelBuilder.UseIdentityColumns();

        modelBuilder.Entity("Enterprise.Domain.WorkItem", item =>
        {
            item.Property<Guid>("Id").ValueGeneratedNever().HasColumnType("uniqueidentifier");
            item.Property<int>("Status").HasColumnType("int");
            item.Property<string>("Title").IsRequired().HasMaxLength(120).HasColumnType("nvarchar(120)");
            item.HasKey("Id");
            item.ToTable("WorkItems", null, table =>
                table.HasCheckConstraint("CK_WorkItems_Status", "[Status] IN (0, 1)"));
        });
    }
}
