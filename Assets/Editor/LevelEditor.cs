using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using SceneElement = GameDataConfig.SceneElement;
using GeologyElement = GameDataConfig.GeologyElement;

public sealed class LevelEditor : EditorWindow
{
    private const string LegacyLevelFolder = "Assets/Res/Level";
    private const string LevelFolder = "Assets/Resources/Levels";
    private const string EntertainmentLevelFolder = "Assets/Resources/Entertainment/Maps";
    private const string SurvivalConfigFolder = "Assets/Resources/Entertainment/Survival";
    private const string LevelPrefix = "Level_";
    private const string BoardPrefab = "Assets/Res/Prefabs/MainScenes.prefab";
    private const float BaseCellSize = 24f;
    private const float DefaultSidebarWidth = 244f;
    private const float MinSidebarWidth = 192f;
    private const float MinGridPanelWidth = 280f;
    private const float SplitterWidth = 8f;
    private const float MinGridZoom = 0.5f;
    private const float MaxGridZoom = 4f;
    private const float MinElementScale = SceneElementRules.MinScale;
    private const float MaxElementScale = SceneElementRules.MaxScale;
    private const float PaletteCardSize = 52f;
    private const float PaletteCardGap = 5f;
    private const float PaletteCardPadding = 5f;
    private const float PaletteScrollGutter = 30f;
    [SerializeField] private LevelData selectedLevel;
    [SerializeField] private string selectedLevelName;
    [SerializeField] private bool entertainmentMode;
    [SerializeField] private bool survivalConfigExpanded = true;
    private string CurrentLevelFolder => entertainmentMode ? EntertainmentLevelFolder : LevelFolder;
    [SerializeField] private bool gridEditingExpanded = true;
    [SerializeField] private bool levelListExpanded = true;
    [SerializeField] private bool monstersExpanded;
    [SerializeField] private bool chestsExpanded;
    [SerializeField] private bool placingExit;
    private ChestCatalog chestCatalog;
    [SerializeField] private bool sceneElementsExpanded;
    [SerializeField] private bool geologyElementsExpanded;
    [SerializeField] private int selectedElement;

    [SerializeField] private float gridZoom = 1f;
    [Flags]
    private enum PreviewLayers
    {
        None = 0, Grid = 1, Geology = 2, SceneElements = 4, Seams = 8, Chests = 16, Environment = 32,
        All = Grid | Geology | SceneElements | Seams | Chests | Environment
    }
    [SerializeField] private PreviewLayers previewLayers = PreviewLayers.All;
    private bool Shows(PreviewLayers layer) => (previewLayers & layer) != 0;
    private bool PlacementVisible(LevelData.ElementPlacement placement) =>
        Shows(GameDataConfig.IsSeam(placement.ElementId) ? PreviewLayers.Seams :
            placement.IsGeology ? PreviewLayers.Geology : PreviewLayers.SceneElements);

    private void SetPreviewLayers(PreviewLayers layers)
    {
        FinishElementMove();
        FinishGridStroke();
        previewLayers = layers;
        if (!Shows(PreviewLayers.Chests)) selectedChestIndex = -1;
        if (DoorSelected ? !Shows(PreviewLayers.SceneElements) :
            editingPlacementIndex >= 0 && selectedLevel &&
            editingPlacementIndex < selectedLevel.SceneElements.Count &&
            !PlacementVisible(selectedLevel.SceneElements[editingPlacementIndex]))
            editingPlacementIndex = -1;
        Repaint();
    }

    private sealed class PreviewLayersPopup : PopupWindowContent
    {
        private readonly LevelEditor owner;
        internal PreviewLayersPopup(LevelEditor owner) => this.owner = owner;
        public override Vector2 GetWindowSize() => new Vector2(240f, 187f);
        public override void OnGUI(Rect rect)
        {
            if (!owner) { editorWindow.Close(); return; }
            GUILayout.Space(5f);
            Toggle("显示全部", PreviewLayers.All);
            GUILayout.Space(3f);
            Toggle("显示网格（有效格与网格类型）", PreviewLayers.Grid);
            Toggle("背景环境", PreviewLayers.Environment);
            Toggle("显示地质", PreviewLayers.Geology);
            Toggle("显示场景元素", PreviewLayers.SceneElements);
            Toggle("显示缝隙装饰物", PreviewLayers.Seams);
            Toggle("显示宝箱", PreviewLayers.Chests);
        }
        private void Toggle(string label, PreviewLayers layer)
        {
            bool before = (owner.previewLayers & layer) == layer;
            bool after = EditorGUILayout.ToggleLeft(label, before);
            if (before != after)
                owner.SetPreviewLayers(after ? owner.previewLayers | layer : owner.previewLayers & ~layer);
        }
    }
    private enum GridTool { Select, Place, Occupancy }
    private GridTool tool;
    [SerializeField] private bool editingPassages;
    [SerializeField] private int selectedCellBrush = 2;
    private int strokeCellBrush;
    private static readonly string[] CellBrushNames = { "空", "可穿过不可阻挡视野", "不可穿过不阻挡视野", "不可穿过阻挡视野", "间隙-不可穿过不阻挡视野", "间隙-不可穿过阻挡视野", "可穿过阻挡视野" };
    [SerializeField] private float sidebarWidth = DefaultSidebarWidth;
    private readonly List<LevelData> levels = new List<LevelData>();
    private readonly Dictionary<string, string> levelSnapshots = new Dictionary<string, string>();
    private readonly Dictionary<string, string> loadedJson = new Dictionary<string, string>();
    private readonly Dictionary<int, Sprite> elementSprites = new Dictionary<int, Sprite>();
    private Sprite environmentSprite;
    private BackgroundLayoutCatalog environmentCatalog;
    private int backgroundFitHash;
    private bool backgroundFitValid;
    private Rect backgroundFitRect;
    private float environmentWidthRatio = 1f, environmentHeightRatio = 1f;
    private readonly List<int> scenePalette = new List<int>();
    private readonly List<int> geologyPalette = new List<int>();
    private readonly Dictionary<int, SceneElementFootprint> footprints = new Dictionary<int, SceneElementFootprint>();

    [SerializeField] private Vector2 sidebarScroll;
    [SerializeField] private Vector2 levelListScroll;
    private Vector2 detailsScroll;
    private Vector2 gridScroll;
    private Vector2 gridPan;
    private int panControlId;
    private int panButton;
    private bool showShortcuts = true;
    private Vector2 shortcutsScroll;
    private float dragStartX;
    private float dragStartWidth;
    private readonly HashSet<Vector2Int> strokeCells = new HashSet<Vector2Int>();
    private readonly List<Vector2Int> shapeCells = new List<Vector2Int>();
    private readonly HashSet<Vector2Int> highlightedOccupancy = new HashSet<Vector2Int>();
    private LevelData strokeLevel;
    private Vector2Int? lastStrokeCell;
    private int strokeElement;
    private float strokeScale;
    private Vector2Int[] strokeOccupancy;
    private int editingPlacementIndex = -1;
    private int selectedChestIndex = -1;
    private const int SelectedEntrance = -2, SelectedExit = -3;
    private bool DoorSelected => editingPlacementIndex == SelectedEntrance || editingPlacementIndex == SelectedExit;
    private int strokeButton;
    private int strokeControlId;
    private int strokeUndoGroup;
    private GridTool strokeTool;
    private string strokeUndoName;
    private bool strokeChanged;
    private int moveControlId;
    private LevelData moveLevel;
    private Vector2 moveStartPointer;
    private Vector2 moveStartCell;
    private bool seamsExpanded;
    private readonly List<int> seamPalette = new List<int>();
    private bool moveChanged;

    private float GridCellSize => BaseCellSize * gridZoom;
    private float MaxSidebarWidth => Mathf.Max(MinSidebarWidth,
        (position.width - MinGridPanelWidth - SplitterWidth - 24f) * 0.5f);

    [MenuItem("Tools/关卡编辑器")]
    private static void Open()
    {
        var window = GetWindow<LevelEditor>("关卡编辑器");
        window.minSize = new Vector2(696, 300);
        window.tool = GridTool.Select;
    }

    [Serializable]
    private class LevelDraft
    {
        public string name, json, baseline;
    }
    [SerializeField] private List<LevelDraft> drafts = new List<LevelDraft>();

    private void OnEnable()
    {
        tool = GridTool.Select;
        wantsMouseMove = true;
        chestCatalog = Resources.Load<ChestCatalog>("ChestCatalog");
        ReloadSceneElements();
        ReloadLevels();
        foreach (var draft in drafts)
        {
            var old = levels.Find(item => item.name == draft.name);
            if (old) { levels.Remove(old); DestroyImmediate(old); }
            var restored = LevelData.FromJson(draft.json, draft.name);
            levels.Add(restored);
            if (draft.baseline != null) levelSnapshots[draft.name] = draft.baseline;
            else levelSnapshots.Remove(draft.name);
        }
        drafts.Clear();
        selectedLevel = levels.Find(item => item.name == selectedLevelName);
        RefreshUnsavedState();
        Undo.undoRedoPerformed += OnUndoRedo;
    }

    private void OnDisable()
    {
        EditorApplication.delayCall -= SaveSelectedLevel;
        FinishElementMove();
        FinishGridStroke();
        drafts.Clear();
        foreach (var level in levels)
            if (IsLevelDirty(level))
            {
                levelSnapshots.TryGetValue(level.name, out string baseline);
                drafts.Add(new LevelDraft { name = level.name, json = JsonUtility.ToJson(level, true), baseline = baseline });
            }
        Undo.undoRedoPerformed -= OnUndoRedo;
        foreach (var level in levels)
            DestroyImmediate(level);
        levels.Clear();
        levelSnapshots.Clear();
        loadedJson.Clear();
        selectedLevel = null;
    }

    private void OnLostFocus()
    {
        FinishElementMove();
        FinishGridStroke();
        EndGridPan();
    }

    private void OnUndoRedo()
    {
        selectedChestIndex = -1;
        editingPlacementIndex = -1;
        if (tool == GridTool.Place) tool = GridTool.Select;
        foreach (var level in levels)
            if (levelSnapshots.TryGetValue(level.name, out string snapshot) &&
                snapshot != JsonUtility.ToJson(level, true))
                StageLevel(level);
        RefreshUnsavedState();
        Repaint();
    }

    private void OnProjectChange()
    {
        chestCatalog = Resources.Load<ChestCatalog>("ChestCatalog");
        ReloadSceneElements();
        ReloadLevels();
        Repaint();
    }

