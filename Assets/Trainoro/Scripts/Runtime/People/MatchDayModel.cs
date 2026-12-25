using System;
using System.Text;
using Trainoro.Simulation;

namespace Trainoro
{
    /// <summary>MATCH-001: what a home league match in the tournament hall is showing right now.</summary>
    public enum MatchShowPhase { None, Arriving, Playing, Leaving }

    /// <summary>
    /// MATCH-001 (DR-061): a home league match in the club's tournament hall is shown as a 4-day event, because a game
    /// day is only seconds long: the crowd walks in on the day before, the match is played out game by game over the match
    /// day and the 2 days after it, then everyone leaves. The result toast waits until the last game has been shown.
    /// Plain rules (no scene), so they can be tested.
    /// </summary>
    public static class MatchDayModel
    {
        /// <summary>Game days before the match day on which the spectators arrive.</summary>
        public const float ArriveDays = 1f;
        /// <summary>Game days the match is played over, from the start of the match day.</summary>
        public const int PlayDays = 5; // DR-062: was 3 (longer games; a 7-day round leaves room for arrive 1 + play 5 + leave ½)
        /// <summary>Game days after the play in which everyone walks out.</summary>
        public const float LeaveDays = 0.5f;
        /// <summary>The last game ends at this share of the play, so its cheer comes before people stand up.</summary>
        public const float LastGameAt = 0.9f;

        /// <param name="now">Game time in days (day number + progress through the day).</param>
        public static MatchShowPhase Phase(float now, int matchDay)
        {
            float t = now - matchDay;
            if (t < -ArriveDays) return MatchShowPhase.None;
            if (t < 0f) return MatchShowPhase.Arriving;
            if (t < PlayDays) return MatchShowPhase.Playing;
            if (t < PlayDays + LeaveDays) return MatchShowPhase.Leaving;
            return MatchShowPhase.None;
        }

        /// <summary>Games finished by <paramref name="now"/>, of <paramref name="total"/>, spread evenly over the play.</summary>
        public static int GamesShown(float now, int matchDay, int total)
        {
            if (total <= 0) return 0;
            float share = (now - matchDay) / (PlayDays * LastGameAt);
            if (share <= 0f) return 0;
            return Math.Min(total, (int)Math.Floor(share * total + 1e-4f));
        }

        /// <summary>The result toast is due on this day (the day after the last game was shown).</summary>
        public static int ResultDay(int matchDay) => matchDay + PlayDays;

        /// <summary>
        /// Who won each game ('H' / 'A'): the match's own record, else (a loaded save) an even spread of the score in which
        /// the winner takes the last game.
        /// </summary>
        public static string Order(MatchResult r)
        {
            if (r == null) return "";
            if (!string.IsNullOrEmpty(r.Games) && Count(r.Games, 'H') == r.HomeGames && Count(r.Games, 'A') == r.AwayGames) return r.Games;
            return Spread(r.HomeGames, r.AwayGames);
        }

        /// <summary>An even sequence of <paramref name="home"/> and <paramref name="away"/> games; the side with more wins the last.</summary>
        public static string Spread(int home, int away)
        {
            home = Math.Max(0, home); away = Math.Max(0, away);
            int n = home + away;
            if (n == 0) return "";
            char winner = home >= away ? 'H' : 'A', loser = winner == 'H' ? 'A' : 'H';
            int w = Math.Max(home, away), l = n - w;
            var sb = new StringBuilder(n);
            // Spread the loser's l games over the first n − 1 places (Bresenham), the winner takes the rest and the last.
            int placed = 0;
            for (int i = 0; i < n - 1; i++)
            {
                int due = (int)Math.Floor((i + 1) * (double)l / (n - 1) + 1e-9);
                if (due > placed) { sb.Append(loser); placed++; }
                else sb.Append(winner);
            }
            sb.Append(winner);
            return sb.ToString();
        }

        /// <summary>The score after the first <paramref name="shown"/> games of <paramref name="order"/>.</summary>
        public static (int home, int away) Score(string order, int shown)
        {
            int h = 0, a = 0;
            if (order == null) return (0, 0);
            for (int i = 0; i < Math.Min(shown, order.Length); i++) { if (order[i] == 'H') h++; else a++; }
            return (h, a);
        }

        /// <summary>Spectators drawn: the expected crowd, up to the stand seats that can be reached and the figure budget.</summary>
        public static int Shown(int expected, int seats, int budget) => Math.Max(0, Math.Min(expected, Math.Min(seats, budget)));

        /// <summary>
        /// The home match to show today, if any: one played in the last <see cref="PlayDays"/> days (result known), else
        /// one tomorrow (arriving). Only while the club has a tournament hall (<see cref="Club.HasVenue"/>).
        /// </summary>
        public static bool Find(League league, Club club, int today, out int matchDay, out MatchResult result)
        {
            matchDay = 0; result = null;
            if (league == null || club == null || !club.HasVenue || !league.Started) return false;
            var results = league.Results;
            for (int i = results.Count - 1; i >= 0; i--)
            {
                var r = results[i];
                if (today - r.Day > PlayDays) break; // older than the show
                if (r.HomeId != League.Us) continue;
                if (today - r.Day < 0) continue;
                matchDay = r.Day; result = r;
                return true;
            }
            var next = league.NextOpponentPairing();
            if (next.HasValue && next.Value.home == League.Us)
            {
                int d = league.RoundDay(league.RoundsPlayed);
                if (d - today >= 0 && d - today <= ArriveDays) { matchDay = d; return true; }
            }
            return false;
        }

