using System;
using System.Collections.Generic;
using Trainoro.Simulation;

namespace Trainoro
{
    public enum BlockKind { Warmup, Drill, ServeReceive, Game }

    /// <summary>A part of a training visit.</summary>
    public sealed class SessionBlock
    {
        public BlockKind kind;
        /// <summary>The drill played (Drill blocks; null otherwise).</summary>
        public DrillData drill;
        /// <summary>Share of the visit, 0–1.</summary>
        public float share;
        /// <summary>A drill's active player ("player" in the app's pattern) is player A (else B).</summary>
        public bool activeIsA = true;

        public string Title => kind == BlockKind.Drill && drill != null ? drill.name
            : kind == BlockKind.Warmup ? "Warm-up: crosscourt rally" : kind == BlockKind.ServeReceive ? "Serve & receive" : "Practice game";
    }

    /// <summary>One person at the table, as the planners see them.</summary>
    public sealed class TechniqueParticipant
    {
        public string name = "Player";
        public SkillLevel level;
        public PlayerFaults faults = new PlayerFaults();
        /// <summary>Serve ids this person serves (their repertoire).</summary>
        public readonly List<string> serves = new List<string>();
        /// <summary>The squad player behind this figure (faults are theirs, saved); null for members and visitors.</summary>
        public ClubPlayer player;
        public readonly TechniqueReport report = new TechniqueReport();
        /// <summary>The last serves (for "not three times in a row").</summary>
        internal string lastServe, lastServe2;
        /// <summary>MATCH-006: how they play a coached match: attacking, defending, or everything to the backhand.</summary>
        public MatchTactic way;
    }

    /// <summary>
    /// TECH-002: plans a pair's visit to a table: warm-up, one or two drills from the Trainoro app's catalog, serve &amp;
    /// receive practice, a practice game. Drills are weighted by need (they train a focus of a fault the players have),
    /// by neglect (not done recently) and fit (setup and difficulty). Plain C#, seeded, testable.
    /// </summary>
    public static class SessionPlanner
    {
        static readonly List<DrillData> Candidates = new List<DrillData>();
        static readonly List<float> Weights = new List<float>();

        public static SkillLevel LevelFromSkill(float skill) => skill >= 60f ? SkillLevel.Advanced : skill >= 30f ? SkillLevel.Intermediate : SkillLevel.Beginner;

        /// <summary>A member's or visitor's level, weighted by the hall's reputation (0–100): better clubs, better players.</summary>
        public static SkillLevel RollMemberLevel(SimRandom rng, float reputation)
        {
            float r = rng.NextFloat(), adv = 0.05f + reputation * 0.002f, inter = 0.35f + reputation * 0.002f;
            return r < adv ? SkillLevel.Advanced : r < adv + inter ? SkillLevel.Intermediate : SkillLevel.Beginner;
        }

        /// <summary>
        /// The serves a person has: 1–3 beginner serves for a member, 2 / 3 / 5 for a squad player by level (always the
        /// basic pendulum backspin, then others up to their level). Seeded, so a squad player keeps the same ones.
        /// </summary>
        public static void Repertoire(TechniqueCatalog cat, SkillLevel level, bool squad, SimRandom rng, List<string> into)
        {
            into.Clear();
            into.Add("srv_fh_pendulum_backspin");
            int count = squad ? (level == SkillLevel.Advanced ? 5 : level == SkillLevel.Intermediate ? 3 : 2) : 1 + rng.Range(0, 3);
            var pool = new List<string>();
            foreach (var s in cat.serves) if (s.Level <= level && s.id != into[0]) pool.Add(s.id);
            while (into.Count < count && pool.Count > 0)
            {
                int i = rng.Range(0, pool.Count);
                into.Add(pool[i]);
                pool.RemoveAt(i);
            }
        }

