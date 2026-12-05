using Christmas.Audio;
using Christmas.Heroes;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Christmas.Emotes
{
    [DefaultExecutionOrder(200)]
    public class HeroEmotes : MonoBehaviour
    {
        HeroAvatar avatar;
        PlayableGraph graph;
        bool graphActive;
        int current = -1;
        float startTime;
        float endTime;
        Vector3 startPosition;
        float oneShotEnd;

        public bool Playing => current >= 0;

        void Awake() => avatar = GetComponent<HeroAvatar>();

        void OnDisable() => StopLocal();

        public void Request(int index)
        {
            if (!avatar.IsOwner || !avatar.Health.IsAlive) return;
            var library = EmoteLibrary.Instance;
            if (library == null || index < 0 || index >= library.emotes.Length) return;
            avatar.EmoteRpc(index);
        }

        public void PlayLocal(int index)
        {
            var library = EmoteLibrary.Instance;
            if (library == null || index < 0 || index >= library.emotes.Length || avatar.Definition == null) return;
            StopLocal();
            var entry = library.emotes[index];
            current = index;
            startTime = Time.time;
            endTime = Time.time + Mathf.Max(0.5f, entry.duration);
            startPosition = transform.position;
            GameAudio.Play(Sfx.EmotePop, transform.position + Vector3.up, 0.6f, 25f);
            var animator = avatar.ModelAnimator;
            if (entry.clip != null && animator != null && animator.isHuman && animator.isActiveAndEnabled)
                StartGraph(animator, entry.clip, entry.loop, 1f);
            SetWeaponVisible(false);
            if (avatar.IsLocalHuman && Core.ThirdPersonCamera.Instance != null) Core.ThirdPersonCamera.Instance.EmoteView = true;
        }

        public void PlayClimb(float duration)
        {
            var library = EmoteLibrary.Instance;
            var animator = avatar.ModelAnimator;
            if (library == null || library.climb == null || animator == null || !animator.isHuman || !animator.isActiveAndEnabled) return;
            StopLocal();
            StartGraph(animator, library.climb, false, library.climb.length / Mathf.Max(0.1f, duration));
            oneShotEnd = Time.time + duration + 0.05f;
        }

        void StartGraph(Animator animator, AnimationClip clip, bool loop, float speed)
        {
            graph = PlayableGraph.Create($"Emote_{name}");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            var output = AnimationPlayableOutput.Create(graph, "Emote", animator);
            var playable = AnimationClipPlayable.Create(graph, clip);
            playable.SetApplyFootIK(true);
            playable.SetSpeed(speed);
            if (!loop) playable.SetDuration(clip.length);
            output.SetSourcePlayable(playable);
            graph.Play();
            graphActive = true;
        }

        void SetWeaponVisible(bool visible)
        {
            var model = avatar.ModelRoot;
            if (model == null) return;
            foreach (var hold in model.GetComponentsInChildren<WeaponHold>(true))
                foreach (var renderer in hold.GetComponentsInChildren<Renderer>(true)) renderer.enabled = visible;
        }

        void StopLocal()
        {
            if (current >= 0)
            {
                SetWeaponVisible(true);
                if (avatar != null && avatar.IsLocalHuman && Core.ThirdPersonCamera.Instance != null) Core.ThirdPersonCamera.Instance.EmoteView = false;
            }
            current = -1;
            oneShotEnd = 0f;
            if (graphActive && graph.IsValid()) graph.Destroy();
            graphActive = false;
        }

        void Update()
        {
            if (oneShotEnd > 0f && Time.time >= oneShotEnd && current < 0) StopLocal();
            if (current < 0) return;
            bool moved = (transform.position - startPosition).sqrMagnitude > 0.36f;
            bool interrupted = !avatar.Health.IsAlive || moved || avatar.Abilities.InState;
            if (avatar.IsOwner && !avatar.IsBot.Value && (Core.GameInput.FireHeld || Core.GameInput.JumpPressed)) interrupted = true;
            if (interrupted || Time.time >= endTime) StopLocal();
        }

        void LateUpdate()
        {
            if (current < 0) return;
            var library = EmoteLibrary.Instance;
            var model = avatar.ModelRoot;
            if (library == null || model == null || graphActive) return;
            float t = Time.time - startTime;
            var style = library.emotes[current].style;
            switch (style)
            {
                case EmoteStyle.Spin:
                    model.localRotation *= Quaternion.Euler(0f, t * 360f, 0f);
                    model.localPosition += Vector3.up * Mathf.Abs(Mathf.Sin(t * 8f)) * 0.15f;
                    break;
                case EmoteStyle.Hop:
                    model.localPosition += Vector3.up * Mathf.Abs(Mathf.Sin(t * 9f)) * 0.35f;
                    model.localScale = new Vector3(1f + Mathf.Sin(t * 18f) * 0.06f, 1f - Mathf.Sin(t * 18f) * 0.06f, 1f + Mathf.Sin(t * 18f) * 0.06f);
                    break;
                case EmoteStyle.Wobble:
                    model.localRotation *= Quaternion.Euler(0f, Mathf.Sin(t * 4f) * 20f, Mathf.Sin(t * 6f) * 14f);
                    break;
                case EmoteStyle.Bow:
                    model.localRotation *= Quaternion.Euler(Mathf.Max(0f, Mathf.Sin(t * 3f)) * 35f, 0f, 0f);
                    break;
                case EmoteStyle.Shake:
                    model.localRotation *= Quaternion.Euler(0f, Mathf.Sin(t * 22f) * 25f, 0f);
                    break;
                case EmoteStyle.Flop:
                    model.localRotation *= Quaternion.Euler(Mathf.Min(1f, t * 3f) * 80f, 0f, 0f);
                    break;
            }
        }
    }
}
