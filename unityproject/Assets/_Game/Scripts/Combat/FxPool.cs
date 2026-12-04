using UnityEngine;

namespace Christmas.Combat
{
    public static class FxPool
    {
        static ParticleSystem puffs;
        static ParticleSystem sparks;
        static Texture2D softCircle;
        static Texture2D flake;
        static Texture2D sparkle;
        static Texture2D puff;

        public static Texture2D SoftCircle => softCircle != null ? softCircle : softCircle = BuildCircle(64, 2.2f);
        public static Texture2D Flake => flake != null ? flake : flake = Resources.Load<Texture2D>("Particles/Snowflake") ?? BuildCircle(32, 6f);
        public static Texture2D Sparkle => sparkle != null ? sparkle : sparkle = Resources.Load<Texture2D>("Particles/Sparkle") ?? BuildCircle(32, 6f);
        public static Texture2D PuffTexture => puff != null ? puff : puff = Resources.Load<Texture2D>("Particles/Puff") ?? SoftCircle;

        public static Material CreateParticleMaterial(Texture texture, bool additive)
        {
            var lib = FxLibrary.Instance;
            Material source = lib != null ? (additive ? lib.line : lib.particle) : null;
            var material = source != null ? new Material(source) : new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            material.SetTexture("_BaseMap", texture);
            material.mainTexture = texture;
            return material;
        }

        public static void Puff(Vector3 position, int count, Color color, float size, float speed, float upward = 0.5f)
        {
            Ensure();
            var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = Random.insideUnitSphere;
                dir.y = Mathf.Abs(dir.y) * upward + upward * 0.3f;
                emit.position = position + Random.insideUnitSphere * size * 0.3f;
                emit.velocity = dir.normalized * speed * Random.Range(0.5f, 1f);
                emit.startSize = size * Random.Range(0.6f, 1.3f);
                emit.startLifetime = Random.Range(0.45f, 0.9f);
                emit.startColor = color;
                emit.rotation = Random.Range(0f, 360f);
                puffs.Emit(emit, 1);
            }
        }

        public static void Sparks(Vector3 position, int count, Color color, float speed)
        {
            Ensure();
            var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                emit.position = position;
                emit.velocity = Random.onUnitSphere * speed * Random.Range(0.4f, 1f) + Vector3.up * speed * 0.3f;
                emit.startSize = Random.Range(0.05f, 0.12f);
                emit.startLifetime = Random.Range(0.25f, 0.55f);
                emit.startColor = color;
                sparks.Emit(emit, 1);
            }
        }

        static void Ensure()
        {
            if (puffs != null && sparks != null) return;
            puffs = Create("FxPuffs", CreateParticleMaterial(PuffTexture, false), 1.2f, 0.4f, 1500);
            sparks = Create("FxSparks", CreateParticleMaterial(Sparkle, true), -0.6f, 0f, 800);
        }

        static ParticleSystem Create(string name, Material material, float sizeGrowth, float drag, int max)
        {
            var go = new GameObject(name);
            Object.DontDestroyOnLoad(go);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = sizeGrowth < 0f ? 0.6f : -0.05f;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, Mathf.Max(0.05f, 1f + sizeGrowth)));

            var color = ps.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;

            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = drag > 0f;
            limit.drag = drag;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ps.Play();
            return ps;
        }

        static Texture2D BuildCircle(int resolution, float falloff)
        {
            var texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color32[resolution * resolution];
            float half = (resolution - 1) * 0.5f;
            for (int y = 0; y < resolution; y++)
            {
                for (int x = 0; x < resolution; x++)
                {
                    float d = Mathf.Sqrt((x - half) * (x - half) + (y - half) * (y - half)) / half;
                    float a = Mathf.Pow(Mathf.Clamp01(1f - d), falloff * 0.5f);
                    pixels[y * resolution + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }
    }
}
