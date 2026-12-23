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
                Texture2D look = Tex("Look_" + i, false), normal = Tex("Normal_" + i, true); string path = Dir + "Look_" + i + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
                m.SetTexture("_BaseMap", look); m.SetColor("_BaseColor", Color.white); m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", 0.4f); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_Metallic", 0f);
                m.SetFloat("_Smoothness", 1f); m.SetFloat("_SmoothnessTextureChannel", 1f); m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A"); EditorUtility.SetDirty(m); looks[i] = m;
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
