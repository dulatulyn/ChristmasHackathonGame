using System.Collections.Generic;
using Christmas.Audio;
using Christmas.Combat;
using Christmas.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Christmas.GameMode
{
    public class SnowballBody : MonoBehaviour
    {
        public int Index;
    }

    public class SnowWallBody : MonoBehaviour
    {
        public int Id;
    }

    public class SnowballView : MonoBehaviour
    {
        class BallVisual
        {
            public Transform Root;
            public Transform Sphere;
            public Transform Flag;
            public SphereCollider Collider;
            public Vector3 Position;
            public float Radius;
            public Vector3 LastPosition;
            public AudioSource Loop;
            public Transform Snowman;
        }

        class WallVisual
        {
            public GameObject Root;
            public float Born;
            public double Expires;
        }

        static readonly Color SnowColor = new(0.96f, 0.98f, 1f);

        readonly BallVisual[] visuals = new BallVisual[MatchManager.BallCount];
        readonly Dictionary<int, WallVisual> walls = new();
        readonly HashSet<int> seen = new();
        SnowField field;
        bool active;
        bool decorated;

        public static Vector3 BallPosition(int index, out float radius)
        {
            var match = MatchManager.Instance;
            radius = 0f;
            if (match == null || !match.IsSpawned) return Vector3.zero;
            var snapshot = match.Balls.Value;
            radius = snapshot.Radius(index);
            return snapshot.Position(index);
        }

        void Awake() => field = GetComponent<SnowField>();

        void Build()
        {
            active = true;
            bool render = !Application.isBatchMode;
            for (int i = 0; i < visuals.Length; i++)
            {
                var visual = new BallVisual();
                visual.Root = new GameObject($"Snowball_{i}").transform;
                visual.Root.SetParent(transform, false);
                var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(sphere.GetComponent<Collider>());
                sphere.name = "Ball";
                sphere.transform.SetParent(visual.Root, false);
                visual.Sphere = sphere.transform;
                var renderer = sphere.GetComponent<Renderer>();
                if (render)
                {
                    renderer.sharedMaterial = field.BallMaterial;
                    renderer.shadowCastingMode = ShadowCastingMode.On;
                    for (int s = 0; s < 3; s++)
                    {
                        var stripe = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        Destroy(stripe.GetComponent<Collider>());
                        stripe.transform.SetParent(sphere.transform, false);
                        stripe.transform.localRotation = Quaternion.Euler(s * 60f, s * 45f, 0f);
                        stripe.transform.localScale = new Vector3(1.01f, 0.08f, 1.01f);
                        var stripeRenderer = stripe.GetComponent<Renderer>();
                        Tint(stripeRenderer, Color.Lerp(TeamExtensions.SnowTeams[i].ToColor(), Color.white, 0.35f));
                    }
                }
                else renderer.enabled = false;
                visual.Collider = visual.Root.gameObject.AddComponent<SphereCollider>();
                visual.Root.gameObject.AddComponent<SnowballBody>().Index = i;
                if (render)
                {
                    visual.Flag = BuildFlag(TeamExtensions.SnowTeams[i].ToColor(), transform);
                    visual.Loop = GameAudio.AttachLoop(visual.Root, "snow_roll_loop", 0f, 30f);
                }
                visuals[i] = visual;
            }
        }

        static Transform BuildFlag(Color color, Transform parent)
        {
            var root = new GameObject("Flag").transform;
            root.SetParent(parent, false);
            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(pole.GetComponent<Collider>());
            pole.transform.SetParent(root, false);
            pole.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            pole.transform.localScale = new Vector3(0.05f, 0.6f, 0.05f);
            Tint(pole.GetComponent<Renderer>(), new Color(0.45f, 0.3f, 0.18f));
            var cloth = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(cloth.GetComponent<Collider>());
            cloth.transform.SetParent(root, false);
            cloth.transform.localPosition = new Vector3(0.28f, 1.0f, 0f);
            cloth.transform.localScale = new Vector3(0.5f, 0.32f, 0.03f);
            Tint(cloth.GetComponent<Renderer>(), color);
            return root;
        }

        static void Tint(Renderer renderer, Color color)
        {
            var lib = FxLibrary.Instance;
            if (lib != null && lib.solid != null) renderer.sharedMaterial = lib.solid;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            CombatFx.Tint(renderer, color);
        }

        void Update()
        {
            var match = MatchManager.Instance;
            bool on = match != null && match.IsSpawned && MatchManager.IsSnowball;
            if (!on)
            {
                if (active) SetVisible(false);
                return;
            }
            if (!active) Build();
            SetVisible(true);

            var snapshot = match.Balls.Value;
            float dt = Time.deltaTime;
            for (int i = 0; i < visuals.Length; i++)
            {
                var visual = visuals[i];
                Vector3 target = snapshot.Position(i);
                float radius = Mathf.Max(0.2f, snapshot.Radius(i));
                bool snap = (target - visual.Position).sqrMagnitude > 25f || visual.Radius <= 0f;
                visual.Position = snap || match.IsServer ? target : Vector3.Lerp(visual.Position, target, 1f - Mathf.Exp(-14f * dt));
                visual.Radius = snap || match.IsServer ? radius : Mathf.Lerp(visual.Radius, radius, 1f - Mathf.Exp(-8f * dt));
                visual.Root.position = visual.Position;
                visual.Collider.radius = visual.Radius;

                Vector3 moved = visual.Position - visual.LastPosition;
                moved.y = 0f;
                float distance = moved.magnitude;
                if (distance > 0.0005f && distance < 3f)
                {
                    Vector3 axis = Vector3.Cross(Vector3.up, moved / distance);
                    visual.Sphere.Rotate(axis, distance / Mathf.Max(0.2f, visual.Radius) * Mathf.Rad2Deg, Space.World);
                    if (!match.IsServer && field != null && !field.OnLake(visual.Position))
                        field.Carve(new Vector3(visual.Position.x, field.Center.y, visual.Position.z), Mathf.Clamp(visual.Radius * 0.7f, 0.45f, 2.4f));
                }
                visual.LastPosition = visual.Position;
                visual.Sphere.localScale = Vector3.one * visual.Radius * 2f;
                if (visual.Flag != null)
                {
                    visual.Flag.position = visual.Position + Vector3.up * visual.Radius * 0.92f;
                    visual.Flag.localScale = Vector3.one * Mathf.Clamp(visual.Radius, 0.7f, 1.6f);
                }
                if (visual.Loop != null)
                {
                    float speed = distance / Mathf.Max(dt, 0.001f);
                    visual.Loop.volume = Mathf.MoveTowards(visual.Loop.volume, Mathf.Clamp01(speed / 4f) * 0.7f * GameAudio.SfxLevel, dt * 3f);
                    visual.Loop.pitch = Mathf.Lerp(1.15f, 0.75f, Mathf.InverseLerp(0.5f, 3f, visual.Radius));
                }
            }

            SyncWalls(match);
            Decorate(match);
        }

        void SetVisible(bool visible)
        {
            foreach (var visual in visuals)
            {
                if (visual == null) continue;
                if (visual.Root.gameObject.activeSelf != visible) visual.Root.gameObject.SetActive(visible);
                if (visual.Flag != null && visual.Flag.gameObject.activeSelf != visible) visual.Flag.gameObject.SetActive(visible);
            }
        }

        void SyncWalls(MatchManager match)
        {
            seen.Clear();
            for (int i = 0; i < match.Walls.Count; i++)
            {
                var state = match.Walls[i];
                seen.Add(state.Id);
                if (!walls.ContainsKey(state.Id)) walls[state.Id] = CreateWall(state);
            }
            var removed = new List<int>();
            foreach (var pair in walls)
            {
                var wall = pair.Value;
                if (!seen.Contains(pair.Key))
                {
                    if (!Application.isBatchMode)
                    {
                        Vector3 at = wall.Root.transform.position + Vector3.up * 0.8f;
                        FxPool.Puff(at, 16, Color.white, 1.1f, 4f);
                        GameAudio.Play(Sfx.WallBreak, at, 0.8f, 40f);
                    }
                    Destroy(wall.Root);
                    removed.Add(pair.Key);
                    continue;
                }
                float grow = Mathf.Clamp01((Time.time - wall.Born) / 0.35f);
                float melt = Mathf.Clamp01((float)(wall.Expires - match.Now) / 1.5f);
                wall.Root.transform.localScale = new Vector3(1f, Mathf.Max(0.05f, Mathf.Min(grow, melt)), 1f);
            }
            foreach (int id in removed) walls.Remove(id);
        }

        WallVisual CreateWall(SnowWallState state)
        {
            var root = new GameObject($"SnowWall_{state.Id}");
            root.transform.SetPositionAndRotation(state.Position, Quaternion.Euler(0f, state.Yaw, 0f));
            root.AddComponent<SnowWallBody>().Id = state.Id;
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, MatchManager.WallHeight * 0.5f, 0f);
            box.size = new Vector3(MatchManager.WallWidth, MatchManager.WallHeight, MatchManager.WallDepth);
            if (!Application.isBatchMode)
            {
                Color team = ((Team)state.Team).ToColor();
                for (int row = 0; row < 3; row++)
                {
                    int count = row % 2 == 0 ? 4 : 3;
                    float width = MatchManager.WallWidth / 4f;
                    for (int c = 0; c < count; c++)
                    {
                        float x = (c - (count - 1) * 0.5f) * width;
                        var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        Destroy(block.GetComponent<Collider>());
                        block.transform.SetParent(root.transform, false);
                        block.transform.localPosition = new Vector3(x, 0.25f + row * 0.5f, 0f);
                        block.transform.localScale = new Vector3(width * 0.94f, 0.47f, MatchManager.WallDepth * (0.9f + 0.1f * ((c + row) % 2)));
                        var renderer = block.GetComponent<Renderer>();
                        renderer.sharedMaterial = field.BallMaterial;
                    }
                }
                var stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(stripe.GetComponent<Collider>());
                stripe.transform.SetParent(root.transform, false);
                stripe.transform.localPosition = new Vector3(0f, MatchManager.WallHeight + 0.03f, 0f);
                stripe.transform.localScale = new Vector3(MatchManager.WallWidth * 0.9f, 0.06f, 0.18f);
                Tint(stripe.GetComponent<Renderer>(), team);
                FxPool.Puff(state.Position + Vector3.up * 0.5f, 10, Color.white, 0.8f, 2.5f);
                GameAudio.Play(Sfx.WallBuild, state.Position, 0.8f, 35f);
            }
            return new WallVisual { Root = root, Born = Time.time, Expires = state.Expires };
        }

        void Decorate(MatchManager match)
        {
            bool over = match.Phase.Value == MatchPhase.MatchOver && match.MatchWinner.Value != Team.None;
            if (!over)
            {
                if (decorated)
                {
                    decorated = false;
                    foreach (var visual in visuals)
                        if (visual.Snowman != null) Destroy(visual.Snowman.gameObject);
                }
                return;
            }
            if (decorated || Application.isBatchMode) return;
            decorated = true;
            int index = match.MatchWinner.Value.SnowIndex();
            if (index < 0) return;
            var winner = visuals[index];
            var root = new GameObject("Snowman").transform;
            root.SetParent(winner.Root, false);
            float r = winner.Radius;
            AddSphere(root, new Vector3(0f, r * 1.35f, 0f), r * 0.7f, SnowColor);
            AddSphere(root, new Vector3(0f, r * 2.2f, 0f), r * 0.46f, SnowColor);
            var nose = AddPart(root, PrimitiveType.Capsule, new Vector3(0f, r * 2.2f, r * 0.5f), Quaternion.Euler(90f, 0f, 0f), new Vector3(r * 0.08f, r * 0.2f, r * 0.08f), new Color(1f, 0.5f, 0.1f));
            nose.name = "Carrot";
            for (int side = -1; side <= 1; side += 2)
                AddSphere(root, new Vector3(side * r * 0.16f, r * 2.32f, r * 0.4f), r * 0.06f, Color.black);
            AddPart(root, PrimitiveType.Cylinder, new Vector3(0f, r * 2.68f, 0f), Quaternion.identity, new Vector3(r * 0.5f, r * 0.2f, r * 0.5f), Color.black);
            AddPart(root, PrimitiveType.Cylinder, new Vector3(0f, r * 2.52f, 0f), Quaternion.identity, new Vector3(r * 0.75f, r * 0.02f, r * 0.75f), Color.black);
            root.rotation = Quaternion.identity;
            winner.Snowman = root;
            FxPool.Puff(winner.Position + Vector3.up * r * 2f, 30, Color.white, 1.5f, 5f);
        }

        void AddSphere(Transform parent, Vector3 position, float radius, Color color)
        {
            var go = AddPart(parent, PrimitiveType.Sphere, position, Quaternion.identity, Vector3.one * radius * 2f, color);
            if (color == SnowColor) go.GetComponent<Renderer>().sharedMaterial = field.BallMaterial;
        }

        static GameObject AddPart(Transform parent, PrimitiveType type, Vector3 position, Quaternion rotation, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            Tint(go.GetComponent<Renderer>(), color);
            return go;
        }
    }
}
