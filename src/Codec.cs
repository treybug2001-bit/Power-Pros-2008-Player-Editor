// MLB Power Pros 2008 (Wii, RL8E54): the game's password and save formats.
// Everything here mirrors the game's own routines; "tests" in Tests.cs compares it with their output.
using System;
using System.Collections.Generic;
using System.Text;

namespace PlayerEditor
{
    /// <summary>One player as the game's list of small numbers: 0-218 go in a password, 219-231 only in the save.</summary>
    public static class Fields
    {
        public const int Password = 219, Save = 232, SaveBytes = 157;

        // Bits per field (game tables 0x80CEF51C and 0x80CEF430).
        public static readonly byte[] Width = Build();
        static byte[] Build()
        {
            var w = new List<byte>();
            for (int i = 0; i < 38; i++) { w.Add(5); w.Add(8); }                       // 00-4B three names
            w.AddRange(new byte[] { 5, 8, 3, 6, 7, 4, 1, 4, 8, 8, 2, 4, 4, 3, 4, 4, 1, 2, 8, 2, 8, 4, 4 }); // 4C-62
            for (int i = 0; i < 9; i++) w.Add(3);                                      // 63-6B positions
            w.AddRange(new byte[] { 3, 3, 3, 2, 2, 3, 4, 8, 4, 4, 4, 4, 3, 3, 3 });    // 6C-7A
            for (int i = 0; i < 20; i++) w.Add(8);                                     // 7B-8E
            w.AddRange(new byte[] { 4, 4, 7, 4, 5, 5, 7 });                            // 8F-95
            for (int i = 0; i < 12; i++) { w.Add(5); w.Add(3); }                       // 96-AD pitches
            for (int i = 0; i < 10; i++) w.Add(7);                                     // AE-B7
            w.AddRange(new byte[] { 6, 5, 4, 3, 5 });                                  // B8-BC
            for (int i = 0; i < 9; i++) w.Add(3);                                      // BD-C5
            for (int i = 0; i < 9; i++) w.Add(2);                                      // C6-CE hot zones
            w.AddRange(new byte[] { 5, 4, 5, 4, 4, 4, 5, 4, 8, 8, 8, 8 });             // CF-DA looks
            w.AddRange(new byte[] { 3, 8, 3, 8, 3, 8, 7, 8, 8, 8, 8, 8, 1 });          // DB-E7 save only
            return w.ToArray();
        }

        /// <summary>Packs fields into bytes: lowest bits first, a last partial byte right-aligned.</summary>
        public static byte[] Pack(byte[] f, int count)
        {
            var o = new List<byte>(); int acc = 0, n = 0;
            for (int i = 0; i < count; i++)
            {
                acc |= (f[i] & ((1 << Width[i]) - 1)) << n; n += Width[i];
                while (n >= 8) { o.Add((byte)acc); acc >>= 8; n -= 8; }
            }
            if (n > 0) o.Add((byte)acc);
            return o.ToArray();
        }

        public static byte[] Unpack(byte[] data, int offset, int count)
        {
            var f = new byte[Save]; int bit = 0;
            for (int i = 0; i < count; i++)
            {
                int v = 0;
                for (int k = 0; k < Width[i]; k++, bit++) v |= ((data[offset + (bit >> 3)] >> (bit & 7)) & 1) << k;
                f[i] = (byte)v;
            }
            return f;
        }
    }

    public class PasswordException : Exception { public PasswordException(string m) : base(m) { } }

    /// <summary>A password: 6-bit characters shown with the game's palette.</summary>
    public static class Password
    {
        public const int MaxLength = 156;   // what the game's input screen takes

        // Character value (0-63) -> the game's letter code (0x80D52908), and that code as text.
        static readonly ushort[] Codes = {
            0xE8,0xE7,0xDD,0xF5,0xEE,0xDE,0x43,0x09, 0x8A,0xCE,0xE1,0x53,0xCC,0x5C,0xFF,0xCD,
            0x10B,0x106,0x4F,0x3C,0x109,0xDF,0xE3,0xCF, 0x115,0xD4,0x60,0x08,0xE9,0xD1,0xE5,0x108,
            0x10E,0xEC,0xF1,0xEF,0x54,0x113,0xD0,0xED, 0x10D,0x41,0x10F,0x3F,0x103,0x3B,0xE2,0x105,
            0x102,0x64,0x8B,0xFD,0x52,0xB3,0x62,0xD2, 0xFE,0xF3,0x40,0x111,0x101,0x3D,0x5D,0xEB };
        static readonly byte[] Mix = { 0x21, 0x0B, 0x2D, 0x32, 0x3B, 0x31, 0x1A, 0x0C };

