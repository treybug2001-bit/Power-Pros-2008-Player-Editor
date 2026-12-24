// Turns real numbers into the game's ratings, on the scale the makers used for the 2007 season: the formulas are fitted to how they rated that year's players.
using System;
using System.Collections.Generic;
using System.Linq;

namespace PlayerEditor
{
    public static class Ratings
    {
        // What 5, 25, 50, 75 and 95 percent of the makers' players have, for catcher to right field.
        static readonly int[][] Arm = { null, null, Q(6, 7, 8, 10, 13), Q(4, 6, 9, 11, 13), Q(5, 6, 7, 8, 13), Q(5, 7, 9, 11, 13), Q(6, 7, 9, 10, 12), Q(5, 6, 8, 9, 12), Q(5, 6, 8, 9, 13), Q(5, 6, 8, 10, 13) };
        static readonly int[][] Glove = { null, null, Q(5, 6, 9, 9, 12), Q(4, 4, 7, 9, 11), Q(6, 7, 9, 11, 12), Q(4, 6, 9, 11, 13), Q(6, 8, 10, 12, 13), Q(4, 5, 8, 10, 13), Q(6, 6, 8, 11, 14), Q(4, 6, 8, 11, 12) };
        static readonly int[][] Safe = { null, null, Q(5, 8, 10, 11, 13), Q(4, 9, 10, 12, 14), Q(4, 6, 9, 10, 12), Q(5, 7, 9, 10, 12), Q(5, 7, 9, 10, 12), Q(5, 8, 9, 10, 12), Q(5, 8, 9, 11, 13), Q(5, 8, 9, 11, 12) };
        static readonly int[] Speed = { 0, 0, 0, 4, 4, 32, 40, 32, 32, 57, 31, 33, 61, 8, 6 };   // regulars with run speed 0, 1, 2 ...
        static readonly double[] SpeedAt = { 0, 0, .2, .2, .55, .42, .62, .55, .8, .55, .25 }, PositionValue = { 0, 0, 5, -10, 2, 2, 7, -7, 2, -7, -14 };
        static readonly int[] Over = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 14, 15, 16, 17 }, Three = { 20, 20, 20, 32, 21, 33, 35, 34, 26, 29, 22, 23, 27, 18, 28, 31, 24 }, Side = { 36, 37, 38, 39, 40, 41, 42, 43, 44, 45 }, Standard = { 3, 3, 5, 13, 4, 1, 2, 7, 0, 8, 12, 6, 9, 10, 11 }, Open = { 19, 29, 32, 25, 26, 14, 23, 21, 31, 24, 27, 22, 30 }, Closed = { 35, 33, 34, 36, 37, 38 };
        static int[] Q(params int[] v) { return v; }

        static double Clamp(double x, double lo, double hi) { return x < lo ? lo : x > hi ? hi : x; }
        static double Per(double a, double b) { return b > 0 ? a / b : 0; }
        static double Rank(double[] sorted, double x) { if (sorted.Length == 0) return .5; int lo = 0, eq = 0; foreach (double v in sorted) if (v < x) lo++; else if (v == x) eq++; return (lo + eq * .5) / sorted.Length; }
        static int Level(double part, int[] q)
        {
            double[] at = { 0, .05, .25, .5, .75, .95, 1 }, v = { q[0] - 1.5, q[0], q[1], q[2], q[3], q[4], q[4] + 1.5 }; int i = 0; while (i < 5 && part > at[i + 1]) i++;
            return (int)Clamp(Math.Round(v[i] + (v[i + 1] - v[i]) * (part - at[i]) / (at[i + 1] - at[i])), 1, 15);
        }
        static int SpeedLevel(double part) { double all = Speed.Sum(), s = 0; for (int i = 0; i < Speed.Length; i++) { s += Speed[i]; if (part * all <= s) return Math.Max(2, i); } return 14; }

        public static void Rate(League l)
        {
            var all = l.Everyone.ToArray(); foreach (var p in all) { Place(p); p.P = new Player(Blank(p, l.Year)); }
            foreach (var g in all.GroupBy(p => League.Plain(p.P.Last)).Where(g => g.Count() > 1)) foreach (var p in g) { string t = p.P.First.Substring(0, 1) + "." + p.P.Last; if (t.Length <= 10 || Stored(t)) Name(p.P.F, t); }   // the same last name twice: with the initial, as in the game
            var bats = all.Where(p => !p.Pitcher || p.TwoWay).ToArray(); var arms = all.Where(p => p.Pitcher).ToArray();
            Hitting(l, bats); Fielding(bats); Pitching(l, arms); HitterSkills(l, bats); PitcherSkills(l, arms);
            foreach (var c in l.Clubs) { var used = new HashSet<int>(c.Players.Select(p => p.Number)); int n = 60; foreach (var p in c.Players.Where(p => p.Number < 0)) { while (!used.Add(n)) n++; p.Number = n; p.P.Number = n.ToString(); } }   // no uniform number yet: a free high one, as in spring
            foreach (var p in all) p.P = new Player(p.P.F);
        }

