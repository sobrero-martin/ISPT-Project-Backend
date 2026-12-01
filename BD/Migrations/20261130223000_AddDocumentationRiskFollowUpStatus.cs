using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BD.Migrations;

public partial class AddDocumentationRiskFollowUpStatus : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "DocumentationRiskFollowUpStatus",
            table: "FileCurriculum",
            type: "int",
            nullable: false,
            defaultValue: 1);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "DocumentationRiskFollowUpStatus",
            table: "FileCurriculum");
    }
}
