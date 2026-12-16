using System;
using System.Collections.Generic;
using Trainoro.Simulation;

namespace Trainoro
{
    /// <summary>One answer of a multiple-choice question, with why it is right or wrong.</summary>
    public sealed class McqOption
    {
        public string text, explanation;
        public bool right;
    }

    public enum McqKind { SkillCheck, ReturnServe, ReadServe, ServiceRule, FaultWhat, FaultFix }

    /// <summary>A multiple-choice question with exactly one right answer out of four.</summary>
    public sealed class Mcq
    {
        public McqKind kind;
        public string question;
        public McqOption[] options;
        /// <summary>The fault a table-check question is about.</summary>
        public FaultId fault;

        public int Right => Array.FindIndex(options, o => o.right);
    }

    /// <summary>
    /// TECH-005: the questions players ask the manager and the table check's questions, built from the Trainoro app's
    /// knowledge (skill checks, serve reading, the receives that answer each serve, the faults' problems and fixes) and
    /// the service law. Every question has four different answers, exactly one of them right, in a shuffled order.
    /// </summary>
    public static class CoachQuestions
    {
        /// <summary>A question a player asks (skill check, returning or reading a serve, or a service rule).</summary>
        public static Mcq PlayerQuestion(TechniqueCatalog cat, SimRandom rng)
        {
            float r = rng.NextFloat();
            Mcq q = r < 0.35f ? SkillCheck(cat, rng) : r < 0.6f ? ReturnServe(cat, rng) : r < 0.8f ? ReadServe(cat, rng) : null;
            return q ?? ServiceRule(rng);
        }

        /// <summary>The app's skill check: a serve or attack comes; which reply is right (net / long otherwise).</summary>
        public static Mcq SkillCheck(TechniqueCatalog cat, SimRandom rng)
        {
            if (cat.skillChecks == null || cat.skillChecks.Length == 0) return null;
            var sc = cat.skillChecks[rng.Range(0, cat.skillChecks.Length)];
            string what = cat.SkillLabel(sc.stimulus);
            bool serve = sc.stimulus.EndsWith("Serve");
            var q = new Mcq
            {
                kind = McqKind.SkillCheck,
                question = serve ? $"I keep getting a {what.ToLowerInvariant()} served at me. What's my best reply?"
                                 : $"My partner plays a {what.ToLowerInvariant()} at me. What's my best reply?",
            };
            var opts = new List<McqOption>();
            foreach (var o in sc.options)
            {
                bool right = o.outcome == "correct";
                string end = right ? "" : o.outcome == "net" ? " (into the net)" : o.outcome == "long" ? " (goes long)" : "";
                opts.Add(new McqOption { text = cat.SkillLabel(o.technique), right = right, explanation = o.explanation + end });
            }
            return Finish(q, opts, rng);
        }

        /// <summary>A serve comes (the situation one of its receives is for): which receive answers it?</summary>
        public static Mcq ReturnServe(TechniqueCatalog cat, SimRandom rng)
        {
            var good = new List<ReceiveData>();
            // Only serves the app gives a receive for (several have none).
            var answered = new List<ServeData>();
            foreach (var sv in cat.serves) { cat.ReceivesFor(sv.id, good); if (good.Count > 0) answered.Add(sv); }
            if (answered.Count == 0) return null;
            for (int tries = 0; tries < 8; tries++)
            {
                var s = answered[rng.Range(0, answered.Count)];
                cat.ReceivesFor(s.id, good);
                var right = good[rng.Range(0, good.Count)];
                int i = Array.IndexOf(right.answers, s.id);
                string when = i < right.answerWhen.Length ? right.answerWhen[i] : null;
                string how = i < right.answerHow.Length ? right.answerHow[i] : right.description;
                // Wrong answers: receives the app never plays against this serve, those made for other spin first.
                var wrong = new List<ReceiveData>();
                foreach (var r in cat.receives) if (!r.Answers(s.id) && !Overlaps(r.incoming, s.spins)) wrong.Add(r);
                Shuffle(wrong, rng);
                var more = new List<ReceiveData>();
                foreach (var r in cat.receives) if (!r.Answers(s.id) && !wrong.Contains(r)) more.Add(r);
                Shuffle(more, rng);
                wrong.AddRange(more);
                if (wrong.Count < 3) continue;
                var q = new Mcq
                {
                    kind = McqKind.ReturnServe,
                    question = string.IsNullOrEmpty(when)
                        ? $"How should I return a {s.name.ToLowerInvariant()} serve?"
                        : $"A {s.name.ToLowerInvariant()} serve comes {Lower(when)}. How should I return it?",
                };
                var opts = new List<McqOption> { new McqOption { text = right.name, right = true, explanation = how } };
                for (int k = 0; k < 3; k++)
                {
                    var w = wrong[k];
                    opts.Add(new McqOption
                    {
                        text = w.name,
                        explanation = $"{w.name} is for {Spins(w.incoming)} balls; a {s.name.ToLowerInvariant()} has {Spins(s.spins)}. {how}",
                    });
                }
                return Finish(q, opts, rng);
            }
            return null;
        }

