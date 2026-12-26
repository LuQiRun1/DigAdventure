# ZhiNuo Browser Preview 1.0.3

## 安装

1. 确认游戏工程的 Unity 已安装 **WebGL Build Support**（Unity Hub → Installs → Add modules）。
2. 将 com.zhinuo.browser-preview-1.0.2.tgz 复制到该游戏工程或团队共享目录。
3. 在 Unity 打开 Window → Package Manager，点击 + → Add package from tarball，选择 tgz 文件。
4. 在 File → Build Settings 中确认完整游戏的启动场景位于已启用场景列表首位，并启用其他正式场景。

## 使用

打开 **ZhiNuo → 浏览器试玩**，点击 **构建并运行完整游戏**。工具切换到 WebGL 目标，构建所有启用场景并自动打开电脑浏览器，无需进入 Unity 播放模式。

需要导出调试包时，在试玩窗口勾选 **Development Build**，再点击构建按钮。

手机和电脑连接可互访的同一局域网后，扫码或访问窗口显示的 IPv4 地址。多个网卡时请选择与手机所在网段匹配的地址。

- 游戏代码、资源或配置有变化时，重新点击构建按钮。
- 仅需要重玩旧版本时，点击打开上次构建。
- 若手机超时，请先尝试 /health 检测地址，检查电脑的专用网络防火墙和路由器的客户端隔离。
- 测试完成点击停止试玩服务。程序关闭或脚本重新加载时也会停止监听。

构建输出放在 BrowserPreviewBuild/Player（可加入团队 .gitignore），使用 8765～8775 中可用的端口。局域网服务仅提供生成目录内的静态文件，并支持 HTTP Range 访问。构建过程中临时关闭 WebGL 文件压缩，随后恢复项目原设置。

此包不依赖某个游戏的场景、关卡格式或运行脚本。目标游戏自身需要支持 Unity WebGL。微信专有 SDK、原生插件、平台登录和资源加载功能若不能在普通浏览器运行，应在目标游戏中按其既有 WebGL 流程处理。Unity 2021.2 的移动浏览器兼容性有限，需使用目标设备验收。

本地预览工具要求设备可互访。手机通过网络访问的是电脑运行的本地静态网站，游戏的 WebGL 代码在手机浏览器执行。远程团队可在自己的电脑安装并启用本地服务。


## Unity 2021.2 / 中文 Windows 构建编码

1.0.1 在 WebGL 构建期间将 Python 子进程编码设为 UTF-8，并在结束后恢复原值，以处理 Emscripten 的 GBK/CP936 解码异常。请更新包后重试构建。如果 Console 仍报告 undefined symbol: WX_SyncFunction_tnnt，需由游戏项目的微信 SDK 接入人员核对其普通 WebGL 兼容路径、WebGL Template、平台宏、jslib 和本地库版本。工具会显示构建日志，不会改写原游戏 SDK 配置或屏蔽未定义符号。

参考公开问题：https://github.com/wechat-miniprogram/minigame-tuanjie-transform-sdk/issues/69

## 公共框架的 H5 兼容模式

如果 WebGL 设置中包含 WX_MINI 或 DY_MINI，点击完整游戏构建时会询问是否切换 H5。确认后，工具保留其他自定义宏，移除 WX_MINI、DY_MINI、TY_SDK、ZS_SDK 并添加 ONLY_WEBGL，重新编译后构建完整游戏。原宏配置按项目备份，测试完成可点击恢复原微信/抖音平台配置。若模板是 WXTemplate，构建期间临时使用 Unity 默认浏览器模板，结束后恢复原模板。

对直接调用微信友盟统计的已知 void UM_* 桥接函数，工具在生成的 framework.js 中加入普通浏览器环境判断。原始游戏脚本与微信 SDK 文件保持原样。登录、激励广告等小游戏平台能力仍需目标项目自身的 H5 分支支持。

## 在项目中关联与修改（Git / 本地开发）

在游戏项目的 `Packages/manifest.json` 中配置 `"com.zhinuo.browser-preview"` 依赖，按使用场景选择方式：

1. **团队共享 / 稳定引用（Git URL）**
   ```json
   "com.zhinuo.browser-preview": "git@codeup.aliyun.com:yuanmu/browser-preview.git"
   ```
   也可指定分支或 tag（如 `git@codeup.aliyun.com:yuanmu/browser-preview.git#v1.0.2`）。该方式下包位于 `Library/PackageCache/`（只读），不可直接在 Unity 中修改；更新后可在 `Window → Package Manager` 点击 **Update** 刷新 `packages-lock.json`。

2. **本地联调 / 修改包源码（相对路径）**
   假设本仓库与游戏项目同级（例如游戏工程在 `routes/srcs`，本仓库在 `browser-preview`），将 `Packages/manifest.json` 临时改为：
   ```json
   "com.zhinuo.browser-preview": "file:../../../browser-preview"
   ```
   Unity 会将其识别为可写本地包，修改源码会立即生效并自动维护 `.meta`。修改完成后在本仓库提交并 `git push`，再将 `manifest.json` 切回 Git URL 即可。

> 注意：每次在本仓库新增或删除文件时，务必同步提交对应的 `.meta` 文件，否则通过 Git URL / `.tgz` 引入到 `Library/PackageCache` 时，Unity 会因只读目录无法补全 `.meta` 而报 `has no meta file, but it's in an immutable folder` 警告。
