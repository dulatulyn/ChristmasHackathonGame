using System.Collections.Generic;
using UnityEngine;

namespace Christmas.Audio
{
    public enum Sfx
    {
        StepSnow,
        Jump,
        Land,
        Dash,
        Slide,
        WallJump,
        Climb,
        ShotNut,
        ShotShard,
        ShotShotgun,
        ShotStaff,
        ShotNeedles,
        ShotSnowball,
        ShotSniper,
        Reload,
        ImpactSnow,
        ImpactIce,
        Explosion,
        HitMarker,
        KillConfirm,
        Hurt,
        Death,
        Cast,
        UltReady,
        UltCast,
        HookThrow,
        HookHit,
        Rope,
        Bite,
        Mice,
        Heal,
        Freeze,
        GiftPickup,
        GiftDeliver,
        GiftSteal,
        RoundStart,
        RoundWin,
        RoundLose,
        Countdown,
        UiClick,
        HorseNeigh,
        HorseSpawn,
        EmotePop,
        Kill1,
        Kill2,
        Kill3,
        Kill4,
        Kill5,
        IceEncase,
        IceShatter,
        WallBuild,
        WallBreak,
    }

    public enum MusicTrack
    {
        None,
        Menu,
        Battle,
    }

    public class GameAudio : MonoBehaviour
    {
        const string VolumeKey = "settings.volume";
        public const float SfxLevel = 0.3f;
        const float MusicLevel = 0.3f;
        const string MusicKey = "settings.music";

        static readonly Dictionary<Sfx, string[]> Files = new()
        {
            [Sfx.StepSnow] = new[] { "step_snow_1", "step_snow_2", "step_snow_3", "step_snow_4" },
            [Sfx.Jump] = new[] { "jump" },
            [Sfx.Land] = new[] { "land" },
            [Sfx.Dash] = new[] { "dash" },
            [Sfx.Slide] = new[] { "slide" },
            [Sfx.WallJump] = new[] { "walljump" },
            [Sfx.Climb] = new[] { "climb" },
            [Sfx.ShotNut] = new[] { "shot_nut" },
            [Sfx.ShotShard] = new[] { "shot_shard" },
            [Sfx.ShotShotgun] = new[] { "shot_shotgun" },
            [Sfx.ShotStaff] = new[] { "shot_staff" },
            [Sfx.ShotNeedles] = new[] { "shot_needles" },
            [Sfx.ShotSnowball] = new[] { "shot_snowball" },
            [Sfx.ShotSniper] = new[] { "shot_sniper" },
            [Sfx.Reload] = new[] { "reload" },
            [Sfx.ImpactSnow] = new[] { "impact_snow" },
            [Sfx.ImpactIce] = new[] { "impact_ice" },
            [Sfx.Explosion] = new[] { "explosion_snow" },
            [Sfx.HitMarker] = new[] { "hitmarker" },
            [Sfx.KillConfirm] = new[] { "kill" },
            [Sfx.Hurt] = new[] { "hurt" },
            [Sfx.Death] = new[] { "death" },
            [Sfx.Cast] = new[] { "cast" },
            [Sfx.UltReady] = new[] { "ult_ready" },
            [Sfx.UltCast] = new[] { "ult_cast" },
            [Sfx.HookThrow] = new[] { "hook_throw" },
            [Sfx.HookHit] = new[] { "hook_hit" },
            [Sfx.Rope] = new[] { "rope" },
            [Sfx.Bite] = new[] { "bite" },
            [Sfx.Mice] = new[] { "mice" },
            [Sfx.Heal] = new[] { "heal" },
            [Sfx.Freeze] = new[] { "freeze" },
            [Sfx.GiftPickup] = new[] { "gift_pickup" },
            [Sfx.GiftDeliver] = new[] { "gift_deliver" },
            [Sfx.GiftSteal] = new[] { "gift_steal" },
            [Sfx.RoundStart] = new[] { "round_start" },
            [Sfx.RoundWin] = new[] { "round_win" },
            [Sfx.RoundLose] = new[] { "round_lose" },
            [Sfx.Countdown] = new[] { "countdown" },
            [Sfx.UiClick] = new[] { "ui_click" },
            [Sfx.HorseNeigh] = new[] { "horse_neigh" },
            [Sfx.HorseSpawn] = new[] { "horse_spawn" },
            [Sfx.EmotePop] = new[] { "emote_pop" },
            [Sfx.Kill1] = new[] { "kill_1" },
            [Sfx.Kill2] = new[] { "kill_2" },
            [Sfx.Kill3] = new[] { "kill_3" },
            [Sfx.Kill4] = new[] { "kill_4" },
            [Sfx.Kill5] = new[] { "kill_5" },
            [Sfx.IceEncase] = new[] { "ice_encase" },
            [Sfx.IceShatter] = new[] { "ice_shatter" },
            [Sfx.WallBuild] = new[] { "wall_build" },
            [Sfx.WallBreak] = new[] { "wall_break" },
        };

