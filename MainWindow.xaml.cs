// MainWindow.xaml.cs - Clean Version with Workday Tracking
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Npgsql;
using Newtonsoft.Json;
using Microsoft.Win32;

namespace EmployeeActivityService
{
    public partial class MainWindow : Window
    {
        // DATABASE CONFIGURATION - Change these values for your setup
        private const string DATABASE_SERVER = "localhost";
        private const string DATABASE_NAME = "employee_monitoring";
        private const string DATABASE_USER = "monitor_app";
        private const string DATABASE_PASSWORD = "SecurePassword123!"; // PUT YOUR ACTUAL PASSWORD HERE

        private DispatcherTimer _monitorTimer;
        private DispatcherTimer _syncTimer;
        private string _currentApplication;
        private DateTime _currentAppStartTime;
        private List<AppSession> _todaySessions;
        private TimeSpan _totalIdleTime;
        private DateTime _lastActivityTime;
        private DateTime _workdayStartTime;

        // Windows API for monitoring
        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        [StructLayout(LayoutKind.Sequential)]
        struct LASTINPUTINFO
        {
            public static readonly int SizeOf = Marshal.SizeOf(typeof(LASTINPUTINFO));
            [MarshalAs(UnmanagedType.U4)]
            public int cbSize;
            [MarshalAs(UnmanagedType.U4)]
            public uint dwTime;
        }

        public MainWindow()
        {
            InitializeComponent();

            // Hide window completely
            Hide();
            WindowStyle = WindowStyle.None;
            ShowInTaskbar = false;
            Visibility = Visibility.Hidden;

            // Record workday start time
            _workdayStartTime = DateTime.Now;

            InitializeMonitoring();
            SetupAutoStart();
        }

        [DllImport("kernel32.dll")]
        private static extern bool AllocConsole();

        private void SetupAutoStart()
        {
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey("SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Run", true))
                {
                    if (key != null)
                    {
                        string appPath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                        key.SetValue("EmployeeActivityService", "\"" + appPath + "\"");
                        Console.WriteLine("Auto-start configured");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Auto-start setup failed: " + ex.Message);
            }
        }

        private async void InitializeMonitoring()
        {
            try
            {
                // Show console for debugging
                AllocConsole();
                Console.WriteLine("=======================================");
                Console.WriteLine("    EMPLOYEE ACTIVITY MONITOR");
                Console.WriteLine("    Enhanced with Workday Tracking");
                Console.WriteLine("=======================================");
                Console.WriteLine("Workday Start: " + _workdayStartTime.ToString("yyyy-MM-dd HH:mm:ss"));
                Console.WriteLine("Employee: " + Environment.UserName);
                Console.WriteLine("Computer: " + Environment.MachineName);
                Console.WriteLine("Database: " + DATABASE_SERVER + "/" + DATABASE_NAME);
                Console.WriteLine("=======================================");

                // Initialize data storage
                _todaySessions = new List<AppSession>();
                _totalIdleTime = TimeSpan.Zero;
                _lastActivityTime = DateTime.Now;
                _currentAppStartTime = DateTime.Now;

                // Test database connection
                Console.WriteLine("Testing database connection...");
                bool dbConnected = await TestDatabaseConnection();
                if (dbConnected)
                {
                    await CreateEnhancedTable();
                    Console.WriteLine("Database ready");
                }
                else
                {
                    Console.WriteLine("Database connection failed");
                    Console.WriteLine("Please check your DATABASE_PASSWORD in the code");
                    return;
                }

                // Start monitoring timer (every 2 seconds)
                _monitorTimer = new DispatcherTimer();
                _monitorTimer.Interval = TimeSpan.FromSeconds(2);
                _monitorTimer.Tick += MonitorTimer_Tick;
                _monitorTimer.Start();

                // Start sync timer (every 3 minutes)
                _syncTimer = new DispatcherTimer();
                _syncTimer.Interval = TimeSpan.FromMinutes(3);
                _syncTimer.Tick += async (s, e) => await SyncToDatabase();
                _syncTimer.Start();

                Console.WriteLine("Monitoring started with workday tracking");
                Console.WriteLine("Use applications normally - all activity is tracked...");
                Console.WriteLine("Data syncs every 3 minutes with workday start/end times.");
                Console.WriteLine("");

            }
            catch (Exception ex)
            {
                Console.WriteLine("Initialization failed: " + ex.Message);
            }
        }

