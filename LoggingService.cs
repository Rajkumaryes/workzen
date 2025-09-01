using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EmployeeActivityService
{
    internal class LoggingService
    {
        private static readonly string LogDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "EmployeeActivityMonitor", "Logs");

        private static readonly object LogLock = new object();

        static LoggingService()
        {
            try
            {
                Directory.CreateDirectory(LogDirectory);

                // Clean up old log files (keep only last 30 days)
                CleanupOldLogs();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to initialize logging: {ex.Message}");
            }
        }

        public static void LogInfo(string message)
        {
            WriteLog("INFO", message);
        }

        public static void LogWarning(string message)
        {
            WriteLog("WARNING", message);
        }

        public static void LogError(string message, Exception exception = null)
        {
            var fullMessage = exception == null ? message : $"{message}\nException: {exception}";
            WriteLog("ERROR", fullMessage);
        }

        public static void LogDebug(string message)
        {
#if DEBUG
            WriteLog("DEBUG", message);
#endif
        }

        private static void WriteLog(string level, string message)
        {
            try
            {
                lock (LogLock)
                {
                    var logFileName = $"ActivityMonitor_{DateTime.Now:yyyyMMdd}.log";
                    var logFilePath = Path.Combine(LogDirectory, logFileName);

                    var timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
                    var logEntry = $"[{timestamp}] [{level}] {message}{Environment.NewLine}";

                    File.AppendAllText(logFilePath, logEntry);
                }
            }
            catch
            {
                // Silently fail if logging doesn't work
                // Don't throw exceptions from logging code
            }
        }

        private static void CleanupOldLogs()
        {
            try
            {
                if (!Directory.Exists(LogDirectory)) return;

                var cutoffDate = DateTime.Now.AddDays(-30);
                var logFiles = Directory.GetFiles(LogDirectory, "*.log");

                foreach (var logFile in logFiles)
                {
                    var fileInfo = new FileInfo(logFile);
                    if (fileInfo.CreationTime < cutoffDate)
                    {
                        try
                        {
                            File.Delete(logFile);
                        }
                        catch
                        {
                            // Continue if we can't delete a specific file
                        }
                    }
                }
            }
            catch
            {
                // Ignore cleanup errors
            }
        }

        public static string GetLogDirectory()
        {
            return LogDirectory;
        }

        public static string[] GetRecentLogEntries(int maxEntries = 100)
        {
            try
            {
                var todayLogFile = Path.Combine(LogDirectory, $"ActivityMonitor_{DateTime.Now:yyyyMMdd}.log");
                if (!File.Exists(todayLogFile))
                    return new string[0];

                var allLines = File.ReadAllLines(todayLogFile);
                var startIndex = Math.Max(0, allLines.Length - maxEntries);
                var result = new string[allLines.Length - startIndex];
                Array.Copy(allLines, startIndex, result, 0, result.Length);
                return result;
            }
            catch
            {
                return new string[0];
            }
        }
    }
}
