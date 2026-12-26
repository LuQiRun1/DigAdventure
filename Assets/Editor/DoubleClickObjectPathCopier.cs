#if UNITY_EDITOR
// Copy this file into another Unity project's Assets/Editor folder.
// Middle-click a GameObject in Hierarchy, Scene view, or an expanded Project asset.
// Prefab Mode is supported. A nested prefab starts its own path; ordinary scene
// objects use their scene hierarchy root. Names are copied exactly as authored.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
#if UNITY_2021_2_OR_NEWER
using UnityEditor.SceneManagement;
#else
using UnityEditor.Experimental.SceneManagement;
#endif

namespace PortableEditorTools
{
    [InitializeOnLoad]
    internal static class DoubleClickObjectPathCopier
    {
        private static int lastCopiedInstanceId;
        private static double lastCopiedTime = -1;

        static DoubleClickObjectPathCopier()
        {
            EditorApplication.hierarchyWindowItemOnGUI += OnHierarchyItemGUI;
            EditorApplication.projectWindowItemOnGUI += OnProjectItemGUI;
            SceneView.duringSceneGui += OnSceneGUI;
        }

        #region Middle-click handling
        private static bool IsMiddleClick(Event current)
        {
            // rawType also works when Unity has already consumed the mouse event.
            return current != null && current.rawType == UnityEngine.EventType.MouseDown &&
                current.button == 2 && !current.alt;
        }

        private static void OnHierarchyItemGUI(int instanceId, Rect selectionRect)
        {
            if (!IsMiddleClick(Event.current) || !selectionRect.Contains(Event.current.mousePosition)) return;
            CopyPath(EditorUtility.InstanceIDToObject(instanceId) as GameObject);
            // Do not consume the event: Unity's normal mouse interaction still runs.
        }

        private static void OnSceneGUI(SceneView sceneView)
        {
            if (!IsMiddleClick(Event.current)) return;
            CopyPath(HandleUtility.PickGameObject(Event.current.mousePosition, false));
        }

        private static void OnProjectItemGUI(string guid, Rect selectionRect)
        {
            if (!IsMiddleClick(Event.current) || !selectionRect.Contains(Event.current.mousePosition)) return;
            string assetPath = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(assetPath)) return;
            // Project's GUI callback supplies an asset GUID, not a child's instance
            // ID. Wait until Unity finishes updating selection before reading it.
            EditorApplication.delayCall += () => CopyProjectSelection(assetPath);
        }

        private static void CopyProjectSelection(string assetPath)
        {
            GameObject selected = Selection.activeGameObject;
            if (selected != null)
            {
                if (AssetDatabase.GetAssetPath(selected) == assetPath)
                {
                    CopyPath(selected);
                    return;
                }
                var stage = PrefabStageUtility.GetPrefabStage(selected);
                if (stage != null && stage.assetPath == assetPath)
                {
                    CopyPath(selected);
                    return;
                }
            }
            // Middle-clicking the prefab/model asset itself copies its root name.
            CopyPath(AssetDatabase.LoadAssetAtPath<GameObject>(assetPath));
        }
        #endregion

        #region Hierarchy path and clipboard
        private static Transform FindPathRoot(GameObject target)
        {
            GameObject prefabRoot = PrefabUtility.GetNearestPrefabInstanceRoot(target);
            if (prefabRoot != null) return prefabRoot.transform;

            var stage = PrefabStageUtility.GetPrefabStage(target);
            if (stage != null && stage.prefabContentsRoot != null)
                return stage.prefabContentsRoot.transform;

            return target.transform.root;
        }

        private static void CopyPath(GameObject target)
        {
            if (target == null) return;
            double now = EditorApplication.timeSinceStartup;
            int instanceId = target.GetInstanceID();
            if (instanceId == lastCopiedInstanceId && now - lastCopiedTime < 0.1) return;

            Transform root = FindPathRoot(target);
            var parts = new List<string>();
            for (Transform current = target.transform; current != null; current = current.parent)
            {
                parts.Add(current.name);
                if (current == root) break;
            }
            parts.Reverse();
            string path = string.Join("/", parts);
            EditorGUIUtility.systemCopyBuffer = path;
            lastCopiedInstanceId = instanceId;
            lastCopiedTime = now;

            EditorWindow window = EditorWindow.mouseOverWindow;
            if (window != null) window.ShowNotification(new GUIContent("已复制路径：" + path));
        }
        #endregion
    }
}
#endif