        // ---------- the person ----------
        static byte[] Blank(Pro p, int year)
        {
            var f = Player.New().F; string last = Plain(p.Last, true), first = Plain(p.First, true); Array.Clear(f, 0, 0x4C); Letters.Write(f, 0x14, 14, last); Letters.Write(f, 0x30, 14, first); Name(f, last);
            var q = new Player(f); if (p.Number >= 0) q.Number = p.Number.ToString(); f[0x91] = (byte)Clamp(p.Born.Year - 1900 - (year - 2008), 40, 127); f[0x92] = (byte)p.Born.Month; f[0x93] = (byte)p.Born.Day;   // the game counts from 2008
            f[0x95] = (byte)Clamp(p.Debut > 0 ? year + 1 - p.Debut : 0, 0, 31); f[0x55] = (byte)Clamp(p.Team, 0, 31); f[0x6F] = (byte)(p.Throws == "L" ? 1 : 0); f[0x70] = (byte)(p.Bats == "L" ? 1 : p.Bats == "S" ? 2 : 0);
            for (int i = 0x63; i <= 0x6E; i++) f[i] = (byte)(i <= 0x6B ? 1 : 0); f[0x62] = (byte)p.Position; f[0x57] = 8; f[0x62 + p.Position] = 7; Call(f, p); return f;
        }
        /// <summary>Letters the game has: no accents, nothing exotic.</summary>
        static string Plain(string s, bool spaces) { return new string(s.Replace('\u2019', '\'').Normalize(System.Text.NormalizationForm.FormD).Where(c => Letters.Known(c) && (spaces || c != ' ')).ToArray()).Trim(); }
        static Dictionary<string, int> saved, voices, bases, faces;
        static Dictionary<string, int> Table(string kind) { var r = new Dictionary<string, int>(); foreach (var o in Info.Names(kind, false)) r[League.Plain(o.Text)] = o.Value; return r; }
        /// <summary>The short name: ten letters, or one of the game's own stored long names.</summary>
        public static void Name(byte[] f, string shown)
        {
            if (saved == null) saved = Table("saved"); int code; Array.Clear(f, 0, 0x14); if (shown.Length > 10 && saved.TryGetValue(League.Plain(shown), out code)) { f[0] = (byte)(code >> 8); f[1] = (byte)code; return; }
            if (shown.Length > 10) { string t = shown.EndsWith(" Jr.") ? shown.Substring(0, shown.Length - 4) : shown; if (t.Length > 10) t = t.Replace(" ", ""); if (t.Length > 10 && t.IndexOf('.') == 1) t = t.Substring(2); shown = t.Length > 10 ? t.Substring(0, 10).TrimEnd('-', '\'', '.') : t; } Letters.Write(f, 0, 10, shown);
        }
        static bool Stored(string shown) { if (saved == null) saved = Table("saved"); return saved.ContainsKey(League.Plain(shown)); }
        /// <summary>The announcer's name for a player: the same player, or the same last name.</summary>
        static void Call(byte[] f, Pro p)
        {
            if (voices == null) { voices = Table("voice"); bases = new Dictionary<string, int>(); foreach (var o in Info.Names("voice", false)) { string t = o.Text.Replace(" Jr.", ""); string k = League.Plain(t.Substring(t.IndexOf(' ') + 1)); if (!bases.ContainsKey(k)) bases[k] = o.Value; } faces = Table("face"); }
            int v; if (voices.TryGetValue(League.Plain(p.Name), out v) || bases.TryGetValue(League.Plain(p.Last.Replace(" Jr.", "").Replace(" Sr.", "").Replace(" II", "")), out v)) { f[0xE5] = (byte)(0x80 | v >> 8); f[0xE6] = (byte)v; }
            if (faces.TryGetValue(League.Plain(p.Name), out v)) { f[0xD9] = (byte)(v >> 8); f[0xDA] = (byte)v; }
        }
        /// <summary>Main position: where the player really stood, not the label.</summary>
        static void Place(Pro p)
        {
            if (p.Pitcher) return; var at = p.Innings.Where(x => x.Key >= 2).OrderByDescending(x => x.Value).ToArray(); double own; p.Innings.TryGetValue(p.Position, out own);
            if (at.Length > 0 && at[0].Value > 1.3 * own && (at[0].Value >= 60 || p.Position == 10)) p.Position = at[0].Key; if (p.Position == 10) { p.Position = 3; p.Note = "DH"; }
        }

