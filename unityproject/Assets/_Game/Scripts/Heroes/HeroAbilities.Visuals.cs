using Christmas.Combat;
using Christmas.GameMode;
using Unity.Netcode;
using UnityEngine;

namespace Christmas.Heroes
{
    public partial class HeroAbilities
    {
        const int LaserSegments = 24;

        GameObject stateVisual;
        LineRenderer laserLine;
        Vector3 modelScale = Vector3.one;
        Vector3 modelPosition;
        bool modelCached;

        void OnStateChanged(HeroState previous, HeroState current) => ApplyStateVisual(current);

        void ApplyStateVisual(HeroState state)
        {
            ClearStateVisual();
            var model = avatar.ModelRoot;
            if (model != null && !modelCached)
            {
                modelScale = model.localScale;
                modelPosition = model.localPosition;
                modelCached = true;
            }

            switch (state)
            {
                case HeroState.Sleigh:
                    stateVisual = BuildSleigh();
                    if (model != null) model.localPosition = modelPosition + Vector3.up * 0.45f;
                    break;
                case HeroState.GiantBall:
                    float radius = Def != null ? Mathf.Max(1.2f, Def.ultimate.radius) : 2f;
                    stateVisual = Part(PrimitiveType.Sphere, transform, new Vector3(0f, radius * 0.8f, 0f), Vector3.one * radius * 1.6f, SnowWhite);
                    break;
                case HeroState.Snowdrift:
                    if (model != null) model.gameObject.SetActive(false);
                    stateVisual = BuildSlush();
                    break;
                case HeroState.Laser:
                    laserLine = BuildLaser();
                    break;
            }
        }

        void ClearStateVisual()
        {
            if (stateVisual != null) Destroy(stateVisual);
            if (laserLine != null) Destroy(laserLine.gameObject);
            stateVisual = null;
            laserLine = null;
            var model = avatar != null ? avatar.ModelRoot : null;
            if (model != null && modelCached)
            {
                model.localScale = modelScale;
                model.localPosition = modelPosition;
            }
            if (model != null && !model.gameObject.activeSelf) model.gameObject.SetActive(true);
        }

        GameObject BuildSleigh()
        {
            var root = new GameObject("Sleigh");
            root.transform.SetParent(transform, false);
            Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.45f, 0f), new Vector3(1.3f, 0.5f, 2.2f), new Color(0.75f, 0.1f, 0.12f));
            Part(PrimitiveType.Cube, root.transform, new Vector3(0f, 0.85f, -0.85f), new Vector3(1.3f, 0.6f, 0.4f), new Color(0.75f, 0.1f, 0.12f));
            Part(PrimitiveType.Cube, root.transform, new Vector3(0.6f, 0.1f, 0.1f), new Vector3(0.1f, 0.1f, 2.6f), new Color(0.95f, 0.8f, 0.3f));
            Part(PrimitiveType.Cube, root.transform, new Vector3(-0.6f, 0.1f, 0.1f), new Vector3(0.1f, 0.1f, 2.6f), new Color(0.95f, 0.8f, 0.3f));
            return root;
        }

        GameObject BuildSlush()
        {
            var root = new GameObject("Slush");
            root.transform.SetParent(transform, false);
            Color snow = new(0.9f, 0.95f, 1f);
            Color ice = new(0.7f, 0.85f, 1f);
            Part(PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.08f, 0f), new Vector3(1.9f, 0.22f, 1.7f), snow);
            Part(PrimitiveType.Sphere, root.transform, new Vector3(0.5f, 0.12f, 0.35f), new Vector3(0.8f, 0.3f, 0.7f), ice);
            Part(PrimitiveType.Sphere, root.transform, new Vector3(-0.55f, 0.1f, -0.2f), new Vector3(0.9f, 0.26f, 0.8f), snow);
            Part(PrimitiveType.Sphere, root.transform, new Vector3(0.1f, 0.14f, -0.6f), new Vector3(0.6f, 0.3f, 0.6f), ice);
            Part(PrimitiveType.Sphere, root.transform, new Vector3(-0.2f, 0.2f, 0.45f), new Vector3(0.45f, 0.35f, 0.45f), snow);
            Part(PrimitiveType.Sphere, root.transform, new Vector3(0.05f, 0.26f, 0.05f), new Vector3(0.28f, 0.12f, 0.28f), new Color(0.1f, 0.1f, 0.12f));
            root.AddComponent<SlushWobble>();
            return root;
        }

        float nextSlushPuff;

        void UpdateSlushTrail()
        {
            if (State.Value != HeroState.Snowdrift || Time.time < nextSlushPuff) return;
            nextSlushPuff = Time.time + 0.05f;
            FxPool.Puff(transform.position + Vector3.up * 0.1f + Random.insideUnitSphere.WithY(0f) * 0.6f, 1, new Color(0.88f, 0.94f, 1f, 0.8f), 0.55f, 0.6f, 0.2f);
        }

        LineRenderer BuildLaser()
        {
            var go = new GameObject("StarLaser");
            var line = go.AddComponent<LineRenderer>();
            var lib = FxLibrary.Instance;
            if (lib != null && lib.line != null) line.sharedMaterial = lib.line;
            line.positionCount = LaserSegments;
            line.startWidth = 0.35f;
            line.endWidth = 0.6f;
            line.startColor = new Color(1f, 0.95f, 0.5f);
            line.endColor = new Color(1f, 0.6f, 0.2f);
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return line;
        }

        void UpdateLaserVisual()
        {
            if (laserLine == null) return;
            Vector3 from = transform.position + Vector3.up * 2.3f;
            Vector3 to = BeamTarget.Value;
            float height = Mathf.Max(1.5f, Vector3.Distance(from, to) * 0.25f);
            for (int i = 0; i < LaserSegments; i++)
            {
                float t = i / (float)(LaserSegments - 1);
                Vector3 point = Vector3.Lerp(from, to, t) + Vector3.up * (4f * height * t * (1f - t));
                laserLine.SetPosition(i, point);
            }
        }

        static GameObject Part(PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            var lib = FxLibrary.Instance;
            if (lib != null && lib.solid != null) renderer.sharedMaterial = lib.solid;
            CombatFx.Tint(renderer, color);
            return go;
        }

        [Rpc(SendTo.ClientsAndHost)]
        void RopeFxRpc(Vector3 point, float duration)
        {
            CombatFx.Tracer(avatar.AimOrigin.position, point, new Color(0.85f, 0.7f, 0.5f), 0.05f, duration);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void HookFxRpc(Vector3 from, Vector3 to, ulong targetId, float travel)
        {
            var target = Health.FindAvatar(targetId);
            GarlandHookFx.Spawn(transform, from, to, target != null ? target.transform : null, travel);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void ZoneFxRpc(Vector3 point, float radius, float duration, Color color)
        {
            CombatFx.Zone(point, radius, color, duration);
        }
    }
}
