# Changelog

## [1.0.5] - 2026-12-17

### Added
- 将 `WX_BrowserStorage_Bridge.jspre` 与 `WX_SyncFunction_Patch.jslib`（含 `.meta`、`ONLY_WEBGL` 约束）内置到 `Runtime/Plugins/`，在 `ONLY_WEBGL` 浏览器试玩构建时自动提供微信 `PlayerPrefs` 存储桥接与 `WX_SyncFunction_tnnt` 补丁。

## [1.0.4] - 2026-12-17

### Added
- 在 **ZhiNuo → 浏览器试玩** 窗口新增 **Development Build** 复选框，支持导出带调试信息的 WebGL 开发包，并在 `README.md` 中补充使用说明。

### Fixed
- 在试玩构建期间临时排除微信小游戏 SDK 的 GLX 静态库（`Packages/com.qq.weixin.minigame/Runtime/Plugins/libemscriptenglx*.a`），并在构建结束后通过委托逻辑自动恢复。
- 将 WebGL `emscriptenArgs` 中的 `ERROR_ON_UNDEFINED_SYMBOLS=0` 临时替换为 `ERROR_ON_UNDEFINED_SYMBOLS=1`（构建后恢复），在链接阶段暴露未定义符号而非生成运行期报错占位符，修复浏览器运行期 `missing function: _ZNSt3__212basic_string...__init_copy_ctor_externalEPKcm` 报错。

## [1.0.3] - 2026-12-17

### Changed
- 构建后自动处理默认 WebGL 模板的 `index.html`：
  - 将 `width:100%!important; height:100%!important` 样式限定到移动端（`.unity-mobile #unity-canvas`），避免覆盖桌面端画布尺寸。
  - `#unity-container` 使用 `flex` 居中布局并设置黑色背景。
  - 桌面端按 `1080:1920` 竖屏比例随窗口高度自适应缩放（超出窗口宽度时按宽等比缩小），并监听 `resize` 事件实时调整。
  - 移动端保留模板原有的 `// config.devicePixelRatio = 1;` 注释，不再强制降为 `1`。
- 补充 `README.md.meta` 与 `CHANGELOG.md.meta`，避免 Unity 在只读包缓存目录中提示缺少 `.meta` 文件。

## [1.0.2] - 2026-12-17

### Added
- 迁移至独立 Git 仓库管理，并在 `README.md` 中补充项目关联（Git URL / 本地相对路径）与开发修改说明。

## [1.0.1]

### Fixed
- 在 WebGL 构建期间将 Python 子进程编码设为 UTF-8，并在结束后恢复原值，处理 Unity 2021.2 在中文 Windows 下的 Emscripten GBK/CP936 解码异常。