        // ---------- hitting ----------
        static void Hitting(League l, Pro[] who)
        {
            var n = l.HitNorm; double ab = n.G("atBats"), avg = Per(n.G("hits"), ab), iso = Per(n.G("doubles") + 2 * n.G("triples") + 3 * n.G("homeRuns"), ab), hr = Per(n.G("homeRuns"), ab), woba = Woba(n);
            foreach (var p in who)
            {
                var h = p.Hit; var f = p.P.F; double a = h.G("atBats"), v = (h.G("hits") * .272 / avg + 300 * .250) / (a + 300), i = ((h.G("doubles") + 2 * h.G("triples") + 3 * h.G("homeRuns")) * .158 / iso + 300 * .130) / (a + 300), r = (h.G("homeRuns") * .0295 / hr + 300 * .022) / (a + 300);
                f[0x72] = (byte)(Clamp(Math.Round(-14.2 + 84.4 * v), 2, 15) - 1); f[0x73] = (byte)Clamp(Math.Round(37 + 607 * i), 40, 255); p.Savant["loft"] = Math.Sqrt(r) - .004 * Per(h.G("groundOuts"), Math.Max(1, h.G("airOuts")));
                double pa = p.PA, w = (Woba(h) * pa + 200 * (woba - .022)) / (pa + 200); p.Savant["woba"] = w; p.Value = (w - woba) / 1.2 * 600 + PositionValue[p.TwoWay ? 10 : p.Position] + 18;
                double played = Math.Min(1, pa / 800); p.Savant["bat"] = (w - woba) / 1.2 * 600 * (.45 + .55 * played) - 8 * (1 - played); p.Savant["obp"] = (h.G("hits") + h.G("baseOnBalls") + h.G("hitByPitch") + 200 * .305) / (pa + 200); p.Value = p.Value * (.45 + .55 * played) - 4 * p.MinorShare;
                if (p.HitNow != null && p.HitNow.G("atBats") > 0) { var s = p.HitNow; Word(f, 0xDD, (int)Math.Round(1000 * Per(s.G("hits"), s.G("atBats")))); Word(f, 0xDB, (int)s.G("homeRuns")); Word(f, 0xDF, (int)s.G("rbi")); }
                Zones(p); double st = p.S("stance"); int[] form = double.IsNaN(st) ? Standard : st <= -12 ? Open : st >= 8 ? Closed : Standard; f[0x5D] = 0; f[0x5E] = (byte)form[p.Id % form.Length];
            }
            var loft = Sorted(who.Where(p => p.PA >= 250).Select(p => p.S("loft"))); foreach (var p in who) { double x = Rank(loft, p.S("loft")); p.P.F[0x71] = (byte)(x >= .955 ? 3 : x >= .59 ? 2 : x >= .02 ? 1 : 0); }   // one in 25 hits it the highest, one in three high
        }
        public static double Woba(Line h) { return Per(.69 * h.G("baseOnBalls") + .72 * h.G("hitByPitch") + .89 * (h.G("hits") - h.G("doubles") - h.G("triples") - h.G("homeRuns")) + 1.27 * h.G("doubles") + 1.62 * h.G("triples") + 2.1 * h.G("homeRuns"), h.G("plateAppearances")); }
        static void Word(byte[] f, int at, int v) { f[at] = (byte)(v >> 8); f[at + 1] = (byte)v; }
        static void Zones(Pro p)
        {
            if (p.Zones == null) return; int hot = 0, cold = 0;   // MLB counts from the left as the catcher sees it; the game from the inside
            foreach (int i in new[] { 4, 1, 7, 3, 5, 0, 2, 6, 8 }) { int col = i % 3, at = 0xC6 + i / 3 * 3 + (p.Bats == "R" ? col : 2 - col); if (p.Zones[i] == "hot" && hot < 4) { p.P.F[at] = 1; hot++; } else if (p.Zones[i] == "cold" && cold < 4) { p.P.F[at] = 3; cold++; } }
        }

