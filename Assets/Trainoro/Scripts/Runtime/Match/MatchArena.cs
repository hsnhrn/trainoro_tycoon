using System;
using System.Collections;
using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>
    /// MATCH-006 (DR-131): the arena of a coached league match. Loads its scene far away from the club (which stays as it is,
    /// out of the camera's reach), fills it with people, shows the opening shot, and brings everything back afterwards. What
    /// is played is decided by <see cref="LiveMatch"/>; <see cref="LiveMatchUI"/> conducts.
    /// </summary>
    public sealed class MatchArena : MonoBehaviour
    {
        const float FadeSeconds = 0.25f, CutSeconds = 0.15f, IntroSeconds = 5f;

        /// <summary>The arenas by league (the Local league plays in the Regional one, with fewer people).</summary>
        static readonly (string scene, int crowd)[] Arenas = { ("Arena_Regional", 14), ("Arena_Regional", 28), ("Arena_National", 120), ("Arena_International", 380) };

        /// <summary>The arena made for a league, whether it is in this build or not.</summary>
        public static (string scene, int crowd) Planned(int division) => Arenas[Mathf.Clamp(division, 0, Arenas.Length - 1)];

        /// <summary>The arena of a league that is in this build: its own, else the next smaller one (null: none).</summary>
        public static (string scene, int crowd)? For(int division)
        {
            for (int d = Mathf.Clamp(division, 0, Arenas.Length - 1); d >= 0; d--)
                if (Application.CanStreamedLevelBeLoaded(Arenas[d].scene)) return Arenas[d];
            return null;
        }

        public ArenaInfo Info { get; private set; }
        /// <summary>Everybody is in their place and the opening shot is over.</summary>
        public bool Ready { get; private set; }
        /// <summary>The opening shot is running.</summary>
        public bool Intro { get; private set; }
        /// <summary>Black screen (loading, or a cut between two games).</summary>
        public bool Dark { get; private set; }

        Scene _scene;
        CanvasGroup _fade;
        Light _sun;
        bool _sunWas, _skip;
        readonly List<Canvas> _hidden = new List<Canvas>();
        Coroutine _run;

        ClubLifeDirector Life => ClubLifeDirector.Instance;

        /// <summary>MATCH-007: the seats and views of a spectator (null: you coach).</summary>
        public WatchSeats Seats { get; private set; }

        /// <param name="visit">MATCH-007: two other clubs play and you watch.</param>
        /// <param name="team">MATCH-009: the bought club's team you coach (null: the main squad).</param>
        public void Open(LiveMatch m, int division, Action shown, ArenaVisit visit = null, RivalClub team = null)
        {
            BuildFade();
            _run = StartCoroutine(OpenRoutine(m, division, shown, visit, team));
        }

        IEnumerator OpenRoutine(LiveMatch m, int division, Action shown, ArenaVisit visit, RivalClub team)
        {
            Dark = true;
            yield return Fade(1f, FadeSeconds);
            HideOthers();
            var pick = For(division);
            if (pick.HasValue && Life != null && WalkModeController.Instance != null)
            {
                var op = SceneManager.LoadSceneAsync(pick.Value.scene, LoadSceneMode.Additive);
                while (op != null && !op.isDone) yield return null;
                _scene = SceneManager.GetSceneByName(pick.Value.scene);
                if (_scene.IsValid())
                    foreach (var r in _scene.GetRootGameObjects())
                        if (r.TryGetComponent<ArenaInfo>(out var info)) Info = info;
                if (Info == null) Debug.LogError($"[Trainoro] {pick.Value.scene} has no ArenaInfo: the match runs without pictures.");
            }
            if (Info != null)
            {
                LightProbes.TetrahedralizeAsync();
                Info.boardNames.textWrappingMode = TMPro.TextWrappingModes.NoWrap; // a long name gets smaller, so names and points stay in line
                foreach (var text in Info.GetComponentsInChildren<TMPro.TMP_Text>(true))
                    if (text != Info.boardNames) text.textPreprocessor = Loc.Shared; // LANG-001: banners and boards; names stay
                if (Info.courtLight != null)
                {
                    _sun = RenderSettings.sun;
                    if (_sun != null) { _sunWas = _sun.enabled; _sun.enabled = false; }
                    Info.courtLight.enabled = true;
                }
                var boot = FindFirstObjectByType<GameBootstrap>(); // CLUB-LOGO: both clubs' flags beside the score
                if (boot != null)
                {
                    var wall = Info.boardNames.transform.parent;
                    ClubFlags.Hanging(wall, new Vector3(-2.77f, 0f, -0.16f), 0.92f, visit != null ? visit.homeLogo : boot.Simulation.EmblemOf(team));
                    ClubFlags.Hanging(wall, new Vector3(2.77f, 0f, -0.16f), 0.92f, visit != null ? visit.awayLogo : boot.Simulation.EmblemOf(m, boot.Simulation.League));
                }
                if (visit != null) Seats = WatchSeats.Create(Info, visit.ticket.Seat);
                yield return Life.EnterArena(Info, m, pick.Value.crowd, visit, Seats, team);
                Life.ArenaPair(m.PairIndex.us, m.PairIndex.them);
                WalkModeController.Instance.CoachCamera = false;
                if (visit != null) View(0); else WalkModeController.Instance.BeginCoaching(Life.ArenaCoach, Info.Centre);
                Shot(0f);
                yield return null; // one frame for everybody to take their pose
                yield return null;
            }
            shown?.Invoke();
            Dark = false;
            if (Info != null)
            {
                Intro = true;
                var light = StartCoroutine(Fade(0f, FadeSeconds));
                for (float t = 0f; t < IntroSeconds && !_skip; t += Mathf.Min(Time.unscaledDeltaTime, 0.1f)) { Shot(t / IntroSeconds); yield return null; }
                Intro = false;
                yield return light;
                yield return Fade(1f, CutSeconds);
                Beams(false);
                WalkModeController.Instance.CoachCamera = true;
                yield return null;
            }
            yield return Fade(0f, CutSeconds);
            Ready = true;
            _run = null;
        }

        /// <summary>The opening shot from above, slowly closer.</summary>
        void Shot(float k)
        {
            var cam = WalkModeController.Instance.transform;
            k = Mathf.SmoothStep(0f, 1f, k);
            cam.position = Vector3.Lerp(Info.shotFrom.position, Info.shotTo.position, k);
            cam.LookAt(Info.shotLook);
            Beams(true);
        }

        /// <summary>The light show of a big arena: only in the opening shot.</summary>
        void Beams(bool on)
        {
            for (int i = 0; i < Info.beams.Length; i++)
            {
                var b = Info.beams[i];
                if (b.gameObject.activeSelf != on) b.gameObject.SetActive(on);
                float t = Time.unscaledTime * 1.1f + i * 1.7f;
                if (on) b.localRotation = Quaternion.Euler(34f * Mathf.Sin(t), 0f, 34f * Mathf.Cos(t * 0.8f));
            }
        }

        public void SkipIntro() => _skip = true;

        /// <summary>MATCH-007: another place to look from (behind a cut, except at the start).</summary>
        public void View(int i) => WalkModeController.Instance.BeginWatching(Seats.views[i].from, Seats.views[i].at);

        /// <summary>A short black cut; <paramref name="change"/> happens in the dark.</summary>
        public void Cut(Action change)
        {
            if (Info == null) { change?.Invoke(); return; }
            Dark = true;
            StartCoroutine(CutRoutine(change));
        }

        IEnumerator CutRoutine(Action change)
        {
            yield return Fade(1f, CutSeconds);
            change?.Invoke();
            yield return null;
            Dark = false;
            yield return Fade(0f, CutSeconds);
        }

        /// <summary>Back to the club; <paramref name="done"/> once it is on the screen again.</summary>
        public void Leave(Action done)
        {
            if (_run != null) StopCoroutine(_run);
            StopAllCoroutines();
            StartCoroutine(LeaveRoutine(done));
        }

        IEnumerator LeaveRoutine(Action done)
        {
            Ready = false; Dark = true;
            yield return Fade(1f, FadeSeconds);
            // Left while the scene was still loading: it has to be there before it can go.
            while (!_scene.IsValid() && SceneManager.sceneCount > 0 && Loading()) yield return null;
            Restore();
            if (_scene.IsValid() && _scene.isLoaded)
            {
                foreach (var r in _scene.GetRootGameObjects()) r.SetActive(false); // its NavMesh first
                yield return SceneManager.UnloadSceneAsync(_scene);
                yield return Resources.UnloadUnusedAssets();
                LightProbes.TetrahedralizeAsync();
            }
            Info = null;
            done?.Invoke();
            yield return Fade(0f, FadeSeconds);
            Destroy(gameObject);
        }

        bool Loading()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                foreach (var a in Arenas) if (s.name == a.scene) { if (s.isLoaded) { _scene = s; return false; } return true; }
            }
            return false;
        }

        void Restore()
        {
            if (Life != null) Life.LeaveArena();
            if (WalkModeController.Instance != null) WalkModeController.Instance.EndCoaching();
            if (_sun != null) { _sun.enabled = _sunWas; _sun = null; }
            foreach (var c in _hidden) if (c != null) c.enabled = true;
            _hidden.Clear();
        }

        void OnDestroy() => Restore();

        /// <summary>The club's own screens (top bar, CLUB window) are away while you are at the match.</summary>
        void HideOthers()
        {
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!c.enabled || !c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay || c.sortingOrder >= LiveMatchUI.Order) continue;
                c.enabled = false;
                _hidden.Add(c);
            }
        }

        void BuildFade()
        {
            var canvas = CreateCanvas("ArenaFade", transform, 49); // over the match screen, under the result picture
            var shade = Img("Fade", canvas.transform, new Color(0.02f, 0.03f, 0.05f, 1f));
            var rt = shade.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            _fade = shade.gameObject.AddComponent<CanvasGroup>();
            _fade.alpha = 0f;
        }

        IEnumerator Fade(float to, float seconds)
        {
            _fade.gameObject.SetActive(true);
            _fade.blocksRaycasts = to > 0f;
            for (float from = _fade.alpha, t = 0f; t < seconds;)
            {
                t += Time.unscaledDeltaTime;
                _fade.alpha = Mathf.Lerp(from, to, t / seconds);
                yield return null;
            }
            _fade.alpha = to;
            if (to <= 0f) _fade.gameObject.SetActive(false);
        }
    }
}