        /// <summary>How to spot a serve: one of its reading cues, against cues of serves with the most different spin.</summary>
        public static Mcq ReadServe(TechniqueCatalog cat, SimRandom rng)
        {
            var s = cat.serves[rng.Range(0, cat.serves.Length)];
            if (s.reading == null || s.reading.Length == 0) return null;
            var others = new List<ServeData>();
            foreach (var o in cat.serves) if (o != s && o.reading != null && o.reading.Length > 0 && !SameSpins(o.spins, s.spins)) others.Add(o);
            Shuffle(others, rng);
            others.Sort((x, y) => Shared(x.spins, s.spins).CompareTo(Shared(y.spins, s.spins))); // most different spin first (ties in random order)
            var opts = new List<McqOption>
            {
                new McqOption { text = s.reading[rng.Range(0, s.reading.Length)], right = true,
                                explanation = $"That's the {s.name.ToLowerInvariant()}: {Spins(s.spins)}." },
            };
            foreach (var o in others)
            {
                if (opts.Count == 4) break;
                string line = o.reading[rng.Range(0, o.reading.Length)];
                if (opts.Exists(x => x.text == line)) continue;
                opts.Add(new McqOption { text = line, explanation = $"That's how you spot a {o.name.ToLowerInvariant()} ({Spins(o.spins)})." });
            }
            if (opts.Count < 4) return null;
            return Finish(new Mcq { kind = McqKind.ReadServe, question = $"How can I tell a {s.name.ToLowerInvariant()} serve is coming?" }, opts, rng);
        }

        /// <summary>The service law (ITTF Law 2.6), as the app's serve mistakes teach it.</summary>
        public static Mcq ServiceRule(SimRandom rng)
        {
            var r = Rules[rng.Range(0, Rules.Length)];
            var opts = new List<McqOption> { new McqOption { text = r[1], right = true, explanation = r[2] } };
            for (int i = 3; i + 1 < r.Length; i += 2) opts.Add(new McqOption { text = r[i], explanation = r[i + 1] });
            return Finish(new Mcq { kind = McqKind.ServiceRule, question = r[0] }, opts, rng);
        }

        // question, right, why right, then 3 × (wrong, why wrong)
        static readonly string[][] Rules =
        {
            new[] { "How high do I have to toss the ball on my serve?",
                "At least 16 cm, almost straight up", "Right: at least 16 cm, near-vertically and without spin, or it's a fault.",
                "Just a few centimetres, as long as it leaves my hand", "Too low: below 16 cm the umpire calls a fault.",
                "Any height, thrown towards the bat", "It must go up almost vertically, not towards the bat.",
                "Above my head", "There is no such rule: 16 cm is enough, near-vertically." },
            new[] { "How should the ball sit in my hand before I serve?",
                "Still, on my open flat palm", "Right: the ball rests freely on the open palm of the still free hand.",
                "Held between my thumb and fingers", "Gripping it is a fault: it must lie on the open palm.",
                "Cupped in my hand so it can't roll", "A cupped hand is a fault: the palm must be open and flat.",
                "On the bat, ready to hit", "It must be tossed from the free hand, not from the bat." },
            new[] { "Where must the ball be when I hit my serve?",
                "Behind the end line and above the table's height", "Right: from the toss until the hit it stays behind the end line and above the table.",
                "Over the table, just in front of the end line", "Over the table is a fault: stay behind the end line.",
                "Below the table, so it's hard to read", "Below the table's height is a fault.",
                "Anywhere, as long as it bounces on my side first", "Where you hit it matters too: behind the end line, above the table." },
            new[] { "Can I hide the ball with my free arm or body during the serve?",
                "No, the receiver must always see the ball", "Right: move the free arm away after the toss; a hidden ball is a fault.",
                "Yes, as long as the umpire can see it", "The receiver must see it too: hiding it is a fault.",
                "Yes, that's what makes a serve good", "Hiding the ball is a fault, however good the spin.",
                "Only with my body, not with my arm", "Neither: nothing may hide the ball from the receiver." },
            new[] { "When can I hit the ball on my serve?",
                "When it's falling after the toss", "Right: you strike it as it falls from the toss.",
                "While it's still going up", "It must be falling when you hit it.",
                "Straight out of my hand, without a toss", "A serve needs the 16 cm toss first.",
                "After it bounces on the floor", "It must not touch anything before you hit it." },
        };