        static double[] Sorted(IEnumerable<double> v) { return v.Where(x => !double.IsNaN(x)).OrderBy(x => x).ToArray(); }
        static double Steals(Pro p) { return Per(p.Hit.G("stolenBases") + p.Hit.G("caughtStealing"), p.PA + 100); }
        static double Clean(Pro p, int at, double usual) { Line f; p.Field.TryGetValue(at, out f); f = f ?? new Line(); return -(f.G("errors") + 100 * usual) / (f.G("chances") + 100); }
        static void Fielding(Pro[] who)
        {
            var run = Sorted(who.Select(p => p.S("sprint_speed"))); var sb = Sorted(who.Where(p => p.PA > 150).Select(Steals));
            foreach (var p in who) { double s = p.S("sprint_speed"); double part = double.IsNaN(s) ? Clamp(SpeedAt[p.TwoWay ? 10 : p.Position] * .6 + Rank(sb, Steals(p)) * .4, .05, .95) : Rank(run, s); p.Savant["run"] = part; p.P.F[0x74] = (byte)SpeedLevel(part); }
            foreach (var g in who.Where(p => !p.Pitcher).GroupBy(p => p.Position))
            {
                int k = g.Key; bool c = k == 2; Func<Pro, double> arm = p => c ? p.S("maxeff_arm_2b_3b_sba") : p.S("arm_overall"), hands = p => c ? Add(p.S("rv_tot"), p.S("catcher_blocking_runs")) : p.S("outs_above_average");
                double err = Per(g.Sum(p => p.Field.ContainsKey(k) ? p.Field[k].G("errors") : 0), g.Sum(p => p.Field.ContainsKey(k) ? p.Field[k].G("chances") : 0)); if (err <= 0) err = .02; var x = Sorted(g.Select(arm)); var y = Sorted(g.Select(hands)); var z = Sorted(g.Where(p => p.Field.ContainsKey(k) && p.Field[k].G("chances") >= 60).Select(p => Clean(p, k, err)));
                foreach (var p in g)
                {
                    double inn; p.Innings.TryGetValue(k, out inn); double sure = inn / (inn + 250), a = arm(p), h = hands(p), u = double.IsNaN(a) ? .42 : Rank(x, a), v = double.IsNaN(h) ? .32 : .42 + (Rank(y, h) - .42) * (.35 + .65 * sure), w = z.Length == 0 ? .4 : .42 + (Rank(z, Clean(p, k, err)) - .42) * (.3 + .7 * sure);
                    if (p.Note == "DH") { v = Math.Min(v, .15); w = Math.Min(w, .3); } p.P.F[0x75] = (byte)Level(u, Arm[k]); p.P.F[0x76] = (byte)Level(v, Glove[k]); p.P.F[0x77] = (byte)Level(w, Safe[k]); p.Savant["arm"] = u; p.Savant["glove"] = v; p.Savant["safe"] = w; p.Value += (v - .42) * 16 * (.4 + .6 * sure);
                    Others(p);
                }
            }
        }
        static double Add(double a, double b) { return double.IsNaN(a) ? b : double.IsNaN(b) ? a : a + b; }
        /// <summary>Skill at the other positions, by innings there; without any, what the makers gave to neighbours.</summary>
        static void Others(Pro p)
        {
            for (int q = 2; q <= 9; q++)
            {
                if (q == p.Position) continue; double inn; p.Innings.TryGetValue(q, out inn); int m = p.Position;
                int usual = m >= 7 && q >= 7 ? 3 : m >= 3 && m <= 6 && q >= 3 && q <= 6 ? (m == 3 || q == 3 ? 2 : 3) : 1; p.P.F[0x62 + q] = (byte)Math.Max(usual, inn >= 280 ? 6 : inn >= 100 ? 5 : inn >= 40 ? 4 : inn >= 12 ? 3 : 1);
            }
        }