        /// <summary>
        /// Plans a visit. <paramref name="robot"/>: a ball robot table (multiball drills only, no serves).
        /// <paramref name="recent"/>: drill ids done lately at this table / by these players, newest last (neglect).
        /// <paramref name="coachFault"/>: a coach is here to work on this fault (the drill for it is picked outright).
        /// </summary>
        public static List<SessionBlock> Plan(TechniqueCatalog cat, TechniqueSettings s, SimRandom rng, TechniqueParticipant a,
                                              TechniqueParticipant b, bool robot, IList<string> recent, FaultId? coachFault = null)
        {
            var level = (SkillLevel)Math.Min((int)a.level, (int)(b?.level ?? a.level));
            var blocks = new List<SessionBlock>();
            if (robot)
            {
                var d = PickDrill(cat, s, rng, level, a, b, true, recent, coachFault);
                blocks.Add(new SessionBlock { kind = BlockKind.Drill, drill = d, share = 1f });
                return blocks;
            }
            blocks.Add(new SessionBlock { kind = BlockKind.Warmup, share = s.warmupShare });
            int drills = coachFault.HasValue ? 2 : 1;
            for (int i = 0; i < drills; i++)
            {
                var d = PickDrill(cat, s, rng, level, a, b, false, recent, i == 0 ? coachFault : null, blocks);
                if (d != null) blocks.Add(new SessionBlock { kind = BlockKind.Drill, drill = d, share = s.drillShare / drills, activeIsA = i % 2 == 0 });
            }
            blocks.Add(new SessionBlock { kind = BlockKind.ServeReceive, share = s.serveReceiveShare });
            float used = 0f;
            foreach (var x in blocks) used += x.share;
            blocks.Add(new SessionBlock { kind = BlockKind.Game, share = Math.Max(0.05f, 1f - used) });
            return blocks;
        }

        /// <summary>REGION-001: shifts the visit's time to what the player's training program is about.</summary>
        public static void ForProgram(List<SessionBlock> blocks, TrainingProgram program)
        {
            float warm = 1f, drill = 1f, serve = 1f, game = 1f;
            switch (program)
            {
                case TrainingProgram.Intensive: warm = 0.8f; drill = 1.6f; game = 0.6f; break;
                case TrainingProgram.Technique: warm = 0.8f; drill = 1.8f; serve = 0.8f; game = 0.5f; break;
                case TrainingProgram.MatchPreparation: warm = 0.7f; drill = 0.6f; serve = 1.5f; game = 1.7f; break;
                case TrainingProgram.Fitness: warm = 2.2f; serve = 0.5f; break;
                case TrainingProgram.TalentCamp: warm = 0.8f; drill = 1.4f; serve = 1.2f; game = 0.8f; break;
                case TrainingProgram.Rest: warm = 1.6f; drill = 0.4f; serve = 0.6f; game = 1.2f; break;
                default: return;
            }
            float sum = 0f;
            foreach (var b in blocks)
            {
                b.share *= b.kind == BlockKind.Warmup ? warm : b.kind == BlockKind.Drill ? drill : b.kind == BlockKind.ServeReceive ? serve : game;
                sum += b.share;
            }
            foreach (var b in blocks) b.share /= Math.Max(0.01f, sum);
        }

        /// <summary>The block at <paramref name="progress"/> (0–1) of the visit.</summary>
        public static int BlockAt(List<SessionBlock> blocks, float progress)
        {
            float sum = 0f;
            for (int i = 0; i < blocks.Count; i++)
            {
                sum += blocks[i].share;
                if (progress < sum) return i;
            }
            return blocks.Count - 1;
        }

        static DrillData PickDrill(TechniqueCatalog cat, TechniqueSettings s, SimRandom rng, SkillLevel level, TechniqueParticipant a,
                                   TechniqueParticipant b, bool robot, IList<string> recent, FaultId? coachFault, List<SessionBlock> taken = null)
        {
            Candidates.Clear(); Weights.Clear();
            foreach (var d in cat.drills)
            {
                if (!d.AtTable || (int)d.Level > (int)level + 1) continue;
                if (robot ? d.setup != "multiball" : d.setup != "partner") continue;
                if (robot && d.strokes.Length == 0) continue;
                if (taken != null && taken.Exists(x => x.drill == d)) continue;
                Candidates.Add(d);
            }
            if (Candidates.Count == 0) return null;
            if (coachFault.HasValue)
            {
                // The coach picks the best drill for the fault: most matching focus areas, the player's level first.
                var f = TechniqueFaults.Get(coachFault.Value);
                DrillData best = null; float bestScore = -1f;
                foreach (var d in Candidates)
                {
                    float score = 0f;
                    foreach (var fa in f.focus) if (d.HasFocus(fa)) score += 1f;
                    if (d.Level == level) score += 0.5f;
                    score += rng.NextFloat() * 0.25f; // ties: vary
                    if (score > bestScore) { bestScore = score; best = d; }
                }
                return best;
            }
            float total = 0f;
            foreach (var d in Candidates)
            {
                float w = 1f;
                if (Needs(a, d) || b != null && Needs(b, d)) w *= s.needWeight;
                w *= Neglect(d.id, recent, s);
                if (d.Level == level) w *= 1.5f; // their own level is the usual choice, one above the stretch
                Weights.Add(w); total += w;
            }
            float roll = rng.NextFloat() * total;
            for (int i = 0; i < Candidates.Count; i++)
            {
                roll -= Weights[i];
                if (roll <= 0f) return Candidates[i];
            }
            return Candidates[Candidates.Count - 1];
        }

