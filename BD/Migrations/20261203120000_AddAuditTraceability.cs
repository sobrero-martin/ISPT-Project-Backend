using BD;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BD.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261203120000_AddAuditTraceability")]
public partial class AddAuditTraceability : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "CreatedAt", table: "DivisionExamRecoveryStudents", type: "datetime(6)", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP(6)");
        migrationBuilder.AddColumn<Guid>(
            name: "CreatedBy", table: "DivisionExamRecoveryStudents", type: "char(36)", nullable: false, defaultValue: Guid.Empty, collation: "ascii_general_ci");
        migrationBuilder.AddColumn<DateTime>(
            name: "CreatedAt", table: "IEFIGrades", type: "datetime(6)", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP(6)");
        migrationBuilder.AddColumn<Guid>(
            name: "CreatedBy", table: "IEFIGrades", type: "char(36)", nullable: false, defaultValue: Guid.Empty, collation: "ascii_general_ci");
        migrationBuilder.AddColumn<DateTime>(
            name: "UpdatedAt", table: "DivisionExamRecoveryStudents", type: "datetime(6)", nullable: true);
        migrationBuilder.AddColumn<Guid>(
            name: "UpdatedBy", table: "DivisionExamRecoveryStudents", type: "char(36)", nullable: true, collation: "ascii_general_ci");
        migrationBuilder.AddColumn<DateTime>(
            name: "UpdatedAt", table: "IEFIGrades", type: "datetime(6)", nullable: true);
        migrationBuilder.AddColumn<Guid>(
            name: "UpdatedBy", table: "IEFIGrades", type: "char(36)", nullable: true, collation: "ascii_general_ci");

    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "CreatedAt", table: "DivisionExamRecoveryStudents");
        migrationBuilder.DropColumn(name: "CreatedBy", table: "DivisionExamRecoveryStudents");
        migrationBuilder.DropColumn(name: "UpdatedAt", table: "DivisionExamRecoveryStudents");
        migrationBuilder.DropColumn(name: "UpdatedBy", table: "DivisionExamRecoveryStudents");
        migrationBuilder.DropColumn(name: "CreatedAt", table: "IEFIGrades");
        migrationBuilder.DropColumn(name: "CreatedBy", table: "IEFIGrades");
        migrationBuilder.DropColumn(name: "UpdatedAt", table: "IEFIGrades");
        migrationBuilder.DropColumn(name: "UpdatedBy", table: "IEFIGrades");
    }
}
