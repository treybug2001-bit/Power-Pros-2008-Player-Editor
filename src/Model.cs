// What the fields mean: a player's stats, abilities, pitches and looks.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace PlayerEditor
{
    public class Option { public int Value; public string Text; public Option(int v, string t) { Value = v; Text = t; } public override string ToString() { return Text; } }

    public class Ability
    {
        public string Group, Name, Low, High; public int Field, Shift, Bits; public char Kind; // g good, b bad, n neutral switch; s good/bad pair; c list
        public Option[] Options;
        public int Get(byte[] f) { return f[Field] >> Shift & ((1 << Bits) - 1); }
        public void Set(byte[] f, int v) { int m = ((1 << Bits) - 1) << Shift; f[Field] = (byte)(f[Field] & ~m | v << Shift & m); }
    }

    public class Player
    {
        public byte[] F; public byte[] Original; public int Slot = -1; public bool InProgress, Added; public int Key, YearShift; public LifeFile Life;   // a career; and how far real birth years are from the game's 2008
        public bool Changed { get { return Added || !F.SequenceEqual(Original) || Life != null && Life.Changed; } }
        public Player(byte[] f) { F = f; Original = (byte[])f.Clone(); int s = 0; foreach (byte b in f) s = s * 31 + b; Key = (s & 0x7FFFFFFF) % 64; }

        public string Display { get { return (F[0] & 15) == 15 ? Last : Letters.Read(F, 0, 10); } }   // F00+: one of the game's stored names
        public string Last { get { return Letters.Read(F, 0x14, 14); } }
        public string First { get { return Letters.Read(F, 0x30, 14); } }
        public string FullName { get { string n = (First + " " + Last).Trim(); return n.Length > 0 ? n : Display.Length > 0 ? Display : "(no name)"; } }
        public bool Pitcher { get { return F[0x62] == 1; } }
        public string Position { get { int p = F[0x62]; return p < Info.PositionShort.Length ? Info.PositionShort[p] : "?"; } }
        public int Kmh { get { return F[0x8C] + 80; } }
        public string Summary
        {
            get
            {
                return Pitcher ? Position + "  \u00B7  " + Info.Mph(Kmh) + " mph  \u00B7  Control " + F[0x8D] + "  \u00B7  Stamina " + F[0x8E]
                               : Position + "  \u00B7  Contact " + (F[0x72] + 1) + "  \u00B7  Power " + F[0x73] + "  \u00B7  Speed " + F[0x74];
            }
        }
        public string Number
        {
            get { int digits = F[0x53] >> 2 & 3, n = (F[0x53] & 3) << 8 | F[0x54]; return n.ToString().PadLeft(digits, '0'); }
            set { int n = int.Parse(value); F[0x53] = (byte)(value.Length << 2 | n >> 8); F[0x54] = (byte)n; }
        }
        /// <summary>The fastball's strength follows the top speed, as in the game's own players.</summary>
        public void SetSpeed(int kmh)
        {
            F[0x8C] = (byte)(kmh - 80);
            F[0x96] = 1; F[0x97] = FastballStrength(kmh);
        }
        public static byte FastballStrength(int kmh) { return (byte)(kmh < 130 ? 1 : Math.Min(7, 2 + (kmh - 130) / 6)); }
        public void SetPosition(int p)
        {
            F[0x62] = (byte)p; if (p <= 9) F[0x62 + p] = 7;
            if (p == 1 && F[0x6C] + F[0x6D] + F[0x6E] == 0) F[0x6C] = 7;   // roles are 0 or 7, like the positions
        }

        public static Player New()
        {
            var f = new byte[Fields.Save];
            Letters.Write(f, 0, 10, "Player"); Letters.Write(f, 0x14, 14, "Player"); Letters.Write(f, 0x30, 14, "New");
            Set(f, 0x4C, 0x10, 0x68, 3, 1, 0, 5, 0, 8, 1, 3, 0, 0);          // the same kind of player that Success makes
            Set(f, 0x5D, 0, 9, 0, 0); f[0x62] = 7; for (int i = 0x63; i <= 0x6B; i++) f[i] = 1; f[0x69] = 7;
            Set(f, 0x71, 1, 6, 80, 7, 7, 7, 7, 2, 2, 0);
            f[0x8C] = 40; f[0x91] = 85; f[0x92] = 6; f[0x93] = 15; Set(f, 0x96, 1, 1); f[0xB8] = 0xF; f[0xBA] = 4;
            Set(f, 0xCF, 15, 8, 0, 8); f[0xDA] = 189;
            f[0x89] = 5; Clear(f); return new Player(f);
        }
        static void Set(byte[] f, int at, params byte[] v) { v.CopyTo(f, at); }
        /// <summary>No last-season numbers, as in every Success player.</summary>
        static void Clear(byte[] f) { Set(f, 0xDB, 3, 0xFF, 3, 0xFF, 3, 0xFF, 0x3F, 0xFF); }
        public static Player FromPassword(byte[] fields) { Clear(fields); return new Player(fields); }

        /// <summary>What the game would refuse, or null.</summary>
        public string Problem()
        {
            if (Display.Length == 0) return "The player needs a display name.";
            if (F[0x4E] == 0 || F[0x4F] == 0 || F[0x51] == 0) return "Fields 4E, 4F and 51 (Advanced) must not be 0.";
            if (F[0x8F] != 0) return "Field 8F (Advanced) must be 0.";
            if (F[0x62] < 1 || F[0x62] > 10) return "The player needs a main position.";
            if (F[0x74] < 1 || F[0x75] < 1 || F[0x76] < 1 || F[0x77] < 1) return "Speed, arm, fielding and error resistance must be at least 1.";
            if (F[0x92] < 1 || F[0x92] > 12 || F[0x93] < 1) return "The birthday is not a date.";
            if ((F[0x5D] << 8 | F[0x5E]) > 116) return "The batting form may be at most 116.";
            if ((F[0x5F] << 8 | F[0x60]) > 126) return "The pitching form may be at most 126.";
            foreach (var m in Info.Max) if (F[m.Key] > m.Value) return "Field " + m.Key.ToString("X2") + " (" + Info.FieldName(m.Key) + ") may be at most " + m.Value + ".";
            return null;
        }
    }

    public static class Info
    {
        public static readonly string[] PositionShort = { "?", "P", "C", "1B", "2B", "3B", "SS", "LF", "CF", "RF", "DH" };
        public static readonly string[] PositionLong = { "", "Pitcher", "Catcher", "First base", "Second base", "Third base", "Shortstop", "Left field", "Center field", "Right field", "Designated hitter" };
        public static readonly string[] HotNames = { "Up in", "Up", "Up away", "In", "Middle", "Away", "Down in", "Down", "Down away" };
        public static int Mph(int kmh) { return (int)Math.Round(kmh * 0.621371); }

        /// <summary>Highest values the game accepts (0x805EB93C) where the field could hold more.</summary>
        public static readonly Dictionary<int, int> Max = new Dictionary<int, int> { { 0x57, 11 }, { 0x59, 6 }, { 0x5A, 10 }, { 0x5B, 10 }, { 0x70, 2 }, { 0x72, 14 },
            { 0xCF, 0x15 }, { 0xD0, 13 }, { 0xD1, 0x1C }, { 0xD2, 13 }, { 0xD4, 9 }, { 0xD5, 14 }, { 0xD6, 14 }, { 0x78, 4 }, { 0x79, 4 } };

        // Grades as PowerUp shows them.
        public static string Grade(int v, int[] cuts) { for (int i = 0; i < 6; i++) if (v >= cuts[i]) return "ABCDEF"[i].ToString(); return "G"; }
        public static readonly int[] Cut15 = { 14, 12, 10, 8, 6, 4 }, CutPower = { 180, 140, 120, 100, 85, 25 }, CutControl = { 180, 155, 135, 120, 110, 100 }, CutStamina = { 150, 110, 80, 60, 30, 15 };

        public static readonly List<Ability> Abilities = MakeAbilities();
        static List<Ability> MakeAbilities()
        {
            var r = new List<Ability>(); string group = "";
            // field.shift kind name [| bad | good] or [| value=label ...]
            foreach (string raw in Table.Split('\n'))
            {
                string l = raw.Trim(); if (l.Length == 0) continue; if (l[0] == '#') { group = l.Substring(1).Trim(); continue; }
                string[] p = l.Substring(7).Split('|').Select(x => x.Trim()).ToArray();
                var a = new Ability { Group = group, Field = Convert.ToInt32(l.Substring(0, 2), 16), Shift = l[3] - '0', Kind = l[5], Name = p[0], Bits = 1 };
                if (a.Kind == 's') { a.Bits = 2; a.Low = p.Length > 1 ? p[1] : "Bad"; a.High = p.Length > 1 ? p[2] : "Good"; }
                if (a.Kind == 'c') { a.Bits = a.Field < 0x7B ? 3 : 2; a.Options = p.Skip(1).Select(x => new Option(int.Parse(x.Substring(0, x.IndexOf('='))), x.Substring(x.IndexOf('=') + 1))).ToArray(); }
                r.Add(a);
            }
            return r;
        }
        const string Table = @"
# Batting
78.0 c Against left-handers | 0=1 (worst) | 1=2 | 2=3 (normal) | 3=4 | 4=5 (best)
79.0 c Clutch hitting | 0=1 (worst) | 1=2 | 2=3 (normal) | 3=4 | 4=5 (best)
7F.0 c Walk-off hitter | 0=No | 1=Hits well | 2=Homers often | 3=Both
80.4 c Bases-loaded hitter | 0=No | 1=Hits well | 2=Homers often | 3=Both
80.6 c Bunting | 0=Normal | 1=Good | 2=Bunt master
83.0 c Infield hitter | 0=No | 1=Good | 2=Great
7F.4 s Hitting style | Slap hitter | Slugger
7F.2 s Approach | Patient | Aggressive
82.4 s Consistency
82.0 s Small ball
7C.3 g Contact hitter
7C.2 g Power hitter
7C.6 g Rally hitter
7B.2 g Hot hitter
7B.1 g Back-to-back hitter
7B.0 g Tough out
7C.5 g Push hitter
7C.4 g Spray hitter
7D.4 g Pull hitter
7D.7 g First-ball hitter
7C.1 g Good pinch hitter
86.4 g Good eye
7E.4 g Table setter
7E.1 g Refined hitter
7E.7 g Intimidating hitter
7E.6 g Sparkplug
7C.0 b Free swinger
# Running
80.2 s Stealing
80.0 s Base running
81.2 s Steal attempts | Cautious | Aggressive
7D.3 g Tough runner
7D.2 g Aggressive baserunner
7E.3 g Breaks up double plays
81.7 g Slides head first
# Fielding
81.4 s Throwing
7A.0 c Catcher skill | 0=None | 2=Good catcher | 3=Great catcher
7D.0 g Good blocker
7D.6 g Trash talker
7C.7 g Gold Glover
7E.2 g Cannon arm
7D.5 g Barehand catch
7F.7 g Spider catch
7F.6 g Pivot man
7E.0 g Aggressive fielder
7E.5 b Error prone
# General
81.0 s Morale
82.6 s Durability
83.6 s Day games
83.2 s Night games
83.4 s Rain
7B.7 g Star
# Pitching
88.6 s Consistency
88.4 s Against left-handers
87.6 s Runners in scoring position
86.0 s Poise
87.0 s Recovery
88.0 s Release
89.6 s Spin
89.4 s Fastball life
87.2 s Luck
88.2 s Pitch safety | Fat pitch | Safe pitch
87.4 s Batted balls | Fly ball | Ground ball
86.2 s Pitcher type | Breaking ball | Power
86.5 g Doctor K
86.7 g Good low pitch
86.6 g Good delivery
85.7 g Good pickoff
85.6 g Good reflexes
84.5 g Good pace
84.6 g Battler
85.2 g Poker face
85.3 g Intimidating pitcher
84.0 g Strong finisher
84.1 g Gyroball
85.1 g Shuuto spin
85.0 b Sandbag
84.4 b Poor with runners on
84.3 b Slow starter
84.2 b Choke artist
85.5 b Hothead
85.4 b Walk prone
";

        // Pitches: field of the type (movement is the next field), direction, allowed types.
        public class PitchLine { public int Field; public string Name; public Option[] Types; }
        public static readonly PitchLine[] Pitches = MakePitches();
        static PitchLine[] MakePitches()
        {
            Option none = new Option(0, "\u2013"); var r = new List<PitchLine>();
            Option[] slider = { none, new Option(3, "Slider"), new Option(4, "Hard slider"), new Option(5, "Cutter") };
            Option[] curve = { none, new Option(6, "Curveball"), new Option(7, "Slow curve"), new Option(9, "Drop curve"), new Option(10, "Slurve"), new Option(11, "Knuckle curve") };
            Option[] fork = { none, new Option(12, "Forkball"), new Option(13, "Palmball"), new Option(14, "Change-up"), new Option(15, "Circle change-up"), new Option(16, "Vertical slider"), new Option(17, "Knuckleball"), new Option(18, "Splitter"), new Option(19, "Foshball") };
            Option[] sinker = { none, new Option(20, "Sinker"), new Option(21, "Hard sinker"), new Option(22, "Screwball") };
            Option[] shuuto = { none, new Option(23, "Shuuto"), new Option(24, "Hard shuuto"), new Option(25, "Sinking fastball") };
            r.Add(new PitchLine { Field = 0xA2, Name = "Two-seamer", Types = new[] { none, new Option(2, "Two-seam fastball") } });
            string[] n = { "Slider side", "Curve side", "Downward", "Sinker side", "Shuuto side" }; Option[][] t = { slider, curve, fork, sinker, shuuto };
            for (int i = 0; i < 5; i++) { r.Add(new PitchLine { Field = 0x98 + 2 * i, Name = n[i], Types = t[i] }); r.Add(new PitchLine { Field = 0xA4 + 2 * i, Name = "  second pitch", Types = t[i] }); }
            return r.ToArray();
        }

        static Option[] List(int from, string names) { return names.Split(',').Select((x, i) => new Option(from + i, x.Trim())).ToArray(); }
        public static readonly Option[] Bats = List(0, "Right,Left,Switch"), Throws = List(0, "Right,Left"), Positions = List(1, string.Join(",", PositionLong.Skip(1))), Aptitude = List(0, "\u2013,G,F,E,D,C,B,A"),
            Accessory = List(0, "None,Black,White,Red,Dark blue,Pink,Gray,Orange,Yellow,Light blue,Green"), EarringColor = List(0, "Black,White,Red,Dark blue,Pink,Gray,Orange,Yellow,Light blue,Green"), Earring = List(0, "None,Right ear,Left ear,Both ears"),
            Bat = List(0, "Natural,Black,Natural / black,Black / natural,Red,Brown,Red / black,Style 8"), Glove = List(0, "Orange,Black,Tan,Blue,Brown,Red,Style 7"),
            HairColor = List(0, "Light blonde,Blonde,Dark blonde,Dark brown,Very light brown,Very light brown with red,Light brown,Brown,Black,Gray,Yellow,Red,Blue,Green"),
            Hair = List(0, "None,Flat (medium),Flat (long),Flat (short),Flow (medium),Flow (long),Bob,Dreadlocks,Afro,Curly (medium),Curly (short),Curly flare (extra long),Curly (long),Curly flare with sideburns (extra long),Curly (extra long),Basic,Basic with short sideburns,Basic with medium sideburns,Basic with long sideburns,Fade,Fade with short sideburns,Fade with medium sideburns"),
            FacialHair = List(0, "None,Lampshade mustache,Thin mustache,Fu Manchu,Pencil mustache with gap,Pencil mustache,Soul patch,Petite goatee,Thin petite goatee,Anchor goatee,Goatee,Rounded goatee,Goat patch,Soul patch goatee,Thick circle,Circle,Thin circle,Full,Van Dyke,Disconnected circle,Chinstrap with mustache,Chinstrap,Thick chinstrap,Klingon goatee,Klingon,Thick Klingon,Thick full,Thick full (extra long),Mutton chops"),
            Eyewear = List(0, "None,Eye black,-,Rectangle rec specs,Pointed rec specs,Oversized rec specs,Circle,Oval,Thin oval,Semi-circle,Flak jacket,Half jacket,Radar,Thin radar,Style 14").Where(x => x.Value != 2).ToArray(),
            EyewearColor = Cross("Black,Gray,Red,Blue,Gold", "clear,orange,black", " frame, ", " lens"),
            Skin = Cross("Light eyes,Brown eyes", "tone 1,tone 2,tone 3,tone 4,tone 5,tone 6", ", ", "");
        static Option[] Cross(string a, string b, string mid, string end) { var r = new List<Option>(); foreach (string x in a.Split(',')) foreach (string y in b.Split(',')) r.Add(new Option(r.Count, x + mid + y + end)); return r.ToArray(); }

        /// <summary>Names of batting and pitching forms, faces and announcer names, by number.</summary>
        public static Option[] Names(string kind, bool sort)
        {
            var r = new List<Option>(); var seen = new HashSet<int>();
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("names.csv"))
                if (s != null) using (var t = new StreamReader(s)) { string l; while ((l = t.ReadLine()) != null) { string[] p = l.Split(new[] { ',' }, 3); if (p.Length == 3 && p[0] == kind && seen.Add(int.Parse(p[1]))) r.Add(new Option(int.Parse(p[1]), p[2])); } }
            return (sort ? r.OrderBy(x => x.Text, StringComparer.OrdinalIgnoreCase) : r.OrderBy(x => x.Value)).ToArray();
        }

        public static string FieldName(int i)
        {
            if (i < 0x14) return "Display name"; if (i < 0x30) return "Last name"; if (i < 0x4C) return "First name";
            if (i >= 0x63 && i <= 0x6B) return "Aptitude " + PositionShort[i - 0x62];
            if (i >= 0x7B && i <= 0x89) return "Abilities"; if (i >= 0x96 && i <= 0xAD) return i % 2 == 0 ? "Pitch type" : "Pitch movement";
            if (i >= 0xC6 && i <= 0xCE) return "Hot zone " + HotNames[i - 0xC6].ToLower(); if (i >= 0xD7 && i <= 0xDA) return "Face";
            string n; return Known.TryGetValue(i, out n) ? n : "Unknown";
        }
        static readonly Dictionary<int, string> Known = MakeKnown();
        static Dictionary<int, string> MakeKnown()
        {
            var d = new Dictionary<int, string>();
            foreach (string x in ("4C Player id,4D Player id,51 Origin (5 = Success),52 Edited,53 Uniform number,54 Uniform number,55 Team,57 Skin and eyes,58 Bat,59 Glove,5A Right wristband,5B Left wristband,5D Batting form,5E Batting form,5F Pitching form,60 Pitching form,62 Main position,6C Starter,6D Reliever,6E Closer,6F Throws,70 Bats,71 Trajectory - 1,72 Contact - 1,73 Power,74 Run speed,75 Arm strength,76 Fielding,77 Error resistance,78 Against left-handers,79 Clutch hitting,7A Catcher skill," +
                "8C Top speed (km/h - 80),8D Control,8E Stamina,8F Must be 0,91 Birth year - 1900,92 Birth month,93 Birth day,95 Years in majors,CF Hair,D0 Hair color,D1 Facial hair,D2 Facial hair color,D3 Earrings,D4 Earring color,D5 Eyewear,D6 Eyewear color,DB Home runs,DC Home runs,DD Batting average,DE Batting average,DF RBI,E0 RBI,E1 ERA,E2 ERA,E5 Announcer name,E6 Announcer name").Split(','))
                d[Convert.ToInt32(x.Substring(0, 2), 16)] = x.Substring(3);
            return d;
        }
    }
}