        // ---------- pitching ----------
        static void Pitching(League l, Pro[] who)
        {
            var n = l.PitchNorm; double ip = n.G("inningsPitched"), bb = 9 * Per(n.G("baseOnBalls"), ip), fipAll = Fip(n, 0, 0); var starts = who.Where(p => p.Pitch.G("gamesStarted") >= 10 && p.Pitch.G("gamesStarted") >= .95 * p.Pitch.G("gamesPlayed")).ToArray(); double usual = starts.Length > 5 ? Per(starts.Sum(p => p.IP), starts.Sum(p => p.Pitch.G("gamesPlayed"))) : 5.4;
            var top = Sorted(who.Select(Fast)); var graded = new List<KeyValuePair<double, Action<int>>>();
            foreach (var p in who)
            {
                var h = p.Pitch; var f = p.P.F; var now = p.PitchNow ?? h; double g = h.G("gamesPlayed"), gs = h.G("gamesStarted"), share = Per(gs, g), w = (9 * h.G("baseOnBalls") * 3.33 / bb + 20 * 3.5) / (p.IP + 20);
                bool starter = share >= .5 || p.PitchNow != null && now.G("gamesStarted") >= .6 * now.G("gamesPlayed") && now.G("gamesStarted") >= 5; double each = Per(p.IP - (g - gs) * 1.1, gs), deep = starter ? each * 5.85 / usual : 0;
                f[0x8D] = (byte)Clamp(Math.Round(134 + (3.3 - w) * 19), 80, 200); int sta = starter ? (int)Clamp(Math.Round(142 + 30 * (deep - 5.8) + .05 * (now.G("inningsPitched") * 1.12 - 150)), 90, 185) : gs >= 3 && share >= .12 ? (int)Clamp(70 + 60 * share, 75, 110) : (int)Clamp(Math.Round(34 + 6 * Per(p.IP, g)), 36, 60); f[0x8E] = (byte)sta;
                double mph = Fast(p); if (double.IsNaN(mph)) mph = top.Length > 0 ? top[(int)(top.Length * .35)] : 92; p.P.SetSpeed((int)Clamp(Math.Round((mph + 3) * 1.609344), 120, 170)); p.Savant["heat"] = Rank(top, mph);
                if (p.PitchNow != null && now.G("inningsPitched") > 0) Word(f, 0xE1, (int)Clamp(Math.Round(900 * now.G("earnedRuns") / now.G("inningsPitched")), 0, 9999));
                p.Role = starter ? 0 : 3; f[0x6C] = (byte)(starter ? 7 : 0); f[0x6D] = (byte)(starter ? 0 : 7); f[0x6E] = 0;
                double fip = Fip(h, 40, fipAll + .35), v = (fipAll + .95 - fip) / 9 * (starter ? 165 : 80) + (starter ? 4 : 0); v = v * (.5 + .5 * Math.Min(1, p.IP / (starter ? 170 : 70))) - 3 * p.MinorShare; p.Value = p.TwoWay ? p.Value + Math.Max(0, v) : v; p.Savant["fip"] = -fip;
                double angle = p.S("arm_angle"); int[] form = double.IsNaN(angle) ? Three : angle >= 54 ? Over : angle >= 17 ? Three : angle >= -15 ? Side : new[] { 46 }; f[0x5F] = 0; f[0x60] = (byte)form[p.Id % form.Length];
                Arsenal(p, graded);
                f[0x76] = (byte)Clamp(7 + p.Id % 3 - (p.Field.ContainsKey(1) && p.Field[1].G("errors") >= 4 ? 1 : 0), 6, 9); f[0x77] = (byte)(p.Field.ContainsKey(1) && Per(p.Field[1].G("errors"), p.Field[1].G("chances")) > .08 ? 5 : 7);
                if (p.TwoWay) { f[0x75] = 12; Standards(f); continue; }
                f[0x71] = 0; f[0x72] = 0; f[0x73] = 16; f[0x74] = 3; f[0x75] = (byte)(8 + Math.Round(4 * p.Savant["heat"])); f[0x5D] = 0; f[0x5E] = 3; f[0xC5] = 7; Standards(f);
            }
            // How much a pitch moves: by its misses and its run value, spread the way the makers spread it.
            graded = graded.OrderBy(x => x.Key).ToList(); double[] upTo = { .2, .7, .88, .967, .992, .999, 1 }; for (int i = 0; i < graded.Count; i++) { double part = (i + .5) / graded.Count; int k = 0; while (part > upTo[k]) k++; graded[i].Value(k + 1); }
        }
        static void Standards(byte[] f) { f[0x78] = 2; f[0x79] = 2; }
        static double Fip(Line h, double more, double usual) { double ip = h.G("inningsPitched"); return ip + more <= 0 ? usual : ((13 * h.G("homeRuns") + 3 * h.G("baseOnBalls") - 2 * h.G("strikeOuts")) + more * usual) / (ip + more); }
        static double Fast(Pro p) { double best = double.NaN; foreach (string tag in new[] { "", "-before" }) { foreach (string k in new[] { "ff", "si", "fc" }) { Line x; if (p.Pitches.TryGetValue(tag + k, out x) && x.G("speed") > 60 && !(best >= x.G("speed"))) best = x.G("speed"); } if (!double.IsNaN(best)) return best; } return best; }

