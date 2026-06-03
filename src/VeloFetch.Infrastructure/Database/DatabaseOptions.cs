namespace VeloFetch.Infrastructure.Database
{
    public sealed class DatabaseOptions
    {
        public string ConnectionString { get; set; } = string.Empty;
        public string DatabasePath { get; set; } = string.Empty;

        public static DatabaseOptions CreateDefaultSqlite()
        {
            var dataDirectory = System.IO.Path.Combine(
                System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData),
                "VeloFetch");

            System.IO.Directory.CreateDirectory(dataDirectory);

            var databasePath = System.IO.Path.Combine(dataDirectory, "VeloFetch.db");
            var builder = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
            {
                DataSource = databasePath,
                Mode = Microsoft.Data.Sqlite.SqliteOpenMode.ReadWriteCreate,
                Cache = Microsoft.Data.Sqlite.SqliteCacheMode.Shared,
                DefaultTimeout = 10
            };

            return new DatabaseOptions
            {
                ConnectionString = builder.ToString(),
                DatabasePath = databasePath
            };
        }
    }
}
