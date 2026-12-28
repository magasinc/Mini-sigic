using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MiniSigicApi.Migrations
{
    /// <inheritdoc />
    public partial class AgregarEstado : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "estado",
                table: "Incidencias",
                type: "TEXT",
                nullable: false,
                defaultValue: "Pendiente");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "estado",
                table: "Incidencias");
        }
    }
}
