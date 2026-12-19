using BepInEx.Configuration;
using UnityEngine;

namespace KKS_TrueFirstPerson
{
    public enum HeadHideMode
    {
        ShadowsOnly,
        DisableHead,
        None
    }

    public enum PartnerLookMode
    {
        EyesOnly,
        EyesAndNeck,
        Off
    }

    public enum PreferredRoleOrder
    {
        MaleFirst,
        FemaleFirst,
        All,
        MaleOnly,
        FemaleOnly
    }

    public enum BackspaceMode
    {
        CycleThenExit,
        ToggleOnly
    }

    public sealed class PluginConfig
    {
        private const string SectionHotkeys = "1. 快捷键 (Hotkeys)";
        private const string SectionCamera = "2. 视角与眼位 (Camera & Eye Position)";
        private const string SectionKinematics = "3. 防眩晕与稳像 (Anti-Motion-Sickness)";
        private const string SectionEyeContact = "4. 视线互动 (Partner Eye Contact)";
        private const string SectionDof = "5. 视线自动对焦景深 (Auto Focus DOF)";

        // 1. Hotkeys
        public ConfigEntry<KeyboardShortcut> TogglePovKey { get; }
        public ConfigEntry<KeyboardShortcut> SwitchCharaKey { get; }
        public ConfigEntry<KeyboardShortcut> ResetLookKey { get; }
        public ConfigEntry<KeyboardShortcut> ToggleCursorLockKey { get; }

        // 2. Camera & Eye Position
        public ConfigEntry<float> DefaultFov { get; }
        public ConfigEntry<float> NearClipPlane { get; }
        public ConfigEntry<HeadHideMode> HeadHideMode { get; }
        public ConfigEntry<float> EyeOffsetRight { get; }
        public ConfigEntry<float> EyeOffsetUp { get; }
        public ConfigEntry<float> EyeOffsetForward { get; }
        public ConfigEntry<float> MouseSensitivity { get; }
        public ConfigEntry<PreferredRoleOrder> PreferredRole { get; }
        public ConfigEntry<BackspaceMode> BackspaceBehavior { get; }
        public ConfigEntry<bool> ShowNotifications { get; }

        // 3. Anti-Motion-Sickness
        public ConfigEntry<float> RollKeepRatio { get; }
        public ConfigEntry<float> AnimationSway { get; }
        public ConfigEntry<float> PositionSmoothing { get; }
        public ConfigEntry<float> RotationSmoothing { get; }
        public ConfigEntry<float> MaxYawAngle { get; }
        public ConfigEntry<float> MaxPitchUp { get; }
        public ConfigEntry<float> MaxPitchDown { get; }
        public ConfigEntry<bool> SyncHeadBoneWithLook { get; }
        public ConfigEntry<bool> ResetLookOnPoseChange { get; }

        // 4. Partner Eye Contact
        public ConfigEntry<PartnerLookMode> PartnerEyeContact { get; }
        public ConfigEntry<float> MaxEyeContactAngle { get; }
        public ConfigEntry<float> MaxEyeContactDistance { get; }

        // 5. Auto Focus DOF
        public ConfigEntry<bool> EnableAutoDof { get; }
        public ConfigEntry<float> DofAperture { get; }
        public ConfigEntry<float> DofFocalSize { get; }
        public ConfigEntry<float> DofMaxBlurSize { get; }
        public ConfigEntry<float> DofFocusSpeed { get; }
        public ConfigEntry<float> DofMinDistance { get; }
        public ConfigEntry<float> DofMaxDistance { get; }

