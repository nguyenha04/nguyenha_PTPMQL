
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DemoMVC.Migrations
{
    public partial class Add_Faculty_And_Relationship : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Them FacultyId cho sinh vien cu.
            // Sinh vien cu se nhan ma khoa mac dinh.
            migrationBuilder.AddColumn<string>(
                name: "FacultyId",
                table: "Students",
                type: "TEXT",
                nullable: false,
                defaultValue: "CHUA_PHAN_KHOA");

            // 2. Tao bang Faculties.
            migrationBuilder.CreateTable(
                name: "Faculties",
                columns: table => new
                {
                    FacultyId = table.Column<string>(
                        type: "TEXT",
                        nullable: false),

                    FacultyName = table.Column<string>(
                        type: "TEXT",
                        nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey(
                        "PK_Faculties",
                        x => x.FacultyId);
                });

            // 3. Tao khoa mac dinh.
            migrationBuilder.InsertData(
                table: "Faculties",
                columns: new[] { "FacultyId", "FacultyName" },
                values: new object[]
                {
                    "CHUA_PHAN_KHOA",
                    "Chưa phân khoa"
                });

            // 4. Tao index cho FacultyId.
            migrationBuilder.CreateIndex(
                name: "IX_Students_FacultyId",
                table: "Students",
                column: "FacultyId");

            // 5. Tao khoa ngoai Student - Faculty.
            migrationBuilder.AddForeignKey(
                name: "FK_Students_Faculties_FacultyId",
                table: "Students",
                column: "FacultyId",
                principalTable: "Faculties",
                principalColumn: "FacultyId",
                onDelete: ReferentialAction.Cascade);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Students_Faculties_FacultyId",
                table: "Students");

            migrationBuilder.DropTable(
                name: "Faculties");

            migrationBuilder.DropIndex(
                name: "IX_Students_FacultyId",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "FacultyId",
                table: "Students");
        }
    }
}
