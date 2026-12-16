using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Financials.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddExpenseInstallments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "InstallmentCount",
                table: "VariableExpenses",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "InstallmentGroupId",
                table: "VariableExpenses",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "InstallmentNumber",
                table: "VariableExpenses",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_VariableExpenses_GroupId_InstallmentGroupId",
                table: "VariableExpenses",
                columns: new[] { "GroupId", "InstallmentGroupId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_VariableExpenses_GroupId_InstallmentGroupId",
                table: "VariableExpenses");

            migrationBuilder.DropColumn(
                name: "InstallmentCount",
                table: "VariableExpenses");

            migrationBuilder.DropColumn(
                name: "InstallmentGroupId",
                table: "VariableExpenses");

            migrationBuilder.DropColumn(
                name: "InstallmentNumber",
                table: "VariableExpenses");
        }
    }
}