        static bool Needs(TechniqueParticipant p, DrillData d)
        {
            foreach (var f in p.faults.list)
                foreach (var fa in TechniqueFaults.Get(f.id).focus)
                    if (d.HasFocus(fa)) return true;
            return false;
        }

        /// <summary>1 when just done, up to the cap when not done lately (like the app's neglected drills).</summary>
        public static float Neglect(string id, IList<string> recent, TechniqueSettings s)
        {
            if (recent == null) return s.neglectCap;
            for (int i = recent.Count - 1; i >= 0; i--)
                if (recent[i] == id) return 1f + (s.neglectCap - 1f) * (recent.Count - 1 - i) / Math.Max(1, s.recentDrills);
            return s.neglectCap;
        }

        /// <summary>Remembers a drill as done (newest last, at most <see cref="TechniqueSettings.recentDrills"/>).</summary>
        public static void Remember(List<string> recent, string id, int max)
        {
            recent.Remove(id);
            recent.Add(id);
            while (recent.Count > max) recent.RemoveAt(0);
        }
    }

    /// <summary>TECH-003: what a coach saw: strokes played and where they went, and evidence for each fault.</summary>
    public sealed class TechniqueReport
    {
        /// <summary>Per stroke kind: played, in, net, long / wide.</summary>
        public readonly int[,] counts = new int[Enum.GetValues(typeof(StrokeKind)).Length, 4];
        public readonly int[] evidence = new int[TechniqueFaults.All.Length];
        public string drill;

        public void Clear()
        {
            Array.Clear(counts, 0, counts.Length);
            Array.Clear(evidence, 0, evidence.Length);
        }

        /// <summary>Counts a shot; a fault that spoils this stroke gains evidence (+1 seen, +2 when it caused the error).</summary>
        public void Record(StrokeKind k, ShotOutcome o, PlayerFaults faults, FaultId? cause)
        {
            int i = (int)k;
            counts[i, 0]++;
            counts[i, o == ShotOutcome.In ? 1 : o == ShotOutcome.Net ? 2 : 3]++;
            foreach (var f in faults.list)
                if (TechniqueFaults.Get(f.id).affects(k)) evidence[(int)f.id]++;
            if (cause.HasValue) evidence[(int)cause.Value] += 2;
        }

        public int Played(StrokeKind k) => counts[(int)k, 0];
        public int In(StrokeKind k) => counts[(int)k, 1];

        /// <summary>The best-supported fault the player really has (false when none has enough evidence).</summary>
        public bool Diagnose(PlayerFaults faults, int needed, out FaultId fault)
        {
            fault = default;
            int best = needed - 1;
            foreach (var f in faults.list)
                if (evidence[(int)f.id] > best) { best = evidence[(int)f.id]; fault = f.id; }
            return best >= needed;
        }

        /// <summary>"FH drive 14/18 in · BH push 6/10 (3 net)": the strokes played, most played first.</summary>
        public string Summary(int maxStrokes = 4)
        {
            var order = new List<int>();
            for (int i = 0; i < counts.GetLength(0); i++) if (counts[i, 0] > 0) order.Add(i);
            order.Sort((x, y) => counts[y, 0].CompareTo(counts[x, 0]));
            var sb = new System.Text.StringBuilder();
            for (int n = 0; n < order.Count && n < maxStrokes; n++)
            {
                int i = order[n];
                if (sb.Length > 0) sb.Append(" · ");
                sb.Append(TechniqueCatalog.Label((StrokeKind)i)).Append(' ').Append(counts[i, 1]).Append('/').Append(counts[i, 0]).Append(" in");
                if (counts[i, 2] > 0 || counts[i, 3] > 0)
                {
                    sb.Append(" (");
                    if (counts[i, 2] > 0) sb.Append(counts[i, 2]).Append(" net");
                    if (counts[i, 2] > 0 && counts[i, 3] > 0) sb.Append(", ");
                    if (counts[i, 3] > 0) sb.Append(counts[i, 3]).Append(" long");
                    sb.Append(')');
                }
            }
            return sb.Length > 0 ? sb.ToString() : "No strokes yet";
        }
    }
}
