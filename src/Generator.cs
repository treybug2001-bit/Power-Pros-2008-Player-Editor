// The whole way from a season to a finished roster: players, numbers, ratings, looks, teams.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PlayerEditor
{
    public static class Generator
    {
        /// <summary>Everything downloaded goes here and can be deleted at any time.</summary>
        public static string Cache = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "PowerProsRosters");

        public static League Make(Web web, int year, bool photos, Action<string, double> tell)
        {
            var l = League.Load(web, year, tell); tell("Working out ratings", .46); Ratings.Rate(l); if (photos) Faces(web, l, tell); tell("Filling the teams", .99); Teams.Arrange(l); foreach (var p in l.Everyone) p.P = new Player(p.P.F); return l;
        }

        static void Faces(Web web, League l, Action<string, double> tell)
        {
            var who = l.Everyone.ToArray(); int done = 0, bad = 0; object gate = new object();
            web.All(who.Select(p => (Action)(() =>
            {
                try
                {
                    string key = Picks.Key(p.P, l.Year); if (p.PhotoUrl == null) p.PhotoUrl = l.Portrait(p); if (p.PhotoUrl != null) p.Look = Read(web, p, key);
                    if (p.PhotoUrl != null && p.PhotoUrl.Contains("/people/") && (p.Look == null || !p.Look.Found)) { string other = l.Portrait(p); if (other != null) { p.PhotoUrl = other; p.Look = Read(web, p, key); } }
                    if (p.Look != null && p.Look.Found) Wear(p.P.F, p.Look); var own = Picks.Get(key); if (own != null) Picks.Wear(p.P.F, own.Shape, own.Light);
                }
                catch (WebProblem) { lock (gate) if (++bad > 60) throw; }
                lock (gate) if (++done % 5 == 0 || done == who.Length) tell("Looking at portraits: " + done + " of " + who.Length, .46 + .53 * done / who.Length);
            })), 8);
            foreach (var p in who) p.P = new Player(p.P.F);
        }

        static string Key(Pro p) { if (p.PhotoUrl.Contains("/people/")) return "mlb" + p.Id; string n = p.PhotoUrl.Substring(p.PhotoUrl.LastIndexOf('/') + 1); int dot = n.IndexOf('.'); return new string((dot > 0 ? n.Substring(0, dot) : n).Where(char.IsLetterOrDigit).ToArray()); }
        static string Thumb(Web web, Pro p) { return System.IO.Path.Combine(web.Folder, "faces", Key(p) + ".jpg"); }
        /// <summary>What was seen is kept, with a small picture of the face and one of the eyes; the portrait itself is not.</summary>
        static Look Read(Web web, Pro p, string who)
        {
            string note = System.IO.Path.Combine(web.Folder, "faces", Key(p) + ".look5"); var had = (DateTime.UtcNow - File.GetLastWriteTimeUtc(note)).TotalDays < 60 ? Note(note) : null; if (had != null && (!had.Found || File.Exists(EyesFile(web, who)) && (had.ShapeSure > 0 || !Lids.Ready))) return had;
            string file = System.IO.Path.Combine("faces", Key(p) + ".part"); byte[] b = web.Bytes(p.PhotoUrl, file, 0); Portrait t; Look k; try { t = Portrait.Load(b); k = Looks.Read(t, p.PhotoUrl.Contains("/people/")); } catch (Exception e) { if (e is OperationCanceledException) throw; return null; } finally { try { File.Delete(System.IO.Path.Combine(web.Folder, file)); } catch (IOException) { } }
            var c = CultureInfo.InvariantCulture; string text = string.Join(" ", new object[] { k.Found ? 1 : 0, k.Tone, k.FacialHair, k.BeardColor, k.Hair, k.HairColor, k.LightEyes ? 1 : 0, k.Shape, k.ShapeSure.ToString("0.000", c), k.ColorSure.ToString("0.000", c), k.Unsure });
            if (k.Found) { Small(b, t, Thumb(web, p)); Directory.CreateDirectory(System.IO.Path.Combine(web.Folder, "eyes")); double w = .8 * t.FW, h = w / 2.4; Crop(b, t, t.X + .1 * t.FW, t.Y + .335 * t.FH - h / 2, w, h, 0, EyesFile(web, who)); File.WriteAllText(System.IO.Path.ChangeExtension(EyesFile(web, who), ".txt"), text); } File.WriteAllText(note, text); return k;
        }
        static Look Note(string file)
        {
            try { var c = CultureInfo.InvariantCulture; if (!File.Exists(file)) return null; var a = File.ReadAllText(file).Split(' ').Select(x => double.Parse(x, c)).ToArray(); return a.Length != 11 ? null : new Look { Found = a[0] == 1, Tone = (int)a[1], FacialHair = (int)a[2], BeardColor = (int)a[3], Hair = (int)a[4], HairColor = (int)a[5], LightEyes = a[6] == 1, Shape = (int)a[7], ShapeSure = a[8], ColorSure = a[9], Unsure = (int)a[10] }; } catch (FormatException) { return null; } catch (IOException) { return null; }
        }
        static string EyesFile(Web web, string who) { return System.IO.Path.Combine(web.Folder, "eyes", who + ".jpg"); }
        /// <summary>What an earlier look at this player's portrait found, whichever roster that was for.</summary>
        public static Look Remembered(Web web, string who) { return File.Exists(EyesFile(web, who)) ? Note(System.IO.Path.ChangeExtension(EyesFile(web, who), ".txt")) : null; }
        public static BitmapSource Eyes(Web web, string who) { return Open(EyesFile(web, who)); }
        static void Small(byte[] file, Portrait t, string to) { double side = Math.Min(Math.Min(t.W, t.H), t.FH * 1.75); Crop(file, t, t.X + t.FW / 2 - side / 2, t.Y + t.FH * .42 - side / 2, side, side, 96, to); }
        /// <summary>A part of the portrait as a file of its own; "wide" is its width there, or 0 for as it is.</summary>
        static void Crop(byte[] file, Portrait t, double left, double top, double w0, double h0, int wide, string to)
        {
            BitmapSource s; using (var m = new MemoryStream(file)) s = System.Windows.Media.Imaging.BitmapFrame.Create(m, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); int across = Math.Min(t.W, (int)w0), down = Math.Min(t.H, (int)h0), x = (int)Math.Max(0, Math.Min(t.W - across, left)), y = (int)Math.Max(0, Math.Min(t.H - down, top));
            BitmapSource small = new FormatConvertedBitmap(new CroppedBitmap(s, new System.Windows.Int32Rect(x, y, across, down)), PixelFormats.Pbgra32, null, 0); if (wide > 0) small = new TransformedBitmap(small, new ScaleTransform(wide / (double)across, wide / (double)across)); int w = small.PixelWidth, h = small.PixelHeight; var px = new byte[w * h * 4]; small.CopyPixels(px, w * 4, 0);
            for (int i = 0; i < px.Length; i += 4) { int back = 255 - px[i + 3]; px[i] = (byte)Math.Min(255, px[i] + back * 238 / 255); px[i + 1] = (byte)Math.Min(255, px[i + 1] + back * 234 / 255); px[i + 2] = (byte)Math.Min(255, px[i + 2] + back * 230 / 255); }
            var e = new JpegBitmapEncoder { QualityLevel = 85 }; e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, px, w * 4))); using (var f = File.Create(to)) e.Save(f);
        }
        static BitmapSource Open(string file) { if (!File.Exists(file)) return null; try { using (var m = new MemoryStream(File.ReadAllBytes(file))) return System.Windows.Media.Imaging.BitmapFrame.Create(m, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); } catch (Exception) { return null; } }
        public static BitmapSource Picture(Web web, Pro p)
        {
            return p.PhotoUrl == null ? null : Open(Thumb(web, p));
        }

        /// <summary>Puts the looks on the player.</summary>
        public static void Wear(byte[] f, Look k) { f[0x57] = (byte)(k.LightEyes ? k.Tone : k.Tone + 6); f[0xCF] = (byte)k.Hair; f[0xD0] = (byte)k.HairColor; f[0xD1] = (byte)k.FacialHair; f[0xD2] = (byte)k.BeardColor; if (Shapes.Plain(f)) f[0xDA] = (byte)k.Shape; }
    }
}
