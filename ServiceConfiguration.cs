using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EmployeeActivityService
{
    public class ServiceConfiguration
    {
        public string DatabaseServer { get; set; } = "localhost";
        public string DatabaseName { get; set; } = "employee_monitoring";
        public string DatabaseUsername { get; set; } = "monitor_app";
        public string DatabasePassword { get; set; } = "";
        public int SyncIntervalMinutes { get; set; } = 30;
        public int IdleThresholdMinutes { get; set; } = 5;
    }
}
