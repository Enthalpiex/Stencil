using KSP.UI.Screens;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace Stencil
{
    [KSPAddon(KSPAddon.Startup.EditorAny, false)]
    public sealed class StencilEditorAddon : MonoBehaviour
    {
        private const string InputLockId = "StencilPanelLock";

        private EditorReferenceModelService _service;
        private EditorWindowState _state;
        private EditorWindowController _controller;
        private KspReferenceModelRuntime _runtime;
        private ReferenceModelPersistenceService _persistence;
        private Rect _windowRect;
        private int _windowId;
        private ApplicationLauncherButton _appButton;
        private StencilIconProvider _iconProvider;

        private string _pathInput;
        private Rect _pickerRect;
        private int _pickerWindowId;
        private bool _isPickerVisible;
        private string[] _pickerFiles;
        private Vector2 _pickerScroll;

        private Rect _sliceRect;
        private int _sliceWindowId;
        private bool _isSliceVisible;
        private Vector2 _sliceScroll;

        private Rect _settingsRect;
        private int _settingsWindowId;
        private bool _isSettingsVisible;

        private GUIStyle _windowStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _textFieldStyle;
        private Texture2D _colorWheelTexture;

        private const float OpacityStep = 0.05f;
        private const float ScaleStep = 0.000001f;
        private const float SlicePositionStep = 1f;
        private const float SliceRotationStep = 15f;

        private Guid? _selectedForInputs;
        private string _opacityInput;
        private string _scaleInput;
        private string _moveStepInput;
        private string _rotateStepInput;
        private string _colorHexInput;
        private Vector2 _mainScroll;
        private string _titleText;
        private bool _mainAdvancedVisible;
        private bool _colorPickerVisible;
        private bool _sliceColorPickerVisible;

        private float _uiScale;
        private string _uiScaleInput;
        private float _modelBrightness;
        private bool _stylesDirty;

        private string _sliceApx;
        private string _sliceApy;
        private string _sliceApz;
        private string _sliceArx;
        private string _sliceAry;
        private string _sliceArz;
        private string _sliceBpx;
        private string _sliceBpy;
        private string _sliceBpz;
        private string _sliceBrx;
        private string _sliceBry;
        private string _sliceBrz;
        private string _sliceLineColorHexInput;
        private string _sliceLineWidthInput;
        private bool _slicePlaneASelected = true;
        private bool _sliceAdvancedVisible;

        private bool _inputLocked;
        private bool _isFlightScene;
        private bool _isLoadingSavedModels;
        private bool _saveDirty;
        private float _lastSaveRequestTime;
        private string _currentVesselKey;
        private string _loadedVesselKey;
        private bool _vesselPersistenceInitialized;
        private bool _isGizmoVisible = true;
        private KeyCode _togglePanelKey = KeyCode.F5;
        private KeyCode _toggleGizmoKey = KeyCode.F6;
        private KeyCode _increaseOpacityKey = KeyCode.RightBracket;
        private KeyCode _decreaseOpacityKey = KeyCode.LeftBracket;
        private KeyCode _toggleDisplayModeKey = KeyCode.F7;
        private HotkeyBindingTarget _hotkeyRecordingTarget = HotkeyBindingTarget.None;

        // Cached reflection for input lock (P0 fix: avoid per-call Type.GetType)
        private static Type _controlTypesType;
        private static Type _inputLockType;
        private static MethodInfo _setControlLockMethod;
        private static MethodInfo _removeControlLockMethod;
        private static long _cachedControlTypesMask;
        private static bool _inputLockReflectionCached;

        private const float AutoSaveDelaySeconds = 1.5f;
        private const string EditorSettingsFileName = "editor-settings.cfg";

        private enum HotkeyBindingTarget
        {
            None,
            TogglePanel,
            ToggleGizmo,
            IncreaseOpacity,
            DecreaseOpacity,
            ToggleDisplayMode
        }

        private static string T(string key, params object[] args)
        {
            return StencilI18n.Tr(key, args);
        }

        private void Start()
        {
            _isFlightScene = HighLogic.LoadedSceneIsFlight;
            DebugLog.Write("Stencil addon start begin. Scene=" + (_isFlightScene ? "Flight" : "Editor") + ".");
            _service = new EditorReferenceModelService();
            _state = new EditorWindowState();
            _controller = new EditorWindowController(_service, _state);
            _runtime = new KspReferenceModelRuntime(_service);
            DebugLog.Write("Stencil addon runtime initialized.");
            if (!_isFlightScene)
            {
                _persistence = new ReferenceModelPersistenceService();
                _service.ModelAdded += OnReferenceModelChanged;
                _service.ModelRemoved += OnReferenceModelRemoved;
                _service.ModelUpdated += OnReferenceModelChanged;
            }
            _runtime.Start();
            _iconProvider = new StencilIconProvider();
            if (!_isFlightScene)
            {
                GameEvents.onAboutToSaveShip.Add(OnAboutToSaveShip);
                GameEvents.onEditorLoad.Add(OnEditorCraftLoaded);
                GameEvents.onEditorRestart.Add(OnEditorRestart);
            }

            _windowRect = new Rect(260f, 120f, 620f, 620f);
            _windowId = Guid.NewGuid().GetHashCode();
            _pickerRect = new Rect(900f, 120f, 560f, 460f);
            _pickerWindowId = Guid.NewGuid().GetHashCode();
            _sliceRect = new Rect(900f, 600f, 560f, 520f);
            _sliceWindowId = Guid.NewGuid().GetHashCode();
            _settingsRect = new Rect(980f, 120f, 420f, 430f);
            _settingsWindowId = Guid.NewGuid().GetHashCode();
            _pathInput = string.Empty;
            _pickerFiles = new string[0];
            _state.Hide();

            _opacityInput = "0.35";
            _scaleInput = "0.02";
            _moveStepInput = "0.25";
            _rotateStepInput = "15";
            _colorHexInput = "#FFFFFF";
            _titleText = "Stencil v" + GetDisplayVersion() + "-Beta";
            _uiScale = 0.7f;
            _uiScaleInput = "0.70";
            _modelBrightness = 1f;

            _sliceApx = "0";
            _sliceApy = "0";
            _sliceApz = "0";
            _sliceArx = "0";
            _sliceAry = "0";
            _sliceArz = "0";
            _sliceBpx = "0";
            _sliceBpy = "0";
            _sliceBpz = "0";
            _sliceBrx = "0";
            _sliceBry = "180";
            _sliceBrz = "0";
            _sliceLineColorHexInput = "#FF6B14";
            _sliceLineWidthInput = "0.02";

            LoadEditorSettings();
            if (_runtime != null)
            {
                _runtime.SetModelBrightness(_modelBrightness);
            }
            DebugLog.Write("Stencil addon start complete.");
        }

        private void Update()
        {
            EnsureAppButton();
            if (!_isFlightScene)
            {
                HandleHotkeys();
            }
            if (_runtime != null)
            {
                _runtime.SetPointerBlockedByUi(IsPointerOverStencilWindow());
                _runtime.SetGizmoVisible(_isGizmoVisible);
                _runtime.SetSelectedModel(_state.SelectedModelId);
                var selected = _controller.GetSelectedModelOrNull();
                _runtime.SetSliceGizmo(_isSliceVisible && selected != null && selected.SliceMode != ReferenceSliceMode.All, _slicePlaneASelected);
                _runtime.Tick();
            }

            UpdateEditorInputLock();
            if (!_isFlightScene)
            {
                UpdateVesselPersistence();
                FlushAutoSaveIfNeeded(false);
            }
        }

        private bool IsPointerOverStencilWindow()
        {
            var point = new Vector2(UnityEngine.Input.mousePosition.x, Screen.height - UnityEngine.Input.mousePosition.y);
            return (_state.IsVisible && _windowRect.Contains(point)) ||
                   (_isPickerVisible && _pickerRect.Contains(point)) ||
                   (_isSliceVisible && _sliceRect.Contains(point)) ||
                   (_isSettingsVisible && _settingsRect.Contains(point));
        }

        private void OnGUI()
        {
            EnsureStyles();
            if (!_isFlightScene)
            {
                ProcessHotkeyRecording();
            }

            if (_state.IsVisible)
            {
                _windowRect = GUILayout.Window(_windowId, _windowRect, DrawWindow, "Stencil", _windowStyle);
                _state.SetWindowRect(new FloatRect(_windowRect.x, _windowRect.y, _windowRect.width, _windowRect.height));
            }

            if (_isPickerVisible)
            {
                _pickerRect = GUILayout.Window(_pickerWindowId, _pickerRect, DrawPickerWindow, T("window.chooseModel"), _windowStyle);
            }

            if (_isSliceVisible)
            {
                _sliceRect = GUILayout.Window(_sliceWindowId, _sliceRect, DrawSliceWindow, "Slice", _windowStyle);
            }

            if (_isSettingsVisible)
            {
                _settingsRect = GUILayout.Window(_settingsWindowId, _settingsRect, DrawSettingsWindow, "Settings", _windowStyle);
            }

            UpdateEditorInputLock();
        }

        private void OnDestroy()
        {
            if (_appButton != null && ApplicationLauncher.Instance != null)
            {
                ApplicationLauncher.Instance.RemoveModApplication(_appButton);
                _appButton = null;
            }

            RemovePanelInputLock();

            if (!_isFlightScene)
            {
                FlushAutoSaveIfNeeded(true);
                GameEvents.onAboutToSaveShip.Remove(OnAboutToSaveShip);
                GameEvents.onEditorLoad.Remove(OnEditorCraftLoaded);
                GameEvents.onEditorRestart.Remove(OnEditorRestart);

                if (_service != null)
                {
                    _service.ModelAdded -= OnReferenceModelChanged;
                    _service.ModelRemoved -= OnReferenceModelRemoved;
                    _service.ModelUpdated -= OnReferenceModelChanged;
                }
            }

            if (_runtime != null)
            {
                _runtime.Dispose();
                _runtime = null;
            }

            if (_colorWheelTexture != null)
            {
                Destroy(_colorWheelTexture);
                _colorWheelTexture = null;
            }

            SaveEditorSettings();
        }

        private void OnReferenceModelChanged(ReferenceModel model)
        {
            MarkAutoSaveDirty();
        }

        private void OnReferenceModelRemoved(Guid id)
        {
            MarkAutoSaveDirty();
        }

        private void MarkAutoSaveDirty()
        {
            if (_isLoadingSavedModels)
            {
                return;
            }

            _saveDirty = true;
            _lastSaveRequestTime = Time.realtimeSinceStartup;
        }

        private void UpdateVesselPersistence()
        {
            if (_vesselPersistenceInitialized)
            {
                return;
            }

            if (EditorLogic.fetch == null || EditorLogic.fetch.ship == null)
            {
                return;
            }

            _vesselPersistenceInitialized = true;
            var vesselKey = GetCurrentVesselKey();
            if (string.IsNullOrWhiteSpace(vesselKey) || !IsCurrentCraftSaved())
            {
                return;
            }

            LoadVesselSetup(vesselKey);
        }

        private void OnAboutToSaveShip(ShipConstruct ship)
        {
            if (ship == null || _persistence == null || _service == null)
            {
                return;
            }

            var vesselKey = SanitizeVesselKey(ship.shipName);
            if (string.IsNullOrWhiteSpace(vesselKey))
            {
                return;
            }

            try
            {
                _persistence.SaveForVessel(vesselKey, _service.Models);
                _currentVesselKey = vesselKey;
                _loadedVesselKey = vesselKey;
                _saveDirty = false;
            }
            catch (Exception ex)
            {
                DebugLog.WriteWarning("Could not save reference models for vessel " + vesselKey + ". " + ex.Message);
            }
        }

        private void OnEditorCraftLoaded(ShipConstruct ship, CraftBrowserDialog.LoadType loadType)
        {
            if (loadType == CraftBrowserDialog.LoadType.Merge || ship == null)
            {
                return;
            }

            _vesselPersistenceInitialized = true;
            var vesselKey = SanitizeVesselKey(ship.shipName);
            LoadVesselSetup(vesselKey);
        }

        private void OnEditorRestart()
        {
            _vesselPersistenceInitialized = true;
            _currentVesselKey = null;
            _loadedVesselKey = null;
            _saveDirty = false;
            if (_service != null)
            {
                try
                {
                    _isLoadingSavedModels = true;
                    _service.RemoveAllModels();
                }
                finally
                {
                    _isLoadingSavedModels = false;
                }
            }
        }

        private void LoadVesselSetup(string vesselKey)
        {
            if (string.IsNullOrWhiteSpace(vesselKey) || _persistence == null || _service == null)
            {
                return;
            }

            try
            {
                _isLoadingSavedModels = true;
                _service.RemoveAllModels();
                var loaded = _persistence.LoadForVessel(vesselKey, _service);
                _currentVesselKey = vesselKey;
                _loadedVesselKey = vesselKey;
                _saveDirty = false;
                _selectedForInputs = null;
                if (loaded > 0)
                {
                    _state.SetStatus("Loaded saved references: " + loaded.ToString(CultureInfo.InvariantCulture));
                }
            }
            catch (Exception ex)
            {
                DebugLog.WriteWarning("Could not load saved reference models for vessel " + vesselKey + ". " + ex.Message);
            }
            finally
            {
                _isLoadingSavedModels = false;
            }
        }

        private void FlushAutoSaveIfNeeded(bool force)
        {
            if (!_saveDirty || _persistence == null || _service == null || string.IsNullOrWhiteSpace(_currentVesselKey))
            {
                return;
            }

            // Editing the title is KSP's "Save As" workflow. Keep the current
            // setup in memory without overwriting the old craft; onAboutToSaveShip
            // writes it under the new name when the user actually saves.
            var visibleVesselKey = GetCurrentVesselKey();
            if (!string.Equals(visibleVesselKey, _currentVesselKey, StringComparison.Ordinal))
            {
                return;
            }

            if (!force && Time.realtimeSinceStartup - _lastSaveRequestTime < AutoSaveDelaySeconds)
            {
                return;
            }

            try
            {
                _persistence.SaveForVessel(_currentVesselKey, _service.Models);
                _saveDirty = false;
            }
            catch (Exception ex)
            {
                DebugLog.WriteWarning("Could not save reference models for vessel " + _currentVesselKey + ". " + ex.Message);
            }
        }

        private static string GetCurrentVesselKey()
        {
            try
            {
                if (EditorLogic.fetch == null || EditorLogic.fetch.ship == null)
                {
                    return null;
                }

                var shipName = EditorLogic.fetch.ship.shipName;
                if (string.IsNullOrWhiteSpace(shipName))
                {
                    return null;
                }

                return SanitizeVesselKey(shipName);
            }
            catch (Exception ex)
            {
                DebugLog.WriteWarning("Could not resolve current vessel key. " + ex.Message);
                return null;
            }
        }

        private static bool IsCurrentCraftSaved()
        {
            try
            {
                if (EditorLogic.fetch == null || EditorLogic.fetch.ship == null)
                {
                    return false;
                }

                var shipName = EditorLogic.fetch.ship.shipName;
                if (string.IsNullOrWhiteSpace(shipName))
                {
                    return false;
                }

                var savePath = ShipConstruction.GetSavePath(shipName);
                return !string.IsNullOrWhiteSpace(savePath) && File.Exists(savePath);
            }
            catch (Exception ex)
            {
                DebugLog.WriteWarning("Could not determine whether the current craft is saved. " + ex.Message);
                return false;
            }
        }

        private static string SanitizeVesselKey(string shipName)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var chars = shipName.Trim().ToCharArray();
            for (var i = 0; i < chars.Length; i++)
            {
                for (var j = 0; j < invalid.Length; j++)
                {
                    if (chars[i] == invalid[j])
                    {
                        chars[i] = '_';
                        break;
                    }
                }
            }

            var key = new string(chars).Trim();
            return string.IsNullOrWhiteSpace(key) ? null : key;
        }

        private void EnsureAppButton()
        {
            if (_appButton != null)
            {
                return;
            }

            if (ApplicationLauncher.Instance == null || !ApplicationLauncher.Ready)
            {
                return;
            }

            Texture iconTexture = null;
            object iconObj;
            if (_iconProvider != null && _iconProvider.TryGetToolbarIcon(out iconObj))
            {
                iconTexture = iconObj as Texture;
            }

            if (iconTexture == null)
            {
                var fallback = new Texture2D(2, 2);
                fallback.SetPixel(0, 0, Color.white);
                fallback.SetPixel(1, 0, Color.white);
                fallback.SetPixel(0, 1, Color.white);
                fallback.SetPixel(1, 1, Color.white);
                fallback.Apply();
                iconTexture = fallback;
            }

            _appButton = ApplicationLauncher.Instance.AddModApplication(
                OnAppButtonOn,
                OnAppButtonOff,
                null,
                null,
                null,
                null,
                ApplicationLauncher.AppScenes.VAB |
                ApplicationLauncher.AppScenes.SPH |
                ApplicationLauncher.AppScenes.FLIGHT,
                iconTexture);
        }

        private void OnAppButtonOn()
        {
            ShowMainPanel();
        }

        private void OnAppButtonOff()
        {
            HideMainPanel();
        }

        private void ShowMainPanel()
        {
            _state.Show();
            SetAppButtonState(true);
        }

        private void HideMainPanel()
        {
            _state.Hide();
            _isPickerVisible = false;
            _isSliceVisible = false;
            _isSettingsVisible = false;
            SetAppButtonState(false);
        }

        private void ToggleMainPanel()
        {
            if (_state.IsVisible)
            {
                HideMainPanel();
            }
            else
            {
                ShowMainPanel();
            }
        }

        private void ToggleGizmoVisibility()
        {
            _isGizmoVisible = !_isGizmoVisible;
            if (_runtime != null)
            {
                _runtime.SetGizmoVisible(_isGizmoVisible);
            }
        }

        private static Float3 GetFlightFocusPosition()
        {
            try
            {
                if (FlightCamera.fetch != null)
                {
                    var pivot = FlightCamera.fetch.GetPivot();
                    if (pivot != null)
                    {
                        var position = pivot.position;
                        return new Float3(position.x, position.y, position.z);
                    }
                }
            }
            catch (Exception ex)
            {
                DebugLog.WriteWarning("Could not read the flight camera focus. " + ex.Message);
            }

            if (FlightGlobals.ActiveVessel != null)
            {
                var vesselPosition = FlightGlobals.ActiveVessel.transform.position;
                return new Float3(vesselPosition.x, vesselPosition.y, vesselPosition.z);
            }

            var camera = Camera.main;
            if (camera != null)
            {
                var fallbackPosition = camera.transform.position + camera.transform.forward * 50f;
                return new Float3(fallbackPosition.x, fallbackPosition.y, fallbackPosition.z);
            }

            return new Float3(0f, 0f, 0f);
        }

        private void HandleHotkeys()
        {
            if (_hotkeyRecordingTarget != HotkeyBindingTarget.None)
            {
                return;
            }

            if (UnityEngine.Input.GetKeyDown(_togglePanelKey))
            {
                ToggleMainPanel();
            }

            if (UnityEngine.Input.GetKeyDown(_toggleGizmoKey))
            {
                ToggleGizmoVisibility();
            }

            if (UnityEngine.Input.GetKeyDown(_increaseOpacityKey))
            {
                AdjustSelectedOpacity(OpacityStep);
            }

            if (UnityEngine.Input.GetKeyDown(_decreaseOpacityKey))
            {
                AdjustSelectedOpacity(-OpacityStep);
            }

            if (UnityEngine.Input.GetKeyDown(_toggleDisplayModeKey))
            {
                ToggleSelectedDisplayMode();
            }
        }

        private void AdjustSelectedOpacity(float delta)
        {
            var selected = _controller.GetSelectedModelOrNull();
            if (selected == null)
            {
                return;
            }

            var opacity = Mathf.Clamp01(selected.Opacity + delta);
            _controller.SetSelectedOpacity(opacity);
            _opacityInput = opacity.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private void ToggleSelectedDisplayMode()
        {
            var selected = _controller.GetSelectedModelOrNull();
            if (selected == null)
            {
                return;
            }

            var mode = selected.DisplayMode == ReferenceDisplayMode.OuterShell
                ? ReferenceDisplayMode.Mixed
                : selected.DisplayMode == ReferenceDisplayMode.Mixed
                    ? ReferenceDisplayMode.Wireframe
                    : ReferenceDisplayMode.OuterShell;
            _controller.SetSelectedDisplayMode(mode);
        }

        private void DrawWindow(int id)
        {
            EnsureStyles();

            GUILayout.BeginVertical();
            _mainScroll = GUILayout.BeginScrollView(_mainScroll, GUILayout.ExpandHeight(true));

            GUILayout.Label(_titleText, _labelStyle);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(T("button.settings"), _buttonStyle))
            {
                _isSettingsVisible = !_isSettingsVisible;
            }
            GUILayout.EndHorizontal();

            GUILayout.Label(T("label.importFormats"), _labelStyle);
            GUILayout.Label(string.IsNullOrWhiteSpace(_pathInput) ? T("label.noFileSelected") : Path.GetFileName(_pathInput), _labelStyle);

            if (GUILayout.Button(T("button.chooseFile"), _buttonStyle))
            {
                RefreshPickerFiles();
                _isPickerVisible = true;
            }

            GUI.enabled = !string.IsNullOrWhiteSpace(_state.PendingImportPath);
            if (GUILayout.Button(T("button.import"), _buttonStyle))
            {
                Guid importedId;
                string error;
                var ok = _controller.TryImportFromPendingPath(out importedId, out error);
                if (ok)
                {
                    if (_isFlightScene)
                    {
                        _controller.MoveSelected(GetFlightFocusPosition());
                    }
                    else
                    {
                        var importHeight = EditorDriver.editorFacility == EditorFacility.SPH ? 10f : 15f;
                        _controller.MoveSelected(new Float3(0f, importHeight, 0f));
                    }
                }
            }
            GUI.enabled = true;

            GUILayout.Space(8f);
            GUILayout.Label(T("label.models"), _labelStyle);
            var snapshot = _controller.GetSnapshot();
            for (var i = 0; i < snapshot.Models.Length; i++)
            {
                var item = snapshot.Models[i];
                var caption = item.IsSelected ? "> " + item.Name : item.Name;
                if (GUILayout.Button(caption, _buttonStyle))
                {
                    _controller.SelectByIndex(i);
                }
            }

            GUILayout.Space(8f);
            if (GUILayout.Button(T("button.removeSelected"), _buttonStyle))
            {
                _controller.RemoveSelected();
            }

            if (GUILayout.Button(T("button.removeAll"), _buttonStyle))
            {
                _controller.RemoveAll();
            }

            var selected = _controller.GetSelectedModelOrNull();
            if (selected != null)
            {
                EnsureSelectedInputs(selected);

                GUILayout.Space(8f);
                GUILayout.Label(T("label.position", selected.Transform.Position.X.ToString("0.###", CultureInfo.InvariantCulture), selected.Transform.Position.Y.ToString("0.###", CultureInfo.InvariantCulture), selected.Transform.Position.Z.ToString("0.###", CultureInfo.InvariantCulture)), _labelStyle);
                GUILayout.Label(T("label.rotation", selected.Transform.RotationEuler.X.ToString("0.###", CultureInfo.InvariantCulture), selected.Transform.RotationEuler.Y.ToString("0.###", CultureInfo.InvariantCulture), selected.Transform.RotationEuler.Z.ToString("0.###", CultureInfo.InvariantCulture)), _labelStyle);

                if (GUILayout.Button(_mainAdvancedVisible ? T("button.hideAdvanced") : T("button.showAdvanced"), _buttonStyle))
                {
                    _mainAdvancedVisible = !_mainAdvancedVisible;
                }

                if (_mainAdvancedVisible)
                {
                    GUILayout.Label(T("label.moveStep"), _labelStyle);
                    _moveStepInput = DrawLargeTextField(_moveStepInput);
                    DrawTransformNudgeButtons(true);

                    GUILayout.Space(4f);
                    GUILayout.Label(T("label.rotateStep"), _labelStyle);
                    _rotateStepInput = DrawLargeTextField(_rotateStepInput);
                    DrawTransformNudgeButtons(false);
                }

                GUILayout.Space(4f);
                GUILayout.Label(T("label.opacity"), _labelStyle);
                DrawNumberAdjustRow(
                    ref _opacityInput,
                    OpacityStep,
                    0f,
                    1f,
                    functionValue => _controller.SetSelectedOpacity(functionValue),
                    "0.00");

                GUILayout.Space(4f);
                GUILayout.Label(T("label.scaleUniform"), _labelStyle);
                DrawNumberAdjustRow(
                    ref _scaleInput,
                    ScaleStep,
                    0.000001f,
                    float.MaxValue,
                    functionValue => _controller.SetSelectedUniformScale(functionValue),
                    "0.######");

                GUILayout.Space(4f);
                GUILayout.Label(T("label.quickAlign"), _labelStyle);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Front", _buttonStyle)) { SetSelectedRotationAbsolute(new Float3(0f, 0f, 0f)); }
                if (GUILayout.Button("Back", _buttonStyle)) { SetSelectedRotationAbsolute(new Float3(0f, 180f, 0f)); }
                if (GUILayout.Button("Left", _buttonStyle)) { SetSelectedRotationAbsolute(new Float3(0f, -90f, 0f)); }
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Right", _buttonStyle)) { SetSelectedRotationAbsolute(new Float3(0f, 90f, 0f)); }
                if (GUILayout.Button("Top", _buttonStyle)) { SetSelectedRotationAbsolute(new Float3(-90f, 0f, 0f)); }
                if (GUILayout.Button("Bottom", _buttonStyle)) { SetSelectedRotationAbsolute(new Float3(90f, 0f, 0f)); }
                GUILayout.EndHorizontal();

                GUILayout.Space(4f);
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label(T("label.appearance"), _labelStyle);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(T("display.outerShell"), _buttonStyle)) { _controller.SetSelectedDisplayMode(ReferenceDisplayMode.OuterShell); }
                if (GUILayout.Button(T("display.transparent"), _buttonStyle)) { _controller.SetSelectedDisplayMode(ReferenceDisplayMode.Mixed); }
                if (GUILayout.Button(T("display.wireframe"), _buttonStyle)) { _controller.SetSelectedDisplayMode(ReferenceDisplayMode.Wireframe); }
                GUILayout.EndHorizontal();

                if (GUILayout.Button(
                    selected.RenderTextures ? T("button.texturesOn") : T("button.texturesOff"),
                    _buttonStyle))
                {
                    _controller.SetSelectedTextureRendering(!selected.RenderTextures);
                }

                GUILayout.Space(4f);
                GUILayout.Label(T("label.untexturedColor"), _labelStyle);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(T("button.colorPicker"), _buttonStyle)) _colorPickerVisible = !_colorPickerVisible;
                if (GUILayout.Button(T("color.white"), _buttonStyle)) ApplyPresetColor("#FFFFFF");
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                _colorHexInput = DrawLargeTextField(_colorHexInput ?? "#FFFFFF");
                if (GUILayout.Button(T("button.applyColor"), _buttonStyle)) ApplySelectedColorFromHex();
                GUILayout.EndHorizontal();
                if (_colorPickerVisible) DrawColorWheel(false);
                GUILayout.EndVertical();

                if (GUILayout.Button(T("button.sliceWindow"), _buttonStyle))
                {
                    _isSliceVisible = !_isSliceVisible;
                }
            }

            GUILayout.Space(8f);
            GUILayout.Label(T("label.status", _state.LastStatusMessage), _labelStyle);

            if (GUILayout.Button(T("button.close"), _buttonStyle))
            {
                HideMainPanel();
            }

            GUILayout.EndScrollView();
            GUILayout.EndVertical();
            GUI.DragWindow();
        }

        private void DrawSettingsWindow(int id)
        {
            EnsureStyles();
            GUILayout.BeginVertical();
            GUILayout.Label(T("settings.interface"), _labelStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label(T("settings.uiScale"), _labelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("-", _buttonStyle, GUILayout.Width(36f)))
            {
                SetUiScale(_uiScale - 0.1f);
            }
            GUILayout.Label(_uiScale.ToString("0.00", CultureInfo.InvariantCulture), _labelStyle);
            if (GUILayout.Button("+", _buttonStyle, GUILayout.Width(36f)))
            {
                SetUiScale(_uiScale + 0.1f);
            }
            GUILayout.EndHorizontal();
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.Label(T("settings.modelBrightness"), _labelStyle);
            GUILayout.BeginHorizontal();
            var brightness = GUILayout.HorizontalSlider(
                _modelBrightness,
                0.25f,
                3f,
                GUILayout.ExpandWidth(true));
            GUILayout.Label(
                _modelBrightness.ToString("0.00", CultureInfo.InvariantCulture),
                _labelStyle,
                GUILayout.Width(62f));
            GUILayout.EndHorizontal();
            if (Math.Abs(brightness - _modelBrightness) > 0.001f)
            {
                SetModelBrightness(brightness);
            }

            GUILayout.Space(6f);
            GUILayout.Label(T("settings.gizmo"), _labelStyle);
            DrawSettingsToggleRow(T("settings.showGizmo"), _isGizmoVisible, ToggleGizmoVisibility, 130f);
            DrawSettingsToggleRow(T("settings.flipWinding"), _runtime != null && _runtime.WindingFlipped, ToggleWinding, 130f);

            GUILayout.Space(6f);
            GUILayout.Label(T("settings.shortcuts"), _labelStyle);
            if (_isFlightScene)
            {
                GUILayout.Label(T("settings.shortcutsDisabledInFlight"), _labelStyle);
            }
            else
            {
                DrawHotkeyRecordRow(T("settings.mainPanel"), _togglePanelKey, HotkeyBindingTarget.TogglePanel, 130f);
                DrawHotkeyRecordRow(T("settings.transformGizmo"), _toggleGizmoKey, HotkeyBindingTarget.ToggleGizmo, 130f);
                DrawHotkeyRecordRow(T("settings.opacityIncrease"), _increaseOpacityKey, HotkeyBindingTarget.IncreaseOpacity, 130f);
                DrawHotkeyRecordRow(T("settings.opacityDecrease"), _decreaseOpacityKey, HotkeyBindingTarget.DecreaseOpacity, 130f);
                DrawHotkeyRecordRow(T("settings.toggleDisplayMode"), _toggleDisplayModeKey, HotkeyBindingTarget.ToggleDisplayMode, 130f);
            }

            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(T("button.resetDefaults"), _buttonStyle, GUILayout.ExpandWidth(true)))
            {
                ResetEditorSettings();
            }
            if (GUILayout.Button(T("button.close"), _buttonStyle, GUILayout.ExpandWidth(true)))
            {
                _isSettingsVisible = false;
            }
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
            GUI.DragWindow();
        }

        private void DrawSettingsToggleRow(string label, bool enabled, Action onClick, float buttonWidth)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _labelStyle);
            if (GUILayout.Button(enabled ? "On" : "Off", _buttonStyle, GUILayout.Width(buttonWidth)))
            {
                onClick();
                SaveEditorSettings();
            }
            GUILayout.EndHorizontal();
        }

        private void ToggleWinding()
        {
            if (_runtime != null)
            {
                _runtime.SetWindingFlipped(!_runtime.WindingFlipped);
            }
        }

        private void DrawPickerWindow(int id)
        {
            EnsureStyles();

            GUILayout.BeginVertical();

            var folder = ModAssets.GetModelScanFolderPath();
            GUILayout.Label(folder, _labelStyle);

            if (GUILayout.Button(T("button.refresh"), _buttonStyle))
            {
                RefreshPickerFiles();
            }

            _pickerScroll = GUILayout.BeginScrollView(_pickerScroll, GUILayout.Height(280f));
            if (_pickerFiles.Length == 0)
            {
                GUILayout.Label(T("label.noSupportedFiles"), _labelStyle);
            }
            else
            {
                for (var i = 0; i < _pickerFiles.Length; i++)
                {
                    var filePath = _pickerFiles[i];
                    if (GUILayout.Button(GetPickerDisplayPath(filePath), _buttonStyle))
                    {
                        _pathInput = filePath;
                        _state.PendingImportPath = filePath;
                        _state.SetStatus(T("status.selected", GetPickerDisplayPath(filePath)));
                        _isPickerVisible = false;
                    }
                }
            }
            GUILayout.EndScrollView();

            if (GUILayout.Button(T("button.close"), _buttonStyle))
            {
                _isPickerVisible = false;
            }

            GUILayout.EndVertical();
            GUI.DragWindow();
        }

        private void DrawSliceWindow(int id)
        {
            EnsureStyles();

            GUILayout.BeginVertical();
            _sliceScroll = GUILayout.BeginScrollView(_sliceScroll, GUILayout.Height(Mathf.Min(Screen.height * 0.55f, 460f)));

            var selected = _controller.GetSelectedModelOrNull();
            if (selected == null)
            {
                GUILayout.Label(T("label.selectModelFirst"), _labelStyle);
                GUILayout.EndScrollView();
                if (GUILayout.Button(T("button.close"), _buttonStyle))
                {
                    _isSliceVisible = false;
                }
                GUILayout.EndVertical();
                GUI.DragWindow();
                return;
            }

            EnsureSelectedInputs(selected);

            if (GUILayout.Button(
                selected.RenderTextures ? T("button.texturesOn") : T("button.texturesOff"),
                _buttonStyle))
            {
                _controller.SetSelectedTextureRendering(!selected.RenderTextures);
            }

            GUILayout.Label(T("slice.mode"), _labelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(T("slice.off"), _buttonStyle)) { _controller.SetSelectedSliceMode(ReferenceSliceMode.All); }
            if (GUILayout.Button(T("slice.half"), _buttonStyle)) { _controller.SetSelectedSliceMode(ReferenceSliceMode.OneSide); }
            if (GUILayout.Button(T("slice.dual"), _buttonStyle)) { _controller.SetSelectedSliceMode(ReferenceSliceMode.Between); }
            GUILayout.EndHorizontal();

            GUILayout.Label(selected.SliceMode == ReferenceSliceMode.Between ? T("slice.keepRegion") : T("slice.keepSide"), _labelStyle);
            GUILayout.BeginHorizontal();
            var positiveCaption = selected.SliceMode == ReferenceSliceMode.Between ? T("slice.between") : T("slice.arrowSide");
            var negativeCaption = selected.SliceMode == ReferenceSliceMode.Between ? T("slice.outside") : T("slice.oppositeSide");
            if (GUILayout.Button(positiveCaption, _buttonStyle)) { _controller.SetSelectedSliceSide(ReferenceSliceSide.Positive); }
            if (GUILayout.Button(negativeCaption, _buttonStyle)) { _controller.SetSelectedSliceSide(ReferenceSliceSide.Negative); }
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.Label(T("slice.editPlane"), _labelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button((_slicePlaneASelected ? "> " : "") + T("slice.planeA"), _buttonStyle)) { _slicePlaneASelected = true; }
            GUI.enabled = selected.SliceMode == ReferenceSliceMode.Between;
            if (GUILayout.Button((!_slicePlaneASelected ? "> " : "") + T("slice.planeB"), _buttonStyle)) { _slicePlaneASelected = false; }
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            GUILayout.Label(T("slice.orientation"), _labelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Front", _buttonStyle)) { SetActiveSlicePlaneRotation(new Float3(0f, 0f, 0f)); }
            if (GUILayout.Button("Back", _buttonStyle)) { SetActiveSlicePlaneRotation(new Float3(0f, 180f, 0f)); }
            if (GUILayout.Button("Left", _buttonStyle)) { SetActiveSlicePlaneRotation(new Float3(0f, -90f, 0f)); }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Right", _buttonStyle)) { SetActiveSlicePlaneRotation(new Float3(0f, 90f, 0f)); }
            if (GUILayout.Button("Top", _buttonStyle)) { SetActiveSlicePlaneRotation(new Float3(-90f, 0f, 0f)); }
            if (GUILayout.Button("Bottom", _buttonStyle)) { SetActiveSlicePlaneRotation(new Float3(90f, 0f, 0f)); }
            GUILayout.EndHorizontal();

            GUILayout.Label(T("slice.offset"), _labelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("-", _buttonStyle)) { NudgeActiveSlicePlaneNormal(-SlicePositionStep); }
            if (GUILayout.Button(T("slice.center"), _buttonStyle)) { CenterActiveSlicePlane(); }
            if (GUILayout.Button("+", _buttonStyle)) { NudgeActiveSlicePlaneNormal(SlicePositionStep); }
            GUILayout.EndHorizontal();
            GUILayout.Label(T("slice.sceneHint"), _labelStyle);

            GUILayout.Space(6f);
            if (GUILayout.Button(_sliceAdvancedVisible ? T("button.hideAdvanced") : T("button.showAdvanced"), _buttonStyle))
            {
                _sliceAdvancedVisible = !_sliceAdvancedVisible;
            }
            if (_sliceAdvancedVisible)
            {
                DrawSliceAdvancedControls(selected);
            }

            GUILayout.EndScrollView();

            if (GUILayout.Button(T("button.close"), _buttonStyle))
            {
                _isSliceVisible = false;
            }

            GUILayout.EndVertical();
            GUI.DragWindow();
        }

        private void DrawSinglePlaneControls(string title, bool planeA, ref string px, ref string py, ref string pz, ref string rx, ref string ry, ref string rz)
        {
            GUILayout.Label(title + " Position", _labelStyle);
            DrawVector3Inputs(ref px, ref py, ref pz);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("X-", _buttonStyle)) { NudgePlane(planeA, ref px, ref py, ref pz, ref rx, ref ry, ref rz, -SlicePositionStep, 0f, 0f, 0f, 0f, 0f); }
            if (GUILayout.Button("X+", _buttonStyle)) { NudgePlane(planeA, ref px, ref py, ref pz, ref rx, ref ry, ref rz, SlicePositionStep, 0f, 0f, 0f, 0f, 0f); }
            if (GUILayout.Button("Y-", _buttonStyle)) { NudgePlane(planeA, ref px, ref py, ref pz, ref rx, ref ry, ref rz, 0f, -SlicePositionStep, 0f, 0f, 0f, 0f); }
            if (GUILayout.Button("Y+", _buttonStyle)) { NudgePlane(planeA, ref px, ref py, ref pz, ref rx, ref ry, ref rz, 0f, SlicePositionStep, 0f, 0f, 0f, 0f); }
            if (GUILayout.Button("Z-", _buttonStyle)) { NudgePlane(planeA, ref px, ref py, ref pz, ref rx, ref ry, ref rz, 0f, 0f, -SlicePositionStep, 0f, 0f, 0f); }
            if (GUILayout.Button("Z+", _buttonStyle)) { NudgePlane(planeA, ref px, ref py, ref pz, ref rx, ref ry, ref rz, 0f, 0f, SlicePositionStep, 0f, 0f, 0f); }
            GUILayout.EndHorizontal();

            GUILayout.Label(title + " Rotation", _labelStyle);
            DrawVector3Inputs(ref rx, ref ry, ref rz);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("X-", _buttonStyle)) { NudgePlane(planeA, ref px, ref py, ref pz, ref rx, ref ry, ref rz, 0f, 0f, 0f, -SliceRotationStep, 0f, 0f); }
            if (GUILayout.Button("X+", _buttonStyle)) { NudgePlane(planeA, ref px, ref py, ref pz, ref rx, ref ry, ref rz, 0f, 0f, 0f, SliceRotationStep, 0f, 0f); }
            if (GUILayout.Button("Y-", _buttonStyle)) { NudgePlane(planeA, ref px, ref py, ref pz, ref rx, ref ry, ref rz, 0f, 0f, 0f, 0f, -SliceRotationStep, 0f); }
            if (GUILayout.Button("Y+", _buttonStyle)) { NudgePlane(planeA, ref px, ref py, ref pz, ref rx, ref ry, ref rz, 0f, 0f, 0f, 0f, SliceRotationStep, 0f); }
            if (GUILayout.Button("Z-", _buttonStyle)) { NudgePlane(planeA, ref px, ref py, ref pz, ref rx, ref ry, ref rz, 0f, 0f, 0f, 0f, 0f, -SliceRotationStep); }
            if (GUILayout.Button("Z+", _buttonStyle)) { NudgePlane(planeA, ref px, ref py, ref pz, ref rx, ref ry, ref rz, 0f, 0f, 0f, 0f, 0f, SliceRotationStep); }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Front", _buttonStyle)) { SetPlaneRotation(planeA, ref px, ref py, ref pz, ref rx, ref ry, ref rz, new Float3(0f, 0f, 0f)); }
            if (GUILayout.Button("Back", _buttonStyle)) { SetPlaneRotation(planeA, ref px, ref py, ref pz, ref rx, ref ry, ref rz, new Float3(0f, 180f, 0f)); }
            if (GUILayout.Button("Left", _buttonStyle)) { SetPlaneRotation(planeA, ref px, ref py, ref pz, ref rx, ref ry, ref rz, new Float3(0f, -90f, 0f)); }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Right", _buttonStyle)) { SetPlaneRotation(planeA, ref px, ref py, ref pz, ref rx, ref ry, ref rz, new Float3(0f, 90f, 0f)); }
            if (GUILayout.Button("Top", _buttonStyle)) { SetPlaneRotation(planeA, ref px, ref py, ref pz, ref rx, ref ry, ref rz, new Float3(-90f, 0f, 0f)); }
            if (GUILayout.Button("Bottom", _buttonStyle)) { SetPlaneRotation(planeA, ref px, ref py, ref pz, ref rx, ref ry, ref rz, new Float3(90f, 0f, 0f)); }
            GUILayout.EndHorizontal();

            if (GUILayout.Button(T("slice.applyPlane", title), _buttonStyle))
            {
                ApplyPlane(planeA, px, py, pz, rx, ry, rz);
            }
        }

        private void SetActiveSlicePlaneRotation(Float3 rotation)
        {
            var selected = _controller.GetSelectedModelOrNull();
            if (selected == null) return;
            if (_slicePlaneASelected)
            {
                _controller.SetSelectedSlicePlane1(selected.SlicePlane1Position, rotation);
            }
            else
            {
                _controller.SetSelectedSlicePlane2(selected.SlicePlane2Position, rotation);
            }
            RefreshSliceInputs(selected);
        }

        private void NudgeActiveSlicePlaneNormal(float distance)
        {
            var selected = _controller.GetSelectedModelOrNull();
            if (selected == null) return;
            var position = _slicePlaneASelected ? selected.SlicePlane1Position : selected.SlicePlane2Position;
            var rotation = _slicePlaneASelected ? selected.SlicePlane1RotationEuler : selected.SlicePlane2RotationEuler;
            var normal = Quaternion.Euler(rotation.X, rotation.Y, rotation.Z) * Vector3.right;
            var moved = new Float3(position.X + normal.x * distance, position.Y + normal.y * distance, position.Z + normal.z * distance);
            if (_slicePlaneASelected) _controller.SetSelectedSlicePlane1(moved, rotation);
            else _controller.SetSelectedSlicePlane2(moved, rotation);
            RefreshSliceInputs(selected);
        }

        private void CenterActiveSlicePlane()
        {
            var selected = _controller.GetSelectedModelOrNull();
            if (selected == null) return;
            var rotation = _slicePlaneASelected ? selected.SlicePlane1RotationEuler : selected.SlicePlane2RotationEuler;
            if (_slicePlaneASelected) _controller.SetSelectedSlicePlane1(Float3.Zero, rotation);
            else _controller.SetSelectedSlicePlane2(Float3.Zero, rotation);
            RefreshSliceInputs(selected);
        }

        private void DrawSliceAdvancedControls(ReferenceModel selected)
        {
            GUILayout.Space(4f);
            if (_slicePlaneASelected)
            {
                DrawSinglePlaneControls(T("slice.planeAName"), true, ref _sliceApx, ref _sliceApy, ref _sliceApz, ref _sliceArx, ref _sliceAry, ref _sliceArz);
            }
            else
            {
                DrawSinglePlaneControls(T("slice.planeBName"), false, ref _sliceBpx, ref _sliceBpy, ref _sliceBpz, ref _sliceBrx, ref _sliceBry, ref _sliceBrz);
            }

            GUILayout.Label(T("slice.cutEdge"), _labelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(T("button.colorPicker"), _buttonStyle)) _sliceColorPickerVisible = !_sliceColorPickerVisible;
            if (GUILayout.Button(T("color.orange"), _buttonStyle)) ApplyPresetSliceLineColor("#FF6B14");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            _sliceLineColorHexInput = DrawLargeTextField(_sliceLineColorHexInput ?? "#FF6B14");
            if (GUILayout.Button(T("button.applyColor"), _buttonStyle)) ApplySelectedSliceLineColorFromHex();
            GUILayout.EndHorizontal();
            if (_sliceColorPickerVisible) DrawColorWheel(true);
            GUILayout.Label(T("slice.lineWidthWorld"), _labelStyle);
            GUILayout.BeginHorizontal();
            _sliceLineWidthInput = DrawLargeTextField(_sliceLineWidthInput ?? "0.02");
            if (GUILayout.Button(T("slice.applyWidth"), _buttonStyle)) TryApplySelectedSliceLineWidthFromInput(true);
            GUILayout.EndHorizontal();
        }

        private void RefreshSliceInputs(ReferenceModel selected)
        {
            if (selected == null) return;
            _sliceApx = selected.SlicePlane1Position.X.ToString("0.###", CultureInfo.InvariantCulture);
            _sliceApy = selected.SlicePlane1Position.Y.ToString("0.###", CultureInfo.InvariantCulture);
            _sliceApz = selected.SlicePlane1Position.Z.ToString("0.###", CultureInfo.InvariantCulture);
            _sliceArx = selected.SlicePlane1RotationEuler.X.ToString("0.###", CultureInfo.InvariantCulture);
            _sliceAry = selected.SlicePlane1RotationEuler.Y.ToString("0.###", CultureInfo.InvariantCulture);
            _sliceArz = selected.SlicePlane1RotationEuler.Z.ToString("0.###", CultureInfo.InvariantCulture);
            _sliceBpx = selected.SlicePlane2Position.X.ToString("0.###", CultureInfo.InvariantCulture);
            _sliceBpy = selected.SlicePlane2Position.Y.ToString("0.###", CultureInfo.InvariantCulture);
            _sliceBpz = selected.SlicePlane2Position.Z.ToString("0.###", CultureInfo.InvariantCulture);
            _sliceBrx = selected.SlicePlane2RotationEuler.X.ToString("0.###", CultureInfo.InvariantCulture);
            _sliceBry = selected.SlicePlane2RotationEuler.Y.ToString("0.###", CultureInfo.InvariantCulture);
            _sliceBrz = selected.SlicePlane2RotationEuler.Z.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private void ApplyHalfCutPreset(string preset)
        {
            var selected = _controller.GetSelectedModelOrNull();
            if (selected == null)
            {
                return;
            }

            var center = GetMeshCenterLocal(selected.Mesh);
            Float3 rotation;
            switch (preset)
            {
                case "Front":
                    rotation = new Float3(0f, -90f, 0f);
                    break;
                case "Back":
                    rotation = new Float3(0f, 90f, 0f);
                    break;
                case "Left":
                    rotation = new Float3(0f, 180f, 0f);
                    break;
                case "Right":
                    rotation = new Float3(0f, 0f, 0f);
                    break;
                case "Up":
                    rotation = new Float3(0f, 0f, -90f);
                    break;
                case "Down":
                    rotation = new Float3(0f, 0f, 90f);
                    break;
                default:
                    rotation = new Float3(0f, 0f, 0f);
                    break;
            }

            _controller.SetSelectedSliceMode(ReferenceSliceMode.OneSide);
            _controller.SetSelectedSliceSide(ReferenceSliceSide.Positive);
            _controller.SetSelectedSlicePlane1(center, rotation);

            _sliceApx = center.X.ToString("0.###", CultureInfo.InvariantCulture);
            _sliceApy = center.Y.ToString("0.###", CultureInfo.InvariantCulture);
            _sliceApz = center.Z.ToString("0.###", CultureInfo.InvariantCulture);
            _sliceArx = rotation.X.ToString("0.###", CultureInfo.InvariantCulture);
            _sliceAry = rotation.Y.ToString("0.###", CultureInfo.InvariantCulture);
            _sliceArz = rotation.Z.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static Float3 GetMeshCenterLocal(ReferenceMeshData mesh)
        {
            if (mesh == null || mesh.Vertices == null || mesh.Vertices.Length == 0)
            {
                return Float3.Zero;
            }

            var minX = mesh.Vertices[0].X;
            var minY = mesh.Vertices[0].Y;
            var minZ = mesh.Vertices[0].Z;
            var maxX = minX;
            var maxY = minY;
            var maxZ = minZ;

            for (var i = 1; i < mesh.Vertices.Length; i++)
            {
                var v = mesh.Vertices[i];
                if (v.X < minX) minX = v.X;
                if (v.Y < minY) minY = v.Y;
                if (v.Z < minZ) minZ = v.Z;
                if (v.X > maxX) maxX = v.X;
                if (v.Y > maxY) maxY = v.Y;
                if (v.Z > maxZ) maxZ = v.Z;
            }

            return new Float3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, (minZ + maxZ) * 0.5f);
        }

        private void EnsureSelectedInputs(ReferenceModel selected)
        {
            if (selected == null)
            {
                _selectedForInputs = null;
                return;
            }

            if (_selectedForInputs.HasValue && _selectedForInputs.Value == selected.Id)
            {
                return;
            }

            _selectedForInputs = selected.Id;
            _opacityInput = selected.Opacity.ToString("0.00", CultureInfo.InvariantCulture);
            _scaleInput = selected.Transform.Scale.X.ToString("0.######", CultureInfo.InvariantCulture);
            _colorHexInput = ToHexColor(selected.TintColor);

            _sliceApx = selected.SlicePlane1Position.X.ToString("0.###", CultureInfo.InvariantCulture);
            _sliceApy = selected.SlicePlane1Position.Y.ToString("0.###", CultureInfo.InvariantCulture);
            _sliceApz = selected.SlicePlane1Position.Z.ToString("0.###", CultureInfo.InvariantCulture);
            _sliceArx = selected.SlicePlane1RotationEuler.X.ToString("0.###", CultureInfo.InvariantCulture);
            _sliceAry = selected.SlicePlane1RotationEuler.Y.ToString("0.###", CultureInfo.InvariantCulture);
            _sliceArz = selected.SlicePlane1RotationEuler.Z.ToString("0.###", CultureInfo.InvariantCulture);

            _sliceBpx = selected.SlicePlane2Position.X.ToString("0.###", CultureInfo.InvariantCulture);
            _sliceBpy = selected.SlicePlane2Position.Y.ToString("0.###", CultureInfo.InvariantCulture);
            _sliceBpz = selected.SlicePlane2Position.Z.ToString("0.###", CultureInfo.InvariantCulture);
            _sliceBrx = selected.SlicePlane2RotationEuler.X.ToString("0.###", CultureInfo.InvariantCulture);
            _sliceBry = selected.SlicePlane2RotationEuler.Y.ToString("0.###", CultureInfo.InvariantCulture);
            _sliceBrz = selected.SlicePlane2RotationEuler.Z.ToString("0.###", CultureInfo.InvariantCulture);

            _sliceLineColorHexInput = ToHexColor(selected.SliceOutlineColor);
            _sliceLineWidthInput = selected.SliceOutlineWidth.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private void ApplyPresetSliceLineColor(string hex)
        {
            _sliceLineColorHexInput = hex;
            TryApplySelectedSliceLineColorFromHex(true);
        }

        private void ApplySelectedSliceLineColorFromHex()
        {
            TryApplySelectedSliceLineColorFromHex(true);
        }

        private void TryApplySelectedSliceLineColorFromHex(bool showInvalidStatus)
        {
            Float4 color;
            if (!TryParseHexColor(_sliceLineColorHexInput, out color))
            {
                if (showInvalidStatus)
                {
                    _state.SetStatus(T("status.invalidColor"));
                }
                return;
            }

            _controller.SetSelectedSliceOutlineColor(color);
            _sliceLineColorHexInput = ToHexColor(color);
        }

        private void TryApplySelectedSliceLineWidthFromInput(bool showInvalidStatus)
        {
            float width;
            if (!float.TryParse(_sliceLineWidthInput, NumberStyles.Float, CultureInfo.InvariantCulture, out width) || width < 0f)
            {
                if (showInvalidStatus)
                {
                    _state.SetStatus("Invalid line width.");
                }
                return;
            }

            _controller.SetSelectedSliceOutlineWidth(width);
        }

        private void ApplyPresetColor(string hex)
        {
            _colorHexInput = hex;
            TryApplySelectedColorFromHex(true);
        }

        private void DrawColorWheel(bool sliceOutline)
        {
            const float size = 150f;
            EnsureColorWheelTexture();
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            var rect = GUILayoutUtility.GetRect(size, size, GUILayout.Width(size), GUILayout.Height(size));
            GUI.DrawTexture(rect, _colorWheelTexture, ScaleMode.StretchToFill, true);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            var current = Event.current;
            if (current.type != EventType.MouseDown || current.button != 0 || !rect.Contains(current.mousePosition)) return;
            var normalized = new Vector2(
                (current.mousePosition.x - rect.center.x) / (size * 0.5f),
                (rect.center.y - current.mousePosition.y) / (size * 0.5f));
            var saturation = normalized.magnitude;
            if (saturation > 1f) return;
            var hue = Mathf.Repeat(Mathf.Atan2(normalized.y, normalized.x) / (Mathf.PI * 2f), 1f);
            var picked = Color.HSVToRGB(hue, saturation, 1f);
            var value = new Float4(picked.r, picked.g, picked.b, 1f);
            if (sliceOutline)
            {
                _controller.SetSelectedSliceOutlineColor(value);
                _sliceLineColorHexInput = ColorUtility.ToHtmlStringRGB(picked).Insert(0, "#");
            }
            else
            {
                _controller.SetSelectedTintColor(value);
                _colorHexInput = ColorUtility.ToHtmlStringRGB(picked).Insert(0, "#");
            }
            current.Use();
        }

        private void EnsureColorWheelTexture()
        {
            if (_colorWheelTexture != null) return;
            const int size = 128;
            _colorWheelTexture = new Texture2D(size, size, TextureFormat.ARGB32, false);
            _colorWheelTexture.name = "Stencil-ColorWheel";
            _colorWheelTexture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color[size * size];
            var center = (size - 1) * 0.5f;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var nx = (x - center) / center;
                    var ny = (y - center) / center;
                    var saturation = Mathf.Sqrt(nx * nx + ny * ny);
                    pixels[y * size + x] = saturation <= 1f
                        ? Color.HSVToRGB(Mathf.Repeat(Mathf.Atan2(ny, nx) / (Mathf.PI * 2f), 1f), saturation, 1f)
                        : Color.clear;
                }
            }
            _colorWheelTexture.SetPixels(pixels);
            _colorWheelTexture.Apply(false, true);
        }

        private void ApplySelectedColorFromHex()
        {
            TryApplySelectedColorFromHex(true);
        }

        private void TryApplySelectedColorFromHex(bool showInvalidStatus)
        {
            Float4 color;
            if (!TryParseHexColor(_colorHexInput, out color))
            {
                if (showInvalidStatus)
                {
                    _state.SetStatus(T("status.invalidColor"));
                }
                return;
            }

            _controller.SetSelectedTintColor(color);
            _colorHexInput = ToHexColor(color);
        }

        private static bool TryParseHexColor(string hex, out Float4 color)
        {
            color = Float4.White;
            if (string.IsNullOrWhiteSpace(hex))
            {
                return false;
            }

            var text = hex.Trim();
            if (text.StartsWith("#"))
            {
                text = text.Substring(1);
            }

            if (text.Length != 6 && text.Length != 8)
            {
                return false;
            }

            int value;
            if (!int.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value))
            {
                return false;
            }

            if (text.Length == 6)
            {
                var r = ((value >> 16) & 0xFF) / 255f;
                var g = ((value >> 8) & 0xFF) / 255f;
                var b = (value & 0xFF) / 255f;
                color = new Float4(r, g, b, 1f);
                return true;
            }

            var rr = ((value >> 24) & 0xFF) / 255f;
            var gg = ((value >> 16) & 0xFF) / 255f;
            var bb = ((value >> 8) & 0xFF) / 255f;
            var aa = (value & 0xFF) / 255f;
            color = new Float4(rr, gg, bb, aa);
            return true;
        }

        private static string ToHexColor(Float4 color)
        {
            var r = Mathf.Clamp(Mathf.RoundToInt(color.X * 255f), 0, 255);
            var g = Mathf.Clamp(Mathf.RoundToInt(color.Y * 255f), 0, 255);
            var b = Mathf.Clamp(Mathf.RoundToInt(color.Z * 255f), 0, 255);
            var a = Mathf.Clamp(Mathf.RoundToInt(color.W * 255f), 0, 255);
            if (a >= 255)
            {
                return string.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}", r, g, b);
            }

            return string.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}{3:X2}", r, g, b, a);
        }

        private static float ParseFloatOrDefault(string text, float fallback)
        {
            float parsed;
            if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
            {
                return parsed;
            }

            return fallback;
        }

        private void DrawNumberAdjustRow(ref string valueText, float step, float min, float max, Action<float> applyValue, string format)
        {
            GUILayout.BeginHorizontal();

            if (GUILayout.Button("-", _buttonStyle))
            {
                var current = ParseFloatOrDefault(valueText, min);
                var next = Mathf.Clamp(current - step, min, max);
                valueText = next.ToString(format, CultureInfo.InvariantCulture);
                applyValue(next);
            }

            valueText = DrawLargeTextField(valueText);

            if (GUILayout.Button("+", _buttonStyle))
            {
                var current = ParseFloatOrDefault(valueText, min);
                var next = Mathf.Clamp(current + step, min, max);
                valueText = next.ToString(format, CultureInfo.InvariantCulture);
                applyValue(next);
            }

            if (GUILayout.Button("Apply", _buttonStyle))
            {
                var parsed = ParseFloatOrDefault(valueText, min);
                var clamped = Mathf.Clamp(parsed, min, max);
                valueText = clamped.ToString(format, CultureInfo.InvariantCulture);
                applyValue(clamped);
            }

            GUILayout.EndHorizontal();
        }

        private void DrawTransformNudgeButtons(bool move)
        {
            float step;
            if (move)
            {
                step = ParseFloatOrDefault(_moveStepInput, 0.25f);
                step = Mathf.Max(0.001f, step);
            }
            else
            {
                step = ParseFloatOrDefault(_rotateStepInput, 15f);
                step = Mathf.Max(0.001f, step);
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("X-", _buttonStyle)) { NudgeSelected(move, -step, 0f, 0f); }
            if (GUILayout.Button("X+", _buttonStyle)) { NudgeSelected(move, step, 0f, 0f); }
            if (GUILayout.Button("Y-", _buttonStyle)) { NudgeSelected(move, 0f, -step, 0f); }
            if (GUILayout.Button("Y+", _buttonStyle)) { NudgeSelected(move, 0f, step, 0f); }
            if (GUILayout.Button("Z-", _buttonStyle)) { NudgeSelected(move, 0f, 0f, -step); }
            if (GUILayout.Button("Z+", _buttonStyle)) { NudgeSelected(move, 0f, 0f, step); }
            GUILayout.EndHorizontal();
        }

        private void NudgeSelected(bool move, float x, float y, float z)
        {
            var selected = _controller.GetSelectedModelOrNull();
            if (selected == null)
            {
                return;
            }

            if (move)
            {
                var p = selected.Transform.Position;
                _controller.MoveSelected(new Float3(p.X + x, p.Y + y, p.Z + z));
            }
            else
            {
                var r = selected.Transform.RotationEuler;
                _controller.RotateSelected(new Float3(r.X + x, r.Y + y, r.Z + z));
            }
        }

        private void SetSelectedRotationAbsolute(Float3 euler)
        {
            if (_controller.GetSelectedModelOrNull() == null)
            {
                return;
            }

            _controller.RotateSelected(euler);
        }

        private void SetUiScale(float scale, bool saveSettings = true)
        {
            _uiScale = Mathf.Clamp(scale, 0.5f, 2f);
            _uiScaleInput = _uiScale.ToString("0.00", CultureInfo.InvariantCulture);
            _stylesDirty = true;
            if (saveSettings)
            {
                SaveEditorSettings();
            }
        }

        private void SetModelBrightness(float brightness, bool saveSettings = true)
        {
            _modelBrightness = Mathf.Clamp(brightness, 0.25f, 3f);
            if (_runtime != null)
            {
                _runtime.SetModelBrightness(_modelBrightness);
            }
            if (saveSettings)
            {
                SaveEditorSettings();
            }
        }

        private void ResetEditorSettings()
        {
            _hotkeyRecordingTarget = HotkeyBindingTarget.None;
            _togglePanelKey = KeyCode.F5;
            _toggleGizmoKey = KeyCode.F6;
            _increaseOpacityKey = KeyCode.RightBracket;
            _decreaseOpacityKey = KeyCode.LeftBracket;
            _toggleDisplayModeKey = KeyCode.F7;
            _isGizmoVisible = true;

            if (_runtime != null)
            {
                _runtime.SetGizmoVisible(true);
                _runtime.SetWindingFlipped(false);
            }

            SetUiScale(0.7f, false);
            SetModelBrightness(1f, false);
            SaveEditorSettings();
            _state.SetStatus("Settings restored to defaults.");
        }

        private void NudgePlane(bool planeA, ref string px, ref string py, ref string pz, ref string rx, ref string ry, ref string rz, float dx, float dy, float dz, float drx, float dry, float drz)
        {
            var p = ParseVector3(px, py, pz);
            var r = ParseVector3(rx, ry, rz);
            p = new Float3(p.X + dx, p.Y + dy, p.Z + dz);
            r = new Float3(r.X + drx, r.Y + dry, r.Z + drz);

            px = p.X.ToString("0.###", CultureInfo.InvariantCulture);
            py = p.Y.ToString("0.###", CultureInfo.InvariantCulture);
            pz = p.Z.ToString("0.###", CultureInfo.InvariantCulture);
            rx = r.X.ToString("0.###", CultureInfo.InvariantCulture);
            ry = r.Y.ToString("0.###", CultureInfo.InvariantCulture);
            rz = r.Z.ToString("0.###", CultureInfo.InvariantCulture);

            ApplyPlane(planeA, px, py, pz, rx, ry, rz);
        }

        private void ApplyPlane(bool planeA, string px, string py, string pz, string rx, string ry, string rz)
        {
            var p = ParseVector3(px, py, pz);
            var r = ParseVector3(rx, ry, rz);
            if (planeA)
            {
                _controller.SetSelectedSlicePlane1(p, r);
            }
            else
            {
                _controller.SetSelectedSlicePlane2(p, r);
            }
        }

        private void DrawVector3Inputs(ref string x, ref string y, ref string z)
        {
            GUILayout.BeginHorizontal();
            x = DrawLargeTextField(x);
            y = DrawLargeTextField(y);
            z = DrawLargeTextField(z);
            GUILayout.EndHorizontal();
        }

        private static Float3 ParseVector3(string x, string y, string z)
        {
            return new Float3(
                ParseFloatOrDefault(x, 0f),
                ParseFloatOrDefault(y, 0f),
                ParseFloatOrDefault(z, 0f));
        }

        private void SetPlaneRotation(bool planeA, ref string px, ref string py, ref string pz, ref string rx, ref string ry, ref string rz, Float3 euler)
        {
            rx = euler.X.ToString("0.###", CultureInfo.InvariantCulture);
            ry = euler.Y.ToString("0.###", CultureInfo.InvariantCulture);
            rz = euler.Z.ToString("0.###", CultureInfo.InvariantCulture);
            ApplyPlane(planeA, px, py, pz, rx, ry, rz);
        }

        private string DrawLargeTextField(string value)
        {
            return GUILayout.TextField(value ?? string.Empty, _textFieldStyle, GUILayout.Height(_buttonStyle.fixedHeight));
        }

        private static string GetDisplayVersion()
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            if (v == null)
            {
                return "0.0.0";
            }

            return string.Format(CultureInfo.InvariantCulture, "{0}.{1}.{2}", v.Major, v.Minor, v.Build < 0 ? 0 : v.Build);
        }

        private void EnsureStyles()
        {
            if (_windowStyle != null && !_stylesDirty)
            {
                return;
            }

            _stylesDirty = false;
            var baseFontSize = Math.Max(12, GUI.skin.label.fontSize);
            var scaledFontSize = Math.Max(10, (int)(baseFontSize * 2 * _uiScale));
            var scaledButtonHeight = Math.Max(20f, 42f * _uiScale);

            _labelStyle = new GUIStyle(GUI.skin.label);
            _labelStyle.fontSize = scaledFontSize;

            // Keep the existing IMGUI contents, but use KSP's own window chrome
            // for the outer panel frame and title bar.
            var kspWindowStyle = HighLogic.Skin != null
                ? HighLogic.Skin.window
                : GUI.skin.window;
            _windowStyle = new GUIStyle(kspWindowStyle);
            _windowStyle.fontSize = scaledFontSize;

            _buttonStyle = new GUIStyle(GUI.skin.button);
            _buttonStyle.fontSize = scaledFontSize;
            _buttonStyle.fixedHeight = scaledButtonHeight;

            _textFieldStyle = new GUIStyle(GUI.skin.textField);
            _textFieldStyle.fontSize = scaledFontSize;
            _textFieldStyle.fixedHeight = scaledButtonHeight;
        }

        private void RefreshPickerFiles()
        {
            var folder = ModAssets.GetModelScanFolderPath();
            Directory.CreateDirectory(folder);

            var files = new List<string>();
            var pendingFolders = new Stack<string>();
            pendingFolders.Push(folder);
            while (pendingFolders.Count > 0)
            {
                var currentFolder = pendingFolders.Pop();
                try
                {
                    var found = Directory.GetFiles(currentFolder, "*", SearchOption.TopDirectoryOnly);
                    for (var i = 0; i < found.Length; i++)
                    {
                        var extension = Path.GetExtension(found[i]);
                        if (string.Equals(extension, ".stl", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(extension, ".obj", StringComparison.OrdinalIgnoreCase))
                        {
                            files.Add(found[i]);
                        }
                    }

                    var childFolders = Directory.GetDirectories(currentFolder, "*", SearchOption.TopDirectoryOnly);
                    for (var i = 0; i < childFolders.Length; i++)
                    {
                        var attributes = File.GetAttributes(childFolders[i]);
                        if ((attributes & FileAttributes.ReparsePoint) == 0)
                        {
                            pendingFolders.Push(childFolders[i]);
                        }
                    }
                }
                catch (Exception ex)
                {
                    DebugLog.WriteWarning(
                        "Skipping model folder during recursive scan: " +
                        currentFolder + ". " + ex.Message);
                }
            }

            files.Sort(StringComparer.OrdinalIgnoreCase);
            _pickerFiles = files.ToArray();
            if (_pickerFiles.Length == 0)
            {
                _state.SetStatus(T("status.noFilesFound", folder));
            }
            else
            {
                _state.SetStatus(T("status.filesFound", _pickerFiles.Length.ToString(CultureInfo.InvariantCulture)));
            }
        }

        private static string GetPickerDisplayPath(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                return string.Empty;
            }

            var folder = Path.GetFullPath(ModAssets.GetModelScanFolderPath())
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var fullPath = Path.GetFullPath(filePath);
            var prefix = folder + Path.DirectorySeparatorChar;
            return fullPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                ? fullPath.Substring(prefix.Length)
                : Path.GetFileName(fullPath);
        }

        private void UpdateEditorInputLock()
        {
            var shouldLock = _runtime != null && _runtime.ShouldLockEditorInput;
            if (_state.IsVisible && Event.current != null)
            {
                var point = Event.current.mousePosition;
                shouldLock = _windowRect.Contains(point) ||
                             (_isPickerVisible && _pickerRect.Contains(point)) ||
                             (_isSliceVisible && _sliceRect.Contains(point)) ||
                             (_isSettingsVisible && _settingsRect.Contains(point)) ||
                             GUIUtility.hotControl != 0 ||
                             shouldLock;
            }

            if (shouldLock)
            {
                ApplyPanelInputLock();
            }
            else
            {
                RemovePanelInputLock();
            }
        }

        private void DrawHotkeyRecordRow(string label, KeyCode currentValue, HotkeyBindingTarget target, float buttonWidth)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _labelStyle);
            if (_hotkeyRecordingTarget == target)
            {
                if (GUILayout.Button("Press a key...", _buttonStyle, GUILayout.Width(buttonWidth)))
                {
                    _hotkeyRecordingTarget = HotkeyBindingTarget.None;
                }
            }
            else
            {
                if (GUILayout.Button(currentValue.ToString(), _buttonStyle, GUILayout.Width(buttonWidth)))
                {
                    _hotkeyRecordingTarget = target;
                }
            }
            GUILayout.EndHorizontal();
        }

        private void ProcessHotkeyRecording()
        {
            if (_hotkeyRecordingTarget == HotkeyBindingTarget.None || Event.current == null)
            {
                return;
            }

            if (Event.current.type != EventType.KeyDown)
            {
                return;
            }

            if (Event.current.keyCode == KeyCode.Escape)
            {
                _hotkeyRecordingTarget = HotkeyBindingTarget.None;
                Event.current.Use();
                return;
            }

            if (Event.current.keyCode == KeyCode.None)
            {
                return;
            }

            ApplyRecordedHotkey(Event.current.keyCode);
            _hotkeyRecordingTarget = HotkeyBindingTarget.None;
            Event.current.Use();
        }

        private void ApplyRecordedHotkey(KeyCode keyCode)
        {
            if (keyCode == KeyCode.None)
            {
                return;
            }

            if (_hotkeyRecordingTarget == HotkeyBindingTarget.TogglePanel)
            {
                _togglePanelKey = keyCode;
                SaveEditorSettings();
                return;
            }

            if (_hotkeyRecordingTarget == HotkeyBindingTarget.ToggleGizmo)
            {
                _toggleGizmoKey = keyCode;
                SaveEditorSettings();
                return;
            }

            if (_hotkeyRecordingTarget == HotkeyBindingTarget.IncreaseOpacity)
            {
                _increaseOpacityKey = keyCode;
                SaveEditorSettings();
                return;
            }

            if (_hotkeyRecordingTarget == HotkeyBindingTarget.DecreaseOpacity)
            {
                _decreaseOpacityKey = keyCode;
                SaveEditorSettings();
                return;
            }

            if (_hotkeyRecordingTarget == HotkeyBindingTarget.ToggleDisplayMode)
            {
                _toggleDisplayModeKey = keyCode;
                SaveEditorSettings();
            }
        }

        private static bool TryParseKeyCode(string input, out KeyCode keyCode)
        {
            keyCode = KeyCode.None;
            if (string.IsNullOrWhiteSpace(input))
            {
                return false;
            }

            return Enum.TryParse(input.Trim(), true, out keyCode) && keyCode != KeyCode.None;
        }

        private void SetAppButtonState(bool on)
        {
            if (_appButton == null)
            {
                return;
            }

            try
            {
                var method = _appButton.GetType().GetMethod(on ? "SetTrue" : "SetFalse", new[] { typeof(bool) });
                if (method != null)
                {
                    // The argument controls whether ApplicationLauncher invokes the
                    // button callback. Invoking it here would recurse through
                    // ShowMainPanel/HideMainPanel while merely syncing visual state.
                    method.Invoke(_appButton, new object[] { false });
                }
            }
            catch (Exception ex)
            {
                DebugLog.WriteWarning("Could not sync launcher button state. " + ex.Message);
            }
        }

        private string GetEditorSettingsPath()
        {
            return Path.Combine(ModAssets.GetPluginDataFolderPath(), EditorSettingsFileName);
        }

        private void LoadEditorSettings()
        {
            try
            {
                var migratedOpacityShortcuts = false;
                var path = GetEditorSettingsPath();
                if (!File.Exists(path))
                {
                    return;
                }

                var root = ConfigNode.Load(path);
                if (root == null)
                {
                    return;
                }

                var panelKey = root.GetValue("togglePanelKey");
                var gizmoKey = root.GetValue("toggleGizmoKey");
                var increaseOpacityKey = root.GetValue("increaseOpacityKey");
                var decreaseOpacityKey = root.GetValue("decreaseOpacityKey");
                var toggleDisplayModeKey = root.GetValue("toggleDisplayModeKey");
                var gizmoVisible = root.GetValue("gizmoVisible");
                var windingFlipped = root.GetValue("windingFlipped");
                var uiScale = root.GetValue("uiScale");
                var modelBrightness = root.GetValue("modelBrightness");

                if (!string.IsNullOrWhiteSpace(panelKey) && TryParseKeyCode(panelKey, out var panelKeyCode))
                {
                    _togglePanelKey = panelKeyCode;
                }

                if (!string.IsNullOrWhiteSpace(gizmoKey) && TryParseKeyCode(gizmoKey, out var gizmoKeyCode))
                {
                    _toggleGizmoKey = gizmoKeyCode;
                }

                if (!string.IsNullOrWhiteSpace(increaseOpacityKey) && TryParseKeyCode(increaseOpacityKey, out var increaseKeyCode))
                {
                    _increaseOpacityKey = increaseKeyCode == KeyCode.PageUp ? KeyCode.RightBracket : increaseKeyCode;
                    migratedOpacityShortcuts |= increaseKeyCode == KeyCode.PageUp;
                }

                if (!string.IsNullOrWhiteSpace(decreaseOpacityKey) && TryParseKeyCode(decreaseOpacityKey, out var decreaseKeyCode))
                {
                    _decreaseOpacityKey = decreaseKeyCode == KeyCode.PageDown ? KeyCode.LeftBracket : decreaseKeyCode;
                    migratedOpacityShortcuts |= decreaseKeyCode == KeyCode.PageDown;
                }

                if (!string.IsNullOrWhiteSpace(toggleDisplayModeKey) && TryParseKeyCode(toggleDisplayModeKey, out var displayModeKeyCode))
                {
                    _toggleDisplayModeKey = displayModeKeyCode;
                }

                bool visible;
                if (bool.TryParse(gizmoVisible, out visible))
                {
                    _isGizmoVisible = visible;
                }

                bool flipped;
                if (bool.TryParse(windingFlipped, out flipped) && _runtime != null)
                {
                    _runtime.SetWindingFlipped(flipped);
                }

                float savedScale;
                if (float.TryParse(uiScale, NumberStyles.Float, CultureInfo.InvariantCulture, out savedScale))
                {
                    SetUiScale(savedScale, false);
                }

                float savedBrightness;
                if (float.TryParse(modelBrightness, NumberStyles.Float, CultureInfo.InvariantCulture, out savedBrightness))
                {
                    SetModelBrightness(savedBrightness, false);
                }

                if (migratedOpacityShortcuts)
                {
                    SaveEditorSettings();
                }
            }
            catch (Exception ex)
            {
                DebugLog.WriteWarning("Could not load editor settings. " + ex.Message);
            }
        }

        private void SaveEditorSettings()
        {
            try
            {
                var folder = Path.GetDirectoryName(GetEditorSettingsPath());
                if (!Directory.Exists(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                var root = new ConfigNode("STENCIL_EDITOR_SETTINGS");
                root.AddValue("togglePanelKey", _togglePanelKey.ToString());
                root.AddValue("toggleGizmoKey", _toggleGizmoKey.ToString());
                root.AddValue("increaseOpacityKey", _increaseOpacityKey.ToString());
                root.AddValue("decreaseOpacityKey", _decreaseOpacityKey.ToString());
                root.AddValue("toggleDisplayModeKey", _toggleDisplayModeKey.ToString());
                root.AddValue("gizmoVisible", _isGizmoVisible.ToString());
                root.AddValue("windingFlipped", (_runtime != null && _runtime.WindingFlipped).ToString());
                root.AddValue("uiScale", _uiScale.ToString("0.00", CultureInfo.InvariantCulture));
                root.AddValue("modelBrightness", _modelBrightness.ToString("0.00", CultureInfo.InvariantCulture));
                root.Save(GetEditorSettingsPath());
            }
            catch (Exception ex)
            {
                DebugLog.WriteWarning("Could not save editor settings. " + ex.Message);
            }
        }

        private static void EnsureInputLockReflectionCached()
        {
            if (_inputLockReflectionCached)
            {
                return;
            }

            _inputLockReflectionCached = true;

            _controlTypesType = Type.GetType("ControlTypes, Assembly-CSharp");
            _inputLockType = Type.GetType("InputLockManager, Assembly-CSharp");

            if (_controlTypesType == null || _inputLockType == null)
            {
                return;
            }

            long mask = 0;
            mask |= TryGetControlTypesValue(_controlTypesType, "EDITOR_LOCK");
            mask |= TryGetControlTypesValue(_controlTypesType, "EDITOR_ICON_HOVER");
            mask |= TryGetControlTypesValue(_controlTypesType, "EDITOR_PAD_PICK_PLACE");
            mask |= TryGetControlTypesValue(_controlTypesType, "EDITOR_PAD_PICK_COPY");
            mask |= TryGetControlTypesValue(_controlTypesType, "EDITOR_GIZMO_TOOLS");
            mask |= TryGetControlTypesValue(_controlTypesType, "CAMERACONTROLS");
            mask |= TryGetControlTypesValue(_controlTypesType, "ALL_SHIP_CONTROLS");
            mask |= TryGetControlTypesValue(_controlTypesType, "KEYBOARDINPUT");

            if (mask == 0)
            {
                mask = TryGetControlTypesValue(_controlTypesType, "ALLBUTCAMERAS");
            }

            _cachedControlTypesMask = mask;
            _setControlLockMethod = _inputLockType.GetMethod("SetControlLock", new[] { _controlTypesType, typeof(string) });
            _removeControlLockMethod = _inputLockType.GetMethod("RemoveControlLock", new[] { typeof(string) });
        }

        private void ApplyPanelInputLock()
        {
            if (_inputLocked)
            {
                return;
            }

            try
            {
                EnsureInputLockReflectionCached();

                if (_controlTypesType == null || _inputLockType == null || _cachedControlTypesMask == 0 || _setControlLockMethod == null)
                {
                    return;
                }

                var flags = Enum.ToObject(_controlTypesType, _cachedControlTypesMask);
                _setControlLockMethod.Invoke(null, new[] { flags, (object)InputLockId });
                _inputLocked = true;
            }
            catch (Exception ex)
            {
                DebugLog.WriteWarning("Failed to apply editor input lock. " + ex.Message);
            }
        }

        private void RemovePanelInputLock()
        {
            if (!_inputLocked)
            {
                return;
            }

            try
            {
                EnsureInputLockReflectionCached();

                if (_removeControlLockMethod != null)
                {
                    _removeControlLockMethod.Invoke(null, new object[] { InputLockId });
                }
            }
            catch (Exception ex)
            {
                DebugLog.WriteWarning("Failed to remove editor input lock. " + ex.Message);
            }
            finally
            {
                _inputLocked = false;
            }
        }

        private static long TryGetControlTypesValue(Type enumType, string name)
        {
            try
            {
                if (!Enum.IsDefined(enumType, name))
                {
                    return 0;
                }

                var value = Enum.Parse(enumType, name);
                return Convert.ToInt64(value, CultureInfo.InvariantCulture);
            }
            catch (Exception ex)
            {
                DebugLog.WriteWarning("ControlTypes reflection lookup failed for '" + name + "'. " + ex.Message);
                return 0;
            }
        }
    }

    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public sealed class StencilFlightAddon : MonoBehaviour
    {
        private void Awake()
        {
            gameObject.AddComponent<StencilEditorAddon>();
            Destroy(this);
        }
    }
}
