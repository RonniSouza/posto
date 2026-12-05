using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Posto.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Geocodificacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "geocodificacao_tentada_em",
                table: "postos",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "precisao_localizacao",
                table: "postos",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "geocodificacao_tentada_em",
                table: "postos");

            migrationBuilder.DropColumn(
                name: "precisao_localizacao",
                table: "postos");
        }
    }
}
