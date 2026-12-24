// Traces the eyelids and the iris in a portrait, with two small MediaPipe models that Windows runs itself. Nothing leaves the PC.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Windows.AI.MachineLearning;
using Windows.Foundation.Collections;

namespace PlayerEditor
{
    /// <summary>One eye, seen as if it were the one on the right of the picture: the inner corner is on the left, the outer on the right.
    /// x runs from corner to corner (0 to 1), y down, both in eye widths.</summary>
    public class Eye
    {
        public double[][] Lid = new double[16][];    // 0 outer corner, 1-7 lower lid, 8 inner corner, 9-15 upper lid from the outer corner in
        public double[] Pupil; public double Iris;   // middle and width of the iris, in eye widths
        public double Width;                         // in pixels of the portrait
        public double[] A, B;                        // the inner and the outer corner there
        public double Tilt;                          // how much higher the outer corner is, in degrees against the line through both eyes
        /// <summary>The height of the upper or lower lid over the line between the corners, at x.</summary>
        public double Edge(bool upper, double x)
        {
            var p = upper ? new[] { Lid[8] }.Concat(Enumerable.Range(9, 7).Reverse().Select(i => Lid[i])).Concat(new[] { Lid[0] }).ToArray() : new[] { Lid[8] }.Concat(Enumerable.Range(1, 7).Reverse().Select(i => Lid[i])).Concat(new[] { Lid[0] }).ToArray();
            for (int i = 1; i < p.Length; i++) if (x <= p[i][0] || i == p.Length - 1) { double w = p[i][0] - p[i - 1][0], t = w < 1e-6 ? 0 : (x - p[i - 1][0]) / w; return -(p[i - 1][1] + Math.Max(0, Math.Min(1, t)) * (p[i][1] - p[i - 1][1])); }
            return 0;
        }
        public double Crease, Fold, Brow, Dark;           // how clear the fold over the upper lid is (0 = none), how far over the lid it runs, and how far up the eyebrow is
        public double Open { get { return Enumerable.Range(1, 19).Max(i => Edge(true, i / 20.0) - Edge(false, i / 20.0)); } }
    }

    /// <summary>Both eyes and how the face was held.</summary>
    public class Gaze
    {
        public Eye Left, Right;          // as seen in the picture
        public double[] In1, Out1, In2, Out2;   // their corners, in pixels of the portrait
        public double[][] Points;        // the 478 points of the face, in pixels of the portrait
        public double Smile, Turn, Nod;  // corners of the mouth pulled out and up; head turned to a side; head tilted back or forward
    }

    public static class Lids
    {
        class Pair { public LearningModelSession Mesh, Iris; }
        static LearningModel mesh, iris; static readonly Stack<Pair> idle = new Stack<Pair>(); static readonly object gate = new object(); static bool tried;
        static readonly System.Threading.SemaphoreSlim few = new System.Threading.SemaphoreSlim(Math.Max(1, Math.Min(4, Environment.ProcessorCount / 4)));   // each one already uses several cores
        /// <summary>Where the two model files are: next to the program.</summary>
        public static string Folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data", "models");
        public static bool Ready
        {
            get
            {
                lock (gate)
                {
                    if (!tried)
                    {
                        tried = true; try { mesh = Open("face_landmarks.onnx"); iris = Open("iris_landmark_barracuda.onnx"); } catch (Exception) { mesh = null; }   // no files, or a Windows without a model runner
                    }
                    return mesh != null && iris != null;
                }
            }
        }
        static LearningModel Open(string name) { return LearningModel.LoadFromFilePath(Path.Combine(Folder, name)); }
        static LearningModelSession Start(LearningModel m) { return new LearningModelSession(m, new LearningModelDevice(LearningModelDeviceKind.Cpu)); }
        static float[][] Run(LearningModelSession s, string input, long[] shape, float[] data, params string[] wanted)
        {
            var b = new LearningModelBinding(s); b.Bind(input, TensorFloat.CreateFromArray(shape, data)); var r = s.Evaluate(b, ""); return wanted.Select(w => ((TensorFloat)r.Outputs[w]).GetAsVectorView().ToArray()).ToArray();
        }

