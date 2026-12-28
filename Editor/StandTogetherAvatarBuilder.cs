using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public class StandTogetherAvatarBuilder : EditorWindow
{
    const string ExtraKey = "StandTogether.ExtraGameFolders";
    const string SkipKey = "StandTogether.SkippedGameFolders";

    static readonly Color Accent = new Color(0.36f, 0.78f, 0.86f);
    static readonly Color Good = new Color(0.45f, 0.85f, 0.45f);
    static readonly Color Warn = new Color(1f, 0.75f, 0.3f);
    static readonly Color Bad = new Color(1f, 0.42f, 0.42f);

    GameObject _model;
    string _name = "";
    StandTogetherAvatar _avatar;
    bool _showInstalled = true;
    List<string> _games = new List<string>();
    HashSet<string> _skipped = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    string _status = "";
    MessageType _statusType = MessageType.None;
    string _lastBuild = "";
    Vector2 _scroll;

    GUIStyle _title, _subtitle, _section, _card, _rich, _small, _bigButton, _chip;

    [MenuItem("Stand Together/Avatar Maker", false, 0)]
    static void Open()
    {
        var w = GetWindow<StandTogetherAvatarBuilder>(false, "Avatar Maker", true);
        w.minSize = new Vector2(420, 560);
        w.Show();
    }

    [MenuItem("Assets/Make Stand Together Avatar", false, 30)]
    static void OpenWithSelection()
    {
        Open();
        GetWindow<StandTogetherAvatarBuilder>().SetModel(Selection.activeObject as GameObject);
    }

    [MenuItem("Assets/Make Stand Together Avatar", true)]
    static bool CanOpenWithSelection()
    {
        return Selection.activeObject is GameObject && AssetDatabase.Contains(Selection.activeObject);
    }

    void OnEnable()
    {
        _skipped = new HashSet<string>(EditorPrefs.GetString(SkipKey, "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);
        _games = FindGames();
        if (_model != null) Check();
    }

    void Styles()
    {
        if (_title != null) return;
        _title = new GUIStyle(EditorStyles.boldLabel) { fontSize = 18 };
        _title.normal.textColor = Accent;
        _subtitle = new GUIStyle(EditorStyles.miniLabel) { fontSize = 11 };
        _section = new GUIStyle(EditorStyles.boldLabel) { fontSize = 12 };
        _card = new GUIStyle(EditorStyles.helpBox) { padding = new RectOffset(10, 10, 8, 10), margin = new RectOffset(6, 6, 4, 6) };
        _rich = new GUIStyle(EditorStyles.label) { richText = true, wordWrap = true };
        _small = new GUIStyle(EditorStyles.miniLabel) { richText = true, wordWrap = true };
        _bigButton = new GUIStyle(GUI.skin.button) { fontSize = 14, fontStyle = FontStyle.Bold, fixedHeight = 40 };
        _chip = new GUIStyle(EditorStyles.miniButton) { richText = true };
    }

    void SetModel(GameObject m)
    {
        _model = m;
        _status = "";
        if (m != null) _name = CleanName(m.name);
        Check();
        Repaint();
    }

    static string CleanName(string n)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var c in (n ?? "").Trim().ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(c) || c == '_' || c == '-') sb.Append(c);
            else if (c == ' ' || c == '.') sb.Append('_');
        }
        var s = sb.ToString().Trim('_');
        if (s.Length > 40) s = s.Substring(0, 40);
        return s;
    }

    static string Hex(Color c)
    {
        return ColorUtility.ToHtmlStringRGB(c);
    }

    void Check()
    {
        _avatar = null;
        if (_model == null) return;
        try { _avatar = new StandTogetherAvatar(_model); }
        catch (Exception e) { SetStatus("This model can't be read: " + e.Message, MessageType.Error); }
    }

    static void AddUnique(List<string> list, string dir)
    {
        var full = Path.GetFullPath(dir).TrimEnd('\\', '/');
        foreach (var d in list) if (string.Equals(d, full, StringComparison.OrdinalIgnoreCase)) return;
        list.Add(full);
    }

    static List<string> FindGames()
    {
        var result = new List<string>();
        var libs = new List<string>();
        foreach (var steam in new[] { @"C:\Program Files (x86)\Steam", @"C:\Program Files\Steam" })
        {
            if (!Directory.Exists(steam)) continue;
            libs.Add(steam);
            var vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(vdf)) continue;
            try
            {
                foreach (var line in File.ReadAllLines(vdf))
                {
                    var l = line.Trim();
                    if (!l.StartsWith("\"path\"")) continue;
                    var parts = l.Split('"');
                    if (parts.Length >= 4) libs.Add(parts[3].Replace(@"\\", @"\"));
                }
            }
            catch { }
        }
        foreach (var lib in libs)
        {
            var common = Path.Combine(lib, "steamapps", "common");
            if (!Directory.Exists(common)) continue;
            string[] dirs;
            try { dirs = Directory.GetDirectories(common); }
            catch { continue; }
            foreach (var dir in dirs)
            {
                if (File.Exists(Path.Combine(dir, "Mods", "GroupChat2026dev.dll")) || Directory.Exists(Path.Combine(dir, "UserData", "StandTogether")))
                    AddUnique(result, dir);
            }
        }
        foreach (var extra in EditorPrefs.GetString(ExtraKey, "").Split('|'))
        {
            if (!string.IsNullOrEmpty(extra) && Directory.Exists(extra)) AddUnique(result, extra);
        }
        return result;
    }

    static string AvatarsDir(string game)
    {
        return Path.Combine(game, "UserData", "StandTogether", "Avatars");
    }

    void AddGameFolder()
    {
        var dir = EditorUtility.OpenFolderPanel("Pick the game folder (the one with Mods and UserData)", "", "");
        if (string.IsNullOrEmpty(dir)) return;
        var list = EditorPrefs.GetString(ExtraKey, "");
        EditorPrefs.SetString(ExtraKey, list.Length > 0 ? list + "|" + dir : dir);
        _games = FindGames();
    }

    void SetSkipped(string game, bool skip)
    {
        if (skip) _skipped.Add(game);
        else _skipped.Remove(game);
        EditorPrefs.SetString(SkipKey, string.Join("|", new List<string>(_skipped).ToArray()));
    }

    void Row(bool ok, string label, string value, bool careful = false)
    {
        string mark = ok && careful ? "<color=#" + Hex(Warn) + ">\u25B2</color>" : ok ? "<color=#" + Hex(Good) + ">\u2714</color>" : "<color=#" + Hex(Bad) + ">\u2716</color>";
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label(mark, _rich, GUILayout.Width(18));
        GUILayout.Label(label, EditorStyles.label, GUILayout.Width(80));
        GUILayout.Label(value, _rich);
        EditorGUILayout.EndHorizontal();
    }

    void OnGUI()
    {
        Styles();
        _scroll = EditorGUILayout.BeginScrollView(_scroll);

        EditorGUILayout.Space(6);
        EditorGUILayout.BeginHorizontal();
        GUILayout.Space(8);
        EditorGUILayout.BeginVertical();
        GUILayout.Label("Stand Together", _title);
        GUILayout.Label("Avatar Maker  -  turn a model into a player avatar", _subtitle);
        EditorGUILayout.EndVertical();
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.Space(4);

        EditorGUILayout.BeginVertical(_card);
        GUILayout.Label("1   Model", _section);
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.BeginVertical();
        var m = (GameObject)EditorGUILayout.ObjectField(_model, typeof(GameObject), false);
        if (m != _model) SetModel(m);
        GUILayout.Label("Drop an FBX or prefab here, or right-click a model in the Project window and pick Make Stand Together Avatar.", _small);
        if (_model != null)
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Select", EditorStyles.miniButtonLeft)) { Selection.activeObject = _model; EditorGUIUtility.PingObject(_model); }
            if (GUILayout.Button("Check again", EditorStyles.miniButtonRight)) Check();
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndVertical();
        var preview = _model != null ? AssetPreview.GetAssetPreview(_model) : null;
        var rect = GUILayoutUtility.GetRect(96, 96, GUILayout.Width(96), GUILayout.Height(96));
        EditorGUI.DrawRect(rect, new Color(0f, 0f, 0f, 0.25f));
        if (preview != null) GUI.DrawTexture(rect, preview, ScaleMode.ScaleToFit);
        else if (_model != null)
        {
            GUI.Label(rect, "loading", new GUIStyle(EditorStyles.centeredGreyMiniLabel) { alignment = TextAnchor.MiddleCenter });
            if (AssetPreview.IsLoadingAssetPreview(_model.GetInstanceID())) Repaint();
        }
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();

        EditorGUILayout.BeginVertical(_card);
        GUILayout.Label("2   Name", _section);
        _name = EditorGUILayout.TextField(_name);
        var clean = CleanName(_name);
        bool taken = clean == "headset";
        GUILayout.Label(clean.Length == 0 ? "<color=#" + Hex(Bad) + ">Pick a name.</color>" : taken ? "<color=#" + Hex(Bad) + ">The game already uses that name. Pick another one.</color>" : "Saved as <b>" + clean + "</b>. Every player who wants to see it needs a file with this exact name.", _small);
        EditorGUILayout.EndVertical();

        var a = _avatar;
        bool ok = a != null && a.Ready && clean.Length > 0 && !taken;
        if (a != null)
        {
            EditorGUILayout.BeginVertical(_card);
            GUILayout.Label("3   Checks", _section);
            Row(a.Missing.Count == 0, "Skeleton", a.Missing.Count > 0 ? "missing " + string.Join(", ", a.Missing) : a.MissingNice.Count > 0 ? "good, bends a little less without " + string.Join(", ", a.MissingNice) : "all bones found");
            Row(a.Meshes > 0, "Mesh", a.Meshes == 0 ? "none attached to the skeleton, it would be invisible" : a.Triangles.ToString("N0") + " triangles" + (a.Triangles > 100000 ? ", heavy for VR players" : ""), a.Triangles > 100000);
            Row(true, "Fingers", a.Fingers >= 30 ? "all of them" : a.Fingers == 0 ? "none, hands stay open" : a.Fingers + " of 30 joints", a.Fingers < 30);
            if (a.Missing.Count == 0)
            {
                Row(true, "Size", a.Resize ? "will be made player sized" : "good");
                Row(true, "Position", a.Backwards ? "will be turned around and put on the ground" : Mathf.Abs(a.FeetOffset) > 0.03f ? "will be put on the ground" : "good");
                Row(true, "Pose", a.ArmDrop > 30f ? "arms hang down. A T-pose looks better, elbows may bend oddly" : "good", a.ArmDrop > 30f);
            }
            Row(true, "Materials", a.EmptySlots > 0 ? a.EmptySlots + " empty, will be plain white" : a.OddMaterials.Count > 0 ? a.OddMaterials.Count + " will be converted for the game" : "good", a.EmptySlots > 0);
            if (a.Missing.Count > 0)
            {
                if (a.CanMapSkeleton)
                {
                    if (GUILayout.Button("Find the bones for me")) MapSkeleton();
                    GUILayout.Label("Works for most human shaped models, whatever their bones are called.", _small);
                }
                else GUILayout.Label("Upload the model to mixamo.com, let it add a skeleton, then download it as FBX and use that.", _small);
            }
            EditorGUILayout.EndVertical();
        }

        EditorGUILayout.BeginVertical(_card);
        GUILayout.Label("4   Install into", _section);
        if (_games.Count == 0) EditorGUILayout.HelpBox("No game with Stand Together found. Add the game folder below.", MessageType.Warning);
        foreach (var g in _games)
        {
            EditorGUILayout.BeginHorizontal();
            bool on = !_skipped.Contains(g);
            bool now = EditorGUILayout.ToggleLeft(Path.GetFileName(g), on, GUILayout.MinWidth(160));
            if (now != on) SetSkipped(g, !now);
            int count = 0;
            try { if (Directory.Exists(AvatarsDir(g))) count = Directory.GetFiles(AvatarsDir(g)).Length; } catch { }
            GUILayout.FlexibleSpace();
            GUILayout.Label(count + " avatar" + (count == 1 ? "" : "s"), EditorStyles.miniLabel);
            if (GUILayout.Button("Open", EditorStyles.miniButton, GUILayout.Width(48)))
            {
                Directory.CreateDirectory(AvatarsDir(g));
                EditorUtility.RevealInFinder(AvatarsDir(g));
            }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Search again", EditorStyles.miniButtonLeft)) _games = FindGames();
        if (GUILayout.Button("Add game folder...", EditorStyles.miniButtonRight)) AddGameFolder();
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();

        EditorGUILayout.Space(4);
        string why = _model == null ? "Drop a model first" : a == null ? "Can't read this model" : a.Missing.Count > 0 ? "Skeleton is missing bones" : a.Meshes == 0 ? "No mesh on the skeleton" : clean.Length == 0 || taken ? "Pick a name" : null;
        var old = GUI.backgroundColor;
        GUI.backgroundColor = ok ? Good : new Color(0.5f, 0.5f, 0.5f);
        using (new EditorGUI.DisabledScope(!ok))
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(6);
            if (GUILayout.Button(ok ? "Build and install  \"" + clean + "\"" : why, _bigButton)) Build(clean);
            GUILayout.Space(6);
            EditorGUILayout.EndHorizontal();
        }
        GUI.backgroundColor = old;
        if (!string.IsNullOrEmpty(_status))
        {
            EditorGUILayout.Space(2);
            EditorGUILayout.HelpBox(_status, _statusType);
        }
        if (!string.IsNullOrEmpty(_lastBuild)) GUILayout.Label(_lastBuild, _small);

        EditorGUILayout.BeginVertical(_card);
        _showInstalled = EditorGUILayout.Foldout(_showInstalled, "Installed avatars", true);
        if (_showInstalled)
        {
            var names = new SortedDictionary<string, FileInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (var g in _games)
            {
                try
                {
                    if (!Directory.Exists(AvatarsDir(g))) continue;
                    foreach (var f in Directory.GetFiles(AvatarsDir(g)))
                    {
                        var fi = new FileInfo(f);
                        if (fi.Extension == ".manifest" || fi.Extension == ".txt") continue;
                        if (!names.ContainsKey(fi.Name) || names[fi.Name].LastWriteTime < fi.LastWriteTime) names[fi.Name] = fi;
                    }
                }
                catch { }
            }
            if (names.Count == 0) GUILayout.Label("None yet.", _small);
            foreach (var kv in names)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label("<b>" + kv.Key + "</b>", _rich, GUILayout.MinWidth(120));
                GUILayout.FlexibleSpace();
                GUILayout.Label((kv.Value.Length / 1024f / 1024f).ToString("0.0") + " MB   " + kv.Value.LastWriteTime.ToString("dd MMM HH:mm"), EditorStyles.miniLabel);
                EditorGUILayout.EndHorizontal();
            }
        }
        EditorGUILayout.EndVertical();

        EditorGUILayout.EndScrollView();
    }

    void MapSkeleton()
    {
        bool found = _avatar.MapSkeleton();
        _model = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GetAssetPath(_model));
        Check();
        if (found) SetStatus("Found the skeleton. Ready to build.", MessageType.Info);
        else SetStatus("Couldn't recognise this skeleton. Upload the model to mixamo.com, let it add one, and use the FBX it gives you.", MessageType.Warning);
        GUIUtility.ExitGUI();
    }

    void Build(string name)
    {
        var started = DateTime.Now;
        try
        {
            EditorUtility.DisplayProgressBar("Avatar Maker", "Building the avatar", 0.4f);
            string bundle = _avatar.Build(name);
            if (bundle == null)
            {
                SetStatus("Building failed. Check the Console for the reason.", MessageType.Error);
                return;
            }

            EditorUtility.DisplayProgressBar("Avatar Maker", "Copying into the game", 0.9f);
            int copied = 0;
            var problems = new List<string>();
            foreach (var g in _games)
            {
                if (_skipped.Contains(g)) continue;
                try
                {
                    Directory.CreateDirectory(AvatarsDir(g));
                    File.Copy(bundle, Path.Combine(AvatarsDir(g), name), true);
                    copied++;
                }
                catch (IOException)
                {
                    problems.Add(Path.GetFileName(g) + ": the game has this avatar open. Close the game and press Build and install again.");
                }
                catch (Exception e)
                {
                    problems.Add(Path.GetFileName(g) + ": " + e.Message);
                }
            }
            string msg = "Built \"" + name + "\".";
            if (copied > 0) msg += "\nInstalled into " + copied + " game folder" + (copied == 1 ? "" : "s") + ".\nPick it in the game under Multiplayer > Player > Avatar. The mirror in the Range shows how it looks." + (File.Exists(bundle) && new FileInfo(bundle).Length > 40L * 1024 * 1024 ? "\nIt's a big file. Smaller textures make it easier to share." : "");
            else msg += "\nNot installed anywhere yet. The file is in " + bundle;
            if (problems.Count > 0) msg += "\n\n" + string.Join("\n", problems.ToArray());
            SetStatus(msg, problems.Count > 0 ? MessageType.Warning : MessageType.Info);
            _lastBuild = "Last build: " + name + ", " + (new FileInfo(bundle).Length / 1024f / 1024f).ToString("0.0") + " MB, took " + (DateTime.Now - started).TotalSeconds.ToString("0.0") + " s at " + DateTime.Now.ToString("HH:mm");
        }
        catch (Exception e)
        {
            SetStatus("Something went wrong: " + e.Message, MessageType.Error);
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            AssetDatabase.Refresh();
        }
    }

    void SetStatus(string text, MessageType type)
    {
        _status = text;
        _statusType = type;
        Repaint();
    }
}