        static GameAudio instance;
        static float volume = -1f;
        static int musicOn = -1;

        readonly Dictionary<string, AudioClip> clips = new();
        readonly List<AudioSource> spatial = new();
        readonly List<AudioSource> flat = new();
        readonly List<AudioSource> voices = new();
        AudioSource musicA;
        AudioSource musicB;
        AudioSource wind;
        AudioSource town;
        MusicTrack currentTrack = MusicTrack.None;
        MusicTrack wantedTrack = MusicTrack.Menu;
        bool ambienceOn;
        int nextSpatial;
        int nextFlat;

        public static float Volume
        {
            get
            {
                if (volume < 0f) volume = PlayerPrefs.GetFloat(VolumeKey, 0.8f);
                return volume;
            }
            set
            {
                volume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(VolumeKey, volume);
                AudioListener.volume = volume;
            }
        }

        public static bool MusicOn
        {
            get
            {
                if (musicOn < 0) musicOn = PlayerPrefs.GetInt(MusicKey, 1);
                return musicOn == 1;
            }
            set
            {
                musicOn = value ? 1 : 0;
                PlayerPrefs.SetInt(MusicKey, musicOn);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Application.isBatchMode || instance != null) return;
            var go = new GameObject("GameAudio");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<GameAudio>();
        }

        void Awake()
        {
            AudioListener.volume = Volume;
            for (int i = 0; i < 28; i++) spatial.Add(NewSource($"Spatial{i}", true));
            for (int i = 0; i < 10; i++) flat.Add(NewSource($"Flat{i}", false));
            for (int i = 0; i < 4; i++) voices.Add(NewSource($"Voice{i}", false));
            musicA = NewSource("MusicA", false);
            musicB = NewSource("MusicB", false);
            musicA.loop = musicB.loop = true;
            wind = NewSource("Wind", false);
            town = NewSource("Town", false);
            wind.loop = town.loop = true;
            gameObject.AddComponent<MatchAudio>();
        }

        AudioSource NewSource(string name, bool is3D)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = is3D ? 1f : 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 2f;
            source.maxDistance = 40f;
            source.dopplerLevel = 0f;
            return source;
        }

        public static AudioClip Clip(string folder, string name)
        {
            if (instance == null || string.IsNullOrEmpty(name)) return null;
            string key = folder + "/" + name;
            if (instance.clips.TryGetValue(key, out var clip)) return clip;
            clip = Resources.Load<AudioClip>($"Audio/{key}");
            instance.clips[key] = clip;
            return clip;
        }

        static AudioClip Pick(Sfx sfx)
        {
            if (!Files.TryGetValue(sfx, out var names)) return null;
            return Clip("Sfx", names[Random.Range(0, names.Length)]);
        }

        public static void Play(Sfx sfx, Vector3 position, float volumeScale = 1f, float range = 40f, float pitchVariance = 0.07f)
        {
            if (instance == null) return;
            var clip = Pick(sfx);
            if (clip == null) return;
            var listener = instance.ListenerPosition();
            if ((listener - position).sqrMagnitude > range * range * 1.1f) return;
            var source = instance.spatial[instance.nextSpatial];
            instance.nextSpatial = (instance.nextSpatial + 1) % instance.spatial.Count;
            source.transform.position = position;
            source.maxDistance = range;
            source.pitch = 1f + Random.Range(-pitchVariance, pitchVariance);
            source.volume = volumeScale * SfxLevel;
            source.clip = clip;
            source.Play();
        }

        public static void PlayUi(Sfx sfx, float volumeScale = 1f)
        {
            if (instance == null) return;
            var clip = Pick(sfx);
            if (clip == null) return;
            var source = instance.flat[instance.nextFlat];
            instance.nextFlat = (instance.nextFlat + 1) % instance.flat.Count;
            source.pitch = 1f;
            source.volume = volumeScale * SfxLevel;
            source.clip = clip;
            source.Play();
        }

