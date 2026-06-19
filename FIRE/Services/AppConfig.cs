using Microsoft.Maui.Storage;

namespace FIRE.Services
{
    /// <summary>
    /// Penyimpanan konfigurasi aplikasi. API key Gemini disimpan di Preferences
    /// (bukan di-hardcode) sehingga kode aman untuk di-commit tanpa membocorkan key.
    /// Isi key lewat panel "Pengaturan API" pada Dashboard.
    /// </summary>
    public static class AppConfig
    {
        private const string KEY_GEMINI = "gemini_api_key";

        // Model Gemini yang dipakai. Bisa diganti ke gemini-2.5-flash dll.
        public const string GeminiModel = "gemini-3.1-flash-lite";

        public static string GeminiApiKey
        {
            get => Preferences.Get(KEY_GEMINI, string.Empty);
            set => Preferences.Set(KEY_GEMINI, value?.Trim() ?? string.Empty);
        }

        public static bool HasGeminiKey => !string.IsNullOrWhiteSpace(GeminiApiKey);
    }
}
