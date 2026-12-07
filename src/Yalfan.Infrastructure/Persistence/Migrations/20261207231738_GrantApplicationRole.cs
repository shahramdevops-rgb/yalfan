using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Yalfan.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Written by hand (ADR 0008): the running API connects as <c>yalfan_app</c>, which may read
    /// and write rows and take sequence numbers but owns nothing, so it cannot drop a table or the
    /// audit's append-only trigger (ADR 0013). The default privileges give it the same rights on
    /// every table and sequence later migrations create, because migrations always run as the
    /// table owner. It gets nothing on the migrations' own history, which it never reads.
    /// Only where the role exists: the deployed database creates it on its first start, before
    /// any migration, and so do the tests; Development has one user for everything.
    /// </summary>
    public partial class GrantApplicationRole : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'yalfan_app') THEN
                        GRANT USAGE ON SCHEMA public TO yalfan_app;
                        GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO yalfan_app;
                        GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO yalfan_app;
                        ALTER DEFAULT PRIVILEGES IN SCHEMA public
                            GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO yalfan_app;
                        ALTER DEFAULT PRIVILEGES IN SCHEMA public
                            GRANT USAGE, SELECT ON SEQUENCES TO yalfan_app;
                        REVOKE ALL ON "__EFMigrationsHistory" FROM yalfan_app;
                    END IF;
                END
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'yalfan_app') THEN
                        ALTER DEFAULT PRIVILEGES IN SCHEMA public
                            REVOKE USAGE, SELECT ON SEQUENCES FROM yalfan_app;
                        ALTER DEFAULT PRIVILEGES IN SCHEMA public
                            REVOKE SELECT, INSERT, UPDATE, DELETE ON TABLES FROM yalfan_app;
                        REVOKE ALL ON ALL SEQUENCES IN SCHEMA public FROM yalfan_app;
                        REVOKE ALL ON ALL TABLES IN SCHEMA public FROM yalfan_app;
                        REVOKE USAGE ON SCHEMA public FROM yalfan_app;
                    END IF;
                END
                $$;
                """);
        }
    }
}
