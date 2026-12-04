using UnityEngine;

namespace Christmas.Heroes
{
    public class WeaponHold : MonoBehaviour
    {
        public Vector3 eulerOffset;

        Transform character;

        void Start()
        {
            var avatar = GetComponentInParent<HeroAvatar>();
            character = avatar != null ? avatar.transform : transform.root;
        }

        void LateUpdate()
        {
            if (character != null) transform.rotation = character.rotation * Quaternion.Euler(eulerOffset);
        }

        public Transform Muzzle => transform.Find("Muzzle");
    }
}
