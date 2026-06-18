using FIRE;
using Microsoft.Maui.Controls;
using System;

namespace FIRE // GANTI INI
{
    public partial class MainPage : ContentPage
    {
        public MainPage() { InitializeComponent(); }

        private async void OnLoginClicked(object sender, EventArgs e)
        {
            string user = EntryUsername.Text?.Trim();
            string pass = EntryPassword.Text;

            if (!Preferences.ContainsKey($"user_pass_{user}")) { await DisplayAlert("Ditolak", "Username tidak ditemukan!", "OK"); return; }
            if (pass != Preferences.Get($"user_pass_{user}", "")) { await DisplayAlert("Ditolak", "Password salah!", "OK"); return; }

            string role = Preferences.Get($"user_role_{user}", "User");
            Preferences.Set("session_username", user);
            Preferences.Set("session_role", role);

            Application.Current.MainPage = new FaceVerificationPage(user, role);
        }

        private void OnGoToRegisterClicked(object sender, EventArgs e) => Application.Current.MainPage = new RegisterPage();
    }
}