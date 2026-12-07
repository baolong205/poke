using PokeMaster.CameraSystem;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.SceneManagement;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace PokeMaster.Player
{
    /// <summary>
    /// Controls protagonist movement on city/field maps using camera-relative directional axes.
    /// Supports PC keyboard (WASD/Arrows), PC click-to-move, and Android virtual joystick / tap-to-move
    /// via Unity's New Input System exclusively.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMapController : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float moveSpeed = 6.5f;
        [SerializeField] private float rotationSpeed = 12f;
        [SerializeField] private float gravity = -22f;
        [SerializeField] private float clickStopDistance = 0.25f;

        [Header("References")]
        [SerializeField] private OriginalGameCamera gameCamera;
        [SerializeField] private Animator animator;
        [SerializeField] private LayerMask groundLayerMask = Physics.DefaultRaycastLayers;

        private static readonly int SpeedParamHash = Animator.StringToHash("Speed");

        private CharacterController _controller;
        private Vector3 _spawnPosition;
        private float _verticalVelocity;
        private Vector2 _joystickInput;
        private bool _hasClickTarget;
        private Vector3 _clickTarget;
        private float _clickStuckTimer;
        private bool _hasSpeedParam;
        private bool _pointerDownOverUI;

        // Overworld 3D Mount state
        private float _baseMoveSpeed;
        private GameObject _walkingVisualRoot;
        private GameObject _mapMountGroup;
        private Transform _mapMountTransform;
        private Transform _mapMountSaddle;
        private Transform _mapRiderTransform;
        private Animator _mapMountAnim;
        private Animator _mapRiderAnim;
        private bool _isMounted;
        private bool _wasMountMoving;
        private float _mountYawOffset;
        private Vector3 _mapRiderSeatOffset;
        private string _mountIdleClip = "Idle";
        private string _mountRunClip = "Run";
        private string _riderIdleClip = "Idle_ZuoQiShanYang";
        private string _riderRunClip = "Run_ZuoQiShanYang";

        public struct PersistedMountState
        {
            public bool isMounted;
            public string mountModelId;
            public string mountIdleClip;
            public string mountRunClip;
            public string riderIdleClip;
            public string riderRunClip;
            public float yawOffset;
            public Vector3 posedSpan;
            public float posedMinY;
            public int speedPct;
            public string iconKey;
        }

        private static PersistedMountState _persistedMount;
        private static bool _mountPrefsLoaded;
        private static bool _hasRestoredLaunchSession;
        private static bool _isTransitioningMap;
        private float _savePosTimer;
        private bool _canSavePosition;

        private const string PrefMountActive = "PM_Mount_Active";
        private const string PrefMountId = "PM_Mount_Id";
        private const string PrefMountIdle = "PM_Mount_Idle";
        private const string PrefMountRun = "PM_Mount_Run";
        private const string PrefRiderIdle = "PM_Mount_RiderIdle";
        private const string PrefRiderRun = "PM_Mount_RiderRun";
        private const string PrefMountYaw = "PM_Mount_Yaw";
        private const string PrefMountSpanX = "PM_Mount_SpanX";
        private const string PrefMountSpanY = "PM_Mount_SpanY";
        private const string PrefMountSpanZ = "PM_Mount_SpanZ";
        private const string PrefMountMinY = "PM_Mount_MinY";
        private const string PrefMountSpeed = "PM_Mount_Speed";
        private const string PrefMountIcon = "PM_Mount_Icon";
        private const string PrefMountLastIcon = "PM_Mount_LastIcon";
        public const string DefaultMountIconKey = "mount_avatar_HT_ZQ_ZuoQiShanYang";

        private const string PrefSavedHasPos = "PM_Player_HasPos";
        private const string PrefSavedScene = "PM_Player_Scene";
        private const string PrefSavedPosX = "PM_Player_PosX";
        private const string PrefSavedPosY = "PM_Player_PosY";
        private const string PrefSavedPosZ = "PM_Player_PosZ";
        private const string PrefSavedYaw = "PM_Player_Yaw";

        public static PersistedMountState CurrentPersistedMount
        {
            get
            {
                EnsureMountPrefsLoaded();
                return _persistedMount;
            }
        }

        public static bool HasPersistedMount
        {
            get
            {
                EnsureMountPrefsLoaded();
                return _persistedMount.isMounted && !string.IsNullOrEmpty(_persistedMount.mountModelId);
            }
        }

        public static string CurrentOrLastMountIconKey
        {
            get
            {
                EnsureMountPrefsLoaded();
                if (_persistedMount.isMounted && !string.IsNullOrEmpty(_persistedMount.iconKey))
                    return _persistedMount.iconKey;
                string last = PlayerPrefs.GetString(PrefMountLastIcon, string.Empty);
                return !string.IsNullOrEmpty(last) ? last : DefaultMountIconKey;
            }
        }

        public static void ReloadPersistedStateFromPrefs()
        {
            _mountPrefsLoaded = false;
            EnsureMountPrefsLoaded();
        }

        public static bool TryGetSavedTransformForScene(string sceneName, out Vector3 pos, out float yaw)
        {
            pos = Vector3.zero;
            yaw = 0f;
            if (string.IsNullOrEmpty(sceneName) || PlayerPrefs.GetInt(PrefSavedHasPos, 0) != 1)
                return false;
            string savedScene = PlayerPrefs.GetString(PrefSavedScene, string.Empty);
            if (!string.Equals(savedScene, sceneName, System.StringComparison.OrdinalIgnoreCase))
                return false;
            pos = new Vector3(
                PlayerPrefs.GetFloat(PrefSavedPosX, 0f),
                PlayerPrefs.GetFloat(PrefSavedPosY, 0f),
                PlayerPrefs.GetFloat(PrefSavedPosZ, 0f));
            yaw = PlayerPrefs.GetFloat(PrefSavedYaw, 0f);
            return true;
        }

        public static void SyncPrefsToScenePlayerTransform(string sceneName, Transform playerTr)
        {
            if (playerTr == null || string.IsNullOrEmpty(sceneName))
                return;
            if (PlayerPrefs.GetInt(PrefSavedHasPos, 0) != 1)
                return;
            string savedScene = PlayerPrefs.GetString(PrefSavedScene, string.Empty);
            if (!string.Equals(savedScene, sceneName, System.StringComparison.OrdinalIgnoreCase))
                return;

            Vector3 savedPos = new Vector3(
                PlayerPrefs.GetFloat(PrefSavedPosX, playerTr.position.x),
                PlayerPrefs.GetFloat(PrefSavedPosY, playerTr.position.y),
                PlayerPrefs.GetFloat(PrefSavedPosZ, playerTr.position.z));
            float savedYaw = PlayerPrefs.GetFloat(PrefSavedYaw, playerTr.eulerAngles.y);

            if (Vector3.Distance(savedPos, playerTr.position) > 0.05f || Mathf.Abs(Mathf.DeltaAngle(savedYaw, playerTr.eulerAngles.y)) > 0.5f)
            {
                PlayerPrefs.SetFloat(PrefSavedPosX, playerTr.position.x);
                PlayerPrefs.SetFloat(PrefSavedPosY, playerTr.position.y);
                PlayerPrefs.SetFloat(PrefSavedPosZ, playerTr.position.z);
                PlayerPrefs.SetFloat(PrefSavedYaw, playerTr.eulerAngles.y);
                PlayerPrefs.Save();
            }
        }

        public static void MarkMapTransition()
        {
            _isTransitioningMap = true;
        }

        private static void EnsureMountPrefsLoaded()
        {
            if (_mountPrefsLoaded) return;
            _mountPrefsLoaded = true;
            if (PlayerPrefs.GetInt(PrefMountActive, 0) == 1)
            {
                string id = PlayerPrefs.GetString(PrefMountId, string.Empty);
                if (!string.IsNullOrEmpty(id))
                {
                    _persistedMount = new PersistedMountState
                    {
                        isMounted = true,
                        mountModelId = id,
                        mountIdleClip = PlayerPrefs.GetString(PrefMountIdle, "Idle"),
                        mountRunClip = PlayerPrefs.GetString(PrefMountRun, "Run"),
                        riderIdleClip = PlayerPrefs.GetString(PrefRiderIdle, "Idle_ZuoQiShanYang"),
                        riderRunClip = PlayerPrefs.GetString(PrefRiderRun, "Run_ZuoQiShanYang"),
                        yawOffset = PlayerPrefs.GetFloat(PrefMountYaw, 0f),
                        posedSpan = new Vector3(
                            PlayerPrefs.GetFloat(PrefMountSpanX, 2.2f),
                            PlayerPrefs.GetFloat(PrefMountSpanY, 2.0f),
                            PlayerPrefs.GetFloat(PrefMountSpanZ, 2.5f)),
                        posedMinY = PlayerPrefs.GetFloat(PrefMountMinY, 0f),
                        speedPct = PlayerPrefs.GetInt(PrefMountSpeed, 30),
                        iconKey = PlayerPrefs.GetString(PrefMountIcon, string.Empty),
                    };
                }
            }
        }

        private static void SaveMountToPrefs()
        {
            if (_persistedMount.isMounted && !string.IsNullOrEmpty(_persistedMount.mountModelId))
            {
                PlayerPrefs.SetInt(PrefMountActive, 1);
                PlayerPrefs.SetString(PrefMountId, _persistedMount.mountModelId);
                PlayerPrefs.SetString(PrefMountIdle, _persistedMount.mountIdleClip ?? string.Empty);
                PlayerPrefs.SetString(PrefMountRun, _persistedMount.mountRunClip ?? string.Empty);
                PlayerPrefs.SetString(PrefRiderIdle, _persistedMount.riderIdleClip ?? string.Empty);
                PlayerPrefs.SetString(PrefRiderRun, _persistedMount.riderRunClip ?? string.Empty);
                PlayerPrefs.SetFloat(PrefMountYaw, _persistedMount.yawOffset);
                PlayerPrefs.SetFloat(PrefMountSpanX, _persistedMount.posedSpan.x);
                PlayerPrefs.SetFloat(PrefMountSpanY, _persistedMount.posedSpan.y);
                PlayerPrefs.SetFloat(PrefMountSpanZ, _persistedMount.posedSpan.z);
                PlayerPrefs.SetFloat(PrefMountMinY, _persistedMount.posedMinY);
                PlayerPrefs.SetInt(PrefMountSpeed, _persistedMount.speedPct);
                PlayerPrefs.SetString(PrefMountIcon, _persistedMount.iconKey ?? string.Empty);
                if (!string.IsNullOrEmpty(_persistedMount.iconKey))
                    PlayerPrefs.SetString(PrefMountLastIcon, _persistedMount.iconKey);
            }
            else
            {
                PlayerPrefs.SetInt(PrefMountActive, 0);
                PlayerPrefs.DeleteKey(PrefMountId);
            }
            PlayerPrefs.Save();
        }

        public static void SetPersistedMountIcon(string iconKey)
        {
            EnsureMountPrefsLoaded();
            _persistedMount.iconKey = iconKey;
            if (!string.IsNullOrEmpty(iconKey))
                PlayerPrefs.SetString(PrefMountLastIcon, iconKey);
            if (_persistedMount.isMounted)
            {
                PlayerPrefs.SetString(PrefMountIcon, iconKey ?? string.Empty);
            }
            PlayerPrefs.Save();
        }

        public bool IsMounted => _isMounted;

        public void SetReferences(OriginalGameCamera cam, Animator anim)
        {
            gameCamera = cam;
            animator = anim;
            CacheAnimatorParams();
        }

        public void SetSpawnPosition(Vector3 pos)
        {
            _spawnPosition = pos;
        }

        public void SetJoystickInput(Vector2 input)
        {
            _joystickInput = Vector2.ClampMagnitude(input, 1f);
            if (_joystickInput.sqrMagnitude > 0.01f)
                _hasClickTarget = false;
        }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _baseMoveSpeed = moveSpeed;
            _spawnPosition = transform.position;
            if (gameCamera == null && UnityEngine.Camera.main != null)
                gameCamera = UnityEngine.Camera.main.GetComponent<OriginalGameCamera>();
            ResolveWalkingVisualRoot();
            CacheAnimatorParams();
        }

        private GameObject ResolveWalkingVisualRoot()
        {
            if (_walkingVisualRoot != null && !_walkingVisualRoot.name.StartsWith("MapMount_", System.StringComparison.OrdinalIgnoreCase))
                return _walkingVisualRoot;

            if (animator != null && !IsUnderMapMount(animator.transform))
            {
                _walkingVisualRoot = animator.gameObject;
                return _walkingVisualRoot;
            }

            for (int i = 0; i < transform.childCount; i++)
            {
                var child = transform.GetChild(i);
                if (!child.name.StartsWith("MapMount_", System.StringComparison.OrdinalIgnoreCase))
                {
                    _walkingVisualRoot = child.gameObject;
                    if (animator == null)
                        animator = child.GetComponentInChildren<Animator>(true);
                    return _walkingVisualRoot;
                }
            }
            return _walkingVisualRoot;
        }

        private bool IsUnderMapMount(Transform t)
        {
            while (t != null && t != transform)
            {
                if (t.name.StartsWith("MapMount_", System.StringComparison.OrdinalIgnoreCase))
                    return true;
                t = t.parent;
            }
            return false;
        }

        public void ClearAllMapMountChildren()
        {
            _mapMountGroup = null;
            _mapMountTransform = null;
            _mapMountSaddle = null;
            _mapRiderTransform = null;
            _mapMountAnim = null;
            _mapRiderAnim = null;

            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i);
                if (child != null && child.name.StartsWith("MapMount_", System.StringComparison.OrdinalIgnoreCase))
                {
                    if (Application.isPlaying)
                        Destroy(child.gameObject);
                    else
                        DestroyImmediate(child.gameObject);
                }
            }
        }

        public void EnsureUnmountedVisuals()
        {
            ResolveWalkingVisualRoot();
            ClearAllMapMountChildren();
            _isMounted = false;
            _wasMountMoving = false;
            if (_walkingVisualRoot != null && !_walkingVisualRoot.activeSelf)
                _walkingVisualRoot.SetActive(true);
        }

        private void Start()
        {
            if (_isTransitioningMap)
            {
                _isTransitioningMap = false;
                _hasRestoredLaunchSession = true;
                _canSavePosition = true;
                SavePlayerPositionToPrefs();
                return;
            }

            if (!_hasRestoredLaunchSession && PlayerPrefs.GetInt(PrefSavedHasPos, 0) == 1)
            {
                string savedScene = PlayerPrefs.GetString(PrefSavedScene, string.Empty);
                string activeScene = SceneManager.GetActiveScene().name;
                if (!string.IsNullOrEmpty(savedScene) &&
                    !string.Equals(savedScene, activeScene, System.StringComparison.OrdinalIgnoreCase) &&
                    Application.CanStreamedLevelBeLoaded(savedScene))
                {
                    // Return to the exact map where the player exited
                    SceneManager.LoadScene(savedScene, LoadSceneMode.Single);
                    return;
                }

                _hasRestoredLaunchSession = true;
                Vector3 savedPos = new Vector3(
                    PlayerPrefs.GetFloat(PrefSavedPosX, transform.position.x),
                    PlayerPrefs.GetFloat(PrefSavedPosY, transform.position.y),
                    PlayerPrefs.GetFloat(PrefSavedPosZ, transform.position.z));
                float savedYaw = PlayerPrefs.GetFloat(PrefSavedYaw, transform.eulerAngles.y);
                transform.rotation = Quaternion.Euler(0f, savedYaw, 0f);
                TeleportTo(savedPos);
            }
            else
            {
                _hasRestoredLaunchSession = true;
            }

            _canSavePosition = true;
        }

        private void OnEnable()
        {
            if (!EnhancedTouchSupport.enabled)
                EnhancedTouchSupport.Enable();
        }

        private void Update()
        {
            Vector2 moveInput = ReadDirectionalInput();

            if (moveInput.sqrMagnitude > 0.001f)
            {
                _hasClickTarget = false;
            }
            else
            {
                HandleClickOrTapToMove();
            }

            Vector3 desiredMoveXZ = ComputeWorldMoveXZ(moveInput);
            float normalizedSpeed = Mathf.Clamp01(desiredMoveXZ.magnitude / Mathf.Max(0.01f, moveSpeed));

            if (_controller.isGrounded && _verticalVelocity < 0f)
                _verticalVelocity = -2f;
            else
                _verticalVelocity += gravity * Time.deltaTime;

            Vector3 prevPos = transform.position;
            Vector3 velocity = desiredMoveXZ + Vector3.up * _verticalVelocity;
            _controller.Move(velocity * Time.deltaTime);

            Vector3 actualStepXZ = transform.position - prevPos;
            actualStepXZ.y = 0f;
            if (_hasClickTarget && desiredMoveXZ.sqrMagnitude > 0.01f)
            {
                float expectedStep = desiredMoveXZ.magnitude * Time.deltaTime;
                if (expectedStep > 0.001f && actualStepXZ.magnitude < expectedStep * 0.15f)
                {
                    _clickStuckTimer += Time.deltaTime;
                    if (_clickStuckTimer >= 0.2f)
                    {
                        _hasClickTarget = false;
                        _clickStuckTimer = 0f;
                        normalizedSpeed = 0f;
                    }
                }
                else
                {
                    _clickStuckTimer = 0f;
                }
            }
            else
            {
                _clickStuckTimer = 0f;
            }

            if (desiredMoveXZ.sqrMagnitude > 0.002f)
            {
                Quaternion targetRot = Quaternion.LookRotation(desiredMoveXZ.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
            }

            if (animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null && _hasSpeedParam && !_isMounted)
            {
                animator.SetFloat(SpeedParamHash, normalizedSpeed, 0.08f, Time.deltaTime);
            }

            if (_isMounted)
            {
                bool isMoving = desiredMoveXZ.sqrMagnitude > 0.01f;
                if (isMoving != _wasMountMoving)
                {
                    _wasMountMoving = isMoving;
                    PlayMountAnimPair(isMoving);
                }
            }

            // Safety recovery if ever falling below world bounds
            if (transform.position.y < _spawnPosition.y - 25f)
            {
                TeleportTo(_spawnPosition);
            }

            if (_canSavePosition)
            {
                _savePosTimer += Time.deltaTime;
                if (_savePosTimer >= 0.5f)
                {
                    _savePosTimer = 0f;
                    SavePlayerPositionToPrefs();
                }
            }
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus && _canSavePosition)
                SavePlayerPositionToPrefs();
        }

        private void OnApplicationQuit()
        {
            if (_canSavePosition)
                SavePlayerPositionToPrefs();
            SaveMountToPrefs();
        }

        private void OnDestroy()
        {
            if (_canSavePosition && !_isTransitioningMap)
                SavePlayerPositionToPrefs();
        }

        private void SavePlayerPositionToPrefs()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            if (string.IsNullOrEmpty(sceneName)) return;
            PlayerPrefs.SetInt(PrefSavedHasPos, 1);
            PlayerPrefs.SetString(PrefSavedScene, sceneName);
            PlayerPrefs.SetFloat(PrefSavedPosX, transform.position.x);
            PlayerPrefs.SetFloat(PrefSavedPosY, transform.position.y);
            PlayerPrefs.SetFloat(PrefSavedPosZ, transform.position.z);
            PlayerPrefs.SetFloat(PrefSavedYaw, transform.eulerAngles.y);
            PlayerPrefs.Save();
        }

        private void LateUpdate()
        {
            SyncMapRiderToSaddle();
        }

        public void EquipMount(
            string mountModelId,
            string mountIdleClip,
            string mountRunClip,
            string riderIdleClip,
            string riderRunClip,
            float yawOffset,
            Vector3 posedSpan,
            float posedMinY,
            int speedPct,
            GameObject mountPrefab,
            GameObject riderPrefab)
        {
            if (mountPrefab == null) return;

            ResolveWalkingVisualRoot();
            ClearAllMapMountChildren();

            if (_walkingVisualRoot != null)
                _walkingVisualRoot.SetActive(false);

            _mountYawOffset = yawOffset;
            _mapRiderSeatOffset = GetMountRiderSeatOffset(mountModelId);
            _mountIdleClip = string.IsNullOrEmpty(mountIdleClip) ? "Idle" : mountIdleClip;
            _mountRunClip = string.IsNullOrEmpty(mountRunClip) ? "Run" : mountRunClip;
            _riderIdleClip = string.IsNullOrEmpty(riderIdleClip) ? "Idle_ZuoQiShanYang" : riderIdleClip;
            _riderRunClip = string.IsNullOrEmpty(riderRunClip) ? "Run_ZuoQiShanYang" : riderRunClip;

            _mapMountGroup = new GameObject($"MapMount_{mountModelId}");
            _mapMountGroup.transform.SetParent(transform, false);
            _mapMountGroup.transform.localPosition = Vector3.zero;
            _mapMountGroup.transform.localRotation = Quaternion.identity;

            // Original UE3->Unity world scale matches on-foot protagonist (2.05m / 2.19m ~= 0.94f).
            // Keep all 32 Mounts and Rider at exact 1:1 original world scale so giant mounts (Pikachu-Dynamax, Lunala, Basculegion)
            // retain their authentic size on the map.
            const float targetScale = 0.94f;

            float desiredMinY = (posedMinY > 0.10f) ? Mathf.Clamp(posedMinY * targetScale, 0.28f, 0.65f) : 0.02f;
            float yOffset = desiredMinY - (posedMinY * targetScale);

            var mountInst = Instantiate(mountPrefab, _mapMountGroup.transform);
            mountInst.name = "MountModel";
            mountInst.transform.localPosition = new Vector3(0f, yOffset, 0f);
            mountInst.transform.localRotation = Quaternion.Euler(0f, 180f + yawOffset, 0f);
            mountInst.transform.localScale = Vector3.one * targetScale;
            DisableChildColliders(mountInst);
            foreach (var smr in mountInst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.enabled = true;
                smr.updateWhenOffscreen = true;
            }

            _mapMountTransform = mountInst.transform;
            _mapMountAnim = mountInst.GetComponent<Animator>();
            if (_mapMountAnim != null)
            {
                _mapMountAnim.Rebind();
                _mapMountAnim.Update(0f);
            }
            _mapMountSaddle = FindChildByName(mountInst.transform, "Saddle") ?? FindChildByName(mountInst.transform, "b_saddle");

            _mapRiderTransform = null;
            _mapRiderAnim = null;
            if (riderPrefab != null)
            {
                var riderInst = Instantiate(riderPrefab, _mapMountGroup.transform);
                riderInst.name = "RiderModel";
                // Keep Rider at exact same scale as Mount (1:1 UE3 saddle proportions)
                riderInst.transform.localScale = Vector3.one * targetScale;
                riderInst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                DisableChildColliders(riderInst);
                foreach (var smr in riderInst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    smr.enabled = true;
                    smr.updateWhenOffscreen = true;
                }
                _mapRiderTransform = riderInst.transform;
                _mapRiderAnim = riderInst.GetComponent<Animator>();
                if (_mapRiderAnim != null)
                {
                    _mapRiderAnim.Rebind();
                    _mapRiderAnim.Update(0f);
                }
            }

            moveSpeed = _baseMoveSpeed * (1f + Mathf.Max(0, speedPct) / 100f);
            _isMounted = true;
            _wasMountMoving = false;

            _persistedMount = new PersistedMountState
            {
                isMounted = true,
                mountModelId = mountModelId,
                mountIdleClip = mountIdleClip,
                mountRunClip = mountRunClip,
                riderIdleClip = riderIdleClip,
                riderRunClip = riderRunClip,
                yawOffset = yawOffset,
                posedSpan = posedSpan,
                posedMinY = posedMinY,
                speedPct = speedPct,
                iconKey = _persistedMount.iconKey,
            };
            SaveMountToPrefs();

            PlayMountAnimPair(false);
            SyncMapRiderToSaddle();
        }

        public void Dismount()
        {
            _persistedMount.isMounted = false;
            _persistedMount.mountModelId = string.Empty;
            _persistedMount.iconKey = string.Empty;
            SaveMountToPrefs();

            ClearAllMapMountChildren();
            _isMounted = false;
            _wasMountMoving = false;
            moveSpeed = _baseMoveSpeed;

            ResolveWalkingVisualRoot();
            if (_walkingVisualRoot != null)
                _walkingVisualRoot.SetActive(true);
            if (animator != null)
            {
                animator.Rebind();
                animator.Update(0f);
            }
        }

