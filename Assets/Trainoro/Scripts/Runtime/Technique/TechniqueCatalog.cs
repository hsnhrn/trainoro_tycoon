using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainoro
{
    /// <summary>Every stroke of the Trainoro app's technique data (stroke_pose_data / game_stroke_pose_data).</summary>
    public enum StrokeKind
    {
        FhDrive, BhDrive, FhTopspin, BhTopspin, FhPush, BhPush, FhBlock, BhBlock, FhFlick, BhFlick,
        FhCounter, BhCounter, FhSmash, FhChop, BhChop, FhLob, Serve, Feed,
    }

    /// <summary>Spin a ball carries (the app's ServeSpin, plus topspin from rally strokes).</summary>
    public enum BallSpin { None, Backspin, Topspin, Sidespin, Speed }

    public enum SkillLevel { Beginner = 0, Intermediate = 1, Advanced = 2 }

    [Serializable]
    public sealed class DrillStrokeData
    {
        public string by, kind;
        public float toX, toY, fromX = -1f;
        public float[] altX;
        [NonSerialized] public StrokeKind Kind;
        public bool ByPlayer => by == "player";
    }

    [Serializable]
    public sealed class DrillData
    {
        public string id, name, description, difficulty, type, setup;
        public int minutes;
        public string[] focus, instructions, mistakes;
        public DrillStrokeData[] strokes;
        [NonSerialized] public SkillLevel Level;
        /// <summary>Drills that can be shown at a table: a stroke pattern, or a serve / receive drill.</summary>
        public bool AtTable => setup != "solo" && (strokes.Length > 0 || type == "serve" || type == "returnOfServe");
        public bool HasFocus(string f) => Array.IndexOf(focus, f) >= 0;
    }

    [Serializable]
    public sealed class ServeData
    {
        public string id, name, description, family, difficulty;
        public string[] spins, instructions, reading, returning, mistakes, cues;
        [NonSerialized] public SkillLevel Level;
        /// <summary>A long serve (fast, deep): the others are served short.</summary>
        public bool Long => id.Contains("fast_long");
        public bool Has(string spin) => Array.IndexOf(spins, spin) >= 0;
    }

    [Serializable]
    public sealed class ReceiveData
    {
        public string id, name, description, family, difficulty;
        public string[] incoming, outgoing, answers, answerWhen, answerHow, instructions, cues, whenToUse, mistakes;
        [NonSerialized] public SkillLevel Level;
        [NonSerialized] public StrokeKind Stroke;
        public bool Answers(string serveId) => Array.IndexOf(answers, serveId) >= 0;
    }

    [Serializable]
    public sealed class SkillCheckOptionData { public string id, technique, outcome, explanation; }

    [Serializable]
    public sealed class SkillCheckData { public string id, stimulus; public SkillCheckOptionData[] options; }

    [Serializable]
    public sealed class CueData { public string key, text; }

    /// <summary>
    /// TECH-001: the coaching knowledge of the user's Trainoro app (Resources/Technique/coaching_catalog.json, written by
    /// Tools/TrainoroExport/export_coaching_catalog.py): 54 drills, 16 serves, 12 receives, the skill-check questions
    /// and the frame analysis's problem-and-fix cues.
    /// </summary>
    [Serializable]
    public sealed class TechniqueCatalog
    {
        public DrillData[] drills;
        public ServeData[] serves;
        public ReceiveData[] receives;
        public SkillCheckData[] skillChecks;
        public CueData[] cues, metricLabels;
        /// <summary>TECH-005: English names of the skill checks' stimuli and techniques ("pendulumServe" → "Pendulum Serve").</summary>
        public CueData[] skillCheckLabels;

        [NonSerialized] Dictionary<string, string> _cues;
        static TechniqueCatalog _loaded;

        /// <summary>The catalog from Resources (loaded once).</summary>
        public static TechniqueCatalog Load()
        {
            if (_loaded != null) return _loaded;
            var text = Resources.Load<TextAsset>("Technique/coaching_catalog");
            if (text == null) throw new InvalidOperationException("Resources/Technique/coaching_catalog.json is missing (run Tools/TrainoroExport).");
            _loaded = Parse(text.text);
            Resources.UnloadAsset(text);
            return _loaded;
        }

        public static TechniqueCatalog Parse(string json)
        {
            var c = JsonUtility.FromJson<TechniqueCatalog>(json);
            foreach (var d in c.drills)
            {
                d.Level = LevelOf(d.difficulty);
                foreach (var s in d.strokes) s.Kind = KindOf(s.kind);
            }
            foreach (var s in c.serves) s.Level = LevelOf(s.difficulty);
            foreach (var r in c.receives) { r.Level = LevelOf(r.difficulty); r.Stroke = ReceiveStroke(r.id); }
            c._cues = new Dictionary<string, string>();
            foreach (var q in c.cues) c._cues[q.key] = q.text;
            return c;
        }

        public string Cue(string key) => _cues != null && _cues.TryGetValue(key, out var t) ? t : null;

        /// <summary>TECH-005: a skill-check stimulus or technique as the app names it (the key itself when unknown).</summary>
        public string SkillLabel(string key)
        {
            if (skillCheckLabels != null) foreach (var l in skillCheckLabels) if (l.key == key) return l.text;
            return key;
        }

        public DrillData Drill(string id) => Array.Find(drills, d => d.id == id);
        public ServeData Serve(string id) => Array.Find(serves, s => s.id == id);
        public ReceiveData Receive(string id) => Array.Find(receives, r => r.id == id);

        /// <summary>The receives the app names as good answers to this serve.</summary>
        public void ReceivesFor(string serveId, List<ReceiveData> into)
        {
            into.Clear();
            foreach (var r in receives) if (r.Answers(serveId)) into.Add(r);
        }

        public static SkillLevel LevelOf(string difficulty) =>
            difficulty == "advanced" ? SkillLevel.Advanced : difficulty == "intermediate" ? SkillLevel.Intermediate : SkillLevel.Beginner;

        /// <summary>The app's enum name ("fhTopspin") as a <see cref="StrokeKind"/>.</summary>
        public static StrokeKind KindOf(string name)
        {
            if (string.IsNullOrEmpty(name)) return StrokeKind.FhDrive;
            var pascal = char.ToUpperInvariant(name[0]) + name.Substring(1);
            return Enum.TryParse(pascal, out StrokeKind k) ? k : StrokeKind.FhDrive;
        }

        /// <summary>The stroke a receive is played with (its id names it: rcv_fh_short_push, rcv_bh_banana…).</summary>
        public static StrokeKind ReceiveStroke(string id)
        {
            bool bh = id.Contains("_bh_");
            if (id.Contains("loop")) return bh ? StrokeKind.BhTopspin : StrokeKind.FhTopspin;
            if (id.Contains("flick") || id.Contains("banana") || id.Contains("strawberry")) return bh ? StrokeKind.BhFlick : StrokeKind.FhFlick;
            if (id.Contains("punch")) return bh ? StrokeKind.BhDrive : StrokeKind.FhDrive;
            return bh ? StrokeKind.BhPush : StrokeKind.FhPush; // push, long push, touch
        }

        public static bool IsBackhand(StrokeKind k) => k == StrokeKind.BhDrive || k == StrokeKind.BhTopspin || k == StrokeKind.BhPush
            || k == StrokeKind.BhBlock || k == StrokeKind.BhFlick || k == StrokeKind.BhCounter || k == StrokeKind.BhChop;

        /// <summary>What a stroke puts on the ball.</summary>
        public static BallSpin SpinOf(StrokeKind k)
        {
            switch (k)
            {
                case StrokeKind.FhPush: case StrokeKind.BhPush: case StrokeKind.FhChop: case StrokeKind.BhChop: return BallSpin.Backspin;
                case StrokeKind.FhSmash: return BallSpin.Speed;
                case StrokeKind.FhBlock: case StrokeKind.BhBlock: case StrokeKind.Feed: return BallSpin.None;
                default: return BallSpin.Topspin;
            }
        }

        public static string Label(StrokeKind k)
        {
            switch (k)
            {
                case StrokeKind.FhDrive: return "FH drive"; case StrokeKind.BhDrive: return "BH drive";
                case StrokeKind.FhTopspin: return "FH loop"; case StrokeKind.BhTopspin: return "BH loop";
                case StrokeKind.FhPush: return "FH push"; case StrokeKind.BhPush: return "BH push";
                case StrokeKind.FhBlock: return "FH block"; case StrokeKind.BhBlock: return "BH block";
                case StrokeKind.FhFlick: return "FH flick"; case StrokeKind.BhFlick: return "BH flick";
                case StrokeKind.FhCounter: return "FH counter"; case StrokeKind.BhCounter: return "BH counter";
                case StrokeKind.FhSmash: return "Smash"; case StrokeKind.FhChop: return "FH chop";
                case StrokeKind.BhChop: return "BH chop"; case StrokeKind.FhLob: return "Lob";
                case StrokeKind.Serve: return "Serve"; default: return "Feed";
            }
        }
    }
}