        public PluginConfig(ConfigFile config)
        {
            // 1. Hotkeys
            TogglePovKey = config.Bind(
                SectionHotkeys,
                "切换第一人称 (Toggle POV)",
                new KeyboardShortcut(KeyCode.Backspace),
                "进入、切换或退出真实第一人称视角 / Toggle or cycle True First Person POV");

            SwitchCharaKey = config.Bind(
                SectionHotkeys,
                "切换角色 (Switch Character)",
                new KeyboardShortcut(KeyCode.Backspace, KeyCode.LeftShift),
                "在第一人称模式下直接切换到下一个角色 / Cycle to next character while in POV");

            ResetLookKey = config.Bind(
                SectionHotkeys,
                "回正视线 (Reset Look)",
                new KeyboardShortcut(KeyCode.Backspace, KeyCode.LeftAlt),
                "将鼠标偏转角度与FOV重置为默认值 / Reset user look rotation and FOV to defaults");

            ToggleCursorLockKey = config.Bind(
                SectionHotkeys,
                "锁定鼠标自由环视 (Toggle Cursor Lock)",
                KeyboardShortcut.Empty,
                "可选快捷键：锁定鼠标直接转头环视，无需按住左键拖拽 / Optional hotkey to toggle locked free-look");

            // 2. Camera & Eye Position
            DefaultFov = config.Bind(
                SectionCamera,
                "默认视野 (Default FOV)",
                65f,
                new ConfigDescription(
                    "进入第一人称时的默认垂直FOV（右键拖拽可临时调整） / Default vertical FOV (Right-drag to adjust)",
                    new AcceptableValueRange<float>(20f, 110f)));

            NearClipPlane = config.Bind(
                SectionCamera,
                "近裁剪面 (Near Clip Plane)",
                0.015f,
                new ConfigDescription(
                    "降低近裁剪面可避免近距离物体或自身身体被裁切 / Smaller near clip prevents close clipping",
                    new AcceptableValueRange<float>(0.005f, 0.1f)));

            HeadHideMode = config.Bind(
                SectionCamera,
                "头部隐藏模式 (Head Hide Mode)",
                KKS_TrueFirstPerson.HeadHideMode.ShadowsOnly,
                "ShadowsOnly=仅隐藏渲染但保留头部阴影且完整保留身体; DisableHead=完全隐藏头部; None=不隐藏 / Head hiding mode");

            EyeOffsetRight = config.Bind(
                SectionCamera,
                "眼位偏移-左右 (Eye Offset Right)",
                0f,
                new ConfigDescription(
                    "相对双眼中心点的左右微调（米） / Local right offset from eye midpoint (meters)",
                    new AcceptableValueRange<float>(-0.15f, 0.15f)));

            EyeOffsetUp = config.Bind(
                SectionCamera,
                "眼位偏移-上下 (Eye Offset Up)",
                0f,
                new ConfigDescription(
                    "相对双眼中心点的上下微调（米） / Local up offset from eye midpoint (meters)",
                    new AcceptableValueRange<float>(-0.15f, 0.15f)));

            EyeOffsetForward = config.Bind(
                SectionCamera,
                "眼位偏移-前后 (Eye Offset Forward)",
                0.025f,
                new ConfigDescription(
                    "相对双眼中心点的前后微调（米），小幅前移可减少穿模 / Local forward offset from eye midpoint (meters)",
                    new AcceptableValueRange<float>(-0.15f, 0.25f)));

            MouseSensitivity = config.Bind(
                SectionCamera,
                "鼠标灵敏度 (Mouse Sensitivity)",
                1.0f,
                new ConfigDescription(
                    "转头视角鼠标灵敏度 / Mouse look sensitivity",
                    new AcceptableValueRange<float>(0.1f, 3.0f)));

            PreferredRole = config.Bind(
                SectionCamera,
                "角色优先顺序 (Preferred Role)",
                PreferredRoleOrder.MaleFirst,
                "H场景进入第一人称时的角色筛选与优先顺序 / Character priority & filter in H-Scene");

            BackspaceBehavior = config.Bind(
                SectionCamera,
                "Backspace行为 (Backspace Behavior)",
                BackspaceMode.CycleThenExit,
                "CycleThenExit=按一次进入，再按切换角色，轮完退出; ToggleOnly=直接进入/退出 / Backspace toggle behavior");

            ShowNotifications = config.Bind(
                SectionCamera,
                "显示状态提示 (Show Notifications)",
                true,
                "切换视角或角色时在屏幕顶部显示简短提示 / Show brief top-center status toast");

            // 3. Anti-Motion-Sickness
            RollKeepRatio = config.Bind(
                SectionKinematics,
                "侧倾保留比例 (Roll Keep Ratio)",
                0.15f,
                new ConfigDescription(
                    "0=完全保持地平线水平（最防晕）, 1=完全跟随头部侧倾翻滚 / 0 = level horizon, 1 = raw head roll",
                    new AcceptableValueRange<float>(0f, 1f)));

            AnimationSway = config.Bind(
                SectionKinematics,
                "动作随动幅度 (Animation Sway)",
                0.55f,
                new ConfigDescription(
                    "0=极稳平均朝向, 1=完全保留动作点头摇晃 / 0 = steady average gaze, 1 = full animation head sway",
                    new AcceptableValueRange<float>(0f, 1f)));

            PositionSmoothing = config.Bind(
                SectionKinematics,
                "位置平滑度 (Position Smoothing)",
                0.25f,
                new ConfigDescription(
                    "过滤高频骨骼抖动同时保留自然移动 / Filters high-frequency bone jitter",
                    new AcceptableValueRange<float>(0f, 1f)));

            RotationSmoothing = config.Bind(
                SectionKinematics,
                "旋转平滑度 (Rotation Smoothing)",
                0.25f,
                new ConfigDescription(
                    "平滑头部旋转过渡，减少眩晕感 / Smooths rapid head rotation spikes",
                    new AcceptableValueRange<float>(0f, 1f)));

            MaxYawAngle = config.Bind(
                SectionKinematics,
                "最大左右转头角度 (Max Yaw Angle)",
                75f,
                new ConfigDescription(
                    "人体颈部左右转动角度限制（度） / Horizontal head turn limit (degrees)",
                    new AcceptableValueRange<float>(15f, 150f)));

            MaxPitchUp = config.Bind(
                SectionKinematics,
                "最大抬头角度 (Max Pitch Up)",
                60f,
                new ConfigDescription(
                    "向上抬头角度限制（度） / Upward pitch limit (degrees)",
                    new AcceptableValueRange<float>(15f, 85f)));

            MaxPitchDown = config.Bind(
                SectionKinematics,
                "最大低头角度 (Max Pitch Down)",
                70f,
                new ConfigDescription(
                    "向下低头角度限制（度） / Downward pitch limit (degrees)",
                    new AcceptableValueRange<float>(15f, 85f)));

            SyncHeadBoneWithLook = config.Bind(
                SectionKinematics,
                "同步驱动自身头颈骨骼 (Sync Head Bone With Look)",
                true,
                "转头时自然带动自身颈部与头部骨骼（影响阴影和对方视角） / Rotate own neck/head bones with user look");

            ResetLookOnPoseChange = config.Bind(
                SectionKinematics,
                "换姿势自动回正视角 (Reset Look On Pose Change)",
                true,
                "H场景切换体位或动画时自动重置鼠标偏移并清除平滑残留 / Reset look offset & smoothing on pose change");

            // 4. Partner Eye Contact
            PartnerEyeContact = config.Bind(
                SectionEyeContact,
                "对方视线自动看你 (Partner Eye Contact)",
                PartnerLookMode.EyesOnly,
                "EyesOnly=仅眼神对视（推荐，不破坏动作姿势）; EyesAndNeck=眼神与头颈一起转向你; Off=关闭 / Partner gaze tracking mode");

            MaxEyeContactAngle = config.Bind(
                SectionEyeContact,
                "视线跟踪最大夹角 (Max Eye Contact Angle)",
                95f,
                new ConfigDescription(
                    "对方正前方与此夹角内才会自动看你（度） / Only track POV when within this angle of partner's front",
                    new AcceptableValueRange<float>(45f, 180f)));

            MaxEyeContactDistance = config.Bind(
                SectionEyeContact,
                "视线跟踪最大距离 (Max Eye Contact Distance)",
                5.0f,
                new ConfigDescription(
                    "超过此距离时不触发眼神对视（米） / Max distance for partner eye contact (meters)",
                    new AcceptableValueRange<float>(0.5f, 15f)));

            // 5. Auto Focus DOF
            EnableAutoDof = config.Bind(
                SectionDof,
                "启用自动对焦景深 (Enable Auto DOF)",
                true,
                "根据视野中心距离平滑自动对焦；关闭时在POV下禁用景深防止模糊 / Auto-focus camera DepthOfField on gaze center");

            DofAperture = config.Bind(
                SectionDof,
                "景深光圈强度 (DOF Aperture)",
                0.45f,
                new ConfigDescription(
                    "越大虚化越强 / Higher value produces stronger blur",
                    new AcceptableValueRange<float>(0f, 2f)));

            DofFocalSize = config.Bind(
                SectionDof,
                "清晰焦段范围 (DOF Focal Size)",
                0.35f,
                new ConfigDescription(
                    "焦平面附近保持清晰的范围 / Size of the sharp focus zone",
                    new AcceptableValueRange<float>(0.05f, 2f)));

            DofMaxBlurSize = config.Bind(
                SectionDof,
                "最大模糊半径 (DOF Max Blur Size)",
                2.5f,
                new ConfigDescription(
                    "背景/前景最大虚化半径 / Maximum bokeh blur radius",
                    new AcceptableValueRange<float>(0.5f, 8f)));

            DofFocusSpeed = config.Bind(
                SectionDof,
                "对焦响应速度 (DOF Focus Speed)",
                8.0f,
                new ConfigDescription(
                    "自动对焦平滑跟随速度 / Smoothness speed of focus distance changes",
                    new AcceptableValueRange<float>(1f, 25f)));

            DofMinDistance = config.Bind(
                SectionDof,
                "最近对焦距离 (DOF Min Distance)",
                0.15f,
                new ConfigDescription(
                    "最近对焦距离（米） / Minimum focus distance (meters)",
                    new AcceptableValueRange<float>(0.05f, 1f)));

            DofMaxDistance = config.Bind(
                SectionDof,
                "最远对焦距离 (DOF Max Distance)",
                15.0f,
                new ConfigDescription(
                    "最远对焦检测距离（米） / Maximum focus distance (meters)",
                    new AcceptableValueRange<float>(2f, 50f)));
        }
    }
}
