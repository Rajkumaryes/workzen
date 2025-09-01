using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using System.Linq;

namespace EmployeeActivityService
{
    public class ActivityMonitorService
    {
        private DispatcherTimer _monitorTimer;
        private string _currentApplication;
        private DateTime _currentAppStartTime;
        private DailyActivityData _todayData;
        private DateTime _lastActivityTime;
        private readonly int IDLE_THRESHOLD_SECONDS = 300; // 5 minutes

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

        public ActivityMonitorService()
        {
            _todayData = new DailyActivityData();
            _lastActivityTime = DateTime.Now;
            _currentAppStartTime = DateTime.Now;

            // Check every 3 seconds - optimal balance between accuracy and performance
            _monitorTimer = new DispatcherTimer();
            _monitorTimer.Interval = TimeSpan.FromSeconds(3);
            _monitorTimer.Tick += MonitorTimer_Tick;
        }

        public void StartMonitoring()
        {
            _monitorTimer.Start();
        }

        public void StopMonitoring()
        {
            // Save current session before stopping
            if (!string.IsNullOrEmpty(_currentApplication))
            {
                var sessionDuration = DateTime.Now - _currentAppStartTime;
                if (sessionDuration.TotalSeconds > 3)
                {
                    _todayData.AddApplicationSession(
                        _currentApplication,
                        _currentAppStartTime,
                        DateTime.Now,
                        sessionDuration
                    );
                }
            }

            _monitorTimer.Stop();
        }

        private void MonitorTimer_Tick(object sender, EventArgs e)
        {
            try
            {
                var currentApp = GetActiveApplication();
                var idleTime = GetIdleTimeSeconds();
                var now = DateTime.Now;

                // Check if user is idle
                bool isIdle = idleTime > IDLE_THRESHOLD_SECONDS;

                if (!isIdle && !string.IsNullOrEmpty(currentApp))
                {
                    // User is active
                    if (_currentApplication != currentApp)
                    {
                        // Application changed - save previous session
                        if (!string.IsNullOrEmpty(_currentApplication))
                        {
                            var sessionDuration = now - _currentAppStartTime;
                            if (sessionDuration.TotalSeconds > 3) // Only save sessions > 3 seconds
                            {
                                _todayData.AddApplicationSession(
                                    _currentApplication,
                                    _currentAppStartTime,
                                    now,
                                    sessionDuration
                                );
                            }
                        }

                        // Start tracking new application
                        _currentApplication = currentApp;
                        _currentAppStartTime = now;
                    }

                    _lastActivityTime = now;
                }
                else if (isIdle)
                {
                    // User is idle - save current session and add idle time
                    if (!string.IsNullOrEmpty(_currentApplication))
                    {
                        var sessionDuration = _lastActivityTime - _currentAppStartTime;
                        if (sessionDuration.TotalSeconds > 3)
                        {
                            _todayData.AddApplicationSession(
                                _currentApplication,
                                _currentAppStartTime,
                                _lastActivityTime,
                                sessionDuration
                            );
                        }

                        _currentApplication = null;
                    }

                    // Add idle time
                    _todayData.AddIdleTime(TimeSpan.FromSeconds(3));
                }
            }
            catch
            {
                // Silent failure - continue monitoring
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
                    // Filter out system processes
                    var processName = process.ProcessName.ToLower();
                    if (IsSystemProcess(processName)) return null;

                    return process.ProcessName;
                }
            }
            catch
            {
                return null;
            }
        }

        private bool IsSystemProcess(string processName)
        {
            // Filter out system processes that shouldn't be tracked
            string[] systemProcesses = {
                "dwm", "winlogon", "csrss", "smss", "wininit", "services",
                "lsass", "svchost", "explorer", "taskhost", "taskhostw"
            };

            return systemProcesses.Contains(processName);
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

        public DailyActivityData GetTodayData()
        {
            return _todayData;
        }

        public void ResetForNewDay()
        {
            _todayData = new DailyActivityData();
            _currentApplication = null;
            _currentAppStartTime = DateTime.Now;
        }
    }
}