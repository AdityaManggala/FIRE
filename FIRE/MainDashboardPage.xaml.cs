using System.Globalization;
using System.Text.Json;
using FIRE.Models;
using FIRE.Services;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Storage;

namespace FIRE;

public partial class MainDashboardPage : ContentPage
{
    private readonly TsunamiNeuralNetwork _ann = new();
    private readonly FuzzyTsunamiSystem _fuzzy = new();
    private readonly GeminiNlpService _nlp = new();

    public MainDashboardPage()
    {
        InitializeComponent();

        // Tampilkan operator yang lolos verifikasi wajah (skema bypass face-recog)
        string user = Preferences.Get("session_username", "-");
        string role = Preferences.Get("session_role", "-");
        LabelOperator.Text = $"✔ Operator terverifikasi: {user}  •  {role}";

        // Latih ANN dengan backpropagation pada dataset sintetis (sekali, di background)
        Task.Run(() => _ann.TrainOnSyntheticData());

        // Pulihkan status key
        LblKeyStatus.Text = AppConfig.HasGeminiKey ? "✔ API key tersimpan." : "Belum ada API key.";
    }

    private void OnSliderChanged(object sender, ValueChangedEventArgs e)
    {
        LblMag.Text = $"Magnitudo Gempa: {SliderMag.Value:F1} SR";
        LblDepth.Text = $"Kedalaman Gempa: {SliderDepth.Value:F0} km";
        LblDist.Text = $"Jarak Episentrum ke Pantai: {SliderDist.Value:F0} km";
        LblSea.Text = $"Kenaikan Muka Air Laut: {SliderSea.Value:F1} m";
    }

    private async void OnAnalyzeClicked(object sender, EventArgs e)
    {
        double mag = SliderMag.Value;
        double depth = SliderDepth.Value;
        double dist = SliderDist.Value;
        double sea = SliderSea.Value;

        // Tunggu ANN selesai dilatih bila masih berjalan
        int guard = 0;
        while (!_ann.IsTrained && guard++ < 100)
            await Task.Delay(50);

        // 1) ANN feedforward -> prediksi risiko
        double[] x = TsunamiNeuralNetwork.Normalize(mag, depth, dist, sea);
        double annRisk = _ann.Predict(x) * 100.0;
        LblAnn.Text = $"{annRisk:F0}%";
        LblAnn.TextColor = RiskColor(annRisk);

        // 2) Fuzzy logic -> kategori linguistik
        FuzzyResult fz = _fuzzy.Evaluate(mag, depth, sea);
        LblFuzzyCat.Text = fz.Category;
        LblFuzzyScore.Text = $"skor {fz.Score:F0}/100";
        var fuzzyColor = Color.FromArgb(fz.ColorHex);
        LblFuzzyCat.TextColor = fuzzyColor;
        FrameFuzzy.BorderColor = fuzzyColor;

        // 3) NLP (Gemini) -> penjelasan bahasa awam
        NlpLoading.IsVisible = true;
        NlpLoading.IsRunning = true;
        LblNlp.Text = "Sedang meminta penjelasan ke AI...";

        var input = new GeminiNlpService.NlpInput
        {
            Magnitude = mag,
            DepthKm = depth,
            DistanceKm = dist,
            SeaLevelM = sea,
            AnnRiskPercent = annRisk,
            FuzzyScore = fz.Score,
            FuzzyCategory = fz.Category,
            Operator = Preferences.Get("session_username", "-")
        };

        string explanation = await _nlp.ExplainAsync(input);

        NlpLoading.IsRunning = false;
        NlpLoading.IsVisible = false;
        LblNlp.Text = explanation;
    }

    private static Color RiskColor(double pct)
    {
        if (pct >= 75) return Color.FromArgb("#DC2626");
        if (pct >= 50) return Color.FromArgb("#EA580C");
        if (pct >= 25) return Color.FromArgb("#CA8A04");
        return Color.FromArgb("#16A34A");
    }

    private void OnToggleSettings(object sender, EventArgs e)
    {
        FrameSettings.IsVisible = !FrameSettings.IsVisible;
        if (FrameSettings.IsVisible && AppConfig.HasGeminiKey)
            EntryApiKey.Text = AppConfig.GeminiApiKey;
    }

