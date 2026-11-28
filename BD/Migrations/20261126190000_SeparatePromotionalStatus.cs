using BD;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BD.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261126190000_SeparatePromotionalStatus")]
public partial class SeparatePromotionalStatus : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Before the Promocional status existed, course closure stored this condition as Aprobado.
        migrationBuilder.Sql("UPDATE FileDivisions SET StudentFileSubjectStatus = 5 WHERE StudentFileSubjectStatus = 2;");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("UPDATE FileDivisions SET StudentFileSubjectStatus = 2 WHERE StudentFileSubjectStatus = 5;");
    }
}
