namespace FIRE
{
    public partial class App : Application
    {
        public App()
        {
            InitializeComponent();
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            // TEMP-PREVIEW: langsung buka dashboard untuk verifikasi visual
            Microsoft.Maui.Storage.Preferences.Set("session_username", "bmkg_admin");
            Microsoft.Maui.Storage.Preferences.Set("session_role", "Pihak BMKG (Super Admin)");
            return new Window(new MainDashboardPage());
        }
    }
}