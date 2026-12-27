using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Hadaf.EditorTools
{
    /// Import settings and materials of the rooftop players made by tools/blender/street_player.py (original work, in the repository).
    public static class StreetPlayers
    {
        const string Dir = "Assets/Hadaf/Street/Player/"; public const int Count = 10;

        public static (GameObject, Material[]) Load()
        {
            AssetDatabase.Refresh(); var mi = (ModelImporter)AssetImporter.GetAtPath(Dir + "Body.fbx"); if (!mi) throw new Exception("no player model: run tools/blender/street_player.py");
            if (mi.animationType != ModelImporterAnimationType.Human || mi.materialImportMode != ModelImporterMaterialImportMode.None || mi.importTangents != ModelImporterTangents.Import)
            {
                mi.animationType = ModelImporterAnimationType.Human; mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; mi.importAnimation = false; mi.importCameras = false; mi.importLights = false;
                mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.importNormals = ModelImporterNormals.Import; mi.importTangents = ModelImporterTangents.Import; mi.maxBonesPerVertex = 4; mi.isReadable = false; mi.SaveAndReimport();
            }
            var avatar = AssetDatabase.LoadAllAssetsAtPath(Dir + "Body.fbx").OfType<Avatar>().FirstOrDefault(); if (!avatar || !avatar.isValid || !avatar.isHuman) throw new Exception("the player's avatar is not a valid humanoid");
            var looks = new Material[Count];
            for (int i = 0; i < Count; i++)
            {
                Texture2D look = Tex("Look_" + i, false), normal = Tex("Normal_" + i, true), kit = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Hadaf/Street/Men/Kit_{i}.png"); if (kit) { look = kit; normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Hadaf/Street/Men/Kit_{i}_normal.png"); }   // the same sheet with the new limbs on it; the hair lies where it lay
                string path = Dir + "Look_" + i + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                var shader = Shader.Find("Haiba/Player"); if (!m) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); } else if (m.shader != shader) m.shader = shader;
                m.SetTexture("_BaseMap", look); m.SetColor("_BaseColor", Color.white); m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", 0.7f); EditorUtility.SetDirty(m); looks[i] = m;
            }
            var body = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "Body.fbx"); Debug.Log($"HADAF_PLAYERS human={avatar.isHuman} scale={body.GetComponent<Animator>().humanScale:0.000} meshes={body.GetComponentsInChildren<SkinnedMeshRenderer>().Length}"); return (body, looks);
        }

        static Texture2D Tex(string name, bool normal)
        {
            string path = Dir + name + ".png"; var ti = (TextureImporter)AssetImporter.GetAtPath(path); if (!ti) throw new Exception("missing " + path);
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != type || ti.textureCompression != TextureImporterCompression.CompressedHQ) { ti.textureType = type; ti.sRGBTexture = !normal; ti.alphaIsTransparency = false; ti.mipmapEnabled = true; ti.anisoLevel = 4; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