        /// <summary>A square of the portrait: its middle, side and turn, and whether it is mirrored.</summary>
        class Frame
        {
            public double X, Y, Side, Angle; public bool Flip; public int N;
            public double[] Out(double i, double j) { double u = (i / N - .5) * Side, v = (j / N - .5) * Side; if (Flip) u = -u; double c = Math.Cos(Angle), s = Math.Sin(Angle); return new[] { X + u * c - v * s, Y + u * s + v * c }; }
            public float[] Cut(Portrait p, bool planes)
            {
                var r = new float[N * N * 3]; int more = Math.Max(1, (int)Math.Round(Side / N)), all = N * N; var c = new double[3];   // several samples a dot when the picture is bigger than the square
                double cos = Math.Cos(Angle), sin = Math.Sin(Angle), step = Side / N, per = 1 / (255.0 * more * more), ax = (Flip ? -step : step) * cos, ay = (Flip ? -step : step) * sin, bx = -step * sin, by = step * cos;
                for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
                {
                    c[0] = c[1] = c[2] = 0; for (int y = 0; y < more; y++) for (int x = 0; x < more; x++) { double a = i + (x + .5) / more - N / 2.0, b = j + (y + .5) / more - N / 2.0; p.Add(X + a * ax + b * bx - .5, Y + a * ay + b * by - .5, c); }
                    int k = j * N + i; for (int n = 0; n < 3; n++) r[planes ? n * all + k : 3 * k + n] = (float)(c[n] * per);
                }
                return r;
            }
        }

