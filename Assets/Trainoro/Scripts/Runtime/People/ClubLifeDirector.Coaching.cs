using System.Collections.Generic;
using TMPro;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// TECH-003: a coach at a table watches (every stroke and where it went), names the fault the evidence points to,
    /// explains the fix, takes the player's place and shows it, then watches the player practise it. A squad player's
    /// fault is saved; a member's lasts their visit.
    /// </summary>
    public partial class ClubLifeDirector
    {
        enum CoachStep { Explain, ToDemo, Demo, Back, Practise, Done }

        class CoachSession
        {
            public Person coach, target;
            public Pair pair;
            public TechniqueParticipant coachPart, targetPart;
            public FaultId fault;
            public CoachStep step;
            public float until;
            public bool targetIsA;
            public object coachOwner;
            public Vector3 coachHome, aside, targetSpot;
            public bool coachHadBat;
            public int countFrom;
            public float strengthBefore;
            public CoachWalker walker;
            public SessionBlock drillBlock;
        }

        /// <summary>The last coaching outcome per person this visit ("Straight legs: fixed"), for the person card.</summary>
        readonly Dictionary<TechniqueParticipant, string> _coached = new Dictionary<TechniqueParticipant, string>();

        // ---------------------------------------------------------------- Speech labels

        class Speech { public TextMeshPro text; public Person who; public float until; }
        readonly List<Speech> _speech = new List<Speech>();

        /// <summary>A short line over a person's head for a few seconds (the coach's words).</summary>
        void Say(Person p, string line, float seconds = 4f)
        {
            Speech s = _speech.Find(x => x.who == p) ?? _speech.Find(x => x.until < Time.time);
            if (s == null)
            {
                var go = new GameObject("Speech");
                go.transform.SetParent(_peopleRoot, false);
                var t = go.AddComponent<TextMeshPro>();
                t.rectTransform.sizeDelta = new Vector2(2.6f, 0.6f);
                t.alignment = TextAlignmentOptions.Bottom;
                t.fontSize = 1.5f; // about 15 cm letters: readable from the tycoon camera
                t.fontStyle = FontStyles.Bold;
                t.textWrappingMode = TextWrappingModes.Normal;
                t.outlineWidth = 0.2f;
                t.outlineColor = new Color32(20, 24, 32, 255);
                var mr = go.GetComponent<MeshRenderer>();
                if (mr != null) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                s = new Speech { text = t };
                _speech.Add(s);
            }
            s.who = p; s.until = Time.time + seconds;
            s.text.text = line;
            s.text.color = new Color(1f, 0.92f, 0.45f);
            s.text.gameObject.SetActive(true);
        }

        void UpdateSpeech()
        {
            var cam = Camera.main;
            foreach (var s in _speech)
            {
                bool on = s.who != null && s.until > Time.time && s.who.Current != Person.State.Pooled;
                if (s.text.gameObject.activeSelf != on) s.text.gameObject.SetActive(on);
                if (!on) continue;
                s.text.transform.position = s.who.transform.position + Vector3.up * 3.1f; // above the mood icon and the ?/! marker
                if (cam != null) s.text.transform.rotation = cam.transform.rotation;
            }
        }

        // ---------------------------------------------------------------- The coaching loop

        /// <summary>Every frame: coaches at tables watch, and run their sessions.</summary>
        void UpdateCoaching()
        {
            UpdateSpeech();
            foreach (var t in _tables.Values)
            {
                if (t.coaching != null) { RunCoaching(t); continue; }
                if (t.coachAt == null || t == _mpTable || t.pair == null || t.pair.leaving || t.pair.robotDrill || t.planner == null || t.plannedFor != t.pair) continue;
                // A lesson stretches the visit for as long as it runs, so it can start until the last few seconds.
                if (t.pair.playUntil <= 0f || !t.pair.arrivedA || !t.pair.arrivedB || t.pair.playUntil - Time.time < 4f) continue;
                if (t.coachAt.Current != Person.State.Playing && t.coachAt.Current != Person.State.Waiting) continue; // still walking up
                if (t.phase != RallyPhase.Serve || t.phaseT > 0.1f) continue; // only between points
                TryDiagnose(t, true); if (t.coaching == null) TryDiagnose(t, false);
            }
        }

        /// <summary>Someone at this table shows a habit no coach has worked on this visit.</summary>
        bool NeedsLesson(TableSlot t)
        {
            if (t?.pair == null || t.planner == null || t.plannedFor != t.pair || t.coaching != null) return false;
            return Uncoached(t.planner.A) || Uncoached(t.planner.B);
        }

        bool Uncoached(TechniqueParticipant p) => p != null && !_coached.ContainsKey(p) && p.faults.Strongest(out _);

        void TryDiagnose(TableSlot t, bool a)
        {
            var part = a ? t.planner.A : t.planner.B;
            var person = a ? t.pair.a : t.pair.b;
            if (part == null || _coached.ContainsKey(part)) return; // one session per player per visit
            if (!part.report.Diagnose(part.faults, Tech.diagnoseEvidence, out var fault)) return;
            var def = TechniqueFaults.Get(fault);
            var coach = t.coachAt;
            var c = new CoachSession
            {
                coach = coach, target = person, pair = t.pair, targetIsA = a, targetPart = part, fault = fault,
                coachOwner = coach.Owner, coachHome = coach.transform.position, targetSpot = a ? t.spotA : t.spotB,
                strengthBefore = part.faults.Strength(fault), walker = coach.Owner as CoachWalker,
            };
            // The coach puts on a drill for it (TECH-002: the coach picks the drill for the fault).
            var plan = SessionPlanner.Plan(TechCat, Tech, TechRng, t.planner.A, t.planner.B, false, null, fault);
            c.drillBlock = plan.Find(b => b.kind == BlockKind.Drill);
            t.coaching = c;
            Pause(t);
            c.step = CoachStep.Explain;
            // TECH-007: the coach points at the body area, then shows the fix with their own body; the player listens.
            int point = CharacterKit.PointFor(TechniqueFaults.AreaOf(fault)), show = CharacterKit.ShowFor(def.look);
            float explain = Mathf.Max(Tech.explainSeconds, CharacterKit.PointSeconds + (show != 0 ? CharacterKit.ShowSeconds : 0f) + 0.4f);
            c.until = Time.time + explain;
            coach.StandFacing(person.transform.position);
            coach.TalkTowards(person.transform.position, explain + 0.5f);
            coach.Gesture(point, CharacterKit.PointSeconds, show, CharacterKit.ShowSeconds);
            Say(coach, $"{person.DisplayName}: {def.fix}", explain + 2f);
            person.StandFacing(coach.transform.position);
            person.Gesture(CharacterKit.Listen, explain);
        }

        void Pause(TableSlot t)
        {
            t.paused = true;
            t.phase = RallyPhase.None;
            if (t.ball != null) t.ball.SetActive(false);
            t.pair.a.BeginReady(); t.pair.b.BeginReady();
        }

        void RunCoaching(TableSlot t)
        {
            var c = t.coaching;
            if (t.pair != c.pair || t.pair.leaving || c.coach.Current == Person.State.Pooled || c.target.Current == Person.State.Pooled
                || (c.walker != null && c.walker.leaving))
            { AbortCoaching(t); return; }
            var def = TechniqueFaults.Get(c.fault);
            // The visit lasts as long as the lesson (walking over and swapping places can take a while).
            if (c.step != CoachStep.Done && t.pair.playUntil > 0f && t.pair.playUntil < Time.time + 10f) t.pair.playUntil = Time.time + 10f;
            switch (c.step)
            {
                case CoachStep.Explain:
                    if (Time.time < c.until) return;
                    if (def.look == FaultLook.None || !c.coach.HasStrokes) { StartPractise(t); return; } // nothing to show: practise it
                    // The player steps aside; the coach takes the bat and their place.
                    var along = (c.targetIsA ? t.spotB - t.spotA : t.spotA - t.spotB); along.y = 0f; along.Normalize();
                    c.aside = c.targetSpot + Vector3.Cross(Vector3.up, along) * 1.1f - along * 0.4f;
                    c.target.WalkTo(c.aside, p => p.StandFacing(t.centre));
                    c.coachHadBat = c.coach.BatVisible;
                    c.coach.SetBatVisible(true);
                    c.coach.WalkTo(c.targetSpot, p => p.PlayFacing(t.centre));
                    Say(c.coach, "Watch me first.", 3f);
                    c.step = CoachStep.ToDemo;
                    c.until = Time.time + 15f;
                    return;
                case CoachStep.ToDemo:
                    if (c.coach.Current != Person.State.Playing && Time.time < c.until) return;
                    if (c.coach.Current != Person.State.Playing) { c.coach.ArriveAt(c.targetSpot); c.coach.PlayFacing(t.centre); }
                    // The coach plays in the player's place, flawlessly, the drill for the fault.
                    c.coach.Owner = t.pair;
                    if (c.targetIsA) t.pair.a = c.coach; else t.pair.b = c.coach;
                    c.coachPart = Participant(c.coach, t.pair);
                    c.coachPart.faults.list.Clear();
                    c.coach.ShowFault(FaultLook.None, 0f);
                    if (c.targetIsA) t.planner.A = c.coachPart; else t.planner.B = c.coachPart;
                    t.planner.Flawless = c.coachPart;
                    t.plannedA = t.pair.a; t.plannedB = t.pair.b;
                    if (c.drillBlock != null) t.planner.Block = c.drillBlock;
                    c.countFrom = Strokes(c.coachPart);
                    c.step = CoachStep.Demo;
                    t.paused = false;
                    return;
                case CoachStep.Demo:
                    if (Strokes(c.coachPart) - c.countFrom < Tech.demoBalls) return;
                    if (t.phase != RallyPhase.Serve || t.phaseT > 0.1f) return; // finish the point
                    Pause(t);
                    // Back to places.
                    if (c.targetIsA) t.pair.a = c.target; else t.pair.b = c.target;
                    c.coach.Owner = c.coachOwner;
                    if (c.targetIsA) t.planner.A = c.targetPart; else t.planner.B = c.targetPart;
                    t.planner.Flawless = null;
                    t.plannedA = t.pair.a; t.plannedB = t.pair.b;
                    c.coach.SetBatVisible(c.coachHadBat);
                    c.coach.WalkTo(t.coachSpot, p => p.PlayFacing(t.centre));
                    c.target.WalkTo(c.targetSpot, p => p.PlayFacing(t.centre));
                    Say(c.coach, "Your turn. " + def.fix, 4f);
                    c.step = CoachStep.Back;
                    c.until = Time.time + 15f;
                    return;
                case CoachStep.Back:
                    if (c.target.Current != Person.State.Playing && Time.time < c.until) return;
                    if (c.target.Current != Person.State.Playing) { c.target.ArriveAt(c.targetSpot); c.target.PlayFacing(t.centre); }
                    StartPractise(t);
                    return;
                case CoachStep.Practise:
                    int done = Strokes(c.targetPart) - c.countFrom;
                    // The fault fades as they practise.
                    float k = Mathf.Clamp01(done / (float)Mathf.Max(1, Tech.practiseStrokes));
                    c.target.ShowFault(def.look, c.strengthBefore * (1f - 0.5f * k));
                    if (done < Tech.practiseStrokes) return;
                    FinishCoaching(t);
                    return;
                case CoachStep.Done:
                    if (Time.time < c.until) return;
                    t.coaching = null;
                    t.block = -1; // back to the session plan
                    return;
            }
        }

        void StartPractise(TableSlot t)
        {
            var c = t.coaching;
            if (c.target.Current != Person.State.Playing) c.target.PlayFacing(t.centre);
            if (c.coach.Current != Person.State.Playing && c.coach.Current != Person.State.Walking) c.coach.PlayFacing(t.centre);
            c.countFrom = Strokes(c.targetPart);
            if (c.drillBlock != null) t.planner.Block = c.drillBlock;
            c.step = CoachStep.Practise;
            t.paused = false;
        }

        /// <summary>The practice is over: it worked (fault −0.5) or it's better (−0.2), by the coach's stars and the player's level.</summary>
        void FinishCoaching(TableSlot t)
        {
            var c = t.coaching;
            var s = Tech;
            int stars = c.coach.Coach != null ? c.coach.Coach.Stars : 2;
            float chance = s.fixBase + s.fixPerStar * stars + s.fixPerLevel * (int)c.targetPart.level;
            bool fixedIt = TechRng.NextFloat() < chance;
            float now = WorkOnFault(c.targetPart, c.fault, fixedIt ? s.fixedReduce : s.partialReduce);
            var def = TechniqueFaults.Get(c.fault);
            Say(c.coach, fixedIt ? $"That's it, {c.target.DisplayName}!" : "Better. Keep working on it.", 4f);
            if (fixedIt) c.coach.Gesture(CharacterKit.Approve, CharacterKit.ApproveSeconds); // TECH-007: thumbs up
            c.target.ShowMood(SpriteFor(Mood.Happy), 4f);
            if (_coached.Count > 200) _coached.Clear();
            _coached[c.targetPart] = $"{def.title}: {Mathf.RoundToInt(c.strengthBefore * 100f)} % → {Mathf.RoundToInt(now * 100f)} %"
                                 + (now <= 0f ? " (fixed)" : "");
            c.step = CoachStep.Done;
            c.until = Time.time + 2f;
        }

        /// <summary>Lowers a fault: on the squad player (saved, through the club) or the member's visit. The new strength;
        /// the figure's look follows.</summary>
        float WorkOnFault(TechniqueParticipant p, FaultId id, float by)
        {
            float now = p.player != null && _sim != null ? _sim.Club.WorkOnFault(p.player, id, by) : p.faults.Reduce(id, by);
            foreach (var t in _tables.Values)
            {
                if (t.pair == null) continue;
                if (t.pair.a.Technique == p) RefreshFaultLook(t.pair.a);
                if (t.pair.b.Technique == p) RefreshFaultLook(t.pair.b);
            }
            return now;
        }

        /// <summary>A coaching session stops at once (the pair leaves, the table breaks): everyone back to their own role.</summary>
        void AbortCoaching(TableSlot t)
        {
            var c = t.coaching;
            t.coaching = null;
            t.paused = false;
            if (c == null) return;
            var pair = c.pair;
            if (pair.a == c.coach) pair.a = c.target;
            if (pair.b == c.coach) pair.b = c.target;
            if (c.coach.Owner == pair) c.coach.Owner = c.coachOwner;
            if (c.step == CoachStep.Demo || c.step == CoachStep.ToDemo)
            {
                if (t.planner != null)
                {
                    if (t.planner.A == c.coachPart) t.planner.A = c.targetPart;
                    if (t.planner.B == c.coachPart) t.planner.B = c.targetPart;
                    t.planner.Flawless = null;
                }
                t.plannedA = pair.a; t.plannedB = pair.b;
                c.coach.SetBatVisible(c.coachHadBat);
                // Out of the player's place (a walker is sent on by its own loop; a squad coach goes with the pair).
                if (c.coach.Current != Person.State.Pooled && !pair.leaving) c.coach.WalkTo(t.coachSpot, p => p.PlayFacing(t.centre));
            }
        }

        /// <summary>Ends a coaching session before the pair leaves or moves (the coach may be standing in for a player).</summary>
        void EndCoaching(Pair pair)
        {
            if (pair?.table != null && pair.table.coaching != null && pair.table.coaching.pair == pair) AbortCoaching(pair.table);
        }

        static int Strokes(TechniqueParticipant p)
        {
            int n = 0;
            for (int i = 0; i < p.report.counts.GetLength(0); i++)
                if (i != (int)StrokeKind.Serve) n += p.report.counts[i, 0];
            return n;
        }

        /// <summary>The figure shows its participant's strongest visible fault.</summary>
        void RefreshFaultLook(Person p)
        {
            var part = p.Technique;
            if (part != null && part.faults.Strongest(out var f)) p.ShowFault(TechniqueFaults.Get(f.id).look, f.strength);
            else p.ShowFault(FaultLook.None, 0f);
        }

        // ---------------------------------------------------------------- Person card

        /// <summary>TECH-003: the training line of the person card: the block, how their strokes went, and the coaching.</summary>
        public string TrainingCard(Person p)
        {
            if (p?.Technique == null) return null;
            foreach (var t in _tables.Values)
                if (t.coaching != null && t.coaching.target == p && t.coaching.step != CoachStep.Practise && t.coaching.step != CoachStep.Done)
                    return $"Lesson: {TechniqueFaults.Get(t.coaching.fault).title.ToLowerInvariant()}\n{p.Technique.report.Summary()}\nCoach: {TechniqueFaults.Get(t.coaching.fault).fix}";
            string block = TrainingOf(p);
            if (block == null) return null;
            var line = $"Training: {block}\n{p.Technique.report.Summary()}";
            foreach (var t in _tables.Values)
                if (t.coaching != null && t.coaching.target == p)
                    return line + $"\nCoach: working on {TechniqueFaults.Get(t.coaching.fault).title.ToLowerInvariant()}";
            if (_coached.TryGetValue(p.Technique, out var done)) line += $"\nCoached: {done}";
            return line;
        }
    }
}
