using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DockerUpdateGuard.Data.Migrations;

/// <inheritdoc />
public partial class Update8 : Migration
{
    #region Migration

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(name: "StateChangedAtUtc",
                                                   table: "ObservedImages",
                                                   type: "timestamp with time zone",
                                                   nullable: true);

        migrationBuilder.AddColumn<int>(name: "StateReason",
                                        table: "ObservedImages",
                                        type: "integer",
                                        nullable: false,
                                        defaultValue: 0);

        migrationBuilder.Sql("UPDATE \"ObservedImages\" SET \"StateReason\" = CASE WHEN \"Source\" = 3 THEN 2 ELSE 1 END WHERE \"IsEnabled\" = FALSE");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "StateChangedAtUtc",
                                    table: "ObservedImages");

        migrationBuilder.DropColumn(name: "StateReason",
                                    table: "ObservedImages");
    }

    #endregion // Migration
}