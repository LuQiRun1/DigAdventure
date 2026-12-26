# 浏览器试玩

当前项目内嵌 `com.zhinuo.browser-preview` 1.0.5，源码位于 `Packages/com.zhinuo.browser-preview`，复制自 routes 项目已使用的同版本包。

## 使用

1. 使用 Unity 2021.2.18f1 打开项目，确认当前编辑器安装了 WebGL Build Support。
2. 打开 `ZhiNuo → 浏览器试玩`，点击“构建并运行完整游戏”。需要调试信息时先勾选 Development Build。
3. 构建完成后自动打开电脑浏览器。手机与电脑连接可互访的同一局域网，扫描窗口二维码或打开显示的局域网地址。
4. 代码、资源或关卡配置改变后重新构建；“打开上次构建”只运行之前生成的版本。
5. 测试结束点击“停止试玩服务”。关闭 Unity 或重新加载脚本也会停止服务。

Build Settings 已启用 `Assets/Scenes/Main.unity` 作为游戏入口。当前 `Loading.unity` 没有游戏启动脚本，不作为入口。

构建文件生成在 `BrowserPreviewBuild/Player`，已加入 Git 忽略。服务使用 8765～8775 中可用的端口，窗口显示的 `/health` 地址可用于检测手机连通性。

项目沿用 Linear 色彩空间，WebGL 图形 API 已明确设为 WebGL2，不使用自动图形 API 选择。浏览器需要支持 WebGL2。

DigAdventure 使用原生 Unity PlayerPrefs，没有微信/抖音平台宏，不需要切换 ONLY_WEBGL。包内微信桥接插件保持原有 ONLY_WEBGL 条件，仅在满足条件的 WebGL 构建中启用。

当前迁入采用内嵌包，团队拉取项目后即可获得同一份源码，无需额外下载浏览器试玩包。包的后续修改应在 `Packages/com.zhinuo.browser-preview` 中进行。
