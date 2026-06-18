using System;
using System.Collections.Generic;

namespace FIRE.Services
{
    public class FuzzyResult
    {
        public double Score { get; set; }          // 0..100 tingkat ancaman hasil defuzzifikasi
        public string Category { get; set; } = "";  // Aman / Waspada / Siaga / Awas
        public string ColorHex { get; set; } = "#10B981";
        // Derajat keanggotaan input (untuk ditampilkan / dijelaskan ke awam)
        public Dictionary<string, double> Memberships { get; set; } = new();
    }

    /// <summary>
    /// Sistem Inferensi Fuzzy (Mamdani) untuk klasifikasi ancaman tsunami.
    ///
    /// Variabel input:
    ///   - Magnitudo gempa  : { Rendah, Sedang, Tinggi }
    ///   - Kedalaman gempa  : { Dangkal, Menengah, Dalam }
    ///   - Muka air laut    : { Kecil, Sedang, Besar }
    /// Variabel output (ancaman 0..100):
    ///   - { Aman(10), Waspada(40), Siaga(65), Awas(90) }  -> singleton (Sugeno-like centroid)
    ///
    /// Tahap: Fuzzifikasi -> Evaluasi Rule (AND = min) -> Defuzzifikasi (rata-rata terbobot).
    /// </summary>
    public class FuzzyTsunamiSystem
    {
        // ---------- Fungsi keanggotaan segitiga / bahu ----------
        private static double Trapezoid(double x, double a, double b, double c, double d)
        {
            if (x <= a || x >= d) return 0;
            if (x >= b && x <= c) return 1;
            if (x < b) return (x - a) / (b - a);
            return (d - x) / (d - c);
        }

        // ----- Magnitudo (SR) -----
        private static double MagRendah(double m) => Trapezoid(m, -1, 0, 5.0, 6.0);
        private static double MagSedang(double m) => Trapezoid(m, 5.5, 6.5, 7.0, 7.5);
        private static double MagTinggi(double m) => Trapezoid(m, 7.0, 8.0, 12, 13);

        // ----- Kedalaman (km) -----
        private static double DepDangkal(double d) => Trapezoid(d, -1, 0, 30, 70);
        private static double DepMenengah(double d) => Trapezoid(d, 50, 100, 200, 300);
        private static double DepDalam(double d) => Trapezoid(d, 250, 400, 800, 900);

        // ----- Muka air laut (m) -----
        private static double SeaKecil(double s) => Trapezoid(s, -1, 0, 0.3, 0.6);
        private static double SeaSedang(double s) => Trapezoid(s, 0.4, 0.8, 1.2, 1.8);
        private static double SeaBesar(double s) => Trapezoid(s, 1.5, 2.5, 10, 11);

        // Nilai output singleton untuk tiap kategori (titik centroid)
        private const double OUT_AMAN = 10;
        private const double OUT_WASPADA = 40;
        private const double OUT_SIAGA = 65;
        private const double OUT_AWAS = 90;

        public FuzzyResult Evaluate(double magnitude, double depthKm, double seaLevelM)
        {
            // 1) FUZZIFIKASI
            double mLow = MagRendah(magnitude), mMid = MagSedang(magnitude), mHigh = MagTinggi(magnitude);
            double dShallow = DepDangkal(depthKm), dMid = DepMenengah(depthKm), dDeep = DepDalam(depthKm);
            double sLow = SeaKecil(seaLevelM), sMid = SeaSedang(seaLevelM), sBig = SeaBesar(seaLevelM);

            // Akumulator kekuatan rule per kategori output
            double awas = 0, siaga = 0, waspada = 0, aman = 0;
            void Fire(ref double cat, double strength) { if (strength > cat) cat = strength; } // agregasi MAX

            double Min(params double[] v) { double r = 1; foreach (var x in v) r = Math.Min(r, x); return r; }

            // 2) RULE BASE (pengetahuan kebencanaan BMKG, disederhanakan)
            // -- AWAS --
            Fire(ref awas, Min(mHigh, dShallow));            // gempa besar + dangkal
            Fire(ref awas, Min(mHigh, sBig));                // gempa besar + muka air naik besar
            Fire(ref awas, Min(mMid, dShallow, sBig));       // sedang + dangkal + air besar
            // -- SIAGA --
            Fire(ref siaga, Min(mHigh, dMid));               // besar tapi agak dalam
            Fire(ref siaga, Min(mMid, dShallow));            // sedang + dangkal
            Fire(ref siaga, Min(mMid, sMid));                // sedang + air sedang
            // -- WASPADA --
            Fire(ref waspada, Min(mMid, dDeep));             // sedang tapi dalam
            Fire(ref waspada, Min(mLow, sMid));              // kecil tapi air agak naik
            Fire(ref waspada, Min(mLow, dShallow));          // kecil + dangkal
            // -- AMAN --
            Fire(ref aman, Min(mLow, dDeep));                // kecil + dalam
            Fire(ref aman, Min(mLow, sLow));                 // kecil + air tenang
            Fire(ref aman, dDeep * 0.5);                     // sangat dalam cenderung aman

            // 3) DEFUZZIFIKASI (weighted average / centroid singleton)
            double numerator = awas * OUT_AWAS + siaga * OUT_SIAGA + waspada * OUT_WASPADA + aman * OUT_AMAN;
            double denominator = awas + siaga + waspada + aman;
            double score = denominator > 0 ? numerator / denominator : OUT_AMAN;

            var result = new FuzzyResult
            {
                Score = Math.Round(score, 1),
                Memberships = new Dictionary<string, double>
                {
                    ["Magnitudo Tinggi"] = Math.Round(mHigh, 2),
                    ["Magnitudo Sedang"] = Math.Round(mMid, 2),
                    ["Kedalaman Dangkal"] = Math.Round(dShallow, 2),
                    ["Muka Air Besar"] = Math.Round(sBig, 2),
                    ["Rule AWAS"] = Math.Round(awas, 2),
                    ["Rule SIAGA"] = Math.Round(siaga, 2),
                    ["Rule WASPADA"] = Math.Round(waspada, 2),
                    ["Rule AMAN"] = Math.Round(aman, 2),
                }
            };

            (result.Category, result.ColorHex) = Classify(score);
            return result;
        }

        public static (string, string) Classify(double score)
        {
            if (score >= 77) return ("AWAS", "#DC2626");     // merah
            if (score >= 52) return ("SIAGA", "#EA580C");    // oranye
            if (score >= 27) return ("WASPADA", "#CA8A04");  // kuning
            return ("AMAN", "#16A34A");                      // hijau
        }
    }
}
