// Editor-only. Renders the troll with the rage outline into PNGs (Photos folder) in an isolated preview scene, so the
// open scene is untouched.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace SteveTheTroll.EditorTools
{
    public static class RageOutlinePhoto
    {
        // Photos\SteveTheTroll next to the mod folder (Assets -> Unity project -> mod root -> Valheim).
        private static readonly string OutDir =
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "..", "Photos", "SteveTheTroll"));

        private static Material Make(Shader s, int queue, CullMode cull, CompareFunction comp, StencilOp op, float mask,
            float width)
        {
            Material m = new Material(s) { renderQueue = queue };
            m.SetFloat("_Cull", (float)cull);
            m.SetFloat("_StencilComp", (float)comp);
            m.SetFloat("_StencilOp", (float)op);
            m.SetFloat("_ColorMask", mask);
            m.SetFloat("_Width", width);
            m.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            return m;
        }

        private static void Clone(Renderer src, Material mat, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(src.transform, false);
            Renderer clone;
            int subs;
            SkinnedMeshRenderer smr = src as SkinnedMeshRenderer;
            if (smr != null)
            {
                SkinnedMeshRenderer c = go.AddComponent<SkinnedMeshRenderer>();
                c.sharedMesh = smr.sharedMesh;
                c.bones = smr.bones;
                c.rootBone = smr.rootBone;
                c.localBounds = smr.localBounds;
                clone = c; subs = smr.sharedMesh.subMeshCount;
            }
            else
            {
                MeshFilter f = src.GetComponent<MeshFilter>();
                go.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
                clone = go.AddComponent<MeshRenderer>(); subs = f.sharedMesh.subMeshCount;
            }

            Material[] ms = new Material[subs];
            for (int i = 0; i < subs; i++) { ms[i] = mat; }
            clone.sharedMaterials = ms;
            clone.shadowCastingMode = ShadowCastingMode.Off;
            clone.receiveShadows = false;
        }

        public static string Run()
        {
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/SteveTheTroll_RageOutline/StTRageOutline.sh" +
                "ader");
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/RipReference/GameObject/Troll.prefa" +
                "b");
            if (shader == null || prefab == null) { return "missing shader or prefab"; }
            Directory.CreateDirectory(OutDir);
            string report = "";
            // each variant: name, width px, colour
            object[][] variants =
            {
                new object[] { "none", 0f, Color.red }, new object[] { "w2", 2f, new Color(1f, 0.12f, 0.08f) },
                new object[] { "w4", 4f, new Color(1f, 0.12f, 0.08f) }
            };
            foreach (object[] v in variants)
            {
                Scene scene = EditorSceneManager.NewPreviewScene();
                GameObject troll = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                SceneManager.MoveGameObjectToScene(troll, scene);
                GameObject lg = new GameObject("L");
                Light l = lg.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.1f;
                lg.transform.rotation = Quaternion.Euler(50, -30, 0);
                SceneManager.MoveGameObjectToScene(lg, scene);
                float width = (float)v[1];
                Renderer[] rs = troll.GetComponentsInChildren<Renderer>();
                if (width > 0f)
                {
                    Material clear = Make(shader, 3099, CullMode.Off, CompareFunction.Always, StencilOp.Zero, 0f,
                        width + 2f);
                    Material mask = Make(shader, 3100, CullMode.Back, CompareFunction.Always, StencilOp.Replace, 0f,
                        0f);
                    Material hull = Make(shader, 3101, CullMode.Front, CompareFunction.NotEqual, StencilOp.Keep, 15f,
                        width);
                    hull.SetColor("_Color", (Color)v[2]);
                    foreach (Renderer r in rs)
                    {
                        if (r is SkinnedMeshRenderer || r is MeshRenderer)
                        {
                            Clone(r, clear, "StT_RageOutlineClear"); Clone(r, mask, "StT_RageOutlineMas" +
                                "k"); Clone(r, hull, "StT_RageOutlineHull");
                        }
                    }
                }

                Bounds b = new Bounds();
                bool first = true;
                foreach (Renderer r in rs)
                {
                    if (first) { b = r.bounds; first = false; } else { b.Encapsulate(r.bounds); }
                }

                float[] yaws = { 35f, 145f, 270f };
                for (int a = 0; a < yaws.Length; a++)
                {
                    GameObject cg = new GameObject("Cam");
                    Camera cam = cg.AddComponent<Camera>();
                    cam.scene = scene;
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = new Color(0.45f, 0.55f, 0.45f);
                    cam.fieldOfView = 35f;
                    float dist = b.size.magnitude * 1.5f;
                    Quaternion rot = Quaternion.Euler(10f, yaws[a], 0f);
                    cg.transform.position = b.center - rot * Vector3.forward * dist;
                    cg.transform.rotation = rot;
                    RenderTexture rt = new RenderTexture(1024, 1024, 24, RenderTextureFormat.ARGB32);
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    Texture2D tex = new Texture2D(1024, 1024, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, 1024, 1024), 0, 0);
                    tex.Apply();
                    string file = Path.Combine(OutDir, "unity_rage-outline_" + (string)v[0] + "_view" + (a + 1) + ".p" +
                        "ng");
                    File.WriteAllBytes(file, tex.EncodeToPNG());
                    RenderTexture.active = null;
                    Object.DestroyImmediate(tex); Object.DestroyImmediate(rt); Object.DestroyImmediate(cg);
                    report += file + "\n";
                }

                EditorSceneManager.ClosePreviewScene(scene);
            }

            return report;
        }
    }
}
