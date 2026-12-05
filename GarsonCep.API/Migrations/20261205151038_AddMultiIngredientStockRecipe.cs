using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GarsonCep.API.Migrations
{
    /// <inheritdoc />
    public partial class AddMultiIngredientStockRecipe : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProductStockRecipes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProductId = table.Column<int>(type: "int", nullable: false),
                    StockItemId = table.Column<int>(type: "int", nullable: false),
                    QuantityPerUnit = table.Column<decimal>(type: "decimal(18,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductStockRecipes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProductStockRecipes_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ProductStockRecipes_StockItems_StockItemId",
                        column: x => x.StockItemId,
                        principalTable: "StockItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "Id",
                keyValue: 1,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 5, 18, 10, 38, 215, DateTimeKind.Local).AddTicks(9003));

            migrationBuilder.CreateIndex(
                name: "IX_ProductStockRecipes_ProductId",
                table: "ProductStockRecipes",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductStockRecipes_StockItemId",
                table: "ProductStockRecipes",
                column: "StockItemId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProductStockRecipes");

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "Id",
                keyValue: 1,
                column: "CreatedAt",
                value: new DateTime(2026, 12, 5, 17, 33, 30, 77, DateTimeKind.Local).AddTicks(7340));
        }
    }
}
