using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Trainoro
{
    /// <summary>
    /// Plays the club's sounds (M6 step 8, AUD-001) and the calm music (AUD-002, DR-029).
    /// One-shots go through a small pool of 2D voices mixed from the camera's point of view (<see cref="AudioModel"/>):
    /// gain by distance, pan by side, inaudible ones skipped. Which world sounds are played at all is decided by the
    /// callers (DR-029: only the tapped person / table). Created automatically if the scene has none. SETTINGS has two
    /// saved levels: SOUND (effects) and MUSIC. Static calls are safe when no instance exists (tests, editor).
    /// </summary>
    public sealed class ClubAudio : MonoBehaviour
    {
        public SoundBank bank;
        [Tooltip("Voices for one-shots. Phones mix ~32 cheaply; 16 is plenty and keeps CPU low.")]
        public int voices = 16;

        public static ClubAudio Instance { get; private set; }

        const string LevelPrefKey = "trainoro.soundLevel";
        const string MusicPrefKey = "trainoro.musicLevel";

        sealed class Voice { public AudioSource src; public int id = -1; public float until; }
        readonly List<Voice> _voices = new List<Voice>();
        readonly SoundLimiter _limiter = new SoundLimiter();
        readonly Dictionary<Sfx, AudioClip[]> _clips = new Dictionary<Sfx, AudioClip[]>();
        AudioSource _ambience, _music;
        Camera _cam;
        int _track = -1;
        float _trackStart;
        readonly System.Random _rnd = new System.Random();

        /// <summary>SETTINGS sound level (effects): 0 off … 3 high.</summary>
        public static int Level
        {
            get => PlayerPrefs.GetInt(LevelPrefKey, AudioModel.DefaultLevel);
            set => PlayerPrefs.SetInt(LevelPrefKey, Mathf.Clamp(value, 0, AudioModel.Levels.Length - 1));
        }

        /// <summary>SETTINGS music level: 0 off … 3 high.</summary>
        public static int MusicLevel
        {
            get => PlayerPrefs.GetInt(MusicPrefKey, AudioModel.DefaultMusicLevel);
            set => PlayerPrefs.SetInt(MusicPrefKey, Mathf.Clamp(value, 0, AudioModel.Levels.Length - 1));
        }

        static float SfxGain => AudioModel.LevelVolume(Level);
        static float MusicGain => AudioModel.LevelVolume(MusicLevel);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            Ensure();
            SceneManager.sceneLoaded -= OnSceneLoaded; // the editor may keep the old subscription
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        /// <summary>KI-186: "New game" reloads the scene, which takes the sound player with it: make a new one.</summary>
        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Ensure();

        /// <summary>Makes the sound player if there is none.</summary>
        public static void Ensure()
        {
            if (Instance == null) new GameObject("ClubAudio").AddComponent<ClubAudio>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            if (bank == null) bank = Resources.Load<SoundBank>(SoundBank.ResourcePath); // AUD-001 (Trainoro → Update Audio)
            if (bank == null) bank = SoundBank.CreateDefault();                         // placeholders
            if (FindFirstObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
            AudioListener.volume = 1f; // levels are applied per source (SOUND / MUSIC)
            for (int i = 0; i < Mathf.Max(1, voices); i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                _voices.Add(new Voice { src = src });
            }
            var amb = bank.Get(Sfx.AmbHall);
            if (amb != null && amb.enabled)
            {
                var ambClips = ClipsFor(Sfx.AmbHall);
                if (ambClips.Length > 0)
                {
                    _ambience = gameObject.AddComponent<AudioSource>();
                    _ambience.clip = ambClips[0];
                    _ambience.loop = true;
                    _ambience.spatialBlend = 0f;
                    _ambience.priority = 0;
                    _ambience.volume = amb.volume * SfxGain;
                    _ambience.Play();
                }
            }
            _music = gameObject.AddComponent<AudioSource>();
            _music.playOnAwake = false;
            _music.spatialBlend = 0f;
            _music.priority = 0;
            _music.loop = false;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            float now = Time.unscaledTime;
            foreach (var v in _voices)
                if (v.id >= 0 && (now >= v.until || !v.src.isPlaying)) { _limiter.Stopped(v.id); v.id = -1; }
            if (_ambience != null) _ambience.volume = bank.Get(Sfx.AmbHall).volume * SfxGain;
            UpdateMusic(now);
        }

        /// <summary>Calm tracks one after another, faded in and out; nothing when there are no tracks or MUSIC is off.</summary>
        void UpdateMusic(float now)
        {
            var tracks = bank.music;
            if (tracks == null || tracks.Length == 0 || MusicGain <= 0f)
            {
                if (_music.isPlaying) _music.Stop();
                _track = -1;
                return;
            }
            if (!_music.isPlaying)
            {
                int next = AudioModel.NextTrack(tracks.Length, _track, _rnd);
                if (next < 0 || tracks[next] == null) return;
                _track = next;
                _music.clip = tracks[next];
                _music.Play();
                _trackStart = now;
            }
            float len = _music.clip != null ? _music.clip.length : 0f;
            float left = len > 0f ? len - _music.time : float.MaxValue;
            _music.volume = bank.musicVolume * MusicGain * AudioModel.MusicFade(now - _trackStart, left, bank.musicFade);
        }

        // ---------------------------------------------------------------- API

        /// <summary>A sound in the hall at <paramref name="position"/> (gain / pan from the camera).</summary>
        public static void Play(Sfx id, Vector3 position, float volume = 1f)
        {
            if (Instance != null) Instance.PlayAt(id, position, volume, true);
        }

        /// <summary>A UI sound (centred, not affected by the camera).</summary>
        public static void Ui(Sfx id)
        {
            if (Instance != null) Instance.PlayAt(id, Vector3.zero, 1f, false);
        }

        /// <summary>
        /// AUD-005: keeps a looping sound going at <paramref name="position"/> while called with <paramref name="on"/> = true
        /// (call every frame; gain / pan follow the camera). Off stops it. <paramref name="loop"/> is the caller's handle.
        /// </summary>
        public static void Loop(ref AudioSource loop, Sfx id, Vector3 position, bool on)
        {
            var inst = Instance;
            if (!on || inst == null)
            {
                if (loop != null) loop.Stop();
                return;
            }
            var e = inst.bank.Get(id);
            var clips = e != null && e.enabled ? inst.ClipsFor(id) : null;
            if (clips == null || clips.Length == 0) return;
            if (loop == null)
            {
                loop = inst.gameObject.AddComponent<AudioSource>();
                loop.playOnAwake = false;
                loop.spatialBlend = 0f;
                loop.loop = true;
            }
            float gain = e.volume * SfxGain, pan = 0f;
            if (inst._cam == null) inst._cam = Camera.main;
            if (inst._cam != null && e.world)
            {
                var to = position - inst._cam.transform.position;
                float d = to.magnitude;
                gain *= AudioModel.Gain(d, e.refDistance, e.rolloff);
                pan = AudioModel.Pan(Vector3.Dot(to, inst._cam.transform.right), d);
            }
            loop.volume = Mathf.Clamp01(gain);
            loop.panStereo = pan;
            if (!loop.isPlaying)
            {
                loop.clip = clips[0];
                loop.time = Random.Range(0f, loop.clip.length * 0.9f); // two machines don't start in step
                loop.Play();
            }
        }

        void PlayAt(Sfx id, Vector3 position, float volume, bool world)
        {
            float level = SfxGain;
            if (level <= 0f) return;
            var e = bank.Get(id);
            if (e == null || !e.enabled) return;
            float gain = e.volume * volume, pan = 0f;
            if (world && e.world)
            {
                if (_cam == null) _cam = Camera.main;
                if (_cam != null)
                {
                    var to = position - _cam.transform.position;
                    float d = to.magnitude;
                    gain *= AudioModel.Gain(d, e.refDistance, e.rolloff);
                    pan = AudioModel.Pan(Vector3.Dot(to, _cam.transform.right), d);
                }
            }
            if (gain < AudioModel.Audible * e.volume) return;
            var clips = ClipsFor(id);
            if (clips.Length == 0) return;
            float now = Time.unscaledTime;
            if (!_limiter.TryStart((int)id, now, e.minInterval, e.maxVoices)) return;

            var v = FreeVoice();
            if (v.id >= 0) _limiter.Stopped(v.id); // stole the oldest voice
            var clip = clips[Random.Range(0, clips.Length)];
            v.src.clip = clip;
            v.src.volume = Mathf.Clamp01(gain * level * (1f + Random.Range(-e.volumeJitter, e.volumeJitter)));
            v.src.pitch = 1f + Random.Range(-e.pitchJitter, e.pitchJitter);
            v.src.panStereo = pan;
            v.src.Play();
            v.id = (int)id;
            v.until = now + clip.length / Mathf.Max(0.5f, v.src.pitch) + 0.02f;
        }

        Voice FreeVoice()
        {
            foreach (var v in _voices) if (v.id < 0) return v;
            Voice oldest = _voices[0];
            foreach (var v in _voices) if (v.until < oldest.until) oldest = v;
            return oldest;
        }

        AudioClip[] ClipsFor(Sfx id)
        {
            if (_clips.TryGetValue(id, out var c)) return c;
            var e = bank.Get(id);
            var list = new List<AudioClip>();
            if (e != null) foreach (var clip in e.clips) if (clip != null) list.Add(clip);
            if (list.Count == 0 && e != null)
                for (int i = 0; i < Mathf.Max(1, e.placeholderVariants); i++) list.Add(PlaceholderSounds.Clip(id, i));
            c = list.ToArray();
            _clips[id] = c;
            return c;
        }

        /// <summary>For tests / DevStats: how many voices are busy.</summary>
        public int BusyVoices { get { int n = 0; foreach (var v in _voices) if (v.id >= 0) n++; return n; } }

        /// <summary>For tests: the music track playing (−1 = none).</summary>
        public int MusicTrack => _music != null && _music.isPlaying ? _track : -1;
    }
}
