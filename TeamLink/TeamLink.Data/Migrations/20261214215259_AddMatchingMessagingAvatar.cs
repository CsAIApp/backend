using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TeamLink.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddMatchingMessagingAvatar : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Budget, Category, Technologies, CandidateQuestions ve ExternalLink alanları
            // modele daha önce migration'sız eklenmişti; canlı veritabanında elle
            // eklenmiş olabilirler. Bu yüzden her sütun "yoksa ekle" şeklinde ekleniyor,
            // mevcut satırlar için de varsayılan değer veriliyor.
            migrationBuilder.Sql(@"
ALTER TABLE ""Projects"" ADD COLUMN IF NOT EXISTS ""Budget"" integer NOT NULL DEFAULT 0;
ALTER TABLE ""Projects"" ADD COLUMN IF NOT EXISTS ""CandidateQuestions"" text[] NOT NULL DEFAULT '{}';
ALTER TABLE ""Projects"" ADD COLUMN IF NOT EXISTS ""Category"" text NULL;
ALTER TABLE ""Projects"" ADD COLUMN IF NOT EXISTS ""ExternalLink"" text NULL;
ALTER TABLE ""Projects"" ADD COLUMN IF NOT EXISTS ""Technologies"" text[] NOT NULL DEFAULT '{}';
ALTER TABLE ""Projects"" ADD COLUMN IF NOT EXISTS ""Roles"" text[] NOT NULL DEFAULT '{}';
ALTER TABLE ""Projects"" ADD COLUMN IF NOT EXISTS ""SeekingType"" text NOT NULL DEFAULT 'project';
ALTER TABLE ""Messages"" ADD COLUMN IF NOT EXISTS ""IsRead"" boolean NOT NULL DEFAULT FALSE;
ALTER TABLE ""AspNetUsers"" ADD COLUMN IF NOT EXISTS ""AvatarUrl"" text NULL;
ALTER TABLE ""AspNetUsers"" ADD COLUMN IF NOT EXISTS ""LookingFor"" text NULL;
ALTER TABLE ""AspNetUsers"" ADD COLUMN IF NOT EXISTS ""ProfileCompleted"" boolean NOT NULL DEFAULT FALSE;
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Budget",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "CandidateQuestions",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "Category",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "ExternalLink",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "Roles",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "SeekingType",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "Technologies",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "IsRead",
                table: "Messages");

            migrationBuilder.DropColumn(
                name: "AvatarUrl",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "LookingFor",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "ProfileCompleted",
                table: "AspNetUsers");
        }
    }
}
