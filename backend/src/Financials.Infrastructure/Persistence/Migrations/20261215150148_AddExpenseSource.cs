using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Financials.Infrastructure.Persistence.Migrations
{
    public partial class AddExpenseSource : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ImportKey",
                table: "VariableExpenses",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Source",
                table: "VariableExpenses",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Manual");

            migrationBuilder.CreateIndex(
                name: "IX_VariableExpenses_GroupId_ImportKey",
                table: "VariableExpenses",
                columns: new[] { "GroupId", "ImportKey" });
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_VariableExpenses_GroupId_ImportKey",
                table: "VariableExpenses");

            migrationBuilder.DropColumn(
                name: "ImportKey",
                table: "VariableExpenses");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "VariableExpenses");
        }
    }
}
