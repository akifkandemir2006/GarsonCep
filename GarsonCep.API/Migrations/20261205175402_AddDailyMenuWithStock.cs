using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GarsonCep.API.Migrations
{
    /// <inheritdoc />
    public partial class AddDailyMenuWithStock : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DailyMenuPackageId",
                table: "OrderItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DailyMenuPackageTitle",
                table: "OrderItems",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DailyMenuPackages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    PackagePrice = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DailyMenuPackages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DailyMenuPackageItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DailyMenuPackageId = table.Column<int>(type: "int", nullable: false),
                    ProductId = table.Column<int>(type: "int", nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DailyMenuPackageItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DailyMenuPackageItems_DailyMenuPackages_DailyMenuPackageId",
                        column: x => x.DailyMenuPackageId,
                        principalTable: "DailyMenuPackages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DailyMenuPackageItems_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "Id",
                keyValue: 1,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 5, 20, 54, 2, 133, DateTimeKind.Local).AddTicks(2142));

            migrationBuilder.CreateIndex(
                name: "IX_OrderItems_DailyMenuPackageId",
                table: "OrderItems",
                column: "DailyMenuPackageId");

            migrationBuilder.CreateIndex(
                name: "IX_DailyMenuPackageItems_DailyMenuPackageId",
                table: "DailyMenuPackageItems",
                column: "DailyMenuPackageId");

            migrationBuilder.CreateIndex(
                name: "IX_DailyMenuPackageItems_ProductId",
                table: "DailyMenuPackageItems",
                column: "ProductId");

            migrationBuilder.AddForeignKey(
                name: "FK_OrderItems_DailyMenuPackages_DailyMenuPackageId",
                table: "OrderItems",
                column: "DailyMenuPackageId",
                principalTable: "DailyMenuPackages",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OrderItems_DailyMenuPackages_DailyMenuPackageId",
                table: "OrderItems");

            migrationBuilder.DropTable(
                name: "DailyMenuPackageItems");

            migrationBuilder.DropTable(
                name: "DailyMenuPackages");

            migrationBuilder.DropIndex(
                name: "IX_OrderItems_DailyMenuPackageId",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "DailyMenuPackageId",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "DailyMenuPackageTitle",
                table: "OrderItems");

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "Id",
                keyValue: 1,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 5, 18, 10, 38, 215, DateTimeKind.Local).AddTicks(9003));
        }
    }
}
