using BD;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BD.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261127160000_AllowPendingFinalExamRegistration")]
public partial class AllowPendingFinalExamRegistration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<int>(
            name: "Grade",
            table: "FinalExamGrades",
            type: "int",
            nullable: true,
            oldClrType: typeof(int),
            oldType: "int");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("UPDATE FinalExamGrades SET Grade = 0 WHERE Grade IS NULL;");

        migrationBuilder.AlterColumn<int>(
            name: "Grade",
            table: "FinalExamGrades",
            type: "int",
            nullable: false,
            oldClrType: typeof(int),
            oldType: "int",
            oldNullable: true);
    }
}