        public static float PlayVoice(string clipName, Vector3? position, float volumeScale = 1f, float range = 45f)
        {
            if (instance == null) return 0f;
            var clip = Clip("Voice", clipName);
            if (clip == null) return 0f;
            if (position.HasValue)
            {
                var listener = instance.ListenerPosition();
                if ((listener - position.Value).sqrMagnitude > range * range) return 0f;
                var source = instance.spatial[instance.nextSpatial];
                instance.nextSpatial = (instance.nextSpatial + 1) % instance.spatial.Count;
                source.transform.position = position.Value;
                source.maxDistance = range;
                source.pitch = 1f;
                source.volume = volumeScale;
                source.clip = clip;
                source.Play();
                return clip.length;
            }
            AudioSource free = instance.voices[0];
            foreach (var candidate in instance.voices)
            {
                if (!candidate.isPlaying)
                {
                    free = candidate;
                    break;
                }
            }
            free.pitch = 1f;
            free.volume = volumeScale;
            free.clip = clip;
            free.Play();
            return clip.length;
        }

        public static AudioSource AttachLoop(Transform parent, string clipName, float volumeScale = 0.8f, float range = 35f)
        {
            if (instance == null || parent == null) return null;
            var clip = Clip("Sfx", clipName);
            if (clip == null) return null;
            var go = new GameObject("Loop_" + clipName);
            go.transform.SetParent(parent, false);
            var source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 2f;
            source.maxDistance = range;
            source.dopplerLevel = 0f;
            source.volume = volumeScale * SfxLevel;
            source.Play();
            return source;
        }

        public static void SetMusic(MusicTrack track)
        {
            if (instance != null) instance.wantedTrack = track;
        }

        public static void SetAmbience(bool on)
        {
            if (instance != null) instance.ambienceOn = on;
        }

        Vector3 ListenerPosition()
        {
            var listener = FindListener();
            return listener != null ? listener.transform.position : Vector3.zero;
        }

        AudioListener cachedListener;

        AudioListener FindListener()
        {
            if (cachedListener != null && cachedListener.isActiveAndEnabled) return cachedListener;
            cachedListener = FindAnyObjectByType<AudioListener>();
            return cachedListener;
        }

        void Update()
        {
            UpdateMusic();
            UpdateAmbience();
        }

        void UpdateMusic()
        {
            var target = MusicOn ? wantedTrack : MusicTrack.None;
            if (target != currentTrack)
            {
                currentTrack = target;
                var next = musicA.isPlaying && musicA.volume > 0.01f ? musicB : musicA;
                var clip = target switch
                {
                    MusicTrack.Menu => Clip("Music", "music_menu"),
                    MusicTrack.Battle => Clip("Music", "music_battle"),
                    _ => null,
                };
                if (clip != null)
                {
                    next.clip = clip;
                    next.volume = 0f;
                    next.Play();
                }
            }

            float wanted = (currentTrack == MusicTrack.Battle ? 0.22f : 0.35f) * MusicLevel;
            foreach (var source in new[] { musicA, musicB })
            {
                bool active = source.clip != null && currentTrack != MusicTrack.None && source.clip == ClipFor(currentTrack);
                source.volume = Mathf.MoveTowards(source.volume, active ? wanted : 0f, Time.unscaledDeltaTime * 0.4f);
                if (!active && source.volume <= 0f && source.isPlaying) source.Stop();
            }
        }

        AudioClip ClipFor(MusicTrack track) => track switch
        {
            MusicTrack.Menu => Clip("Music", "music_menu"),
            MusicTrack.Battle => Clip("Music", "music_battle"),
            _ => null,
        };

        void UpdateAmbience()
        {
            if (wind.clip == null) wind.clip = Clip("Sfx", "wind_loop");
            if (town.clip == null) town.clip = Clip("Sfx", "town_loop");
            float windTarget = (ambienceOn ? 0.28f : 0.16f) * SfxLevel;
            float townTarget = (ambienceOn ? 0.12f : 0f) * SfxLevel;
            if (wind.clip != null && !wind.isPlaying) wind.Play();
            if (town.clip != null && !town.isPlaying && townTarget > 0f) town.Play();
            wind.volume = Mathf.MoveTowards(wind.volume, windTarget, Time.unscaledDeltaTime * 0.2f);
            town.volume = Mathf.MoveTowards(town.volume, townTarget, Time.unscaledDeltaTime * 0.2f);
        }

        public static void PlayVictory()
        {
            if (instance == null) return;
            var clip = Clip("Music", "music_victory");
            if (clip == null) return;
            var source = instance.flat[instance.nextFlat];
            instance.nextFlat = (instance.nextFlat + 1) % instance.flat.Count;
            source.pitch = 1f;
            source.volume = 0.7f * MusicLevel;
            source.clip = clip;
            source.Play();
        }
    }
}
