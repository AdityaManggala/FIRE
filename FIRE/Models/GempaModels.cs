using System.Collections.Generic;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Controls;

namespace FIRE.Models
{
    public class BmkgResponse
    {
        public InfogempaData Infogempa { get; set; } = new();
    }

    public class InfogempaData
    {
        public List<GempaData> gempa { get; set; } = new();
    }

    public class GempaData
    {
        public string Tanggal { get; set; } = string.Empty;
        public string Jam { get; set; } = string.Empty;
        public string DateTime { get; set; } = string.Empty;
        public string Coordinates { get; set; } = string.Empty;
        public string Lintang { get; set; } = string.Empty;
        public string Bujur { get; set; } = string.Empty;
        public string Magnitude { get; set; } = string.Empty;
        public string Kedalaman { get; set; } = string.Empty;
        public string Wilayah { get; set; } = string.Empty;
        public string Potensi { get; set; } = string.Empty;
        public string Dirasakan { get; set; } = string.Empty;
        public string Shakemap { get; set; } = string.Empty;
        public double JarakPantai { get; set; }
        public double KenaikanAirLaut { get; set; }

        // Properti binding untuk antarmuka
        public string MagnitudeText => $"{Magnitude} SR";
        public string KedalamanText => $"{Kedalaman}";
        public string WaktuText => $"{Tanggal} · {Jam}";

        public Color MagnitudeColor
        {
            get
            {
                if (double.TryParse(Magnitude, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double mag))
                {
                    if (mag >= 7.0) return Color.FromArgb("#EF4444"); // Merah
                    if (mag >= 6.0) return Color.FromArgb("#F97316"); // Oranye
                    return Color.FromArgb("#EAB308"); // Kuning
                }
                return Color.FromArgb("#38BDF8");
            }
        }
    }
}