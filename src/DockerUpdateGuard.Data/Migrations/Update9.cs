using System;

using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace DockerUpdateGuard.Data.Migrations;

/// <inheritdoc />
public partial class Update9 : Migration
{
    #region Migration

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name: "DataProtectionKeys",
                                     columns: table => new
                                                       {
                                                           Id = table.Column<int>(type: "integer", nullable: false)
                                                                     .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                                                           FriendlyName = table.Column<string>(type: "text", nullable: true),
                                                           Xml = table.Column<string>(type: "text", nullable: true)
                                                       },
                                     constraints: table =>
                                                  {
                                                      table.PrimaryKey("PK_DataProtectionKeys", x => x.Id);
                                                  });

        migrationBuilder.CreateTable(name: "SignInSessions",
                                     columns: table => new
                                                       {
                                                           Key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                                                           ProtectedTicket = table.Column<byte[]>(type: "bytea", nullable: false),
                                                           ExpiresAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                                                       },
                                     constraints: table =>
                                                  {
                                                      table.PrimaryKey("PK_SignInSessions", x => x.Key);
                                                  });

        migrationBuilder.CreateIndex(name: "IX_SignInSessions_ExpiresAtUtc",
                                     table: "SignInSessions",
                                     column: "ExpiresAtUtc");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "DataProtectionKeys");

        migrationBuilder.DropTable(name: "SignInSessions");
    }

    #endregion // Migration
}