#if UNITY_EDITOR
        /// <summary>
        /// Synchronizes the Edit Mode (Scene View) hierarchy of Player_Protagonist so it matches
        /// the exact 3D Mount + Rider (or unmounted protagonist) shown in Game View.
        /// </summary>
        public bool ApplyEditorSceneSync(GameObject mountPrefab, GameObject riderPrefab)
        {
            ReloadPersistedStateFromPrefs();
            ResolveWalkingVisualRoot();

            if (!HasPersistedMount || mountPrefab == null)
            {
                bool hadMountChild = false;
                for (int i = 0; i < transform.childCount; i++)
                {
                    if (transform.GetChild(i).name.StartsWith("MapMount_", System.StringComparison.OrdinalIgnoreCase))
                        hadMountChild = true;
                }
                bool walkWasInactive = _walkingVisualRoot != null && !_walkingVisualRoot.activeSelf;
                if (!hadMountChild && !walkWasInactive)
                    return false;

                ClearAllMapMountChildren();
                if (_walkingVisualRoot != null)
                {
                    _walkingVisualRoot.SetActive(true);
                    SampleClipInEditMode(_walkingVisualRoot, "Idle_A", "Idle");
                }
                return true;
            }

            var pm = CurrentPersistedMount;
            string expectedGroupName = $"MapMount_{pm.mountModelId}";
            Transform existingGroup = null;
            int mountGroupCount = 0;
            for (int i = 0; i < transform.childCount; i++)
            {
                var ch = transform.GetChild(i);
                if (ch.name.StartsWith("MapMount_", System.StringComparison.OrdinalIgnoreCase))
                {
                    mountGroupCount++;
                    if (string.Equals(ch.name, expectedGroupName, System.StringComparison.Ordinal))
                        existingGroup = ch;
                }
            }

            if (mountGroupCount == 1 && existingGroup != null && (_walkingVisualRoot == null || !_walkingVisualRoot.activeSelf))
                return false;

            ClearAllMapMountChildren();
            if (_walkingVisualRoot != null)
                _walkingVisualRoot.SetActive(false);

            var group = new GameObject(expectedGroupName);
            group.transform.SetParent(transform, false);
            group.transform.localPosition = Vector3.zero;
            group.transform.localRotation = Quaternion.identity;

            const float targetScale = 0.94f;
            float desiredMinY = (pm.posedMinY > 0.10f) ? Mathf.Clamp(pm.posedMinY * targetScale, 0.28f, 0.65f) : 0.02f;
            float yOffset = desiredMinY - (pm.posedMinY * targetScale);

            var mountInst = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(mountPrefab, group.transform);
            if (mountInst == null)
                mountInst = Instantiate(mountPrefab, group.transform);
            mountInst.name = "MountModel";
            mountInst.transform.localPosition = new Vector3(0f, yOffset, 0f);
            mountInst.transform.localRotation = Quaternion.Euler(0f, 180f + pm.yawOffset, 0f);
            mountInst.transform.localScale = Vector3.one * targetScale;
            DisableChildColliders(mountInst);
            SampleClipInEditMode(mountInst, pm.mountIdleClip, "Idle");

            Transform saddle = FindChildByName(mountInst.transform, "Saddle") ?? FindChildByName(mountInst.transform, "b_saddle");
            if (riderPrefab != null)
            {
                var riderInst = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(riderPrefab, group.transform);
                if (riderInst == null)
                    riderInst = Instantiate(riderPrefab, group.transform);
                riderInst.name = "RiderModel";
                riderInst.transform.localScale = Vector3.one * targetScale;
                riderInst.transform.localRotation = mountInst.transform.localRotation * Quaternion.Euler(0f, -pm.yawOffset, 0f);
                DisableChildColliders(riderInst);
                SampleClipInEditMode(riderInst, pm.riderIdleClip, "Idle_ZuoQiShanYang");

                if (saddle != null)
                {
                    Vector3 saddleLocal = group.transform.InverseTransformPoint(saddle.position);
                    Vector3 seatOffset = GetMountRiderSeatOffset(pm.mountModelId);
                    Vector3 seatOffsetLocal = group.transform.InverseTransformVector(mountInst.transform.TransformVector(seatOffset));
                    riderInst.transform.localPosition = saddleLocal + seatOffsetLocal;
                }
                else
                {
                    riderInst.transform.localPosition = new Vector3(0f, 1.05f, 0f);
                }
            }
            return true;
        }

        private static void SampleClipInEditMode(GameObject go, string primaryClip, string fallbackClip)
        {
            if (go == null) return;
            var anim = go.GetComponentInChildren<Animator>(true);
            if (anim == null || anim.runtimeAnimatorController == null) return;
            var clips = anim.runtimeAnimatorController.animationClips;
            if (clips == null || clips.Length == 0) return;

            AnimationClip chosen = FindMatchingClip(clips, primaryClip)
                                ?? FindMatchingClip(clips, fallbackClip)
                                ?? FindMatchingClip(clips, "Idle_A")
                                ?? clips[0];
            if (chosen != null)
                chosen.SampleAnimation(anim.gameObject, 0f);
        }

        private static AnimationClip FindMatchingClip(AnimationClip[] clips, string nameOrSuffix)
        {
            if (string.IsNullOrEmpty(nameOrSuffix)) return null;
            foreach (var c in clips)
            {
                if (c == null) continue;
                if (string.Equals(c.name, nameOrSuffix, System.StringComparison.OrdinalIgnoreCase) ||
                    c.name.EndsWith("_" + nameOrSuffix, System.StringComparison.OrdinalIgnoreCase))
                    return c;
            }
            foreach (var c in clips)
            {
                if (c != null && c.name.IndexOf(nameOrSuffix, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return c;
            }
            return null;
        }
#endif

        private void PlayMountAnimPair(bool moving)
        {
            PlayClipSafe(_mapMountAnim, moving ? _mountRunClip : _mountIdleClip, moving ? "Run" : "Idle");
            PlayClipSafe(_mapRiderAnim, moving ? _riderRunClip : _riderIdleClip, moving ? "Run_ZuoQiShanYang" : "Idle_ZuoQiShanYang");
        }

        private void SyncMapRiderToSaddle()
        {
            if (!_isMounted || _mapRiderTransform == null || _mapMountGroup == null)
                return;

            if (_mapMountTransform != null)
                _mapRiderTransform.localRotation = _mapMountTransform.localRotation * Quaternion.Euler(0f, -_mountYawOffset, 0f);

            if (_mapMountSaddle != null)
            {
                Vector3 saddleLocal = _mapMountGroup.transform.InverseTransformPoint(_mapMountSaddle.position);
                float mountScale = _mapMountTransform != null ? _mapMountTransform.localScale.y : _mapRiderTransform.localScale.y;
                Vector3 seatOffsetLocal = _mapMountTransform != null
                    ? _mapMountGroup.transform.InverseTransformVector(_mapMountTransform.TransformVector(_mapRiderSeatOffset))
                    : _mapRiderSeatOffset * mountScale;
                _mapRiderTransform.localPosition = saddleLocal + seatOffsetLocal;
            }
            else
            {
                _mapRiderTransform.localPosition = new Vector3(0f, 1.05f, 0f);
            }
        }

        private static Vector3 GetMountRiderSeatOffset(string mountModelId)
        {
            if (string.IsNullOrEmpty(mountModelId)) return Vector3.zero;
            if (string.Equals(mountModelId, "HT_ZQ_DaiLaJiWeng", System.StringComparison.OrdinalIgnoreCase))
                return new Vector3(0f, -0.12f, 0f);
            if (string.Equals(mountModelId, "HT_ZQ_MoTuoXi", System.StringComparison.OrdinalIgnoreCase))
                return new Vector3(0f, 0.10f, 0.28f);
            if (string.Equals(mountModelId, "HT_ZQ_GuLeDun", System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(mountModelId, "HT_ZQ_MiLeDun", System.StringComparison.OrdinalIgnoreCase))
                return new Vector3(0f, 0.08f, 0.14f);
            return Vector3.zero;
        }

        private static void PlayClipSafe(Animator anim, string primaryClip, string fallbackClip)
        {
            if (anim == null || anim.runtimeAnimatorController == null) return;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.speed = 1f;
            if (!string.IsNullOrEmpty(primaryClip) && anim.HasState(0, Animator.StringToHash(primaryClip)))
            {
                anim.Play(primaryClip, 0, 0f);
                anim.Update(0f);
                return;
            }
            if (!string.IsNullOrEmpty(fallbackClip) && anim.HasState(0, Animator.StringToHash(fallbackClip)))
            {
                anim.Play(fallbackClip, 0, 0f);
                anim.Update(0f);
                return;
            }
            if (anim.HasState(0, Animator.StringToHash("Idle_A")))
            {
                anim.Play("Idle_A", 0, 0f);
                anim.Update(0f);
            }
        }

        private static void DisableChildColliders(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>(true))
                c.enabled = false;
        }

        private static Transform FindChildByName(Transform parent, string targetName)
        {
            if (parent == null) return null;
            for (int i = 0; i < parent.childCount; i++)
            {
                var c = parent.GetChild(i);
                if (string.Equals(c.name, targetName, System.StringComparison.OrdinalIgnoreCase) ||
                    c.name.IndexOf(targetName, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return c;
                var hit = FindChildByName(c, targetName);
                if (hit != null) return hit;
            }
            return null;
        }

        public void TeleportTo(Vector3 pos)
        {
            bool wasEnabled = _controller.enabled;
            _controller.enabled = false;
            transform.position = pos;
            _verticalVelocity = 0f;
            _hasClickTarget = false;
            _controller.enabled = wasEnabled;
            if (gameCamera != null)
                gameCamera.SnapToTarget();
        }

        private Vector2 ReadDirectionalInput()
        {
            Vector2 kb = Vector2.zero;
            if (Keyboard.current != null)
            {
                if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) kb.y += 1f;
                if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) kb.y -= 1f;
                if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) kb.x += 1f;
                if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) kb.x -= 1f;
            }

            Vector2 combined = kb + _joystickInput;
            if (combined.sqrMagnitude > 1f)
                combined.Normalize();
            return combined;
        }

        private Vector3 ComputeWorldMoveXZ(Vector2 input)
        {
            if (input.sqrMagnitude > 0.001f)
            {
                Vector3 camFwd = gameCamera != null ? gameCamera.GetForwardXZ() : new Vector3(-0.7071f, 0f, 0.7071f);
                Vector3 camRight = gameCamera != null ? gameCamera.GetRightXZ() : new Vector3(0.7071f, 0f, 0.7071f);
                Vector3 dir = (camFwd * input.y + camRight * input.x);
                if (dir.sqrMagnitude > 1f)
                    dir.Normalize();
                return dir * moveSpeed;
            }

            if (_hasClickTarget)
            {
                Vector3 toTarget = _clickTarget - transform.position;
                toTarget.y = 0f;
                float dist = toTarget.magnitude;
                if (dist <= clickStopDistance)
                {
                    _hasClickTarget = false;
                    return Vector3.zero;
                }
                return (toTarget / dist) * moveSpeed;
            }

            return Vector3.zero;
        }

        private void HandleClickOrTapToMove()
        {
            // Single-finger tap or drag on touch device
            if (Touch.activeTouches.Count == 1)
            {
                var touch = Touch.activeTouches[0];
                if (touch.phase == TouchPhase.Began)
                {
                    _pointerDownOverUI = IsTouchOverUI(touch.touchId);
                    if (!_pointerDownOverUI)
                        TrySetClickTarget(touch.screenPosition);
                }
                else if (!_pointerDownOverUI && (touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Stationary))
                {
                    TrySetClickTarget(touch.screenPosition);
                }
                else if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                {
                    _pointerDownOverUI = false;
                }
                return;
            }

            // Mouse click or hold-drag on PC
            if (Mouse.current != null)
            {
                if (Mouse.current.leftButton.wasPressedThisFrame)
                {
                    _pointerDownOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                    if (!_pointerDownOverUI)
                        TrySetClickTarget(Mouse.current.position.ReadValue());
                }
                else if (Mouse.current.leftButton.isPressed && !_pointerDownOverUI)
                {
                    if (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject())
                        TrySetClickTarget(Mouse.current.position.ReadValue());
                }
                else if (Mouse.current.leftButton.wasReleasedThisFrame)
                {
                    _pointerDownOverUI = false;
                }
            }
        }

        private void TrySetClickTarget(Vector2 screenPos)
        {
            UnityEngine.Camera cam = gameCamera != null ? gameCamera.GetComponent<UnityEngine.Camera>() : UnityEngine.Camera.main;
            if (cam == null)
                return;

            Ray ray = cam.ScreenPointToRay(screenPos);
            int rayMask = groundLayerMask & ~(1 << 2);
            if (Physics.Raycast(ray, out RaycastHit hit, 300f, rayMask, QueryTriggerInteraction.Ignore))
            {
                _clickTarget = hit.point;
                _hasClickTarget = true;
                _clickStuckTimer = 0f;
            }
        }

        private static bool IsTouchOverUI(int touchId)
        {
            if (EventSystem.current == null)
                return false;
            return EventSystem.current.IsPointerOverGameObject(touchId) || EventSystem.current.IsPointerOverGameObject();
        }

        private void CacheAnimatorParams()
        {
            _hasSpeedParam = false;
            if (animator == null || animator.runtimeAnimatorController == null)
                return;
            foreach (var p in animator.parameters)
            {
                if (p.nameHash == SpeedParamHash && p.type == AnimatorControllerParameterType.Float)
                {
                    _hasSpeedParam = true;
                    break;
                }
            }
        }
    }
}
