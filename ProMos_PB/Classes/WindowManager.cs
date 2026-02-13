using System.Windows;

namespace ProMos_PB.Windows
{
    public static class WindowManager
    {
        private static ProjectsWindow _projectsWindow;
        private static Profile _profileWindow;

        public static void ShowProjects()
        {
            if (_projectsWindow == null || !_projectsWindow.IsLoaded)
            {
                _projectsWindow = new ProjectsWindow();
                _projectsWindow.Closed += (s, e) => _projectsWindow = null;
                _projectsWindow.Show();
                _projectsWindow.Activate();
            }
            else
            {
                if (_projectsWindow.WindowState == WindowState.Minimized)
                {
                    _projectsWindow.WindowState = WindowState.Normal;
                }
                _projectsWindow.Activate();
                // Опционально: принудительно на передний план
                _projectsWindow.Topmost = true;
                _projectsWindow.Topmost = false;
            }
        }

        public static void ShowProfile()
        {
            if (_profileWindow == null || !_profileWindow.IsLoaded)
            {
                _profileWindow = new Profile();
                _profileWindow.Closed += (s, e) => _profileWindow = null;
                _profileWindow.Show();
                _profileWindow.Activate();
            }
            else
            {
                if (_profileWindow.WindowState == WindowState.Minimized)
                {
                    _profileWindow.WindowState = WindowState.Normal;
                }
                _profileWindow.Activate();
                _profileWindow.Topmost = true;
                _profileWindow.Topmost = false;
            }
        }
    }
}