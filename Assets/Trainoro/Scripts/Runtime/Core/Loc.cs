using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// LANG-001 (DR-104): the game's texts stay English in the code. In German, every label looks its finished text up in
    /// Resources/Text/de.txt just before it is drawn: whole texts first, then patterns with {0} holes, then the parts of a joined text.
    /// </summary>
    public sealed class Loc : ITextPreprocessor
    {
        const string Pref = "trainoro.language";
        public static readonly Loc Shared = new Loc();
        static bool? _german;
        static LocTable _table;

        /// <summary>The player's choice; before that, the language of the device.</summary>
        public static bool German
        {
            get
            {
                if (_german == null)
                {
                    var saved = PlayerPrefs.GetString(Pref, "");
                    _german = saved == "" ? Application.systemLanguage == SystemLanguage.German : saved == "de";
                }
                return _german.Value;
            }
        }

        public static void Choose(bool german)
        {
            _german = german;
            PlayerPrefs.SetString(Pref, german ? "de" : "en");
            // A label parses its text again only when the text changes.
            foreach (var t in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.textPreprocessor == Shared) { var s = t.text; t.text = ""; t.text = s; }
        }

        public static string T(string text) => German ? Table.Translate(text) : text;

        static LocTable Table
        {
            get
            {
                if (_table != null) return _table;
                var file = Resources.Load<TextAsset>("Text/de");
                return _table = new LocTable(file != null ? file.text : "");
            }
        }

        public string PreprocessText(string text) => T(text);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() { _german = null; _table = null; }
    }

    /// <summary>The lookup itself, without Unity: one line per text, "english TAB german", line breaks written as \n.</summary>
    public sealed class LocTable
    {
        sealed class Pattern
        {
            public string[] lits;   // text between the holes: lits[0] {hole} lits[1] {hole} …
            public int[] holes;
            public string to;
            public bool counts;     // has a plural hole: the hole before it must be a number
            public bool[] ask;      // plural holes
            public int weight;      // letters outside the holes (then length): the most exact pattern wins
        }

        const int CacheMax = 3000;
        readonly Dictionary<string, string> _exact = new Dictionary<string, string>();
        readonly Dictionary<string, string> _anyCase = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<char, List<Pattern>> _byFirst = new Dictionary<char, List<Pattern>>();
        readonly List<Pattern> _holeFirst = new List<Pattern>();
        readonly Dictionary<string, string> _cache = new Dictionary<string, string>();

        public int Count { get; private set; }

        public LocTable(string file)
        {
            foreach (var raw in file.Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                int tab = line.IndexOf('\t');
                if (tab <= 0) continue;
                string en = line.Substring(0, tab).Replace("\\n", "\n"), de = line.Substring(tab + 1).Replace("\\n", "\n");
                Count++;
                Add(en, de);
                Pieces(en, de);
                if (en.IndexOf('\n') < 0) continue;
                // Texts with several lines are often joined with others: know each line by itself too.
                string[] a = en.Split('\n'), b = de.Split('\n');
                if (a.Length != b.Length) continue;
                for (int i = 0; i < a.Length; i++) if (a[i] != "" && SameHoles(a[i], b[i])) Add(a[i], b[i]);
            }
            foreach (var l in _byFirst.Values) Sort(l);
            Sort(_holeFirst);
        }

        /// <summary>The texts between tags by themselves, for lines whose parts are met alone: "20  (small)(people here: 164)(/small)".</summary>
        void Pieces(string en, string de)
        {
            if (en.IndexOf('<') < 0 || en.IndexOf('\n') >= 0) return;
            string[] a = en.Split('<', '>'), b = de.Split('<', '>');
            if (a.Length != b.Length) return;
            for (int i = 1; i < a.Length; i += 2) if (a[i] != b[i]) return; // the same tags in the same order
            for (int i = 0; i < a.Length; i += 2) if (Letters(a[i]) > 3 && SameHoles(a[i], b[i])) Add(a[i], b[i]);
        }

        static void Sort(List<Pattern> l) => l.Sort((x, y) => y.weight.CompareTo(x.weight));

        static bool SameHoles(string a, string b)
        {
            for (int i = 0; i < 12; i++)
                if (a.Contains("{" + i + "}") != (b.Contains("{" + i + "}") || b.Contains("{" + i + "?"))) return false;
            return true;
        }

        void Add(string en, string de)
        {
            AddOne(en, de);
            // " · more" is met without its dot when a joined text is cut there.
            if (en.TrimStart(Edge) != en.TrimStart(' ') && de.TrimStart(Edge) != de.TrimStart(' ')) AddOne(en.TrimStart(Edge), de.TrimStart(Edge));
        }

        static readonly char[] Edge = { ' ', '·' };

        void AddOne(string en, string de)
        {
            string key = en.Trim(' '), to = de.Trim(' ');
            if (key == "") return;
            if (key.IndexOf('{') < 0)
            {
                if (!_exact.ContainsKey(key)) _exact[key] = to;
                if (!_anyCase.ContainsKey(key)) _anyCase[key] = to;
                return;
            }
            var lits = new List<string>(); var holes = new List<int>(); int from = 0, weight = 0;
            for (int i = 0; i < key.Length; i++)
            {
                if (key[i] != '{') continue;
                int end = key.IndexOf('}', i);
                if (end < 0 || !int.TryParse(key.Substring(i + 1, end - i - 1), out int n)) continue;
                lits.Add(key.Substring(from, i - from)); holes.Add(n); from = end + 1; i = end;
            }
            lits.Add(key.Substring(from));
            foreach (var l in lits) weight += Letters(l);
            if (weight == 0) return;
            weight = weight * 100 + Mathf.Min(99, key.Length - 3 * holes.Count); // same letters: the longer one
            var p = new Pattern { lits = lits.ToArray(), holes = holes.ToArray(), to = to, weight = weight, ask = new bool[holes.Count] };
            for (int k = 0; k < holes.Count; k++) if (to.Contains("{" + holes[k] + "?")) { p.ask[k] = true; p.counts = true; }
            if (p.lits[0] == "") _holeFirst.Add(p);
            else
            {
                if (!_byFirst.TryGetValue(p.lits[0][0], out var list)) _byFirst[p.lits[0][0]] = list = new List<Pattern>();
                list.Add(p);
            }
        }

        /// <summary>Letters outside of tags.</summary>
        static int Letters(string s)
        {
            int n = 0; bool tag = false;
            foreach (char c in s) { if (c == '<') tag = true; else if (c == '>') tag = false; else if (!tag && char.IsLetter(c)) n++; }
            return n;
        }

        public string Translate(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            if (_cache.TryGetValue(text, out var hit)) return hit;
            var r = Part(text, 0);
            if (_cache.Count >= CacheMax) _cache.Clear();
            _cache[text] = r;
            return r;
        }

        string Part(string text, int depth)
        {
            if (Letters(text) == 0 || depth > 12) return text;
            int a = 0, b = text.Length;
            while (a < b && text[a] == ' ') a++;
            while (b > a && text[b - 1] == ' ') b--;
            string core = text.Substring(a, b - a);
            string de = Core(core, depth);
            return a == 0 && b == text.Length ? de : text.Substring(0, a) + de + text.Substring(b);
        }

        string Core(string s, int depth)
        {
            if (_exact.TryGetValue(s, out var de)) return de;
            if (_anyCase.TryGetValue(s, out de)) return s == s.ToUpperInvariant() ? de.ToUpperInvariant() : de;
            if (Ordinal(s, out var number)) return number + ".";
            de = Match(s, depth, true) ?? Match(s, depth, false, 1200); // twelve letters in the right places: no doubt
            if (de != null) return de;
            int inside = Wrapped(s, out int tail);
            if (inside > 0) return s.Substring(0, inside) + Part(s.Substring(inside, tail - inside), depth + 1) + s.Substring(tail);
            // A joined text: by lines, by dots in the middle, by tags, by sentences.
            foreach (var cut in Cuts)
                if (s.IndexOf(cut, StringComparison.Ordinal) >= 0) return Split(s, cut, depth);
            int open = s.IndexOf('<');
            if (open >= 0 && s.IndexOf('>', open) > open) return Tags(s, depth);
            int stop = Sentence(s);
            if (stop > 0) return Part(s.Substring(0, stop), depth + 1) + Part(s.Substring(stop), depth + 1);
            de = Match(s, depth, false);
            if (de != null) return de;
            // KI-203: "(Blue)" by itself; the cut at ")" would leave "(Blue".
            if (s.Length > 2 && s[0] == '(' && s.IndexOf(')') == s.Length - 1) return "(" + Part(s.Substring(1, s.Length - 2), depth + 1) + ")";
            foreach (var cut in SmallCuts)
                if (s.IndexOf(cut, StringComparison.Ordinal) >= 0) return Split(s, cut, depth);
            // "bats" when the table knows "bat"; "the bat".
            if (s.StartsWith("the ", StringComparison.Ordinal)) return Core(s.Substring(4), depth + 1);
            if (s.Length > 4 && s[s.Length - 1] == 's' && _anyCase.TryGetValue(s.Substring(0, s.Length - 1), out de)) return de;
            return s;
        }

        static readonly string[] Cuts = { "\n", " · ", "  " };
        static readonly string[] SmallCuts = { ": ", ", ", " / ", " → ", " + ", " (", ")" };

        string Split(string s, string cut, int depth)
        {
            var sb = new StringBuilder(s.Length + 16);
            int from = 0;
            while (true)
            {
                int i = s.IndexOf(cut, from, StringComparison.Ordinal);
                sb.Append(Part(i < 0 ? s.Substring(from) : s.Substring(from, i - from), depth + 1));
                if (i < 0) return sb.ToString();
                sb.Append(cut); from = i + cut.Length;
            }
        }

        string Tags(string s, int depth)
        {
            var sb = new StringBuilder(s.Length + 16);
            int from = 0;
            while (from < s.Length)
            {
                int open = s.IndexOf('<', from), end = open < 0 ? -1 : s.IndexOf('>', open);
                if (end < 0) { sb.Append(Part(s.Substring(from), depth + 1)); break; }
                if (open > from) sb.Append(Part(s.Substring(from, open - from), depth + 1));
                sb.Append(s, open, end + 1 - open); from = end + 1;
            }
            return sb.ToString();
        }

        /// <summary>Where the second sentence starts, or -1.</summary>
        static int Sentence(string s)
        {
            for (int i = 1; i < s.Length - 2; i++)
                if ((s[i] == '.' || s[i] == '!' || s[i] == '?') && s[i + 1] == ' ') return i + 1;
            return -1;
        }

        static bool Ordinal(string s, out string number)
        {
            number = null;
            int n = s.Length - 2;
            if (n < 1 || n > 4) return false;
            for (int i = 0; i < n; i++) if (s[i] < '0' || s[i] > '9') return false;
            string e = s.Substring(n);
            if (e != "st" && e != "nd" && e != "rd" && e != "th") return false;
            number = s.Substring(0, n);
            return true;
        }

        string Match(string s, int depth, bool strict, int least = 0)
        {
            _byFirst.TryGetValue(s[0], out var first);
            int i = 0, j = 0;
            while (true)
            {
                Pattern a = first != null && i < first.Count ? first[i] : null, b = j < _holeFirst.Count ? _holeFirst[j] : null;
                if (a == null && b == null) return null;
                Pattern p;
                if (b == null || a != null && a.weight >= b.weight) { p = a; i++; } else { p = b; j++; }
                if (p.weight < least) return null;
                var values = Holes(p, s, strict, least);
                if (values != null) return Fill(p, values, depth);
            }
        }

        /// <summary>A text inside one pair of tags: where the inside starts and ends.</summary>
        static int Wrapped(string s, out int tail)
        {
            tail = 0;
            if (s[0] != '<' || s[s.Length - 1] != '>') return 0;
            int a = s.IndexOf('>') + 1; tail = s.LastIndexOf('<');
            if (tail <= a || s[tail + 1] != '/') return 0;
            int open = 1; // the first tag must be closed by the last one, not before
            for (int i = a; i < tail; i++)
                if (s[i] == '<') { open += s[i + 1] == '/' ? -1 : 1; if (open == 0) return 0; }
            return a;
        }

        /// <summary>What may stand in a hole: one line, whole tags; strict = no joined texts, so these are cut first.</summary>
        static bool Fits(Pattern p, int k, string v, bool strict, int least)
        {
            int tags = 0;
            for (int i = 0; i < v.Length; i++)
            {
                if (v[i] == '\n') return false;
                if (v[i] == '<' && i + 1 < v.Length) { tags += v[i + 1] == '/' ? -1 : 1; if (tags < 0) return false; }
            }
            if (tags != 0) return false;
            if (p.ask[k])
            {
                if (v.Length > 8) return false;
                foreach (char c in v) if (!char.IsLetter(c) && c != ' ') return false;
            }
            else if (p.counts && k + 1 < p.ask.Length && p.ask[k + 1] && p.lits[k + 1] != "")
            {
                if (Letters(v) > 0 || v == "") return false; // "3 day(s)", never "per day(s)"
            }
            v = v.TrimStart(Edge);
            if (least > 0 && !strict) return v.IndexOf(" · ", StringComparison.Ordinal) < 0 && v.IndexOf("  ", StringComparison.Ordinal) < 0;
            return !strict || v.IndexOf(" · ", StringComparison.Ordinal) < 0 && v.IndexOf("  ", StringComparison.Ordinal) < 0 && Sentence(v) < 0;
        }

        /// <summary>What stands in the holes when the whole text fits the pattern, else null.</summary>
        static string[] Holes(Pattern p, string s, bool strict, int least)
        {
            var lits = p.lits;
            if (!s.StartsWith(lits[0], StringComparison.Ordinal)) return null;
            string last = lits[lits.Length - 1];
            if (s.Length < lits[0].Length + last.Length || !s.EndsWith(last, StringComparison.Ordinal)) return null;
            int at = lits[0].Length, end = s.Length - last.Length;
            var values = new string[p.holes.Length];
            for (int k = 0; k < values.Length; k++)
            {
                int next;
                if (k == values.Length - 1) next = end;
                else
                {
                    if (lits[k + 1] == "" && p.ask[k + 1]) // "ball basket" + "s": the plural stands at the end of the name
                    {
                        next = k + 2 == values.Length ? end : lits[k + 2] == "" ? -1 : s.IndexOf(lits[k + 2], at, end - at, StringComparison.Ordinal);
                        if (next > at && s[next - 1] == 's') next--;
                    }
                    else if (lits[k + 1] == "") // two holes side by side: a plural s or a number for the first, the rest for the last
                    {
                        next = at;
                        if (p.ask[k]) { if (at < end && s[at] == 's') next++; }
                        else while (next < end && s[next] >= '0' && s[next] <= '9') next++;
                    }
                    else next = s.IndexOf(lits[k + 1], at, end - at, StringComparison.Ordinal);
                    if (next < 0) return null;
                }
                string v = s.Substring(at, next - at);
                if (!Fits(p, k, v, strict, least)) return null;
                values[k] = v;
                at = next + (k == values.Length - 1 ? 0 : lits[k + 1].Length);
            }
            return values;
        }

        string Fill(Pattern p, string[] values, int depth)
        {
            var sb = new StringBuilder(p.to.Length + 32);
            string to = p.to;
            for (int i = 0; i < to.Length; i++)
            {
                if (to[i] != '{') { sb.Append(to[i]); continue; }
                int end = to.IndexOf('}', i), ask = to.IndexOf('?', i, end - i);
                int hole = Array.IndexOf(p.holes, int.Parse(to.Substring(i + 1, (ask < 0 ? end : ask) - i - 1)));
                string v = hole < 0 ? "" : values[hole];
                if (ask > 0) // {1?en:} = "en" for several (the English text has its "s" there), nothing for one
                {
                    int colon = to.IndexOf(':', ask, end - ask);
                    sb.Append(v != "" ? to.Substring(ask + 1, colon - ask - 1) : to.Substring(colon + 1, end - colon - 1));
                }
                else if (Ordinal(v, out var number)) sb.Append(number).Append(sb.Length >= 6 + number.Length && sb.ToString(sb.Length - number.Length - 6, 6) == "Platz " ? "" : ".");
                else sb.Append(Part(v, depth + 1));
                i = end;
            }
            return sb.ToString();
        }
    }
}
