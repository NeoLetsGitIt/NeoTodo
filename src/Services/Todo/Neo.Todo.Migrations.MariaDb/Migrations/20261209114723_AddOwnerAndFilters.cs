using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Neo.Todo.Migrations.MariaDb.Migrations
{
    /// <inheritdoc />
    public partial class AddOwnerAndFilters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_TodoList_name",
                table: "TodoList");

            migrationBuilder.AddColumn<string>(
                name: "owner_id",
                table: "TodoList",
                type: "varchar(450)",
                maxLength: 450,
                nullable: false,
                defaultValue: "",
                comment: "만든 사람 (회원 ID)")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "owner_id",
                table: "TodoItem",
                type: "varchar(450)",
                maxLength: 450,
                nullable: false,
                defaultValue: "",
                comment: "만든 사람 (회원 ID) — 남의 목록에 붙이면 409")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "UX_TodoList_owner_id_name",
                table: "TodoList",
                columns: new[] { "owner_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TodoItem_owner_id",
                table: "TodoItem",
                column: "owner_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_TodoList_owner_id_name",
                table: "TodoList");

            migrationBuilder.DropIndex(
                name: "IX_TodoItem_owner_id",
                table: "TodoItem");

            migrationBuilder.DropColumn(
                name: "owner_id",
                table: "TodoList");

            migrationBuilder.DropColumn(
                name: "owner_id",
                table: "TodoItem");

            migrationBuilder.CreateIndex(
                name: "UX_TodoList_name",
                table: "TodoList",
                column: "name",
                unique: true);
        }
    }
}
