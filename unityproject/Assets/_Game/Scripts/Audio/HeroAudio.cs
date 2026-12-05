using Christmas.Heroes;
using Christmas.UI;
using UnityEngine;

namespace Christmas.Audio
{
    public class HeroAudio : MonoBehaviour
    {
        HeroAvatar avatar;
        Vector3 lastPosition;
        float stepTimer;
        float airTime;
        MoveState previousState;
        float nextPain;
        float nextQuip;
        float lastUltCharge;
        AudioSource loop;
        HeroState loopState;

        public static float VoiceBusyUntil { get; set; }

        void Awake() => avatar = GetComponent<HeroAvatar>();

        void OnEnable()
        {
            avatar.Motor.Dashed += OnDashed;
            avatar.Motor.SlideStarted += OnSlide;
            avatar.Motor.AirJumped += OnAirJump;
            avatar.Motor.WallJumped += OnWallJump;
            avatar.Motor.Climbed += OnClimb;
            avatar.Weapon.FiredVisual += OnFired;
            avatar.Weapon.ReloadStarted += OnReload;
            avatar.Abilities.Cast += OnCast;
            avatar.Health.Damaged += OnDamaged;
            avatar.Health.DeadChanged += OnDeadChanged;
            lastPosition = transform.position;
        }

        void OnDisable()
        {
            avatar.Motor.Dashed -= OnDashed;
            avatar.Motor.SlideStarted -= OnSlide;
            avatar.Motor.AirJumped -= OnAirJump;
            avatar.Motor.WallJumped -= OnWallJump;
            avatar.Motor.Climbed -= OnClimb;
            avatar.Weapon.FiredVisual -= OnFired;
            avatar.Weapon.ReloadStarted -= OnReload;
            avatar.Abilities.Cast -= OnCast;
            avatar.Health.Damaged -= OnDamaged;
            avatar.Health.DeadChanged -= OnDeadChanged;
            StopLoop();
        }

        bool Local => avatar.IsLocalHuman;
        float Near => Local ? 0.75f : 1f;
        Vector3 Feet => transform.position + Vector3.up * 0.1f;
        Vector3 Chest => transform.position + Vector3.up * 1.2f;

        void Update()
        {
            if (!avatar.IsSpawned || avatar.Definition == null) return;
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 delta = transform.position - lastPosition;
            lastPosition = transform.position;
            float speed = new Vector2(delta.x, delta.z).magnitude / dt;
            if (speed > 40f) speed = 0f;
            var state = avatar.Motor.State.Value;

            if (avatar.Health.IsAlive && state is MoveState.Grounded or MoveState.Crouch && speed > 1.2f && avatar.Abilities.State.Value == HeroState.None)
            {
                stepTimer -= dt * Mathf.Clamp(speed / 4.5f, 0.6f, 1.8f);
                if (stepTimer <= 0f)
                {
                    stepTimer = 0.34f;
                    GameAudio.Play(Sfx.StepSnow, Feet, (Local ? 0.35f : 0.55f) * (state == MoveState.Crouch ? 0.5f : 1f), 22f, 0.12f);
                }
            }

            if (state == MoveState.Air) airTime += dt;
            if (previousState != MoveState.Air && state == MoveState.Air && delta.y > 0.02f) GameAudio.Play(Sfx.Jump, Chest, 0.5f * Near, 20f);
            if (previousState == MoveState.Air && state != MoveState.Air)
            {
                if (airTime > 0.35f) GameAudio.Play(Sfx.Land, Feet, Mathf.Clamp01(airTime) * 0.8f * Near, 22f);
                airTime = 0f;
            }
            previousState = state;

            UpdateLoop();
            UpdateUltReady();
        }

        void UpdateUltReady()
        {
            if (!Local) return;
            float charge = avatar.Abilities.UltFraction;
            if (lastUltCharge < 0.999f && charge >= 0.999f) GameAudio.PlayUi(Sfx.UltReady, 0.6f);
            lastUltCharge = charge;
        }

        void UpdateLoop()
        {
            var state = avatar.Health.IsAlive ? avatar.Abilities.State.Value : HeroState.None;
            if (state == loopState) return;
            loopState = state;
            StopLoop();
            string clip = state switch
            {
                HeroState.Sleigh => "sleigh_loop",
                HeroState.GiantBall => "rolling_loop",
                HeroState.Laser => "laser_loop",
                _ => null,
            };
            if (clip != null) loop = GameAudio.AttachLoop(transform, clip, 0.7f);
        }

        void StopLoop()
        {
            if (loop != null) Destroy(loop.gameObject);
            loop = null;
        }