        static void Arsenal(Pro p, List<KeyValuePair<double, Action<int>>> graded)
        {
            var f = p.P.F; for (int i = 0x98; i <= 0xAD; i++) f[i] = 0; string tag = p.Pitches.Any(x => !x.Key.StartsWith("-") && x.Value.G("count") >= 60) ? "" : p.Pitches.Any(x => x.Key.StartsWith("-") && x.Value.G("count") > 0) ? "-before" : "";
            Func<string, Line> get = k => { Line x; return p.Pitches.TryGetValue(tag + k, out x) ? x : new Line(); }; double heat = Math.Max(get("ff").G("speed"), get("si").G("speed")), most = Math.Max(get("ff").G("use"), get("si").G("use"));
            var use = new[] { "sl", "fc", "st", "sv", "cu", "ch", "fs", "kn", "si", "ff" }.Where(k => get(k).G("use") >= 4.5).OrderByDescending(k => get(k).G("use")).ToList();
            if (use.Count == 0) { Put(f, 0, 3, 2); Put(f, 2, 14, 1); return; }   // nothing measured yet: a slider and a change-up
            int n = 0; foreach (string k in use)
            {
                if (k == "ff" || n >= 5) continue; var x = get(k); int side, type; double mph = x.G("speed");
                if (k == "si") { if (get("ff").G("use") >= x.G("use")) { side = 5; type = 2; } else { side = 4; type = 25; } }
                else if (k == "sl") { side = 0; type = mph >= 89 ? 4 : 3; } else if (k == "fc") { side = 0; type = 5; } else if (k == "st") { side = use.Contains("sl") && !use.Contains("cu") ? 1 : 0; type = side == 1 ? 10 : 3; } else if (k == "sv") { side = 1; type = 10; }
                else if (k == "cu") { side = 1; type = mph > 0 && mph < 75 ? 7 : 6; } else if (k == "ch") { side = 2; type = 14; } else if (k == "fs") { side = 2; type = 18; } else { side = 2; type = 17; }
                int at = Put(f, side, type, 1); if (at < 0) continue; n++; double sure = x.G("count") / (x.G("count") + 250);
                int slot = at; graded.Add(new KeyValuePair<double, Action<int>>(((x.G("whiff") - Usual(k)) / 9 + x.G("value") / 1.6) * sure + Math.Min(.3, x.G("use") / 100), m => f[slot + 1] = (byte)(type == 2 ? Math.Min(3, m) : m)));
            }
        }
        static double Usual(string k) { return k == "si" ? 14 : k == "fc" ? 24 : k == "cu" ? 31 : k == "kn" ? 25 : k == "ch" ? 31 : 34; }
        /// <summary>Puts a pitch on its side of the dial, or in the second place there.</summary>
        static int Put(byte[] f, int side, int type, int move)
        {
            int at = side == 5 ? 0xA2 : 0x98 + 2 * side; if (f[at] != 0) { if (side == 5 || f[at] == type) return -1; at = 0xA4 + 2 * side; if (f[at] != 0) return -1; } f[at] = (byte)type; f[at + 1] = (byte)move; return at;
        }

        // ---------- special abilities: as many players get each one as in the makers' roster, the best at the number behind it first ----------
        static readonly Dictionary<string, Ability> Skill = Info.Abilities.ToDictionary(a => a.Field.ToString("X2") + "." + a.Shift);
        static void Give(IEnumerable<Pro> from, string skill, double share, Func<Pro, double> by, int value = 1, int of = 0)
        {
            var a = Skill[skill]; var list = from.Select(p => new { p, v = by(p) }).Where(x => !double.IsNaN(x.v)).OrderByDescending(x => x.v).ThenBy(x => x.p.Id).ToArray(); int n = (int)Math.Round(share * (of > 0 ? of : list.Length));
            foreach (var x in list.Take(n)) x.p.P.Set(a, value);
        }
        static void Set(this Player p, Ability a, int v) { a.Set(p.F, v); }
        /// <summary>How much better (or worse) a player is in one situation than in another, less for few chances.</summary>
        static double Gap(Pro p, string a, string b, double few) { double[] x, y; if (!p.Splits.TryGetValue(a, out x) || !p.Splits.TryGetValue(b, out y) || x[1] < 15 || y[1] < 15) return double.NaN; double n = Math.Min(x[1], y[1]); return (x[0] - y[0]) * n / (n + few); }

