using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Studio;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace KKS_TrueFirstPerson
{
    [BepInPlugin(GUID, PluginName, Version)]
    [BepInProcess("KoikatsuSunshine")]
    [BepInProcess("CharaStudio")]
    public sealed class TrueFirstPersonPlugin : BaseUnityPlugin
    {
        public const string GUID = "com.kks.truefirstperson";
        public const string PluginName = "KKS True First Person";
        public const string Version = "1.0.0";

        public static TrueFirstPersonPlugin Instance { get; private set; }
        public static ManualLogSource Log { get; private set; }

        public PluginConfig PluginCfg { get; private set; }
        public HeadAndEyeController HeadEyeCtrl { get; } = new HeadAndEyeController();
        public PovCameraKinematics Kinematics { get; } = new PovCameraKinematics();
        public AutoDofController AutoDofCtrl { get; } = new AutoDofController();

        public bool IsPovActive { get; private set; }
        public ChaControl ActiveChara { get; private set; }
        public bool IsStudio { get; private set; }

        // Cached non-public reflection fields on HSceneProc
        private static readonly FieldInfo MaleField = AccessTools.Field(typeof(HSceneProc), "male");
        private static readonly FieldInfo Male1Field = AccessTools.Field(typeof(HSceneProc), "male1");
        private static readonly FieldInfo LstFemaleField = AccessTools.Field(typeof(HSceneProc), "lstFemale");

        private Harmony _harmony;
        private HSceneProc _hSceneProc;
        private Camera _gameCamera;
        private Behaviour _disabledCamCtrl;
        private bool _camCtrlPrevEnabled = true;
        private CameraPreCullHook _preCullHook;

        // Camera backup
        private bool _hasCamBackup;
        private Vector3 _backupCamPos;
        private Quaternion _backupCamRot;
        private float _backupCamFov;
        private float _backupNearClip;

        // Input & cursor lock state
        private bool _cursorLocked;
        private CursorLockMode _prevCursorLockMode;
        private bool _prevCursorVisible;
        private bool _draggingLook;
        private bool _draggingFov;

        // Cycling state
        private readonly List<ChaControl> _cycleList = new List<ChaControl>();
        private int _cycleIndex = -1;

        // Periodic head-hide refresh timer
        private float _refreshTimer;

        // Notification toast
        private string _toastText = string.Empty;
        private float _toastTimer;
        private GUIStyle _toastStyle;

        // Bone delta tracking to prevent cumulative rotation on static poses (e.g. Studio)
        private sealed class BoneDeltaState
        {
            public Quaternion LastWrittenLocalRot;
            public Quaternion LastAppliedDelta;
        }
        private readonly Dictionary<Transform, BoneDeltaState> _boneDeltas = new Dictionary<Transform, BoneDeltaState>();

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            IsStudio = string.Equals(Paths.ProcessName, "CharaStudio", StringComparison.OrdinalIgnoreCase);

            PluginCfg = new PluginConfig(Config);

            _harmony = Harmony.CreateAndPatchAll(typeof(HarmonyPatches), GUID);

            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;

            Log.LogInfo($"{PluginName} v{Version} initialized (Studio={IsStudio}).");
        }

        private void OnDestroy()
        {
            ExitPov(false);
            HeadEyeCtrl.DestroyAnchor();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            if (_harmony != null)
            {
                _harmony.UnpatchSelf();
                _harmony = null;
            }
            Instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
            {
                if (IsPovActive) ExitPov(false);
                _hSceneProc = null;
                _gameCamera = null;
            }
        }

        private void OnSceneUnloaded(Scene scene)
        {
            if (IsPovActive && (ActiveChara == null || _gameCamera == null))
            {
                ExitPov(false);
            }
            if (_hSceneProc != null && _hSceneProc.gameObject.scene == scene)
            {
                if (IsPovActive) ExitPov(false);
                _hSceneProc = null;
            }
        }

        public void OnPoseChanged()
        {
            if (!IsPovActive) return;
            if (PluginCfg.ResetLookOnPoseChange.Value)
            {
                Kinematics.Reset(Kinematics.CurrentFov, true);
                ClearBoneDeltas();
            }
            else
            {
                Kinematics.ResetSmoothingOnly();
            }
        }

        public void CaptureAndOptionallyApplyPovNeck(NeckLookControllerVer2 ctrl, out bool skipOriginal)
        {
            skipOriginal = false;
            if (ctrl == null || ctrl.neckLookScript == null) return;

            var bones = ctrl.neckLookScript.aBones;
            Transform headBone = HeadAndEyeController.GetHeadBone(ActiveChara);

            // Undo previous plugin delta if Animator didn't overwrite the bone (e.g., Studio static pose)
            if (bones != null)
            {
                for (int i = 0; i < bones.Length; i++)
                {
                    if (bones[i] == null || bones[i].neckBone == null) continue;
                    Transform t = bones[i].neckBone;
                    BoneDeltaState st;
                    if (_boneDeltas.TryGetValue(t, out st))
                    {
                        if (Quaternion.Angle(t.localRotation, st.LastWrittenLocalRot) < 0.01f)
                        {
                            t.localRotation = t.localRotation * Quaternion.Inverse(st.LastAppliedDelta);
                        }
                    }
                }
            }

            // Capture pre-user-look animation head rotation before applying user look rotation
            if (headBone != null)
            {
                Kinematics.CapturedAnimHeadRot = headBone.rotation;
                Kinematics.HasCapturedAnimHeadRot = true;
            }

            if (!PluginCfg.SyncHeadBoneWithLook.Value)
            {
                ClearBoneDeltas();
                return;
            }

            if (bones == null || bones.Length == 0) return;

            // Gather valid neck/head bones (last 2 bones: neck + head)
            var validBones = new List<Transform>(2);
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] != null && bones[i].neckBone != null)
                {
                    validBones.Add(bones[i].neckBone);
                }
            }
            if (validBones.Count == 0) return;

            Kinematics.ClampUserLook(PluginCfg);
            float yaw = Kinematics.UserYaw;
            float pitch = Kinematics.UserPitch;

            if (validBones.Count >= 2)
            {
                Transform neckT = validBones[validBones.Count - 2];
                Transform headT = validBones[validBones.Count - 1];
                ApplyBoneDelta(neckT, Quaternion.Euler(pitch * 0.4f, yaw * 0.4f, 0f));
                ApplyBoneDelta(headT, Quaternion.Euler(pitch * 0.6f, yaw * 0.6f, 0f));
            }
            else
            {
                ApplyBoneDelta(validBones[0], Quaternion.Euler(pitch, yaw, 0f));
            }

            skipOriginal = true;
        }

        private void ApplyBoneDelta(Transform t, Quaternion delta)
        {
            Quaternion written = t.localRotation * delta;
            t.localRotation = written;

            BoneDeltaState st;
            if (!_boneDeltas.TryGetValue(t, out st))
            {
                st = new BoneDeltaState();
                _boneDeltas[t] = st;
            }
            st.LastWrittenLocalRot = written;
            st.LastAppliedDelta = delta;
        }

        private void ClearBoneDeltas()
        {
            foreach (var kvp in _boneDeltas)
            {
                Transform t = kvp.Key;
                BoneDeltaState st = kvp.Value;
                if (t != null && Quaternion.Angle(t.localRotation, st.LastWrittenLocalRot) < 0.01f)
                {
                    t.localRotation = t.localRotation * Quaternion.Inverse(st.LastAppliedDelta);
                }
            }
            _boneDeltas.Clear();
        }

        private void Update()
        {
            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                if (_toastTimer < 0f) _toastTimer = 0f;
            }

            // Guard against destroyed active character or camera
            if (IsPovActive && (ActiveChara == null || _gameCamera == null))
            {
                ExitPov(false);
                return;
            }

            HandleHotkeys();

            if (!IsPovActive) return;

            HandleMouseLookAndFov();

            // Periodically refresh head hiding so outfit/hair changes mid-scene stay hidden
            _refreshTimer += Time.unscaledDeltaTime;
            if (_refreshTimer >= 0.5f)
            {
                _refreshTimer = 0f;
                HeadEyeCtrl.RefreshHeadHiding(PluginCfg.HeadHideMode.Value);
            }
        }

        private void LateUpdate()
        {
            if (!IsPovActive) return;
            ApplyCameraTransformNow();

            // Update Auto-DOF after camera transform is positioned
            var allCharas = CollectAllSceneCharas();
            AutoDofCtrl.UpdateAutoDof(_gameCamera, ActiveChara, allCharas, PluginCfg, Time.unscaledDeltaTime);
        }

        public void ApplyCameraTransformNow()
        {
            if (!IsPovActive || ActiveChara == null || _gameCamera == null) return;

            Vector3 rawEyePos;
            Transform headBone;
            if (!HeadAndEyeController.TryGetRawEyeMidpoint(ActiveChara, out rawEyePos, out headBone))
                return;

            Quaternion basisRot = Kinematics.HasCapturedAnimHeadRot
                ? Kinematics.CapturedAnimHeadRot
                : headBone.rotation;

            Vector3 offsetEyePos = HeadAndEyeController.ApplyEyeOffsets(rawEyePos, basisRot, PluginCfg);

            Vector3 finalPos;
            Quaternion finalRot;
            Kinematics.UpdateKinematics(offsetEyePos, basisRot, Time.unscaledDeltaTime, PluginCfg, out finalPos, out finalRot);

            _gameCamera.transform.SetPositionAndRotation(finalPos, finalRot);
            _gameCamera.fieldOfView = Kinematics.CurrentFov;
            _gameCamera.nearClipPlane = PluginCfg.NearClipPlane.Value;

            // Keep eye anchor synced for partner eye contact
            HeadEyeCtrl.UpdateEyeAnchor(finalPos, finalRot);
        }

        private void HandleHotkeys()
        {
            if (IsPovActive && PluginCfg.ToggleCursorLockKey.Value.MainKey != KeyCode.None &&
                PluginCfg.ToggleCursorLockKey.Value.IsDown())
            {
                SetCursorLock(!_cursorLocked);
                ShowToast(_cursorLocked ? "自由环视: 已锁定鼠标" : "自由环视: 已解锁鼠标");
            }

            if (IsPovActive && PluginCfg.ResetLookKey.Value.MainKey != KeyCode.None &&
                PluginCfg.ResetLookKey.Value.IsDown())
            {
                Kinematics.Reset(PluginCfg.DefaultFov.Value, true);
                ClearBoneDeltas();
                ShowToast("真实第一人称: 已回正视线");
                return;
            }

            if (IsPovActive && PluginCfg.SwitchCharaKey.Value.MainKey != KeyCode.None &&
                PluginCfg.SwitchCharaKey.Value.IsDown())
            {
                CycleToNextCharacter(false);
                return;
            }

            if (PluginCfg.TogglePovKey.Value.MainKey != KeyCode.None &&
                PluginCfg.TogglePovKey.Value.IsDown())
            {
                if (!IsPovActive)
                {
                    EnterInitialPov();
                }
                else if (PluginCfg.BackspaceBehavior.Value == BackspaceMode.ToggleOnly)
                {
                    ExitPov(true);
                }
                else
                {
                    CycleToNextCharacter(true);
                }
            }
        }

        private void HandleMouseLookAndFov()
        {
            if (Input.GetKeyDown(KeyCode.Escape) && _cursorLocked)
            {
                SetCursorLock(false);
                return;
            }

            bool overUi = IsPointerOverUi();
            if (!_cursorLocked)
            {
                if (!overUi && Input.GetMouseButtonDown(0))
                    _draggingLook = true;
                if (!Input.GetMouseButton(0))
                    _draggingLook = false;

                if (!overUi && Input.GetMouseButtonDown(1))
                    _draggingFov = true;
                if (!Input.GetMouseButton(1))
                    _draggingFov = false;
            }
            else
            {
                _draggingLook = false;
                _draggingFov = Input.GetMouseButton(1);
            }

            if (_cursorLocked || _draggingLook)
            {
                float sens = PluginCfg.MouseSensitivity.Value * 2.2f;
                float dx = Input.GetAxis("Mouse X") * sens;
                float dy = Input.GetAxis("Mouse Y") * sens;

                Kinematics.UserYaw += dx;
                // Unity Euler X: negative looks UP, positive looks DOWN
                Kinematics.UserPitch -= dy;
                Kinematics.ClampUserLook(PluginCfg);
            }

            if (_draggingFov)
            {
                float dy = Input.GetAxis("Mouse Y");
                float dx = Input.GetAxis("Mouse X");
                float delta = (Mathf.Abs(dy) >= Mathf.Abs(dx) ? -dy : dx) * 1.5f;
                Kinematics.CurrentFov = Mathf.Clamp(Kinematics.CurrentFov + delta, 20f, 110f);
            }
        }

        private static bool IsPointerOverUi()
        {
            var es = EventSystem.current;
            return es != null && es.IsPointerOverGameObject();
        }

        private void SetCursorLock(bool locked)
        {
            if (locked == _cursorLocked) return;

            if (locked)
            {
                _prevCursorLockMode = Cursor.lockState;
                _prevCursorVisible = Cursor.visible;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                _cursorLocked = true;
            }
            else
            {
                Cursor.lockState = _prevCursorLockMode;
                Cursor.visible = _prevCursorVisible;
                _cursorLocked = false;
            }
        }

        private void EnterInitialPov()
        {
            if (IsStudio)
            {
                EnterStudioInitialPov();
            }
            else
            {
                EnterHSceneInitialPov();
            }
        }

        private void EnterStudioInitialPov()
        {
            var studio = global::Studio.Studio.Instance;
            if (studio == null || studio.cameraCtrl == null)
            {
                ShowToast("真实第一人称: Studio 尚未就绪");
                return;
            }

            BuildCycleList();
            if (_cycleList.Count == 0)
            {
                ShowToast("真实第一人称: 场景中未找到角色");
                return;
            }

            ChaControl preferred = null;
            if (studio.treeNodeCtrl != null && studio.treeNodeCtrl.selectObjectCtrl != null)
            {
                var selected = studio.treeNodeCtrl.selectObjectCtrl;
                for (int i = 0; i < selected.Length; i++)
                {
                    var ociChar = selected[i] as OCIChar;
                    if (ociChar != null && ociChar.charInfo != null)
                    {
                        preferred = ociChar.charInfo;
                        break;
                    }
                }
            }

            int startIdx = preferred != null ? _cycleList.IndexOf(preferred) : 0;
            if (startIdx < 0) startIdx = 0;

            _cycleIndex = startIdx;
            EnterPovForCharacter(_cycleList[_cycleIndex], studio.cameraCtrl.mainCmaera, studio.cameraCtrl);
        }

        private void EnterHSceneInitialPov()
        {
            if (_hSceneProc == null)
                _hSceneProc = FindObjectOfType<HSceneProc>();

            if (_hSceneProc == null || _hSceneProc.flags == null || _hSceneProc.flags.ctrlCamera == null)
            {
                ShowToast("真实第一人称: 仅在 H 场景与 Studio 中可用");
                return;
            }

            BuildCycleList();
            if (_cycleList.Count == 0)
            {
                ShowToast("真实第一人称: 未找到符合筛选条件的角色");
                return;
            }

            _cycleIndex = 0;
            var camCtrl = _hSceneProc.flags.ctrlCamera;
            var cam = camCtrl.thisCmaera != null ? camCtrl.thisCmaera : Camera.main;
            EnterPovForCharacter(_cycleList[_cycleIndex], cam, camCtrl);
        }

        private void CycleToNextCharacter(bool exitAfterLast)
        {
            BuildCycleList();
            if (_cycleList.Count == 0)
            {
                ExitPov(true);
                return;
            }

            int curIdx = ActiveChara != null ? _cycleList.IndexOf(ActiveChara) : _cycleIndex;
            int nextIdx = curIdx + 1;

            if (nextIdx >= _cycleList.Count)
            {
                if (exitAfterLast)
                {
                    ExitPov(true);
                    return;
                }
                nextIdx = 0;
            }

            _cycleIndex = nextIdx;
            ChaControl nextChara = _cycleList[_cycleIndex];
            if (nextChara == ActiveChara)
            {
                if (exitAfterLast) ExitPov(true);
                return;
            }

            // Switch character smoothly while keeping POV session active
            HeadEyeCtrl.Restore();
            ClearBoneDeltas();
            ActiveChara = nextChara;
            Kinematics.Reset(PluginCfg.DefaultFov.Value, true);
            HeadEyeCtrl.ApplyHeadHiding(ActiveChara, PluginCfg.HeadHideMode.Value);
            _refreshTimer = 0f;
            ApplyCameraTransformNow();

            ShowToast($"真实第一人称: {GetCharaDisplayName(ActiveChara)} ({_cycleIndex + 1}/{_cycleList.Count})");
        }

        private void EnterPovForCharacter(ChaControl chara, Camera cam, Behaviour camCtrl)
        {
            if (chara == null || cam == null)
            {
                ShowToast("真实第一人称: 相机或角色无效");
                return;
            }

            _gameCamera = cam;
            _disabledCamCtrl = camCtrl;
            ActiveChara = chara;
            IsPovActive = true;

            // Backup & disable game camera controller
            if (_disabledCamCtrl != null)
            {
                _camCtrlPrevEnabled = _disabledCamCtrl.enabled;
                _disabledCamCtrl.enabled = false;
            }

            // Backup camera transform & projection
            _hasCamBackup = true;
            _backupCamPos = _gameCamera.transform.position;
            _backupCamRot = _gameCamera.transform.rotation;
            _backupCamFov = _gameCamera.fieldOfView;
            _backupNearClip = _gameCamera.nearClipPlane;

            // Attach PreCull hook to guarantee final camera pose after all LateUpdates
            _preCullHook = _gameCamera.GetComponent<CameraPreCullHook>();
            if (_preCullHook == null)
            {
                _preCullHook = _gameCamera.gameObject.AddComponent<CameraPreCullHook>();
            }
            _preCullHook.enabled = true;

            Kinematics.Reset(PluginCfg.DefaultFov.Value, true);
            ClearBoneDeltas();
            HeadEyeCtrl.ApplyHeadHiding(ActiveChara, PluginCfg.HeadHideMode.Value);
            AutoDofCtrl.OnEnterPov(_gameCamera, PluginCfg);
            _refreshTimer = 0f;

            ApplyCameraTransformNow();

            string suffix = _cycleList.Count > 1 ? $" ({_cycleIndex + 1}/{_cycleList.Count})" : string.Empty;
            ShowToast($"真实第一人称: 开启 - {GetCharaDisplayName(ActiveChara)}{suffix}");
        }

        public void ExitPov(bool showToast)
        {
            if (!IsPovActive && !_hasCamBackup) return;

            IsPovActive = false;
            _draggingLook = false;
            _draggingFov = false;

            if (_cursorLocked)
            {
                SetCursorLock(false);
            }

            ClearBoneDeltas();
            HeadEyeCtrl.Restore();
            AutoDofCtrl.OnExitPov();

            if (_preCullHook != null)
            {
                _preCullHook.enabled = false;
            }

            if (_gameCamera != null && _hasCamBackup)
            {
                _gameCamera.transform.SetPositionAndRotation(_backupCamPos, _backupCamRot);
                _gameCamera.fieldOfView = _backupCamFov;
                _gameCamera.nearClipPlane = _backupNearClip;
            }
            _hasCamBackup = false;

            if (_disabledCamCtrl != null)
            {
                _disabledCamCtrl.enabled = _camCtrlPrevEnabled;
                _disabledCamCtrl = null;
            }

            ActiveChara = null;
            Kinematics.HasCapturedAnimHeadRot = false;

            if (showToast)
            {
                ShowToast("真实第一人称: 已关闭");
            }
        }

        private void BuildCycleList()
        {
            _cycleList.Clear();

            if (IsStudio)
            {
                var studio = global::Studio.Studio.Instance;
                if (studio == null || studio.dicObjectCtrl == null) return;
                foreach (var oci in studio.dicObjectCtrl.Values)
                {
                    var ociChar = oci as OCIChar;
                    if (ociChar != null && ociChar.charInfo != null && ociChar.charInfo.visibleAll)
                    {
                        _cycleList.Add(ociChar.charInfo);
                    }
                }
                return;
            }

            if (_hSceneProc == null)
                _hSceneProc = FindObjectOfType<HSceneProc>();
            if (_hSceneProc == null) return;

            var males = new List<ChaControl>();
            var females = new List<ChaControl>();

            var male = MaleField != null ? MaleField.GetValue(_hSceneProc) as ChaControl : null;
            var male1 = Male1Field != null ? Male1Field.GetValue(_hSceneProc) as ChaControl : null;
            if (male != null && male.visibleAll) males.Add(male);
            if (male1 != null && male1.visibleAll) males.Add(male1);

            var lstFemale = LstFemaleField != null ? LstFemaleField.GetValue(_hSceneProc) as List<ChaControl> : null;
            if (lstFemale != null)
            {
                for (int i = 0; i < lstFemale.Count; i++)
                {
                    var f = lstFemale[i];
                    if (f != null && f.visibleAll) females.Add(f);
                }
            }

            switch (PluginCfg.PreferredRole.Value)
            {
                case PreferredRoleOrder.MaleOnly:
                    _cycleList.AddRange(males);
                    break;
                case PreferredRoleOrder.FemaleOnly:
                    _cycleList.AddRange(females);
                    break;
                case PreferredRoleOrder.FemaleFirst:
                    _cycleList.AddRange(females);
                    _cycleList.AddRange(males);
                    break;
                case PreferredRoleOrder.MaleFirst:
                case PreferredRoleOrder.All:
                default:
                    _cycleList.AddRange(males);
                    _cycleList.AddRange(females);
                    break;
            }
        }

        private List<ChaControl> CollectAllSceneCharas()
        {
            var list = new List<ChaControl>();

            if (IsStudio)
            {
                var studio = global::Studio.Studio.Instance;
                if (studio != null && studio.dicObjectCtrl != null)
                {
                    foreach (var oci in studio.dicObjectCtrl.Values)
                    {
                        var ociChar = oci as OCIChar;
                        if (ociChar != null && ociChar.charInfo != null)
                            list.Add(ociChar.charInfo);
                    }
                }
                return list;
            }

            if (_hSceneProc != null)
            {
                var male = MaleField != null ? MaleField.GetValue(_hSceneProc) as ChaControl : null;
                var male1 = Male1Field != null ? Male1Field.GetValue(_hSceneProc) as ChaControl : null;
                if (male != null) list.Add(male);
                if (male1 != null) list.Add(male1);

                var lstFemale = LstFemaleField != null ? LstFemaleField.GetValue(_hSceneProc) as List<ChaControl> : null;
                if (lstFemale != null)
                {
                    for (int i = 0; i < lstFemale.Count; i++)
                    {
                        if (lstFemale[i] != null) list.Add(lstFemale[i]);
                    }
                }
            }

            return list;
        }

        private static string GetCharaDisplayName(ChaControl chara)
        {
            if (chara == null) return "未知角色";
            if (chara.chaFile != null && chara.chaFile.parameter != null)
            {
                string full = chara.chaFile.parameter.fullname;
                if (!string.IsNullOrEmpty(full)) return full.Trim();
            }
            return chara.sex == 0 ? "男主" : "女主";
        }

        private void ShowToast(string message)
        {
            if (!PluginCfg.ShowNotifications.Value) return;
            _toastText = message;
            _toastTimer = 1.6f;
        }

        private void OnGUI()
        {
            if (_toastTimer <= 0f || string.IsNullOrEmpty(_toastText)) return;

            if (_toastStyle == null)
            {
                _toastStyle = new GUIStyle(GUI.skin.box)
                {
                    fontSize = 15,
                    alignment = TextAnchor.MiddleCenter,
                    padding = new RectOffset(14, 14, 6, 6)
                };
                _toastStyle.normal.textColor = Color.white;
            }

            float alpha = _toastTimer < 0.35f ? _toastTimer / 0.35f : 1f;
            Color prevColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);

            GUIContent content = new GUIContent(_toastText);
            Vector2 size = _toastStyle.CalcSize(content);
            float w = Mathf.Max(220f, size.x + 20f);
            float h = size.y + 8f;
            Rect rect = new Rect((Screen.width - w) * 0.5f, 22f, w, h);
            GUI.Box(rect, content, _toastStyle);

            GUI.color = prevColor;
        }
    }
}