    private async void OnSaveKey(object sender, EventArgs e)
    {
        string key = EntryApiKey.Text?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(key))
        {
            await DisplayAlert("Gagal", "API key tidak boleh kosong.", "OK");
            return;
        }
        AppConfig.GeminiApiKey = key;
        LblKeyStatus.Text = "✔ API key tersimpan.";
        await DisplayAlert("Tersimpan", "API key Gemini berhasil disimpan.", "OK");
    }

    private async void OnRefreshEarthquakeClicked(object sender, EventArgs e)
    {
        try
        {
            using var stream = await FileSystem.OpenAppPackageFileAsync("dummy_gempa.json");
            using var reader = new StreamReader(stream);
            var json = await reader.ReadToEndAsync();
            var resp = JsonSerializer.Deserialize<BmkgResponse>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (resp?.Infogempa?.gempa is { Count: > 0 } list)
            {
                var latest = list[0];
                LblEqLocation.Text = latest.Wilayah;
                LblEqTime.Text = latest.WaktuText;
                LblEqMag.Text = latest.MagnitudeText;
                LblEqDepth.Text = latest.Kedalaman;
                LblEqTsunami.Text = string.IsNullOrWhiteSpace(latest.Potensi) ? "Tidak berpotensi" : latest.Potensi;
                LblEqCoords.Text = $"{latest.Lintang}, {latest.Bujur}";

                CollRecentEarthquakes.ItemsSource = list;

                if (double.TryParse(latest.Lintang?.Replace(" LU", "").Replace(" LS", ""), NumberStyles.Any, CultureInfo.InvariantCulture, out double lat)
                    && double.TryParse(latest.Bujur?.Replace(" BT", "").Replace(" BB", ""), NumberStyles.Any, CultureInfo.InvariantCulture, out double lon))
                {
                    if (latest.Lintang?.Contains("LS") == true) lat = -lat;
                    LoadMap(lat, lon);
                }
            }
        }
        catch (Exception ex)
        {
            LblEqLocation.Text = $"Gagal memuat: {ex.Message}";
        }
    }

    private void LoadMap(double lat, double lon)
    {
        var html = $@"
<!DOCTYPE html><html><head>
<meta name='viewport' content='width=device-width,initial-scale=1'>
<link rel='stylesheet' href='https://unpkg.com/leaflet@1.9.4/dist/leaflet.css'/>
<script src='https://unpkg.com/leaflet@1.9.4/dist/leaflet.js'></script>
<style>html,body,#map{{height:100%;margin:0}}</style>
</head><body>
<div id='map'></div>
<script>
var m=L.map('map').setView([{lat.ToString(CultureInfo.InvariantCulture)},{lon.ToString(CultureInfo.InvariantCulture)}],6);
L.tileLayer('https://{{s}}.tile.openstreetmap.org/{{z}}/{{x}}/{{y}}.png').addTo(m);
L.marker([{lat.ToString(CultureInfo.InvariantCulture)},{lon.ToString(CultureInfo.InvariantCulture)}]).addTo(m).bindPopup('Episentrum').openPopup();
</script></body></html>";
        MapWebView.Source = new HtmlWebViewSource { Html = html };
    }

    private void OnRecentEarthquakeSelected(object sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is GempaData eq)
        {
            LblEqLocation.Text = eq.Wilayah;
            LblEqTime.Text = eq.WaktuText;
            LblEqMag.Text = eq.MagnitudeText;
            LblEqDepth.Text = eq.Kedalaman;
            LblEqTsunami.Text = string.IsNullOrWhiteSpace(eq.Potensi) ? "Tidak berpotensi" : eq.Potensi;
            LblEqCoords.Text = $"{eq.Lintang}, {eq.Bujur}";

            if (double.TryParse(eq.Lintang?.Replace(" LU", "").Replace(" LS", ""), NumberStyles.Any, CultureInfo.InvariantCulture, out double lat)
                && double.TryParse(eq.Bujur?.Replace(" BT", "").Replace(" BB", ""), NumberStyles.Any, CultureInfo.InvariantCulture, out double lon))
            {
                if (eq.Lintang?.Contains("LS") == true) lat = -lat;
                LoadMap(lat, lon);
            }
        }
    }

    private void OnLogout(object sender, EventArgs e)
    {
        Preferences.Remove("session_username");
        Preferences.Remove("session_role");
        Application.Current!.MainPage = new MainPage();
    }
}

