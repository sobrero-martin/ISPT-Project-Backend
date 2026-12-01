using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BD.Migrations;

public partial class AddStudentRiskFollowUpStatus : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "StudentRiskFollowUpStatus",
            table: "FileDivisions",
            type: "int",
            nullable: false,
            defaultValue: 1);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "StudentRiskFollowUpStatus",
            table: "FileDivisions");
    }
}
