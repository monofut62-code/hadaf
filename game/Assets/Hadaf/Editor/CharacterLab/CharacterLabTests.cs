using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hadaf.EditorTools
{
    /// M4 CharacterLab tests T1-T6 (docs/m4-first-player-plan.md), run in the editor on the staged local assets:
    ///   Unity -batchmode -projectPath game -executeMethod Hadaf.EditorTools.CharacterLabTests.RunAll
    /// Writes captures/m4/unity/characterlab_report.json and contact sheets. Exit 0 = all pass criteria met,
    /// 3 = ran but a pass criterion failed (see "failures"), 1 = crashed.
    /// Clips are sampled with AnimationClip.SampleAnimation at 30 fps (Humanoid retarget). In edit mode a
    /// PlayableGraph moved only the root and left the joints at rest (CharacterLabProbe, 2026-12-14), so it is not used.
    /// SampleAnimation also sets the root to the clip's travel; tests that need the motion in place subtract it.
    public static class CharacterLabTests
    {
        static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "captures", "m4", "unity"));

        [Serializable] public class T1 { public bool playerAvatarValid, playerAvatarHuman, ybotAvatarValid; public int requiredMapped, requiredTotal, fingerBonesMapped, clipsHumanMotion, clipsTotal; public string[] missingRequired; }
        [Serializable] public class T2 { public float heightM, minYM, hipsHeightM, humanScale, upperArmDegFromHorizontal; public string facing; public int vertices, triangles, subMeshes, bones, outerKitVertices; public string[] materials; }
        [Serializable] public class ClipResult
        {
            public string name; public float lengthS; public bool loop, humanMotion; public float avgSpeedMS; public int frames;
            public bool nan; public float maxBoneLengthDevPct, minFootHeightM, lowestHipsM;
            public float skinCollapsePct, skinStretchPct, kitCollapsePct, kitStretchPct, minSkinAreaRatio, maxSkinAreaRatio;
            public int maxSkinInFrontOfKit; public float meanSkinInFrontOfKit, maxSkinInFrontDepthM;
        }
        /// Foot slide while planted (m/s, median over contact frames; contact = the joint within 2 cm of its lowest height),
        /// sampled without foot IK, on the player and on Y Bot (the skeleton the clip was made for) as the reference.
        /// Pass (plan T6): the player's planted-ankle median under 0.1 m/s.
        [Serializable] public class Slide { public string clip; public float speedMS, playerAnkleMedMS, playerToesMedMS, ybotAnkleMedMS, ybotToesMedMS; public int playerSamples; public bool pass; }
        [Serializable] public class Report
        {
            public string date, unity; public T1 t1; public T2 t2; public int restSkinInFrontOfKit; public float restSkinInFrontDepthM;
            public List<ClipResult> clips = new List<ClipResult>(); public List<Slide> t6 = new List<Slide>();
            public List<string> failures = new List<string>(); public List<string> renders = new List<string>(); public float seconds;
        }

        static readonly string[] Locomotion = { "Walking", "jog forward", "jog backward", "jog strafe left", "jog strafe right", "Standard Run", "Sprint", "Dribble" };
        static readonly (HumanBodyBones, HumanBodyBones)[] Segments =
        {
            (HumanBodyBones.Hips, HumanBodyBones.Spine), (HumanBodyBones.Spine, HumanBodyBones.Chest), (HumanBodyBones.Neck, HumanBodyBones.Head),
            (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg), (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot), (HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes),
            (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg), (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot), (HumanBodyBones.RightFoot, HumanBodyBones.RightToes),
            (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm), (HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand),
            (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm), (HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand),
            (HumanBodyBones.Hips, HumanBodyBones.LeftUpperLeg), (HumanBodyBones.Hips, HumanBodyBones.RightUpperLeg),
        };

        public static void RunAll()
        {
            int code = 1;
            try { code = Run() ? 0 : 3; }
            catch (Exception e) { Debug.LogException(e); }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        public static bool Run()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Directory.CreateDirectory(OutDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var rep = new Report { date = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), unity = Application.unityVersion };
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterLabSetup.PlayerFbx);
            var avatar = AssetDatabase.LoadAllAssetsAtPath(CharacterLabSetup.PlayerFbx).OfType<Avatar>().FirstOrDefault();
            var ybot = AssetDatabase.LoadAllAssetsAtPath(CharacterLabSetup.YBotFbx).OfType<Avatar>().FirstOrDefault();
            var clips = CharacterLabSetup.LoadClips();
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var anim = go.GetComponent<Animator>();
            anim.applyRootMotion = false;
            var smr = go.GetComponentInChildren<SkinnedMeshRenderer>();

            // ---------------------------------------------------------------- T1 avatar
            var t1 = rep.t1 = new T1
            {
                playerAvatarValid = avatar && avatar.isValid, playerAvatarHuman = avatar && avatar.isHuman,
                ybotAvatarValid = ybot && ybot.isValid && ybot.isHuman, clipsTotal = clips.Length,
                clipsHumanMotion = clips.Count(c => c.isHumanMotion)
            };
            var missing = new List<string>();
            for (int b = 0; b < HumanTrait.BoneCount; b++)
            {
                if (!HumanTrait.RequiredBone(b)) continue;
                t1.requiredTotal++;
                if (anim.GetBoneTransform((HumanBodyBones)b)) t1.requiredMapped++; else missing.Add(HumanTrait.BoneName[b]);
            }
            t1.missingRequired = missing.ToArray();
            for (var b = HumanBodyBones.LeftThumbProximal; b <= HumanBodyBones.RightLittleDistal; b++)
                if (anim.GetBoneTransform(b)) t1.fingerBonesMapped++;
            if (!t1.playerAvatarValid || !t1.playerAvatarHuman || missing.Count > 0) rep.failures.Add("T1 player avatar not a valid humanoid");
            if (!t1.ybotAvatarValid) rep.failures.Add("T1 Y Bot avatar not valid");
            if (t1.clipsHumanMotion != t1.clipsTotal) rep.failures.Add("T1 some clips are not humanoid motion");

            // ---------------------------------------------------------------- T2 rest pose and scale
            var mats = smr.sharedMaterials.Select(m => m ? m.name : "none").ToArray();
            var restMesh = new Mesh();
            smr.BakeMesh(restMesh, true);
            var restV = World(smr, restMesh.vertices);
            var colors = restMesh.colors;
            Vector3 foot = anim.GetBoneTransform(HumanBodyBones.LeftFoot).position, toes = anim.GetBoneTransform(HumanBodyBones.LeftToes).position;
            Vector3 ua = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm).position, la = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm).position;
            var t2 = rep.t2 = new T2
            {
                heightM = restV.Max(v => v.y) - restV.Min(v => v.y), minYM = restV.Min(v => v.y),
                hipsHeightM = anim.GetBoneTransform(HumanBodyBones.Hips).position.y, humanScale = anim.humanScale,
                upperArmDegFromHorizontal = Vector3.Angle(la - ua, new Vector3(la.x - ua.x, 0, la.z - ua.z)),
                facing = (toes - foot).z > 0 ? "+Z" : "-Z", vertices = restMesh.vertexCount, subMeshes = restMesh.subMeshCount,
                triangles = Enumerable.Range(0, restMesh.subMeshCount).Sum(i => (int)restMesh.GetIndexCount(i) / 3),
                bones = smr.bones.Length, outerKitVertices = colors.Count(c => c.r > 0.5f), materials = mats
            };
            if (t2.heightM < 1.75f || t2.heightM > 1.83f) rep.failures.Add($"T2 height {t2.heightM:0.000} m outside 1.75-1.83");
            if (t2.facing != "+Z") rep.failures.Add("T2 character does not face +Z");
            if (Mathf.Abs(t2.minYM) > 0.02f) rep.failures.Add($"T2 feet not on the ground (min y {t2.minYM:0.000})");

            int Sub(string n) => Array.FindIndex(mats, m => m == "M4_" + n);
            int[] skinTris = restMesh.GetTriangles(Sub("Skin"));
            int[] kitTris = restMesh.GetTriangles(Sub("Shirt")).Concat(restMesh.GetTriangles(Sub("ShortsSocks"))).ToArray();
            int[] outerTris = OuterTriangles(kitTris, colors);
            int[] skinVerts = skinTris.Distinct().ToArray();
            float[] skinRestArea = Areas(restV, skinTris), kitRestArea = Areas(restV, kitTris);
            var restInFront = SkinInFront(restV, skinVerts, outerTris);
            rep.restSkinInFrontOfKit = restInFront.count; rep.restSkinInFrontDepthM = restInFront.depth;

            var rest = go.GetComponentsInChildren<Transform>().Select(t => (t, t.localPosition, t.localRotation, t.localScale)).ToArray();
            var bones = Segments.Select(s => (anim.GetBoneTransform(s.Item1), anim.GetBoneTransform(s.Item2))).ToArray();
            var restLen = bones.Select(p => Vector3.Distance(p.Item1.position, p.Item2.position)).ToArray();

            // ---------------------------------------------------------------- T3-T5 clip sweep
            var baked = new Mesh();
            foreach (var clip in clips)
            {
                var r = new ClipResult { name = clip.name, lengthS = clip.length, loop = clip.isLooping, humanMotion = clip.isHumanMotion, avgSpeedMS = clip.averageSpeed.magnitude, minFootHeightM = 9, lowestHipsM = 9, minSkinAreaRatio = 9 };
                int frames = Mathf.Max(2, Mathf.CeilToInt(clip.length * 30f) + 1);
                r.frames = frames;
                int inFrontSum = 0, inFrontN = 0;
                for (int f = 0; f < frames; f++)
                {
                    clip.SampleAnimation(go, Mathf.Min(f / 30f, clip.length));
                    var root = go.transform.position;
                    for (int i = 0; i < bones.Length; i++)
                    {
                        Vector3 a = bones[i].Item1.position, b = bones[i].Item2.position;
                        if (float.IsNaN(a.x + a.y + a.z + b.x + b.y + b.z)) r.nan = true;
                        r.maxBoneLengthDevPct = Mathf.Max(r.maxBoneLengthDevPct, 100f * Mathf.Abs(Vector3.Distance(a, b) - restLen[i]) / restLen[i]);
                    }
                    foreach (var fb in new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightToes })
                        r.minFootHeightM = Mathf.Min(r.minFootHeightM, anim.GetBoneTransform(fb).position.y);
                    r.lowestHipsM = Mathf.Min(r.lowestHipsM, anim.GetBoneTransform(HumanBodyBones.Hips).position.y - root.y);
                    if (f % 3 != 0 && f != frames - 1) continue;
                    smr.BakeMesh(baked, true);
                    var v = World(smr, baked.vertices);
                    var sa = Areas(v, skinTris); var ka = Areas(v, kitTris);
                    Ratio(sa, skinRestArea, out float sc, out float ss, out float smin, out float smax);
                    Ratio(ka, kitRestArea, out float kc, out float ks, out _, out _);
                    r.skinCollapsePct = Mathf.Max(r.skinCollapsePct, sc); r.skinStretchPct = Mathf.Max(r.skinStretchPct, ss);
                    r.kitCollapsePct = Mathf.Max(r.kitCollapsePct, kc); r.kitStretchPct = Mathf.Max(r.kitStretchPct, ks);
                    r.minSkinAreaRatio = Mathf.Min(r.minSkinAreaRatio, smin); r.maxSkinAreaRatio = Mathf.Max(r.maxSkinAreaRatio, smax);
                    var inf = SkinInFront(v, skinVerts, outerTris);
                    r.maxSkinInFrontOfKit = Mathf.Max(r.maxSkinInFrontOfKit, inf.count);
                    r.maxSkinInFrontDepthM = Mathf.Max(r.maxSkinInFrontDepthM, inf.depth);
                    inFrontSum += inf.count; inFrontN++;
                }
                r.meanSkinInFrontOfKit = inFrontN > 0 ? (float)inFrontSum / inFrontN : 0;
                RestPose(go, rest);
                if (r.nan) rep.failures.Add($"T3 {clip.name}: NaN in the pose");
                if (r.maxBoneLengthDevPct > 1f) rep.failures.Add($"T3 {clip.name}: bone length changes {r.maxBoneLengthDevPct:0.00}% (> 1%)");
                rep.clips.Add(r);
                Debug.Log($"HADAF_LAB clip {clip.name} frames={frames} bone_dev%={r.maxBoneLengthDevPct:0.000} skin_in_front_max={r.maxSkinInFrontOfKit} collapse%={r.skinCollapsePct:0.00}");
            }

            // ---------------------------------------------------------------- T6 foot sliding
            {
                var yb = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CharacterLabSetup.YBotFbx));
                yb.transform.position = new Vector3(5, 0, 0);
                var ya = yb.GetComponent<Animator>(); ya.applyRootMotion = false;
                foreach (var clip in clips.Where(c => Locomotion.Contains(c.name)))
                { rep.t6.Add(FootSlide(go, anim, yb, ya, clip, rep)); RestPose(go, rest); }
                UnityEngine.Object.DestroyImmediate(yb);
            }

            // ---------------------------------------------------------------- contact sheet
            try { Renders(go, anim, clips, rep, rest); }
            catch (Exception e) { rep.renders.Add("render failed: " + e.Message); }

            rep.seconds = (float)sw.Elapsed.TotalSeconds;
            File.WriteAllText(Path.Combine(OutDir, "characterlab_report.json"), JsonUtility.ToJson(rep, true));
            Debug.Log($"HADAF_LAB tests done failures={rep.failures.Count} seconds={rep.seconds:0}");
            foreach (var f in rep.failures) Debug.Log("HADAF_LAB FAIL " + f);
            UnityEngine.Object.DestroyImmediate(go);
            return rep.failures.Count == 0;
        }

        static float Median(List<float> a) { if (a.Count == 0) return float.NaN; a.Sort(); return a[a.Count / 2]; }

        /// Planted-joint horizontal speeds over one cycle at 60 fps, with the clip's own travel left in (a planted foot
        /// should then stand still). The runtime discards that travel and moves the character at the same average speed.
        static (List<float> ankle, List<float> toes) PlantedSpeeds(GameObject go, Animator anim, AnimationClip clip)
        {
            var ids = new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightToes };
            int n = Mathf.RoundToInt(clip.length * 60f);
            var p = new Vector3[4, n + 1];
            for (int i = 0; i <= n; i++)
            {
                clip.SampleAnimation(go, clip.length * i / n);
                for (int k = 0; k < 4; k++) p[k, i] = anim.GetBoneTransform(ids[k]).position;
            }
            var ankle = new List<float>(); var toes = new List<float>();
            for (int k = 0; k < 4; k++) (k < 2 ? ankle : toes).AddRange(Planted(i => p[k, i], n, clip.length / n));
            return (ankle, toes);
        }

        static IEnumerable<float> Planted(Func<int, Vector3> at, int n, float dt)
        {
            float minY = float.MaxValue;
            for (int i = 0; i <= n; i++) minY = Mathf.Min(minY, at(i).y);
            for (int i = 1; i <= n; i++)
            {
                Vector3 a = at(i), b = at(i - 1);
                if (a.y < minY + 0.02f && b.y < minY + 0.02f) yield return new Vector2(a.x - b.x, a.z - b.z).magnitude / dt;
            }
        }

        static Slide FootSlide(GameObject go, Animator anim, GameObject ybot, Animator ya, AnimationClip clip, Report rep)
        {
            var pl = PlantedSpeeds(go, anim, clip); var yb = PlantedSpeeds(ybot, ya, clip);
            var s = new Slide
            {
                clip = clip.name, speedMS = clip.averageSpeed.magnitude, playerSamples = pl.ankle.Count + pl.toes.Count,
                playerAnkleMedMS = Median(pl.ankle), playerToesMedMS = Median(pl.toes), ybotAnkleMedMS = Median(yb.ankle), ybotToesMedMS = Median(yb.toes)
            };
            s.pass = pl.ankle.Count > 0 && s.playerAnkleMedMS < 0.1f;
            if (!s.pass) rep.failures.Add($"T6 {clip.name}: planted ankle slide {s.playerAnkleMedMS:0.000} m/s (target < 0.1; Y Bot {s.ybotAnkleMedMS:0.000})");
            Debug.Log($"HADAF_LAB T6 {clip.name} player ankle/toes={s.playerAnkleMedMS:0.00}/{s.playerToesMedMS:0.00} ybot={s.ybotAnkleMedMS:0.00}/{s.ybotToesMedMS:0.00}");
            return s;
        }

        // ---------------------------------------------------------------- render
        static void Renders(GameObject go, Animator anim, AnimationClip[] clips, Report rep, (Transform, Vector3, Quaternion, Vector3)[] rest)
        {
            string[] pick = { "offensive idle", "Sprint", "jog strafe left", "Soccer Pass", "soccer penalty kick", "soccer tackle", "Soccer Header", "goalkeeper diving save", "Getting Up", "throw in", "Chip" };
            var light = new GameObject("Key").AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.6f; light.transform.rotation = Quaternion.Euler(35, -30, 0);
            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.5f);
            var cam = new GameObject("LabCam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.16f, 0.17f, 0.2f);
            cam.fieldOfView = 30; cam.nearClipPlane = 0.1f; cam.farClipPlane = 50;
            const int W = 360, H = 520;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            var shots = new List<(string, AnimationClip, float, bool)> { ("rest (T-pose), front", null, 0, false), ("rest, back", null, 0, true) };
            foreach (var n in pick) { var c = clips.FirstOrDefault(x => x.name == n); if (c) { shots.Add((n + " 35%", c, 0.35f, false)); shots.Add((n + " 65%", c, 0.65f, false)); } }
            int cols = 6, rows = Mathf.CeilToInt(shots.Count / (float)cols);
            var sheet = new Texture2D(W * cols, H * rows, TextureFormat.RGB24, false);
            var tile = new Texture2D(W, H, TextureFormat.RGB24, false);
            // In edit mode Camera.Render can draw the skinned mesh with stale skinning (arms left in the bind pose),
            // so each shot draws the baked mesh, the same one T4/T5 measure, through a plain MeshRenderer.
            var smr = go.GetComponentInChildren<SkinnedMeshRenderer>();
            var shown = new GameObject("LabBaked"); var bakedMesh = new Mesh();
            shown.AddComponent<MeshFilter>().sharedMesh = bakedMesh;
            shown.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
            smr.enabled = false;
            for (int i = 0; i < shots.Count; i++)
            {
                var (label, clip, at, back) = shots[i];
                RestPose(go, rest);
                if (clip) clip.SampleAnimation(go, at * clip.length);
                smr.BakeMesh(bakedMesh, true); bakedMesh.RecalculateBounds();
                shown.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                var hips = anim.GetBoneTransform(HumanBodyBones.Hips).position;
                var target = new Vector3(hips.x, 0.95f, hips.z);
                // the character faces +Z: front shots from +Z (slightly to its left), back shots from -Z
                cam.transform.position = target + (back ? new Vector3(0.9f, 0.15f, -4.4f) : new Vector3(1.6f, 0.15f, 4.1f));
                cam.transform.LookAt(target);
                if (i == 0) cam.Render();   // warm-up: the first render of the session draws before textures are ready
                cam.Render();
                RenderTexture.active = rt;
                tile.ReadPixels(new Rect(0, 0, W, H), 0, 0); tile.Apply();
                RenderTexture.active = null;
                sheet.SetPixels(W * (i % cols), H * (rows - 1 - i / cols), W, H, tile.GetPixels());
                rep.renders.Add(label);
            }
            sheet.Apply();
            File.WriteAllBytes(Path.Combine(OutDir, "characterlab_sheet.png"), sheet.EncodeToPNG());
            RestPose(go, rest);
            smr.enabled = true; UnityEngine.Object.DestroyImmediate(shown); UnityEngine.Object.DestroyImmediate(bakedMesh);
            UnityEngine.Object.DestroyImmediate(cam.gameObject); UnityEngine.Object.DestroyImmediate(light.gameObject);
            rt.Release();
        }

        static void RestPose(GameObject go, (Transform t, Vector3 p, Quaternion r, Vector3 s)[] rest)
        {
            foreach (var x in rest) { x.t.localPosition = x.p; x.t.localRotation = x.r; x.t.localScale = x.s; }
        }

        // ---------------------------------------------------------------- geometry helpers
        static Vector3[] World(SkinnedMeshRenderer smr, Vector3[] local)
        {
            var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            var w = new Vector3[local.Length];
            for (int i = 0; i < local.Length; i++) w[i] = m.MultiplyPoint3x4(local[i]);
            return w;
        }

        static float[] Areas(Vector3[] v, int[] tris)
        {
            var a = new float[tris.Length / 3];
            for (int t = 0; t < a.Length; t++)
                a[t] = 0.5f * Vector3.Cross(v[tris[3 * t + 1]] - v[tris[3 * t]], v[tris[3 * t + 2]] - v[tris[3 * t]]).magnitude;
            return a;
        }

        /// Percentage of triangles collapsed (< 25% of rest area) and stretched (> 300%), plus the extreme ratios.
        static void Ratio(float[] a, float[] rest, out float collapsePct, out float stretchPct, out float min, out float max)
        {
            int c = 0, s = 0, n = 0; min = 9; max = 0;
            for (int i = 0; i < a.Length; i++)
            {
                if (rest[i] < 1e-8f) continue;
                n++;
                float r = a[i] / rest[i];
                if (r < 0.25f) c++; else if (r > 3f) s++;
                min = Mathf.Min(min, r); max = Mathf.Max(max, r);
            }
            collapsePct = n > 0 ? 100f * c / n : 0; stretchPct = n > 0 ? 100f * s / n : 0;
        }

        static int[] OuterTriangles(int[] tris, Color[] col)
        {
            var o = new List<int>();
            for (int t = 0; t < tris.Length; t += 3)
                if (col[tris[t]].r > 0.5f && col[tris[t + 1]].r > 0.5f && col[tris[t + 2]].r > 0.5f) { o.Add(tris[t]); o.Add(tris[t + 1]); o.Add(tris[t + 2]); }
            return o.ToArray();
        }

        /// Rendered skin vertices lying in front of the clothes' outer surface, within 2 cm of it
        /// (same measure as the Blender build's "rendered_skin_in_front_of_kit").
        static (int count, float depth) SkinInFront(Vector3[] v, int[] skinVerts, int[] outer)
        {
            const float cell = 0.02f, reach = 0.02f;
            var grid = new Dictionary<(int, int, int), List<int>>();
            (int, int, int) Key(Vector3 p) => (Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.y / cell), Mathf.FloorToInt(p.z / cell));
            for (int t = 0; t < outer.Length; t += 3)
            {
                Vector3 a = v[outer[t]], b = v[outer[t + 1]], c = v[outer[t + 2]];
                var lo = Key(Vector3.Min(a, Vector3.Min(b, c))); var hi = Key(Vector3.Max(a, Vector3.Max(b, c)));
                for (int x = lo.Item1; x <= hi.Item1; x++)
                    for (int y = lo.Item2; y <= hi.Item2; y++)
                        for (int z = lo.Item3; z <= hi.Item3; z++)
                        {
                            if (!grid.TryGetValue((x, y, z), out var l)) grid[(x, y, z)] = l = new List<int>();
                            l.Add(t);
                        }
            }
            int count = 0; float depth = 0;
            foreach (int si in skinVerts)
            {
                var p = v[si]; var k = Key(p);
                float best = reach; int bt = -1; Vector3 bq = default;
                for (int x = -1; x <= 1; x++)
                    for (int y = -1; y <= 1; y++)
                        for (int z = -1; z <= 1; z++)
                        {
                            if (!grid.TryGetValue((k.Item1 + x, k.Item2 + y, k.Item3 + z), out var l)) continue;
                            foreach (int t in l)
                            {
                                var q = Closest(p, v[outer[t]], v[outer[t + 1]], v[outer[t + 2]]);
                                float d = (p - q).magnitude;
                                if (d < best) { best = d; bt = t; bq = q; }
                            }
                        }
                if (bt < 0) continue;
                var nrm = Vector3.Cross(v[outer[bt + 1]] - v[outer[bt]], v[outer[bt + 2]] - v[outer[bt]]);
                if (nrm.sqrMagnitude < 1e-16f) continue;
                float sd = Vector3.Dot(p - bq, nrm.normalized);
                if (sd > 0) { count++; depth = Mathf.Max(depth, sd); }
            }
            return (count, depth);
        }

        /// Closest point on triangle abc to p (Ericson, Real-Time Collision Detection 5.1.5).
        static Vector3 Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0 && d2 <= 0) return a;
            Vector3 bp = p - b; float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0 && d4 <= d3) return b;
            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0 && d1 >= 0 && d3 <= 0) return a + ab * (d1 / (d1 - d3));
            Vector3 cp = p - c; float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0 && d5 <= d6) return c;
            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0 && d2 >= 0 && d6 <= 0) return a + ac * (d2 / (d2 - d6));
            float va = d3 * d6 - d5 * d4;
            if (va <= 0 && (d4 - d3) >= 0 && (d5 - d6) >= 0) return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
            float denom = 1f / (va + vb + vc);
            return a + ab * (vb * denom) + ac * (vc * denom);
        }
    }
}