        void OnDashed() => GameAudio.Play(Sfx.Dash, Chest, 0.7f * Near, 25f);
        void OnSlide() => GameAudio.Play(Sfx.Slide, Feet, 0.6f * Near, 22f);
        void OnAirJump() => GameAudio.Play(Sfx.Jump, Chest, 0.6f * Near, 22f, 0.12f);
        void OnWallJump(Vector3 point, Vector3 normal) => GameAudio.Play(Sfx.WallJump, point, 0.7f * Near, 25f);
        void OnClimb() => GameAudio.Play(Sfx.Climb, Chest, 0.6f * Near, 20f);

        void OnFired()
        {
            var sfx = avatar.Abilities.State.Value switch
            {
                HeroState.Sniper => Sfx.ShotSniper,
                HeroState.Barrage => Sfx.ShotNut,
                _ => avatar.Hero.Value switch
                {
                    HeroId.Nutcracker => Sfx.ShotNut,
                    HeroId.MouseKing => Sfx.ShotShotgun,
                    HeroId.SnowMaiden => Sfx.ShotShard,
                    HeroId.DedMoroz => Sfx.ShotStaff,
                    HeroId.ChristmasTree => Sfx.ShotNeedles,
                    _ => Sfx.ShotSnowball,
                },
            };
            float loud = sfx == Sfx.ShotSniper ? 1f : 0.55f;
            GameAudio.Play(sfx, Chest, loud * (Local ? 0.8f : 1f), sfx == Sfx.ShotSniper ? 90f : 45f);
        }

        void OnReload()
        {
            if (Local) GameAudio.PlayUi(Sfx.Reload, 0.5f);
            else GameAudio.Play(Sfx.Reload, Chest, 0.4f, 12f);
        }

        void OnCast(AbilitySlot slot)
        {
            var sfx = (avatar.Hero.Value, slot) switch
            {
                (HeroId.ChristmasTree, AbilitySlot.Ability2) => Sfx.HookThrow,
                (HeroId.ChristmasTree, AbilitySlot.Ability1) => Sfx.Heal,
                (HeroId.SnowMaiden, AbilitySlot.Ability2) => Sfx.Rope,
                (HeroId.MouseKing, AbilitySlot.Ability1) => Sfx.Bite,
                (HeroId.MouseKing, AbilitySlot.Ultimate) => Sfx.Mice,
                (HeroId.DedMoroz, AbilitySlot.Ability1) => Sfx.Freeze,
                (_, AbilitySlot.Ultimate) => Sfx.UltCast,
                _ => Sfx.Cast,
            };
            GameAudio.Play(sfx, Chest, 0.8f, slot == AbilitySlot.Ultimate ? 70f : 35f);
            if (slot == AbilitySlot.Ultimate)
            {
                if (sfx != Sfx.UltCast) GameAudio.Play(Sfx.UltCast, Chest, 0.6f, 70f);
                Say("ult", 1f, true);
            }
        }

        void OnDamaged(float amount)
        {
            if (Local) GameAudio.PlayUi(Sfx.Hurt, Mathf.Clamp(amount / 60f, 0.3f, 0.9f));
            if (Time.time < nextPain || !avatar.Health.IsAlive) return;
            nextPain = Time.time + 2.2f;
            if (Random.value < (Local ? 0.6f : 0.35f)) Say("pain", 0.8f, false);
        }

        void OnDeadChanged(bool dead)
        {
            if (!dead) return;
            GameAudio.Play(Sfx.Death, Chest, 0.9f, 45f);
            Say("death", 1f, false);
        }

        public void SayKill()
        {
            if (Time.time < nextQuip) return;
            nextQuip = Time.time + 6f;
            if (Random.value < 0.7f) Say("kill", 1f, true);
        }

        public void SayGift(string kind)
        {
            if (Time.time < nextQuip) return;
            nextQuip = Time.time + 5f;
            if (Random.value < 0.6f) Say(kind, 0.9f, true);
        }

        public float Say(string kind, float volumeScale, bool subtitle)
        {
            if (avatar.Definition == null || !VoiceLines.Single.TryGetValue((avatar.Hero.Value, kind), out var lines) || lines.Length == 0) return 0f;
            var line = lines[Random.Range(0, lines.Length)];
            float length = GameAudio.PlayVoice(line.Clip, Local ? null : Chest, volumeScale, kind == "ult" ? 70f : 40f);
            if (length > 0f && subtitle && (Local || kind == "ult"))
                Subtitles.Show(avatar.Definition.displayName.ToString(), line.Text.ToString(), length + 0.4f, avatar.Definition.color);
            return length;
        }
    }
}
