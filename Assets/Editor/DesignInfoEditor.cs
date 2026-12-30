using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public sealed class DesignInfoEditor : EditorWindow
{
    private static string Folder => Path.Combine(Path.GetDirectoryName(Application.dataPath), "DesignNotes");
    private static readonly string[] Defaults = { "场景背景", "场景元素", "缝隙装饰物", "怪物", "地质", "物品", "摇杆" };
    private readonly List<string> categories = new List<string>();
    private readonly Dictionary<string, List<KeyValuePair<string, string>>> entries = new Dictionary<string, List<KeyValuePair<string, string>>>();
    [SerializeField] private List<string> expanded = new List<string>();
    [SerializeField] private string selected;
    [SerializeField] private string draft = "";
    [SerializeField] private string original = "";
    private string newName = "";
    private Vector2 listScroll, textScroll;
    private GUIStyle noteStyle;
    private static readonly string ChestKey = Path.Combine("物品", nameof(GameDataConfig.ItemType.TreasureChest));
    private static readonly string ShovelKey = Path.Combine("物品", nameof(GameDataConfig.ItemType.Shovel));
    private static readonly string PadKey = Path.Combine("摇杆", "ForestPad");
    internal static readonly string[] QualityNames = { "白色", "绿色", "蓝色", "紫色", "红色" };
    [SerializeField] private bool chestsExpanded;
    [SerializeField] private bool shovelsExpanded;
    [SerializeField] private bool treesExpanded = true;
    private ChestCatalog chestCatalog;
    private const int DepthWeightsPerPage = 12;
    private int depthWeightPage;
    private readonly Dictionary<string, MonsterPatrolView> monsterPrefabs = new Dictionary<string, MonsterPatrolView>();
    private readonly Dictionary<string, Sprite> previews = new Dictionary<string, Sprite>();

    [MenuItem("Tools/信息编辑器")]
    private static void Open() => GetWindow<DesignInfoEditor>("信息编辑器");

    private void OnEnable()
    {
        minSize = new Vector2(470, 260);
        saveChangesMessage = "保存当前类型的设计笔记？";
        RefreshEntries();
        chestCatalog = Resources.Load<ChestCatalog>("ChestCatalog");
        hasUnsavedChanges = draft != original;
    }

    private void OnProjectChange()
    {
        RefreshEntries();
        Repaint();
    }

    private void RefreshEntries()
    {
        categories.Clear();
        categories.AddRange(Defaults);
        if (Directory.Exists(Folder))
            categories.AddRange(Directory.GetFiles(Folder, "*.txt").Select(Path.GetFileNameWithoutExtension)
                .Except(Defaults, StringComparer.OrdinalIgnoreCase).OrderBy(name => name));
        entries.Clear();
        monsterPrefabs.Clear();
        previews.Clear();
        var sprites = new Dictionary<int, Sprite>();
        LevelEditor.LoadElementSprites(sprites);
        foreach (string category in categories)
        {
            entries[category] = new List<KeyValuePair<string, string>>();
            if (File.Exists(NotePath(category)) || selected == category || !Defaults.Contains(category))
                entries[category].Add(new KeyValuePair<string, string>(category, "栏目笔记"));
        }
        foreach (var pair in sprites)
            if (GameDataConfig.IsSeam(pair.Key))
                AddEntry("缝隙装饰物", pair.Key.ToString(), pair.Value.name, pair.Value);
        var forest = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Res/Art/Sprites/Sencs/森林空地背景.png");
        AddEntry("场景背景", "Forest", "森林场景背景", forest);
        foreach (GameDataConfig.SceneElement element in Enum.GetValues(typeof(GameDataConfig.SceneElement)))
        {
            if (element == GameDataConfig.SceneElement.None) continue;
            sprites.TryGetValue((int)element, out Sprite sprite);
            string label = GameDataConfig.IsTree((int)element)
                ? element.ToString().ToLowerInvariant()
                : ObjectNames.NicifyVariableName(element.ToString());
            if (element >= GameDataConfig.SceneElement.Dig1 && element <= GameDataConfig.SceneElement.Dig5)
                label = "挖掘坑 · 深度 " + ((int)element - (int)GameDataConfig.SceneElement.Dig1 + 1);
            AddEntry("场景元素", element.ToString(), label, sprite);
        }
        foreach (GameDataConfig.GeologyElement element in Enum.GetValues(typeof(GameDataConfig.GeologyElement)))
        {
            if (element == GameDataConfig.GeologyElement.None) continue;
            sprites.TryGetValue((int)element, out Sprite sprite);
            string label = element == GameDataConfig.GeologyElement.DoorHorizontal ? "横向门" :
                element == GameDataConfig.GeologyElement.DoorVertical ? "纵向门" : ObjectNames.NicifyVariableName(element.ToString());
            AddEntry(GameDataConfig.IsDoor((int)element) ? "场景元素" : "地质", element.ToString(), label, sprite);
        }
        AddEntry("物品", nameof(GameDataConfig.ItemType.Key), "钥匙", null);
        AddEntry("物品", nameof(GameDataConfig.ItemType.Coin), "金币", null);
        AddEntry("物品", nameof(GameDataConfig.ItemType.TreasureChest), "宝箱", null);
        AddEntry("物品", nameof(GameDataConfig.ItemType.Shovel), "铲子", null);
        AddEntry("物品", nameof(GameDataConfig.ItemType.SpeedPotion), "急速药水", null);
        AddEntry("物品", nameof(GameDataConfig.ItemType.FastGrowthGrassSeed), "急速生长草丛种子", null);
        AddEntry("物品", nameof(GameDataConfig.ItemType.BaitMeat), Langs.BaitMeat, null);
        AddEntry("物品", nameof(GameDataConfig.ItemType.ObstacleStone), "障碍石块", null);
        entries["摇杆"].Add(new KeyValuePair<string, string>(PadKey, "操作设置"));
        foreach (string guid in AssetDatabase.FindAssets("t:MonsterData", new[] { "Assets" }))
        {
            var monster = AssetDatabase.LoadAssetAtPath<MonsterData>(AssetDatabase.GUIDToAssetPath(guid));
            if (monster != null) AddEntry("怪物", guid, monster.name, monster.PreviewSprite);
        }
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Res/Prefabs" }))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (prefab != null && prefab.TryGetComponent(out MonsterPatrolView monster))
            {
                monsterPrefabs[Path.Combine("怪物", guid)] = monster;
                AddEntry("怪物", guid, prefab.name, prefab.GetComponentInChildren<SpriteRenderer>(true)?.sprite);
            }
        }
    }

    private void AddEntry(string category, string id, string label, Sprite sprite)
    {
        string key = Path.Combine(category, id);
        entries[category].Add(new KeyValuePair<string, string>(key, label));
        previews[key] = sprite;
    }

    private static string NotePath(string name)
    {
        string path = Path.Combine(Folder, name + ".txt");
        if (!File.Exists(path) && Path.GetDirectoryName(name) == "场景元素" &&
            Enum.TryParse(Path.GetFileName(name), out GameDataConfig.GeologyElement element) &&
            GameDataConfig.IsDoor((int)element))
        {
            string previous = Path.Combine(Folder, "地质", element + ".txt");
            if (File.Exists(previous)) return previous;
        }
        return path;
    }

    private void Select(string name)
    {
        if (name == selected) return;
        if (hasUnsavedChanges && !WriteNote()) return;
        string path = NotePath(name);
        try
        {
            string text = File.Exists(path) ? File.ReadAllText(path) : "";
            GUI.FocusControl(null);
            EditorGUIUtility.editingTextField = false;
            selected = name;
            depthWeightPage = 0;
            original = draft = text;
            textScroll = Vector2.zero;
        }
        catch (IOException e) { ShowNotification(new GUIContent(e.Message)); }
    }

    private bool WriteNote()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(NotePath(selected)));
            File.WriteAllText(NotePath(selected), draft);
            original = draft;
            base.SaveChanges();
            return true;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            EditorUtility.DisplayDialog("保存失败", e.Message, "确定");
            return false;
        }
    }

    public override void SaveChanges() => WriteNote();

    private void AddCategory()
    {
        string name = newName.Trim();
        if (name.Length == 0 || name.EndsWith(".", StringComparison.Ordinal) ||
            name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || categories.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            ShowNotification(new GUIContent("请输入有效且不重复的类型名称"));
            return;
        }
        if (hasUnsavedChanges && !WriteNote()) return;
        try
        {
            Directory.CreateDirectory(Folder);
            using (File.Open(NotePath(name), FileMode.CreateNew, FileAccess.Write)) { }
            RefreshEntries();
            expanded.Add(name);
            Select(name);
            newName = "";
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            EditorUtility.DisplayDialog("新增类型失败", e.Message, "确定");
        }
    }

    private void OnGUI()
    {
        // Unity 2021 的 Mono 在未选择条目时会拒绝 Path.GetDirectoryName("")。
        string selectedParent = string.IsNullOrEmpty(selected) ? null : Path.GetDirectoryName(selected);
        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(200)))
            {
                GUILayout.Label("信息类型", EditorStyles.boldLabel);
                using (var scroll = new EditorGUILayout.ScrollViewScope(listScroll))
                {
                    listScroll = scroll.scrollPosition;
                    foreach (string name in categories)
                    {
                        bool open = expanded.Contains(name);
                        Rect categoryRow = TreeRow(0, false);
                        if (EditorGUI.Foldout(categoryRow, open, name, true, EditorStyles.foldoutHeader) != open)
                        {
                            if (open) expanded.Remove(name); else expanded.Add(name);
                            open = !open;
                        }
                        if (!open) continue;
                        bool treeBranchDrawn = false;
                        foreach (var entry in entries[name])
                        {
                            if (name == "场景元素" && IsTreeEntry(entry.Key))
                            {
                                if (!treeBranchDrawn)
                                {
                                    bool wasOpen = treesExpanded;
                                    Rect row = TreeRow(1, !wasOpen && IsSelectedTree());
                                    treesExpanded = EditorGUI.Foldout(row, wasOpen, "树", true);
                                    treeBranchDrawn = true;
                                }
                                if (treesExpanded)
                                    DrawTreeItem(entry.Key, entry.Value, 2);
                                continue;
                            }
                            if (entry.Key == ChestKey || entry.Key == ShovelKey)
                            {
                                bool isChest = entry.Key == ChestKey;
                                bool wasOpen = isChest ? chestsExpanded : shovelsExpanded;
                                Rect row = TreeRow(1, selected == entry.Key ||
                                    (!wasOpen && selectedParent == entry.Key));
                                bool openTiers = EditorGUI.Foldout(row, wasOpen, entry.Value, true);
                                if (openTiers && !wasOpen) Select(entry.Key);
                                if (isChest) chestsExpanded = openTiers;
                                else shovelsExpanded = openTiers;
                                if (openTiers && isChest)
                                {
                                    foreach (GameDataConfig.ItemQuality quality in Enum.GetValues(typeof(GameDataConfig.ItemQuality)))
                                    {
                                        string key = Path.Combine(entry.Key, quality.ToString());
                                        DrawTreeItem(key, QualityNames[(int)quality] + entry.Value, 2);
                                    }
                                }
                                else if (openTiers && chestCatalog)
                                {
                                    foreach (var shovel in chestCatalog.Shovels.Where(item => item != null).OrderBy(item => item.Quality))
                                    {
                                        string key = Path.Combine(ShovelKey, shovel.Id);
                                        DrawTreeItem(key, $"{QualityNames[(int)shovel.Quality]} · {shovel.DisplayName}", 2);
                                    }
                                }
                                continue;
                            }
                            DrawTreeItem(entry.Key, entry.Value, 1);
                        }
                    }
                }
                newName = EditorGUILayout.TextField(newName);
                if (GUILayout.Button("新增类型")) AddCategory();
            }
            using (new EditorGUILayout.VerticalScope())
            {
                if (string.IsNullOrEmpty(selected))
                {
                    EditorGUILayout.HelpBox("展开左侧栏目，选择要编辑的条目。", MessageType.Info);
                    return;
                }
                string parent = Path.GetDirectoryName(selected);
                bool hasQuality = Enum.TryParse(Path.GetFileName(selected), out GameDataConfig.ItemQuality quality)
                    && Enum.IsDefined(typeof(GameDataConfig.ItemQuality), quality);
                bool isChestTier = hasQuality && parent == ChestKey;
                var selectedShovel = parent == ShovelKey && chestCatalog
                    ? chestCatalog.GetShovel(Path.GetFileName(selected)) : null;
                using (new EditorGUILayout.HorizontalScope())
                {
                    string category = Path.GetDirectoryName(selected);
                    string title = selected;
                    if (!string.IsNullOrEmpty(category) && entries.TryGetValue(category, out var items))
                        title = category + " / " + (items.Find(item => item.Key == selected).Value ?? Path.GetFileName(selected));
                    if (isChestTier)
                        title = $"物品 / 宝箱 / {QualityNames[(int)quality]}";
                    else if (selectedShovel != null)
                        title = $"物品 / 铲子 / {selectedShovel.DisplayName}";
                    GUILayout.Label(title, EditorStyles.boldLabel);
                    GUILayout.FlexibleSpace();
                    using (new EditorGUI.DisabledScope(!hasUnsavedChanges))
                        if (GUILayout.Button("保存")) SaveChanges();
                }
                bool hasPreviewEntry = previews.TryGetValue(selected, out Sprite preview);
                if (selectedShovel != null) preview = selectedShovel.PreviewSprite;
                else if (parent == "物品" && selected != ChestKey && selected != ShovelKey && chestCatalog &&
                    Enum.TryParse(Path.GetFileName(selected), out GameDataConfig.ItemType previewType))
                    preview = chestCatalog.GetItem(previewType)?.PreviewSprite;
                if (selectedShovel != null || hasPreviewEntry)
                {
                    if (preview != null)
                    {
                        Rect area = GUILayoutUtility.GetRect(1f, Mathf.Min(150f, position.height * 0.3f), GUILayout.ExpandWidth(true));
                        if (Event.current.type == EventType.Repaint) LevelEditor.DrawSpritePreview(area, preview);
                    }
                    else EditorGUILayout.LabelField("暂无预览图", EditorStyles.centeredGreyMiniLabel);
                }
                if (parent == "场景元素")
                {
                    string key = Path.GetFileName(selected);
                    if (Enum.TryParse(key, out GameDataConfig.SceneElement element))
                    {
                        DrawDefaultScale((int)element);
                        DrawElementRules(element);
                    }
                    else if (Enum.TryParse(key, out GameDataConfig.GeologyElement door) && GameDataConfig.IsDoor((int)door))
                        DrawDefaultScale((int)door);
                }
                if (monsterPrefabs.TryGetValue(selected, out var monster) && monster)
                    DrawMonsterSenses(monster);
                using (var scroll = new EditorGUILayout.ScrollViewScope(textScroll))
                {
                    textScroll = scroll.scrollPosition;
                    if (selected == PadKey) DrawPadSettings();
                    else if (isChestTier) DrawChestSettings(quality);
                    else if (selectedShovel != null) DrawShovelSettings(selectedShovel);
                    else if (parent == "物品" && selected != ChestKey && selected != ShovelKey &&
                        Enum.TryParse(Path.GetFileName(selected), out GameDataConfig.ItemType itemType))
                        DrawOrdinaryItem(itemType);
                    if (noteStyle == null) noteStyle = new GUIStyle(EditorStyles.textArea) { wordWrap = true };
                    draft = EditorGUILayout.TextArea(draft, noteStyle, GUILayout.ExpandHeight(true));
                    hasUnsavedChanges = draft != original;
                }
            }
        }
    }

    private static Rect TreeRow(int depth, bool active)
    {
        Rect row = EditorGUILayout.GetControlRect(false, depth == 0 ? 23f : 20f);
        if (active) EditorGUI.DrawRect(row, new Color(0.24f, 0.51f, 0.85f, 0.35f));
        for (int i = 0; i < depth; i++)
            EditorGUI.DrawRect(new Rect(row.x + 7f + i * 16f, row.y, 1f, row.height),
                new Color(0.5f, 0.5f, 0.5f, 0.32f));
        row.xMin += depth * 16f;
        return row;
    }

    private void DrawTreeItem(string key, string label, int depth)
    {
        Rect row = TreeRow(depth, selected == key);
        Rect text = row;
        text.xMin += 14f; // 为折叠箭头保留空间，与同级分支的文字对齐。
        if (GUI.Button(row, GUIContent.none, GUIStyle.none)) Select(key);
        GUI.Label(text, label, selected == key ? EditorStyles.boldLabel : EditorStyles.label);
    }

    private static bool IsTreeEntry(string key)
    {
        return Path.GetDirectoryName(key) == "场景元素" &&
               Enum.TryParse(Path.GetFileName(key), out GameDataConfig.SceneElement element) &&
               GameDataConfig.IsTree((int)element);
    }

    private bool IsSelectedTree()
    {
        return !string.IsNullOrEmpty(selected) && IsTreeEntry(selected);
    }

    private void DrawChestSettings(GameDataConfig.ItemQuality quality)
    {
        if (!chestCatalog)
        {
            EditorGUILayout.HelpBox("缺少 ChestCatalog 宝箱配置。", MessageType.Error);
            return;
        }
        using (var data = new SerializedObject(chestCatalog))
        {
            var tier = data.FindProperty("tiers").GetArrayElementAtIndex((int)quality);
            DrawItemSettings(tier, quality);
            EditorGUILayout.LabelField("出现的地下深度（含两端）", EditorStyles.boldLabel);
            var minDepth = tier.FindPropertyRelative("minDepth");
            var maxDepth = tier.FindPropertyRelative("maxDepth");
            // 切换品质时会复用这两个控件的位置，避免延迟提交把旧输入写入新条目。
            EditorGUI.BeginChangeCheck();
            int shallowest = EditorGUILayout.IntField("最浅层数", minDepth.intValue);
            int deepest = EditorGUILayout.IntField("最深层数（0 为不限）", maxDepth.intValue);
            if (EditorGUI.EndChangeCheck())
            {
                minDepth.intValue = Mathf.Max(1, shallowest);
                maxDepth.intValue = deepest <= 0 ? 0 : Mathf.Max(minDepth.intValue, deepest);
                depthWeightPage = 0;
            }

            DrawDepthWeights(tier.FindPropertyRelative("depthWeights"), Mathf.Max(1, minDepth.intValue),
                maxDepth.intValue);

            EditorGUILayout.HelpBox("宝箱内部空间与背包占格使用相同的形状。", MessageType.None);

            EditorGUILayout.LabelField("掉落品质（权重 / 实际概率）", EditorStyles.boldLabel);
            var weights = tier.FindPropertyRelative("weights");
            long total = 0;
            for (int i = 0; i < weights.arraySize; i++) total += weights.GetArrayElementAtIndex(i).intValue;
            for (int i = 0; i < QualityNames.Length; i++)
            {
                var weight = weights.GetArrayElementAtIndex(i);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(QualityNames[i], GUILayout.Width(42));
                    int next = Mathf.Max(0, EditorGUILayout.DelayedIntField(weight.intValue));
                    if (next != weight.intValue && total - weight.intValue + next > 0) weight.intValue = next;
                    double chance = chestCatalog.Get(quality).Probability((GameDataConfig.ItemQuality)i);
                    GUILayout.Label(chance.ToString("P1"), GUILayout.Width(64));
                }
            }
            if (data.ApplyModifiedProperties()) AssetDatabase.SaveAssetIfDirty(chestCatalog);
        }
        EditorGUILayout.LabelField("设计笔记", EditorStyles.boldLabel);
    }

    private void DrawDepthWeights(SerializedProperty weights, int firstDepth, int maxDepth)
    {
        EditorGUILayout.LabelField("生成层数（权重 / 实际概率）", EditorStyles.boldLabel);
        if (maxDepth == 0)
            EditorGUILayout.LabelField("最深层数不限时，关卡生成使用最浅层。", EditorStyles.wordWrappedMiniLabel);

        int lastDepth = Mathf.Max(firstDepth, maxDepth);
        int depthCount = lastDepth - firstDepth + 1;
        long total = depthCount;
        for (int i = weights.arraySize - 1; i >= 0; i--)
        {
            var entry = weights.GetArrayElementAtIndex(i);
            int depth = entry.FindPropertyRelative("depth").intValue;
            if (depth < firstDepth || depth > lastDepth)
                weights.DeleteArrayElementAtIndex(i);
            else
                total += Mathf.Max(0, entry.FindPropertyRelative("weight").intValue) - 1L;
        }

        if (total <= 0)
        {
            SetDepthWeight(weights, firstDepth, 1);
            total = 1;
        }

        int lastPage = (depthCount - 1) / DepthWeightsPerPage;
        depthWeightPage = Mathf.Clamp(depthWeightPage, 0, lastPage);
        if (lastPage > 0)
            depthWeightPage = Mathf.Clamp(EditorGUILayout.IntField("权重页码", depthWeightPage + 1),
                1, lastPage + 1) - 1;

        int start = depthWeightPage * DepthWeightsPerPage;
        int count = Mathf.Min(DepthWeightsPerPage, depthCount - start);
        for (int i = 0; i < count; i++)
        {
            int depth = firstDepth + start + i;
            int index = FindDepthWeightIndex(weights, depth);
            int current = 1;
            if (index < weights.arraySize)
            {
                var entry = weights.GetArrayElementAtIndex(index);
                if (entry.FindPropertyRelative("depth").intValue == depth)
                    current = Mathf.Max(0, entry.FindPropertyRelative("weight").intValue);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                int next = Mathf.Max(0, EditorGUILayout.IntField($"第 {depth} 层", current));
                if (next != current && total - current + next > 0)
                {
                    SetDepthWeight(weights, depth, next);
                    total += (long)next - current;
                    current = next;
                }
                GUILayout.Label(((double)current / total).ToString("P1"), GUILayout.Width(64));
            }
        }
    }

    private static int FindDepthWeightIndex(SerializedProperty weights, int depth)
    {
        int low = 0;
        int high = weights.arraySize;
        while (low < high)
        {
            int middle = low + (high - low) / 2;
            if (weights.GetArrayElementAtIndex(middle).FindPropertyRelative("depth").intValue < depth)
                low = middle + 1;
            else
                high = middle;
        }
        return low;
    }

    private static void SetDepthWeight(SerializedProperty weights, int depth, int weight)
    {
        int index = FindDepthWeightIndex(weights, depth);
        if (index == weights.arraySize ||
            weights.GetArrayElementAtIndex(index).FindPropertyRelative("depth").intValue != depth)
            weights.InsertArrayElementAtIndex(index);

        var entry = weights.GetArrayElementAtIndex(index);
        entry.FindPropertyRelative("depth").intValue = depth;
        entry.FindPropertyRelative("weight").intValue = weight;
    }

    private void DrawOrdinaryItem(GameDataConfig.ItemType type)
    {
        if (!chestCatalog) return;
        using (var data = new SerializedObject(chestCatalog))
        {
            string name = type.ToString();
            var item = data.FindProperty(char.ToLowerInvariant(name[0]) + name.Substring(1));
            DrawItemSettings(item, null, isLevelKey: type == GameDataConfig.ItemType.Key);
            if (type == GameDataConfig.ItemType.BaitMeat)
            {
                EditorGUILayout.PropertyField(item.FindPropertyRelative("eatSeconds"), new GUIContent("进食时间（秒）"));
                EditorGUILayout.PropertyField(item.FindPropertyRelative("idleFrames"), new GUIContent("地面动画帧"), true);
            }
            if (type == GameDataConfig.ItemType.SpeedPotion)
            {
                EditorGUILayout.PropertyField(item.FindPropertyRelative("bonusSpeed"), new GUIContent("额外移速（格/秒）"));
                EditorGUILayout.PropertyField(item.FindPropertyRelative("duration"), new GUIContent("持续时间（秒）"));
            }
            if (data.ApplyModifiedProperties()) AssetDatabase.SaveAssetIfDirty(chestCatalog);
        }
        EditorGUILayout.LabelField("设计笔记", EditorStyles.boldLabel);
    }

    private void DrawShovelSettings(ChestCatalog.Shovel selectedShovel)
    {
        using (var data = new SerializedObject(chestCatalog))
        {
            var items = data.FindProperty("shovels");
            int index = 0;
            while (index < items.arraySize && !ReferenceEquals(chestCatalog.Shovels[index], selectedShovel))
                index++;
            if (index == items.arraySize) return;

            var shovel = items.GetArrayElementAtIndex(index);
            EditorGUILayout.PropertyField(shovel.FindPropertyRelative("displayName"), new GUIContent("名称"));
            Rect idField = EditorGUI.PrefixLabel(EditorGUILayout.GetControlRect(), new GUIContent("铲子编号"));
            EditorGUI.SelectableLabel(idField, selectedShovel.Id);
            DrawItemSettings(shovel, null);

            EditorGUILayout.LabelField("探测", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(shovel.FindPropertyRelative("scanRadius"),
                new GUIContent("探测广度（格）", "以冒险者为原点的曼哈顿距离，忽略场景元素阻挡。"));
            EditorGUILayout.PropertyField(shovel.FindPropertyRelative("scanDepth"),
                new GUIContent("探测深度（层）", "在每个格当前已挖深度的基础上继续向下探测。"));
            var precision = shovel.FindPropertyRelative("scanPrecision");
            precision.enumValueIndex = EditorGUILayout.Popup("探测精度", precision.enumValueIndex,
                ScanPrecisionNames);
            EditorGUILayout.PropertyField(shovel.FindPropertyRelative("scanSeconds"), new GUIContent("探测耗时（秒）"));

            EditorGUILayout.LabelField("挖掘", EditorStyles.boldLabel);
            var mode = shovel.FindPropertyRelative("digMode");
            mode.enumValueIndex = EditorGUILayout.Popup("挖掘方式", mode.enumValueIndex, DigModeNames);
            if (mode.enumValueIndex == (int)ChestCatalog.DigMode.Manual)
                EditorGUILayout.PropertyField(shovel.FindPropertyRelative("clicksPerLayer"), new GUIContent("挖掘速度（次/层）"));
            else
                EditorGUILayout.PropertyField(shovel.FindPropertyRelative("digSecondsPerLayer"), new GUIContent("挖掘速度（秒/层）"));

            if (data.ApplyModifiedProperties()) AssetDatabase.SaveAssetIfDirty(chestCatalog);
        }
        EditorGUILayout.LabelField("设计笔记", EditorStyles.boldLabel);
    }

    private static readonly string[] ScanPrecisionNames = { "大致范围和数量", "准确网格和数量", "准确网格、数量和品质" };
    private static readonly string[] DigModeNames = { "手动", "自动" };

    private static void DrawItemSettings(SerializedProperty item, GameDataConfig.ItemQuality? fixedQuality,
        bool isLevelKey = false)
    {
        EditorGUILayout.PropertyField(item.FindPropertyRelative("previewSprite"), new GUIContent("UI 图标"));
        EditorGUILayout.PropertyField(item.FindPropertyRelative("worldPrefab"), new GUIContent("场景掉落预制体"));
        if (!fixedQuality.HasValue)
        {
            var sources = item.FindPropertyRelative("sources");
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel(new GUIContent("获取来源", "可多选或不选。商店还要求购买价格大于零。"));
                var flags = (ChestCatalog.ItemSource)sources.intValue;
                bool shop = !isLevelKey && GUILayout.Toggle((flags & ChestCatalog.ItemSource.Shop) != 0, "商店获取");
                bool chest = GUILayout.Toggle((flags & ChestCatalog.ItemSource.Chest) != 0, "宝箱获取");
                sources.intValue = (shop ? (int)ChestCatalog.ItemSource.Shop : 0) |
                    (chest ? (int)ChestCatalog.ItemSource.Chest : 0);
            }
        }
        if (isLevelKey)
            EditorGUILayout.HelpBox("每关只有一把钥匙。未勾选宝箱获取时，钥匙出现在入口。通关时消耗，不进入仓库。", MessageType.Info);
        else
        {
            EditorGUILayout.PropertyField(item.FindPropertyRelative("price"), new GUIContent("购买价格"));
            EditorGUILayout.PropertyField(item.FindPropertyRelative("sellPrice"), new GUIContent("出售价格"));
        }
        EditorGUILayout.LabelField("同格交互选项", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(item.FindPropertyRelative("allowPickup"), new GUIContent("拾起"));
        if (fixedQuality.HasValue)
        {
            EditorGUILayout.PropertyField(item.FindPropertyRelative("allowOpen"), new GUIContent("打开"));
            EditorGUILayout.LabelField("开箱后可用操作", "销毁、查看");
        }
        EditorGUILayout.PropertyField(item.FindPropertyRelative("allowDestroy"), new GUIContent("销毁"));
        EditorGUILayout.PropertyField(item.FindPropertyRelative("allowInteraction"),
            new GUIContent("特殊交互", "点击后触发场景预制体上 WorldPickup 的 Interaction 事件。"));
        var quality = item.FindPropertyRelative("quality");
        if (fixedQuality.HasValue)
            EditorGUILayout.LabelField("物品品质", QualityNames[(int)fixedQuality.Value]);
        else
            quality.enumValueIndex = EditorGUILayout.Popup("物品品质", quality.enumValueIndex, QualityNames);
        var description = item.FindPropertyRelative("description");
        EditorGUILayout.PropertyField(description, new GUIContent("物品描述"));
        var shape = item.FindPropertyRelative("shape");
        EditorGUILayout.LabelField(fixedQuality.HasValue ? "宝箱占格及内部空间（点击切换）" : "背包占格（点击切换）", EditorStyles.boldLabel);
        for (int y = 0; y < ChestCatalog.ShapeSize; y++)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                for (int x = 0; x < ChestCatalog.ShapeSize; x++)
                {
                    int bit = 1 << (y * ChestCatalog.ShapeSize + x);
                    bool used = (shape.intValue & bit) != 0;
                    bool next = GUILayout.Toggle(used, used ? "■" : "", "Button", GUILayout.Width(24), GUILayout.Height(24));
                    if (next != used && (next || shape.intValue != bit)) shape.intValue ^= bit;
                }
            }
        }
        int cells = 0;
        for (int bits = shape.intValue; bits != 0; bits &= bits - 1) cells++;
        if (cells == 1)
        {
            var cost = item.FindPropertyRelative("singleCellCost");
            float next = EditorGUILayout.DelayedFloatField("单件占用（格）", cost.floatValue);
            if (next > 0f && next <= 1f) cost.floatValue = next;
            EditorGUILayout.LabelField($"每格可装 {ChestCatalog.Item.StackLimitFor(cost.floatValue)} 个");
        }
        else EditorGUILayout.LabelField($"单件占用 {cells} 格");
    }

    private static void DrawDefaultScale(int id)
    {
        var rules = SceneElementRules.Shared;
        if (!rules) return;
        float current = SceneElementRules.DefaultScale(id);
        float next = EditorGUILayout.DelayedFloatField(new GUIContent("初始缩放", "仅用于新放置的元素，不改变已保存的关卡。"), current);
        next = Mathf.Clamp(next, SceneElementRules.MinScale, SceneElementRules.MaxScale);
        float unit = GameDataConfig.IsDoor(id) ? 1f : GameDataConfig.SceneElementDefaultSizeInCells;
        EditorGUILayout.LabelField($"默认长边约 {current * unit:0.##} 格，缩放范围 0.25～4", EditorStyles.miniLabel);
        if (float.IsNaN(next) || Mathf.Approximately(current, next)) return;
        Undo.RecordObject(rules, "修改场景元素初始缩放");
        rules.SetDefaultScale(id, next);
        EditorUtility.SetDirty(rules);
        AssetDatabase.SaveAssetIfDirty(rules);
    }

    private static void DrawElementRules(GameDataConfig.SceneElement element)
    {
        var rules = SceneElementRules.Shared;
        if (!rules) return;
        var previous = rules.Get(element);
        var updated = SceneElementRules.Traits.None;
        EditorGUILayout.HelpBox("装饰物不影响网格属性，请在关卡编辑器中编辑网格类型。", MessageType.Info);
        bool showInEditor = EditorGUILayout.Toggle("在关卡编辑器中显示",
            (previous & SceneElementRules.Traits.HideInLevelEditor) == 0);
        if (!showInEditor) updated |= SceneElementRules.Traits.HideInLevelEditor;
        if (updated == previous) return;
        Undo.RecordObject(rules, "修改场景元素参数");
        rules.Set(element, updated);
        EditorUtility.SetDirty(rules);
        AssetDatabase.SaveAssetIfDirty(rules);
    }

    private static void DrawPadSettings()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Res/Prefabs/ForestPad.prefab");
        var surface = prefab ? prefab.GetComponent<ForestPadSurface>() : null;
        var pad = prefab ? prefab.GetComponentInChildren<ForestPad>(true) : null;
        if (!surface || !pad)
        {
            EditorGUILayout.HelpBox("请检查 ForestPad 预制体及其摇杆组件。", MessageType.Error);
            return;
        }

        using (var input = new SerializedObject(pad))
        using (var layout = new SerializedObject(surface))
        {
            EditorGUILayout.PropertyField(input.FindProperty("holdSeconds"), new GUIContent("长按判定（秒）", "提前松开为轻点，达到此时间开始连续挖掘。"));
            EditorGUILayout.PropertyField(input.FindProperty("dragThreshold"), new GUIContent("拖动阈值（短边比例）"));
            EditorGUILayout.PropertyField(layout.FindProperty("screenX"), new GUIContent("水平位置（从左）"));
            EditorGUILayout.PropertyField(layout.FindProperty("screenY"), new GUIContent("垂直位置（从下）"));
            EditorGUILayout.PropertyField(layout.FindProperty("padScale"), new GUIContent("轮盘缩放"));
            if (input.ApplyModifiedProperties() | layout.ApplyModifiedProperties())
                PrefabUtility.SavePrefabAsset(prefab);
        }
        EditorGUILayout.HelpBox("参数自动保存到摇杆预制体。长按每挖一层转一圈，可在「物品 / 铲子」调整每层次数或耗时。", MessageType.Info);
    }

    private static void DrawMonsterSenses(MonsterPatrolView monster)
    {
        using (var data = new SerializedObject(monster))
        {
            EditorGUILayout.LabelField("首次发现介绍", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(data.FindProperty("introductionName"), new GUIContent("怪物名称"));
            EditorGUILayout.PropertyField(data.FindProperty("introductionIllustration"), new GUIContent("怪物立绘"));
            EditorGUILayout.PropertyField(data.FindProperty("introductionTrait"), new GUIContent("特性说明"));
            var illustration = data.FindProperty("introductionIllustration").objectReferenceValue as Sprite;
            if (illustration)
            {
                Rect preview = GUILayoutUtility.GetRect(1f, 150f, GUILayout.ExpandWidth(true));
                if (Event.current.type == EventType.Repaint) LevelEditor.DrawSpritePreview(preview, illustration);
            }
            if (monster is BoarView)
            {
                EditorGUILayout.PropertyField(data.FindProperty("lockSeconds"), new GUIContent("冲撞锁定时间（秒）"));
                EditorGUILayout.PropertyField(data.FindProperty("chargeSpeed"), new GUIContent("冲撞速度（格/秒）"));
            }
            EditorGUILayout.PropertyField(data.FindProperty("visionRange"), new GUIContent("视觉距离（格）", "按曼哈顿距离检查前方及左右两侧，背后不可见。视线可被遮挡，0 表示关闭。"));
            EditorGUILayout.PropertyField(data.FindProperty("hearingRange"), new GUIContent("听觉距离（格）", "只能听到正在移动的冒险者。0 表示关闭。"));
            EditorGUILayout.PropertyField(data.FindProperty("smellRange"), new GUIContent("嗅觉距离（格）", "搜索冒险者最近 3 秒留下的气味，仅靠嗅觉时沿有气味的格子追踪。0 表示关闭。"));
            EditorGUILayout.PropertyField(data.FindProperty("patrolAllowsPassableElements"), new GUIContent("巡逻可进入可穿过元素"));
            EditorGUILayout.PropertyField(data.FindProperty("chaseAllowsPassableElements"), new GUIContent("追击可进入可穿过元素"));
            if (data.ApplyModifiedProperties()) PrefabUtility.SavePrefabAsset(monster.gameObject);
        }
    }
}
