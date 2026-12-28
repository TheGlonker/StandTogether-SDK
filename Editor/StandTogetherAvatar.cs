using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public sealed class StandTogetherAvatar
{
    public static readonly string[] Needed =
    {
        "Hips", "Spine", "Head",
        "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm", "RightHand",
        "LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightLeg", "RightFoot"
    };

    public static readonly string[] Nice = { "Spine1", "Spine2", "Neck", "LeftShoulder", "RightShoulder", "LeftToeBase", "RightToeBase" };

    const float SmallestHead = 1.2f;
    const float TallestHead = 1.85f;
    const float NormalHead = 1.52f;

    static readonly Dictionary<HumanBodyBones, string> Human = HumanNames();

    public readonly GameObject Model;
    public readonly Dictionary<string, Transform> Bones = new Dictionary<string, Transform>();
    public readonly List<string> Missing = new List<string>();
    public readonly List<string> MissingNice = new List<string>();
    public readonly List<string> OddMaterials = new List<string>();
    public int Meshes, Fingers, Materials, EmptySlots, Triangles, Extras;
    public float HeadHeight, FeetOffset, ArmDrop;
    public bool Backwards;

    public bool Ready => Missing.Count == 0 && Meshes > 0;
    public bool Resize => HeadHeight > 0.0001f && (HeadHeight < SmallestHead || HeadHeight > TallestHead);
    public bool CanMapSkeleton => Missing.Count > 0 && AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(Model)) is ModelImporter i && i.animationType != ModelImporterAnimationType.Human;

    static Dictionary<HumanBodyBones, string> HumanNames()
    {
        var d = new Dictionary<HumanBodyBones, string>
        {
            { HumanBodyBones.Hips, "Hips" }, { HumanBodyBones.Spine, "Spine" }, { HumanBodyBones.Chest, "Spine1" }, { HumanBodyBones.UpperChest, "Spine2" },
            { HumanBodyBones.Neck, "Neck" }, { HumanBodyBones.Head, "Head" },
            { HumanBodyBones.LeftShoulder, "LeftShoulder" }, { HumanBodyBones.LeftUpperArm, "LeftArm" }, { HumanBodyBones.LeftLowerArm, "LeftForeArm" }, { HumanBodyBones.LeftHand, "LeftHand" },
            { HumanBodyBones.RightShoulder, "RightShoulder" }, { HumanBodyBones.RightUpperArm, "RightArm" }, { HumanBodyBones.RightLowerArm, "RightForeArm" }, { HumanBodyBones.RightHand, "RightHand" },
            { HumanBodyBones.LeftUpperLeg, "LeftUpLeg" }, { HumanBodyBones.LeftLowerLeg, "LeftLeg" }, { HumanBodyBones.LeftFoot, "LeftFoot" }, { HumanBodyBones.LeftToes, "LeftToeBase" },
            { HumanBodyBones.RightUpperLeg, "RightUpLeg" }, { HumanBodyBones.RightLowerLeg, "RightLeg" }, { HumanBodyBones.RightFoot, "RightFoot" }, { HumanBodyBones.RightToes, "RightToeBase" }
        };
        foreach (var side in new[] { "Left", "Right" })
            foreach (var finger in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
            {
                int joint = 1;
                foreach (var part in new[] { "Proximal", "Intermediate", "Distal" })
                    d[(HumanBodyBones)Enum.Parse(typeof(HumanBodyBones), side + finger + part)] = side + "Hand" + (finger == "Little" ? "Pinky" : finger) + joint++;
            }
        return d;
    }

    public StandTogetherAvatar(GameObject model)
    {
        Model = model;
        var copy = UnityEngine.Object.Instantiate(model);
        copy.hideFlags = HideFlags.HideAndDontSave;
        try { Measure(copy); }
        finally { UnityEngine.Object.DestroyImmediate(copy); }
        foreach (var b in FindBones(model)) Bones[b.Key] = b.Value;
    }

    void Measure(GameObject copy)
    {
        copy.transform.position = Vector3.zero;
        var bones = FindBones(copy);
        foreach (var n in Needed) if (!bones.ContainsKey(n)) Missing.Add(n);
        foreach (var n in Nice) if (!bones.ContainsKey(n)) MissingNice.Add(n);
        foreach (var n in Human.Values) if (n.Contains("HandThumb") || n.Contains("HandIndex") || n.Contains("HandMiddle") || n.Contains("HandRing") || n.Contains("HandPinky")) if (bones.ContainsKey(n)) Fingers++;
        foreach (var r in copy.GetComponentsInChildren<Renderer>(true))
        {
            var skin = r as SkinnedMeshRenderer;
            if (skin != null && skin.sharedMesh != null)
            {
                Meshes++;
                for (int i = 0; i < skin.sharedMesh.subMeshCount; i++) Triangles += (int)(skin.sharedMesh.GetIndexCount(i) / 3);
            }
            foreach (var m in r.sharedMaterials)
            {
                if (m == null) EmptySlots++;
                else
                {
                    Materials++;
                    if (!Lit(m) && !OddMaterials.Contains(m.name)) OddMaterials.Add(m.name);
                }
            }
        }
        foreach (var c in copy.GetComponentsInChildren<Component>(true)) if (!Keep(c) && !(c is Animator)) Extras++;
        if (Missing.Count > 0) return;
        float floor = Floor(bones);
        HeadHeight = bones["Head"].position.y - floor;
        FeetOffset = floor;
        Backwards = bones["LeftArm"].position.x > bones["RightArm"].position.x;
        ArmDrop = Mathf.Max(Drop(bones["LeftArm"], bones["LeftHand"]), Drop(bones["RightArm"], bones["RightHand"]));
    }

    static float Drop(Transform shoulder, Transform hand)
    {
        var d = hand.position - shoulder.position;
        return Mathf.Abs(Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg);
    }

    static float Floor(Dictionary<string, Transform> bones)
    {
        float ankle = Mathf.Min(bones["LeftFoot"].position.y, bones["RightFoot"].position.y);
        float knee = Mathf.Min(bones["LeftLeg"].position.y, bones["RightLeg"].position.y);
        float shin = Mathf.Max(0.0001f, knee - ankle);
        float sole = float.MaxValue;
        foreach (var skin in bones["Hips"].root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (skin.sharedMesh == null) continue;
            var shape = new Mesh();
            skin.BakeMesh(shape, true);
            var at = skin.transform.localToWorldMatrix;
            foreach (var v in shape.vertices) sole = Mathf.Min(sole, at.MultiplyPoint3x4(v).y);
            UnityEngine.Object.DestroyImmediate(shape);
        }
        return sole < ankle && sole > ankle - shin * 0.8f ? sole : ankle - shin * 0.2f;
    }

    static string Plain(string n)
    {
        int c = n.LastIndexOf(':');
        if (c >= 0) return n.Substring(c + 1);
        if (!n.StartsWith("mixamorig")) return n;
        n = n.Substring(9).TrimStart('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
        return n.TrimStart('_', '.');
    }

    static Dictionary<string, Transform> FindBones(GameObject g)
    {
        var bones = new Dictionary<string, Transform>();
        var skinned = new HashSet<Transform>();
        foreach (var s in g.GetComponentsInChildren<SkinnedMeshRenderer>(true)) foreach (var b in s.bones) if (b != null) skinned.Add(b);
        foreach (var t in g.GetComponentsInChildren<Transform>(true))
        {
            if (t.GetComponent<Renderer>() != null) continue;
            var n = Plain(t.name);
            if (!bones.TryGetValue(n, out var had) || (!skinned.Contains(had) && skinned.Contains(t))) bones[n] = t;
        }
        bool mixamo = true;
        foreach (var n in Needed) mixamo &= bones.ContainsKey(n);
        if (mixamo) return bones;
        var a = g.GetComponentInChildren<Animator>(true);
        if (a == null || a.avatar == null || !a.avatar.isValid || !a.avatar.isHuman) return bones;
        bones.Clear();
        foreach (var h in Human)
        {
            var t = a.GetBoneTransform(h.Key);
            if (t != null) bones[h.Value] = t;
        }
        return bones;
    }

    public bool MapSkeleton()
    {
        var path = AssetDatabase.GetAssetPath(Model);
        var importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null) return false;
        var was = importer.animationType;
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.optimizeGameObjects = false;
        importer.SaveAndReimport();
        if (new StandTogetherAvatar(AssetDatabase.LoadAssetAtPath<GameObject>(path)).Missing.Count == 0) return true;
        importer.animationType = was;
        importer.SaveAndReimport();
        return false;
    }

    static bool Keep(Component c) => c is Transform || c is Renderer || c is MeshFilter;

    static bool Lit(Material m) => m.shader != null && m.shader.name.StartsWith("Universal Render Pipeline/");

    public string Build(string name)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Avatars")) AssetDatabase.CreateFolder("Assets", "Avatars");
        string prefab = "Assets/Avatars/" + name + ".prefab";
        var root = new GameObject(name);
        try
        {
            var body = UnityEngine.Object.Instantiate(Model, root.transform);
            body.name = "Body";
            body.transform.localPosition = Vector3.zero;
            var bones = FindBones(body);
            if (Backwards) body.transform.rotation = Quaternion.Euler(0f, 180f, 0f) * body.transform.rotation;
            if (Resize) body.transform.localScale *= NormalHead / HeadHeight;
            var hips = bones["Hips"].position;
            body.transform.position -= new Vector3(hips.x, Floor(bones), hips.z);
            Rename(body, bones);
            Strip(body);
            Paint(body, name);
            PrefabUtility.SaveAsPrefabAsset(root, prefab);
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }

        string folder = Path.Combine(Directory.GetCurrentDirectory(), "AvatarBundles");
        Directory.CreateDirectory(folder);
        var build = new AssetBundleBuild { assetBundleName = name, assetNames = new[] { prefab } };
        var made = BuildPipeline.BuildAssetBundles(folder, new[] { build }, BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64);
        string file = Path.Combine(folder, name);
        return made != null && File.Exists(file) ? file : null;
    }

    static void Rename(GameObject body, Dictionary<string, Transform> bones)
    {
        var known = new HashSet<string>(Needed);
        known.UnionWith(Nice);
        known.UnionWith(Human.Values);
        var mine = new HashSet<Transform>();
        foreach (var n in known) if (bones.TryGetValue(n, out var t)) mine.Add(t);
        foreach (var t in body.GetComponentsInChildren<Transform>(true)) if (!mine.Contains(t) && known.Contains(Plain(t.name))) t.name = "x " + t.name.Replace(':', ' ');
        foreach (var n in known) if (bones.TryGetValue(n, out var t)) t.name = n;
    }

    static void Strip(GameObject body)
    {
        foreach (var t in body.GetComponentsInChildren<Transform>(true)) GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
        for (int pass = 0; pass < 6; pass++)
        {
            bool left = false;
            foreach (var c in body.GetComponentsInChildren<Component>(true))
            {
                if (c == null || Keep(c)) continue;
                left = true;
                if (Free(c)) UnityEngine.Object.DestroyImmediate(c);
            }
            if (!left) return;
        }
    }

    static bool Free(Component c)
    {
        foreach (var other in c.GetComponents<Component>())
        {
            if (other == null || other == c) continue;
            foreach (RequireComponent need in other.GetType().GetCustomAttributes(typeof(RequireComponent), true))
                foreach (var type in new[] { need.m_Type0, need.m_Type1, need.m_Type2 })
                    if (type != null && type.IsInstanceOfType(c)) return false;
        }
        return true;
    }

    static void Paint(GameObject body, string name)
    {
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) return;
        var made = new Dictionary<Material, Material>();
        Material plain = null;
        foreach (var r in body.GetComponentsInChildren<Renderer>(true))
        {
            var all = r.sharedMaterials;
            for (int i = 0; i < all.Length; i++)
            {
                var from = all[i];
                if (from != null && Lit(from)) continue;
                if (from == null)
                {
                    if (plain == null) plain = Save(new Material(lit) { name = "plain" }, name, 0);
                    all[i] = plain;
                    continue;
                }
                if (!made.TryGetValue(from, out var to)) made[from] = to = Save(Convert(from, lit), name, made.Count + 1);
                all[i] = to;
            }
            r.sharedMaterials = all;
        }
    }

    static Material Save(Material m, string avatar, int number)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Avatars/Materials")) AssetDatabase.CreateFolder("Assets/Avatars", "Materials");
        string path = "Assets/Avatars/Materials/" + avatar + "_" + number + ".mat";
        var had = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (had == null)
        {
            AssetDatabase.CreateAsset(m, path);
            return m;
        }
        EditorUtility.CopySerialized(m, had);
        had.name = avatar + "_" + number;
        EditorUtility.SetDirty(had);
        AssetDatabase.SaveAssetIfDirty(had);
        return had;
    }

    static Material Convert(Material from, Shader lit)
    {
        var to = new Material(lit) { name = from.name };
        var picture = Picture(from, "_BaseMap", "_MainTex", "_BaseColorMap", "_BaseColorTexture", "baseColorTexture", "_Albedo", "_Diffuse");
        var bumps = Picture(from, "_BumpMap", "_NormalMap", "normalTexture");
        var glow = Picture(from, "_EmissionMap", "emissiveTexture");
        to.SetTexture("_BaseMap", picture);
        to.SetColor("_BaseColor", Tint(from, "_BaseColor", "_Color", "baseColorFactor"));
        to.SetFloat("_Smoothness", from.HasProperty("_Glossiness") ? from.GetFloat("_Glossiness") : 0.3f);
        to.SetFloat("_Metallic", from.HasProperty("_Metallic") ? from.GetFloat("_Metallic") : 0f);
        if (bumps != null)
        {
            to.SetTexture("_BumpMap", bumps);
            to.EnableKeyword("_NORMALMAP");
        }
        if (glow != null || from.IsKeywordEnabled("_EMISSION"))
        {
            to.SetTexture("_EmissionMap", glow);
            to.SetColor("_EmissionColor", from.HasProperty("_EmissionColor") ? from.GetColor("_EmissionColor") : Color.white);
            to.EnableKeyword("_EMISSION");
            to.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        }
        if (from.renderQueue > 2400 || from.IsKeywordEnabled("_ALPHATEST_ON"))
        {
            to.SetFloat("_AlphaClip", 1f);
            to.SetFloat("_Cutoff", 0.4f);
            to.SetFloat("_Cull", 0f);
            to.EnableKeyword("_ALPHATEST_ON");
            to.renderQueue = 2450;
        }
        return to;
    }

    static Texture Picture(Material m, params string[] names)
    {
        foreach (var n in names) if (m.HasProperty(n) && m.GetTexture(n) != null) return m.GetTexture(n);
        return null;
    }

    static Color Tint(Material m, params string[] names)
    {
        foreach (var n in names) if (m.HasProperty(n)) return m.GetColor(n);
        return Color.white;
    }
}
