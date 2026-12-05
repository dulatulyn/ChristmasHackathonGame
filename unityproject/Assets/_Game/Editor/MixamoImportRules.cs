using System.IO;
using UnityEditor;

namespace Christmas.EditorTools
{
    public class MixamoImportRules : AssetPostprocessor
    {
        bool IsMixamo => assetPath.Replace('\\', '/').Contains("/ThirdParty/Mixamo/");

        void OnPreprocessModel()
        {
            if (!IsMixamo) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = true;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
        }

        void OnPreprocessAnimation()
        {
            if (!IsMixamo) return;
            var importer = (ModelImporter)assetImporter;
            string key = Path.GetFileNameWithoutExtension(assetPath);
            bool loop = key.StartsWith("dance_") || key == "move_fall";
            bool movement = key.StartsWith("move_");
            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                clip.name = key;
                clip.loopTime = loop;
                clip.loopPose = loop;
                clip.lockRootRotation = true;
                clip.keepOriginalOrientation = true;
                clip.lockRootHeightY = !movement;
                clip.keepOriginalPositionY = false;
                clip.heightFromFeet = !movement;
                clip.lockRootPositionXZ = false;
                clip.keepOriginalPositionXZ = false;
            }
            importer.clipAnimations = clips;
        }
    }
}
