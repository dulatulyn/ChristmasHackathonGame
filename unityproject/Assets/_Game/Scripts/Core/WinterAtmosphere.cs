using Christmas.Combat;
using UnityEngine;

namespace Christmas.Core
{
    public class WinterAtmosphere : MonoBehaviour
    {
        [Header("Snowfall")]
        [SerializeField] float snowRate = 950f;
        [SerializeField] Vector3 snowArea = new(52f, 1f, 52f);
        [SerializeField] float snowHeight = 13f;
        [SerializeField] Vector2 snowSize = new(0.045f, 0.12f);

        [Header("Ground Fog")]
        [SerializeField] Vector3 fogArea = new(140f, 2.5f, 200f);
        [SerializeField] Color fogColor = new(0.42f, 0.48f, 0.66f, 0.13f);
        [SerializeField] float fogRate = 16f;

        ParticleSystem snow;
        Transform follow;

        void Start()
        {
            snow = BuildSnow();
            BuildFog();
        }

        void LateUpdate()
        {
            if (follow == null && Camera.main != null) follow = Camera.main.transform;
            if (follow != null && snow != null) snow.transform.position = follow.position + Vector3.up * snowHeight;
        }

        ParticleSystem BuildSnow()
        {
            var go = new GameObject("Snowfall");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 5f;
            main.startLifetime = 9f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(snowSize.x, snowSize.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(1f, 1f, 1f, 0.9f);
            main.maxParticles = 6000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = snowRate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = snowArea;

            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.4f, 0.6f);
            velocity.y = new ParticleSystem.MinMaxCurve(-2.4f, -1.4f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.55f;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.2f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = FxPool.CreateParticleMaterial(FxPool.Flake, false);
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.maxParticleSize = 0.02f;
            ps.Play();
            return ps;
        }

        void BuildFog()
        {
            var go = new GameObject("GroundFog");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(0f, 1.1f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 10f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(18f, 28f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(9f, 17f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = fogColor;
            main.maxParticles = 400;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = fogRate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = fogArea;

            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            velocity.y = new ParticleSystem.MinMaxCurve(-0.02f, 0.03f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);

            var rotation = ps.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);

            var color = ps.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = FxPool.CreateParticleMaterial(FxPool.PuffTexture, false);
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.maxParticleSize = 4f;
            ps.Play();
        }
    }
}
