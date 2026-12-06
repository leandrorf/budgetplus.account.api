using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Budgetplus.Accounts.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AccountBank : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "bank_code",
                table: "accounts",
                type: "char(3)",
                fixedLength: true,
                maxLength: 3,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "bank_code",
                table: "accounts");
        }
    }
}
