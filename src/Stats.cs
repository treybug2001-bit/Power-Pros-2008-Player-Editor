// Real players and their numbers: MLB's own stats service, Baseball Savant and, for portraits, ESPN. Everything is kept on disk so nothing is asked for twice.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace PlayerEditor
{
    /// <summary>A bit of JSON; missing parts are simply empty.</summary>
    public struct Json : IEnumerable<Json>
    {
        readonly object o; Json(object x) { o = x; }
        public static Json Parse(string s) { return new Json(new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 200 }.DeserializeObject(s)); }
        public Json this[string k] { get { var d = o as Dictionary<string, object>; object v; return d != null && d.TryGetValue(k, out v) ? new Json(v) : new Json(); } }
        public IEnumerator<Json> GetEnumerator() { var a = o as object[]; if (a != null) foreach (object x in a) yield return new Json(x); }
        IEnumerator IEnumerable.GetEnumerator() { return GetEnumerator(); }
        public IEnumerable<KeyValuePair<string, Json>> Pairs { get { var d = o as Dictionary<string, object>; if (d != null) foreach (var p in d) yield return new KeyValuePair<string, Json>(p.Key, new Json(p.Value)); } }
        public string Text { get { return o == null ? "" : Convert.ToString(o, CultureInfo.InvariantCulture); } }
        public int Int { get { return (int)Number; } }
        public double Number { get { return Num(Text); } }
        public static double Num(string s) { double d; return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d) && !double.IsNaN(d) ? d : 0; }
    }

    public class WebProblem : Exception { public WebProblem(string m) : base(m) { } }

    /// <summary>Downloads with a cache folder; several at a time, but never many.</summary>
    public class Web
    {
        public readonly string Folder; public int Fetched; volatile bool stop; readonly HashSet<HttpWebRequest> open = new HashSet<HttpWebRequest>();
        /// <summary>Ends all downloads at once.</summary>
        public bool Stop { get { return stop; } set { stop = value; if (!value) return; HttpWebRequest[] now; lock (open) now = open.ToArray(); foreach (var r in now) try { r.Abort(); } catch (Exception) { } } }
        public Web(string folder) { Folder = folder; Directory.CreateDirectory(folder); try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } catch { } ServicePointManager.DefaultConnectionLimit = 12; }
        public byte[] Bytes(string url, string file, double hours)
        {
            string path = Path.Combine(Folder, file); var f = new FileInfo(path); if (f.Exists && f.Length > 0 && (hours < 0 || (DateTime.UtcNow - f.LastWriteTimeUtc).TotalHours < hours)) return File.ReadAllBytes(path);
            string why = ""; for (int go = 0; go < 3; go++)
            {
                if (Stop) throw new OperationCanceledException(); if (go > 0) Thread.Sleep(700 * go); HttpWebRequest r = null;
                try
                {
                    r = (HttpWebRequest)WebRequest.Create(url); r.UserAgent = "roster-tool/1.0"; r.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate; r.Timeout = r.ReadWriteTimeout = 60000; lock (open) open.Add(r);
                    using (var a = (HttpWebResponse)r.GetResponse()) using (var s = a.GetResponseStream()) using (var m = new MemoryStream())
                    {
                        s.CopyTo(m); byte[] b = m.ToArray(); if (b.Length == 0) throw new WebException("empty answer"); Directory.CreateDirectory(Path.GetDirectoryName(path));
                        string t = path + "." + Guid.NewGuid().ToString("N").Substring(0, 6); File.WriteAllBytes(t, b); try { if (File.Exists(path)) File.Delete(path); File.Move(t, path); } catch (IOException) { File.Delete(t); }
                        Interlocked.Increment(ref Fetched); return b;
                    }
                }
                catch (WebException e) { if (Stop) throw new OperationCanceledException(); why = e.Message; var a = e.Response as HttpWebResponse; if (a != null && (int)a.StatusCode >= 400 && (int)a.StatusCode < 500 && (int)a.StatusCode != 429) break; }
                catch (IOException e) { if (Stop) throw new OperationCanceledException(); why = e.Message; }
                finally { lock (open) open.Remove(r); }
            }
            if (f.Exists && f.Length > 0) return File.ReadAllBytes(path);   // better old than nothing
            throw new WebProblem(new Uri(url).Host + ": " + why);
        }
        public string Text(string url, string file, double hours) { string s = Encoding.UTF8.GetString(Bytes(url, file, hours)); return s.Length > 0 && s[0] == '\uFEFF' ? s.Substring(1) : s; }

        /// <summary>Runs jobs a few at a time and hands the first failure on.</summary>
        public void All(IEnumerable<Action> jobs, int atOnce = 8)
        {
            var q = new Queue<Action>(jobs); Exception bad = null; var t = new List<Thread>();
            for (int i = 0; i < atOnce; i++) { var x = new Thread(() => { while (true) { Action a; lock (q) { if (q.Count == 0 || bad != null || Stop) return; a = q.Dequeue(); } try { a(); } catch (Exception e) { lock (q) if (bad == null) bad = e; } } }) { IsBackground = true }; x.Start(); t.Add(x); }
            foreach (var x in t) x.Join(); if (Stop) throw new OperationCanceledException(); if (bad != null) throw bad is WebProblem ? bad : new WebProblem(bad.Message);
        }
    }

    /// <summary>Counted numbers of one player (at-bats, strikeouts ...); a missing number is 0.</summary>
    public class Line : Dictionary<string, double>
    {
        public double G(string k) { double v; return TryGetValue(k, out v) ? v : 0; }
        public void Add(Line x, double weight) { foreach (var p in x) this[p.Key] = G(p.Key) + p.Value * weight; }
    }

    public class Pro
    {
        public int Id, Team, Position, Debut, Number = -1; public string First = "", Last = "", Bats = "R", Throws = "R", Note = ""; public DateTime Born;
        public Line Hit = new Line(), Pitch = new Line(), HitNow, PitchNow; public readonly Dictionary<int, double> Innings = new Dictionary<int, double>();   // weighted recent seasons, and the season itself
        public readonly Dictionary<int, Line> Field = new Dictionary<int, Line>(); public readonly Dictionary<string, double[]> Splits = new Dictionary<string, double[]>();   // situation -> OPS, plate appearances
        public readonly Dictionary<string, double> Savant = new Dictionary<string, double>(); public readonly Dictionary<string, Line> Pitches = new Dictionary<string, Line>(); public string[] Zones; public double MinorShare;
        public string PhotoUrl; public Look Look; public Player P; public bool TwoWay, Majors; public int Role = 5; public double Value; public int Slot;
        public string Name { get { return First + " " + Last; } }
        public bool Pitcher { get { return Position == 1; } }
        public double S(string k) { double v; return Savant.TryGetValue(k, out v) ? v : double.NaN; }
        public double PA { get { return Hit.G("plateAppearances"); } }
        public double IP { get { return Pitch.G("inningsPitched"); } }
    }

    public class Seat { public Pro Who; public bool Majors; public int Duty = 5, Flag; }
    public class Spot { public Pro Who; public int Position; }   // nobody: the pitcher's place in the order
    public class Club
    {
        public int Id, Number; public string Name, Short = ""; public bool American; public List<Pro> Players = new List<Pro>(); public List<Seat> Seats = new List<Seat>(); public Spot[][] Orders = { new Spot[9], new Spot[9] };   // without and with the designated hitter
        public override string ToString() { return Name; }
    }

    /// <summary>All clubs of one season with everything known about their players.</summary>
    public class League
    {
        const string Api = "https://statsapi.mlb.com/api/v1/", Savant = "https://baseballsavant.mlb.com/leaderboard/", Espn = "https://site.api.espn.com/apis/site/v2/sports/baseball/mlb/teams";
        // The game's teams 1 to 30, as MLB numbers its clubs.
        static readonly int[] Order = { 110, 111, 147, 139, 141, 145, 114, 116, 118, 142, 108, 133, 136, 140, 144, 146, 121, 143, 120, 112, 113, 117, 158, 134, 138, 109, 115, 119, 135, 137 };
        public int Year; public List<Club> Clubs = new List<Club>(); public List<Pro> FreeAgents = new List<Pro>(); public Club[] Stars = new Club[0]; public Line HitNorm = new Line(), PitchNorm = new Line(); public List<string> Missing = new List<string>();
        readonly Dictionary<int, Pro> all = new Dictionary<int, Pro>(); Web web; Action<string, double> tell; double fresh;
        public IEnumerable<Pro> Everyone { get { return Clubs.SelectMany(c => c.Players).Concat(FreeAgents); } }

        /// <summary>The last season with a meaningful number of games.</summary>
        public static int Latest { get { var n = DateTime.Now; return n.Month >= 6 ? n.Year : n.Year - 1; } }

        public static League Load(Web web, int year, Action<string, double> tell)
        {
            var l = new League { Year = year, web = web, tell = tell, fresh = year >= DateTime.Now.Year ? 20 : year >= DateTime.Now.Year - 1 ? 24 * 14 : -1 }; l.Rosters(); l.Numbers(); l.Details(); l.Photos(); return l;
        }
        Json Get(string path, string file, double hours) { return Json.Parse(web.Text(Api + path, Path.Combine(Year.ToString(), file), hours)); }

        void Rosters()
        {
            tell("Asking MLB for the 30 clubs", .01); bool now = Year == Latest;
            foreach (var t in Get("teams?sportId=1&season=" + Year + "&fields=teams,id,name,abbreviation,league", "clubs.json", fresh)["teams"]) { int k = Array.IndexOf(Order, t["id"].Int); if (k >= 0) Clubs.Add(new Club { Id = t["id"].Int, Number = k + 1, Name = t["name"].Text, Short = t["abbreviation"].Text, American = t["league"]["id"].Int == 103 }); }
            if (Clubs.Count != 30) throw new WebProblem("MLB lists " + Clubs.Count + " of the 30 clubs for " + Year + "."); Clubs = Clubs.OrderBy(c => c.Number).ToList(); int done = 0;
            const string want = "&hydrate=person&fields=roster,person,id,firstName,lastName,useName,useLastName,primaryNumber,birthDate,batSide,code,pitchHand,primaryPosition,mlbDebutDate,jerseyNumber,position,status";
            web.All(Clubs.Select(c => (Action)(() =>
            {
                var r = Get("teams/" + c.Id + "/roster?rosterType=40Man" + (now ? "" : "&date=" + Year + "-09-20") + want, "roster-" + c.Id + ".json", now ? fresh : -1)["roster"].ToArray();
                lock (all) { foreach (var x in r) { var p = Person(x["person"]); if (p == null || all.ContainsKey(p.Id)) continue; int n; if (int.TryParse(x["jerseyNumber"].Text, out n) && n >= 0 && n < 1000) p.Number = n; p.Team = c.Number; all[p.Id] = p; c.Players.Add(p); } tell("Rosters: " + ++done + " of 30", .01 + .06 * done / 30); }
            })));
        }
        static Pro Person(Json x)
        {
            var p = new Pro { Id = x["id"].Int, First = Or(x["useName"].Text, x["firstName"].Text), Last = Or(x["useLastName"].Text, x["lastName"].Text), Bats = Or(x["batSide"]["code"].Text, "R"), Throws = Or(x["pitchHand"]["code"].Text, "R") }; if (p.Id == 0 || p.Last.Length == 0) return null;
            DateTime d; p.Born = DateTime.TryParse(x["birthDate"].Text, CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d : new DateTime(1998, 6, 15); p.Debut = DateTime.TryParse(x["mlbDebutDate"].Text, CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d.Year : 0;
            string c = x["primaryPosition"]["code"].Text; p.TwoWay = c == "Y"; int k; p.Position = p.TwoWay ? 1 : int.TryParse(c, out k) && k >= 1 && k <= 10 ? k : c == "O" ? 8 : c == "I" ? 4 : 10; int n; if (int.TryParse(x["primaryNumber"].Text, out n) && n >= 0 && n < 1000) p.Number = n; return p;
        }
        static string Or(string a, string b) { return a.Length > 0 ? a : b; }

        const string HitWant = "atBats,hits,doubles,triples,homeRuns,strikeOuts,baseOnBalls,hitByPitch,plateAppearances,stolenBases,caughtStealing,gamesPlayed,groundOuts,airOuts,sacBunts,sacFlies,rbi,numberOfPitches", PitchWant = "inningsPitched,gamesPlayed,gamesStarted,baseOnBalls,strikeOuts,homeRuns,earnedRuns,hits,saves,wins,strikes,numberOfPitches,groundOuts,airOuts,pickoffs,battersFaced,completeGames,stolenBases,caughtStealing";
        Dictionary<int, Line> Season(string group, int year, int sport)
        {
            var r = new Dictionary<int, Line>(); string want = group == "hitting" ? HitWant : PitchWant; double keep = year == Year ? fresh : year < DateTime.Now.Year ? -1 : 20;
            foreach (var s in Get("stats?stats=season&group=" + group + "&season=" + year + "&sportIds=" + sport + "&playerPool=ALL&limit=9000&fields=stats,splits,stat,player,id," + want, group + "-" + sport + "-" + year + ".json", keep)["stats"].SelectMany(x => x["splits"]))
            { int id = s["player"]["id"].Int; Line l; if (!r.TryGetValue(id, out l)) r[id] = l = new Line(); foreach (var p in s["stat"].Pairs) l[p.Key] = l.G(p.Key) + (p.Key == "inningsPitched" ? Thirds(p.Value.Number) : p.Value.Number); } return r;
        }
        /// <summary>"6.2" innings means six and two thirds.</summary>
        static double Thirds(double x) { double i = Math.Floor(x); return i + Math.Round((x - i) * 10) / 3; }

        void Numbers()
        {
            var hit = new Dictionary<int, Line>[3]; var pit = new Dictionary<int, Line>[3]; var minorHit = new Dictionary<int, Line>[4]; var minorPit = new Dictionary<int, Line>[4]; var field = new Json[3]; int done = 0; var jobs = new List<Action>(); Action step = () => { lock (all) tell("Season numbers: " + ++done + " of 18", .07 + .13 * done / 18); };
            for (int i = 0; i < 3; i++) { int k = i; jobs.Add(() => { hit[k] = Season("hitting", Year - k, 1); step(); }); jobs.Add(() => { pit[k] = Season("pitching", Year - k, 1); step(); }); jobs.Add(() => { field[k] = Get("stats?stats=season&group=fielding&season=" + (Year - k) + "&sportIds=1&playerPool=ALL&limit=9000&fields=stats,splits,stat,innings,errors,chances,position,code,player,id", "fielding-" + (Year - k) + ".json", k == 0 ? fresh : -1); step(); }); }
            for (int i = 0; i < 4; i++) { int k = i, y = Year - i / 2, sport = 11 + i % 2; if (y == 2020) { minorHit[k] = minorPit[k] = new Dictionary<int, Line>(); continue; } jobs.Add(() => { minorHit[k] = Season("hitting", y, sport); step(); }); jobs.Add(() => { minorPit[k] = Season("pitching", y, sport); step(); }); }
            web.All(jobs, 6); double[] w = { 1, .8, .6 };
            foreach (var l in hit[0].Where(x => x.Value.G("plateAppearances") >= 30)) HitNorm.Add(l.Value, 1); foreach (var l in pit[0]) PitchNorm.Add(l.Value, 1);
            // Regulars nobody has under contract right now are the free agents.
            if (Year == Latest)
            {
                var free = hit[0].Where(x => x.Value.G("plateAppearances") >= 120).Select(x => new KeyValuePair<int, double>(x.Key, x.Value.G("plateAppearances") / 600)).Concat(pit[0].Where(x => x.Value.G("inningsPitched") >= 25).Select(x => new KeyValuePair<int, double>(x.Key, x.Value.G("inningsPitched") / 120))).Where(x => !all.ContainsKey(x.Key)).GroupBy(x => x.Key).Select(g => new KeyValuePair<int, double>(g.Key, g.Max(x => x.Value))).OrderByDescending(x => x.Value).Take(100).Select(x => x.Key).ToArray();
                if (free.Length > 0) foreach (var x in Get("people?personIds=" + string.Join(",", free) + "&fields=people,id,firstName,lastName,useName,useLastName,primaryNumber,birthDate,batSide,code,pitchHand,primaryPosition,mlbDebutDate,active", "free.json", fresh)["people"]) { var p = Person(x); if (p != null && x["active"].Text != "False" && !all.ContainsKey(p.Id)) { all[p.Id] = p; FreeAgents.Add(p); } }
            }
            // A line from the high minors, cut down to what it is worth in the majors.
            Func<Line, int, bool, Line> worth = (l, k, h) => { bool aa = k % 2 == 1; var r = new Line(); r.Add(l, 1); Action<string, double> cut = (n, f) => r[n] = r.G(n) * f; if (h) { cut("hits", aa ? .84 : .88); cut("doubles", aa ? .78 : .84); cut("triples", .7); cut("homeRuns", aa ? .56 : .66); cut("strikeOuts", aa ? 1.22 : 1.12); cut("baseOnBalls", aa ? .75 : .84); cut("stolenBases", .7); } else { cut("baseOnBalls", aa ? 1.2 : 1.08); cut("strikeOuts", aa ? .76 : .85); cut("homeRuns", aa ? 1.5 : 1.25); cut("earnedRuns", aa ? 1.35 : 1.2); } return r; };
            foreach (var p in all.Values)
            {
                Line l; for (int i = 0; i < 3; i++) { if (hit[i].TryGetValue(p.Id, out l)) p.Hit.Add(l, w[i]); if (pit[i].TryGetValue(p.Id, out l)) p.Pitch.Add(l, w[i]); }
                hit[0].TryGetValue(p.Id, out p.HitNow); pit[0].TryGetValue(p.Id, out p.PitchNow); double had = p.Pitcher ? p.IP / 60 : p.PA / 350, before = p.Pitcher ? p.IP : p.PA;
                if (had < 1) for (int i = 0; i < 4; i++) { double f = (1 - had) * (i < 2 ? .7 : .45); if (!p.Pitcher && minorHit[i].TryGetValue(p.Id, out l)) p.Hit.Add(worth(l, i, true), f); if (p.Pitcher && minorPit[i].TryGetValue(p.Id, out l)) p.Pitch.Add(worth(l, i, false), f); }
                double after = p.Pitcher ? p.IP : p.PA; p.MinorShare = after > 0 ? 1 - before / after : 1;
            }
            for (int i = 0; i < 3; i++) foreach (var s in field[i]["stats"].SelectMany(x => x["splits"]))
            { Pro p; int at = s["position"]["code"].Int; if (!all.TryGetValue(s["player"]["id"].Int, out p) || at < 1 || at > 9) continue; double inn = Thirds(s["stat"]["innings"].Number); double v; p.Innings.TryGetValue(at, out v); p.Innings[at] = v + inn * w[i]; Line f; if (!p.Field.TryGetValue(at, out f)) p.Field[at] = f = new Line(); f["errors"] = f.G("errors") + s["stat"]["errors"].Number * w[i]; f["chances"] = f.G("chances") + s["stat"]["chances"].Number * w[i]; }
        }

        // ---------- splits, Statcast, hot zones ----------
        void Details()
        {
            int done = 0, of = 13 + (all.Count + 99) / 100; Action step = () => { lock (all) tell("Splits, Statcast and hot zones: " + ++done + " of " + of, .2 + .2 * done / of); }; var jobs = new List<Action>();
            foreach (string g in new[] { "hitting", "pitching" }) { string group = g; jobs.Add(() => {
                foreach (var s in Get("stats?stats=statSplits&group=" + group + "&season=" + Year + "&sportIds=1&playerPool=ALL&limit=20000&sitCodes=vl,vr,risp,d,n,r123,lc,i01&fields=stats,splits,stat,ops,plateAppearances,battersFaced,player,id,split,code", "splits-" + group + ".json", fresh)["stats"].SelectMany(x => x["splits"]))
                { Pro p; if (!all.TryGetValue(s["player"]["id"].Int, out p) || p.Pitcher != (group == "pitching") && !p.TwoWay) continue; double n = Math.Max(s["stat"]["plateAppearances"].Number, s["stat"]["battersFaced"].Number); lock (p) p.Splits[(group == "pitching" ? "p " : "") + s["split"]["code"].Text] = new[] { s["stat"]["ops"].Number, n }; }
                step(); }); }
            // file, address, id column, columns to keep
            string y = Year.ToString(), was = (Year - 1).ToString();
            Action<string, string, string, string> table = (file, url, id, keep) => jobs.Add(() =>
            {
                try { foreach (var r in Csv(web.Text(Savant + url, Path.Combine(y, file + ".csv"), fresh))) { Pro p; int k; if (!int.TryParse(Cell(r, id), out k) || !all.TryGetValue(k, out p)) continue; foreach (string c in keep.Split(' ')) { string v = Cell(r, c); if (v.Length > 0) lock (p) if (!(file.EndsWith("before") && p.Savant.ContainsKey(c))) p.Savant[c] = Json.Num(v); } } }
                catch (WebProblem e) { lock (Missing) Missing.Add(file + " (" + e.Message + ")"); } step();
            });
            table("sprint", "sprint_speed?year=" + y + "&position=&team=&min=0&csv=true", "player_id", "sprint_speed"); table("arm", "arm-strength?type=player&year=" + y + "&minThrows=1&pos=&team=&csv=true", "player_id", "arm_overall");
            table("range", "outs_above_average?type=Fielder&startYear=" + was + "&endYear=" + y + "&split=no&team=&range=year&min=1&pos=&roles=&viz=hide&csv=true", "player_id", "outs_above_average"); table("throws", "poptime?year=" + y + "&team=&min2b=1&min3b=0&csv=true", "entity_id", "maxeff_arm_2b_3b_sba pop_2b_sba");
            table("framing", "catcher-framing?type=catcher&seasonStart=" + was + "&seasonEnd=" + y + "&team=&min=1&sortColumn=rv_tot&sortDirection=desc&csv=true", "id", "rv_tot"); table("blocking", "catcher-blocking?game_type=Regular&n=1&season_end=" + y + "&season_start=" + was + "&split=no&team=&type=Cat&with_team_only=1&csv=true", "player_id", "catcher_blocking_runs");
            table("batting", "custom?year=" + y + "&type=batter&filter=&min=1&selections=pa,pull_percent,oz_swing_percent,whiff_percent,launch_angle_avg&csv=true", "player_id", "pull_percent oz_swing_percent launch_angle_avg"); table("pitching", "custom?year=" + y + "&type=pitcher&filter=&min=1&selections=pa,arm_angle,fastball_avg_spin,groundballs_percent&csv=true", "player_id", "arm_angle fastball_avg_spin groundballs_percent");
            foreach (string yy in new[] { y, was }) { string when = yy; jobs.Add(() => {
                try
                {
                    string tag = when == y ? "" : "-before"; double hours = when == y ? fresh : -1;
                    var speed = Csv(web.Text(Savant + "pitch-arsenals?year=" + when + "&min=1&type=avg_speed&hand=&csv=true", Path.Combine(y, "speeds" + tag + ".csv"), hours)); var quality = Csv(web.Text(Savant + "pitch-arsenal-stats?type=pitcher&pitchType=&year=" + when + "&team=&min=1&csv=true", Path.Combine(y, "pitches" + tag + ".csv"), hours));
                    Func<string, string, Line> at = (id, kind) => { Pro p; int k; if (!int.TryParse(id, out k) || !all.TryGetValue(k, out p)) return null; lock (p) { Line l; if (!p.Pitches.TryGetValue(tag + kind, out l)) p.Pitches[tag + kind] = l = new Line(); return l; } };
                    foreach (var r in speed) foreach (var c in r.Where(c => c.Key.EndsWith("_avg_speed") && c.Value.Length > 0)) { var l = at(Cell(r, "pitcher"), c.Key.Substring(0, 2)); if (l != null) l["speed"] = Json.Num(c.Value); }
                    foreach (var r in quality) { string kind = Cell(r, "pitch_type").ToLowerInvariant(); if (kind == "kc" || kind == "cs") kind = "cu"; if (kind == "fo") kind = "fs"; if (kind.Length == 0) continue; var l = at(Cell(r, "player_id"), kind); if (l == null) continue; l["use"] = l.G("use") + Json.Num(Cell(r, "pitch_usage")); l["count"] = l.G("count") + Json.Num(Cell(r, "pitches")); l["value"] = Json.Num(Cell(r, "run_value_per_100")); l["whiff"] = Json.Num(Cell(r, "whiff_percent")); }
                }
                catch (WebProblem e) { lock (Missing) Missing.Add("pitch types " + when + " (" + e.Message + ")"); } step(); }); }
            jobs.Add(() => { try { foreach (var r in Csv(web.Text("https://baseballsavant.mlb.com/visuals/batting-stance?year=" + y + "&csv=true", Path.Combine(y, "stance.csv"), fresh))) { Pro p; int k; if (int.TryParse(Cell(r, "id"), out k) && all.TryGetValue(k, out p) && Cell(r, "avg_stance_angle").Length > 0) lock (p) p.Savant["stance"] = Json.Num(Cell(r, "avg_stance_angle")); } } catch (WebProblem) { } step(); });
            foreach (var g in all.Values.OrderBy(p => p.Id).Where(p => (!p.Pitcher || p.TwoWay) && p.HitNow != null && p.HitNow.G("plateAppearances") >= 100).Select((p, i) => new { p, i }).GroupBy(x => x.i / 100))
            {
                var part = g.Select(x => x.p).ToArray(); int n = g.Key; jobs.Add(() =>
                {
                    foreach (var x in Get("people?personIds=" + string.Join(",", part.Select(p => p.Id)) + "&hydrate=stats(group=[hitting],type=[hotColdZones],season=" + Year + ")&fields=people,id,stats,splits,stat,name,zones,zone,temp,value", "zones-" + n + "-" + part[0].Id + ".json", fresh)["people"])
                    { var z = x["stats"].SelectMany(s => s["splits"]).Select(s => s["stat"]).Where(s => s["name"].Text == "battingAverage").SelectMany(s => s["zones"]).Where(q => q["zone"].Int >= 1 && q["zone"].Int <= 9).OrderBy(q => q["zone"].Int).Select(q => q["temp"].Text).ToArray(); if (z.Length == 9) all[x["id"].Int].Zones = z; }
                    step();
                });
            }
            web.All(jobs, 6);
        }

        static string Cell(Dictionary<string, string> r, string k) { string v; return r.TryGetValue(k, out v) ? v : ""; }
        static List<Dictionary<string, string>> Csv(string text)
        {
            var r = new List<Dictionary<string, string>>(); string[] head = null; if (text.TrimStart().StartsWith("<")) throw new WebProblem("no table");
            foreach (string l in text.Split('\n')) { if (l.Trim().Length == 0) continue; var c = Cells(l.TrimEnd('\r')); if (head == null) { head = c; continue; } var d = new Dictionary<string, string>(); for (int i = 0; i < Math.Min(c.Length, head.Length); i++) d[head[i]] = c[i]; r.Add(d); } return r;
        }
        static string[] Cells(string l) { var r = new List<string>(); var b = new StringBuilder(); bool q = false; foreach (char c in l) { if (c == '"') q = !q; else if (c == ',' && !q) { r.Add(b.ToString()); b.Clear(); } else b.Append(c); } r.Add(b.ToString()); return r.ToArray(); }

        // ---------- portraits ----------
        /// <summary>ESPN's rosters give a portrait's address; players are matched by birthday and name.</summary>
        void Photos()
        {
            try
            {
                var ids = Json.Parse(web.Text(Espn, "espn-clubs.json", 24 * 30))["sports"].SelectMany(s => s["leagues"]).SelectMany(l => l["teams"]).Select(t => t["team"]["id"].Int).ToArray(); int done = 0; var found = new List<KeyValuePair<string, string[]>>();
                web.All(ids.Select(id => (Action)(() => { var a = Json.Parse(web.Text(Espn + "/" + id + "/roster", "espn-" + id + ".json", 24 * 5))["athletes"].SelectMany(g => g["items"]).Where(x => x["headshot"]["href"].Text.Length > 0).Select(x => new KeyValuePair<string, string[]>(x["dateOfBirth"].Text, new[] { x["fullName"].Text, x["headshot"]["href"].Text })).ToArray(); lock (found) { found.AddRange(a); tell("Looking for portraits: " + ++done + " of " + ids.Length, .4 + .05 * done / ids.Length); } })), 6);
                var by = found.Where(f => f.Key.Length >= 10).GroupBy(f => f.Key.Substring(0, 10)).ToDictionary(g => g.Key, g => g.Select(x => x.Value).ToArray()); var names = found.GroupBy(f => Plain(f.Value[0])).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.First().Value[1]);
                foreach (var p in all.Values) { string[][] c; string url; if (by.TryGetValue(p.Born.ToString("yyyy-MM-dd"), out c)) { var hit = c.FirstOrDefault(x => Plain(x[0]).Contains(Plain(p.Last))); if (hit != null) { p.PhotoUrl = hit[1]; continue; } } if (names.TryGetValue(Plain(p.Name), out url)) p.PhotoUrl = url; }
            }
            catch (WebProblem e) { Missing.Add("portraits (" + e.Message + ")"); }
            if (Year < Latest) foreach (var p in all.Values) if (p.PhotoUrl == null) p.PhotoUrl = "https://img.mlbstatic.com/mlb-photos/image/upload/w_426,q_100/v1/people/" + p.Id + "/headshot/67/current";   // of players who have left; everyone else has a picture without a face there
        }
        /// <summary>The portrait of somebody who is on no team page: found by name, and taken only if the birthday and the picture's own number fit. Null if there is none.</summary>
        public string Portrait(Pro p)
        {
            try
            {
                string name = new string(p.Name.Normalize(NormalizationForm.FormD).Where(c => c < 128).ToArray()); var hits = Json.Parse(web.Text("https://site.web.api.espn.com/apis/search/v2?type=player&limit=8&query=" + Uri.EscapeDataString(name), Path.Combine("espn-find", p.Id + ".json"), 24 * 30));
                foreach (string uid in hits["results"].SelectMany(r => r["contents"]).Select(c => c["uid"].Text).Where(u => u.StartsWith("s:1~l:10~a:")).Take(4))
                {
                    string id = uid.Substring(11); var a = Json.Parse(web.Text("https://site.web.api.espn.com/apis/common/v3/sports/baseball/mlb/athletes/" + id, Path.Combine("espn-find", "a" + id + ".json"), 24 * 30))["athlete"]; string url = a["headshot"]["href"].Text;
                    if (a["displayDOB"].Text == p.Born.Day + "/" + p.Born.Month + "/" + p.Born.Year && url.EndsWith("/" + id + ".png")) return url;
                }
            }
            catch (WebProblem) { } return null;
        }
        /// <summary>Letters only, without accents.</summary>
        public static string Plain(string s) { return new string(s.Normalize(NormalizationForm.FormD).Where(c => char.IsLetter(c) && c < 128).ToArray()).ToLowerInvariant(); }
    }
}
