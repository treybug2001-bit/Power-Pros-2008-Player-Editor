// Reads a player's looks off a portrait: skin tone, facial hair and hair, as far as the game has options for them.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PlayerEditor
{
    public class Look
    {
        public int Tone, FacialHair, BeardColor = 8, Hair = 15, HairColor = 8; public bool Found, LightEyes;
        public int Shape = Shapes.First, Unsure; public double ShapeSure, ColorSure;   // the eyes, how sure that is (0 to 1), and what is unclear: 1 the slant, 2 the fold over the lid, 4 how open they are
        public double[] Numbers = new double[0];   // for tuning
    }

    /// <summary>A portrait as numbers, with the face at a known place: u goes across the face (0 to 1), v down it.</summary>
    public class Portrait
    {
        public int W, H; byte[] p; public double X, Y, FW, FH; public bool Found;
        public static Portrait Load(byte[] file)
        {
            BitmapSource s; using (var m = new MemoryStream(file)) s = System.Windows.Media.Imaging.BitmapFrame.Create(m, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            var c = new FormatConvertedBitmap(s, PixelFormats.Bgra32, null, 0); var r = new Portrait { W = c.PixelWidth, H = c.PixelHeight }; r.p = new byte[r.W * r.H * 4]; c.CopyPixels(r.p, r.W * 4, 0); r.Locate(); return r;
        }
        void Locate()
        {
            int[] f = null; try { f = Faces.Find(Gray(), W, H); } catch (Exception) { }   // needs Windows 10 or later
            if (f == null) { FW = W * .23; FH = FW * 1.3; X = (W - FW) / 2; Y = H * .27; return; }
            X = f[0]; Y = f[1]; FW = f[2]; FH = f[3]; Found = true;
        }
        byte[] Gray() { var g = new byte[W * H]; for (int i = 0; i < g.Length; i++) { int a = p[4 * i + 3]; g[i] = (byte)((p[4 * i] * 29 + p[4 * i + 1] * 150 + p[4 * i + 2] * 77) / 256 * a / 255 + 160 * (255 - a) / 255); } return g; }
        public double[] Lab(double u, double v) { int x = (int)(X + u * FW), y = (int)(Y + v * FH); if (x < 0 || y < 0 || x >= W || y >= H) return null; int i = 4 * (y * W + x); if (p[i + 3] < 200) return null; return Color(p[i + 2], p[i + 1], p[i]); }
        /// <summary>Adds the color between dots to c, over grey where the picture is see-through.</summary>
        public void Add(double x, double y, double[] c)
        {
            int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y); double u = x - x0, v = y - y0;
            for (int j = 0; j < 2; j++)
            {
                int b = y0 + j; b = b < 0 ? 0 : b >= H ? H - 1 : b;
                for (int i = 0; i < 2; i++) { int a = x0 + i; a = a < 0 ? 0 : a >= W ? W - 1 : a; int k = 4 * (b * W + a); double w = (i == 0 ? 1 - u : u) * (j == 0 ? 1 - v : v), o = w * p[k + 3] / 255, g = 160 * (w - o); c[0] += p[k + 2] * o + g; c[1] += p[k + 1] * o + g; c[2] += p[k] * o + g; }
            }
        }
        static double Lin(double c) { c /= 255; return c <= .04045 ? c / 12.92 : Math.Pow((c + .055) / 1.055, 2.4); }
        static double F(double t) { return t > .008856 ? Math.Pow(t, 1 / 3.0) : 7.787 * t + 16 / 116.0; }
        static double[] Color(double r, double g, double b)
        {
            r = Lin(r); g = Lin(g); b = Lin(b); double x = F((.4124 * r + .3576 * g + .1805 * b) / .95047), y = F(.2126 * r + .7152 * g + .0722 * b), z = F((.0193 * r + .1192 * g + .9505 * b) / 1.08883);
            return new[] { 116 * y - 16, 500 * (x - y), 200 * (y - z) };
        }
        /// <summary>Every sampled point of a patch.</summary>
        public List<double[]> Patch(double u0, double v0, double u1, double v1, int n = 14) { var r = new List<double[]>(); for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) { var c = Lab(u0 + (u1 - u0) * (i + .5) / n, v0 + (v1 - v0) * (j + .5) / n); if (c != null) r.Add(c); } return r; }
        public static double Mid(IEnumerable<double> v, double at = .5) { var a = v.OrderBy(x => x).ToArray(); return a.Length == 0 ? double.NaN : a[(int)Math.Min(a.Length - 1, at * a.Length)]; }
    }

    public static class Looks
    {
        static double Light(Portrait p, double u0, double v0, double u1, double v1) { var x = p.Patch(u0, v0, u1, v1); return x.Count < 60 ? double.NaN : Portrait.Mid(x.Select(c => c[0])); }
        /// <summary>How rough a patch is: hair is two to four times rougher than skin, even when it is as light.</summary>
        static double Rough(Portrait p, double u0, double v0, double u1, double v1)
        {
            double s = 0, dx = 1 / p.FW, dy = 1 / p.FH; int n = 0;
            for (double u = u0; u < u1; u += dx) for (double v = v0; v < v1; v += dy) { double[] c = p.Lab(u, v), a = p.Lab(u - dx, v), b = p.Lab(u + dx, v), d = p.Lab(u, v - dy), e = p.Lab(u, v + dy); if (a == null || b == null || c == null || d == null || e == null) continue; s += Math.Abs(4 * c[0] - a[0] - b[0] - d[0] - e[0]); n++; }
            return n == 0 ? 0 : s / n;
        }
        static double[] Darkest(IEnumerable<double[]> patch, double part) { var a = patch.OrderBy(c => c[0]).ToArray(); a = a.Take(Math.Max(1, (int)(a.Length * part))).ToArray(); return new[] { a.Average(c => c[0]), a.Average(c => c[1]), a.Average(c => c[2]) }; }
        static int HairColor(double[] c, int tone, double red)
        {
            double chroma = Math.Sqrt(c[1] * c[1] + c[2] * c[2]); if (tone >= 3) return 8; if (c[1] >= 18 && c[0] >= 22 && chroma > red) return 5;   // red: redder than the skin around it
            return c[0] < 13 && chroma < 9 ? 8 : c[0] < 30 ? 3 : c[0] < 40 ? 7 : c[0] < 55 ? 2 : 1;
        }

        /// <summary>Above zero for blue, grey or green eyes: the ring around each pupil is light and less red than brown eyes are in the light of that photo. Fitted on 135 pairs of eyes.</summary>
        static double Eyes(Portrait p, double skinRed, double skinYellow)
        {
            double sum = -6.35 + .266 * skinRed - .372 * skinYellow, dx = 1 / p.FW, dy = 1 / p.FH, flat = p.FW / p.FH;
            foreach (double from in new[] { .24, .62 })
            {
                double best = 1e9, bu = 0, bv = 0;   // the pupil: the darkest spot
                for (double u = from; u < from + .14; u += dx * 2) for (double v = .29; v < .385; v += dy * 2)
                {
                    double s = 0; int n = 0; for (int i = 0; i < 12; i++) { var c = p.Lab(u + .028 * Math.Cos(i * .5236), v + .0224 * Math.Sin(i * .5236) * flat); if (c != null) { s += c[0]; n++; } }
                    var m = p.Lab(u, v); if (m != null) { s += m[0] * 3; n += 3; } if (n > 0 && s / n < best) { best = s / n; bu = u; bv = v; }
                }
                var ring = new List<double[]>(); for (double t = 0; t < 6.28; t += .15) for (double q = .018; q <= .04; q += .005) { var c = p.Lab(bu + q * Math.Cos(t), bv + Math.Abs(Math.Sin(t)) * q * .7 * flat); if (c != null && c[0] > 10 && c[0] < 62) ring.Add(c); }
                if (ring.Count == 0) return -9; sum += (.386 * Portrait.Mid(ring.Select(c => c[0])) - .599 * Portrait.Mid(ring.Select(c => c[1])) + .144 * Portrait.Mid(ring.Select(c => c[2])) - .045 * Portrait.Mid(ring.Select(c => c[0]), .75)) / 2;
            }
            return sum;
        }

        /// <summary>Lightness against yellow as an angle, the way dermatologists grade skin: about 60 is very light, below -30 very dark.</summary>
        static double Angle(IEnumerable<double[]> x) { return Math.Atan2(Portrait.Mid(x.Select(c => c[0])) - 50, Math.Max(8, Portrait.Mid(x.Select(c => c[2])))) * 180 / Math.PI; }
        /// <summary>The same for skin on the neck, without collar, beard and chains. NaN when little of it shows.</summary>
        static double Neck(Portrait p, double u0, double v0, double u1, double v1)
        {
            var all = p.Patch(u0, v0, u1, v1, 22); var skin = all.Where(c => { double h = Math.Atan2(c[2], c[1]) * 180 / Math.PI; return c[0] > 14 && h > 25 && h < 88 && c[1] * c[1] + c[2] * c[2] > 81; }).ToList(); if (skin.Count < 40) return double.NaN;
            double light = Portrait.Mid(skin.Select(c => c[0]), .8); skin = skin.Where(c => c[0] > .62 * light).ToList(); return skin.Count > .12 * all.Count ? Angle(skin) : double.NaN;
        }
        /// <summary>Skin tone, mostly from the neck: the face shades it, so sun and flash bleach or redden it far less.</summary>
        static double Skin(Portrait p, List<double[]> face, bool bearded)
        {
            double f = Angle(face.OrderByDescending(c => c[0]).Skip(face.Count / 12).Take(face.Count / 3)); var n = new[] { Neck(p, .3, 1.06, .7, 1.2), Neck(p, .18, 1.02, .82, 1.24) }.Where(x => !double.IsNaN(x)).ToArray(); if (n.Length > 0 && !bearded) return .7 * n.Average() + .3 * f;
            double near = n.Length > 0 ? n.OrderBy(x => Math.Abs(x - f)).First() : double.NaN; return f - near <= 35 ? .6 * near + .4 * f : 1.25 * f - 9;   // a long beard hides the neck
        }
        // Where one tone ends and the next begins. The first row was set on portraits of today, the second on MLB's older studio portraits, by the tones the game's makers gave those players.
        static readonly double[][] Steps = { new double[] { 40, 34, 21, -3 }, new double[] { 42, 26, 4, -26 } };

        /// <param name="studio">One of MLB's own older portraits: even studio light.</param>
        public static Look Read(Portrait p, bool studio = false)
        {
            var r = new Look { Found = p.Found }; var cheek = p.Patch(.2, .42, .34, .53).Concat(p.Patch(.66, .42, .8, .53)).ToArray(); if (cheek.Length < 100) { r.Found = false; return r; }
            var skin = cheek.Concat(p.Patch(.3, .17, .7, .24)).Concat(p.Patch(.44, .3, .56, .5)).ToList(); double l = Portrait.Mid(skin.Select(c => c[0]), .4), b0 = Portrait.Mid(skin.Select(c => c[2]));
            double a0 = Portrait.Mid(skin.Select(c => c[1])), red = 1.12 * Math.Sqrt(a0 * a0 + b0 * b0);
            double lc = Portrait.Mid(cheek.Select(c => c[0])), rc = Math.Max(2.2, (Rough(p, .2, .42, .34, .53) + Rough(p, .66, .42, .8, .53)) / 2); Func<double, double, double, double, double> dark = (u, v, w, x) => (lc - Light(p, u, v, w, x)) / lc;
            double dm = Math.Max(dark(.38, .585, .62, .63), dark(.38, .605, .62, .65)), dc = Math.Max(dark(.36, .82, .64, .9), dark(.36, .87, .64, .96)), dj = (dark(.14, .64, .22, .78) + dark(.78, .64, .86, .78)) / 2, dg = (dark(.26, .68, .33, .8) + dark(.67, .68, .74, .8)) / 2, ds = dark(.44, .775, .56, .82), low = dark(.36, 1.04, .64, 1.12);
            double tm = Rough(p, .38, .585, .62, .645) / rc, tc = Rough(p, .38, .84, .62, .95) / rc, tj = (Rough(p, .15, .66, .24, .78) + Rough(p, .76, .66, .85, .78)) / 2 / rc;
            bool must = tm >= 2.4 && dm >= .1 || dm >= .27, chin = tc >= 2 && dc >= .02 || dc >= .27, jaw = tj >= 1.7 && dj > -.1 || dj >= .3; bool heavy = dc >= .5; if (chin && !jaw && !must && dc < .13) chin = false;
            if (chin && jaw) r.FacialHair = low >= .6 && dc >= .3 ? 27 : dc >= .8 && dj >= .4 ? 26 : must || tm >= 1.7 || dm >= .06 ? 17 : heavy ? 22 : 21;             // full beards, with and without a moustache
            else if (chin && must) r.FacialHair = dg >= .22 ? (dc >= .6 ? 14 : 15) : heavy ? 18 : 16; else if (chin) r.FacialHair = heavy ? 11 : ds >= .3 ? 13 : 10;
            else if (must) r.FacialHair = dm >= .35 ? 1 : 2; else if (jaw && dj >= .3) r.FacialHair = 21;

            double angle = Skin(p, skin, r.FacialHair == 17 || r.FacialHair == 21 || r.FacialHair == 22 || r.FacialHair >= 26); var step = Steps[studio ? 1 : 0];
            r.Tone = angle >= step[0] ? 0 : angle >= step[1] ? 2 : angle >= step[2] ? 3 : angle >= step[3] ? 4 : 5;   // the second tone is left out: no measure tells it from the first

            var side = p.Patch(-.12, .6, -.02, .95).Concat(p.Patch(1.02, .6, 1.12, .95)).Where(c => c[0] < 45).ToArray(); double hang = side.Length / 392.0;
            var brow = p.Patch(.2, .2, .42, .29).Concat(p.Patch(.58, .2, .8, .29)); double[] beard = null;
            if (r.FacialHair > 0) beard = Darkest(chin ? p.Patch(.34, .84, .66, .96) : p.Patch(.36, .585, .64, .645), .3);
            r.HairColor = hang >= .15 ? HairColor(Darkest(side, .5), r.Tone, red) : HairColor(beard ?? Darkest(brow, .12), r.Tone, beard == null || !chin ? 999 : red); r.BeardColor = beard != null ? HairColor(beard, r.Tone, chin ? red : 999) : r.HairColor;
            r.Hair = hang >= .4 ? (r.Tone >= 4 ? 7 : r.Tone == 3 ? 12 : 5) : hang >= .15 ? (r.Tone >= 3 ? 9 : 4) : r.Tone >= 3 ? 19 : 16;   // caps hide the rest
            double eyes = Eyes(p, Portrait.Mid(cheek.Select(c => c[1])), Portrait.Mid(cheek.Select(c => c[2]))); r.LightEyes = r.Tone < 5 && eyes > (studio ? 1.8 : 0); r.ColorSure = r.Tone >= 5 ? .97 : 1 / (1 + Math.Exp(-Math.Abs(eyes - (studio ? 1.8 : 0))));
            Shapes.Choose(Lids.Read(p), studio, r);
            r.Numbers = new[] { angle, l, b0, tm, tc, tj, dm, dc, dj, dg, low, hang, eyes }; return r;
        }
    }

    static class Faces
    {
        static readonly object gate = new object(); static object detector;
        /// <summary>The biggest face as x, y, width, height. Windows' own detector; nothing leaves the PC.</summary>
        public static int[] Find(byte[] gray, int w, int h)
        {
            lock (gate)
            {
                if (detector == null) detector = Wait(Windows.Media.FaceAnalysis.FaceDetector.CreateAsync());
                var d = new Windows.Storage.Streams.DataWriter(); d.WriteBytes(gray);
                using (var b = Windows.Graphics.Imaging.SoftwareBitmap.CreateCopyFromBuffer(d.DetachBuffer(), Windows.Graphics.Imaging.BitmapPixelFormat.Gray8, w, h))
                {
                    int[] best = null; foreach (var f in Wait(((Windows.Media.FaceAnalysis.FaceDetector)detector).DetectFacesAsync(b))) if (best == null || f.FaceBox.Width > best[2]) best = new[] { (int)f.FaceBox.X, (int)f.FaceBox.Y, (int)f.FaceBox.Width, (int)f.FaceBox.Height };
                    return best;
                }
            }
        }
        static T Wait<T>(Windows.Foundation.IAsyncOperation<T> o) { while (o.Status == Windows.Foundation.AsyncStatus.Started) System.Threading.Thread.Sleep(1); return o.GetResults(); }
    }
}
