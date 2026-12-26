using UnityEditor;
using UnityEngine;

namespace ZhiNuo.BrowserPreview
{
    public sealed class BrowserPreviewWindow : EditorWindow
    {
        int selected;
        string qrAddress;
        Texture2D qr;
        Vector2 scroll;
        [MenuItem("ZhiNuo/浏览器试玩")]
        public static void Open()
        {
            var window=GetWindow<BrowserPreviewWindow>("浏览器试玩");
            window.minSize=new Vector2(380,460);
        }

        void OnInspectorUpdate()=>Repaint();

        void OnDisable()
        {
            if(qr)DestroyImmediate(qr);
        }

        void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            DrawControls();
            EditorGUILayout.EndScrollView();
        }

        void DrawControls()
        {
            EditorGUILayout.HelpBox("按 Build Settings 中启用的场景构建完整游戏。手机与电脑连接同一局域网即可访问。",MessageType.Info);
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || BrowserPreview.IsBuilding)) {
                BrowserPreview.DevelopmentBuild=EditorGUILayout.ToggleLeft("Development Build",BrowserPreview.DevelopmentBuild);
                if(GUILayout.Button("构建并运行完整游戏",GUILayout.Height(42)))
                    Try(()=>BrowserPreview.BuildAndOpen());
            }
            using(new EditorGUI.DisabledScope(!BrowserPreview.HasBuild || BrowserPreview.IsBuilding))
            if(GUILayout.Button("打开上次构建（快速试玩）"))
                Try(()=>{BrowserPreview.Start();Application.OpenURL(BrowserPreview.LocalUrl);});
            if(!string.IsNullOrEmpty(BrowserPreview.LastStatus))
                EditorGUILayout.LabelField(BrowserPreview.LastStatus,EditorStyles.wordWrappedLabel);
            if(BrowserPreview.HasPlatformBackup)
                if(GUILayout.Button("恢复原微信/抖音平台配置"))
                {
                    if(EditorUtility.DisplayDialog("恢复平台","恢复后 Unity 将重新编译脚本，并停止当前试玩服务。","恢复","取消"))
                        Try(BrowserPreview.RestorePlatform);
                }
            if(!BrowserPreview.IsRunning)return;
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.SelectableLabel(BrowserPreview.LocalUrl,GUILayout.Height(20));
            if(GUILayout.Button("打开电脑试玩",GUILayout.Width(100)))Application.OpenURL(BrowserPreview.LocalUrl);
            EditorGUILayout.EndHorizontal();
            var urls=BrowserPreview.LanUrls();
            if(urls.Length>0)
            {
                selected=Mathf.Clamp(selected,0,urls.Length-1);
                selected=EditorGUILayout.Popup("手机局域网地址",selected,urls);
                string address=urls[selected];
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.SelectableLabel(address,GUILayout.Height(20));
                if(GUILayout.Button("复制",GUILayout.Width(46)))EditorGUIUtility.systemCopyBuffer=address;
                EditorGUILayout.EndHorizontal();
                if(qrAddress!=address || !qr)
                {
                    if(qr)DestroyImmediate(qr);
                    qrAddress=address;
                    qr=PreviewQr.Create(address);
                }
                if(qr)
                {
                    var rect=GUILayoutUtility.GetRect(264,264,GUILayout.Width(264),GUILayout.Height(264));
                    GUI.DrawTexture(rect,qr,ScaleMode.StretchToFill,false);
                }
                EditorGUILayout.LabelField("连通性检测");
                EditorGUILayout.SelectableLabel(address+"health",GUILayout.Height(20));
            }
            else EditorGUILayout.HelpBox("未发现有效局域网 IPv4 地址。",MessageType.Warning);
            if(GUILayout.Button("停止试玩服务"))BrowserPreview.Stop();
        }

        static void Try(System.Action action)
        {
            try{action();}
            catch(System.Exception e){Debug.LogException(e);EditorUtility.DisplayDialog("浏览器试玩",e.Message,"确定");}
        }
    }
}


