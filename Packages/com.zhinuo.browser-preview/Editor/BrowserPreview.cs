using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ZhiNuo.BrowserPreview
{
    [InitializeOnLoad]
    public static class BrowserPreview
    {
        const string PendingBuild="ZhiNuo.BrowserPreview.PendingBuild";
        const string DevelopmentBuildKey="ZhiNuo.BrowserPreview.DevelopmentBuild";
        static string PlatformBackupKey=>"ZhiNuo.BrowserPreview.OriginalWebGLDefines."+Application.dataPath;
        public static bool DevelopmentBuild {
            get => SessionState.GetBool(DevelopmentBuildKey,false);
            set => SessionState.SetBool(DevelopmentBuildKey,value);
        }

        public static bool HasPlatformBackup=>EditorPrefs.HasKey(PlatformBackupKey);
        public static string BuildDirectory => Path.GetFullPath(Path.Combine(Application.dataPath,"../BrowserPreviewBuild/Player"));
        public static bool HasBuild => File.Exists(Path.Combine(BuildDirectory,"index.html"));
        public static bool IsRunning => listener!=null;
        public static bool IsBuilding {get;private set;}
        public static int Port {get;private set;}
        public static string LastStatus {get;private set;}="";
        static TcpListener listener;
        static Thread worker;

        static BrowserPreview()
        {
            AssemblyReloadEvents.beforeAssemblyReload+=Stop;
            EditorApplication.quitting+=Stop;
            EditorApplication.delayCall+=RunPending;
        }

        public static string LocalUrl => "http://127.0.0.1:"+Port+"/";

        public static string[] LanUrls()
        {
            if(!IsRunning)return Array.Empty<string>();
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(n=>n.OperationalStatus==OperationalStatus.Up &&
                    (n.NetworkInterfaceType==NetworkInterfaceType.Ethernet || n.NetworkInterfaceType==NetworkInterfaceType.Wireless80211))
                .SelectMany(n=>n.GetIPProperties().UnicastAddresses)
                .Where(a=>a.Address.AddressFamily==AddressFamily.InterNetwork && !IPAddress.IsLoopback(a.Address))
                .Select(a=>"http://"+a.Address+":"+Port+"/")
                .Distinct().ToArray();
        }

        public static void BuildAndOpen()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请先退出 Unity 播放模式。");
            if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL,BuildTarget.WebGL))
                throw new InvalidOperationException("请在 Unity Hub 为当前编辑器安装 WebGL Build Support。");
            if(EditorUserBuildSettings.activeBuildTarget==BuildTarget.WebGL)
            {
                if(NeedsH5Platform())
                {
                    if(!EditorUtility.DisplayDialog("切换到浏览器 H5 平台","检测到微信或抖音小游戏平台宏。为普通浏览器构建，需要切换成 ONLY_WEBGL，并备份原平台宏。试玩完成可点击恢复原平台配置。","切换并构建","取消"))return;
                    SessionState.SetBool(PendingBuild,true);
                    SwitchToH5();
                    LastStatus="正在切换 H5 平台，脚本编译后自动构建。";
                    return;
                }
                Build();
                Start();
                Application.OpenURL(LocalUrl);
                return;
            }
            SessionState.SetBool(PendingBuild,true);
            if(!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL,BuildTarget.WebGL))
            {
                SessionState.EraseBool(PendingBuild);
                throw new InvalidOperationException("无法切换到 WebGL 构建目标。");
            }
            EditorApplication.delayCall+=RunPending;
            LastStatus="正在切换 WebGL，完成后自动构建并打开浏览器。";
        }

        static void RunPending()
        {
            if(!SessionState.GetBool(PendingBuild,false))return;
            if(EditorApplication.isCompiling || EditorApplication.isUpdating){EditorApplication.delayCall+=RunPending;return;}
            SessionState.EraseBool(PendingBuild);
            try{BuildAndOpen();}
            catch(Exception e){LastStatus=e.Message;Debug.LogException(e);EditorUtility.DisplayDialog("浏览器试玩",e.Message,"确定");}
        }

        public static bool NeedsH5Platform()
        {
            string defines=PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.WebGL);
            var values=defines.Split(';').Select(value=>value.Trim());
            return values.Contains("WX_MINI") || values.Contains("DY_MINI");
        }

        public static string H5Defines(string defines)
        {
            var platform=new[]{"WX_MINI","DY_MINI","TY_SDK","ZS_SDK"};
            return string.Join(";",defines.Split(';').Select(value=>value.Trim())
                .Where(value=>value.Length>0 && !platform.Contains(value))
                .Concat(new[]{"ONLY_WEBGL"}).Distinct());
        }

        public static void SwitchToH5()
        {
            string original=PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.WebGL);
            if(!HasPlatformBackup)EditorPrefs.SetString(PlatformBackupKey,original);
            PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.WebGL,H5Defines(original));
        }

        public static void RestorePlatform()
        {
            if(!HasPlatformBackup)return;
            string original=EditorPrefs.GetString(PlatformBackupKey);
            EditorPrefs.DeleteKey(PlatformBackupKey);
            SessionState.EraseBool(PendingBuild);
            PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.WebGL,original);
            LastStatus="已恢复原 WebGL 平台宏";
        }

        private static string PatchIndexHtml(string html)
        {
            if(!html.Contains("unity-container")||!html.Contains("unity-canvas")||!html.Contains("unity-footer"))return html;
            const string css="<style>html,body{margin:0;width:100%;height:100%;overflow:hidden;background:#000}#unity-container{position:fixed!important;inset:0!important;transform:none!important;width:100%!important;height:100%!important;display:flex!important;align-items:center!important;justify-content:center!important}.unity-mobile #unity-canvas{width:100%!important;height:100%!important}#unity-footer{display:none!important}</style>";
            html=html.Replace("</head>",css+"</head>");
            const double ratio=1080.0/1920.0;
            string desktopResize=
                "var __bpRatio = "+ratio.ToString("G17",System.Globalization.CultureInfo.InvariantCulture)+";\n"+
                "        function __bpResizeDesktop() {\n"+
                "          var h = window.innerHeight || 960;\n"+
                "          var w = h * __bpRatio;\n"+
                "          if (window.innerWidth && w > window.innerWidth) {\n"+
                "            w = window.innerWidth;\n"+
                "            h = w / __bpRatio;\n"+
                "          }\n"+
                "          canvas.style.width = Math.floor(w) + \"px\";\n"+
                "          canvas.style.height = Math.floor(h) + \"px\";\n"+
                "        }\n"+
                "        __bpResizeDesktop();\n"+
                "        window.addEventListener(\"resize\", __bpResizeDesktop);";
            return System.Text.RegularExpressions.Regex.Replace(
                html,
                @"canvas\.style\.width\s*=\s*""\d+px"";\s*canvas\.style\.height\s*=\s*""\d+px"";",
                desktopResize);
        }

        // Known void analytics bridge methods. Avoid creating a fake wx object or changing the original game SDK.
        public static string GuardUmeng(string javascript)
        {
            const string names="_UM_(?:SetOpenid|Trace|Event2Int|Event_Int|EventDynamic|Event)";
            const string guard="if(typeof wx===\"undefined\"||!wx.uma){return;}";
            var pattern=@"((?:\bfunction\s+"+names+@"|\b"+names+@"\s*[:=]\s*function)\s*\([^)]*\)\s*\{)(?!if\(typeof wx)";
            return System.Text.RegularExpressions.Regex.Replace(javascript,pattern,match=>match.Groups[1].Value+guard);
        }

        public static void Build()
        {
            if(IsBuilding)throw new InvalidOperationException("正在构建。");
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请先退出 Unity 播放模式。");
            if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.WebGL)throw new InvalidOperationException("请先切换到 WebGL。");
            var scenes=EditorBuildSettings.scenes.Where(s=>s.enabled && !string.IsNullOrEmpty(s.path)).Select(s=>s.path).ToArray();
            if(scenes.Length==0)throw new InvalidOperationException("请在 Build Settings 中启用游戏的启动场景及其他所需场景。");
            Stop();
            IsBuilding=true;
            // Build into a separate directory, so a failed build leaves the previous usable build intact.
            string next=BuildDirectory+".next";
            string old=BuildDirectory+".previous";
            var compression=PlayerSettings.WebGL.compressionFormat;
            string template=PlayerSettings.WebGL.template;
            string emscriptenArgs=PlayerSettings.WebGL.emscriptenArgs;
            // Unity 2021.2 Emscripten launches Python subprocesses. On Windows
            // the locale may otherwise decode UTF-8 linker output as GBK.
            string previousUtf8=Environment.GetEnvironmentVariable("PYTHONUTF8");
            string previousIo=Environment.GetEnvironmentVariable("PYTHONIOENCODING");
            try
            {
                if(Directory.Exists(next))Directory.Delete(next,true);
                Directory.CreateDirectory(next);
                Environment.SetEnvironmentVariable("PYTHONUTF8","1");
                Environment.SetEnvironmentVariable("PYTHONIOENCODING","utf-8");
                if(template.IndexOf("WXTemplate",StringComparison.OrdinalIgnoreCase)>=0)
                    PlayerSettings.WebGL.template="APPLICATION:Default";
                PlayerSettings.WebGL.compressionFormat=WebGLCompressionFormat.Disabled;
                // The WeChat GLX archives target the mini-game renderer and its C++ ABI.
                foreach(var importer in PluginImporter.GetImporters(BuildTarget.WebGL)) {
                    string path=importer.assetPath;
                    if(path.StartsWith("Packages/com.qq.weixin.minigame/Runtime/Plugins/libemscriptenglx",StringComparison.Ordinal)
                        && path.EndsWith(".a",StringComparison.Ordinal))
                        importer.SetIncludeInBuildDelegate(_=>!IsBuilding);
                }
                // Report unresolved symbols at link time instead of emitting runtime abort stubs.
                PlayerSettings.WebGL.emscriptenArgs=System.Text.RegularExpressions.Regex.Replace(
                    emscriptenArgs,@"\bERROR_ON_UNDEFINED_SYMBOLS\s*=\s*0\b","ERROR_ON_UNDEFINED_SYMBOLS=1");

                bool development=DevelopmentBuild;
                LastStatus=development?"正在构建 Development Build…":"正在构建完整游戏…";
                var options=development?BuildOptions.Development:BuildOptions.None;
                var report=BuildPipeline.BuildPlayer(scenes,next,BuildTarget.WebGL,options);
                if(report.summary.result!=BuildResult.Succeeded)
                {
                    var errors=report.steps.SelectMany(step=>step.messages)
                        .Where(message=>message.type==LogType.Error || message.type==LogType.Exception)
                        .Select(message=>message.content).Distinct().Take(5);
                    string details=string.Join("\n",errors);
                    LastStatus="WebGL 构建失败。请查看 Console 中最早的构建错误。\n"+details;
                    throw new InvalidOperationException(LastStatus);
                }
                string page=Path.Combine(next,"index.html");
                if(!File.Exists(page))throw new InvalidOperationException("构建未生成 index.html。");
                string html=File.ReadAllText(page);
                string patchedHtml=PatchIndexHtml(html);
                if(patchedHtml!=html)File.WriteAllText(page,patchedHtml,new UTF8Encoding(false));
                foreach(string framework in Directory.GetFiles(next,"*.framework.js",SearchOption.AllDirectories))
                {
                    string original=File.ReadAllText(framework);
                    string patched=GuardUmeng(original);
                    if(patched!=original)File.WriteAllText(framework,patched,new UTF8Encoding(false));
                }
                if(Directory.Exists(old))Directory.Delete(old,true);
                if(Directory.Exists(BuildDirectory))Directory.Move(BuildDirectory,old);
                try{Directory.Move(next,BuildDirectory);}
                catch{if(Directory.Exists(old)&&!Directory.Exists(BuildDirectory))Directory.Move(old,BuildDirectory);throw;}
                if(Directory.Exists(old))Directory.Delete(old,true);
                LastStatus=(development?"Development Build 构建成功":"完整游戏构建成功")+" · "+scenes.Length+" 个场景";
            }
            finally
            {
                PlayerSettings.WebGL.compressionFormat=compression;
                PlayerSettings.WebGL.template=template;
                PlayerSettings.WebGL.emscriptenArgs=emscriptenArgs;
                Environment.SetEnvironmentVariable("PYTHONUTF8",previousUtf8);
                Environment.SetEnvironmentVariable("PYTHONIOENCODING",previousIo);
                IsBuilding=false;
            }
        }

        public static void Start()
        {
            if(IsRunning)return;
            if(!HasBuild)throw new InvalidOperationException("尚无可用的 WebGL 构建。");
            TcpListener server=null;
            for(int port=8765;port<=8775;port++)
            {
                var candidate=new TcpListener(IPAddress.Any,port);
                try{candidate.Start();server=candidate;break;}
                catch(SocketException){candidate.Stop();}
            }
            if(server==null)throw new InvalidOperationException("8765～8775 端口均被占用。");
            listener=server;
            Port=((IPEndPoint)server.LocalEndpoint).Port;
            string root=BuildDirectory;
            worker=new Thread(()=>Serve(server,root)){IsBackground=true,Name="ZhiNuo Browser Preview"};
            worker.Start();
            LastStatus="试玩服务运行中";
        }

        public static void Stop()
        {
            var server=listener;
            listener=null;
            server?.Stop();
            worker=null;
            Port=0;
        }

        static void Serve(TcpListener server,string root)
        {
            while(true)
            {
                TcpClient client;
                try{client=server.AcceptTcpClient();}
                catch(SocketException){return;}
                catch(ObjectDisposedException){return;}
                ThreadPool.QueueUserWorkItem(_=>{
                    using(client)
                    {
                        try{Respond(client,root);}
                        catch(IOException){}
                        catch(SocketException){}
                        catch(ArgumentException){}
                        catch(ObjectDisposedException){}
                    }
                });
            }
        }

        static void Respond(TcpClient client,string root)
        {
            client.ReceiveTimeout=5000;
            client.SendTimeout=30000;
            using(var stream=client.GetStream())
            using(var reader=new StreamReader(stream,Encoding.ASCII,false,1024,true))
            {
                string line=reader.ReadLine();
                if(string.IsNullOrEmpty(line))return;
                string[] parts=line.Split(' ');
                if(parts.Length<3)return;
                if(parts[0]!="GET" && parts[0]!="HEAD"){Header(stream,"405 Method Not Allowed","text/plain",0);return;}
                bool head=parts[0]=="HEAD";
                string range=null;
                for(int i=0;i<100;i++)
                {
                    string value=reader.ReadLine();
                    if(string.IsNullOrEmpty(value))break;
                    if(value.StartsWith("Range:",StringComparison.OrdinalIgnoreCase))range=value.Substring(6).Trim();
                }
                string relative=Uri.UnescapeDataString(parts[1].Split('?')[0]).TrimStart('/');
                if(relative=="health")
                {
                    byte[] payload=Encoding.UTF8.GetBytes("Browser preview connected.");
                    Header(stream,"200 OK","text/plain; charset=utf-8",payload.Length);
                    if(!head)stream.Write(payload,0,payload.Length);
                    return;
                }
                if(relative.Length==0)relative="index.html";
                string path=Path.GetFullPath(Path.Combine(root,relative));
                if(!path.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||!File.Exists(path))
                {Header(stream,"404 Not Found","text/plain",0);return;}
                using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
                {
                    long from=0,to=file.Length-1;
                    bool partial=false;
                    if(!string.IsNullOrEmpty(range))
                    {
                        if(!TryRange(range,file.Length,out from,out to))
                        {Header(stream,"416 Range Not Satisfiable","text/plain",0,"Content-Range: bytes */"+file.Length+"\r\n");return;}
                        partial=true;
                    }
                    long remaining=to-from+1;
                    string encoded=partial?"Content-Range: bytes "+from+"-"+to+"/"+file.Length+"\r\n":"";
                    Header(stream,partial?"206 Partial Content":"200 OK",Mime(path),remaining,"Accept-Ranges: bytes\r\n"+encoded);
                    if(head)return;
                    file.Position=from;
                    var buffer=new byte[64*1024];
                    while(remaining>0)
                    {
                        int read=file.Read(buffer,0,(int)Math.Min(buffer.Length,remaining));
                        if(read==0)break;
                        stream.Write(buffer,0,read);
                        remaining-=read;
                    }
                }
            }
        }

        static bool TryRange(string range,long length,out long from,out long to)
        {
            from=0;to=length-1;
            if(length<=0 || !range.StartsWith("bytes="))return false;
            var endpoints=range.Substring(6).Split('-');
            if(endpoints.Length!=2)return false;
            if(endpoints[0].Length==0)
            {
                if(!long.TryParse(endpoints[1],out long suffix)||suffix<=0)return false;
                from=Math.Max(0,length-suffix);return true;
            }
            if(!long.TryParse(endpoints[0],out from)||from<0||from>=length)return false;
            if(endpoints[1].Length>0 && (!long.TryParse(endpoints[1],out to)||to<from))return false;
            to=Math.Min(to,length-1);
            return true;
        }

        static void Header(Stream stream,string status,string mime,long count,string extra="")
        {
            var bytes=Encoding.ASCII.GetBytes("HTTP/1.1 "+status+"\r\nContent-Type: "+mime+"\r\nContent-Length: "+count+"\r\nCache-Control: no-cache, no-store\r\nConnection: close\r\n"+extra+"\r\n");
            stream.Write(bytes,0,bytes.Length);
        }

        static string Mime(string path)
        {
            switch(Path.GetExtension(path).ToLowerInvariant())
            {
                case ".html":return "text/html; charset=utf-8";
                case ".js":return "application/javascript";
                case ".wasm":return "application/wasm";
                case ".json":return "application/json; charset=utf-8";
                case ".css":return "text/css";
                case ".png":return "image/png";
                case ".jpeg":case ".jpg":return "image/jpeg";
                case ".svg":return "image/svg+xml";
                case ".mp4":return "video/mp4";
                case ".ogg":return "audio/ogg";
                case ".mp3":return "audio/mpeg";
                default:return "application/octet-stream";
            }
        }
    }
}