        // The screen's whole palette (84 characters), as the recompilation writes it.
        const string Palette = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz123456789+\u2212%\u00B1\u00F7=\u2260<>\u25CE$\u25B3#&\u25C7\u266A?!\u25A1\u25BD\u2606\u21D2\u21D4";
        static readonly ushort[] SymbolCodes = { 0x3B,0x3C,0x52,0x3D,0x3F,0x40,0x41,0x42,0x43,0x5C,0x4F,0x62,0x53,0x54,0x5D,0xB3,0x08,0x09,0x60,0x64,0x58,0x8A,0x8B };
        static readonly string[,] Aliases = {
            {"-","\u2212"},{"\u2013","\u2212"},{"\u2014","\u2212"},{"/","\u00F7"},{"!=","\u2260"},{"@","\u25CE"},{"\u25CB","\u25CE"},{"\u25EF","\u25CE"},
            {"^","\u25B3"},{"\u25B2","\u25B3"},{"\u25C6","\u25C7"},{"\u266B","\u266A"},{"\u25A0","\u25A1"},{"\u25BC","\u25BD"},{"*","\u2606"},{"\u2605","\u2606"},
            {"->","\u21D2"},{"\u2192","\u21D2"},{"<->","\u21D4"},{"\u2194","\u21D4"},{"0","O"} };

        static ushort CodeOf(int paletteIndex)
        {
            if (paletteIndex < 26) return (ushort)(0xDC + paletteIndex);
            if (paletteIndex < 52) return (ushort)(0xFC + paletteIndex - 26);
            if (paletteIndex < 61) return (ushort)(0xCC + paletteIndex - 52);
            return SymbolCodes[paletteIndex - 61];
        }
        static readonly char[] ValueToChar = MakeChars();
        static char[] MakeChars()
        {
            var r = new char[64];
            for (int v = 0; v < 64; v++) for (int p = 0; p < Palette.Length; p++) if (CodeOf(p) == Codes[v]) r[v] = Palette[p];
            return r;
        }
        public static ushort[] ToCodes(byte[] values) { var r = new ushort[values.Length]; for (int i = 0; i < r.Length; i++) r[i] = Codes[values[i]]; return r; }
        public static byte[] FromCodes(ushort[] codes) { var r = new byte[codes.Length]; for (int i = 0; i < r.Length; i++) r[i] = (byte)Array.IndexOf(Codes, codes[i]); return r; }

        /// <summary>Groups of 3, rows of 18, as the game and the recompilation show it. A real "!" before a real "=" gets a
        /// space between them, because the recompilation reads "!=" as one \u2260.</summary>
        public static string Format(byte[] values)
        {
            var s = new StringBuilder();
            for (int i = 0; i < values.Length; i++)
            {
                if (i > 0) s.Append(i % 18 == 0 ? "\n" : i % 3 == 0 ? " " : ValueToChar[values[i - 1]] == '!' && ValueToChar[values[i]] == '=' ? " " : "");
                s.Append(ValueToChar[values[i]]);
            }
            return s.ToString();
        }

        /// <summary>Reads characters. "!=" may mean one \u2260 or a real ! and = side by side: bit k of apart says which, for the k-th "!=".</summary>
        static byte[] Parse(string text, int apart, out int pairs)
        {
            var o = new List<byte>(); int at = 0; pairs = 0;
            while (at < text.Length)
            {
                char c = text[at];
                if (char.IsWhiteSpace(c) || c == ',' || c == '|' || c == '\uFEFF') { at++; continue; }
                int used = 0; char hit = '\0';
                if (Palette.IndexOf(c) >= 0) { used = 1; hit = c; }
                for (int i = 0; i < Aliases.GetLength(0); i++)
                    if (Aliases[i, 0].Length > used && string.CompareOrdinal(text, at, Aliases[i, 0], 0, Aliases[i, 0].Length) == 0) { used = Aliases[i, 0].Length; hit = Aliases[i, 1][0]; }
                if (hit == '\u2260' && used == 2 && (apart >> pairs++ & 1) != 0) { used = 1; hit = '!'; }
                if (used == 0) throw new PasswordException("\u201C" + c + "\u201D is not a password character.");
                int v = Array.IndexOf(ValueToChar, hit);
                if (v < 0) throw new PasswordException("\u201C" + hit + "\u201D never appears in a player password. Check that character (number " + (o.Count + 1) + ").");
                o.Add((byte)v); at += used;
            }
            if (o.Count == 0) throw new PasswordException("There is no password in that text.");
            return o.ToArray();
        }

