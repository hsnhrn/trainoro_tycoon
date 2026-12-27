using System;
using System.Collections;
using Trainoro.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>
    /// LOC-001 phase B: shows one of the club's halls. The first hall lives in the main scene; every other hall is shown
    /// in its locality's site scene (own building, interior, landscape and baked lighting), loaded additively while the
    /// main scene's hall is hidden. Only one site is loaded at a time. Presenters follow <see cref="HallShown"/>.
    /// </summary>
    public sealed class HallStage : MonoBehaviour
    {
        /// <summary>A hall is now drawn: the view to act on and its state.</summary>
        public event Action<TrainingHallView, FacilityState> HallShown;

        public TrainingHallView View { get; private set; }
        public FacilityState Hall => View != null ? View.State : null;
        public bool Busy { get; private set; }

        ClubSimulation _sim;
        TrainingHallView _home;
        HallSiteCatalog _catalog;
        OrbitCameraController _orbit;
        Vector2 _homeMin, _homeMax;
        Vector3 _homeFocus;
        Scene _siteScene;
        SiteInfo _site;
        CanvasGroup _fade;
        TMP_Text _fadeText;
        const float FadeSeconds = 0.25f;

        public void Init(ClubSimulation sim, TrainingHallView home, HallSiteCatalog catalog)
        {
            _sim = sim;
            _home = home;
            _catalog = catalog;
            View = home;
            if (home != null) DrawOrder.Apply(home.transform); // PERF-002
            _orbit = FindFirstObjectByType<OrbitCameraController>();
            if (_orbit != null) { _homeMin = _orbit.focusBoundsMin; _homeMax = _orbit.focusBoundsMax; _homeFocus = _orbit.focusPoint; }
            BuildFade();
        }

        /// <summary>The building of a hall: towns may share one (REGION-001). Null: the home hall in the main scene.</summary>
        public HallSiteCatalog.Site SiteFor(FacilityState hall) =>
            hall == null || _catalog == null ? null : _catalog.Find(_sim.Locality(hall.LocalityId)?.SiteId ?? hall.LocalityId, hall.Size);

        FacilityState _next;

        /// <summary>The name on the sign of a visited club (null: our own).</summary>
        public string VisitedName { get; set; }

        public void Show(FacilityState hall)
        {
            if (hall == null) return;
            if (Busy) { _next = hall; return; } // shown as soon as the site being loaded is up
            if (hall == Hall && View != null) return;
            // KI-177: walking ends with the hall. The home hall comes without a loading screen, so walk mode didn't notice and
            // left the manager standing at the old hall's coordinates, out on the road.
            if (WalkModeController.Instance != null) WalkModeController.Instance.Exit();
            var site = SiteFor(hall);
            if (site == null || !Application.CanStreamedLevelBeLoaded(site.sceneName)) { ShowHome(hall); return; }
            StartCoroutine(ShowSite(site, hall));
        }

        void ShowHome(FacilityState hall)
        {
            var old = _siteScene;
            Hide(old); // its walls and NavMesh must not mix with the hall shown next
            _home.gameObject.SetActive(true);
            Present(_home, hall, _homeMin, _homeMax, _homeFocus);
            _site = null;
            _siteScene = default;
            if (Application.isPlaying && old.IsValid()) StartCoroutine(UnloadAndClean(old));
            else Unload(old);
        }

        IEnumerator ShowSite(HallSiteCatalog.Site site, FacilityState hall)
        {
            Busy = true;
            var l = _sim.Locality(hall.LocalityId);
            yield return Fade(1f, $"{hall.DisplayName}\n<size=26>{(l != null ? l.displayName : "")}</size>");

            var old = default(Scene);
            if (!_siteScene.IsValid() || _siteScene.name != site.sceneName)
            {
                old = _siteScene;
                var op = SceneManager.LoadSceneAsync(site.sceneName, LoadSceneMode.Additive);
                while (op != null && !op.isDone) yield return null;
                _siteScene = SceneManager.GetSceneByName(site.sceneName);
                _site = null;
                if (_siteScene.IsValid())
                    foreach (var r in _siteScene.GetRootGameObjects())
                        if ((_site = r.GetComponentInChildren<SiteInfo>(true)) != null) break;
                if (_site == null || _site.view == null)
                {
                    Debug.LogError($"[Trainoro] Site scene '{site.sceneName}' has no SiteInfo with a hall view; showing the hall in the main scene.");
                    var broken = _siteScene;
                    _siteScene = old;
                    Unload(broken);
                    Busy = false;
                    yield return Fade(0f, null);
                    ShowHome(hall);
                    ShowNext();
                    yield break;
                }
                if (_site.bakeSun != null) _site.bakeSun.enabled = false; // the main scene's sun lights every site
                LightProbes.TetrahedralizeAsync(); // merge the site's probes with the loaded set
                if (_site.signName != null) ClubSignView.AttachTo(_site.signName, _sim.Club);
            }
            ClubSignView.SetVisited(_site.signName, VisitedName);
            if (_site.signHall != null) _site.signHall.text = VisitedName != null && l != null ? l.displayName : hall.DisplayName;

            _home.gameObject.SetActive(false);
            Hide(old); // the previous site's walls and NavMesh must not mix with this one's bake
            Present(_site.view, hall, _site.focusBoundsMin, _site.focusBoundsMax, _site.focusPoint);
            _home.Release(); // KI-127: its rooms and furniture aren't needed until it is shown again
            yield return UnloadAndClean(old); // after the new view is in use: nothing refers to the old site any more
            yield return Fade(0f, null);
            Busy = false;
            ShowNext();
        }

        void ShowNext()
        {
            var hall = _next;
            _next = null;
            if (hall != null) Show(hall);
        }

        void Present(TrainingHallView view, FacilityState hall, Vector2 min, Vector2 max, Vector3 focus)
        {
            if (view.State != hall) view.Bind(hall);
            bool moved = view != View;
            if (moved) DrawOrder.Apply(view.transform); // PERF-002
            View = view;
            if (_orbit != null && moved)
            {
                _orbit.focusBoundsMin = min;
                _orbit.focusBoundsMax = max;
                _orbit.JumpTo(focus);
                _orbit.SetHome(focus); // CAM-001: ⌂ returns to this hall's view
            }
            HallShown?.Invoke(view, hall);
        }

        static void Hide(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return;
            foreach (var r in scene.GetRootGameObjects()) r.SetActive(false);
        }

        static AsyncOperation Unload(Scene scene) =>
            scene.IsValid() && scene.isLoaded ? SceneManager.UnloadSceneAsync(scene) : null;

        /// <summary>PERF-001: unloading a scene leaves its pictures and models in memory until Unity is told to drop them
        /// (six visits left about 95 MB behind).</summary>
        static IEnumerator UnloadAndClean(Scene old)
        {
            yield return Unload(old);
            yield return Resources.UnloadUnusedAssets();
        }

        // ---------------------------------------------------------------- Fade while the site loads

        void BuildFade()
        {
            var canvas = CreateCanvas("HallStageFade", transform, 70);
            var shade = Img("Fade", canvas.transform, new Color(0.03f, 0.04f, 0.07f, 1f));
            var rt = shade.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            _fade = shade.gameObject.AddComponent<CanvasGroup>();
            _fadeText = Txt("Text", shade.transform, 40, TextAnchor.MiddleCenter, FontStyle.Bold, Accent);
            var tr = _fadeText.rectTransform;
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
            _fade.alpha = 0f;
            _fade.blocksRaycasts = false;
            shade.gameObject.SetActive(false);
        }

        IEnumerator Fade(float to, string text)
        {
            if (_fade == null) yield break;
            if (text != null) _fadeText.text = text;
            _fade.gameObject.SetActive(true);
            _fade.blocksRaycasts = true;
            float from = _fade.alpha, t = 0f;
            while (t < FadeSeconds)
            {
                t += Time.unscaledDeltaTime;
                _fade.alpha = Mathf.Lerp(from, to, t / FadeSeconds);
                yield return null;
            }
            _fade.alpha = to;
            if (to <= 0f) { _fade.blocksRaycasts = false; _fade.gameObject.SetActive(false); }
        }
    }
}
