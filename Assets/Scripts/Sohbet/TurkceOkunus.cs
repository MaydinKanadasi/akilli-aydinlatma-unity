using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace AkilliAydinlatma
{
    // ElevenLabs çok dilli sesleri (Alice) Türkçe kelimeleri akıcı okur ama rakamları, sıra sayılarını
    // ("2. lamba"), ondalıkları ("0,62") ve birimleri ("km/s", "Wh") İngilizce ya da bozuk okuyabiliyor.
    // Bu sınıf yalnızca TTS'e giden metni Türkçe okunuşuna çevirir; ekrandaki yazı değişmez.
    // UnityEngine'e bağlı değildir; EditMode testleriyle doğrudan doğrulanır.
    public static class TurkceOkunus
    {
        static readonly CultureInfo Tr = new CultureInfo("tr-TR");

        static readonly string[] Birler = { "", "bir", "iki", "üç", "dört", "beş", "altı", "yedi", "sekiz", "dokuz" };
        static readonly string[] Onlar = { "", "on", "yirmi", "otuz", "kırk", "elli", "altmış", "yetmiş", "seksen", "doksan" };
        static readonly string[] Basamaklar = { "", "bin", "milyon", "milyar", "trilyon" };

        static readonly Regex RxCo2 = new Regex(@"\bCO[2₂]\b", RegexOptions.Compiled);
        static readonly Regex RxEsp32 = new Regex(@"\bESP32\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        static readonly Regex RxPwm = new Regex(@"\bPWM\b", RegexOptions.Compiled);

        // Saat: 22:00, 06:30
        static readonly Regex RxSaat = new Regex(@"(?<![\p{L}\d])(\d{1,2}):(\d{2})(?![\p{L}\d])", RegexOptions.Compiled);
        // Yüzde: %84,5, %100, %40'tan
        static readonly Regex RxYuzde = new Regex(@"%\s*(\d+(?:[.,]\d+)?)(?:'([a-zçğıöşü]+))?", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        // Aralık + km/s: "90–130 km/s" → "saatte doksan ile yüz otuz kilometre"
        static readonly Regex RxAralikKms = new Regex(@"(?<![\p{L}\d])(\d+)\s*[–-]\s*(\d+)\s*km/s\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        // Saatte X km/s (tekrar "saatte" demesin) ve X km/s
        static readonly Regex RxSaatteKms = new Regex(@"\b(saatte)\s+(\d+(?:[.,]\d+)?)\s*km/s\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        static readonly Regex RxKms = new Regex(@"(?<![\p{L}\d])(\d+(?:[.,]\d+)?)\s*km/s\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        // Aralık + birim: "3–4 sn", "10–20 m"
        static readonly Regex RxAralikBirim = new Regex(@"(?<![\p{L}\d])(\d+)\s*[–-]\s*(\d+)\s*(kWh|MWh|Wh|kW|W|sn|dk|kg|TL|m|x)(?![\p{L}\d])", RegexOptions.Compiled);
        // Aralık: 3–4, 90-130
        static readonly Regex RxAralik = new Regex(@"(?<![\p{L}\d])(\d+)\s*[–-]\s*(\d+)(?![\p{L}\d])", RegexOptions.Compiled);
        // Diğer birimler (büyük/küçük harf duyarlı)
        static readonly Regex RxBirim = new Regex(@"(?<![\p{L}\d])(\d+(?:[.,]\d+)?)\s*(kWh|MWh|Wh|kW|W|sn|dk|kg|TL|m|x)(?![\p{L}\d])", RegexOptions.Compiled);
        // Kesir / skor: 5/6
        static readonly Regex RxKesir = new Regex(@"(?<![\p{L}\d])(\d+)\s*/\s*(\d+)(?![\p{L}\d])", RegexOptions.Compiled);
        // Sıra sayısı: "2. lamba", "1. sıradasınız" (cümlenin sonundaki "5. Yeni cümle" değil: ardından küçük harf gelir)
        static readonly Regex RxSiraNokta = new Regex(@"(?<![\p{L}\d])(\d+)\.(?=\s+[a-zçğıöşü])", RegexOptions.Compiled);
        // Apostroflu sıra eki: "3'üncü", "4'üncü", "2'nci"
        static readonly Regex RxSiraEk = new Regex(@"(?<![\p{L}\d])(\d+)'(?:[ıiuü]?nc[ıiuü])(?![\p{L}\d])", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        // Binlik ayırıcı: "1.000", "12.500"
        static readonly Regex RxBinlik = new Regex(@"(?<![\p{L}\d])(\d{1,3}(?:\.\d{3})+)(?![\p{L}\d])", RegexOptions.Compiled);
        // Ondalık: "0,62", "4,00", "2.3" (1–2 hane)
        static readonly Regex RxOndalik = new Regex(@"(?<![\p{L}\d])(\d+)(?:,(\d+)|\.(\d{1,2}))(?:'([a-zçğıöşü]+))?(?![\p{L}\d])", RegexOptions.Compiled);
        // Kalan tam sayılar (isteğe bağlı apostroflu ekle: "50'ye")
        static readonly Regex RxTamSayi = new Regex(@"(?<![\p{L}\d])(\d+)(?:'([a-zçğıöşü]+))?(?![\p{L}\d])", RegexOptions.Compiled);

        public static string Cevir(string metin)
        {
            if (string.IsNullOrWhiteSpace(metin)) return metin ?? "";

            string s = metin.Trim();

            s = RxCo2.Replace(s, "karbondioksit");
            s = RxEsp32.Replace(s, "e se pe otuz iki");
            s = RxPwm.Replace(s, "pe ve me");

            s = RxSaat.Replace(s, m =>
            {
                if (!int.TryParse(m.Groups[1].Value, out int saat) || !int.TryParse(m.Groups[2].Value, out int dk)
                    || saat > 23 || dk > 59) return m.Value;
                string parca = dk == 0 ? $"{SayiYaziya(saat)} sıfır sıfır" : $"{SayiYaziya(saat)} {SayiYaziya(dk)}";
                return CumleBasi(s, m.Index, parca);
            });

            s = RxYuzde.Replace(s, m =>
            {
                string sayi = SayiVeyaOndalik(m.Groups[1].Value);
                string ek = m.Groups[2].Value;
                return CumleBasi(s, m.Index, "yüzde " + sayi + ek);
            });

            s = RxAralikKms.Replace(s, m =>
                CumleBasi(s, m.Index, $"saatte {SayiMetniYaziya(m.Groups[1].Value)} ile {SayiMetniYaziya(m.Groups[2].Value)} kilometre"));

            s = RxSaatteKms.Replace(s, m =>
                $"{m.Groups[1].Value} {SayiVeyaOndalik(m.Groups[2].Value)} kilometre");

            s = RxKms.Replace(s, m =>
                CumleBasi(s, m.Index, $"saatte {SayiVeyaOndalik(m.Groups[1].Value)} kilometre"));

            s = RxAralikBirim.Replace(s, m =>
                CumleBasi(s, m.Index, $"{SayiMetniYaziya(m.Groups[1].Value)} ile {SayiMetniYaziya(m.Groups[2].Value)} {BirimAdi(m.Groups[3].Value)}"));

            s = RxAralik.Replace(s, m =>
                CumleBasi(s, m.Index, $"{SayiMetniYaziya(m.Groups[1].Value)} ile {SayiMetniYaziya(m.Groups[2].Value)}"));

            s = RxBirim.Replace(s, m =>
                CumleBasi(s, m.Index, $"{SayiVeyaOndalik(m.Groups[1].Value)} {BirimAdi(m.Groups[2].Value)}"));

            s = RxKesir.Replace(s, m =>
                CumleBasi(s, m.Index, $"{SayiMetniYaziya(m.Groups[1].Value)} bölü {SayiMetniYaziya(m.Groups[2].Value)}"));

            s = RxSiraNokta.Replace(s, m =>
                long.TryParse(m.Groups[1].Value, out long n)
                    ? CumleBasi(s, m.Index, SiraSayisiYaziya(n))
                    : m.Value);

            s = RxSiraEk.Replace(s, m =>
                long.TryParse(m.Groups[1].Value, out long n)
                    ? CumleBasi(s, m.Index, SiraSayisiYaziya(n))
                    : m.Value);

            s = RxBinlik.Replace(s, m =>
                CumleBasi(s, m.Index, SayiMetniYaziya(m.Groups[1].Value.Replace(".", ""))));

            s = RxOndalik.Replace(s, m =>
            {
                string kesir = m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value;
                string ek = m.Groups[4].Value;
                return CumleBasi(s, m.Index, OndalikYaziya(m.Groups[1].Value, kesir) + ek);
            });

            s = RxTamSayi.Replace(s, m =>
                CumleBasi(s, m.Index, SayiMetniYaziya(m.Groups[1].Value) + m.Groups[2].Value));

            return s;
        }

        // Cümle başındaysa ilk harfi Türkçe kurallarıyla büyütür ("ikinci" → "İkinci")
        static string CumleBasi(string metin, int indeks, string yazi)
        {
            if (string.IsNullOrEmpty(yazi)) return yazi;
            bool basta = indeks == 0;
            if (!basta)
            {
                int i = indeks - 1;
                while (i >= 0 && char.IsWhiteSpace(metin[i])) i--;
                basta = i < 0 || metin[i] == '.' || metin[i] == '!' || metin[i] == '?';
            }
            return basta ? char.ToUpper(yazi[0], Tr) + yazi.Substring(1) : yazi;
        }

        static string BirimAdi(string b) => b switch
        {
            "kWh" => "kilovatsaat",
            "MWh" => "megavatsaat",
            "Wh" => "vatsaat",
            "kW" => "kilovat",
            "W" => "vat",
            "sn" => "saniye",
            "dk" => "dakika",
            "kg" => "kilogram",
            "TL" => "lira",
            "m" => "metre",
            "x" => "kat",
            _ => b,
        };

        static string SayiVeyaOndalik(string s)
        {
            int v = s.IndexOfAny(new[] { ',', '.' });
            return v >= 0 ? OndalikYaziya(s.Substring(0, v), s.Substring(v + 1)) : SayiMetniYaziya(s);
        }

        static string SayiMetniYaziya(string s) =>
            long.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out long n) ? SayiYaziya(n) : s;

        public static string OndalikYaziya(string tam, string kesir)
        {
            string tamYazi = SayiMetniYaziya(tam);
            string temizKesir = kesir.TrimEnd('0');
            if (temizKesir.Length == 0) return tamYazi; // "4,00" → "dört"

            var sb = new StringBuilder(tamYazi);
            sb.Append(" virgül ");
            int sifir = 0;
            while (sifir < temizKesir.Length && temizKesir[sifir] == '0')
            {
                sb.Append("sıfır ");
                sifir++;
            }
            sb.Append(SayiMetniYaziya(temizKesir.Substring(sifir)));
            return sb.ToString();
        }

        public static string SayiYaziya(long n)
        {
            if (n == 0) return "sıfır";
            if (n < 0) return "eksi " + SayiYaziya(-n);

            var sb = new StringBuilder();
            int basamak = 0;
            while (n > 0 && basamak < Basamaklar.Length)
            {
                int grup = (int)(n % 1000);
                if (grup > 0)
                {
                    string parca = (basamak == 1 && grup == 1)
                        ? "bin" // "bir bin" değil "bin"
                        : UcHane(grup) + (basamak > 0 ? " " + Basamaklar[basamak] : "");
                    if (sb.Length > 0) sb.Insert(0, parca + " ");
                    else sb.Append(parca);
                }
                n /= 1000;
                basamak++;
            }
            return sb.ToString();
        }

        static string UcHane(int n)
        {
            var sb = new StringBuilder();
            int yuz = n / 100, on = n / 10 % 10, bir = n % 10;
            if (yuz > 0) sb.Append(yuz == 1 ? "yüz" : Birler[yuz] + " yüz");
            if (on > 0) { if (sb.Length > 0) sb.Append(' '); sb.Append(Onlar[on]); }
            if (bir > 0) { if (sb.Length > 0) sb.Append(' '); sb.Append(Birler[bir]); }
            return sb.ToString();
        }

        // Türkçe sıra sayısı: 1 → "birinci", 2 → "ikinci", 4 → "dördüncü", 20 → "yirminci", 100 → "yüzüncü"
        public static string SiraSayisiYaziya(long n)
        {
            string yazi = SayiYaziya(n);
            int sonBosluk = yazi.LastIndexOf(' ');
            string on = sonBosluk >= 0 ? yazi.Substring(0, sonBosluk + 1) : "";
            string son = sonBosluk >= 0 ? yazi.Substring(sonBosluk + 1) : yazi;
            string ekli = son switch
            {
                "sıfır" => "sıfırıncı",
                "bir" => "birinci",
                "iki" => "ikinci",
                "üç" => "üçüncü",
                "dört" => "dördüncü",
                "beş" => "beşinci",
                "altı" => "altıncı",
                "yedi" => "yedinci",
                "sekiz" => "sekizinci",
                "dokuz" => "dokuzuncu",
                "on" => "onuncu",
                "yirmi" => "yirminci",
                "otuz" => "otuzuncu",
                "kırk" => "kırkıncı",
                "elli" => "ellinci",
                "altmış" => "altmışıncı",
                "yetmiş" => "yetmişinci",
                "seksen" => "sekseninci",
                "doksan" => "doksanıncı",
                "yüz" => "yüzüncü",
                "bin" => "bininci",
                "milyon" => "milyonuncu",
                "milyar" => "milyarıncı",
                "trilyon" => "trilyonuncu",
                _ => son + "inci",
            };
            return on + ekli;
        }
    }
}
