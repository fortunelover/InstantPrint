using System;
using System.IO;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using InstantPrint.Models;

namespace InstantPrint.Services
{
    /// <summary>
    /// 数据库服务 - 记录合成历史
    /// </summary>
    public class DatabaseService : IDisposable
    {
        private SqliteConnection? _connection;
        private readonly string _dbPath;
        private bool _disposed = false;

        public DatabaseService()
        {
            _dbPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "InstantPrint",
                "history.db"
            );
            InitializeDatabase();
        }

        /// <summary>
        /// 初始化数据库
        /// </summary>
        private void InitializeDatabase()
        {
            try
            {
                // 确保数据库目录存在
                string? dbDir = Path.GetDirectoryName(_dbPath);
                if (!string.IsNullOrEmpty(dbDir) && !Directory.Exists(dbDir))
                {
                    Directory.CreateDirectory(dbDir);
                }

                _connection = new SqliteConnection($"Data Source={_dbPath}");
                _connection.Open();

                // 创建合成记录表
                string createTableSql = @"
                    CREATE TABLE IF NOT EXISTS CompositionRecords (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        SourcePath TEXT NOT NULL,
                        FileHash TEXT NOT NULL,
                        OutputPath TEXT NOT NULL,
                        CreatedAt TEXT NOT NULL,
                        Orientation TEXT NOT NULL,
                        TemplateName TEXT NOT NULL,
                        PrintedAt TEXT,
                        PrintCount INTEGER DEFAULT 0
                    );
                    CREATE INDEX IF NOT EXISTS IDX_FileHash ON CompositionRecords(FileHash);
                    CREATE INDEX IF NOT EXISTS IDX_SourcePath ON CompositionRecords(SourcePath);
                ";

                using var cmd = new SqliteCommand(createTableSql, _connection);
                cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"初始化数据库失败：{ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// 计算文件哈希值
        /// </summary>
        private string ComputeFileHash(string filePath)
        {
            using var md5 = MD5.Create();
            using var stream = File.OpenRead(filePath);
            byte[] hashBytes = md5.ComputeHash(stream);
            return BitConverter.ToString(hashBytes).Replace("-", "").ToLower();
        }

        /// <summary>
        /// 检查文件是否已处理过
        /// </summary>
        /// <param name="filePath">文件路径</param>
        /// <returns>是否已处理</returns>
        public bool IsFileProcessed(string filePath)
        {
            try
            {
                if (!File.Exists(filePath))
                {
                    return false;
                }

                string fileHash = ComputeFileHash(filePath);
                return IsHashProcessed(fileHash);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"检查文件哈希失败：{ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 检查哈希值是否已处理过
        /// </summary>
        private bool IsHashProcessed(string fileHash)
        {
            if (_connection == null) return false;

            try
            {
                string sql = "SELECT COUNT(*) FROM CompositionRecords WHERE FileHash = @FileHash";
                using var cmd = new SqliteCommand(sql, _connection);
                cmd.Parameters.AddWithValue("@FileHash", fileHash);

                var result = cmd.ExecuteScalar();
                return result != null && Convert.ToInt64(result) > 0;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"检查哈希失败：{ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 添加合成记录
        /// </summary>
        public void AddCompositionRecord(string sourcePath, string outputPath, string orientation, string templateName)
        {
            try
            {
                if (_connection == null) return;
                if (!File.Exists(sourcePath)) return;

                string fileHash = ComputeFileHash(sourcePath);

                // 先检查是否已存在
                if (IsHashProcessed(fileHash))
                {
                    System.Diagnostics.Debug.WriteLine($"文件已存在记录：{sourcePath}");
                    return;
                }

                string insertSql = @"
                    INSERT INTO CompositionRecords (SourcePath, FileHash, OutputPath, CreatedAt, Orientation, TemplateName)
                    VALUES (@SourcePath, @FileHash, @OutputPath, @CreatedAt, @Orientation, @TemplateName)
                ";

                using var cmd = new SqliteCommand(insertSql, _connection);
                cmd.Parameters.AddWithValue("@SourcePath", sourcePath);
                cmd.Parameters.AddWithValue("@FileHash", fileHash);
                cmd.Parameters.AddWithValue("@OutputPath", outputPath);
                cmd.Parameters.AddWithValue("@CreatedAt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                cmd.Parameters.AddWithValue("@Orientation", orientation);
                cmd.Parameters.AddWithValue("@TemplateName", templateName);

                cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"添加记录失败：{ex.Message}");
            }
        }

        /// <summary>
        /// 获取已处理的文件数量
        /// </summary>
        public int GetProcessedCount()
        {
            if (_connection == null) return 0;

            try
            {
                string sql = "SELECT COUNT(*) FROM CompositionRecords";
                using var cmd = new SqliteCommand(sql, _connection);
                var result = cmd.ExecuteScalar();
                return result != null ? Convert.ToInt32(result) : 0;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"获取数量失败：{ex.Message}");
                return 0;
            }
        }

        /// <summary>
        /// 清空历史记录
        /// </summary>
        public void ClearHistory()
        {
            if (_connection == null) return;

            try
            {
                string sql = "DELETE FROM CompositionRecords";
                using var cmd = new SqliteCommand(sql, _connection);
                cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"清空记录失败：{ex.Message}");
            }
        }

        /// <summary>
        /// 更新打印记录（增加打印次数，记录打印时间）
        /// </summary>
        /// <param name="outputPath">输出文件路径</param>
        public void UpdatePrintRecord(string outputPath)
        {
            try
            {
                if (_connection == null) return;
                if (!File.Exists(outputPath)) return;

                string sql = @"
                    UPDATE CompositionRecords
                    SET PrintCount = PrintCount + 1,
                        PrintedAt = @PrintedAt
                    WHERE OutputPath = @OutputPath
                ";

                using var cmd = new SqliteCommand(sql, _connection);
                cmd.Parameters.AddWithValue("@OutputPath", outputPath);
                cmd.Parameters.AddWithValue("@PrintedAt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));

                cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"更新打印记录失败：{ex.Message}");
            }
        }

        /// <summary>
        /// 根据输出路径获取合成记录
        /// </summary>
        /// <param name="outputPath">输出文件路径</param>
        /// <returns>合成记录</returns>
        public CompositionRecord? GetRecordByOutputPath(string outputPath)
        {
            if (_connection == null) return null;

            try
            {
                string sql = "SELECT * FROM CompositionRecords WHERE OutputPath = @OutputPath LIMIT 1";
                using var cmd = new SqliteCommand(sql, _connection);
                cmd.Parameters.AddWithValue("@OutputPath", outputPath);

                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    return new CompositionRecord
                    {
                        Id = reader.GetInt32(0),
                        SourcePath = reader.GetString(1),
                        FileHash = reader.GetString(2),
                        OutputPath = reader.GetString(3),
                        CreatedAt = DateTime.Parse(reader.GetString(4)),
                        Orientation = reader.GetString(5),
                        TemplateName = reader.GetString(6),
                        PrintedAt = reader.IsDBNull(7) ? null : DateTime.Parse(reader.GetString(7)),
                        PrintCount = reader.GetInt32(8)
                    };
                }
                return null;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"查询记录失败：{ex.Message}");
                return null;
            }
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    _connection?.Close();
                    _connection?.Dispose();
                }
                _disposed = true;
            }
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }
    }
}