        /// <summary>Table check, question 1: what the player is doing wrong (their fault's problem, three others).</summary>
        public static Mcq FaultWhat(FaultId fault, string name, SimRandom rng)
        {
            var def = TechniqueFaults.Get(fault);
            var opts = new List<McqOption>
            {
                new McqOption { text = def.problem, right = true, explanation = $"Yes: {Lower(def.problem)} {ErrorText(def.error)}" },
            };
            foreach (var o in Others(fault, rng))
                opts.Add(new McqOption { text = o.problem, explanation = $"No, that's fine. Look again: {Lower(def.problem)}" });
            return Finish(new Mcq { kind = McqKind.FaultWhat, fault = fault, question = $"What is {Who(name)} doing wrong?" }, opts, rng);
        }

        /// <summary>Table check, question 2: how to put it right (the fault's fix, three other faults' fixes).</summary>
        public static Mcq FaultFix(FaultId fault, string name, SimRandom rng)
        {
            var def = TechniqueFaults.Get(fault);
            var opts = new List<McqOption>
            {
                new McqOption { text = def.fix, right = true, explanation = $"That's the fix for {Lower(def.title)}." },
            };
            foreach (var o in Others(fault, rng))
                opts.Add(new McqOption { text = o.fix, explanation = $"That fixes {Lower(o.title)}, not {Lower(def.title)}. Better: {Lower(def.fix)}" });
            return Finish(new Mcq { kind = McqKind.FaultFix, fault = fault, question = $"What do you tell {Who(name)}?" }, opts, rng);
        }

        /// <summary>Three other visible faults; TECH-005b: those in the same body area first (the hint ring shows the
        /// area, so the options must still be told apart by what is seen there).</summary>
        static List<FaultDef> Others(FaultId fault, SimRandom rng)
        {
            var area = TechniqueFaults.AreaOf(fault);
            var same = new List<FaultDef>();
            var pool = new List<FaultDef>();
            foreach (var f in TechniqueFaults.All)
            {
                if (f.id == fault || f.look == FaultLook.None) continue;
                (TechniqueFaults.AreaOf(f.look) == area ? same : pool).Add(f);
            }
            Shuffle(same, rng);
            Shuffle(pool, rng);
            same.AddRange(pool);
            return same.GetRange(0, 3);
        }

        static Mcq Finish(Mcq q, List<McqOption> opts, SimRandom rng)
        {
            Shuffle(opts, rng);
            q.options = opts.ToArray();
            return q;
        }

        static void Shuffle<T>(List<T> list, SimRandom rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        static bool Overlaps(string[] a, string[] b)
        {
            foreach (var x in a) if (Array.IndexOf(b, x) >= 0) return true;
            return false;
        }

        static int Shared(string[] a, string[] b)
        {
            int n = 0;
            foreach (var x in a) if (Array.IndexOf(b, x) >= 0) n++;
            return n;
        }

        static bool SameSpins(string[] a, string[] b) => a.Length == b.Length && Shared(a, b) == a.Length;

        static string Spins(string[] spins)
        {
            var names = new List<string>();
            foreach (var s in spins) names.Add(s == "noSpin" ? "no spin" : s == "speed" ? "speed" : s);
            return names.Count == 0 ? "no spin" : string.Join(" and ", names);
        }

        static string ErrorText(ShotOutcome e) =>
            e == ShotOutcome.Net ? "That's why the ball goes into the net." : e == ShotOutcome.Long ? "That's why the ball goes long."
            : e == ShotOutcome.Wide ? "That's why the next ball is late and goes wide." : e == ShotOutcome.ServeFault ? "That makes the serve a fault." : "";

        static string Lower(string s) => string.IsNullOrEmpty(s) ? s : char.ToLowerInvariant(s[0]) + s.Substring(1);
        static string Who(string name) => string.IsNullOrEmpty(name) ? "this player" : name;
    }
}
