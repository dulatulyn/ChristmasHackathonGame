using UnityEngine;

namespace Christmas.Combat
{
    [CreateAssetMenu(menuName = "Christmas/Fx Library", fileName = "FxLibrary")]
    public class FxLibrary : ScriptableObject
    {
        public Material solid;
        public Material glow;
        public Material line;

        static FxLibrary instance;

        public static FxLibrary Instance
        {
            get
            {
                if (instance == null) instance = Resources.Load<FxLibrary>("FxLibrary");
                return instance;
            }
        }
    }
}
