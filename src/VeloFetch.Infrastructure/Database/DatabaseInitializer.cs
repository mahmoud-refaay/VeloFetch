using System;
using System.Data;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Dapper;
using Microsoft.Data.SqlClient;

namespace VeloFetch.Infrastructure.Database
{
    public static class DatabaseInitializer
    {
        public static async Task InitializeAsync(DatabaseOptions options)
        {
            if (options == null) throw new ArgumentNullException(nameof(options));
            if (string.IsNullOrEmpty(options.ConnectionString))
                throw new ArgumentException("ConnectionString is not set in DatabaseOptions.", nameof(options));

            var builder = new SqlConnectionStringBuilder(options.ConnectionString);
            var databaseName = string.IsNullOrWhiteSpace(builder.InitialCatalog)
                ? "VeloFetchDb"
                : builder.InitialCatalog;

            var masterBuilder = new SqlConnectionStringBuilder(builder.ConnectionString)
            {
                InitialCatalog = "master"
            };
            var masterConnectionString = masterBuilder.ConnectionString;

            var databaseBuilder = new SqlConnectionStringBuilder(builder.ConnectionString)
            {
                InitialCatalog = databaseName
            };

            using (var masterConn = new SqlConnection(masterConnectionString))
            {
                var checkDbSql = $@"
                    IF NOT EXISTS (SELECT * FROM sys.databases WHERE name = @DatabaseName)
                    BEGIN
                        CREATE DATABASE {QuoteIdentifier(databaseName)};
                    END";
                await masterConn.ExecuteAsync(checkDbSql, new { DatabaseName = databaseName });
            }

            var assembly = Assembly.GetExecutingAssembly();
            const string resourceName = "VeloFetch.Infrastructure.Database.schema.sql";

            string sqlScript;
            using (var stream = assembly.GetManifestResourceStream(resourceName))
            {
                if (stream == null)
                {
                    throw new FileNotFoundException($"Could not find embedded database schema resource '{resourceName}'.");
                }
                using (var reader = new StreamReader(stream))
                {
                    sqlScript = await reader.ReadToEndAsync();
                }
            }

            sqlScript = RewriteDatabaseName(sqlScript, databaseName);

            using (var dbConn = new SqlConnection(databaseBuilder.ConnectionString))
            {
                await dbConn.OpenAsync();

                var batches = Regex.Split(
                    sqlScript,
                    @"^\s*GO\s*$",
                    RegexOptions.Multiline | RegexOptions.IgnoreCase
                );

                foreach (var batch in batches)
                {
                    var sqlBatch = batch.Trim();
                    if (!string.IsNullOrWhiteSpace(sqlBatch))
                    {
                        await dbConn.ExecuteAsync(sqlBatch);
                    }
                }
            }
        }

        private static string QuoteIdentifier(string identifier)
        {
            return $"[{identifier.Replace("]", "]]")}]";
        }

        private static string QuoteStringLiteral(string value)
        {
            return $"'{value.Replace("'", "''")}'";
        }

        private static string RewriteDatabaseName(string sqlScript, string databaseName)
        {
            sqlScript = Regex.Replace(
                sqlScript,
                @"name\s*=\s*'VeloFetchDb'",
                $"name = {QuoteStringLiteral(databaseName)}",
                RegexOptions.IgnoreCase);

            sqlScript = Regex.Replace(
                sqlScript,
                @"CREATE\s+DATABASE\s+VeloFetchDb\b",
                $"CREATE DATABASE {QuoteIdentifier(databaseName)}",
                RegexOptions.IgnoreCase);

            return Regex.Replace(
                sqlScript,
                @"USE\s+VeloFetchDb\s*;",
                $"USE {QuoteIdentifier(databaseName)};",
                RegexOptions.IgnoreCase);
        }
    }
}
