using System.Globalization;
using Microsoft.Data.Sqlite;

namespace KeyTrace.Services;

/// <summary>减少样板代码的 SQLite 小工具；参数在 SQL 中按顺序写作 $1、$2…</summary>
static class SqliteExtensions
{
    extension(SqliteConnection conn)
    {
        /// <summary>创建带位置参数的命令（自动加入连接当前的事务）。</summary>
        public SqliteCommand Command(string sql, params ReadOnlySpan<object> args)
        {
            SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = sql;
            for (int i = 0; i < args.Length; i++) cmd.Parameters.AddWithValue(ParameterName(i), args[i]);
            return cmd;
        }

        public int Execute(string sql, params ReadOnlySpan<object> args)
        {
            using SqliteCommand cmd = conn.Command(sql, args);
            return cmd.ExecuteNonQuery();
        }

        public long ScalarLong(string sql, params ReadOnlySpan<object> args)
        {
            using SqliteCommand cmd = conn.Command(sql, args);
            return cmd.ExecuteScalar() is { } value and not DBNull ? Convert.ToInt64(value, CultureInfo.InvariantCulture) : 0;
        }

        public string? ScalarText(string sql, params ReadOnlySpan<object> args)
        {
            using SqliteCommand cmd = conn.Command(sql, args);
            return cmd.ExecuteScalar() as string;
        }

        public List<T> Query<T>(string sql, Func<SqliteDataReader, T> read, params ReadOnlySpan<object> args)
        {
            using SqliteCommand cmd = conn.Command(sql, args);
            using SqliteDataReader reader = cmd.ExecuteReader();
            List<T> rows = [];
            while (reader.Read()) rows.Add(read(reader));
            return rows;
        }

        /// <summary>用同一条预编译语句逐行写入。</summary>
        public void ExecuteBatch<T>(string sql, IReadOnlyCollection<T> rows, Func<T, object[]> values)
        {
            if (rows.Count == 0) return;
            using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = sql;
            foreach (T row in rows)
            {
                object[] args = values(row);
                for (int i = 0; i < args.Length; i++)
                {
                    if (cmd.Parameters.Count <= i) cmd.Parameters.AddWithValue(ParameterName(i), args[i]);
                    else cmd.Parameters[i].Value = args[i];
                }
                cmd.ExecuteNonQuery();
            }
        }
    }

    static string ParameterName(int index) => "$" + (index + 1).ToString(CultureInfo.InvariantCulture);
}
