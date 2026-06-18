using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace FIRE.Services
{
    /// <summary>
    /// Layanan NLP berbasis Google Gemini API.
    ///
    /// Tugasnya: menerima hasil numerik dari ANN dan Fuzzy lalu meminta model bahasa
    /// menjelaskannya dalam Bahasa Indonesia yang mudah dimengerti orang awam,
    /// lengkap dengan rekomendasi tindakan/evakuasi.
    ///
    /// Ini adalah API NLP sungguhan (REST call), bukan template lokal.
    /// </summary>
    public class GeminiNlpService
    {
        private static readonly HttpClient _http = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(40)
        };

        public class NlpInput
        {
            public double Magnitude { get; set; }
            public double DepthKm { get; set; }
            public double DistanceKm { get; set; }
            public double SeaLevelM { get; set; }
            public double AnnRiskPercent { get; set; }   // 0..100
            public double FuzzyScore { get; set; }        // 0..100
            public string FuzzyCategory { get; set; } = "";
            public string Operator { get; set; } = "";
        }

        /// <summary>Membangun prompt instruksi untuk model.</summary>
        private static string BuildPrompt(NlpInput d)
        {
            return
$@"Anda adalah asisten ahli kebencanaan BMKG. Jelaskan hasil analisis sistem
monitoring tsunami berikut kepada masyarakat awam dengan bahasa yang TENANG,
JELAS, dan TIDAK menimbulkan kepanikan berlebihan.

DATA SENSOR:
- Magnitudo gempa       : {d.Magnitude:F1} SR
- Kedalaman gempa       : {d.DepthKm:F0} km
- Jarak episentrum-pantai: {d.DistanceKm:F0} km
- Kenaikan muka air laut : {d.SeaLevelM:F2} m

HASIL ANALISIS AI:
- Prediksi Jaringan Saraf Tiruan (ANN): risiko {d.AnnRiskPercent:F0}%
- Klasifikasi Fuzzy Logic             : {d.FuzzyCategory} (skor {d.FuzzyScore:F0}/100)

Tuliskan jawaban TERSTRUKTUR dengan format:
1. *Kesimpulan singkat* (1 kalimat, apa status ancamannya).
2. *Penjelasan sederhana* (mengapa statusnya demikian, analogi mudah, maksimal 3 kalimat).
3. *Rekomendasi tindakan* untuk warga (poin-poin, jelas dan langsung bisa dilakukan).
Gunakan Bahasa Indonesia. Jangan memakai istilah teknis tanpa penjelasan.";
        }

        public async Task<string> ExplainAsync(NlpInput data)
        {
            if (!AppConfig.HasGeminiKey)
                return "⚠️ API key Gemini belum diisi. Buka panel 'Pengaturan API' di bawah, tempel key Anda, lalu coba lagi.";

            string url = $"https://generativelanguage.googleapis.com/v1beta/models/{AppConfig.GeminiModel}:generateContent?key={AppConfig.GeminiApiKey}";

            var payload = new
            {
                contents = new[]
                {
                    new { role = "user", parts = new[] { new { text = BuildPrompt(data) } } }
                },
                generationConfig = new { temperature = 0.4, maxOutputTokens = 800 }
            };

            try
            {
                string json = JsonSerializer.Serialize(payload);
                using var content = new StringContent(json, Encoding.UTF8, "application/json");
                using var resp = await _http.PostAsync(url, content);
                string body = await resp.Content.ReadAsStringAsync();

                if (!resp.IsSuccessStatusCode)
                    return $"❌ Gagal memanggil Gemini (HTTP {(int)resp.StatusCode}).\n{ExtractError(body)}";

                return ExtractText(body) ?? "Model tidak mengembalikan teks. Coba lagi.";
            }
            catch (Exception ex)
            {
                return $"❌ Error koneksi NLP: {ex.Message}";
            }
        }

        // Mengambil teks jawaban dari struktur JSON Gemini.
        private static string? ExtractText(string body)
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("candidates", out var candidates) &&
                candidates.GetArrayLength() > 0)
            {
                var first = candidates[0];
                if (first.TryGetProperty("content", out var c) &&
                    c.TryGetProperty("parts", out var parts) &&
                    parts.GetArrayLength() > 0 &&
                    parts[0].TryGetProperty("text", out var t))
                {
                    return t.GetString();
                }
            }
            return null;
        }

        private static string ExtractError(string body)
        {
            try
            {
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("error", out var err) &&
                    err.TryGetProperty("message", out var msg))
                    return msg.GetString() ?? body;
            }
            catch { }
            return body.Length > 300 ? body[..300] : body;
        }
    }
}
