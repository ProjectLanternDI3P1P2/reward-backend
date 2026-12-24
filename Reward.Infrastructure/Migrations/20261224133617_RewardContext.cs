using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Reward.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RewardContext : Migration
    {
        private static string Script(string name)
        {
            using var stream = typeof(RewardContext).Assembly.GetManifestResourceStream(
                $"Reward.Infrastructure.Migrations.Economy.{name}.sql"
            ) ?? throw new InvalidOperationException($"Missing migration {name}");
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "reversal_of",
                table: "wallet_ledger_entry",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "source_id",
                table: "wallet_ledger_entry",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "transaction_source",
                table: "wallet_ledger_entry",
                type: "text",
                nullable: true
            );
            migrationBuilder.Sql(Script("Outbox"));
            migrationBuilder.Sql(Script("Catalog"));
            migrationBuilder.Sql(Script("Wallet"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(Script("Down"));
            migrationBuilder.DropColumn(name: "reversal_of", table: "wallet_ledger_entry");

            migrationBuilder.DropColumn(name: "source_id", table: "wallet_ledger_entry");

            migrationBuilder.DropColumn(name: "transaction_source", table: "wallet_ledger_entry");
        }
    }
}
