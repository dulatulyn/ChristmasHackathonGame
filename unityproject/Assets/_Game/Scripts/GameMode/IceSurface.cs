using System.Collections.Generic;
using UnityEngine;

namespace Christmas.GameMode
{
    public class IceSurface : MonoBehaviour
    {
        static readonly Dictionary<Collider, bool> Cache = new();

        public static bool Is(Collider collider)
        {
            if (collider == null) return false;
            if (Cache.TryGetValue(collider, out bool ice)) return ice;
            ice = collider.GetComponentInParent<IceSurface>() != null;
            Cache[collider] = ice;
            return ice;
        }
    }
}