        static void HitterSkills(League l, Pro[] all)
        {
            foreach (var p in all) Standards(p.P.F); var q = all.Where(p => p.PA >= 250).ToArray(); var some = all.Where(p => p.PA >= 100).ToArray(); if (q.Length == 0) return;
            Func<string, Func<Pro, double>> rate = k => p => (p.Hit.G(k) + 150 * Per(l.HitNorm.G(k), l.HitNorm.G("plateAppearances"))) / (p.PA + 150); Func<Pro, double> hr = rate("homeRuns"), bb = rate("baseOnBalls"), so = rate("strikeOuts"), hit = p => (p.Hit.G("hits") + 45) / (p.Hit.G("atBats") + 180), seen = p => Per(p.HitNow == null ? 0 : p.HitNow.G("numberOfPitches"), p.HitNow == null ? 0 : p.HitNow.G("plateAppearances"));
            Func<Func<Pro, double>, Func<Pro, double>> minus = g => p => -g(p); Func<string, Func<Pro, double>> sav = k => p => p.S(k); Func<Pro, double> run = p => p.S("run"), steal = Steals, seenOk = p => p.HitNow == null || p.HitNow.G("plateAppearances") < 100 ? double.NaN : seen(p);
            Give(q, "7C.3", .085, hit); Give(q, "7C.2", .085, hr); Give(q, "7B.7", .1, p => p.Value); Give(q, "86.4", .24, bb); Give(q, "7C.0", .2, p => p.S("oz_swing_percent")); Give(q, "7E.7", .03, p => hr(p) + (Woba(p.Hit) - .32) * .3);
            Give(q, "7F.2", .21, seenOk, 3); Give(q, "7F.2", .3, minus(seenOk)); Give(q, "7D.7", .13, minus(seenOk));
            Give(q, "7F.4", .14, hr); Give(q.Where(p => p.P.F[0x72] >= 6), "7F.4", .11, minus(hr), 3, q.Length); Give(q, "7D.4", .11, sav("pull_percent")); Give(q, "7C.5", .08, minus(sav("pull_percent")));
            Give(q.Where(p => Skill["7C.5"].Get(p.P.F) == 0), "7C.4", .1, minus(sav("pull_percent")), 1, q.Length); Give(q, "7B.0", .13, minus(so)); Give(q, "7B.2", .2, hit);
            Func<Pro, double> left = p => Gap(p, "vl", "vr", 120), clutch = p => Gap(p, "risp", "n", 120), late = p => Gap(p, "lc", "n", 60), full = p => Gap(p, "r123", "n", 12), day = p => Gap(p, "d", "n", 150);
            Give(q, "78.0", .135, left, 3); Give(q, "78.0", .02, left, 4); Give(q, "78.0", .1, minus(left), 1); Give(q, "78.0", .03, minus(left), 0); Give(q, "79.0", .16, clutch, 3); Give(q, "79.0", .05, clutch, 4); Give(q, "79.0", .11, minus(clutch), 1); Give(q, "79.0", .02, minus(clutch), 0);
            Give(q, "7F.0", .03, late); Give(q.Where(p => hr(p) > .035), "7F.0", .026, late, 2, q.Length); Give(q, "80.4", .11, p => { double[] x; return p.Splits.TryGetValue("r123", out x) && x[1] >= 8 ? (x[0] - .75) * x[1] / (x[1] + 12) : double.NaN; });
            Give(q, "83.6", .15, day); Give(q, "83.6", .03, minus(day), 3); Give(q, "83.2", .12, minus(day)); Give(q, "83.2", .04, day, 3);
            Give(q, "82.4", .3, p => hit(p) - .25 * so(p)); Give(q, "82.4", .13, p => .25 * so(p) - hit(p), 3); Give(some.Where(p => p.Hit.G("sacBunts") >= 2), "80.6", .07, p => p.Hit.G("sacBunts"), 1, q.Length); Give(some.Where(p => p.Hit.G("sacBunts") >= 5), "80.6", .02, p => p.Hit.G("sacBunts"), 2, q.Length);
            Give(q, "83.0", .26, p => run(p) + .15 * Per(p.Hit.G("groundOuts"), Math.Max(1, p.Hit.G("airOuts")))); Give(q, "83.0", .04, run, 2);
            // running
            Func<Pro, double> safe = p => p.Hit.G("stolenBases") + p.Hit.G("caughtStealing") < 15 ? double.NaN : Per(p.Hit.G("stolenBases"), p.Hit.G("stolenBases") + p.Hit.G("caughtStealing")) + .002 * p.Hit.G("stolenBases");
            Give(q, "80.2", .06, safe, 1, q.Length); Give(q, "80.2", .015, minus(safe), 3, q.Length); Give(q, "80.0", .08, p => run(p) + 4 * Per(p.Hit.G("triples"), p.PA + 50) * 10); Give(q, "80.0", .035, minus(run), 3); Give(some, "81.2", .06, steal); Give(some, "81.2", .39, minus(steal), 3); Give(q, "7D.2", .11, p => run(p) + 3 * steal(p));
            Give(some, "7C.6", .03, clutch); Give(q, "7E.4", .05, p => p.P.F[0x74] < 9 ? double.NaN : bb(p) + hit(p)); Give(q, "7E.1", .04, p => hit(p) - .4 * so(p) + bb(p));
            // fielding
            var field = some.Where(p => !p.Pitcher && p.Note != "DH").ToArray(); Func<Pro, double> glove = p => p.S("glove"), arm = p => p.S("arm"), hands = p => p.S("safe"), total = p => p.S("outs_above_average");
            Give(field, "7E.0", .33, glove); Give(field, "7C.7", .035, p => p.Position == 2 ? (glove(p) + hands(p)) * 6 : total(p)); Give(field, "7E.2", .02, p => arm(p) + (p.Position >= 7 || p.Position == 2 ? .01 : 0)); Give(field, "7E.5", .06, minus(hands)); Give(field, "81.4", .26, p => arm(p) + hands(p)); Give(field, "81.4", .1, p => -arm(p) - hands(p), 3);
            var c = field.Where(p => p.Position == 2).ToArray(); Give(c, "7A.0", .65, glove, 2); Give(c, "7A.0", .22, glove, 3); Give(c, "7D.0", .2, sav("catcher_blocking_runs")); Give(field.Where(p => p.Position == 4 || p.Position == 6), "7F.6", .15, p => glove(p) + hands(p));
            // health: games in the last three seasons
            Func<Pro, double> games = p => p.Debut > 0 && p.Debut <= l.Year - 2 ? p.Hit.G("gamesPlayed") : double.NaN; Give(q, "82.6", .05, games); Give(some, "82.6", .04, minus(games), 3);
        }

