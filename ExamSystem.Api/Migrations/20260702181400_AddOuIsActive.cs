using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExamSystem.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddOuIsActive : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "OrganizationUnits",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "OrganizationUnits");
        }
    }
}