        /// <summary>Text to player fields, trying both readings of "!=".</summary>
        public static byte[] DecodeText(string text)
        {
            int pairs; byte[] v = Parse(text, 0, out pairs);
            try { return Decode(v); }
            catch (PasswordException)
            {
                for (int apart = 1; apart < 1 << Math.Min(pairs, 6); apart++) { int p; try { return Decode(Parse(text, apart, out p)); } catch (PasswordException) { } }
                throw;
            }
        }

        static int Rotl6(int c, int s) { int t = c << s; return (t | (t >> 6)) & 63; }

        /// <summary>The checks of characters 3..n: a sum and two rotated sums.</summary>
        static void Sums(byte[] c, out int a, out int b, out int d)
        {
            a = b = d = 0;
            for (int i = 3, j = 0; i < c.Length; i++, j++) { a += c[i]; b += Rotl6(c[i], j % 6); d += Rotl6(c[i], j / 6 % 6); }
            a &= 63; b &= 63; d &= 63;
        }

        public static byte[] Encode(byte[] fields, int key)
        {
            int flag; byte[] data = Compress(Fields.Pack(fields, Fields.Password), out flag);
            int k = key % 9, bits = data.Length * 8, n = 7 + bits / 6;   // always a last character, even an empty one
            var c = new byte[n];
            for (int i = 0; i < data.Length; i++)
            {
                int m = 1 << (i & 7), x = (data[i] & m) ^ (k & m) | data[i] & ~m;
                for (int b = 0; b < 8; b++) if ((x >> (7 - b) & 1) != 0) { int at = i * 8 + b; c[6 + at / 6] |= (byte)(32 >> (at % 6)); }
            }
            c[3] = (byte)(n >> 4 & 15 | (fields[0x62] == 1 ? 16 : 0)); c[4] = (byte)(flag | n & 15); c[5] = (byte)key;
            int s0, s1, s2; Sums(c, out s0, out s1, out s2); c[0] = (byte)s0; c[1] = (byte)s1; c[2] = (byte)s2;
            for (int i = 0, r = 0, q = n / 6; i < n; i++) { c[i] = (byte)Rotl6(c[i], r); if (i % q == 0) r = (r + 1) % 6; }
            var o = new byte[n]; int pos = 0;
            for (int i = 0; i < n; i++) for (int b = 0; b < 6; b++) { o[pos] = (byte)(o[pos] << 1 | c[i] >> b & 1); pos = (pos + 1) % n; }
            for (int i = 0; i < n; i++) o[i] ^= Mix[i & 7];
            return o;
        }


        public static byte[] Decode(byte[] values)
        {
            int n = values.Length;
            if (n < 12) throw new PasswordException("That password is too short (" + n + " characters).");
            var o = new byte[n]; for (int i = 0; i < n; i++) o[i] = (byte)(values[i] ^ Mix[i & 7]);
            var c = new byte[n]; var left = new int[n]; for (int i = 0; i < n; i++) left[i] = 6;
            int pos = 0;
            for (int i = 0; i < n; i++) for (int b = 0; b < 6; b++) { left[pos]--; c[i] |= (byte)((o[pos] >> left[pos] & 1) << b); pos = (pos + 1) % n; }
            for (int i = 0, r = 0, q = n / 6; i < n; i++) { c[i] = (byte)Rotl6(c[i], (6 - r) % 6); if (i % q == 0) r = (r + 1) % 6; }
            int s0, s1, s2; Sums(c, out s0, out s1, out s2);
            int stated = (c[3] & 15) << 4 | c[4] & 15;
            if (c[0] != s0 || c[1] != s1 || c[2] != s2 || stated != n)
                throw new PasswordException("The game would refuse this password (" + n + " characters): a character is wrong, missing or extra.");
            int k = c[5] % 9, len = (n - 6) * 6 / 8; var data = new byte[len];
            for (int i = 0; i < len; i++)
            {
                int x = 0; for (int b = 0; b < 8; b++) { int at = i * 8 + b; x = x << 1 | c[6 + at / 6] >> (5 - at % 6) & 1; }
                int m = 1 << (i & 7); data[i] = (byte)((x & m) ^ (k & m) | x & ~m);
            }
            int full = 147; byte[] raw = Expand(data, c[4] & 0x30, full);
            return Fields.Unpack(raw, 0, Fields.Password);
        }