        static void PitcherSkills(League l, Pro[] all)
        {
            var q = all.Where(p => p.IP >= 50).ToArray(); if (q.Length == 0) return; var sp = q.Where(p => p.Role == 0).ToArray(); var rp = q.Where(p => p.Role != 0).ToArray();
            Func<string, Func<Pro, double>> nine = k => p => 9 * (p.Pitch.G(k) + 25 * Per(l.PitchNorm.G(k), l.PitchNorm.G("inningsPitched"))) / (p.IP + 25); Func<Func<Pro, double>, Func<Pro, double>> minus = g => p => -g(p); Func<string, string, double, Func<Pro, double>> gap = (a, b, few) => p => -Gap(p, "p " + a, "p " + b, few);
            Func<Pro, double> k9 = nine("strikeOuts"), bb = nine("baseOnBalls"), hr = nine("homeRuns"), era = nine("earnedRuns"), risp = gap("risp", "n", 120), left = p => Gap(p, "p vr", "p vl", 100) * (p.Throws == "L" ? .5 : 1), late = gap("lc", "n", 60), full = gap("r123", "n", 30), first = p => p.Role != 0 ? double.NaN : Gap(p, "p i01", "p n", 40), day = gap("d", "n", 120), heat = p => p.S("heat");
            Func<Pro, double> life = p => { Line x; return p.Pitches.TryGetValue("ff", out x) && x.G("count") >= 100 ? x.G("whiff") / 10 + x.G("value") / 2 : double.NaN; }, spin = p => p.S("fastball_avg_spin"), hard = p => { double u = 0; foreach (string k in new[] { "ff", "si" }) { Line x; if (p.Pitches.TryGetValue(k, out x)) u += x.G("use"); } return u == 0 ? double.NaN : u / 100 + heat(p); };
            Give(q, "86.5", .13, k9); Give(q, "85.4", .19, bb); Give(q, "86.0", .12, late); Give(q, "86.0", .1, minus(late), 3); Give(q, "88.4", .11, left); Give(q, "88.4", .12, minus(left), 3); Give(q, "87.6", .28, risp); Give(q, "87.6", .13, minus(risp), 3); Give(q, "84.4", .06, minus(full));
            Give(rp, "87.0", .5, p => p.Pitch.G("gamesPlayed")); Give(sp, "87.0", .1, p => p.IP); Give(q, "88.6", .07, minus(era)); Give(q, "88.6", .13, era, 3); Give(q, "87.4", .15, p => p.S("groundballs_percent")); Give(q, "87.4", .06, p => -p.S("groundballs_percent"), 3); Give(q, "88.2", .15, minus(hr)); Give(q, "88.2", .12, hr, 3);
            Give(q, "89.6", .13, spin); Give(q, "89.6", .03, minus(spin), 3); Give(q, "89.4", .29, life); Give(q, "89.4", .24, minus(life), 3); Give(q, "86.2", .24, hard); Give(q, "86.2", .04, minus(hard), 3); Give(q, "85.7", .07, p => Per(p.Pitch.G("pickoffs"), p.IP + 30)); Give(sp, "84.3", .12, first); Give(q, "84.2", .1, p => p.Role == 0 ? double.NaN : -late(p)); Give(sp, "84.0", .12, p => p.Pitch.G("completeGames") * 20 + Per(p.IP, p.Pitch.G("gamesPlayed")));
            Give(sp, "87.2", .08, p => Per(p.Pitch.G("wins"), p.Pitch.G("gamesStarted") + 10) + era(p) / 15); Give(q, "7B.7", .025, p => p.Role == 0 ? p.Value : double.NaN); Give(q, "85.3", .015, p => heat(p) + k9(p) / 10); Give(q, "83.6", .12, day); Give(q, "83.6", .03, minus(day), 3); Give(q, "83.2", .1, minus(day)); Give(q, "83.2", .03, day, 3);
            Give(q.Where(p => p.Debut > 0 && p.Debut <= l.Year - 2), "82.6", .03, p => p.IP * (p.Role == 0 ? 1 : 2.4)); Give(q.Where(p => p.Debut > 0 && p.Debut <= l.Year - 3), "82.6", .03, p => -p.IP * (p.Role == 0 ? 1 : 2.4), 3);
            foreach (var p in all) if (!p.TwoWay) Skill["81.2"].Set(p.P.F, 3);   // pitchers do not steal
        }
    }
}
