using System.Text;

namespace Trainoro.Simulation
{
    /// <summary>
    /// The player's club name: shown on the club sign outside the hall and in the league table. Plain text only
    /// (no TextMeshPro tags), 2–24 characters, single spaces.
    /// </summary>
    public static class ClubNames
    {
        public const string Default = "Trainoro TTC";
        public const int MinLength = 2, MaxLength = 24;

        /// <summary>The cleaned name, or null when nothing usable is left (empty, too short).</summary>
        public static string Clean(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            var sb = new StringBuilder(raw.Length);
            bool space = false;
            foreach (char ch in raw)
            {
                if (char.IsWhiteSpace(ch)) { space = sb.Length > 0; continue; } // line breaks / tabs become one space
                if (ch == '<' || ch == '>' || char.IsControl(ch)) continue;       // no rich-text tags, no control chars
                if (space) { sb.Append(' '); space = false; }
                sb.Append(ch);
            }
            string s = sb.ToString();
            if (s.Length > MaxLength) s = s.Substring(0, MaxLength).TrimEnd();
            return s.Length >= MinLength ? s : null;
        }
    }
}
