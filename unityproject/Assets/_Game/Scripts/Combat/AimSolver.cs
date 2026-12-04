using Christmas.Core;
using Christmas.Heroes;
using UnityEngine;

namespace Christmas.Combat
{
    public static class AimSolver
    {
        public static Vector3 LocalAimPoint(HeroAvatar shooter, float range)
        {
            var cam = ThirdPersonCamera.Instance;
            if (cam == null) return shooter.AimOrigin.position + shooter.transform.forward * range;

            Ray ray = cam.AimRay;
            float cameraToShooter = Vector3.Dot(shooter.AimOrigin.position - ray.origin, ray.direction);
            float maxDistance = range + Mathf.Max(0f, cameraToShooter);
            if (CombatUtil.Raycast(ray.origin, ray.direction, maxDistance, shooter, out var hit) && hit.distance > cameraToShooter * 0.5f)
                return hit.point;
            return ray.GetPoint(maxDistance);
        }
    }
}
