using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace G3AspNet.Migrations
{
    /// <inheritdoc />
    public partial class AddVehicleImage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ImageFileName",
                table: "Vehicles",
                type: "character varying(260)",
                maxLength: 260,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ImageFileName",
                table: "Vehicles");
        }
    }
}
