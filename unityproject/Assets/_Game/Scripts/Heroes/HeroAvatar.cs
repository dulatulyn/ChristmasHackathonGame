using System;
using System.Collections.Generic;
using Christmas.Core;
using Christmas.Net;
using Unity.Netcode;
using UnityEngine;

namespace Christmas.Heroes
{
    public class HeroAvatar : NetworkBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public static readonly List<HeroAvatar> All = new();
        public static HeroAvatar Local { get; private set; }
        public static event Action<HeroAvatar> LocalChanged;

        [SerializeField] HeroRoster roster;
        [SerializeField] Renderer[] tintedRenderers;
        [SerializeField] Renderer teamMarker;
        [SerializeField] Transform aimOrigin;
        [SerializeField] Transform modelRoot;

        public readonly NetworkVariable<HeroId> Hero = new();
        public readonly NetworkVariable<Team> Team = new();
        public readonly NetworkVariable<bool> IsBot = new();
        public readonly NetworkVariable<NetworkObjectReference> Session = new();

        public HeroDefinition Definition { get; private set; }
        public HeroMotor Motor { get; private set; }
        public Combat.Health Health { get; private set; }
        public Combat.StatusEffects Status { get; private set; }
        public Combat.HeroWeapon Weapon { get; private set; }
        public HeroAbilities Abilities { get; private set; }
        public Transform ModelRoot => modelRoot;
        public bool HasCustomModel => customModel != null;
        public Animator ModelAnimator { get; private set; }
        public Transform Muzzle { get; private set; }
        public event Action ModelChanged;

        GameObject customModel;
        Renderer[] placeholderRenderers;
        public Transform AimOrigin => aimOrigin != null ? aimOrigin : transform;
        public bool IsLocalHuman => IsOwner && !IsBot.Value;
        public bool AiControlled => IsBot.Value || (Autopilot && IsOwner && IsServer);

        public static bool Autopilot { get; private set; }
        public static bool AutopilotMenus { get; private set; }
        public static string AutopilotHero { get; private set; } = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ReadAutopilot()
        {
            string url = Application.absoluteURL ?? "";
            Autopilot = url.Contains("autopilot=1") || CommandLine.Has("-autopilot");
            AutopilotMenus = Autopilot || url.Contains("autopilot=menu");
            var hero = System.Text.RegularExpressions.Regex.Match(url, "hero=([A-Za-z]+)");
            AutopilotHero = hero.Success ? hero.Groups[1].Value : CommandLine.Get("-autopilotHero", "");
        }

        void Awake()
        {
            Motor = GetComponent<HeroMotor>();
            Health = GetComponent<Combat.Health>();
            Status = GetComponent<Combat.StatusEffects>();
            Weapon = GetComponent<Combat.HeroWeapon>();
            Abilities = GetComponent<HeroAbilities>();
            if (!Application.isBatchMode && GetComponent<HeroFreeze>() == null) gameObject.AddComponent<HeroFreeze>();
            if (!Application.isBatchMode && GetComponent<GameMode.SnowballControls>() == null) gameObject.AddComponent<GameMode.SnowballControls>();
            if (!Application.isBatchMode && GetComponent<Audio.HeroAudio>() == null) gameObject.AddComponent<Audio.HeroAudio>();
            if (!Application.isBatchMode && GetComponent<Emotes.HeroEmotes>() == null) gameObject.AddComponent<Emotes.HeroEmotes>();
        }

        [Rpc(SendTo.Everyone)]
        public void EmoteRpc(int index)
        {
            var emotes = GetComponent<Emotes.HeroEmotes>();
            if (emotes != null) emotes.PlayLocal(index);
        }

        PlayerSession pendingSession;

        public void ServerSetup(PlayerSession session) => pendingSession = session;

        public override void OnNetworkSpawn()
        {
            if (IsServer && pendingSession != null)
            {
                Hero.Value = pendingSession.Hero.Value;
                Team.Value = pendingSession.Team.Value;
                IsBot.Value = pendingSession.IsBot.Value;
                Session.Value = pendingSession.NetworkObject;
                pendingSession = null;
            }

            Hero.OnValueChanged += OnLookChanged;
            Team.OnValueChanged += OnTeamChanged;
            RefreshDefinition();
            All.Add(this);

            if (IsLocalHuman)
            {
                Local = this;
                if (ThirdPersonCamera.Instance != null && IsServer) ThirdPersonCamera.Instance.SnapBehind(transform);
                LocalChanged?.Invoke(this);
            }
        }

        public override void OnNetworkDespawn()
        {
            Hero.OnValueChanged -= OnLookChanged;
            Team.OnValueChanged -= OnTeamChanged;
            All.Remove(this);
            if (Local != this) return;
            Local = null;
            if (ThirdPersonCamera.Instance != null) ThirdPersonCamera.Instance.Target = null;
            LocalChanged?.Invoke(null);
        }

        public bool IsEnemyOf(HeroAvatar other) =>
            other != null && other != this && (GameMode.MatchManager.IsDeathmatch || other.Team.Value != Team.Value);

        public bool IsAllyOf(HeroAvatar other) => other != null && !IsEnemyOf(other);

        public bool TryGetSession(out PlayerSession session)
        {
            session = null;
            return Session.Value.TryGet(out var networkObject) && networkObject.TryGetComponent(out session);
        }

        public void ServerTeleport(Vector3 position, Quaternion rotation) => TeleportRpc(position, rotation);

        [Rpc(SendTo.Owner)]
        void TeleportRpc(Vector3 position, Quaternion rotation) => Motor.Teleport(position, rotation);

        void OnLookChanged(HeroId previous, HeroId current) => RefreshDefinition();

        void OnTeamChanged(Team previous, Team current) => ApplyLook();

        void RefreshDefinition()
        {
            Definition = roster != null ? roster.Get(Hero.Value) : null;
            BuildModel();
            ApplyLook();
        }

        void BuildModel()
        {
            if (customModel != null) Destroy(customModel);
            customModel = null;
            ModelAnimator = null;
            Muzzle = null;
            placeholderRenderers ??= modelRoot != null ? modelRoot.GetComponentsInChildren<Renderer>(true) : Array.Empty<Renderer>();

            bool hasModel = Definition != null && Definition.modelPrefab != null && modelRoot != null;
            foreach (var r in placeholderRenderers)
            {
                if (r != null) r.gameObject.SetActive(!hasModel);
            }

            if (hasModel)
            {
                customModel = Instantiate(Definition.modelPrefab, modelRoot);
                customModel.transform.localPosition = Definition.modelOffset;
                customModel.transform.localRotation = Quaternion.Euler(0f, Definition.modelYaw, 0f);
                customModel.transform.localScale = Vector3.one * Definition.modelScale;
                ModelAnimator = customModel.GetComponentInChildren<Animator>();
                if (ModelAnimator != null) ModelAnimator.applyRootMotion = false;
                var hold = customModel.GetComponentInChildren<WeaponHold>();
                Muzzle = hold != null ? hold.Muzzle : null;
            }

            if (Health != null) Health.RefreshRenderers();
            ModelChanged?.Invoke();
        }

        void ApplyLook()
        {
            var block = new MaterialPropertyBlock();
            if (Definition != null && !HasCustomModel)
            {
                block.SetColor(BaseColorId, Definition.color);
                foreach (var target in tintedRenderers)
                {
                    if (target != null) target.SetPropertyBlock(block);
                }
            }

            if (teamMarker != null)
            {
                block.SetColor(BaseColorId, Team.Value.ToColor());
                teamMarker.SetPropertyBlock(block);
            }
        }
    }
}
