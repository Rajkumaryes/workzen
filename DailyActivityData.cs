using System;
using System.Collections.Generic;
using System.Linq;

namespace EmployeeActivityService
{
    public class DailyActivityData
    {
        public string EmployeeId { get; set; }
        public string ComputerName { get; set; }
        public DateTime Date { get; set; }
        public List<ApplicationSession> ApplicationSessions { get; set; }
        public TimeSpan TotalIdleTime { get; set; }

        public TimeSpan TotalActiveTime
        {
            get
            {
                return TimeSpan.FromSeconds(ApplicationSessions.Sum(s => s.Duration.TotalSeconds));
            }
        }

        public Dictionary<string, TimeSpan> ApplicationTotals
        {
            get
            {
                return ApplicationSessions
                    .GroupBy(s => s.ApplicationName)
                    .ToDictionary(
                        g => g.Key,
                        g => TimeSpan.FromSeconds(g.Sum(s => s.Duration.TotalSeconds))
                    );
            }
        }

        public DailyActivityData()
        {
            EmployeeId = Environment.UserName;
            ComputerName = Environment.MachineName;
            Date = DateTime.Today;
            ApplicationSessions = new List<ApplicationSession>();
            TotalIdleTime = TimeSpan.Zero;
        }

        public void AddApplicationSession(string applicationName, DateTime startTime, DateTime endTime, TimeSpan duration)
        {
            if (string.IsNullOrEmpty(applicationName) || duration.TotalSeconds < 3)
                return;

            ApplicationSessions.Add(new ApplicationSession
            {
                ApplicationName = applicationName,
                StartTime = startTime,
                EndTime = endTime,
                Duration = duration
            });

            // Keep only recent sessions to manage memory (keep last 1000 sessions)
            if (ApplicationSessions.Count > 1000)
            {
                ApplicationSessions.RemoveRange(0, ApplicationSessions.Count - 1000);
            }
        }

        public void AddIdleTime(TimeSpan idleTime)
        {
            TotalIdleTime = TotalIdleTime.Add(idleTime);
        }

        public string ToOptimizedJson()
        {
            // Optimized JSON - only store totals and summary data for database efficiency
            var data = new
            {
                employee_id = EmployeeId,
                computer_name = ComputerName,
                date = Date.ToString("yyyy-MM-dd"),
                application_totals = ApplicationTotals.ToDictionary(
                    kvp => kvp.Key,
                    kvp => (int)kvp.Value.TotalSeconds
                ),
                total_active_seconds = (int)TotalActiveTime.TotalSeconds,
                total_idle_seconds = (int)TotalIdleTime.TotalSeconds,
                session_count = ApplicationSessions.Count,
                last_activity = ApplicationSessions.LastOrDefault()?.EndTime.ToString("HH:mm:ss") ?? "00:00:00"
            };

            return Newtonsoft.Json.JsonConvert.SerializeObject(data, Newtonsoft.Json.Formatting.None);
        }
    }

    public class ApplicationSession
    {
        public string ApplicationName { get; set; }
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public TimeSpan Duration { get; set; }
    }
}