        static byte[] Compress(byte[] d, out int flag)
        {
            int zeros = 0, early = 0, m = (d.Length + 7) / 8;
            for (int i = 0; i < d.Length; i++) if (d[i] == 0) { zeros++; if (i < 40) early++; }
            var o = new List<byte>();
            if (zeros > m + 1)
            {
                flag = 0x20; o.Add((byte)m);
                for (int i = 0; i < m; i++) { int b = 0; for (int j = 0; j < 8 && i * 8 + j < d.Length; j++) if (d[i * 8 + j] == 0) b |= 1 << j; o.Add((byte)b); }
                foreach (byte b in d) if (b != 0) o.Add(b);
            }
            else if (early > 5)
            {
                flag = 0x10;
                for (int i = 0; i < 5; i++) { int b = 0; for (int j = 0; j < 8; j++) if (d[i * 8 + j] == 0) b |= 128 >> j; o.Add((byte)b); }
                for (int i = 0; i < d.Length; i++) if (i >= 40 || d[i] != 0) o.Add(d[i]);
            }
            else { flag = 0; o.AddRange(d); }
            return o.ToArray();
        }

        static byte[] Expand(byte[] c, int flag, int length)
        {
            var o = new byte[length]; int at = 0;
            try
            {
                if (flag == 0x20) { int m = c[at++]; int map = at; at += m; for (int i = 0; i < length; i++) if ((c[map + i / 8] >> (i & 7) & 1) == 0) o[i] = c[at++]; }
                else if (flag == 0x10) { at = 5; for (int i = 0; i < length; i++) if (i >= 40 || (c[i / 8] >> (7 - (i & 7)) & 1) == 0) o[i] = c[at++]; }
                else for (int i = 0; i < length; i++) o[i] = c[at++];
            }
            catch (IndexOutOfRangeException) { throw new PasswordException("That password holds too little data to be a player."); }
            return o;
        }
    }

    /// <summary>The game's letters. Name characters are 16-bit codes; the high bits are colour.</summary>
    public static class Letters
    {
        static readonly Dictionary<int, char> ToChar = new Dictionary<int, char>();
        static readonly Dictionary<char, int> ToCode = new Dictionary<char, int>();
        static Letters()
        {
            ToChar[0] = ' ';
            string other = "4.7;8?9!29-30/38'41(42)59+64="; // code followed by its character
            for (int i = 0; i < other.Length; ) { int n = 0; while (char.IsDigit(other[i])) n = n * 10 + other[i++] - '0'; ToChar[n] = other[i++]; }
            for (int i = 0; i < 10; i++) ToChar[203 + i] = (char)('0' + i);
            for (int i = 0; i < 26; i++) { ToChar[220 + i] = (char)('A' + i); ToChar[252 + i] = (char)('a' + i); }
            foreach (var p in ToChar) ToCode[p.Value] = p.Key;
        }
        public static bool Known(char c) { return ToCode.ContainsKey(c); }

        public static string Read(byte[] f, int at, int length)
        {
            var s = new StringBuilder();
            for (int i = 0; i < length; i++) { int c = (f[at + 2 * i] << 8 | f[at + 2 * i + 1]) & 0xFFF; char ch; s.Append(ToChar.TryGetValue(c, out ch) ? ch : '\u25AF'); }
            return s.ToString().TrimEnd(' ');
        }
        public static void Write(byte[] f, int at, int length, string text)
        {
            for (int i = 0; i < length; i++)
            {
                int c = 0; if (i < text.Length) ToCode.TryGetValue(text[i], out c);
                f[at + 2 * i] = (byte)(c >> 8); f[at + 2 * i + 1] = (byte)c;
            }
        }
    }
}