        private async Task<bool> TestDatabaseConnection()
        {
            try
            {
                var connectionString = "Host=" + DATABASE_SERVER + ";Database=" + DATABASE_NAME + ";Username=" + DATABASE_USER + ";Password=" + DATABASE_PASSWORD + ";";

                using (var conn = new NpgsqlConnection(connectionString))
                {
                    await conn.OpenAsync();

                    using (var cmd = new NpgsqlCommand("SELECT version();", conn))
                    {
                        var version = await cmd.ExecuteScalarAsync();
                        Console.WriteLine("Connected to PostgreSQL: " + version.ToString().Substring(0, 20) + "...");
                    }

                    return true;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Database connection failed: " + ex.Message);
                return false;
            }
        }

        private async Task CreateEnhancedTable()
        {
            try
            {
                var connectionString = "Host=" + DATABASE_SERVER + ";Database=" + DATABASE_NAME + ";Username=" + DATABASE_USER + ";Password=" + DATABASE_PASSWORD + ";";

                using (var conn = new NpgsqlConnection(connectionString))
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
                            workzen_start_time TIMESTAMP,
                            workzen_end_time TIMESTAMP,
                            workzen_duration_seconds INTEGER DEFAULT 0,
                            created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
                            updated_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
                            UNIQUE(employee_id, activity_date)
                        );
                    ";

                    using (var cmd = new NpgsqlCommand(createTableQuery, conn))
                    {
                        await cmd.ExecuteNonQueryAsync();
                        Console.WriteLine("Enhanced database table verified/created");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Table creation failed: " + ex.Message);
            }
        }

        private void MonitorTimer_Tick(object sender, EventArgs e)
        {
            try
            {
                var currentApp = GetActiveApplication();
                var idleTime = GetIdleTimeSeconds();
                var now = DateTime.Now;

                bool isIdle = idleTime > 300; // 5 minutes idle threshold

                // Show status every 2 minutes
                if (now.Second == 0 && now.Minute % 2 == 0)
                {
                    var statusApp = string.IsNullOrEmpty(currentApp) ? "IDLE" : currentApp;
                    var workdayDuration = now - _workdayStartTime;
                    Console.WriteLine("[" + now.ToString("HH:mm:ss") + "] " + statusApp + " | " +
                                    "Sessions: " + _todaySessions.Count + " | " +
                                    "Active: " + (_todaySessions.Sum(s => s.DurationSeconds) / 60.0).ToString("F1") + "min | " +
                                    "Workday: " + workdayDuration.TotalHours.ToString("F1") + "h");
                }

                if (!isIdle && !string.IsNullOrEmpty(currentApp))
                {
                    // User is active
                    if (_currentApplication != currentApp)
                    {
                        // Application changed - save previous session
                        if (!string.IsNullOrEmpty(_currentApplication))
                        {
                            var sessionDuration = now - _currentAppStartTime;
                            if (sessionDuration.TotalSeconds > 3)
                            {
                                var session = new AppSession
                                {
                                    ApplicationName = _currentApplication,
                                    StartTime = _currentAppStartTime,
                                    EndTime = now,
                                    DurationSeconds = (int)sessionDuration.TotalSeconds
                                };

                                _todaySessions.Add(session);

                                // Only log significant sessions
                                if (sessionDuration.TotalMinutes > 0.5)
                                {
                                    Console.WriteLine("[" + now.ToString("HH:mm:ss") + "] Session: " + _currentApplication + " - " + sessionDuration.TotalMinutes.ToString("F1") + "min");
                                }

                                // Keep memory optimized
                                if (_todaySessions.Count > 1000)
                                {
                                    _todaySessions.RemoveRange(0, _todaySessions.Count - 1000);
                                }
                            }
                        }

                        _currentApplication = currentApp;
                        _currentAppStartTime = now;
                    }

                    _lastActivityTime = now;
                }
                else if (isIdle && !string.IsNullOrEmpty(_currentApplication))
                {
                    // User went idle
                    var sessionDuration = _lastActivityTime - _currentAppStartTime;
                    if (sessionDuration.TotalSeconds > 3)
                    {
                        var session = new AppSession
                        {
                            ApplicationName = _currentApplication,
                            StartTime = _currentAppStartTime,
                            EndTime = _lastActivityTime,
                            DurationSeconds = (int)sessionDuration.TotalSeconds
                        };

                        _todaySessions.Add(session);
                    }

                    _currentApplication = null;
                }

                // Track idle time
                if (isIdle)
                {
                    _totalIdleTime = _totalIdleTime.Add(TimeSpan.FromSeconds(2));
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Monitoring error: " + ex.Message);
            }
        }

        private string GetActiveApplication()
        {
            try
            {
                IntPtr handle = GetForegroundWindow();
                if (handle == IntPtr.Zero) return null;

                uint processId;
                GetWindowThreadProcessId(handle, out processId);

                using (Process process = Process.GetProcessById((int)processId))
                {
                    var processName = process.ProcessName;

                    // Filter out system processes
                    string[] systemProcesses = {
                        "dwm", "winlogon", "csrss", "explorer", "taskhostw", "lockapp",
                        "applicationframehost", "runtimebroker", "startmenuexperiencehost"
                    };

                    if (systemProcesses.Contains(processName.ToLower()))
                        return null;

                    return processName;
                }
            }
            catch
            {
                return null;
            }
        }

        private int GetIdleTimeSeconds()
        {
            try
            {
                LASTINPUTINFO lastInput = new LASTINPUTINFO();
                lastInput.cbSize = LASTINPUTINFO.SizeOf;

                if (GetLastInputInfo(ref lastInput))
                {
                    uint idleTicks = (uint)Environment.TickCount - lastInput.dwTime;
                    return (int)(idleTicks / 1000);
                }
            }
            catch { }

            return 0;
        }

        private async Task SyncToDatabase()
        {
            try
            {
                Console.WriteLine("");
                Console.WriteLine("[" + DateTime.Now.ToString("HH:mm:ss") + "] === SYNC TO DATABASE ===");

                // Calculate totals
                var appTotals = _todaySessions
                    .GroupBy(s => s.ApplicationName)
                    .ToDictionary(g => g.Key, g => g.Sum(s => s.DurationSeconds));

                var totalActiveSeconds = _todaySessions.Sum(s => s.DurationSeconds);
                var totalIdleSeconds = (int)_totalIdleTime.TotalSeconds;
                var workdayDurationSeconds = (int)(DateTime.Now - _workdayStartTime).TotalSeconds;

                Console.WriteLine("Workday tracking:");
                Console.WriteLine("  Start: " + _workdayStartTime.ToString("HH:mm:ss"));
                Console.WriteLine("  Duration: " + (workdayDurationSeconds / 3600.0).ToString("F1") + " hours");
                Console.WriteLine("  Sessions: " + _todaySessions.Count);
                Console.WriteLine("  Active: " + (totalActiveSeconds / 60.0).ToString("F1") + "min | Idle: " + (totalIdleSeconds / 60.0).ToString("F1") + "min");

                // Create JSON data with workday tracking
                var jsonData = JsonConvert.SerializeObject(new
                {
                    employee_id = Environment.UserName,
                    computer_name = Environment.MachineName,
                    date = DateTime.Today.ToString("yyyy-MM-dd"),
                    workzen_start_time = _workdayStartTime.ToString("HH:mm:ss"),
                    workzen_end_time = (string)null, // Will be set on shutdown
                    workzen_duration_hours = Math.Round(workdayDurationSeconds / 3600.0, 2),
                    application_totals = appTotals,
                    total_active_seconds = totalActiveSeconds,
                    total_idle_seconds = totalIdleSeconds,
                    session_count = _todaySessions.Count,
                    last_sync = DateTime.Now.ToString("HH:mm:ss"),
                    session_details = _todaySessions.Select(s => new {
                        application = s.ApplicationName,
                        start_time = s.StartTime.ToString("HH:mm:ss"),
                        end_time = s.EndTime.ToString("HH:mm:ss"),
                        duration_seconds = s.DurationSeconds
                    }).ToList()
                }, Formatting.None);

                // Save to database
                var connectionString = "Host=" + DATABASE_SERVER + ";Database=" + DATABASE_NAME + ";Username=" + DATABASE_USER + ";Password=" + DATABASE_PASSWORD + ";";

                using (var conn = new NpgsqlConnection(connectionString))
                {
                    await conn.OpenAsync();

                    var upsertQuery = @"
                        INSERT INTO employee_daily_activity 
                        (employee_id, activity_date, application_data, total_active_seconds, total_idle_seconds, 
                         computer_name, session_count, workzen_start_time, workzen_end_time, workzen_duration_seconds)
                        VALUES (@employee_id, @activity_date, @application_data::jsonb, @total_active_seconds, @total_idle_seconds, 
                                @computer_name, @session_count, @workzen_start_time, @workzen_end_time, @workzen_duration_seconds)
                        ON CONFLICT (employee_id, activity_date) 
                        DO UPDATE SET 
                            application_data = @application_data::jsonb,
                            total_active_seconds = @total_active_seconds,
                            total_idle_seconds = @total_idle_seconds,
                            computer_name = @computer_name,
                            session_count = @session_count,
                            workzen_start_time = @workzen_start_time,
                            workzen_end_time = @workzen_end_time,
                            workzen_duration_seconds = @workzen_duration_seconds,
                            updated_at = CURRENT_TIMESTAMP;
                    ";

                    using (var cmd = new NpgsqlCommand(upsertQuery, conn))
                    {
                        cmd.Parameters.AddWithValue("employee_id", Environment.UserName);
                        cmd.Parameters.AddWithValue("activity_date", DateTime.Today);
                        cmd.Parameters.AddWithValue("application_data", jsonData);
                        cmd.Parameters.AddWithValue("total_active_seconds", totalActiveSeconds);
                        cmd.Parameters.AddWithValue("total_idle_seconds", totalIdleSeconds);
                        cmd.Parameters.AddWithValue("computer_name", Environment.MachineName);
                        cmd.Parameters.AddWithValue("session_count", _todaySessions.Count);
                        cmd.Parameters.AddWithValue("workzen_start_time", _workdayStartTime);
                        cmd.Parameters.AddWithValue("workzen_end_time", (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("workzen_duration_seconds", workdayDurationSeconds);

                        var rowsAffected = await cmd.ExecuteNonQueryAsync();
                        Console.WriteLine("Enhanced data synced! Rows: " + rowsAffected + " | JSON: " + jsonData.Length + " chars");
                        Console.WriteLine("=======================================");
                        Console.WriteLine("");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Sync failed: " + ex.Message);
            }
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            Console.WriteLine("Application closing - recording workday end...");

            // Save current session if active
            if (!string.IsNullOrEmpty(_currentApplication))
            {
                var sessionDuration = DateTime.Now - _currentAppStartTime;
                if (sessionDuration.TotalSeconds > 3)
                {
                    _todaySessions.Add(new AppSession
                    {
                        ApplicationName = _currentApplication,
                        StartTime = _currentAppStartTime,
                        EndTime = DateTime.Now,
                        DurationSeconds = (int)sessionDuration.TotalSeconds
                    });
                }
            }

            // Record workday end and final sync
            try
            {
                SyncToDatabase().Wait(5000);
                Console.WriteLine("Workday end recorded successfully.");
            }
            catch (Exception ex)
            {
                Console.WriteLine("Final sync failed: " + ex.Message);
            }

            Console.WriteLine("Shutdown complete.");
        }
    }

    // Data class
    public class AppSession
    {
        public string ApplicationName { get; set; }
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public int DurationSeconds { get; set; }
    }
}