        static double Far(double[] a, double[] b) { return Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1])); }
        static double[] Between(double[] a, double[] b) { return new[] { (a[0] + b[0]) / 2, (a[1] + b[1]) / 2 }; }

        /// <summary>Null when no face or no eyes can be made out.</summary>
        public static Gaze Read(Portrait p)
        {
            if (!p.Found || !Ready) return null; few.Wait();
            try
            {
                Pair m = null; lock (gate) if (idle.Count > 0) m = idle.Pop(); if (m == null) m = new Pair { Mesh = Start(mesh), Iris = Start(iris) };
                try { return Read(p, m); } finally { lock (gate) idle.Push(m); }
            }
            finally { few.Release(); }
        }
        static Gaze Read(Portrait p, Pair m)
        {
            var f = new Frame { X = p.X + p.FW / 2, Y = p.Y + p.FH / 2, Side = 1.7 * Math.Max(p.FW, p.FH), N = 256 }; double[][] at = null;
            for (int go = 0; go < 2; go++)   // a second time only for a head that is held at an angle
            {
                float[][] o; o = Run(m.Mesh, "input_12", new long[] { 1, 256, 256, 3 }, f.Cut(p, false), "Identity"); at = Enumerable.Range(0, 478).Select(i => f.Out(o[0][3 * i], o[0][3 * i + 1])).ToArray();
                double left = at.Take(468).Min(q => q[0]), right = at.Take(468).Max(q => q[0]), top = at.Take(468).Min(q => q[1]), low = at.Take(468).Max(q => q[1]); if (right - left < 20 || low - top < 20) return null;
                f = new Frame { X = (left + right) / 2, Y = (top + low) / 2, Side = 1.5 * Math.Max(right - left, low - top), Angle = Math.Atan2(at[263][1] - at[33][1], at[263][0] - at[33][0]), N = 256 }; if (Math.Abs(f.Angle) < .1) break;
            }
            double level = Math.Atan2(at[263][1] + at[362][1] - at[33][1] - at[133][1], at[263][0] + at[362][0] - at[33][0] - at[133][0]);
            var g = new Gaze { Points = at, Left = Look(p, m, at[133], at[33], true, level), Right = Look(p, m, at[362], at[263], false, level) }; if (g.Left == null || g.Right == null) return null;
            g.In1 = g.Left.A; g.Out1 = g.Left.B; g.In2 = g.Right.A; g.Out2 = g.Right.B; double wide = Far(at[234], at[454]), high = Far(at[10], at[152]); g.Smile = Far(at[61], at[291]) / wide; g.Turn = (Far(at[1], at[234]) - Far(at[1], at[454])) / wide; g.Nod = Far(at[168], at[1]) / high; return g;
        }

        static Eye Look(Portrait p, Pair use, double[] inner, double[] outer, bool left, double level)
        {
            float[][] o = null; Frame f = null;
            for (int go = 0; go < 2; go++)
            {
                double wide = Far(inner, outer); if (wide < 8) return null; var m = Between(inner, outer); double turn = left ? Math.Atan2(inner[1] - outer[1], inner[0] - outer[0]) : Math.Atan2(outer[1] - inner[1], outer[0] - inner[0]);
                f = new Frame { X = m[0], Y = m[1], Side = 2.3 * wide, Angle = turn, Flip = !left, N = 64 }; o = Run(use.Iris, "input_1", new long[] { 1, 3, 64, 64 }, f.Cut(p, true), "output_eyes_contours_and_brows", "output_iris"); inner = f.Out(o[0][24], o[0][25]); outer = f.Out(o[0][0], o[0][1]);
            }
            var e = new Eye { Width = Far(inner, outer), A = inner, B = outer }; if (e.Width < 8) return null; double a = Math.Atan2(o[0][1] - o[0][25], o[0][24] - o[0][0]), size = Math.Sqrt(Math.Pow(o[0][0] - o[0][24], 2) + Math.Pow(o[0][1] - o[0][25], 2)), c = Math.Cos(a), s = Math.Sin(a);
            Func<double, double, double[]> to = (x, y) => { x = o[0][24] - x; y -= o[0][25]; return new[] { (x * c + y * s) / size, (-x * s + y * c) / size }; };
            for (int i = 0; i < 16; i++) e.Lid[i] = to(o[0][3 * i], o[0][3 * i + 1]); e.Pupil = to(o[1][0], o[1][1]); var r = Enumerable.Range(1, 4).Select(i => to(o[1][3 * i], o[1][3 * i + 1])).ToArray(); e.Iris = (Far(r[0], r[2]) + Far(r[1], r[3])) / 2;
            Fold(p, e, left); double line = left ? Math.Atan2(inner[1] - outer[1], inner[0] - outer[0]) - level : Math.Atan2(outer[1] - inner[1], outer[0] - inner[0]) - level; e.Tilt = (left ? line : -line) * 180 / Math.PI; return e;
        }
        /// <summary>Looks for the fold over the upper lid: a line darker than the skin on both sides of it. It is followed from column to column, since it rarely runs quite along the lid.</summary>
        static void Fold(Portrait p, Eye e, bool left)
        {
            double dx = e.B[0] - e.A[0], dy = e.B[1] - e.A[1], nx = left ? -dy : dy, ny = left ? dx : -dx; const int n = 32, m = 13; var s = new double[m, n]; var c = new double[3];   // n: up from the eye, m: along it
            for (int i = 0; i < m; i++) for (int t = 0; t < n; t++) { c[0] = c[1] = c[2] = 0; for (int k = -1; k < 2; k++) { double x = .22 + (i + k * .4) * .05, up = e.Edge(true, x) + t * .02; p.Add(e.A[0] + x * dx + up * nx - .5, e.A[1] + x * dy + up * ny - .5, c); } s[i, t] = (c[0] * .3 + c[1] * .59 + c[2] * .11) / 3; }
            double skin = Portrait.Mid(Enumerable.Range(0, m).SelectMany(i => Enumerable.Range(3, n - 8).Select(t => s[i, t])), .7); var best = new double[m, n]; var from = new int[m, n]; const int lo = 3, hi = 22;
            for (int i = 0; i < m; i++) for (int t = lo; t < hi; t++)
            {
                double below = 0, above = 0; for (int k = 1; k < 7; k++) { if (t - k >= 1) below = Math.Max(below, s[i, t - k]); if (t + k < n) above = Math.Max(above, s[i, t + k]); } double r = Math.Min(.35, (Math.Min(below, above) - s[i, t]) / skin);
                if (i > 0) { double b = double.MinValue; for (int k = -2; k < 3; k++) if (t + k >= lo && t + k < hi) { double v = best[i - 1, t + k] - Math.Abs(k) * .01; if (v > b) { b = v; from[i, t] = t + k; } } r += b; } best[i, t] = r;
            }
            int at = Enumerable.Range(lo, hi - lo).OrderByDescending(t => best[m - 1, t]).First(); e.Crease = best[m - 1, at] / m; double sum = 0; for (int i = m - 1; i >= 0; i--) { sum += at; at = from[i, at]; } e.Fold = sum / m * .02;
            e.Dark = Enumerable.Range(0, m).Average(i => Enumerable.Range(1, 6).Average(t => s[i, t])) / skin; e.Brow = n * .02; for (int t = 6; t < n; t++) { double v = 0, u = 0; for (int i = 0; i < m; i++) { v += s[i, t] / m; u += s[i, t - 3] / m; } if (v < .72 * skin && v < u) { e.Brow = t * .02; break; } }
        }
    }
}
