using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Reward.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RewardReliability : Migration
    {
        private static string Script(string name)
        {
            using var stream = typeof(RewardReliability).Assembly.GetManifestResourceStream(
                $"Reward.Infrastructure.Migrations.Economy.{name}.sql"
            ) ?? throw new InvalidOperationException($"Missing migration {name}");
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "combat_id",
                table: "wallet_ledger_entry",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "hero_id",
                table: "wallet_ledger_entry",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "origin_kind",
                table: "wallet_ledger_entry",
                type: "text",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "run_id",
                table: "wallet_ledger_entry",
                type: "uuid",
                nullable: true
            );
            migrationBuilder.Sql(Script("Reliability"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(Script("ReliabilityDown"));
            migrationBuilder.DropColumn(name: "combat_id", table: "wallet_ledger_entry");

            migrationBuilder.DropColumn(name: "hero_id", table: "wallet_ledger_entry");

            migrationBuilder.DropColumn(name: "origin_kind", table: "wallet_ledger_entry");

            migrationBuilder.DropColumn(name: "run_id", table: "wallet_ledger_entry");
        }
    }
}
