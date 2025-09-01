using System.Windows;

namespace EmployeeActivityService
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            var mainWindow = new MainWindow();
            // Don't call Show() - keep it hidden
            base.OnStartup(e);
        }
    }
}