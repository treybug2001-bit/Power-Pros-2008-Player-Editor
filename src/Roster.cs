// A league's roster file (game_data.pack): 1,500 players, 30 clubs with their batting orders, both All-Star teams and the free agents.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace PlayerEditor
{
    /// <summary>Chooses who plays: 25 in the majors, their jobs and the batting orders.</summary>
    public static class Teams
    {
        public static void Arrange(League l)
        {
            foreach (var c in l.Clubs) { Arrange(c, c.Players); foreach (var s in c.Seats) s.Who.Majors = s.Majors; }
            foreach (var p in l.Everyone) { var f = p.P.F; if (p.Pitcher) continue; Array.Clear(f, 0xBD, 9); }
            foreach (var c in l.Clubs) foreach (var o in c.Orders) for (int i = 0; i < 9; i++) if (o[i].Who != null) o[i].Who.P.F[0xBD + i] = 7;   // where he likes to bat
            l.Stars = new[] { true, false }.Select(al => { var c = new Club { Number = al ? 31 : 32, Name = (al ? "American" : "National") + " League All-Stars", American = al }; Arrange(c, Best(l.Clubs.Where(x => x.American == al).SelectMany(x => x.Seats).Where(s => s.Majors).Select(s => s.Who).ToArray())); return c; }).ToArray();
        }
        static IEnumerable<Pro> Best(Pro[] from)
        {
            var r = new List<Pro>(); for (int k = 2; k <= 9; k++) r.AddRange(from.Where(p => !p.Pitcher && p.Position == k).OrderByDescending(p => p.Value).Take(2)); r.AddRange(from.Where(p => p.Pitcher && p.Role == 0).OrderByDescending(p => p.Value).Take(9));
            r.AddRange(from.Where(p => p.Pitcher && p.Role != 0).OrderByDescending(p => p.Value).Take(6)); r.AddRange(from.Where(p => !r.Contains(p)).OrderByDescending(p => p.Value).Take(32 - r.Count)); return r;
        }

        static void Arrange(Club c, IEnumerable<Pro> players)
        {
            var arms = players.Where(p => p.Pitcher).OrderByDescending(p => p.Value).ToList(); var bats = players.Where(p => !p.Pitcher).OrderByDescending(p => p.Value).ToList(); bool stars = c.Number > 30;
            var start = arms.Where(p => p.Role == 0).Take(5).ToList(); if (start.Count < 5) start.AddRange(arms.Where(p => !start.Contains(p)).OrderByDescending(p => p.Pitch.G("gamesStarted") * 10 + p.P.F[0x8E]).Take(5 - start.Count).ToArray());
            var pen = arms.Where(p => p.Role != 0 && !start.Contains(p)).Take(7).ToList(); if (pen.Count < 7) pen.AddRange(arms.Where(p => !start.Contains(p) && !pen.Contains(p)).Take(7 - pen.Count).ToArray());
            var hit = Hitters(bats, 25 - start.Count - pen.Count); while (start.Count + pen.Count + hit.Count < 25) { var more = arms.FirstOrDefault(p => !start.Contains(p) && !pen.Contains(p)); if (more == null) break; pen.Add(more); }

            // the pen: whoever saves games closes, the next best set up, the one who lasts longest is the long man
            var byValue = pen.OrderByDescending(p => p.Value).ToList(); var close = pen.OrderByDescending(p => (p.PitchNow == null ? 0 : p.PitchNow.G("saves")) + (byValue.IndexOf(p) == 0 ? 6 : 0)).FirstOrDefault(); var setup = byValue.Where(p => p != close).Take(2).ToList();
            var longest = pen.Where(p => p != close && !setup.Contains(p)).OrderByDescending(p => p.P.F[0x8E]).FirstOrDefault(); Func<Pro, int> duty = p => start.Contains(p) ? 0 : p == close ? 7 : setup.Contains(p) ? 6 : p == longest ? 1 : 3;
            if (close != null && !stars && close.Role != 0) { close.P.F[0x6D] = 0; close.P.F[0x6E] = 7; } foreach (var p in start) if (p.Role != 0 && !stars) { p.P.F[0x6C] = 7; p.P.F[0x8E] = Math.Max(p.P.F[0x8E], (byte)95); }

            foreach (var p in start) c.Seats.Add(new Seat { Who = p, Majors = true, Duty = 0 }); foreach (var p in pen.OrderBy(duty).ThenBy(p => p.Value)) c.Seats.Add(new Seat { Who = p, Majors = true, Duty = duty(p) }); foreach (var p in hit.OrderBy(p => p.Position).ThenByDescending(p => p.Value)) c.Seats.Add(new Seat { Who = p, Majors = true });
            var rest = players.Where(p => !start.Contains(p) && !pen.Contains(p) && !hit.Contains(p)).OrderByDescending(p => p.Value).Take(40 - c.Seats.Count).ToArray();
            foreach (var p in rest.Where(p => p.Pitcher).Concat(rest.Where(p => !p.Pitcher).OrderBy(p => p.Position))) c.Seats.Add(new Seat { Who = p, Duty = !p.Pitcher ? 5 : p.Role == 0 ? 1 : 3 });
            var two = c.Seats.Where(s => s.Majors && s.Who.TwoWay).Select(s => s.Who).ToArray(); for (int dh = 0; dh < 2; dh++) c.Orders[dh] = Order(hit, dh == 1 ? two : new Pro[0], dh == 1);
        }

        static List<Pro> Hitters(List<Pro> bats, int n)
        {
            var r = bats.Where(p => p.Position == 2).Take(2).ToList(); foreach (var p in bats) { if (r.Count >= n) break; if (!r.Contains(p) && p.Position != 2) r.Add(p); } foreach (var p in bats) { if (r.Count >= n) break; if (!r.Contains(p)) r.Add(p); }
            for (int k = 3; k <= 9; k++)   // somebody for every position
            {
                if (r.Any(p => p.P.F[0x62 + k] >= 5)) continue; var able = bats.FirstOrDefault(p => !r.Contains(p) && p.P.F[0x62 + k] >= 5); if (able == null) continue;
                var least = r.Where(p => p.Position != 2 && Enumerable.Range(3, 7).All(j => p.P.F[0x62 + j] < 5 || r.Any(o => o != p && o.P.F[0x62 + j] >= 5))).OrderBy(p => p.Value).FirstOrDefault(); if (least != null) { r.Remove(least); r.Add(able); }
            }
            return r;
        }

        static readonly double[] Fit = { -90, -60, -45, -22, -14, -7, -3, 0 };
        /// <summary>The best eight or nine and who stands where: every way of filling the positions is weighed.</summary>
        static Spot[] Order(List<Pro> hit, Pro[] onlyBat, bool dh)
        {
            int slots = dh ? 9 : 8, full = (1 << slots) - 1; var who = hit.Concat(onlyBat).ToArray(); var best = new double[who.Length + 1][]; var from = new int[who.Length + 1][];
            for (int i = 0; i <= who.Length; i++) { best[i] = Enumerable.Repeat(double.NegativeInfinity, full + 1).ToArray(); from[i] = Enumerable.Repeat(-1, full + 1).ToArray(); } best[0][0] = 0;
            for (int i = 0; i < who.Length; i++) for (int m = 0; m <= full; m++)
                {
                    if (double.IsNegativeInfinity(best[i][m])) continue; if (best[i][m] > best[i + 1][m]) { best[i + 1][m] = best[i][m]; from[i + 1][m] = -1; }
                    var p = who[i]; for (int s = 0; s < slots; s++) { if ((m >> s & 1) != 0 || i >= hit.Count && s != 8) continue; double g = p.S("glove"), v = best[i][m] + p.S("bat") + 100 + (s == 8 ? 0 : Fit[p.P.F[0x64 + s] & 7] + ((double.IsNaN(g) ? .3 : g) - .42) * 16); int t = m | 1 << s; if (v > best[i + 1][t]) { best[i + 1][t] = v; from[i + 1][t] = s; } }
                }
            int at = full; for (int m = 0; m <= full; m++) if (double.IsNegativeInfinity(best[who.Length][at]) || Bits(m) > Bits(at) && !double.IsNegativeInfinity(best[who.Length][m])) at = m;
            var team = new List<Spot>(); for (int i = who.Length; i > 0; i--) { int s = from[i][at]; if (s < 0) continue; team.Add(new Spot { Who = who[i - 1], Position = s == 8 ? 10 : s + 2 }); at &= ~(1 << s); }
            // The order: someone who gets on base and runs first, the best bats next with the most power fourth, then down.
            var left = team.OrderByDescending(s => s.Who.S("woba")).ToList(); var r = new List<Spot>(); Func<IEnumerable<Spot>, Func<Pro, double>, Spot> take = (a, by) => { var s = a.OrderByDescending(x => by(x.Who)).First(); left.Remove(s); return s; };
            if (left.Count >= 8) { r.Add(take(left.Take(7).Skip(1).ToArray(), p => p.S("obp") * 5 + p.S("run") * .22)); var four = left.Take(4).ToArray(); var clean = four.OrderByDescending(x => x.Who.P.F[0x73]).First(); left.Remove(clean); var three = left[0]; left.Remove(three); r.Add(take(left.Take(2).ToArray(), p => p.S("obp"))); r.Add(three); r.Add(clean); }
            r.AddRange(left); if (!dh) r.Add(new Spot()); while (r.Count < 9) r.Add(new Spot()); return r.ToArray();
        }
        static int Bits(int m) { int n = 0; for (; m != 0; m &= m - 1) n++; return n; }
    }

    public static class Pack
    {
        public const int Size = 0x43EA0; const int Orders = 0x40760, Free = 0x41060, Rosters = 0x416A0, Slots = 1500; public const int Most = 1497;
        static readonly byte[] Unused = Hex("00000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000007ff800000000000000000001850000000000000000000000000000000000000000000000000000140000000000000000000000001ff80fffff000fffec0000000000000000000000000000000000000000000000000000000000000000000");
        static byte[] Hex(string s) { var r = new byte[s.Length / 2]; for (int i = 0; i < r.Length; i++) r[i] = Convert.ToByte(s.Substring(2 * i, 2), 16); return r; }
        static int Get(byte[] d, int o) { return d[o] << 8 | d[o + 1]; }
        static void Put(byte[] d, int o, int v) { d[o] = (byte)(v >> 8); d[o + 1] = (byte)v; }

        public static byte[] Build(League l)
        {
            var d = new byte[Size]; Encoding.ASCII.GetBytes("PACKWII ").CopyTo(d, 0); d[0x17] = 0x20; for (int i = 0; i < Slots; i++) Unused.CopyTo(d, 0x20 + i * Packed.Size);
            int id = 0; Action<Pro> add = p => { if (id >= Most) throw new SaveException("A roster holds at most " + Most + " players."); p.Slot = ++id; Packed.Create(id, p.P.F).CopyTo(d, 0x20 + (id - 1) * Packed.Size); };
            foreach (var c in l.Clubs) foreach (var s in c.Seats) { s.Who.P.F[0x55] = (byte)c.Number; add(s.Who); } var free = l.FreeAgents.Take(200).ToArray(); foreach (var p in free) { p.P.F[0x55] = 0; add(p); }
            foreach (var c in l.Clubs.Concat(l.Stars))
            {
                if (c.Seats.Count > 40 || c.Seats.Count(s => s.Majors) != 25) throw new SaveException(c.Name + " needs exactly 25 players in the majors and at most 40 in all.");
                for (int k = 0; k < 2; k++) for (int i = 0; i < 9; i++) { var s = c.Orders[k][i]; if (s.Who == null) continue; int o = Orders + (c.Number - 1) * 0x48 + k * 36 + i * 4; Put(d, o, s.Who.Slot); Put(d, o + 2, s.Position << 12); }
                for (int i = 0; i < 40; i++) { int o = Rosters + (c.Number - 1) * 0x140 + i * 8; if (i < c.Seats.Count) { var s = c.Seats[i]; Put(d, o, s.Who.Slot); Put(d, o + 2, (s.Majors ? 1 : 2) << 14 | c.Number << 6); Put(d, o + 4, s.Flag); Put(d, o + 6, s.Duty << 10); } else { Put(d, o + 4, 0xF); Put(d, o + 6, 0x1400); } }
            }
            for (int i = 0; i < 200; i++) { int o = Free + i * 8; if (i < free.Length) Put(d, o, free[i].Slot); else Put(d, o + 4, 0xF); Put(d, o + 6, 0x1400); }
            return d;
        }

        /// <summary>A roster back from its file, to go on editing it.</summary>
        public static League Read(byte[] d, int year, string[] names)
        {
            if (d.Length != Size || Encoding.ASCII.GetString(d, 0, 8) != "PACKWII ") throw new SaveException("This is not a roster of MLB Power Pros 2008 (game_data.pack)."); var by = new Dictionary<int, Pro>();
            Func<int, Pro> get = id => { Pro p; if (id < 1 || id > Slots) throw new SaveException("This roster is damaged."); if (!by.TryGetValue(id, out p)) { var q = new Player(Packed.ToFields(d, 0x20 + (id - 1) * Packed.Size)); p = by[id] = new Pro { Id = -id, Slot = id, P = q, First = q.First, Last = q.Last, Position = q.F[0x62], Team = q.F[0x55] }; } return p; };
            var clubs = new List<Club>(); for (int t = 1; t <= 32; t++)
            {
                var c = new Club { Number = t, Name = t == 31 ? "American League All-Stars" : t == 32 ? "National League All-Stars" : names[t - 1], American = t <= 14 || t == 22 && year >= 2013 || t == 31 }; clubs.Add(c);
                for (int i = 0; i < 40; i++) { int o = Rosters + (t - 1) * 0x140 + i * 8, id = Get(d, o); if (id == 0) continue; var s = new Seat { Who = get(id), Majors = d[o + 2] >> 6 == 1, Flag = Get(d, o + 4), Duty = Get(d, o + 6) >> 10 }; c.Seats.Add(s); if (t <= 30) { s.Who.Majors = s.Majors; c.Players.Add(s.Who); } }
                for (int k = 0; k < 2; k++) for (int i = 0; i < 9; i++) { int o = Orders + (t - 1) * 0x48 + k * 36 + i * 4, id = Get(d, o); c.Orders[k][i] = new Spot { Who = id == 0 ? null : get(id), Position = d[o + 2] >> 4 }; }
            }
            var l = new League { Year = year, Clubs = clubs.Take(30).ToList(), Stars = clubs.Skip(30).ToArray() }; for (int i = 0; i < 200; i++) { int id = Get(d, Free + i * 8); if (id != 0) l.FreeAgents.Add(get(id)); } return l;
        }
        public static readonly string[] ClubNames = "Baltimore Orioles,Boston Red Sox,New York Yankees,Tampa Bay Rays,Toronto Blue Jays,Chicago White Sox,Cleveland Guardians,Detroit Tigers,Kansas City Royals,Minnesota Twins,Los Angeles Angels,Athletics,Seattle Mariners,Texas Rangers,Atlanta Braves,Miami Marlins,New York Mets,Philadelphia Phillies,Washington Nationals,Chicago Cubs,Cincinnati Reds,Houston Astros,Milwaukee Brewers,Pittsburgh Pirates,St. Louis Cardinals,Arizona Diamondbacks,Colorado Rockies,Los Angeles Dodgers,San Diego Padres,San Francisco Giants".Split(',');
    }

    /// <summary>A roster as a mod of the recompilation: its own folder, switched on in the launcher.</summary>
    public static class RosterMod
    {
        public const string Mark = "made-by-player-editor.txt";
        public static string PackPath(string folder) { return System.IO.Path.Combine(folder, @"project\game_data.pack"); }
        public static bool Mine(string folder) { return File.Exists(System.IO.Path.Combine(folder, Mark)); }
        /// <summary>The recompilation's mods folder that belongs to a UserData folder.</summary>
        public static string ModsFolder(string userData) { return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(userData.TrimEnd('\\')), "mods"); }
        public static bool GoodName(string n) { return n.Trim().Length > 0 && n.Length <= 60 && n.Trim() == n && !n.EndsWith(".") && n.All(c => c >= ' ' && c < 127 && "\\/:*?\"<>|".IndexOf(c) < 0); }

        public static string Toml(string name, League l, bool thatYear)
        {
            var s = new StringBuilder(); s.Append("name = \"" + name + "\"\nauthor = \"Player Editor\"\nversion = \"1\"\ndescription = \"MLB rosters of " + l.Year + ", rated from that season's statistics.\"\n");
            if (thatYear) { s.Append("start_year = " + l.Year + "\nroster_year = " + l.Year + "\n"); if (l.Year >= 2022) s.Append("dh = \"both\"\n"); if (l.Year >= 2013) s.Append("\n[divisions]\nal_west = [\"HOU\"]\n"); } return s.ToString();
        }
        public static void Save(string folder, string name, League l, bool thatYear)
        {
            if (Directory.Exists(folder) && !Mine(folder)) throw new SaveException("There is already a mod called \"" + name + "\" that this editor did not make. Choose another name."); byte[] d = Pack.Build(l);
            Directory.CreateDirectory(System.IO.Path.Combine(folder, "project")); File.WriteAllText(System.IO.Path.Combine(folder, Mark), "The Player Editor made this mod and may replace it when you save the roster again.\r\nseason=" + l.Year + "\r\n");
            string temp = PackPath(folder) + ".new"; File.WriteAllBytes(temp, d); if (File.Exists(PackPath(folder))) File.Delete(PackPath(folder)); File.Move(temp, PackPath(folder)); File.WriteAllText(System.IO.Path.Combine(folder, "mod.toml"), Toml(name, l, thatYear), new UTF8Encoding(false));
        }
        public static int Season(string folder) { foreach (string x in File.ReadAllLines(System.IO.Path.Combine(folder, Mark))) if (x.StartsWith("season=")) return int.Parse(x.Substring(7)); return League.Latest; }
    }
}
