using System.IO;
using SilentSignal.Story;
using UnityEditor;
using UnityEngine;

namespace SilentSignal.EditorTools
{
    /// <summary>Fills Settings/Resources/StoryArt.asset: every model folder under Art/Models/Nature (Poly Haven and
    /// Sketchfab kits, id = folder name), station materials built from Art/Textures/Station, and the existing
    /// project models the ending reuses. Safe to run again after adding models.</summary>
    public static class SilentSignalStoryArt
    {
        const string AssetPath = "Assets/Project/Settings/Resources/StoryArt.asset";
        const string NatureRoot = "Assets/Project/Art/Models/Nature";
        const string TextureRoot = "Assets/Project/Art/Textures/Station";
        const string MaterialRoot = "Assets/Project/Art/Materials/Station";

        [MenuItem("Silent Signal/Story/Link Story Art")]
        public static string Link()
        {
            var art = AssetDatabase.LoadAssetAtPath<StoryArt>(AssetPath);
            if (art == null)
            {
                art = ScriptableObject.CreateInstance<StoryArt>();
                AssetDatabase.CreateAsset(art, AssetPath);
            }

            art.models.Clear();
            int count = 0;
            foreach (string kit in AssetDatabase.GetSubFolders(NatureRoot))
            foreach (string folder in AssetDatabase.GetSubFolders(kit))
            {
                string id = Path.GetFileName(folder);
                GameObject model = null;
                foreach (string guid in AssetDatabase.FindAssets("t:GameObject", new[] { folder }))
                {
                    string p = AssetDatabase.GUIDToAssetPath(guid);
                    string ext = Path.GetExtension(p).ToLowerInvariant();
                    if (ext != ".gltf" && ext != ".glb" && ext != ".fbx" && ext != ".prefab") continue;
                    model = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                    if (ext == ".prefab") break; // a cleaned-up prefab wins over the raw import
                }
                if (model == null) continue;
                art.models.Add(new StoryArt.Model { id = id, prefab = model });
                count++;
            }

            // Existing project models the story reuses under kit ids.
            var stationRadio = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/Shared/Eq_vintage_radio_transceiver.prefab");
            if (stationRadio != null) art.models.Add(new StoryArt.Model { id = "station_radio", prefab = stationRadio });

            Directory.CreateDirectory(MaterialRoot);
            art.concreteWall = Mat("concrete_wall_006", new Color(0.8f, 0.82f, 0.84f));
            art.concreteFloor = Mat("concrete_floor_worn_001", Color.white);
            art.corrugatedRoof = Mat("corrugated_iron_02", Color.white);
            art.oldPlanks = Mat("old_planks_02", Color.white);
            art.rustedMetal = Mat("green_metal_rust", Color.white);
            art.metalPlate = Mat("metal_plate", new Color(0.7f, 0.7f, 0.68f));

            art.rescueBoat = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Art/Models/Props/fishingboat.glb");
            art.fieldCrate = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Prefabs/Environment/Prop_wooden_crate_low_poly_pbr.prefab");
            art.wind = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Project/Audio/SFX/Environment/IslandWind.mp3");
            art.forest = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Project/Audio/SFX/Environment/ForestAmbience.mp3");

            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
            string msg = $"[StoryArt] linked {count} models, station materials and ending props.";
            Debug.Log(msg);
            return msg;
        }

        /// <summary>URP Lit from Poly Haven maps: diffuse, OpenGL normal, ARM (AO, roughness, metal) converted to
        /// Unity's metallic (R) + smoothness (A) map.</summary>
        static Material Mat(string id, Color tint)
        {
            string dir = $"{TextureRoot}/{id}";
            string diff = $"{dir}/{id}_diff_1k.jpg", nor = $"{dir}/{id}_nor_gl_1k.jpg", arm = $"{dir}/{id}_arm_1k.jpg";
            string ms = $"{dir}/{id}_ms_1k.png";
            string matPath = $"{MaterialRoot}/M_{id}.mat";

            SetNormal(nor);
            if (File.Exists(arm) && !File.Exists(ms))
            {
                SetReadable(arm, true);
                var a = AssetDatabase.LoadAssetAtPath<Texture2D>(arm);
                var outTex = new Texture2D(a.width, a.height, TextureFormat.RGBA32, true);
                Color[] px = a.GetPixels();
                for (int i = 0; i < px.Length; i++)
                    px[i] = new Color(px[i].b, 0f, 0f, 1f - px[i].g);
                outTex.SetPixels(px);
                File.WriteAllBytes(ms, outTex.EncodeToPNG());
                Object.DestroyImmediate(outTex);
                SetReadable(arm, false);
                AssetDatabase.ImportAsset(ms);
                var imp = (TextureImporter)AssetImporter.GetAtPath(ms);
                imp.sRGBTexture = false;
                imp.SaveAndReimport();
            }

            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(diff));
            mat.SetColor("_BaseColor", tint);
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>(nor);
            if (n != null) { mat.SetTexture("_BumpMap", n); mat.EnableKeyword("_NORMALMAP"); mat.SetFloat("_BumpScale", 1f); }
            var m = AssetDatabase.LoadAssetAtPath<Texture2D>(ms);
            if (m != null)
            {
                mat.SetTexture("_MetallicGlossMap", m);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetFloat("_Smoothness", 1f);
                mat.SetFloat("_GlossMapScale", 1f);
            }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void SetNormal(string path)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter imp && imp.textureType != TextureImporterType.NormalMap)
            {
                imp.textureType = TextureImporterType.NormalMap;
                imp.SaveAndReimport();
            }
        }

        static void SetReadable(string path, bool readable)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter imp && imp.isReadable != readable)
            {
                imp.isReadable = readable;
                imp.SaveAndReimport();
            }
        }
    }
}
