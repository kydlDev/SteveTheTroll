// Editor-only. Batch mode (agents): puts the rage outline shader into the "stevethetroll" bundle, builds the bundles and copies
// them to the mod:
//   Unity.exe -batchmode -nographics -quit -projectPath "<SteveTheTroll-Unity>" -logFile <log>
//             -executeMethod SteveTheTroll.EditorTools.RageOutlineBundle.SetupAndBuild
using UnityEditor;
using UnityEngine;

namespace SteveTheTroll.EditorTools
{
    public static class RageOutlineBundle
    {
        private const string ShaderPath = "Assets/SteveTheTroll_RageOutline/StTRageOutline.shader";
        private const string BundleName = "stevethetroll";

        public static void SetupAndBuild()
        {
            AssetDatabase.ImportAsset(ShaderPath, ImportAssetOptions.ForceUpdate);
            AssetImporter importer = AssetImporter.GetAtPath(ShaderPath);
            if (importer == null)
            {
                Debug.LogError("[RageOutlineBundle] shader not found: " + ShaderPath);
                EditorApplication.Exit(2);
                return;
            }

            if (importer.assetBundleName != BundleName)
            {
                importer.assetBundleName = BundleName;
                importer.SaveAndReimport();
            }

            AssetDatabase.SaveAssets();
            ModBundleExporter.BuildAndCopy();
        }
    }
}