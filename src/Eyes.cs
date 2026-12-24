// The game's eye shapes: which one a portrait asks for, how they look in the game, and which ones you picked yourself.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PlayerEditor
{
    public static class Shapes
    {
        /// <summary>The faces that are only a pair of eyes, in the game's order; everything below is the face of a real player of 2008.</summary>
        public const int First = 189, Last = 206;
        public static bool Plain(byte[] f) { return f[0xD8] == 0 && f[0xD9] == 0 && f[0xDA] >= First && f[0xDA] <= Last; }

        // Today's portraits, then MLB's older studio portraits: how much a smile narrows the eyes and a tilted head slants them, and where one shape ends and the next begins.
        // Every limit is set so that each trait comes up about as often as the game's makers gave it to the players of 2008.
        class Limits { public double Smile, SmileAt, Nod, NodAt, Down, Up, Thin, Half, Oval, Fold; }
        static readonly Limits[] Ends = { new Limits { Smile = .661, SmileAt = .412, Nod = 65.3, NodAt = .233, Down = 2.64, Up = 8.91, Thin = .617, Half = .656, Oval = .725, Fold = .148 }, new Limits { Smile = .649, SmileAt = .396, Nod = 63.4, NodAt = .239, Down = 2.55, Up = 9.14, Thin = .637, Half = .682, Oval = .758, Fold = .218 } };
        const double TiltNoise = 1.56, FoldNoise = .059, OpenNoise = .067;   // how far a second photo of the same player is off, measured on 102 players
        static double Likely(double z) { z = Math.Abs(z); double t = 1 / (1 + .2316419 * z); return 1 - .3989423 * Math.Exp(-z * z / 2) * t * (.3193815 + t * (-.3565638 + t * (1.781478 + t * (-1.821256 + t * 1.330274)))); }

        /// <summary>The caricatures (Intense, Pencil Thin, Dot, Thin) are never chosen here: a wrong one would stand out too much. They can be picked by hand.</summary>
        public static void Choose(Gaze g, bool studio, Look r)
        {
            r.Shape = First; r.ShapeSure = 0; r.Unsure = 7; if (g == null) return; var c = Ends[studio ? 1 : 0]; Func<Func<Eye, double>, double> both = f => (f(g.Left) + f(g.Right)) / 2;
            double open = both(e => e.Open / e.Iris) + c.Smile * (g.Smile - c.SmileAt), tilt = both(e => e.Tilt) - c.Nod * (g.Nod - c.NodAt), fold = Math.Min(g.Left.Crease, g.Right.Crease), high = both(e => e.Fold); bool down = tilt < c.Down;
            if (open < c.Thin) r.Shape = down ? 196 : 192;                                                                    // Semi-Circle (Downturn), Thin Oval
            else if (fold > c.Fold) r.Shape = high > .24 ? (down ? 198 : 197) : down ? (open < c.Oval ? 201 : 200) : 199;     // with eyelids, with a wrinkle
            else if (down) r.Shape = open < c.Oval ? 196 : 191; else if (tilt > c.Up) r.Shape = 194; else r.Shape = open < c.Half ? 195 : open < c.Oval ? 190 : 189;
            double a = Likely((tilt - c.Down) / TiltNoise) * (down ? 1 : Likely((tilt - c.Up) / TiltNoise)), b = Likely((fold - c.Fold) / FoldNoise), o = Likely((open - c.Oval) / OpenNoise);
            bool odd = Math.Abs(g.Left.Tilt - g.Right.Tilt) > 6 || Math.Abs(g.Left.Crease - g.Right.Crease) > .16;   // glasses, hair or a shadow over one eye
            r.ShapeSure = a * b * o * (odd ? .7 : 1); r.Unsure = (a < .75 ? 1 : 0) | (b < .75 ? 2 : 0) | (o < .65 ? 4 : 0);
        }

        /// <summary>Where the installed game keeps its pictures: "Data" next to its folder, unless its settings say otherwise.</summary>
        public static string GameData(string userData)
        {
            string root = null; try { foreach (string l in File.ReadAllLines(System.IO.Path.Combine(userData, "Config.toml"))) { string t = l.Trim(); if (t.StartsWith("dvd_root") && t.Contains("=")) { root = t.Substring(t.IndexOf('=') + 1).Trim(); root = root.StartsWith("\"") ? root.Trim('"').Replace(@"\\", @"\") : root.Trim('\''); break; } } } catch (IOException) { } catch (UnauthorizedAccessException) { }
            try { foreach (string r in new[] { root, System.IO.Path.Combine(userData, @"..\..\Data") }) if (!string.IsNullOrEmpty(r)) { string f = System.IO.Path.Combine(r, @"files\project.bin"); if (File.Exists(f)) return f; } } catch (ArgumentException) { } return null;
        }
        /// <summary>The eyes as the game draws them, light and brown, for each shape. Read from the installed game; null when they are not where they should be.</summary>
        public static Dictionary<int, BitmapSource[]> Pictures(string file)
        {
            if (file == null) return null; try
            {
                var r = new Dictionary<int, BitmapSource[]>(); using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) for (int s = First; s <= Last; s++)
                {
                    var b = new byte[0xA60]; f.Position = 0xA572000L + 0x5800L * (190 + 2 * (s - First)); for (int n = 0, got; n < b.Length; n += got) if ((got = f.Read(b, n, b.Length - n)) == 0) return null;   // two of each: dark eyebrows, then light ones
                    if (Encoding.ASCII.GetString(b, 0, 7) != "PACKWII" || b[0x21] != 32 || b[0x23] != 64 || b[0x27] != 9) return null; r[s] = new[] { Picture(b, false), Picture(b, true) };
                }
                return r;
            }
            catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; }
        }
        static BitmapSource Picture(byte[] b, bool brown)
        {
            const int w = 64, h = 32; var px = new byte[w * h * 4]; int d = 0x260; for (int y = 0; y < h; y += 4) for (int x = 0; x < w; x += 8) for (int j = 0; j < 4; j++) for (int i = 0; i < 8; i++)
            {
                int k = 0x60 + 2 * b[d++], v = b[k] << 8 | b[k + 1], q = 4 * ((y + j) * w + x + i); int red, green, blue; if ((v & 0x8000) != 0) { red = (v >> 10 & 31) * 255 / 31; green = (v >> 5 & 31) * 255 / 31; blue = (v & 31) * 255 / 31; } else { red = (v >> 8 & 15) * 17; green = (v >> 4 & 15) * 17; blue = (v & 15) * 17; }
                if (brown && blue > red + 24) { int t = blue; blue = red / 2; green = t * 45 / 100; red = t * 70 / 100; }   // the game's files have them blue
                px[q] = (byte)blue; px[q + 1] = (byte)green; px[q + 2] = (byte)red; px[q + 3] = 255;
            }
            var s = new CroppedBitmap(BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, px, w * 4), new Int32Rect(4, 2, 56, 23)); s.Freeze(); return s;
        }
    }

    /// <summary>The eyes you settled yourself. They are kept in a file next to the program and used in every roster it makes.</summary>
    public static class Picks
    {
        public class Pick { public int Shape; public bool Light; public string Name; }
        public static string Path = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "eye-picks.txt"); static Dictionary<string, Pick> all; static readonly object gate = new object();
        /// <summary>Name and birthday: the same in every season and in a saved roster.</summary>
        public static string Key(Player p, int year) { var f = p.F; return League.Plain(p.First) + "-" + League.Plain(p.Last) + "-" + (1900 + f[0x91] + year - 2008) + f[0x92].ToString("00") + f[0x93].ToString("00"); }
        static Dictionary<string, Pick> All()
        {
            lock (gate)
            {
                if (all != null) return all; var r = new Dictionary<string, Pick>(); if (File.Exists(Path)) foreach (string l in File.ReadAllLines(Path)) { var a = l.Split('\t'); int s; if (a.Length >= 3 && int.TryParse(a[1], out s) && s >= Shapes.First && s <= Shapes.Last) r[a[0]] = new Pick { Shape = s, Light = a[2] == "light", Name = a.Length > 3 ? a[3] : "" }; } return all = r;
            }
        }
        public static int Count { get { return All().Count; } }
        public static Pick Get(string key) { Pick p; lock (gate) return All().TryGetValue(key, out p) ? p : null; }
        /// <summary>Remembers a pick, or forgets it when there is none.</summary>
        public static void Set(string key, Pick pick)
        {
            lock (gate)
            {
                var a = All(); Pick was; a.TryGetValue(key, out was); if (pick == null) a.Remove(key); else a[key] = pick;
                try { string t = Path + ".new"; File.WriteAllLines(t, new[] { "# Eyes you picked: player, shape, eye color, name" }.Concat(a.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Key + "\t" + x.Value.Shape + "\t" + (x.Value.Light ? "light" : "brown") + "\t" + x.Value.Name)), new UTF8Encoding(false)); if (File.Exists(Path)) File.Replace(t, Path, null); else File.Move(t, Path); }
                catch (Exception) { if (was == null) a.Remove(key); else a[key] = was; throw; }
            }
        }
        public static void Forget() { lock (gate) all = null; }   // read the file again
        public static void Wear(byte[] f, int shape, bool light) { if (Shapes.Plain(f)) f[0xDA] = (byte)shape; f[0x57] = (byte)(f[0x57] % 6 + (light ? 0 : 6)); }
    }
}
