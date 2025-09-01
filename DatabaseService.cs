using System;
using System.Threading.Tasks;
using Npgsql;

namespace EmployeeActivityService
{
    public class DatabaseService
    {
        private string _connectionString;

        public void UpdateConnectionString(string server, string database, string username, string password)
        {
            try
            {
                var builder = new NpgsqlConnectionStringBuilder
                {
                    Host = server,
                    Database = database,
                    Username = username,
                    Password = password,
                    Port = 5432,
                    Timeout = 30,
                    CommandTimeout = 60,
                    Pooling = true,
                    MinPoolSize = 1,
                    MaxPoolSize = 3, // Reduced for employee service
                    ApplicationName = "EmployeeActivityService"
                };

                _connectionString = builder.ConnectionString;
            }
            catch
            {
                // Silent failure
            }
        }

        public async Task<bool> TestConnection()
        {
            try
            {
                if (string.IsNullOrEmpty(_connectionString)) return false;

                using (var conn = new NpgsqlConnection(_connectionString))
                {
                    await conn.OpenAsync();
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        public async Task InitializeDatabase()
        {
            try
            {
                using (var conn = new NpgsqlConnection(_connectionString))
                {
                    await conn.OpenAsync();

                    var createTableQuery = @"
                        CREATE TABLE IF NOT EXISTS employee_daily_activity (
                            id SERIAL PRIMARY KEY,
                            employee_id VARCHAR(100) NOT NULL,
                            activity_date DATE NOT NULL,
                            application_data JSONB NOT NULL,
                            total_active_seconds INTEGER DEFAULT 0,
                            total_idle_seconds INTEGER DEFAULT 0,
                            computer_name VARCHAR(100),
                            session_count INTEGER DEFAULT 0,
                            created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
                            updated_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
                            UNIQUE(employee_id, activity_date)
                        );

                        CREATE INDEX IF NOT EXISTS idx_employee_date ON employee_daily_activity(employee_id, activity_date);
                        CREATE INDEX IF NOT EXISTS idx_activity_date ON employee_daily_activity(activity_date);
                    ";

                    using (var cmd = new NpgsqlCommand(createTableQuery, conn))
                    {
                        await cmd.ExecuteNonQueryAsync();
                    }
                }
            }
            catch
            {
                // Silent failure
            }
        }

        public async Task SaveDailyActivity(DailyActivityData activityData)
        {
            try
            {
                if (string.IsNullOrEmpty(_connectionString) ||
                    activityData.ApplicationSessions.Count == 0) return;

                using (var conn = new NpgsqlConnection(_connectionString))
                {
                    await conn.OpenAsync();

                    var upsertQuery = @"
                        INSERT INTO employee_daily_activity 
                        (employee_id, activity_date, application_data, total_active_seconds, total_idle_seconds, computer_name, session_count)
                        VALUES (@employee_id, @activity_date, @application_data::jsonb, @total_active_seconds, @total_idle_seconds, @computer_name, @session_count)
                        ON CONFLICT (employee_id, activity_date) 
                        DO UPDATE SET 
                            application_data = @application_data::jsonb,
                            total_active_seconds = @total_active_seconds,
                            total_idle_seconds = @total_idle_seconds,
                            computer_name = @computer_name,
                            session_count = @session_count,
                            updated_at = CURRENT_TIMESTAMP;
                    ";

                    using (var cmd = new NpgsqlCommand(upsertQuery, conn))
                    {
                        cmd.Parameters.AddWithValue("employee_id", activityData.EmployeeId);
                        cmd.Parameters.AddWithValue("activity_date", activityData.Date);
                        cmd.Parameters.AddWithValue("application_data", activityData.ToOptimizedJson());
                        cmd.Parameters.AddWithValue("total_active_seconds", (int)activityData.TotalActiveTime.TotalSeconds);
                        cmd.Parameters.AddWithValue("total_idle_seconds", (int)activityData.TotalIdleTime.TotalSeconds);
                        cmd.Parameters.AddWithValue("computer_name", activityData.ComputerName);
                        cmd.Parameters.AddWithValue("session_count", activityData.ApplicationSessions.Count);

                        await cmd.ExecuteNonQueryAsync();
                    }
                }
            }
            catch
            {
                // Silent failure - no error messages in production
            }
        }
    }
}