    private void ReloadSceneElements()
    {
        environmentCatalog = Resources.Load<BackgroundLayoutCatalog>("BackgroundLayoutCatalog");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BoardPrefab);
        var board = prefab ? prefab.GetComponentInChildren<DigAdventureGameBoard>(true) : null;
        environmentSprite = null;
        if (board)
        {
            var settings = new SerializedObject(board);
            environmentSprite = settings.FindProperty("fightBackground").objectReferenceValue as Sprite;
            environmentWidthRatio = Mathf.Clamp(settings.FindProperty("mapWidthRatio").floatValue, 0.01f, 1f);
            environmentHeightRatio = Mathf.Clamp(settings.FindProperty("mapHeightRatio").floatValue, 0.01f, 1f);
        }
        elementSprites.Clear();
        scenePalette.Clear();
        geologyPalette.Clear();
        LoadElementSprites(elementSprites, scenePalette, geologyPalette);
        var rules = SceneElementRules.Shared;
        if (rules) scenePalette.RemoveAll(id => !GameDataConfig.IsDoor(id) &&
            !rules.ShowInLevelEditor((SceneElement)id));
        // 多个旧树木编号可能指向同一张图，面板只显示第一个可用的树木。
        // 编号到图片的完整映射仍保留，已有的关卡不需要迁移。
        var treeSprites = new HashSet<Sprite>();
        scenePalette.RemoveAll(id => GameDataConfig.IsTree(id) && !treeSprites.Add(elementSprites[id]));
        seamPalette.Clear();
        foreach (int id in elementSprites.Keys) if (GameDataConfig.IsSeam(id)) seamPalette.Add(id);
        seamPalette.Sort();
        scenePalette.Sort();
        geologyPalette.Sort();
        footprints.Clear();
    }

    private void DrawBackgroundSettings()
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("场景背景", EditorStyles.boldLabel);
        if (!environmentCatalog) environmentCatalog = Resources.Load<BackgroundLayoutCatalog>("BackgroundLayoutCatalog");
        var entry = environmentCatalog ? environmentCatalog.FindByKey(selectedLevel.BackgroundKey) : null;
        Sprite chosen = (Sprite)EditorGUILayout.ObjectField("背景图片", entry != null ? entry.sprite : environmentSprite, typeof(Sprite), false);
        if (chosen && (entry == null ? chosen != environmentSprite : chosen != entry.sprite))
        {
            if (!environmentCatalog)
            {
                environmentCatalog = CreateInstance<BackgroundLayoutCatalog>();
                AssetDatabase.CreateAsset(environmentCatalog, "Assets/Resources/BackgroundLayoutCatalog.asset");
            }
            Undo.RecordObject(environmentCatalog, "添加场景背景");
            var item = environmentCatalog.GetOrCreate(chosen);
            item.key = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(chosen)) + ":" + chosen.name;
            Undo.RecordObject(selectedLevel, "选择场景背景");
            selectedLevel.SetBackgroundKey(item.key);
            EditorUtility.SetDirty(environmentCatalog);
            AssetDatabase.SaveAssets();
            StageLevel(selectedLevel);
            entry = item;
        }
        if (chosen && GUILayout.Button("绘制背景空白区域"))
        {
            if (!environmentCatalog)
            {
                environmentCatalog = CreateInstance<BackgroundLayoutCatalog>();
                AssetDatabase.CreateAsset(environmentCatalog, "Assets/Resources/BackgroundLayoutCatalog.asset");
            }
            var item = environmentCatalog.GetOrCreate(chosen);
            item.key = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(chosen)) + ":" + chosen.name;
            Undo.RecordObject(selectedLevel, "选择场景背景");
            selectedLevel.SetBackgroundKey(item.key);
            EditorUtility.SetDirty(environmentCatalog);
            AssetDatabase.SaveAssets();
            StageLevel(selectedLevel);
            BackgroundOutlineEditor.Open(environmentCatalog, chosen, selectedLevel.Width, selectedLevel.Height);
        }
        if (entry != null && entry.outline.Count < 3)
            EditorGUILayout.HelpBox("请绘制至少三个点，形成可放置网格的区域。", MessageType.Info);
        if (entry == null && chosen && environmentCatalog && environmentCatalog.Find(chosen) != null &&
            GUILayout.Button("使用此背景的已有区域"))
        {
            var item = environmentCatalog.Find(chosen);
            Undo.RecordObject(selectedLevel, "选择场景背景");
            selectedLevel.SetBackgroundKey(item.key);
            StageLevel(selectedLevel);
        }
        if (!string.IsNullOrEmpty(selectedLevel.BackgroundKey) && GUILayout.Button("恢复默认背景布局"))
        {
            Undo.RecordObject(selectedLevel, "恢复默认背景布局");
            selectedLevel.SetBackgroundKey("");
            StageLevel(selectedLevel);
        }
    }

    private Vector2Int[] CalculateOccupancy(int element, float scale)
    {
        if (!elementSprites.TryGetValue(element, out Sprite sprite) || GameDataConfig.IsGeology(element))
            return null;

        if (!footprints.ContainsKey(element))
            LoadAtlasFootprints(sprite);

        if (!footprints.TryGetValue(element, out SceneElementFootprint footprint))
            return null;

        Rect source = sprite.textureRect;
        return footprint.GetOccupiedCells(scale, source.width / source.height);
    }

    private void LoadAtlasFootprints(Sprite sprite)
    {
        string path = AssetDatabase.GetAssetPath(sprite);
        var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!ImageConversion.LoadImage(image, File.ReadAllBytes(path)))
                return;

            Color32[] pixels = image.GetPixels32();
            Texture2D imported = sprite.texture;
            float sourceScaleX = (float)image.width / imported.width;
            float sourceScaleY = (float)image.height / imported.height;
            foreach (int element in elementSprites.Keys)
            {
                Sprite candidate = elementSprites[element];
                if (GameDataConfig.IsGeology(element) || candidate.texture != imported)
                    continue;

                Rect rect = candidate.textureRect;
                int left = Mathf.RoundToInt(rect.xMin * sourceScaleX);
                int right = Mathf.RoundToInt(rect.xMax * sourceScaleX);
                int top = Mathf.RoundToInt(rect.yMax * sourceScaleY);
                int bottom = Mathf.RoundToInt(rect.yMin * sourceScaleY);
                int width = right - left;
                int height = top - bottom;
                var alpha = new byte[width * height];
                for (int y = 0; y < height; y++)
                {
                    int row = (top - 1 - y) * image.width + left;
                    for (int x = 0; x < width; x++)
                        alpha[y * width + x] = pixels[row + x].a;
                }

                footprints[element] = new SceneElementFootprint(alpha, width, height);
            }
        }
        finally
        {
            DestroyImmediate(image);
        }
    }

    internal static void LoadElementSprites(Dictionary<int, Sprite> sprites, List<int> scenes = null, List<int> geology = null)
    {
        // 编辑器和战斗共用预制体中的编号表，兼容已保存的树木、地形和门编号。
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BoardPrefab);
        var board = prefab ? prefab.GetComponentInChildren<DigAdventureGameBoard>(true) : null;
        if (!board || board.ElementSprites == null) return;
        if (board.SeamDetails != null)
            for (int i = 0; i < board.SeamDetails.Count; i++)
                if (board.SeamDetails[i]) sprites[GameDataConfig.SeamStart + i] = board.SeamDetails[i];
        for (int id = 1; id < board.ElementSprites.Count; id++)
        {
            var sprite = board.ElementSprites[id];
            if (!sprite) continue;
            sprites[id] = sprite;
            var palette = GameDataConfig.IsGeology(id) && !GameDataConfig.IsDoor(id) ? geology : scenes;
            if (palette != geology || (id - (int)GeologyElement.GrassTile1) % 4 == 0)
                palette?.Add(id);
        }
    }

    private void ReloadLevels()
    {
        dirtyCache.Clear();
        var previous = new Dictionary<string, LevelData>();
        foreach (var level in levels)
            previous.Add(level.name, level);
        levels.Clear();
        if (Directory.Exists(CurrentLevelFolder))
            foreach (string path in Directory.GetFiles(CurrentLevelFolder, LevelPrefix + "*.json"))
            {
                string name = Path.GetFileNameWithoutExtension(path);
                try
                {
                    string json = File.ReadAllText(path);
                    if (previous.TryGetValue(name, out var existing) &&
                        (IsLevelDirty(existing) || (loadedJson.TryGetValue(name, out string snapshot) && snapshot == json)))
                    {
                        levels.Add(existing);
                        previous.Remove(name);
                        var catalog = Resources.Load<ChestCatalog>("ChestCatalog");
                        if (catalog && existing.GenerateMissingChestContents(catalog)) StageLevel(existing);
                    }
                    else
                    {
                        var loaded = LevelData.FromJson(json, name);
                        BakeMissingOccupancy(loaded);
                        levels.Add(loaded);
                        loadedJson[name] = json;
                        levelSnapshots[name] = JsonUtility.ToJson(loaded, true);
                        var catalog = Resources.Load<ChestCatalog>("ChestCatalog");
                        if (catalog && loaded.GenerateMissingChestContents(catalog)) StageLevel(loaded);
                    }
                }
                catch (Exception exception) when (exception is IOException || exception is ArgumentException ||
                                                   exception is UnauthorizedAccessException)
                {
                    Debug.LogError($"无法读取关卡 {path}：{exception.Message}");
                }
            }

        if (!entertainmentMode && AssetDatabase.IsValidFolder(LegacyLevelFolder))
        {
            foreach (string guid in AssetDatabase.FindAssets("t:LevelData", new[] { LegacyLevelFolder }))
            {
                var level = AssetDatabase.LoadAssetAtPath<LevelData>(AssetDatabase.GUIDToAssetPath(guid));
                if (level == null || File.Exists(GetLevelPath(level.name))) continue;
                if (!loadedJson.ContainsKey(level.name) && previous.TryGetValue(level.name, out var existing))
                {
                    levels.Add(existing);
                    previous.Remove(level.name);
                    continue;
                }

                var copy = Instantiate(level);
                copy.name = level.name;
                BakeMissingOccupancy(copy);
                levels.Add(copy);
                loadedJson.Remove(copy.name);
                levelSnapshots[copy.name] = JsonUtility.ToJson(copy, true);
            }
        }

        foreach (var level in previous.Values)
        {
            if (IsLevelDirty(level)) { levels.Add(level); continue; }
            if (!levels.Exists(current => current.name == level.name))
            {
                levelSnapshots.Remove(level.name);
                loadedJson.Remove(level.name);
            }
            DestroyImmediate(level);
        }
        levels.Sort((a, b) => EditorUtility.NaturalCompare(a.name, b.name));
        if (!levels.Contains(selectedLevel))
            SelectLevel(levels.Find(level => level.name == selectedLevelName));
    }

    private void SwitchLevelMode(bool entertainment)
    {
        if (entertainment == entertainmentMode) return;
        if (hasUnsavedChanges) SaveChanges();
        if (hasUnsavedChanges) return;
        FinishElementMove();
        FinishGridStroke();
        foreach (var level in levels) DestroyImmediate(level);
        levels.Clear();
        levelSnapshots.Clear();
        loadedJson.Clear();
        dirtyCache.Clear();
        selectedLevel = null;
        selectedLevelName = null;
        entertainmentMode = entertainment;
        ReloadLevels();
        RefreshUnsavedState();
        Repaint();
    }

    private void BakeMissingOccupancy(LevelData level)
    {
        for (int i = 0; i < level.SceneElements.Count; i++)
        {
            var placement = level.SceneElements[i];
            if (placement.Element == SceneElement.None || placement.HasBakedOccupancy)
                continue;

            Vector2Int[] cells = CalculateOccupancy(placement.ElementId, placement.Scale);
            if (cells != null)
                level.SetSceneElementTransform(i, placement.Scale, cells);
        }
    }

    private string GetLevelPath(string name) => $"{CurrentLevelFolder}/{name}.json";

    private readonly Dictionary<LevelData, bool> dirtyCache = new Dictionary<LevelData, bool>();
    private bool IsLevelDirty(LevelData level)
    {
        if (!dirtyCache.TryGetValue(level, out bool dirty))
        {
            dirty = !levelSnapshots.TryGetValue(level.name, out string saved) || saved != JsonUtility.ToJson(level, true);
            dirtyCache[level] = dirty;
        }
        return dirty;
    }

    private void RefreshUnsavedState()
    {
        dirtyCache.Clear();
        hasUnsavedChanges = levels.Exists(IsLevelDirty);
        saveChangesMessage = "关卡有未保存的修改，是否保存所有修改？";
    }

    private bool StageLevel(LevelData level)
    {
        EditorUtility.SetDirty(level);
        RefreshUnsavedState();
        Repaint();
        return true;
    }

    public override void SaveChanges()
    {
        FinishElementMove();
        FinishGridStroke();
        foreach (var level in levels)
            if (IsLevelDirty(level) && !WriteLevel(level)) return;
        RefreshUnsavedState();
        if (!hasUnsavedChanges) base.SaveChanges();
    }

    private bool WriteLevel(LevelData level)
    {
        var catalog = Resources.Load<ChestCatalog>("ChestCatalog");
        if (catalog) level.GenerateMissingChestContents(catalog);
        string path = GetLevelPath(level.name);
        string json = JsonUtility.ToJson(level, true);
        try
        {
            EnsureFolder(CurrentLevelFolder);
            File.WriteAllText(path, json);
            if (entertainmentMode)
            {
                EnsureFolder(SurvivalConfigFolder);
                string configPath = $"{SurvivalConfigFolder}/{level.name}.asset";
                if (!AssetDatabase.LoadAssetAtPath<SurvivalChallengeConfig>(configPath))
                {
                    var first = AssetDatabase.LoadAssetAtPath<SurvivalChallengeConfig>(
                        $"{SurvivalConfigFolder}/Level_1.asset");
                    var config = first ? Instantiate(first) : CreateInstance<SurvivalChallengeConfig>();
                    config.name = level.name;
                    AssetDatabase.CreateAsset(config, configPath);
                }
            }
            levelSnapshots[level.name] = json;
            loadedJson[level.name] = json;
            AssetDatabase.ImportAsset(path);
            return true;
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
        {
            Debug.LogError($"无法保存关卡 {path}：{exception.Message}");
            ShowNotification(new GUIContent("关卡 JSON 保存失败，请查看 Console。"));
            return false;
        }
    }

    private void SelectLevel(LevelData level)
    {
        FinishGridStroke();
        FinishElementMove();
        selectedChestIndex = -1;
        tool = GridTool.Select;
        selectedLevel = level;
        selectedLevelName = level ? level.name : null;
        gridScroll = Vector2.zero;
        gridPan = Vector2.zero;
        detailsScroll = Vector2.zero;
        editingPlacementIndex = -1;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        int separator = path.LastIndexOf('/');
        string parent = path.Substring(0, separator);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(separator + 1));
    }

    private void CreateLevel()
    {
        long nextNumber = 1;
        foreach (var existing in levels)
        {
            string name = existing.name;
            if (name.StartsWith(LevelPrefix, StringComparison.Ordinal) &&
                int.TryParse(name.Substring(LevelPrefix.Length), out int number))
            {
                nextNumber = Math.Max(nextNumber, (long)number + 1);
            }
        }

        while (File.Exists(GetLevelPath($"{LevelPrefix}{nextNumber}")))
            nextNumber++;

        var level = CreateInstance<LevelData>();
        level.SetDoorScale(false, SceneElementRules.DefaultScale((int)level.EntranceDoor));
        level.SetDoorScale(true, SceneElementRules.DefaultScale((int)level.ExitDoor));
        level.name = $"{LevelPrefix}{nextNumber}";
        if (!StageLevel(level))
        {
            DestroyImmediate(level);
            return;
        }
        levels.Add(level);
        RefreshUnsavedState();
        SelectLevel(level);
        sidebarScroll = Vector2.zero;
        levelListScroll.y = float.MaxValue;
    }

    private void DeleteSelectedLevel()
    {
        if (!selectedLevel) return;
        FinishGridStroke();
        FinishElementMove();
        var level = selectedLevel;
        string name = level.name;
        var paths = new List<string>();
        string jsonPath = GetLevelPath(name);
        if (File.Exists(jsonPath)) paths.Add(jsonPath);
        if (entertainmentMode)
        {
            string configPath = $"{SurvivalConfigFolder}/{name}.asset";
            if (File.Exists(configPath)) paths.Add(configPath);
        }
        if (!entertainmentMode && AssetDatabase.IsValidFolder(LegacyLevelFolder))
            foreach (string guid in AssetDatabase.FindAssets("t:LevelData", new[] { LegacyLevelFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var legacy = AssetDatabase.LoadAssetAtPath<LevelData>(path);
                if (legacy && legacy.name == name) paths.Add(path);
            }

        string message = paths.Count == 0
            ? $"删除未保存的关卡 {name}？此关卡的草稿将被丢弃。"
            : $"删除关卡 {name}？确认后立即将对应关卡文件移入回收站，无需再点击保存。\n未保存的修改也会丢弃，其他关卡不会重新编号。";
        if (!EditorUtility.DisplayDialog("删除关卡", message, "删除", "取消")) return;

        foreach (string path in paths)
            if (!AssetDatabase.MoveAssetToTrash(path))
            {
                Debug.LogError($"无法将关卡文件移入回收站：{path}");
                ShowNotification(new GUIContent("删除未完成，请查看 Console。"));
                return;
            }

        int index = levels.IndexOf(level);
        levels.Remove(level);
        levelSnapshots.Remove(name);
        loadedJson.Remove(name);
        dirtyCache.Remove(level);
        drafts.RemoveAll(draft => draft.name == name);
        Undo.ClearUndo(level);
        SelectLevel(levels.Count > 0 ? levels[Mathf.Clamp(index, 0, levels.Count - 1)] : null);
        DestroyImmediate(level);
        RefreshUnsavedState();
        Repaint();
    }

    private void SaveSelectedLevel()
    {
        if (!this || !selectedLevel) return;
        FinishGridStroke();
        FinishElementMove();
        if (WriteLevel(selectedLevel))
            ShowNotification(new GUIContent("当前关卡已保存"));
        RefreshUnsavedState();
        Repaint();
    }

    private void HandleKeyboardShortcuts()
    {
        Event current = Event.current;
        if (current.type != EventType.KeyDown || !(current.control || current.command) || current.alt) return;
        if (current.keyCode == KeyCode.S && !current.shift)
        {
            current.Use();
            GUI.FocusControl(null);
            // 等待本次 GUI 提交正在输入的字段后，再保存当前关卡。
            EditorApplication.delayCall -= SaveSelectedLevel;
            EditorApplication.delayCall += SaveSelectedLevel;
            return;
        }
        // 输入框使用 Unity 自身的文本撤销，地图操作使用关卡的 Undo 记录。
        if (EditorGUIUtility.editingTextField) return;
        bool undo = current.keyCode == KeyCode.Z && !current.shift;
        bool redo = current.keyCode == KeyCode.Y ||
            (current.keyCode == KeyCode.Z && current.shift);
        if (!undo && !redo) return;
        current.Use();
        FinishElementMove();
        FinishGridStroke();
        EndGridPan();
        Undo.FlushUndoRecordObjects();
        if (undo) Undo.PerformUndo();
        else Undo.PerformRedo();
        Repaint();
    }

    private void OnGUI()
    {
        HandleKeyboardShortcuts();
        if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
        {
            FinishGridStroke();
            FinishElementMove();
            EndGridPan();
            tool = GridTool.Select;
            Event.current.Use();
            Repaint();
        }
        int splitterControlId = GUIUtility.GetControlID(FocusType.Passive);
        int gridControlId = GUIUtility.GetControlID(FocusType.Passive);
        if (moveControlId != 0 && (GUIUtility.hotControl != moveControlId || moveLevel != selectedLevel))
            FinishElementMove();
        if (strokeControlId != 0 && (GUIUtility.hotControl != strokeControlId || strokeLevel != selectedLevel))
            FinishGridStroke();

        using (new EditorGUILayout.HorizontalScope())
        {
            float currentSidebarWidth = Mathf.Clamp(sidebarWidth, MinSidebarWidth, MaxSidebarWidth);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.Width(currentSidebarWidth), GUILayout.ExpandHeight(true)))
            using (var sidebarView = new EditorGUILayout.ScrollViewScope(sidebarScroll, false, true,
                GUILayout.ExpandHeight(true), GUILayout.ExpandWidth(true)))
            {
                sidebarScroll = sidebarView.scrollPosition;
                int selectedType = EditorGUILayout.Popup("关卡类型", entertainmentMode ? 1 : 0,
                    new[] { "普通关卡", "娱乐关卡 / 生存挑战" });
                bool selectedMode = selectedType == 1;
                if (selectedMode != entertainmentMode)
                {
                    SwitchLevelMode(selectedMode);
                    GUIUtility.ExitGUI();
                }
                bool expanded = EditorGUILayout.Foldout(levelListExpanded, "关卡列表", true);
                if (expanded != levelListExpanded)
                {
                    levelListExpanded = expanded;
                    GUIUtility.ExitGUI();
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(!selectedLevel || !IsLevelDirty(selectedLevel)))
                        if (GUILayout.Button("保存当前关卡"))
                            SaveSelectedLevel();
                    using (new EditorGUI.DisabledScope(!hasUnsavedChanges))
                        if (GUILayout.Button("保存全部")) SaveChanges();
                }
                if (levelListExpanded)
                {
                if (GUILayout.Button("新建关卡"))
                {
                    CreateLevel();
                    GUIUtility.ExitGUI();
                }

                using (new EditorGUI.DisabledScope(!selectedLevel))
                    if (GUILayout.Button("删除当前关卡"))
                    {
                        DeleteSelectedLevel();
                        GUIUtility.ExitGUI();
                    }

                float listHeight = Mathf.Clamp(levels.Count * (EditorGUIUtility.singleLineHeight + 6f) + 8f,
                    60f, Mathf.Clamp(position.height * 0.25f, 100f, 240f));
                using (var listView = new EditorGUILayout.ScrollViewScope(levelListScroll,
                    false, false, GUILayout.Height(listHeight), GUILayout.ExpandHeight(false)))
                {
                    levelListScroll = listView.scrollPosition;
                    if (levels.Count == 0) EditorGUILayout.LabelField("暂无关卡，请点击新建关卡。", EditorStyles.miniLabel);
                    foreach (LevelData level in levels)
                    {
                        bool isSelected = level == selectedLevel;
                        if (GUILayout.Toggle(isSelected, level.name + (IsLevelDirty(level) ? " *" : ""), "Button") && !isSelected)
                        {
                            SelectLevel(level);
                            GUIUtility.ExitGUI();
                        }
                    }
                }

                }

                if (selectedLevel != null)
                {
                    if (entertainmentMode)
                    {
                        survivalConfigExpanded = EditorGUILayout.Foldout(survivalConfigExpanded,
                            "生存挑战", true);
                        if (survivalConfigExpanded)
                        {
                            var config = AssetDatabase.LoadAssetAtPath<SurvivalChallengeConfig>(
                                $"{SurvivalConfigFolder}/{selectedLevel.name}.asset");
                            if (!config) EditorGUILayout.HelpBox("保存关卡后自动生成玩法参数。", MessageType.Info);
                            else
                            {
                                var data = new SerializedObject(config);
                                string[] fields = { "durationSeconds", "preparationSeconds",
                                    "monsterIntervalSeconds", "monsterTypes", "startingItems", "dropItems",
                                    "itemIntervalSeconds", "itemLifetimeSeconds", "coinIntervalSeconds",
                                    "minCoins", "maxCoins" };
                                string[] labels = { "生存时间（秒）", "准备时间（秒）", "怪物生成间隔（秒）",
                                    "怪物类型", "初始临时道具", "随机掉落道具", "道具生成间隔（秒）",
                                    "道具持续时间（秒）", "金币生成间隔（秒）", "金币最少数量", "金币最多数量" };
                                for (int i = 0; i < fields.Length; i++)
                                    EditorGUILayout.PropertyField(data.FindProperty(fields[i]), new GUIContent(labels[i]), true);
                                if (data.ApplyModifiedProperties()) AssetDatabase.SaveAssets();
                            }
                        }
                    }
                    DrawBackgroundSettings();
                    EditorGUILayout.Space();
                    using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                        DrawGridEditing();
                    if (!entertainmentMode)
                    {
                    monstersExpanded = EditorGUILayout.Foldout(monstersExpanded, "怪物", true);
                    if (monstersExpanded)
                    {
                        using (var data = new SerializedObject(selectedLevel))
                        {
                            EditorGUILayout.PropertyField(data.FindProperty("slimeCount"), new GUIContent("史莱姆数量"));
                            EditorGUILayout.PropertyField(data.FindProperty("wolfCount"), new GUIContent("狼数量"));
                            EditorGUILayout.PropertyField(data.FindProperty("boarCount"), new GUIContent("野猪数量"));
                            if (data.ApplyModifiedProperties()) StageLevel(selectedLevel);
                        }
                    }
                    chestsExpanded = EditorGUILayout.Foldout(chestsExpanded, "宝箱", true);
                    if (chestsExpanded) DrawChestCounts();
                    }
                }

                DrawElementPalette("场景元素", scenePalette, ref sceneElementsExpanded, currentSidebarWidth);
                DrawElementPalette("缝隙装饰物", seamPalette, ref seamsExpanded, currentSidebarWidth);
                DrawElementPalette("地质元素", geologyPalette, ref geologyElementsExpanded, currentSidebarWidth);
            }

            DrawSidebarSplitter(currentSidebarWidth, splitterControlId);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true)))
            {
                if (selectedLevel == null)
                {
                    EditorGUILayout.HelpBox(levels.Count == 0 ? "请先新建关卡。" : "请从左侧选择关卡。", MessageType.Info);
                }
                else
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        string previewLabel = tool switch
                        {
                            GridTool.Occupancy => editingPassages ? "格间通行编辑" : "网格类型编辑",
                            GridTool.Place => "放置元素",
                            _ => "选择元素"
                        };
                        EditorGUILayout.LabelField(previewLabel, EditorStyles.boldLabel, GUILayout.ExpandWidth(false));
                        if (GUILayout.Button("选择", GUILayout.Width(48)))
                        {
                            FinishGridStroke();
                            tool = GridTool.Select;
                        }
                        GUILayout.FlexibleSpace();
                        Rect layersButton = GUILayoutUtility.GetRect(
                            new GUIContent("显示选项"), EditorStyles.toolbarDropDown, GUILayout.Width(100f));
                        if (GUI.Button(layersButton, "显示选项", EditorStyles.toolbarDropDown))
                            PopupWindow.Show(layersButton, new PreviewLayersPopup(this));
                    }
                    Rect viewport = GUILayoutUtility.GetRect(0, 0, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
                    DrawGrid(viewport, selectedLevel.Width, selectedLevel.Height, gridControlId);
                }
            }


        }
    }

    private void DrawSidebarSplitter(float currentSidebarWidth, int controlId)
    {
        Rect handle = GUILayoutUtility.GetRect(SplitterWidth, 0f, GUILayout.Width(SplitterWidth), GUILayout.ExpandHeight(true));
        EditorGUIUtility.AddCursorRect(handle, MouseCursor.ResizeHorizontal, controlId);
        Event current = Event.current;
        bool dragging = GUIUtility.hotControl == controlId;

        switch (current.GetTypeForControl(controlId))
        {
            case EventType.MouseDown when current.button == 0 && handle.Contains(current.mousePosition):
                GUIUtility.hotControl = controlId;
                dragStartX = current.mousePosition.x;
                dragStartWidth = currentSidebarWidth;
                current.Use();
                Repaint();
                break;

            case EventType.MouseDrag when dragging:
                sidebarWidth = Mathf.Clamp(dragStartWidth + current.mousePosition.x - dragStartX,
                    MinSidebarWidth, MaxSidebarWidth);
                current.Use();
                Repaint();
                break;

            case EventType.MouseUp when dragging && current.button == 0:
                GUIUtility.hotControl = 0;
                current.Use();
                Repaint();
                break;

            case EventType.Repaint:
                bool hovered = handle.Contains(current.mousePosition);
                Color color = dragging || hovered ? new Color32(80, 150, 205, 255) : new Color32(115, 115, 115, 255);
                EditorGUI.DrawRect(new Rect(handle.center.x - 1f, handle.center.y - 14f, 2f, 28f), color);
                break;
        }
    }

    private void DrawElementPalette(string label, List<int> palette, ref bool expanded,
        float currentSidebarWidth)
    {
        bool isOpen = EditorGUILayout.Foldout(expanded, label, true);
        if (isOpen != expanded)
        {
            expanded = isOpen;
            GUIUtility.ExitGUI();
        }

        if (!expanded)
            return;

        if (palette == seamPalette && selectedLevel)
        {
            EditorGUILayout.LabelField("装饰物数量范围");
            EditorGUI.BeginChangeCheck();
            int minimum = EditorGUILayout.DelayedIntField("最少", selectedLevel.SeamMinimum);
            int maximum = EditorGUILayout.DelayedIntField("最多", selectedLevel.SeamMaximum);
            bool changed = EditorGUI.EndChangeCheck();
            if (changed || GUILayout.Button("更新自动缝隙装饰"))
            {
                Undo.RegisterCompleteObjectUndo(selectedLevel, "更新缝隙装饰");
                selectedLevel.SetSeamRange(minimum, maximum);
                StageLevel(selectedLevel);
                Repaint();
            }
            EditorGUILayout.HelpBox("每条公共边按范围随机生成，默认缩放 0.3。手动放置或调整的装饰保留。", MessageType.None);
        }
        if (palette == scenePalette && GameDataConfig.IsDoor(selectedElement))
            placingExit = GUILayout.Toolbar(placingExit ? 1 : 0, new[] { "放置入口", "放置出口" }) == 1;

        if (palette == scenePalette && selectedLevel && DoorSelected)
        {
            bool isExit = editingPlacementIndex == SelectedExit;
            float value = selectedLevel.DoorScale(isExit);
            float next = EditorGUILayout.Slider(isExit ? "出口缩放" : "入口缩放", value, MinElementScale, MaxElementScale);
            float initial = SceneElementRules.DefaultScale((int)(isExit ? selectedLevel.ExitDoor : selectedLevel.EntranceDoor));
            if (GUILayout.Button($"恢复默认缩放（{initial:0.##}）")) next = initial;
            if (!Mathf.Approximately(next, value)) SaveDoorScale(isExit, next);
        }

        if (palette == scenePalette && selectedLevel != null &&
            selectedElement != (int)SceneElement.None && !GameDataConfig.IsGeology(selectedElement))
        {
            DrawSceneElementTransform();
        }

        if (palette.Count == 0)
        {
            EditorGUILayout.HelpBox($"{label}图集中没有可用的 Sprite。", MessageType.Warning);
            return;
        }

        float stride = PaletteCardSize + PaletteCardGap;
        int columns = Mathf.Max(1, Mathf.FloorToInt((currentSidebarWidth - PaletteScrollGutter + PaletteCardGap) / stride));
        int rows = Mathf.CeilToInt((float)palette.Count / columns);
        int cardsPerRow = Mathf.Min(columns, palette.Count);
        float contentWidth = cardsPerRow * stride - PaletteCardGap;
        float contentHeight = rows * stride - PaletteCardGap;

        using (new EditorGUILayout.VerticalScope())
        {
            Rect content = GUILayoutUtility.GetRect(contentWidth, contentHeight, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(false));
            for (int index = 0; index < palette.Count; index++)
            {
                var card = new Rect(content.x + index % columns * stride, content.y + index / columns * stride,
                    PaletteCardSize, PaletteCardSize);
                DrawPaletteCard(card, palette[index]);
            }
        }
    }

    private void DrawPaletteCard(Rect card, int element)
    {
        var tooltip = new GUIContent("", ObjectNames.NicifyVariableName(GameDataConfig.GetElementName(element)));
        if (GUI.Button(card, tooltip, GUIStyle.none))
        {
            selectedElement = element;
            tool = GridTool.Place;
            editingPlacementIndex = -1;
            Repaint();
        }

        if (Event.current.type != EventType.Repaint)
            return;

        bool selected = tool == GridTool.Place && selectedElement == element;
        Color border = selected ? new Color32(102, 173, 228, 255) : new Color32(96, 99, 104, 255);
        Color fill = selected ? new Color32(51, 76, 98, 255) : new Color32(46, 48, 51, 255);
        float borderWidth = selected ? 2f : 1f;
        EditorGUI.DrawRect(card, border);
        EditorGUI.DrawRect(new Rect(card.x + borderWidth, card.y + borderWidth,
            card.width - 2f * borderWidth, card.height - 2f * borderWidth), fill);

        var image = new Rect(card.x + PaletteCardPadding, card.y + PaletteCardPadding,
            card.width - 2f * PaletteCardPadding, card.height - 2f * PaletteCardPadding);
        DrawElementSprite(image, element);
    }

    private void DrawElementSprite(Rect target, int element)
    {
        if (Event.current.type != EventType.Repaint || !elementSprites.TryGetValue(element, out Sprite sprite))
            return;

        DrawSpritePreview(target, sprite);
    }

    internal static void DrawSpritePreview(Rect target, Sprite sprite)
    {
        Texture2D texture = sprite.texture;
        Rect source = sprite.textureRect;
        float scale = Mathf.Min(target.width / source.width, target.height / source.height);
        Vector2 size = source.size * scale;
        Rect destination = new Rect(target.center - size * 0.5f, size);
        var uv = new Rect(source.x / texture.width, source.y / texture.height,
            source.width / texture.width, source.height / texture.height);
        GUI.DrawTextureWithTexCoords(destination, texture, uv);
    }

    private void DrawChestCounts()
    {
        using (var data = new SerializedObject(selectedLevel))
        using (new EditorGUI.IndentLevelScope())
        {
            var counts = data.FindProperty("chestCounts");
            var names = DesignInfoEditor.QualityNames;
            if (counts.arraySize < names.Length) counts.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                var count = counts.GetArrayElementAtIndex(i);
                count.intValue = Mathf.Max(0, EditorGUILayout.DelayedIntField(names[i] + "宝箱数量", count.intValue));
            }
            if (data.ApplyModifiedProperties()) StageLevel(selectedLevel);

            if (GUILayout.Button("生成"))
                GenerateChests();
            EditorGUILayout.LabelField($"已生成 {selectedLevel.ChestPlacements.Count} 个宝箱");
        }
    }

    private void GenerateChests()
    {
        var catalog = Resources.Load<ChestCatalog>("ChestCatalog");
        if (!catalog)
        {
            ShowNotification(new GUIContent("缺少 ChestCatalog 宝箱配置。"));
            return;
        }

        BakeMissingOccupancy(selectedLevel);
        Undo.RecordObject(selectedLevel, "生成宝箱");
        if (!selectedLevel.TryGenerateChestPlacements(catalog, out long requested, out int available))
        {
            ShowNotification(new GUIContent($"需要 {requested} 格，当前只有 {available} 格可放置宝箱。"));
            return;
        }

        StageLevel(selectedLevel);
        selectedChestIndex = -1;
        Repaint();
    }

    private void DrawGridEditing()
    {
        EditorGUILayout.LabelField(selectedLevel.name, EditorStyles.boldLabel);
        bool expanded = EditorGUILayout.Foldout(gridEditingExpanded, "网格编辑", true);
        if (expanded != gridEditingExpanded)
        {
            gridEditingExpanded = expanded;
            GUIUtility.ExitGUI();
        }
        if (!gridEditingExpanded)
            return;

        float previousLabelWidth = EditorGUIUtility.labelWidth;
        EditorGUIUtility.labelWidth = 72f;
        EditorGUI.BeginChangeCheck();
        int newWidth = EditorGUILayout.DelayedIntField("网格宽度", selectedLevel.Width);
        int newHeight = EditorGUILayout.DelayedIntField("网格高度", selectedLevel.Height);
        EditorGUIUtility.labelWidth = previousLabelWidth;
        if (EditorGUI.EndChangeCheck())
        {
            newWidth = Mathf.Clamp(newWidth, GameDataConfig.MinLevelGridSize, GameDataConfig.MaxLevelGridSize);
            newHeight = Mathf.Clamp(newHeight, GameDataConfig.MinLevelGridSize, GameDataConfig.MaxLevelGridSize);
            if (newWidth != selectedLevel.Width || newHeight != selectedLevel.Height)
            {
                Undo.RecordObject(selectedLevel, "修改网格尺寸");
                FinishGridResize(selectedLevel.ResizeGrid(newWidth, newHeight));
            }
        }

        DrawGridResizeButtons(true);
        DrawGridResizeButtons(false);
        DrawToolButton(GridTool.Occupancy, "网格编辑模式", "选择颜色后涂绘，空或右键删除格子。");
        if (tool == GridTool.Occupancy)
        {
            EditorGUILayout.LabelField($"有效网格  {selectedLevel.CellCount} / {selectedLevel.Width * selectedLevel.Height}");

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(selectedLevel.CellCount == selectedLevel.Width * selectedLevel.Height))
                    if (GUILayout.Button("补全矩形"))
                    {
                        Undo.RecordObject(selectedLevel, "补全矩形");
                        selectedLevel.FillGrid();
                        FinishGridResize(true);
                    }
                using (new EditorGUI.DisabledScope(selectedLevel.CellCount <= 2))
                    if (GUILayout.Button("仅留出入口") && EditorUtility.DisplayDialog("仅留出入口",
                        "将移除其余格子及格内内容，方便从空白画布开始绘制。可用 Ctrl+Z 撤销。", "移除", "取消"))
                    {
                        Undo.RecordObject(selectedLevel, "仅留出入口");
                        selectedLevel.KeepOnlyDoors();
                        FinishGridResize(true);
                    }
            }
        }

        if (tool == GridTool.Occupancy)
        {
            editingPassages = selectedCellBrush == 4 || selectedCellBrush == 5;
            if (true)
            {
                DrawCellBrushes();
            }
            EditorGUILayout.HelpBox(editingPassages ? "左键沿公共边涂绘，右键清除。橙色阻移动，紫色同时挡视野。" :
                "左键按所选颜色涂绘，空或右键直接删格。其他颜色会补回格子并设置属性。删格会清理地质与宝箱，出入口自动移位。", MessageType.None);
        }
    }

    private static readonly Color[] CellBrushColors =
    {
        new Color32(65, 67, 72, 255), new Color32(72, 166, 111, 255),
        new Color32(220, 143, 49, 255), new Color32(157, 85, 197, 255), new Color32(220, 143, 49, 255), new Color32(157, 85, 197, 255), new Color32(55, 160, 245, 255)
    };
    private static readonly string[] CellBrushLabels = { "空", "通行", "阻移动", "全阻挡", "间隙阻移", "间隙全阻", "阻视野" };

    private void DrawCellBrushes()
    {
        EditorGUILayout.LabelField("涂绘类型");
        for (int row = 0; row < 3; row++)
        using (new EditorGUILayout.HorizontalScope())
            for (int i = row == 0 ? 0 : row == 1 ? 4 : 6; i < (row == 0 ? 4 : row == 1 ? 6 : 7); i++)
            {
                Rect rect = GUILayoutUtility.GetRect(0, 36, GUILayout.ExpandWidth(true));
                EditorGUI.DrawRect(rect, selectedCellBrush == i ? Color.white : new Color(0.18f, 0.18f, 0.18f));
                EditorGUI.DrawRect(new Rect(rect.x + 2, rect.y + 2, rect.width - 4, rect.height - 4), CellBrushColors[i]);
                var style = new GUIStyle(EditorStyles.whiteMiniLabel) { alignment = TextAnchor.MiddleCenter };
                if (GUI.Button(rect, new GUIContent(CellBrushLabels[i], i == 0 ? "空：删除此位置的网格" : CellBrushNames[i]), style))
                {
                    FinishGridStroke();
                    selectedCellBrush = i;
                    editingPassages = i == 4 || i == 5;
                    Repaint();
                }
            }
        EditorGUILayout.LabelField(selectedCellBrush == 0 ? "空 · 此位置没有网格" : CellBrushNames[selectedCellBrush], EditorStyles.miniLabel);
    }

    private void DrawToolButton(GridTool mode, string label, string tooltip)
    {
        bool active = tool == mode;
        var button = new GUIContent(active ? label + "（开启）" : label, tooltip);
        if (GUILayout.Toggle(active, button, GUI.skin.button) == active) return;
        FinishGridStroke();
        FinishElementMove();
        tool = active ? GridTool.Select : mode;
        editingPlacementIndex = selectedChestIndex = -1;
        GUIUtility.ExitGUI();
    }

    private void DrawGridResizeButtons(bool expand)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField(expand ? "扩展" : "减少", GUILayout.Width(42f));
            bool canResizeWidth = expand ? selectedLevel.Width < GameDataConfig.MaxLevelGridSize
                : selectedLevel.Width > GameDataConfig.MinLevelGridSize;
            bool canResizeHeight = expand ? selectedLevel.Height < GameDataConfig.MaxLevelGridSize
                : selectedLevel.Height > GameDataConfig.MinLevelGridSize;
            string action = expand ? "新增" : "删除";
            DrawGridResizeButton("↑", $"从上边{action}一行", new Vector2Int(0, -1), expand, canResizeHeight);
            DrawGridResizeButton("↓", $"从下边{action}一行", new Vector2Int(0, 1), expand, canResizeHeight);
            DrawGridResizeButton("←", $"从左边{action}一列", new Vector2Int(-1, 0), expand, canResizeWidth);
            DrawGridResizeButton("→", $"从右边{action}一列", new Vector2Int(1, 0), expand, canResizeWidth);
        }
    }

    private void DrawGridResizeButton(string label, string tooltip, Vector2Int direction, bool expand, bool enabled)
    {
        using (new EditorGUI.DisabledScope(!enabled))
        {
            if (!GUILayout.Button(new GUIContent(label, tooltip)))
                return;
        }

        Undo.RecordObject(selectedLevel, expand ? "扩展网格" : "减少网格");
        FinishGridResize(expand ? selectedLevel.ExpandGrid(direction) : selectedLevel.ShrinkGrid(direction));
    }

    private void FinishGridResize(bool changed)
    {
        if (changed)
        {
            editingPlacementIndex = selectedChestIndex = -1;
            EditorUtility.SetDirty(selectedLevel);
            StageLevel(selectedLevel);
        }
        else ShowNotification(new GUIContent("请至少保留两格，用于入口和出口。"));
        Repaint();
        GUIUtility.ExitGUI();
    }

    private void DrawSceneElementTransform()
    {
        if (!TryGetSelectedPlacement(out var placement))
        {
            EditorGUILayout.LabelField($"初始缩放  {SceneElementRules.DefaultScale(selectedElement):0.##} ×", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("在信息编辑器中设置初始缩放", EditorStyles.miniLabel);
            return;
        }

        EditorGUILayout.LabelField("装饰物 · 自由摆放", EditorStyles.boldLabel);
        float initial = SceneElementRules.DefaultScale(placement.ElementId);
        float previousLabelWidth = EditorGUIUtility.labelWidth;
        EditorGUIUtility.labelWidth = 58f;
        float scale = EditorGUILayout.Slider("当前缩放", placement.Scale, MinElementScale, MaxElementScale);
        EditorGUIUtility.labelWidth = previousLabelWidth;
        if (GUILayout.Button($"恢复默认缩放（{initial:0.##}）")) scale = initial;
        if (Mathf.Approximately(scale, placement.Scale)) return;

        Undo.RecordObject(selectedLevel, "调整场景元素");
        if (ApplyElementScale(placement.ElementId, scale))
            StageLevel(selectedLevel);
    }

    private static void GetGridRects(Rect viewport, Vector2 gridSize, out Rect grid, out Rect visibleArea)
    {
        grid = new Rect((viewport.size - gridSize) * 0.5f, gridSize);
        visibleArea = viewport;
    }

    private void DrawGrid(Rect viewport, int width, int height, int controlId)
    {
        var dimensions = new Vector2(width, height);
        GetGridRects(viewport, dimensions * GridCellSize, out Rect grid, out Rect visibleArea);
        grid.position += gridPan;
        Rect help = new Rect(viewport.xMax - Mathf.Min(340f, viewport.width - 16f) - 8f,
            viewport.yMax - (showShortcuts ? 270f : 28f) - 8f,
            Mathf.Min(340f, viewport.width - 16f), showShortcuts ? 246f : 28f);
        if (help.y < viewport.y) help.y = viewport.y;
        help.height = Mathf.Min(help.height, viewport.height);
        if (!showShortcuts) { help.x = viewport.xMax - 36; help.width = 28; }
        Event current = Event.current;
        bool overHelp = help.Contains(current.mousePosition);
        if (panControlId != 0 && GUIUtility.hotControl != panControlId) panControlId = 0;
        if (current.type == EventType.MouseDown && viewport.Contains(current.mousePosition) && !overHelp &&
            GUIUtility.hotControl == 0 && (current.button == 2 || (current.button == 0 && current.alt)))
        {
            GUIUtility.hotControl = panControlId = controlId;
            panButton = current.button;
            current.Use();
        }
        if (panControlId == controlId)
        {
            if (current.type == EventType.MouseDrag)
            {
                gridPan += current.delta;
                grid.position += current.delta;
                current.Use();
                Repaint();
            }
            else if (current.type == EventType.MouseUp && current.button == panButton)
            {
                EndGridPan();
                current.Use();
            }
        }
        if (current.type == EventType.ScrollWheel && viewport.Contains(current.mousePosition) && !overHelp)
        {
            if (strokeControlId == 0 && moveControlId == 0 && panControlId == 0)
            {
                Vector2 cursor = current.mousePosition - viewport.position;
                float scaleFactor = Mathf.Pow(1.12f, -current.delta.y / 3f);
                if (tool == GridTool.Occupancy || !visibleArea.Contains(current.mousePosition) ||
                    !TryScaleSelectedElement(grid, cursor + gridScroll, scaleFactor, current.control))
                {
                    Vector2 cellPosition = (cursor + gridScroll - grid.position) / GridCellSize;
                    gridZoom = Mathf.Clamp(gridZoom * scaleFactor, MinGridZoom, MaxGridZoom);
                    GetGridRects(viewport, dimensions * GridCellSize, out grid, out visibleArea);
                    gridPan = cursor - cellPosition * GridCellSize - grid.position;
                    grid.position += gridPan;
                }
            }
            current.Use();
            Repaint();
        }

        float cellSize = GridCellSize;
        float gridX = grid.x;
        float gridY = grid.y;
        bool mouseInsideViewport = visibleArea.Contains(Event.current.mousePosition) && !overHelp && panControlId == 0;
        gridScroll = Vector2.zero;
        GUI.BeginGroup(viewport);
        if (current.type == EventType.MouseMove) Repaint();

        if (Event.current.type == EventType.Repaint)
        {
            var visibleContent = new Rect(gridScroll, visibleArea.size);
            var backgroundEntry = environmentCatalog ? environmentCatalog.FindByKey(selectedLevel.BackgroundKey) : null;
            var background = backgroundEntry != null ? backgroundEntry.sprite : environmentSprite;
            if (Shows(PreviewLayers.Environment) && background)
            {
                Rect target;
                int hash = background.GetInstanceID() ^ (width * 397) ^ (height * 7919);
                if (backgroundEntry != null && backgroundEntry.outline != null)
                    foreach (var p in backgroundEntry.outline) hash = unchecked(hash * 31 + p.GetHashCode());
                if (hash != backgroundFitHash)
                {
                    backgroundFitHash = hash;
                    backgroundFitValid = environmentCatalog && environmentCatalog.TryFit(background, width, height, out backgroundFitRect);
                }
                if (backgroundFitValid)
                {
                    var fit = backgroundFitRect;
                    Vector2 size = new Vector2(grid.width / fit.width, grid.height / fit.height);
                    target = new Rect(grid.position - Vector2.Scale(fit.position, size), size);
                }
                else
                {
                    Vector2 size = new Vector2(grid.width / environmentWidthRatio, grid.height / environmentHeightRatio);
                    target = new Rect(grid.center - size * 0.5f, size);
                }
                var source = background.textureRect;
                var texture = background.texture;
                GUI.DrawTextureWithTexCoords(target, texture, new Rect(source.x / texture.width,
                    source.y / texture.height, source.width / texture.width, source.height / texture.height));
            }
            if (Shows(PreviewLayers.Grid)) DrawGridBackground(grid, visibleContent);
            DrawGridLayer(grid.position, visibleContent, true);
            DrawGridLayer(grid.position, visibleContent, false);
            DrawGridOccupancy(grid.position, visibleContent);
            DrawDoor(selectedLevel.Entrance, selectedLevel.EntranceDoor, "入");
            DrawDoor(selectedLevel.Exit, selectedLevel.ExitDoor, "出");
            void DrawDoor(Vector2Int cell, GeologyElement door, string label)
            {
                if (!Shows(PreviewLayers.SceneElements)) return;
                bool isExit = cell == selectedLevel.Exit;
                var rect = DoorRect(grid.position, isExit);
                if (!rect.Overlaps(visibleContent)) return;
                DrawElementSprite(rect, (int)door);
                if (editingPlacementIndex == (isExit ? SelectedExit : SelectedEntrance))
                    Handles.DrawSolidRectangleWithOutline(rect, Color.clear, Color.cyan);
                GUI.Label(rect, label, EditorStyles.whiteBoldLabel);
            }
            if (Shows(PreviewLayers.Chests)) DrawGridChests(grid.position, visibleContent);
            if (Shows(PreviewLayers.Grid))
            {
                foreach (var edge in selectedLevel.BlockedEdges)
                {
                    float x = gridX + edge.x * cellSize, y = gridY + edge.y * cellSize;
                    Rect line = edge.z == 0 ? new Rect(x + cellSize * 0.9f, y, cellSize * 0.2f, cellSize) :
                        new Rect(x, y + cellSize * 0.9f, cellSize, cellSize * 0.2f);
                    if (visibleContent.Overlaps(line)) EditorGUI.DrawRect(line, CellBrushColors[selectedLevel.EdgeBlocksSight(edge) ? 5 : 4]);
                }
            }
            if (Shows(PreviewLayers.Grid) && tool == GridTool.Occupancy && mouseInsideViewport && grid.Contains(current.mousePosition))
            {
                var cell = Vector2Int.FloorToInt((current.mousePosition - grid.position) / cellSize);
                var rect = new Rect(grid.position + (Vector2)cell * cellSize, Vector2.one * cellSize);
                Color color = selectedLevel.ContainsCell(cell)
                    ? new Color32(255, 168, 90, 255) : new Color32(88, 224, 177, 255);
                Handles.DrawSolidRectangleWithOutline(rect, new Color(color.r, color.g, color.b, 0.25f), color);
            }
        }

        if (mouseInsideViewport && Event.current.type == EventType.Repaint && GUIUtility.hotControl == 0)
            DrawChestHover(grid, new Rect(Vector2.zero, viewport.size));
        HandleGridPointer(grid, mouseInsideViewport, controlId);

        GUI.EndGroup();
        DrawGridShortcuts(help);
    }

    private void EndGridPan()
    {
        if (panControlId != 0 && GUIUtility.hotControl == panControlId) GUIUtility.hotControl = 0;
        panControlId = 0;
    }

    private void DrawGridShortcuts(Rect rect)
    {
        if (!showShortcuts)
        {
            if (GUI.Button(rect, new GUIContent("+", "展开快捷操作"))) { showShortcuts = true; Repaint(); }
            return;
        }
        GUI.Box(rect, GUIContent.none, EditorStyles.helpBox);
        // 视口在 Layout 和 Repaint 阶段的尺寸不同，这里全部使用显式坐标，
        // 避免嵌套 GUILayout 区域将标题和说明布局到裁剪范围之外。
        GUI.BeginGroup(rect);
        GUI.Label(new Rect(8f, 5f, Mathf.Max(0f, rect.width - 112f), 20f),
            "快捷操作", EditorStyles.boldLabel);
        if (GUI.Button(new Rect(rect.width - 100f, 5f, 68f, 20f),
            "视图归中", EditorStyles.miniButton))
        {
            gridPan = Vector2.zero;
            gridZoom = 1f;
            Repaint();
        }
        if (GUI.Button(new Rect(rect.width - 28f, 5f, 22f, 20f),
            new GUIContent("−", "最小化快捷操作"), EditorStyles.miniButton))
        {
            showShortcuts = false;
            Repaint();
        }
        const string instructions =
            "视图  中键拖动 / Alt + 左键拖动平移\n" +
            "滚轮缩放地图（避开已选装饰物）\n" +
            "地形  选素材后左键点击 / 拖绘放置\n" +
            "删除  右键点击 / 拖动删除格内元素\n" +
            "装饰物  Ctrl + 左键选择，拖动调整位置\n" +
            "缩放  指向选中物滚轮 / Ctrl + 滚轮\n" +
            "重叠物  Ctrl + Shift + 左键轮选\n" +
            "网格  选颜色后左键涂绘，支持连续拖动\n" +
            "空 / 右键  删格；其他颜色补格并设属性\n" +
            "格间通行  左键点击公共边切换\n" +
            "缝隙  编辑地形时自动更新，亦可手动放置\n" +
            "Esc  退出编辑模式\n" +
            "Ctrl + S  保存当前关卡\n" +
            "Ctrl + Z  撤销\n" +
            "Ctrl + Y / Ctrl + Shift + Z  重做";
        var style = new GUIStyle(EditorStyles.label) { wordWrap = true, fontSize = 12 };
        var content = new GUIContent(instructions);
        Rect scrollArea = new Rect(7f, 30f, Mathf.Max(1f, rect.width - 14f), Mathf.Max(1f, rect.height - 37f));
        float textWidth = Mathf.Max(1f, scrollArea.width - 18f);
        float textHeight = style.CalcHeight(content, textWidth);
        shortcutsScroll = GUI.BeginScrollView(scrollArea, shortcutsScroll,
            new Rect(0f, 0f, textWidth, textHeight));
        GUI.Label(new Rect(0f, 0f, textWidth, textHeight), content, style);
        GUI.EndScrollView();
        GUI.EndGroup();
    }

    private void DrawGridBackground(Rect grid, Rect visible)
    {
        float size = GridCellSize;
        int left = Mathf.Max(0, Mathf.FloorToInt((visible.xMin - grid.x) / size));
        int top = Mathf.Max(0, Mathf.FloorToInt((visible.yMin - grid.y) / size));
        int right = Mathf.Min(selectedLevel.Width, Mathf.CeilToInt((visible.xMax - grid.x) / size));
        int bottom = Mathf.Min(selectedLevel.Height, Mathf.CeilToInt((visible.yMax - grid.y) / size));
        bool full = selectedLevel.CellCount == selectedLevel.Width * selectedLevel.Height;
        bool editing = tool == GridTool.Occupancy;
        var fill = editing ? new Color32(43, 68, 80, 255) : new Color32(38, 43, 49,
            Shows(PreviewLayers.Environment) && environmentSprite ? (byte)45 : (byte)255);
        var line = editing ? new Color32(101, 161, 177, 255) : new Color32(91, 102, 114, 255);

        // 只有绘制形状时才用暗格标出可补回的位置。完整矩形沿用整行、整列绘制。
        if (full || editing)
        {
            var gridLine = full ? line : new Color32(51, 55, 60, 255);
            EditorGUI.DrawRect(grid, full ? fill : new Color32(28, 30, 33, 255));
            for (int x = left; x <= right; x++)
                EditorGUI.DrawRect(new Rect(grid.x + x * size, grid.y, 1, grid.height + 1), gridLine);
            for (int y = top; y <= bottom; y++)
                EditorGUI.DrawRect(new Rect(grid.x, grid.y + y * size, grid.width + 1, 1), gridLine);
            if (full) return;
        }

        // 合并连续的有效格，避免缩小时为每个格子单独绘制四条边。
        for (int y = top; y < bottom; y++)
        for (int x = left; x < right;)
        {
            if (!selectedLevel.ContainsCell(new Vector2Int(x, y))) { x++; continue; }
            int start = x++;
            while (x < right && selectedLevel.ContainsCell(new Vector2Int(x, y))) x++;
            float px = grid.x + start * size, py = grid.y + y * size, length = (x - start) * size;
            EditorGUI.DrawRect(new Rect(px, py, length + 1, size + 1), line);
            EditorGUI.DrawRect(new Rect(px, py + 1, length, size - 1), fill);
        }
        for (int x = left; x < right; x++)
        for (int y = top; y < bottom;)
        {
            if (!selectedLevel.ContainsCell(new Vector2Int(x, y))) { y++; continue; }
            int start = y++;
            while (y < bottom && selectedLevel.ContainsCell(new Vector2Int(x, y))) y++;
            EditorGUI.DrawRect(new Rect(grid.x + x * size, grid.y + start * size, 1, (y - start) * size), line);
        }
    }

    private void DrawGridLayer(Vector2 gridOrigin, Rect visibleContent, bool geology)
    {
        foreach (var placement in selectedLevel.SceneElements)
        {
            if (!PlacementVisible(placement) || placement.IsGeology != geology ||
                (placement.IsGeology && !selectedLevel.ContainsCell(placement.Cell)))
                continue;

            Rect target = GetPlacementRect(gridOrigin, placement);
            if (target.Overlaps(visibleContent))
            {
                DrawElementSprite(target, placement.ElementId);
                if (TryGetSelectedPlacement(out var chosen) && chosen.Equals(placement)) Handles.DrawSolidRectangleWithOutline(target, new Color(0,1,1,0.12f), Color.cyan);
            }
        }
    }

    private void DrawGridChests(Vector2 gridOrigin, Rect visibleContent)
    {
        for (int i = 0; i < selectedLevel.ChestPlacements.Count; i++)
        {
            var chest = selectedLevel.ChestPlacements[i];
            var rect = new Rect(gridOrigin + (Vector2)chest.Cell * GridCellSize, Vector2.one * GridCellSize);
            if (!rect.Overlaps(visibleContent)) continue;

            float size = GridCellSize - 2f;
            var badge = new Rect(rect.center - Vector2.one * (size * 0.5f), Vector2.one * size);
            Sprite icon = chestCatalog ? chestCatalog.Get(chest.Quality)?.PreviewSprite : null;
            if (icon)
                DrawSpritePreview(badge, icon);
            else
                EditorGUI.DrawRect(badge, new Color32(117, 77, 29, 255));
            if (i == selectedChestIndex)
                Handles.DrawSolidRectangleWithOutline(rect, Color.clear, Color.cyan);
            GUI.Label(badge, new GUIContent(icon ? "" : "箱", DesignInfoEditor.QualityNames[(int)chest.Quality] + "宝箱"),
                EditorStyles.centeredGreyMiniLabel);
        }
    }

    private void DrawChestHover(Rect grid, Rect viewport)
    {
        int index = FindChestIndex(grid, Event.current.mousePosition);
        if (index < 0) return;
        var chest = selectedLevel.ChestPlacements[index];
        var text = new StringBuilder(DesignInfoEditor.QualityNames[(int)chest.Quality] + "宝箱");
        text.Append(" · 深度 ").Append(chest.Depth).Append(" 层");
        if (chest.Contents == null || chest.Contents.Count == 0) text.AppendLine().Append("空宝箱");
        else if (chestCatalog)
            foreach (var item in chest.Contents)
                text.AppendLine().Append(item.Label(chestCatalog)).Append(" × ").Append(item.quantity);
        var style = new GUIStyle(EditorStyles.helpBox) { fontSize = 13, wordWrap = true, padding = new RectOffset(10, 10, 8, 8) };
        var content = new GUIContent(text.ToString());
        float width = Mathf.Min(280f, viewport.width);
        float height = Mathf.Min(style.CalcHeight(content, width), viewport.height);
        Vector2 mouse = Event.current.mousePosition;
        var rect = new Rect(Mathf.Clamp(mouse.x + 18, 0, viewport.width - width),
            Mathf.Clamp(mouse.y + 18, 0, viewport.height - height), width, height);
        EditorGUI.DrawRect(rect, new Color32(35, 35, 35, 250));
        GUI.Label(rect, content, style);
    }

    private void DrawGridOccupancy(Vector2 gridOrigin, Rect visibleContent)
    {
        if (!Shows(PreviewLayers.Grid)) return;
        highlightedOccupancy.Clear();
        foreach (var cell in selectedLevel.GetManuallyBlockedCells())
            DrawOccupiedCell(cell, gridOrigin, visibleContent);
        foreach (var cell in selectedLevel.GetSightBlockingCells())
            DrawOccupiedCell(cell, gridOrigin, visibleContent);
    }

    private void DrawOccupiedCell(Vector2Int cell, Vector2 gridOrigin, Rect visibleContent)
    {
        var rect = new Rect(gridOrigin + (Vector2)cell * GridCellSize, Vector2.one * GridCellSize);
        if (!rect.Overlaps(visibleContent) || !highlightedOccupancy.Add(cell)) return;
        var cellType = selectedLevel.GetCellType(cell);
        if (cellType == LevelData.CellType.Open) return;
        Color32 color = new Color32(244, 155, 52, 230);
        if ((cellType & LevelData.CellType.BlockSight) != 0)
            color = cellType == LevelData.CellType.BlockSight
                ? new Color32(55, 160, 245, 230) : new Color32(174, 90, 220, 230);
        Handles.DrawSolidRectangleWithOutline(rect, new Color32(color.r, color.g, color.b, 72), color);
    }

    private Rect GetPlacementRect(Vector2 gridOrigin, LevelData.ElementPlacement placement)
    {
        float cellSize = GridCellSize;
        Vector2 anchor = gridOrigin + (Vector2)placement.Cell * cellSize;
        if (placement.IsGeology)
            return new Rect(anchor + Vector2.one, Vector2.one * (cellSize - 1f));

        Rect bounds = placement.BoundsInCells;
        return new Rect(gridOrigin + bounds.position * cellSize, bounds.size * cellSize);
    }

    private void SelectPlacedElement(Rect grid, Vector2 pointerPosition, bool cycle = false)
    {
        tool = GridTool.Select;
        selectedChestIndex = FindChestIndex(grid, pointerPosition);
        if (selectedChestIndex >= 0)
        {
            editingPlacementIndex = -1;
            detailsScroll = Vector2.zero;
            Repaint();
            return;
        }
        bool exitHit = Shows(PreviewLayers.SceneElements) && DoorRect(grid.position, true).Contains(pointerPosition);
        bool entranceHit = Shows(PreviewLayers.SceneElements) && DoorRect(grid.position, false).Contains(pointerPosition);
        bool chooseExit = exitHit && (!cycle || !DoorSelected);
        if (chooseExit || (entranceHit && (!cycle || editingPlacementIndex != SelectedEntrance)))
        {
            editingPlacementIndex = chooseExit ? SelectedExit : SelectedEntrance;
            selectedElement = (int)(chooseExit ? selectedLevel.ExitDoor : selectedLevel.EntranceDoor);
            placingExit = chooseExit;
            sceneElementsExpanded = true;
            Repaint();
            return;
        }
        editingPlacementIndex = FindPlacedElementIndex(grid, pointerPosition, cycle);
        if (TryGetSelectedPlacement(out var placement))
        {
            selectedElement = placement.ElementId;
            sceneElementsExpanded = true;
        }
        Repaint();
    }

    private int FindChestIndex(Rect grid, Vector2 position)
    {
        if (!Shows(PreviewLayers.Chests) || !grid.Contains(position)) return -1;
        var cell = Vector2Int.FloorToInt((position - grid.position) / GridCellSize);
        for (int i = 0; i < selectedLevel.ChestPlacements.Count; i++)
            if (selectedLevel.ChestPlacements[i].Cell == cell) return i;
        return -1;
    }

    private bool TryGetSelectedPlacement(out LevelData.ElementPlacement placement)
    {
        placement = default;
        if (selectedLevel == null || editingPlacementIndex < 0 || editingPlacementIndex >= selectedLevel.SceneElements.Count)
            return false;

        placement = selectedLevel.SceneElements[editingPlacementIndex];
        return !placement.IsGeology && PlacementVisible(placement);
    }

    private bool ApplyElementScale(int element, float scale)
    {
        Vector2Int[] cells = Array.Empty<Vector2Int>();
        if (!selectedLevel.SetSceneElementTransform(editingPlacementIndex, scale, cells))
            return false;

        EditorUtility.SetDirty(selectedLevel);
        Repaint();
        return true;
    }

    private bool TryScaleSelectedElement(Rect grid, Vector2 pointerPosition, float factor, bool controlHeld)
    {
        if (DoorSelected)
        {
            bool isExit = editingPlacementIndex == SelectedExit;
            if (!controlHeld && !DoorRect(grid.position, isExit).Contains(pointerPosition)) return false;
            float current = selectedLevel.DoorScale(isExit);
            float next = Mathf.Clamp(current * factor, MinElementScale, MaxElementScale);
            if (!Mathf.Approximately(next, current)) SaveDoorScale(isExit, next);
            return true;
        }
        if (!TryGetSelectedPlacement(out var placement) ||
            (!controlHeld && !GetPlacementRect(grid.position, placement).Contains(pointerPosition)))
            return false;

        float scale = Mathf.Clamp(placement.Scale * factor, MinElementScale, MaxElementScale);
        if (!Mathf.Approximately(scale, placement.Scale))
        {
            Undo.RecordObject(selectedLevel, "缩放场景元素");
            if (ApplyElementScale(placement.ElementId, scale))
                StageLevel(selectedLevel);
        }

        return true;
    }

    private Rect DoorRect(Vector2 origin, bool isExit)
    {
        Vector2 cell = isExit ? selectedLevel.Exit : selectedLevel.Entrance;
        Vector2 center = origin + (cell + Vector2.one * 0.5f) * GridCellSize;
        Vector2 size = Vector2.one * (GridCellSize * selectedLevel.DoorScale(isExit));
        return new Rect(center - size * 0.5f, size);
    }

    private void SaveDoorScale(bool isExit, float scale)
    {
        Undo.RecordObject(selectedLevel, isExit ? "缩放出口" : "缩放入口");
        selectedLevel.SetDoorScale(isExit, scale);
        EditorUtility.SetDirty(selectedLevel);
        StageLevel(selectedLevel);
        Repaint();
    }

    private int FindPlacedElementIndex(Rect grid, Vector2 pointerPosition, bool cycle)
    {
        var placements = selectedLevel.SceneElements;
        int count = placements.Count;
        int start = cycle && editingPlacementIndex >= 0 && editingPlacementIndex < count
            ? editingPlacementIndex - 1
            : count - 1;
        for (int step = 0; step < count; step++)
        {
            int index = (start + count - step) % count;
            var placement = placements[index];
            if (!PlacementVisible(placement) || placement.IsGeology ||
                !GetPlacementRect(grid.position, placement).Contains(pointerPosition))
                continue;

            return index;
        }

        return -1;
    }

    private void HandleGridPointer(Rect grid, bool insideViewport, int controlId)
    {
        Event pointer = Event.current;
        EventType eventType = pointer.GetTypeForControl(controlId);
        bool canStart = eventType == EventType.MouseDown && insideViewport && GUIUtility.hotControl == 0;
        if (tool == GridTool.Occupancy && editingPassages && strokeControlId != controlId)
        {
            if ((canStart || (eventType == EventType.MouseDrag && insideViewport)) && (pointer.button == 0 || pointer.button == 1) && grid.Contains(pointer.mousePosition))
            {
                Vector2 pos = (pointer.mousePosition - grid.position) / GridCellSize;
                var cell = Vector2Int.FloorToInt(pos);
                Vector2 offset = pos - (Vector2)cell - Vector2.one * 0.5f;
                if (Mathf.Max(Mathf.Abs(offset.x), Mathf.Abs(offset.y)) >= 0.25f)
                {
                    var neighbor = cell + (Mathf.Abs(offset.x) > Mathf.Abs(offset.y)
                        ? new Vector2Int(Math.Sign(offset.x), 0) : new Vector2Int(0, Math.Sign(offset.y)));
                    if (selectedLevel.ContainsCell(cell) && selectedLevel.ContainsCell(neighbor))
                    {
                        Undo.RecordObject(selectedLevel, "修改格间通行");
                        selectedLevel.SetEdge(cell, neighbor, pointer.button == 0, selectedCellBrush == 5);
                        StageLevel(selectedLevel);
                        Repaint();
                    }
                }
                pointer.Use();
            }
            return;
        }
        if(canStart && pointer.button==1 && TryGetSelectedPlacement(out var selectedDecoration))
        {
            Undo.RecordObject(selectedLevel,"删除选中装饰物");
            selectedLevel.RemoveDecoration(editingPlacementIndex);
            editingPlacementIndex=-1;
            StageLevel(selectedLevel);
            pointer.Use();
            return;
        }
        bool editCells = tool == GridTool.Occupancy;
        if (!editCells && HandleElementMove(grid, pointer, eventType, canStart, controlId))
            return;

        bool insideGrid = insideViewport && grid.Contains(pointer.mousePosition);
        bool canPaint = editCells || (tool == GridTool.Place && elementSprites.ContainsKey(selectedElement));
        if (tool == GridTool.Select)
        {
            if (canStart && pointer.button == 0)
            {
                SelectPlacedElement(grid, pointer.mousePosition, pointer.shift);
                pointer.Use();
            }
            return;
        }
        if (tool == GridTool.Place && canStart && pointer.button == 0 && (pointer.shift || !canPaint || !insideGrid))
        {
            SelectPlacedElement(grid, pointer.mousePosition);
            pointer.Use();
            return;
        }

        if (canStart && insideGrid)
        {
            bool erase = pointer.button == 1;
            if (!erase && (pointer.button != 0 || !canPaint))
                return;

            GUIUtility.hotControl = controlId;
            strokeControlId = controlId;
            strokeLevel = selectedLevel;
            strokeButton = pointer.button;
            strokeTool = tool;
            strokeCellBrush = selectedCellBrush;
            strokeElement = erase || editCells ? (int)SceneElement.None : selectedElement;
            // 在笔画开始时固定本次缩放，单个实例的编辑不会影响后续放置。
            strokeScale = SceneElementRules.DefaultScale(strokeElement);
            strokeOccupancy = Array.Empty<Vector2Int>();
            strokeUndoName = strokeTool switch
            {
                GridTool.Occupancy => erase || strokeCellBrush == 0 ? "删除网格" : "涂绘网格类型",
                _ => erase ? "删除网格元素" : "放置网格元素"
            };
            Undo.IncrementCurrentGroup();
            strokeUndoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(strokeUndoName);
            if (strokeTool == GridTool.Occupancy) selectedChestIndex = -1;
            editingPlacementIndex = -1;
            ApplyGridStroke(grid, pointer.mousePosition);
            pointer.Use();
            return;
        }

        if (strokeControlId != controlId)
            return;

        bool released = eventType == EventType.MouseUp && pointer.button == strokeButton;
        if (eventType == EventType.MouseDrag || released)
        {
            if (insideGrid)
                ApplyGridStroke(grid, pointer.mousePosition);
            else
                lastStrokeCell = null;

            if (released)
                FinishGridStroke();

            pointer.Use();
        }
    }

    private bool PlaceDoor(Vector2Int cell)
    {
        var previous = placingExit ? strokeLevel.ExitDoor : strokeLevel.EntranceDoor;
        if (!strokeLevel.PlaceDoor(placingExit, cell, (GeologyElement)strokeElement)) return false;
        // 移动同一扇门保留单独调整的大小，换门型时才读取新默认值。
        if ((int)previous != strokeElement) strokeLevel.SetDoorScale(placingExit, strokeScale);
        return true;
    }

    private bool HandleElementMove(Rect grid, Event pointer, EventType eventType, bool canStart, int controlId)
    {
        if (canStart && pointer.button == 0)
        {
            if (tool == GridTool.Select && FindChestIndex(grid, pointer.mousePosition) >= 0)
            {
                SelectPlacedElement(grid, pointer.mousePosition);
                pointer.Use();
                return true;
            }
            if (pointer.control)
                SelectPlacedElement(grid, pointer.mousePosition, pointer.shift);

            bool canMove = TryGetSelectedPlacement(out var placement) && !pointer.shift &&
                GetPlacementRect(grid.position, placement).Contains(pointer.mousePosition);
            if (canMove)
            {
                GUIUtility.hotControl = controlId;
                moveControlId = controlId;
                moveLevel = selectedLevel;
                moveStartPointer = pointer.mousePosition;
                moveStartCell = placement.Position;
            }

            if (canMove || pointer.control)
            {
                pointer.Use();
                return true;
            }
        }

        if (moveControlId != controlId)
            return false;

        bool released = eventType == EventType.MouseUp && pointer.button == 0;
        if (eventType == EventType.MouseDrag || released)
        {
            if ((!released || moveChanged) && TryGetSelectedPlacement(out var placement))
            {
                Vector2 delta = (pointer.mousePosition - moveStartPointer) / GridCellSize;
                Vector2 cell = moveStartCell + delta;
                if (cell != placement.Position)
                {
                    if (!moveChanged)
                    {
                        Undo.IncrementCurrentGroup();
                        Undo.RegisterCompleteObjectUndo(moveLevel, "移动场景元素");
                    }

                    if ((DoorSelected ? moveLevel.MoveSceneElement(editingPlacementIndex, Vector2Int.RoundToInt(cell)) : moveLevel.MoveDecoration(editingPlacementIndex, cell)))
                    {
                        moveChanged = true;
                        EditorUtility.SetDirty(moveLevel);
                        Repaint();
                    }
                }
            }

            if (released)
                FinishElementMove();

            pointer.Use();
        }
        return true;
    }

    private void FinishElementMove()
    {
        if (moveControlId == 0)
            return;

        if (GUIUtility.hotControl == moveControlId)
            GUIUtility.hotControl = 0;
        if (moveChanged && moveLevel != null)
            StageLevel(moveLevel);

        moveControlId = 0;
        moveLevel = null;
        moveChanged = false;
    }

    private void ApplyGridStroke(Rect grid, Vector2 pointerPosition)
    {
        Vector2 offset = (pointerPosition - grid.position) / GridCellSize;
        var end = new Vector2Int(Mathf.FloorToInt(offset.x), Mathf.FloorToInt(offset.y));
        Vector2Int cell = lastStrokeCell ?? end;
        lastStrokeCell = end;
        if (cell == end && strokeCells.Contains(cell))
            return;

        if (strokeTool != GridTool.Occupancy)
            Undo.RecordObject(strokeLevel, strokeUndoName);
        int dx = Mathf.Abs(end.x - cell.x);
        int dy = -Mathf.Abs(end.y - cell.y);
        int stepX = cell.x < end.x ? 1 : -1;
        int stepY = cell.y < end.y ? 1 : -1;
        int error = dx + dy;
        bool changed = false;
        shapeCells.Clear();

        // Rasterize between mouse events so fast motion still visits the intervening cells.
        while (true)
        {
            if (strokeCells.Add(cell))
            {
                if (strokeTool == GridTool.Occupancy)
                {
                    shapeCells.Add(cell);
                }
                else if (strokeLevel.ContainsCell(cell))
                {
                    int before = strokeLevel.SceneElements.Count;
                    changed |= PaintCell(cell);
                    if (strokeTool == GridTool.Place && strokeButton == 0 && !GameDataConfig.IsGeology(strokeElement) &&
                        strokeLevel.SceneElements.Count > before)
                        strokeLevel.MoveDecoration(before, (Vector2)cell + offset - (Vector2)end - Vector2.one * 0.5f);
                }
            }
            if (cell == end)
                break;

            int doubledError = error * 2;
            if (doubledError >= dy)
            {
                error += dy;
                cell.x += stepX;
            }
            if (doubledError <= dx)
            {
                error += dx;
                cell.y += stepY;
            }
        }

        if (shapeCells.Count > 0)
        {
            bool present = strokeButton == 0 && strokeCellBrush != 0;
            if (!strokeChanged)
                Undo.RegisterCompleteObjectUndo(strokeLevel, strokeUndoName);
            changed = strokeLevel.SetCellsPresent(shapeCells, present);
            if (present)
            {
                var type = strokeCellBrush == 1 ? LevelData.CellType.Open :
                    strokeCellBrush == 2 ? LevelData.CellType.BlockMovement : strokeCellBrush == 6 ? LevelData.CellType.BlockSight : LevelData.CellType.BlockBoth;
                foreach (var paintedCell in shapeCells)
                    changed |= strokeLevel.SetCellType(paintedCell, type);
            }
            else if (strokeLevel.CellCount == 2 && shapeCells.Exists(strokeLevel.ContainsCell))
                ShowNotification(new GUIContent("请至少保留两格，用于入口和出口。"));
        }
        strokeLevel.FlushSeams();
        if (changed)
        {
            strokeChanged = true;
            EditorUtility.SetDirty(strokeLevel);
            Repaint();
        }
    }

    private bool PaintCell(Vector2Int cell)
    {
        if (GameDataConfig.IsDoor(strokeElement)) return PlaceDoor(cell);
        if (GameDataConfig.IsGeology(strokeElement))
            return strokeLevel.SetGeologyElement(cell, (GeologyElement)(strokeElement + UnityEngine.Random.Range(0, 4)));
        return strokeLevel.SetSceneElement(cell, (SceneElement)strokeElement, strokeScale, strokeOccupancy);
    }

    private void FinishGridStroke()
    {
        if (strokeControlId == 0)
            return;

        if (GUIUtility.hotControl == strokeControlId)
            GUIUtility.hotControl = 0;
        strokeControlId = 0;

        if (strokeChanged && strokeLevel != null)
        {
            Undo.FlushUndoRecordObjects();
            Undo.CollapseUndoOperations(strokeUndoGroup);
            StageLevel(strokeLevel);
        }

        strokeChanged = false;
        strokeLevel = null;
        strokeOccupancy = null;
        lastStrokeCell = null;
        strokeCells.Clear();
    }
}
