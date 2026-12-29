using System.Collections.Generic;
using TMPro;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// TECH-005: players ask the manager questions (a "?" over their head; answer with TALK in walk mode or ANSWER on
    /// their card), and in walk mode a player showing a fault gets a "!" when the manager is near: CHECK asks what is
    /// wrong, then how to fix it. Right answers help (manager boost, the fault goes down), wrong ones cost a little.
    /// </summary>
    public partial class ClubLifeDirector
    {
        Person _asker;
        TechniqueParticipant _askerPart;
        Mcq _askQuestion;
        int _nextQuestionDay = -1;
        float _nextAskTry;
        /// <summary>Players the manager has checked this visit (one check each).</summary>
        readonly HashSet<TechniqueParticipant> _checked = new HashSet<TechniqueParticipant>();
        TrainingHallUI _hallUi;
        /// <summary>The table whose game waits while the manager checks a player (null: none).</summary>
        TableSlot _checkTable;
        Pair _checkPair;
        Person _checkPerson;
        /// <summary>TECH-005b: the player showing the hint rings (the one the manager can check, or is checking).</summary>
        Person _hinted;

        const float FaultMarkerRange = 8f;

        void Toast(string message)
        {
            if (_hallUi == null) _hallUi = FindFirstObjectByType<TrainingHallUI>();
            if (_hallUi != null) _hallUi.Toast(message);
        }

        // ---------------------------------------------------------------- Player questions

        /// <summary>This person has a question for the manager.</summary>
        public bool HasQuestion(Person p) => p != null && p == _asker;

        void UpdateQuestions()
        {
            UpdateMarkers();
            if (GameBootstrap.Visiting) return; // REGION-001: they have their own coaches
            if (_checkTable != null && _checkTable.pair == _checkPair && _checkPair.playUntil > 0f && _checkPair.playUntil < Time.time + 10f)
                _checkPair.playUntil = Time.time + 10f; // they wait for you while the check is open
            if (_sim == null) return;
            if (_asker != null && (_asker.Current == Person.State.Pooled || _asker.Technique != _askerPart))
            {
                ClearQuestion(); // they went home before you answered
                _nextQuestionDay = _sim.Day + 1;
            }
            if (_asker != null || CoachingUI.IsOpen) return;
            if (_nextQuestionDay < 0) _nextQuestionDay = _sim.Day + Mathf.Max(1, Mathf.RoundToInt(Tech.questionDays));
            if (_sim.Day < _nextQuestionDay || Time.unscaledTime < _nextAskTry) return;
            _nextAskTry = Time.unscaledTime + 3f;
            PickAsker();
        }

        void PickAsker()
        {
            var cat = TechCat;
            if (cat == null) return;
            Person pick = null;
            int seen = 0;
            foreach (var p in _pool)
            {
                if (p.Technique == null || IsStaff(p) || p.PlayerDriven) continue;
                if (p.Role != MoodRole.Member && p.Role != MoodRole.Visitor && p.Role != MoodRole.Squad) continue;
                if (p.Current != Person.State.Playing && p.Current != Person.State.Waiting && p.Current != Person.State.Sitting) continue;
                if (IsLessonTarget(p)) continue;
                seen++;
                if (TechRng.Range(0, seen) == 0) pick = p; // a random one of them
            }
            if (pick == null) return;
            _asker = pick;
            _askerPart = pick.Technique;
            _askQuestion = CoachQuestions.PlayerQuestion(cat, TechRng);
            Toast($"{pick.DisplayName} has a question for you: tap them (or TALK in walk mode).");
        }

        void ClearQuestion()
        {
            _asker = null; _askerPart = null; _askQuestion = null;
        }

        /// <summary>Opens the asker's question (from their card, or TALK in walk mode).</summary>
        public void AnswerQuestion(Person p)
        {
            if (!HasQuestion(p) || _askQuestion == null || CoachingUI.IsOpen) return;
            var q = _askQuestion;
            var part = p.Technique;
            bool answered = false;
            CoachingUI.Show($"{p.DisplayName} asks", q, right =>
            {
                answered = true;
                var hall = _hall != null ? _hall.State : null;
                bool here = p.Technique == part && p.Current != Person.State.Pooled; // they may have gone home meanwhile
                if (!here) { if (right) hall?.AddManagerBoost(Tech.rightAnswerHappiness); else hall?.LowerManagerBoost(-Tech.wrongAnswerHappiness); ClearQuestion(); return; }
                if (right)
                {
                    hall?.AddManagerBoost(Tech.rightAnswerHappiness);
                    p.ShowMood(SpriteFor(Mood.Happy), 4f);
                    Say(p, "Thanks, I'll try that!", 4f);
                }
                else
                {
                    hall?.LowerManagerBoost(-Tech.wrongAnswerHappiness);
                    p.ShowMood(SpriteFor(Mood.Neutral), 4f);
                    Say(p, "Hm… are you sure?", 4f);
                }
                ClearQuestion();
                _nextQuestionDay = _sim != null ? _sim.Day + Mathf.Max(1, Mathf.RoundToInt(Tech.questionDays)) : -1;
            }, () => { if (!answered) Toast($"{p.DisplayName} still has a question."); });
        }

        bool IsLessonTarget(Person p)
        {
            foreach (var t in _tables.Values) if (t.coaching != null && t.coaching.target == p) return true;
            return false;
        }

        // ---------------------------------------------------------------- Table check (walk mode)

        /// <summary>The nearest player within <paramref name="range"/> showing a fault nobody has worked on this visit.</summary>
        public Person NearestFaultyPlayer(Vector3 from, float range)
        {
            Person best = null;
            float bestD = range * range;
            foreach (var t in _tables.Values)
            {
                if (!Checkable(t)) continue;
                Consider(t.pair.a); Consider(t.pair.b);
            }
            return best;

            void Consider(Person p)
            {
                if (!Faulty(p)) return;
                float d = (p.transform.position - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = p; }
            }
        }

        bool Checkable(TableSlot t) =>
            t != _mpTable && t.pair != null && !t.pair.leaving && !t.pair.robotDrill && t.planner != null && t.plannedFor == t.pair && t.coaching == null
            && !t.paused && t.pair.playUntil > 0f && t.pair.arrivedA && t.pair.arrivedB;

        bool Faulty(Person p) =>
            p != null && p.Current == Person.State.Playing && p.ShownFault != FaultLook.None && p.Technique != null
            && !_checked.Contains(p.Technique) && !_coached.ContainsKey(p.Technique);

        /// <summary>CHECK: the game stops, the manager says what is wrong, then how to fix it.</summary>
        public void CheckPlayer(Person p)
        {
            if (p == null || CoachingUI.IsOpen || !Faulty(p)) return;
            TableSlot t = null;
            foreach (var s in _tables.Values) if (s.pair != null && (s.pair.a == p || s.pair.b == p)) t = s;
            if (t == null || !Checkable(t)) return;
            var part = p.Technique;
            if (!part.faults.Strongest(out var f)) return;
            _checked.Add(part);
            if (_checked.Count > 300) _checked.Clear();
            Pause(t);
            var pair = t.pair;
            _checkTable = t; _checkPair = pair; _checkPerson = p;
            // TECH-007: the manager turns to the player and points at the body area; the player listens.
            var manager = WalkModeController.Instance != null && WalkModeController.Instance.Active ? WalkModeController.Instance.Manager : null;
            if (manager != null)
            {
                manager.TalkTowards(p.transform.position, 0.5f);
                manager.Gesture(CharacterKit.PointFor(TechniqueFaults.AreaOf(f.id)), CharacterKit.PointSeconds);
            }
            p.Gesture(CharacterKit.Listen, 60f);
            bool sawIt = false;
            CoachingUI.Show($"Checking {p.DisplayName}", CoachQuestions.FaultWhat(f.id, p.DisplayName, TechRng, part.report.Summary(2)),
                right => { sawIt = right; if (!right) Say(p, "Hm, I don't think that's it.", 4f); },
                () =>
                {
                    if (!sawIt || _checkPair != pair || t.pair != pair) { Resume(t); return; }
                    var def = TechniqueFaults.Get(f.id);
                    CoachingUI.Show($"Checking {p.DisplayName}: {def.title.ToLowerInvariant()}", CoachQuestions.FaultFix(f.id, p.DisplayName, TechRng),
                        right => { if (_checkPair == pair && t.pair == pair) Corrected(p, part, f.id, right); }, () => Resume(t),
                        // TECH-006: or show them by playing (3 good shots of 5).
                        PointerInput.TouchMode ? "SHOW BY PLAYING" : "SHOW BY PLAYING (P)",
                        () =>
                        {
                            var walk = WalkModeController.Instance;
                            string why = walk != null && t.pair == pair ? walk.ShowByPlaying(p, f.id) : "They have gone.";
                            if (why != null) Toast(why);
                        });
                });
        }

        void Corrected(Person p, TechniqueParticipant part, FaultId id, bool right)
        {
            var def = TechniqueFaults.Get(id);
            float before = part.faults.Strength(id);
            var hall = _hall != null ? _hall.State : null;
            if (right)
            {
                float now = WorkOnFault(part, id, Tech.fixedReduce);
                hall?.AddManagerBoost(Tech.rightAnswerHappiness);
                p.ShowMood(SpriteFor(Mood.Happy), 4f);
                Say(p, "Got it, thanks!", 4f);
                // TECH-007: the manager shows the fix with their own body.
                var walk = WalkModeController.Instance;
                if (walk != null && walk.Active && walk.Manager != null)
                    walk.Manager.Gesture(CharacterKit.ShowFor(def.look), CharacterKit.ShowSeconds);
                Coached(part, id, $"{def.title}: {Mathf.RoundToInt(before * 100f)} % → {Mathf.RoundToInt(now * 100f)} % (by you)");
            }
            else
            {
                WorkOnFault(part, id, -Tech.wrongCorrection); // the wrong advice makes it worse for now
                p.ShowMood(SpriteFor(Mood.Neutral), 4f);
                Say(p, "That doesn't feel right…", 4f);
            }
        }

        void Resume(TableSlot t)
        {
            if (t == _checkTable)
            {
                if (_checkPerson != null) _checkPerson.Gesture(0, 0f); // stops listening
                _checkTable = null; _checkPair = null; _checkPerson = null;
            }
            if (t.coaching == null) t.paused = false;
        }

        /// <summary>The pair goes home during a check (the hall closes, a match day…): the panel closes and the
        /// table's pause ends, so it never carries over to the next pair.</summary>
        void EndCheck(Pair pair)
        {
            if (pair == null || pair != _checkPair) return;
            var t = _checkTable;
            if (_checkPerson != null) _checkPerson.Gesture(0, 0f);
            _checkTable = null; _checkPair = null; _checkPerson = null;
            if (t != null && t.coaching == null) t.paused = false;
            CoachingUI.Cancel();
        }

        // ---------------------------------------------------------------- Markers

        class Marker { public TextMeshPro text; public Person who; }
        readonly List<Marker> _markers = new List<Marker>();
        readonly List<Person> _wantMarks = new List<Person>();

        /// <summary>"?" over the person with a question; "!" over players showing a fault near the manager in walk mode.</summary>
        void UpdateMarkers()
        {
            _wantMarks.Clear();
            if (_asker != null && !GameBootstrap.Visiting) _wantMarks.Add(_asker);
            if (_challenger != null && _challenger != _asker && !ManagerPlaying && !MpInvitePending) _wantMarks.Add(_challenger); // TECH-014
            var walk = WalkModeController.Instance;
            var manager = walk != null && walk.Active && !GameBootstrap.Visiting ? walk.Manager : null;
            if (manager != null)
            {
                var at = manager.transform.position;
                foreach (var t in _tables.Values)
                {
                    if (!Checkable(t)) continue;
                    MarkIfNear(t.pair.a, at); MarkIfNear(t.pair.b, at);
                }
            }
            // TECH-005b: rings on the body area of the player the manager can check (or is checking).
            Person hint = _checkPerson != null ? _checkPerson
                : manager != null && walk.CheckTarget != null && Faulty(walk.CheckTarget) ? walk.CheckTarget : null;
            if (hint != _hinted)
            {
                if (_hinted != null) _hinted.FaultHintOn = false;
                _hinted = hint;
                if (_hinted != null) _hinted.FaultHintOn = true;
            }
            while (_markers.Count < _wantMarks.Count) _markers.Add(NewMarker());
            var cam = Camera.main;
            for (int i = 0; i < _markers.Count; i++)
            {
                var m = _markers[i];
                bool on = i < _wantMarks.Count;
                if (m.text.gameObject.activeSelf != on) m.text.gameObject.SetActive(on);
                if (!on) continue;
                var p = _wantMarks[i];
                bool question = p == _asker, game = !question && p == _challenger;
                m.text.text = question ? "?" : game ? "Game?" : "!";
                m.text.fontSize = game ? 3f : 5f;
                m.text.color = question ? new Color(1f, 0.85f, 0.3f) : game ? new Color(0.45f, 0.9f, 0.5f) : new Color(1f, 0.45f, 0.2f);
                // A little bob so it catches the eye.
                m.text.transform.position = p.transform.position + Vector3.up * (2.55f + 0.05f * Mathf.Sin(Time.time * 4f));
                if (cam != null) m.text.transform.rotation = cam.transform.rotation;
            }
        }

        void MarkIfNear(Person p, Vector3 at)
        {
            if (p != _asker && p != _challenger && Faulty(p) && (p.transform.position - at).sqrMagnitude < FaultMarkerRange * FaultMarkerRange) _wantMarks.Add(p);
        }

        Marker NewMarker()
        {
            var go = new GameObject("TechMarker");
            go.transform.SetParent(_peopleRoot, false);
            var t = go.AddComponent<TextMeshPro>();
            t.rectTransform.sizeDelta = new Vector2(0.6f, 0.6f);
            t.alignment = TextAlignmentOptions.Bottom;
            t.textWrappingMode = TextWrappingModes.NoWrap; // "Game?" in one line
            t.fontSize = 5f; // about 0.45 m: seen from the tycoon camera
            t.fontStyle = FontStyles.Bold;
            t.outlineWidth = 0.25f;
            t.outlineColor = new Color32(20, 24, 32, 255);
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return new Marker { text = t };
        }
    }
}
