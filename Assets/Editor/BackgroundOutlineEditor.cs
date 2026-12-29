using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 背景图共用的直线轮廓，坐标从图片左上角起算。
public sealed class BackgroundOutlineEditor : EditorWindow
{
    private BackgroundLayoutCatalog catalog;
    private Sprite sprite;
    private readonly List<Vector2> points = new List<Vector2>();
    private int width, height, dragging = -1;
    private bool dirty;

    public static void Open(BackgroundLayoutCatalog source, Sprite image, int gridWidth, int gridHeight)
    {
        var window = GetWindow<BackgroundOutlineEditor>("背景区域");
        window.catalog = source;
        window.sprite = image;
        window.width = gridWidth;
        window.height = gridHeight;
        window.points.Clear();
        var entry = source.Find(image);
        if (entry != null && entry.outline != null) window.points.AddRange(entry.outline);
        window.dirty = false;
        window.Show();
    }

    private void OnGUI()
    {
        if (!catalog || !sprite) { EditorGUILayout.HelpBox("请从关卡编辑器选择背景。", MessageType.Info); return; }
        EditorGUILayout.HelpBox("左键添加或拖动顶点，右键删除顶点。顶点按顺序连接并自动闭合。保存后同一背景的关卡共用此区域。", MessageType.Info);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("撤销最后一点") && points.Count > 0) { points.RemoveAt(points.Count - 1); dirty = true; }
            if (GUILayout.Button("清空轮廓")) { points.Clear(); dirty = true; }
            using (new EditorGUI.DisabledScope(points.Count < 3))
                if (GUILayout.Button("保存轮廓")) Save();
        }
        Rect available = GUILayoutUtility.GetRect(100, 10000, 100, 10000, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        float scale = Mathf.Min(available.width / sprite.rect.width, available.height / sprite.rect.height);
        Vector2 size = sprite.rect.size * scale;
        Rect image = new Rect(available.center - size * 0.5f, size);
        Rect r = sprite.textureRect;
        GUI.DrawTextureWithTexCoords(image, sprite.texture, new Rect(r.x / sprite.texture.width, r.y / sprite.texture.height,
            r.width / sprite.texture.width, r.height / sprite.texture.height));
        Vector2 Screen(Vector2 p) => image.position + Vector2.Scale(p, image.size);
        Handles.BeginGUI();
        Handles.color = Color.cyan;
        for (int i = 0; i < points.Count; i++)
        {
            if (i > 0) Handles.DrawLine(Screen(points[i - 1]), Screen(points[i]), 2f);
            if (i == points.Count - 1 && points.Count > 2) Handles.DrawLine(Screen(points[i]), Screen(points[0]), 2f);
            Handles.DrawSolidDisc(Screen(points[i]), Vector3.forward, 5f);
        }
        Handles.EndGUI();
        var e = Event.current;
        if (e.type == EventType.MouseDown && image.Contains(e.mousePosition))
        {
            int hit = points.FindIndex(p => Vector2.Distance(Screen(p), e.mousePosition) <= 10f);
            if (e.button == 1 && hit >= 0) { points.RemoveAt(hit); dirty = true; e.Use(); }
            else if (e.button == 0)
            {
                if (hit < 0) { points.Add(Normalize(e.mousePosition)); hit = points.Count - 1; dirty = true; }
                dragging = hit;
                GUIUtility.hotControl = GUIUtility.GetControlID(FocusType.Passive);
                e.Use();
            }
        }
        else if (e.type == EventType.MouseDrag && dragging >= 0)
        {
            points[dragging] = Normalize(e.mousePosition); dirty = true; e.Use(); Repaint();
        }
        else if (e.type == EventType.MouseUp && dragging >= 0)
        {
            dragging = -1; GUIUtility.hotControl = 0; e.Use();
        }
        if (dirty) Repaint();
        Vector2 Normalize(Vector2 p) => new Vector2(Mathf.Clamp01((p.x - image.x) / image.width),
            Mathf.Clamp01((p.y - image.y) / image.height));
    }

    private void Save()
    {
        Undo.RecordObject(catalog, "保存背景区域");
        var previous = new List<Vector2>(catalog.Find(sprite).outline);
        catalog.SetOutline(sprite, points);
        if (!catalog.TryFit(sprite, width, height, out _))
        {
            catalog.SetOutline(sprite, previous);
            ShowNotification(new GUIContent("轮廓无有效区域，请调整顶点"));
            return;
        }
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        dirty = false;
    }
}
