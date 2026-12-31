using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Innoventity.API.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddIndustryTaxonomyHierarchy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InnovationIndustry");

            migrationBuilder.DeleteData(
                table: "Industries",
                keyColumn: "Id",
                keyValue: "AUTO-001");

            migrationBuilder.DeleteData(
                table: "Industries",
                keyColumn: "Id",
                keyValue: "CSVC-001");

            migrationBuilder.DeleteData(
                table: "Industries",
                keyColumn: "Id",
                keyValue: "ENRG-001");

            migrationBuilder.DeleteData(
                table: "Industries",
                keyColumn: "Id",
                keyValue: "FIN-001");

            migrationBuilder.DeleteData(
                table: "Industries",
                keyColumn: "Id",
                keyValue: "HLTH-001");

            migrationBuilder.DeleteData(
                table: "Industries",
                keyColumn: "Id",
                keyValue: "INDU-001");

            migrationBuilder.DeleteData(
                table: "Industries",
                keyColumn: "Id",
                keyValue: "MTRL-001");

            migrationBuilder.DeleteData(
                table: "Industries",
                keyColumn: "Id",
                keyValue: "TCOM-001");

            migrationBuilder.DeleteData(
                table: "Industries",
                keyColumn: "Id",
                keyValue: "TECH-001");

            migrationBuilder.DeleteData(
                table: "Industries",
                keyColumn: "Id",
                keyValue: "UTIL-001");

            migrationBuilder.AddColumn<bool>(
                name: "IsEnabled",
                table: "Industries",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateTable(
                name: "IndustrySuperSectors",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IndustryId = table.Column<string>(type: "nvarchar(50)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IndustrySuperSectors", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IndustrySuperSectors_Industries_IndustryId",
                        column: x => x.IndustryId,
                        principalTable: "Industries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "IndustrySectors",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    SuperSectorId = table.Column<string>(type: "nvarchar(50)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IndustrySectors", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IndustrySectors_IndustrySuperSectors_SuperSectorId",
                        column: x => x.SuperSectorId,
                        principalTable: "IndustrySuperSectors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "IndustrySubsectors",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    SectorId = table.Column<string>(type: "nvarchar(50)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IndustrySubsectors", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IndustrySubsectors_IndustrySectors_SectorId",
                        column: x => x.SectorId,
                        principalTable: "IndustrySectors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ActorIndustrySubsector",
                columns: table => new
                {
                    ActorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IndustrySubsectorId = table.Column<string>(type: "nvarchar(50)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ActorIndustrySubsector", x => new { x.ActorId, x.IndustrySubsectorId });
                    table.ForeignKey(
                        name: "FK_ActorIndustrySubsector_Actors_ActorId",
                        column: x => x.ActorId,
                        principalTable: "Actors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ActorIndustrySubsector_IndustrySubsectors_IndustrySubsectorId",
                        column: x => x.IndustrySubsectorId,
                        principalTable: "IndustrySubsectors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InnovationTargetSubsector",
                columns: table => new
                {
                    IndustrySubsectorId = table.Column<string>(type: "nvarchar(50)", nullable: false),
                    InnovationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InnovationTargetSubsector", x => new { x.IndustrySubsectorId, x.InnovationId });
                    table.ForeignKey(
                        name: "FK_InnovationTargetSubsector_IndustrySubsectors_IndustrySubsectorId",
                        column: x => x.IndustrySubsectorId,
                        principalTable: "IndustrySubsectors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InnovationTargetSubsector_Innovations_InnovationId",
                        column: x => x.InnovationId,
                        principalTable: "Innovations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Industries",
                columns: new[] { "Id", "IsEnabled", "Name" },
                values: new object[,]
                {
                    { "IND01", true, "Oil & Gas" },
                    { "IND02", true, "Industrials" },
                    { "IND03", true, "Health Care" },
                    { "IND04", true, "Technology" },
                    { "IND05", true, "Financials" },
                    { "IND06", true, "Telecommunications" },
                    { "IND07", true, "Consumer Services" },
                    { "IND08", true, "Utilities" },
                    { "IND09", true, "Basic Materials" },
                    { "IND10", true, "Consumer Goods" }
                });

            migrationBuilder.InsertData(
                table: "IndustrySuperSectors",
                columns: new[] { "Id", "IndustryId", "IsEnabled", "Name" },
                values: new object[,]
                {
                    { "IND01-SS01", "IND01", true, "Oil & Gas" },
                    { "IND02-SS01", "IND02", true, "Construction & Materials" },
                    { "IND02-SS02", "IND02", true, "Industrial Goods & Services" },
                    { "IND03-SS01", "IND03", true, "Health Care" },
                    { "IND04-SS01", "IND04", true, "Technology" },
                    { "IND05-SS01", "IND05", true, "Banks" },
                    { "IND05-SS02", "IND05", true, "Insurance" },
                    { "IND05-SS03", "IND05", true, "Real Estate" },
                    { "IND05-SS04", "IND05", true, "Financial Services" },
                    { "IND05-SS05", "IND05", true, "Equity/Non-Equity Investment Instruments" },
                    { "IND06-SS01", "IND06", true, "Telecommunications" },
                    { "IND07-SS01", "IND07", true, "Retail" },
                    { "IND07-SS02", "IND07", true, "Media" },
                    { "IND07-SS03", "IND07", true, "Travel & Leisure" },
                    { "IND08-SS01", "IND08", true, "Utilities" },
                    { "IND09-SS01", "IND09", true, "Chemicals" },
                    { "IND09-SS02", "IND09", true, "Basic Resources" },
                    { "IND10-SS01", "IND10", true, "Automobiles & Parts" },
                    { "IND10-SS02", "IND10", true, "Food & Beverage" },
                    { "IND10-SS03", "IND10", true, "Personal & Household Goods" }
                });

            migrationBuilder.InsertData(
                table: "IndustrySectors",
                columns: new[] { "Id", "IsEnabled", "Name", "SuperSectorId" },
                values: new object[,]
                {
                    { "IND01-SS01-SC01", true, "Oil & Gas Producers", "IND01-SS01" },
                    { "IND01-SS01-SC02", true, "Equipment, Services & Distribution", "IND01-SS01" },
                    { "IND01-SS01-SC03", true, "Alternative Energy", "IND01-SS01" },
                    { "IND02-SS01-SC01", true, "Construction & Materials", "IND02-SS01" },
                    { "IND02-SS02-SC01", true, "Aerospace & Defense", "IND02-SS02" },
                    { "IND02-SS02-SC02", true, "General Industrials", "IND02-SS02" },
                    { "IND02-SS02-SC03", true, "Electronic & Electrical Equipment", "IND02-SS02" },
                    { "IND02-SS02-SC04", true, "Industrial Engineering", "IND02-SS02" },
                    { "IND02-SS02-SC05", true, "Industrial Transportation", "IND02-SS02" },
                    { "IND02-SS02-SC06", true, "Support Services", "IND02-SS02" },
                    { "IND03-SS01-SC01", true, "Health Care Equipment & Services", "IND03-SS01" },
                    { "IND03-SS01-SC02", true, "Pharmaceuticals & Biotechnology", "IND03-SS01" },
                    { "IND04-SS01-SC01", true, "Software & Computer Services", "IND04-SS01" },
                    { "IND04-SS01-SC02", true, "Technology Hardware & Equipment", "IND04-SS01" },
                    { "IND05-SS01-SC01", true, "Banks", "IND05-SS01" },
                    { "IND05-SS02-SC01", true, "Nonlife Insurance", "IND05-SS02" },
                    { "IND05-SS02-SC02", true, "Life Insurance", "IND05-SS02" },
                    { "IND05-SS03-SC01", true, "Real Estate Investment & Services", "IND05-SS03" },
                    { "IND05-SS03-SC02", true, "Real Estate Investment Trusts", "IND05-SS03" },
                    { "IND05-SS04-SC01", true, "Financial Services", "IND05-SS04" },
                    { "IND05-SS05-SC01", true, "Equity Investment Instruments", "IND05-SS05" },
                    { "IND05-SS05-SC02", true, "Nonequity Investment Instruments", "IND05-SS05" },
                    { "IND06-SS01-SC01", true, "Fixed Line Telecommunications", "IND06-SS01" },
                    { "IND06-SS01-SC02", true, "Mobile Telecommunications", "IND06-SS01" },
                    { "IND07-SS01-SC01", true, "Food & Drug Retailers", "IND07-SS01" },
                    { "IND07-SS01-SC02", true, "General Retailers", "IND07-SS01" },
                    { "IND07-SS02-SC01", true, "Media", "IND07-SS02" },
                    { "IND07-SS03-SC01", true, "Travel & Leisure", "IND07-SS03" },
                    { "IND08-SS01-SC01", true, "Electricity", "IND08-SS01" },
                    { "IND08-SS01-SC02", true, "Gas, Water & Multiutilities", "IND08-SS01" },
                    { "IND09-SS01-SC01", true, "Chemicals", "IND09-SS01" },
                    { "IND09-SS02-SC01", true, "Forestry & Paper", "IND09-SS02" },
                    { "IND09-SS02-SC02", true, "Industrial Metals & Mining", "IND09-SS02" },
                    { "IND09-SS02-SC03", true, "Mining", "IND09-SS02" },
                    { "IND10-SS01-SC01", true, "Automobiles & Parts", "IND10-SS01" },
                    { "IND10-SS02-SC01", true, "Beverages", "IND10-SS02" },
                    { "IND10-SS02-SC02", true, "Food Producers", "IND10-SS02" },
                    { "IND10-SS03-SC01", true, "Household Goods & Home Construction", "IND10-SS03" },
                    { "IND10-SS03-SC02", true, "Leisure Goods", "IND10-SS03" },
                    { "IND10-SS03-SC03", true, "Personal Goods", "IND10-SS03" },
                    { "IND10-SS03-SC04", true, "Tobacco", "IND10-SS03" }
                });

            migrationBuilder.InsertData(
                table: "IndustrySubsectors",
                columns: new[] { "Id", "IsEnabled", "Name", "SectorId" },
                values: new object[,]
                {
                    { "IND01-SS01-SC01-SB01", true, "Exploration & Production", "IND01-SS01-SC01" },
                    { "IND01-SS01-SC01-SB02", true, "Integrated Oil & Gas", "IND01-SS01-SC01" },
                    { "IND01-SS01-SC02-SB01", true, "Oil Equipment & Services", "IND01-SS01-SC02" },
                    { "IND01-SS01-SC02-SB02", true, "Pipelines", "IND01-SS01-SC02" },
                    { "IND01-SS01-SC03-SB01", true, "Renewable Energy Equipment", "IND01-SS01-SC03" },
                    { "IND01-SS01-SC03-SB02", true, "Alternative Fuels", "IND01-SS01-SC03" },
                    { "IND02-SS01-SC01-SB01", true, "Building Materials & Fixtures", "IND02-SS01-SC01" },
                    { "IND02-SS01-SC01-SB02", true, "Heavy Construction", "IND02-SS01-SC01" },
                    { "IND02-SS02-SC01-SB01", true, "Aerospace", "IND02-SS02-SC01" },
                    { "IND02-SS02-SC01-SB02", true, "Defense", "IND02-SS02-SC01" },
                    { "IND02-SS02-SC02-SB01", true, "Containers & Packaging", "IND02-SS02-SC02" },
                    { "IND02-SS02-SC02-SB02", true, "Diversified Industrials", "IND02-SS02-SC02" },
                    { "IND02-SS02-SC03-SB01", true, "Electrical Components & Equipment", "IND02-SS02-SC03" },
                    { "IND02-SS02-SC03-SB02", true, "Electronic Equipment", "IND02-SS02-SC03" },
                    { "IND02-SS02-SC04-SB01", true, "Commercial Vehicles & Trucks", "IND02-SS02-SC04" },
                    { "IND02-SS02-SC04-SB02", true, "Industrial Machinery", "IND02-SS02-SC04" },
                    { "IND02-SS02-SC05-SB01", true, "Delivery Services", "IND02-SS02-SC05" },
                    { "IND02-SS02-SC05-SB02", true, "Marine Transportation", "IND02-SS02-SC05" },
                    { "IND02-SS02-SC05-SB03", true, "Railroads", "IND02-SS02-SC05" },
                    { "IND02-SS02-SC05-SB04", true, "Transportation Services", "IND02-SS02-SC05" },
                    { "IND02-SS02-SC05-SB05", true, "Trucking", "IND02-SS02-SC05" },
                    { "IND02-SS02-SC06-SB01", true, "Business Support Services", "IND02-SS02-SC06" },
                    { "IND02-SS02-SC06-SB02", true, "Business Training & Employment Agencies", "IND02-SS02-SC06" },
                    { "IND02-SS02-SC06-SB03", true, "Financial Administration", "IND02-SS02-SC06" },
                    { "IND02-SS02-SC06-SB04", true, "Industrial Suppliers", "IND02-SS02-SC06" },
                    { "IND02-SS02-SC06-SB05", true, "Waste & Disposal Services", "IND02-SS02-SC06" },
                    { "IND03-SS01-SC01-SB01", true, "Health Care Providers", "IND03-SS01-SC01" },
                    { "IND03-SS01-SC01-SB02", true, "Medical Equipment", "IND03-SS01-SC01" },
                    { "IND03-SS01-SC01-SB03", true, "Medical Supplies", "IND03-SS01-SC01" },
                    { "IND03-SS01-SC02-SB01", true, "Pharmaceuticals", "IND03-SS01-SC02" },
                    { "IND03-SS01-SC02-SB02", true, "Biotechnology", "IND03-SS01-SC02" },
                    { "IND04-SS01-SC01-SB01", true, "Computer Services", "IND04-SS01-SC01" },
                    { "IND04-SS01-SC01-SB02", true, "Internet", "IND04-SS01-SC01" },
                    { "IND04-SS01-SC01-SB03", true, "Software", "IND04-SS01-SC01" },
                    { "IND04-SS01-SC02-SB01", true, "Computer Hardware", "IND04-SS01-SC02" },
                    { "IND04-SS01-SC02-SB02", true, "Electronic Office Equipment", "IND04-SS01-SC02" },
                    { "IND04-SS01-SC02-SB03", true, "Semiconductors", "IND04-SS01-SC02" },
                    { "IND04-SS01-SC02-SB04", true, "Telecommunications Equipment", "IND04-SS01-SC02" },
                    { "IND05-SS01-SC01-SB01", true, "Banks", "IND05-SS01-SC01" },
                    { "IND05-SS02-SC01-SB01", true, "Full Line Insurance", "IND05-SS02-SC01" },
                    { "IND05-SS02-SC01-SB02", true, "Insurance Brokers", "IND05-SS02-SC01" },
                    { "IND05-SS02-SC01-SB03", true, "Property & Casualty Insurance", "IND05-SS02-SC01" },
                    { "IND05-SS02-SC01-SB04", true, "Reinsurance", "IND05-SS02-SC01" },
                    { "IND05-SS02-SC02-SB01", true, "Life Insurance", "IND05-SS02-SC02" },
                    { "IND05-SS03-SC01-SB01", true, "Real Estate Holding & Development", "IND05-SS03-SC01" },
                    { "IND05-SS03-SC01-SB02", true, "Real Estate Services", "IND05-SS03-SC01" },
                    { "IND05-SS03-SC02-SB01", true, "Industrial & Office REITs", "IND05-SS03-SC02" },
                    { "IND05-SS03-SC02-SB02", true, "Retail REITs", "IND05-SS03-SC02" },
                    { "IND05-SS03-SC02-SB03", true, "Residential REITs", "IND05-SS03-SC02" },
                    { "IND05-SS03-SC02-SB04", true, "Diversified REITs", "IND05-SS03-SC02" },
                    { "IND05-SS03-SC02-SB05", true, "Specialty REITs", "IND05-SS03-SC02" },
                    { "IND05-SS03-SC02-SB06", true, "Mortgage REITs", "IND05-SS03-SC02" },
                    { "IND05-SS03-SC02-SB07", true, "Hotel & Lodging REITs", "IND05-SS03-SC02" },
                    { "IND05-SS04-SC01-SB01", true, "Asset Managers", "IND05-SS04-SC01" },
                    { "IND05-SS04-SC01-SB02", true, "Consumer Finance", "IND05-SS04-SC01" },
                    { "IND05-SS04-SC01-SB03", true, "Specialty Finance", "IND05-SS04-SC01" },
                    { "IND05-SS04-SC01-SB04", true, "Investment Services", "IND05-SS04-SC01" },
                    { "IND05-SS04-SC01-SB05", true, "Mortgage Finance", "IND05-SS04-SC01" },
                    { "IND05-SS05-SC01-SB01", true, "Equity Investment Instruments", "IND05-SS05-SC01" },
                    { "IND05-SS05-SC02-SB01", true, "Nonequity Investment Instruments", "IND05-SS05-SC02" },
                    { "IND06-SS01-SC01-SB01", true, "Fixed Line Telecommunications", "IND06-SS01-SC01" },
                    { "IND06-SS01-SC02-SB01", true, "Mobile Telecommunications", "IND06-SS01-SC02" },
                    { "IND07-SS01-SC01-SB01", true, "Drug Retailers", "IND07-SS01-SC01" },
                    { "IND07-SS01-SC01-SB02", true, "Food Retailers & Wholesalers", "IND07-SS01-SC01" },
                    { "IND07-SS01-SC02-SB01", true, "Apparel Retailers", "IND07-SS01-SC02" },
                    { "IND07-SS01-SC02-SB02", true, "Broadline Retailers", "IND07-SS01-SC02" },
                    { "IND07-SS01-SC02-SB03", true, "Home Improvement Retailers", "IND07-SS01-SC02" },
                    { "IND07-SS01-SC02-SB04", true, "Specialized Consumer Services", "IND07-SS01-SC02" },
                    { "IND07-SS01-SC02-SB05", true, "Specialty Retailers", "IND07-SS01-SC02" },
                    { "IND07-SS02-SC01-SB01", true, "Broadcasting & Entertainment", "IND07-SS02-SC01" },
                    { "IND07-SS02-SC01-SB02", true, "Media Agencies", "IND07-SS02-SC01" },
                    { "IND07-SS02-SC01-SB03", true, "Publishing", "IND07-SS02-SC01" },
                    { "IND07-SS03-SC01-SB01", true, "Airlines", "IND07-SS03-SC01" },
                    { "IND07-SS03-SC01-SB02", true, "Gambling", "IND07-SS03-SC01" },
                    { "IND07-SS03-SC01-SB03", true, "Hotels", "IND07-SS03-SC01" },
                    { "IND07-SS03-SC01-SB04", true, "Recreational Services", "IND07-SS03-SC01" },
                    { "IND07-SS03-SC01-SB05", true, "Restaurants & Bars", "IND07-SS03-SC01" },
                    { "IND07-SS03-SC01-SB06", true, "Travel & Tourism", "IND07-SS03-SC01" },
                    { "IND08-SS01-SC01-SB01", true, "Conventional Electricity", "IND08-SS01-SC01" },
                    { "IND08-SS01-SC01-SB02", true, "Alternative Electricity", "IND08-SS01-SC01" },
                    { "IND08-SS01-SC02-SB01", true, "Gas Distribution", "IND08-SS01-SC02" },
                    { "IND08-SS01-SC02-SB02", true, "Multiutilities", "IND08-SS01-SC02" },
                    { "IND08-SS01-SC02-SB03", true, "Water", "IND08-SS01-SC02" },
                    { "IND09-SS01-SC01-SB01", true, "Commodity Chemicals", "IND09-SS01-SC01" },
                    { "IND09-SS01-SC01-SB02", true, "Specialty Chemicals", "IND09-SS01-SC01" },
                    { "IND09-SS02-SC01-SB01", true, "Forestry", "IND09-SS02-SC01" },
                    { "IND09-SS02-SC01-SB02", true, "Paper", "IND09-SS02-SC01" },
                    { "IND09-SS02-SC02-SB01", true, "Aluminum", "IND09-SS02-SC02" },
                    { "IND09-SS02-SC02-SB02", true, "Nonferrous Metals", "IND09-SS02-SC02" },
                    { "IND09-SS02-SC02-SB03", true, "Iron & Steel", "IND09-SS02-SC02" },
                    { "IND09-SS02-SC03-SB01", true, "Coal", "IND09-SS02-SC03" },
                    { "IND09-SS02-SC03-SB02", true, "Diamonds & Gemstones", "IND09-SS02-SC03" },
                    { "IND09-SS02-SC03-SB03", true, "General Mining", "IND09-SS02-SC03" },
                    { "IND09-SS02-SC03-SB04", true, "Gold Mining", "IND09-SS02-SC03" },
                    { "IND09-SS02-SC03-SB05", true, "Platinum & Precious Metals", "IND09-SS02-SC03" },
                    { "IND10-SS01-SC01-SB01", true, "Automobiles", "IND10-SS01-SC01" },
                    { "IND10-SS01-SC01-SB02", true, "Auto Parts", "IND10-SS01-SC01" },
                    { "IND10-SS01-SC01-SB03", true, "Tires", "IND10-SS01-SC01" },
                    { "IND10-SS02-SC01-SB01", true, "Brewers", "IND10-SS02-SC01" },
                    { "IND10-SS02-SC01-SB02", true, "Distillers & Vintners", "IND10-SS02-SC01" },
                    { "IND10-SS02-SC01-SB03", true, "Soft Drinks", "IND10-SS02-SC01" },
                    { "IND10-SS02-SC02-SB01", true, "Farming & Fishing", "IND10-SS02-SC02" },
                    { "IND10-SS02-SC02-SB02", true, "Food Products", "IND10-SS02-SC02" },
                    { "IND10-SS03-SC01-SB01", true, "Durable Household Products", "IND10-SS03-SC01" },
                    { "IND10-SS03-SC01-SB02", true, "Nondurable Household Products", "IND10-SS03-SC01" },
                    { "IND10-SS03-SC01-SB03", true, "Furnishings", "IND10-SS03-SC01" },
                    { "IND10-SS03-SC01-SB04", true, "Home Construction", "IND10-SS03-SC01" },
                    { "IND10-SS03-SC02-SB01", true, "Consumer Electronics", "IND10-SS03-SC02" },
                    { "IND10-SS03-SC02-SB02", true, "Recreational Products", "IND10-SS03-SC02" },
                    { "IND10-SS03-SC02-SB03", true, "Toys", "IND10-SS03-SC02" },
                    { "IND10-SS03-SC03-SB01", true, "Clothing & Accessories", "IND10-SS03-SC03" },
                    { "IND10-SS03-SC03-SB02", true, "Footwear", "IND10-SS03-SC03" },
                    { "IND10-SS03-SC03-SB03", true, "Personal Products", "IND10-SS03-SC03" },
                    { "IND10-SS03-SC04-SB01", true, "Tobacco", "IND10-SS03-SC04" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Industry_Name",
                table: "Industries",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ActorIndustrySubsector_IndustrySubsectorId",
                table: "ActorIndustrySubsector",
                column: "IndustrySubsectorId");

            migrationBuilder.CreateIndex(
                name: "IX_IndustrySector_SuperSectorId_Name",
                table: "IndustrySectors",
                columns: new[] { "SuperSectorId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IndustrySubsector_SectorId_Name",
                table: "IndustrySubsectors",
                columns: new[] { "SectorId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IndustrySuperSector_IndustryId_Name",
                table: "IndustrySuperSectors",
                columns: new[] { "IndustryId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InnovationTargetSubsector_InnovationId",
                table: "InnovationTargetSubsector",
                column: "InnovationId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ActorIndustrySubsector");

            migrationBuilder.DropTable(
                name: "InnovationTargetSubsector");

            migrationBuilder.DropTable(
                name: "IndustrySubsectors");

            migrationBuilder.DropTable(
                name: "IndustrySectors");

            migrationBuilder.DropTable(
                name: "IndustrySuperSectors");

            migrationBuilder.DropIndex(
                name: "IX_Industry_Name",
                table: "Industries");

            migrationBuilder.DeleteData(
                table: "Industries",
                keyColumn: "Id",
                keyValue: "IND01");

            migrationBuilder.DeleteData(
                table: "Industries",
                keyColumn: "Id",
                keyValue: "IND02");

            migrationBuilder.DeleteData(
                table: "Industries",
                keyColumn: "Id",
                keyValue: "IND03");

            migrationBuilder.DeleteData(
                table: "Industries",
                keyColumn: "Id",
                keyValue: "IND04");

            migrationBuilder.DeleteData(
                table: "Industries",
                keyColumn: "Id",
                keyValue: "IND05");

            migrationBuilder.DeleteData(
                table: "Industries",
                keyColumn: "Id",
                keyValue: "IND06");

            migrationBuilder.DeleteData(
                table: "Industries",
                keyColumn: "Id",
                keyValue: "IND07");

            migrationBuilder.DeleteData(
                table: "Industries",
                keyColumn: "Id",
                keyValue: "IND08");

            migrationBuilder.DeleteData(
                table: "Industries",
                keyColumn: "Id",
                keyValue: "IND09");

            migrationBuilder.DeleteData(
                table: "Industries",
                keyColumn: "Id",
                keyValue: "IND10");

            migrationBuilder.DropColumn(
                name: "IsEnabled",
                table: "Industries");

            migrationBuilder.CreateTable(
                name: "InnovationIndustry",
                columns: table => new
                {
                    IndustryId = table.Column<string>(type: "nvarchar(50)", nullable: false),
                    InnovationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InnovationIndustry", x => new { x.IndustryId, x.InnovationId });
                    table.ForeignKey(
                        name: "FK_InnovationIndustry_Industries_IndustryId",
                        column: x => x.IndustryId,
                        principalTable: "Industries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_InnovationIndustry_Innovations_InnovationId",
                        column: x => x.InnovationId,
                        principalTable: "Innovations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Industries",
                columns: new[] { "Id", "Name" },
                values: new object[,]
                {
                    { "AUTO-001", "Consumer Goods" },
                    { "CSVC-001", "Consumer Services" },
                    { "ENRG-001", "Oil & Gas" },
                    { "FIN-001", "Financials" },
                    { "HLTH-001", "Health Care" },
                    { "INDU-001", "Industrials" },
                    { "MTRL-001", "Basic Materials" },
                    { "TCOM-001", "Telecommunications" },
                    { "TECH-001", "Technology" },
                    { "UTIL-001", "Utilities" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_InnovationIndustry_InnovationId",
                table: "InnovationIndustry",
                column: "InnovationId");
        }
    }
}