        /// <summary>
        /// DR-062: the usual 3-player team order A-X, B-Y, C-Z, B-X, A-Z, C-Y, B-Z, C-X, A-Y (both players change every
        /// game). Shown players only: the simulated games don't depend on it. Other team sizes: home k / n v away k % n.
        /// </summary>
        public static (int home, int away) Pairing(int k, int teamSize = 3)
        {
            if (teamSize == 3 && k >= 0) return TeamOrder[k % TeamOrder.Length];
            return (k / Math.Max(1, teamSize), k % Math.Max(1, teamSize));
        }

        static readonly (int home, int away)[] TeamOrder = { (0, 0), (1, 1), (2, 2), (1, 0), (0, 2), (2, 1), (1, 2), (2, 0), (0, 1) };

        /// <summary>
        /// MATCH-001 live scoreboard: the big line (clubs and games score) and the small line (what is on now) for the
        /// show's moment. <paramref name="order"/> is empty until the result is known (arrival day).
        /// </summary>
        public static (string top, string bottom) Board(MatchShowPhase phase, string home, string away, string order, int shown,
                                                        string[] homePlayers, string[] awayPlayers)
        {
            home = string.IsNullOrEmpty(home) ? "Home" : home;
            away = string.IsNullOrEmpty(away) ? "Visitors" : away;
            if (phase == MatchShowPhase.None) return ("", "");
            if (string.IsNullOrEmpty(order) || phase == MatchShowPhase.Arriving) return ($"{home}  v  {away}", "Match tomorrow");
            var (h, a) = Score(order, shown);
            if (shown >= order.Length)
                return ($"{home}  {h} – {a}  {away}", h > a ? "FINAL · WIN" : "FINAL · LOSS");
            var (i, j) = Pairing(shown);
            string Name(string[] list, int n) => list != null && n < list.Length && !string.IsNullOrEmpty(list[n]) ? list[n] : "?";
            return ($"{home}  {h} – {a}  {away}", $"Game {shown + 1} · {Name(homePlayers, i)} v {Name(awayPlayers, j)}");
        }

        // ---------------------------------------------------------------- Hosted tournaments (MATCH-003)

        /// <summary>
        /// A tournament the club hosts in its tournament hall, to show today: one played in the last <see cref="PlayDays"/>
        /// days (bracket known), else one tomorrow (arriving).
        /// </summary>
        public static bool FindTournament(League league, Club club, int today, out int day, out TournamentResult result)
        {
            day = 0; result = null;
            if (league == null || club == null || !club.HasVenue || !league.Started) return false;
            // REGION-001: Crown Bay's Grand Masters first (it is never within a week of a monthly tournament).
            var grand = league.LastGrandMasters;
            if (club.HostsGrandMasters)
            {
                if (grand != null && grand.Rounds.Count > 0 && today - grand.Day >= 0 && today - grand.Day <= PlayDays) { day = grand.Day; result = grand; return true; }
                int g = league.GrandMastersDay;
                if (g >= today && g - today <= ArriveDays && (grand == null || grand.Day != g)) { day = g; return true; }
            }
            var last = league.LastTournament;
            if (last != null && last.Hosted && last.Rounds != null && last.Rounds.Count > 0 && today - last.Day >= 0 && today - last.Day <= PlayDays)
            { day = last.Day; result = last; return true; }
            int next = league.NextTournamentDay(today);
            if (next < 0 || next - today > ArriveDays) return false;
            if (last != null && last.Day == next) return false; // already played today and not hosted
            day = next;
            return true;
        }

        /// <summary>"Final", "Semi-finals", "Quarter-finals", "Round of 16"… for round <paramref name="k"/> of <paramref name="rounds"/>.</summary>
        public static string RoundName(int k, int rounds)
        {
            int left = rounds - k;
            if (left <= 1) return "Final";
            if (left == 2) return "Semi-finals";
            if (left == 3) return "Quarter-finals";
            return $"Round of {1 << left}";
        }

        /// <summary>The game of round <paramref name="k"/> shown at the table: one of our players' while any is in, else the first.</summary>
        public static TournamentMatch Featured(TournamentResult t, int k)
        {
            if (t?.Rounds == null || k < 0 || k >= t.Rounds.Count || t.Rounds[k].Count == 0) return null;
            foreach (var m in t.Rounds[k]) if (m.Involves(League.Us)) return m;
            return t.Rounds[k][0];
        }

        /// <summary>MATCH-003 scoreboard lines for a hosted tournament (<paramref name="shown"/> rounds finished).</summary>
        public static (string top, string bottom) TournamentBoard(MatchShowPhase phase, string host, TournamentResult t, int shown, Func<int, string> clubName, bool grand = false)
        {
            grand |= t != null && t.Grand;
            string title = grand ? "Grand Masters" : $"{(string.IsNullOrEmpty(host) ? "Club" : host)} Open";
            if (phase == MatchShowPhase.None) return ("", "");
            if (t == null || t.Rounds == null || t.Rounds.Count == 0 || phase == MatchShowPhase.Arriving) return (title, grand ? "The world's best 16 play tomorrow" : "Tournament tomorrow");
            string Club(int id) => clubName?.Invoke(id) ?? "?";
            if (shown >= t.Rounds.Count)
                return ($"Winner: {t.WinnerName}", $"{Club(t.WinnerClubId)} · runner-up {t.RunnerUpName}");
            var m = Featured(t, shown);
            return ($"{RoundName(shown, t.Rounds.Count)} · {title}", $"{m.NameA} ({Club(m.ClubA)}) v {m.NameB} ({Club(m.ClubB)})");
        }

        static int Count(string s, char c) { int n = 0; foreach (var ch in s) if (ch == c) n++; return n; }
    }
}
