using UnityEngine;

namespace Christmas.UI
{
    public static class GameFonts
    {
        static Font regular;
        static Font bold;

        public static Font Regular => regular != null ? regular : regular = Resources.Load<Font>("Fonts/PTSans-Regular");
        public static Font Bold => bold != null ? bold : bold = Resources.Load<Font>("Fonts/PTSans-Bold");

        public static void ApplyToGui()
        {
            if (Regular != null && GUI.skin.font != Regular) GUI.skin.font = Regular;
        }
    }
}
