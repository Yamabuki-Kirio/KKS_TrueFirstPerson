# KKS_TrueFirstPerson

[![Release](https://img.shields.io/github/v/release/Yamabuki-Kirio/KKS_TrueFirstPerson?style=flat-square)](https://github.com/Yamabuki-Kirio/KKS_TrueFirstPerson/releases)
[![Game](https://img.shields.io/badge/Game-Koikatsu%20Sunshine-ff69b4?style=flat-square)](#requirements--运行依赖)
[![BepInEx](https://img.shields.io/badge/BepInEx-5.x-blue?style=flat-square)](#requirements--运行依赖)
[![License](https://img.shields.io/badge/license-MITNC--1.0-blue?style=flat-square)](LICENSE)

A **True First Person (POV)** BepInEx 5 plugin for **Koikatsu Sunshine** (**H-Scene** & **CharaStudio**), focused on anti-motion-sickness horizon stabilization, shadow-preserving head hiding with full body visibility, partner eye contact, and gaze-center auto-focus depth of field.

专为 **Koikatsu Sunshine（恋活 Sunshine）** 打造的 **真实第一人称视角（POV）** BepInEx 5 插件，支持 **H 场景** 与 **CharaStudio 工作室**，重点解决传统第一人称易眩晕、无头阴影、穿模以及缺乏视线互动与景深的问题。

---

## Features / 功能特性

- **Accurate Eye-Midpoint Positioning / 精准双眼位**
  - Automatically attaches the camera to the character's eye bone midpoint (with reference eye object and head bone fallbacks).
  - 3-axis local offset (`Right / Up / Forward`) and adjustable `Near Clip Plane` to prevent close-range clipping.
  - 自动定位到角色左右眼骨骼中点（带参考眼对象与头骨偏移回退），支持三轴微调与近裁剪面调节，减少近距离穿模。
- **Shadow-Preserving Head Hiding & Full Body Visibility / 保留阴影的头部隐藏与可见身体**
  - Default `ShadowsOnly` mode hides the head, hair, and head-mounted accessories from camera view while preserving real head shadows and keeping the entire body & outfit visible when looking down.
  - Also supports `DisableHead` and `None` modes, refreshed automatically every `0.5s` for mid-scene outfit/hair changes.
  - 默认 `ShadowsOnly` 模式仅对相机隐藏头部、头发及头骨下饰品，**完整保留头部阴影与颈部以下身体/服装**，每 `0.5s` 自动刷新兼容中途换装换发型。
- **Anti-Motion-Sickness Stabilization / 防眩晕稳像**
  - Decoupled horizon leveling (`RollKeepRatio`, default `0.15`) with smooth fallback when looking nearly straight up/down (e.g., lying flat in H-scenes) to prevent gimbal flips.
  - Low-pass average gaze direction blended with `AnimationSway` (default `0.55`) filters rhythmic jitter while keeping natural movement.
  - Independent `PositionSmoothing` / `RotationSmoothing`, physiological neck angle limits, optional neck/head bone sync (`40%/60%` split with cumulative-rotation guard for static Studio poses), and `OnPreCull` camera lock to eliminate 1-frame jitter.
  - 地平线稳像 + 低通动作随动解耦 + 独立位置/旋转平滑 + 颈部生理角度限制 + 可选同步自身颈头骨骼 + `OnPreCull` 锁帧消除抖动。
- **Partner Eye Contact / 对方视线自动对视**
  - `EyesOnly` (default, keeps original animation pose), `EyesAndNeck`, or `Off`, gated by configurable angle and distance limits.
  - Uses non-destructive Prefix/Postfix target swapping and restores original state immediately after each frame.
  - 临时替换目标至你的双眼锚点并在帧后还原，不破坏角色原始视线状态。
- **Gaze-Center Auto-Focus DOF / 视线中心自动对焦景深**
  - Hybrid `Physics.SphereCastAll` (ignoring active POV character colliders) + character bone focus assist (eye/head priority, then bust/waist) for smooth rack focus on rigs without colliders.
  - Automatically backs up and restores all original `DepthOfField` parameters on exit.
  - 混合射线检测与角色骨骼辅助对焦，退出 POV 自动完整还原原始景深参数。
- **Live In-Game Tuning / 游戏内实时调参**
  - Full BepInEx ConfigurationManager (`F1`) integration across 5 organized sections, plus a toggleable top-center status toast.
  - 5 个分组参数均支持在 `F1` 菜单中实时滑动调节，并带有可关闭的状态提示。

---

## Requirements / 运行依赖

- **Koikatsu Sunshine** (`KoikatsuSunshine.exe` and/or `CharaStudio.exe`, Unity `2019.4.x`)
- **BepInEx 5.x** (`5.4.21+`)
- **BepInEx ConfigurationManager** *(recommended for live `F1` settings)*

---

## Installation / 安装方法

1. Download `KKS_TrueFirstPerson_v1.0.0.zip` from the [Releases](https://github.com/Yamabuki-Kirio/KKS_TrueFirstPerson/releases) page.
2. Extract the archive into your **Koikatsu Sunshine** game root directory so that the DLL is placed at:
   ```text
   KoikatsuSunshine/BepInEx/plugins/KKS_TrueFirstPerson.dll
   ```
3. Launch the game or CharaStudio.

> **Conflict Warning / 冲突提示**
>
> Please remove or disable **`RealPOV.KoikatsuSunshine.dll`** (including any duplicate copy inside `BepInEx/plugins/KeelPlugins/`) before using this plugin, as both use `Backspace` by default and control the main camera.
>
> 使用前请先移除或停用旧版 **`RealPOV.KoikatsuSunshine.dll`**（包括 `BepInEx/plugins/KeelPlugins/` 下的重复副本），避免 `Backspace` 快捷键与相机控制冲突。

---

## Controls / 快捷键与操作

| Input / 操作 | Action (EN) | 功能说明 (ZH) |
| --- | --- | --- |
| `Backspace` | Enter POV / cycle characters / exit after last *(configurable to ToggleOnly)* | 进入真实第一人称 / 循环切换角色 / 轮完退出（可在 `F1` 改为直接开关） |
| `Shift + Backspace` | Switch to the next character while in POV | 在第一人称模式下切换到下一个角色 |
| `Alt + Backspace` | Reset look rotation & FOV to defaults | 回正鼠标偏转角度与 FOV |
| Left Mouse Drag | Look around (within neck angle limits) | 鼠标左键拖拽：转头环视（受颈部角度限制） |
| Right Mouse Drag | Adjust vertical FOV temporarily (`20°–110°`) | 鼠标右键拖拽：临时调整视野 FOV |
| Optional Hotkey | Toggle locked free-look mode (`Esc` unlocks) | 可在 `F1` 绑定「锁定鼠标自由环视」快捷键（锁定后按 `Esc` 解锁） |
| `F1` | Open BepInEx ConfigurationManager | 打开配置菜单实时调节参数 |

---

## Configuration (`F1`) / 配置说明

All settings are organized into 5 sections under **`KKS True First Person`** (`GUID: com.kks.truefirstperson`):

| Section / 分组 | Key Options / 主要选项 |
| --- | --- |
| `1. 快捷键 (Hotkeys)` | `Toggle POV`, `Switch Character`, `Reset Look`, `Toggle Cursor Lock` |
| `2. 视角与眼位 (Camera & Eye Position)` | `Default FOV` (`65`), `Near Clip Plane` (`0.015`), `Head Hide Mode` (`ShadowsOnly`), `Eye Offset Right/Up/Forward` (`0 / 0 / 0.025`), `Mouse Sensitivity` (`1.0`), `Preferred Role` (`MaleFirst`), `Backspace Behavior` (`CycleThenExit`), `Show Notifications` (`true`) |
| `3. 防眩晕与稳像 (Anti-Motion-Sickness)` | `Roll Keep Ratio` (`0.15`), `Animation Sway` (`0.55`), `Position Smoothing` (`0.25`), `Rotation Smoothing` (`0.25`), `Max Yaw / Pitch Up / Pitch Down` (`75° / 60° / 70°`), `Sync Head Bone With Look` (`true`), `Reset Look On Pose Change` (`true`) |
| `4. 视线互动 (Partner Eye Contact)` | `Partner Eye Contact` (`EyesOnly`), `Max Eye Contact Angle` (`95°`), `Max Eye Contact Distance` (`5.0m`) |
| `5. 视线自动对焦景深 (Auto Focus DOF)` | `Enable Auto DOF` (`true`), `Aperture` (`0.45`), `Focal Size` (`0.35`), `Max Blur Size` (`2.5`), `Focus Speed` (`8.0`), `Min / Max Distance` (`0.15m / 15.0m`) |

### Recommended Tuning / 推荐调参思路

- **Ultra-Steady / 极度防眩晕**：`Roll Keep Ratio = 0.0`、`Animation Sway = 0.25`、`Position/Rotation Smoothing = 0.45`
- **Immersive Motion / 强临场感**：`Roll Keep Ratio = 0.35–0.5`、`Animation Sway = 0.8`、`Position/Rotation Smoothing = 0.15`
- **Clear Sharp View / 纯清晰无虚化**：关闭 `Enable Auto DOF`（POV 下会自动禁用原相机模糊景深，退出自动恢复）

---

## Building from Source / 从源码编译

Requires **.NET SDK** (`.NET Framework 4.8` targeting pack / reference assemblies).

1. Copy `Directory.Build.props.example` to `Directory.Build.props.user` and set `<GameDir>` to your Koikatsu Sunshine install folder.
   *(Alternatively pass `-p:GameDir="..."` or set the `KKS_GAME_DIR` environment variable.)*
2. Run:
   ```powershell
   dotnet build -c Release
   ```
3. Output binary: `bin/Release/net48/KKS_TrueFirstPerson.dll` (deterministic Release build with no embedded PDB or local paths).

---

## Compatibility Note / 兼容性说明

- Built for **Koikatsu Sunshine** (`Unity 2019.4.9`, `BepInEx 5.4.21`, `0Harmony 2.9`).
- Scoped strictly to **H-Scene** and **CharaStudio** (does not alter roaming map `ActionScene`).

## License / 许可协议

[MITNC-1.0](LICENSE) © 2026 Yamabuki-Kirio

本许可仅适用于 Yamabuki-Kirio 有权授权的原创代码。第三方代码、素材、模型及其他贡献者的内容仍按各自原有条款处理。
