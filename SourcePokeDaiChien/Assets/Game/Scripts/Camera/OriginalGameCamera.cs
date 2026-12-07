using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace PokeMaster.CameraSystem
{
    [Serializable]
    public struct OriginalCameraConfig
    {
        [Tooltip("UE3 HOMainPawnCameraActor.FOVAngle (Horizontal FOV in degrees)")]
        public float horizontalFov;

        [Tooltip("Closest zoom offset in Unity space (converted from UE3 MinOffsetLocation)")]
        public Vector3 minOffset;

        [Tooltip("Farthest zoom offset in Unity space (converted from UE3 MaxOffsetLocation)")]
        public Vector3 maxOffset;

        [Tooltip("Camera pitch at closest zoom (converted from UE3 -MinOffsetRotation.Pitch)")]
        public float minPitch;

        [Tooltip("Camera pitch at farthest zoom (converted from UE3 -MaxOffsetRotation.Pitch)")]
        public float maxPitch;

        [Tooltip("Fixed camera yaw in Unity space (converted from UE3 -135 deg -> -45 deg)")]
        public float fixedYaw;

        [Range(0f, 1f)]
        [Tooltip("Default normalized zoom between MinOffset (0) and MaxOffset (1)")]
        public float defaultZoom;

        [Tooltip("Vertical offset from player feet to camera look target")]
        public float targetHeightOffset;

        public float followSmoothTime;
        public float zoomSmoothTime;

        public bool clampToBounds;
        public Vector3 boundsMin;
        public Vector3 boundsMax;

        public static OriginalCameraConfig DefaultResearchLab => new OriginalCameraConfig
        {
            horizontalFov = 36f,
            minOffset = new Vector3(15f, 6f, -15f),
            maxOffset = new Vector3(23f, 18f, -23f),
            minPitch = 15f,
            maxPitch = 30f,
            fixedYaw = -45f,
            defaultZoom = 0.65f,
            targetHeightOffset = 1.1f,
            followSmoothTime = 0.12f,
            zoomSmoothTime = 0.10f,
            clampToBounds = true,
            boundsMin = new Vector3(-34f, -16f, -36f),
            boundsMax = new Vector3(36f, 29f, 28f),
        };
    }

    /// <summary>
    /// Reproduces the original Unreal Engine 3 HOMainPawnCameraActor fixed-angle
    /// isometric follow camera with horizontal FOV preservation across PC & Android.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class OriginalGameCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private OriginalCameraConfig config = OriginalCameraConfig.DefaultResearchLab;

        [Header("Zoom Controls")]
        [SerializeField] private float scrollZoomSpeed = 0.08f;
        [SerializeField] private float pinchZoomSpeed = 0.0025f;

        private Camera _cam;
        private float _targetZoom;
        private float _currentZoom;
        private float _zoomVelocity;
        private Vector3 _smoothedTargetPos;
        private Vector3 _followVelocity;
        private float _lastAspect = -1f;
        private float _lastFov = -1f;

        public OriginalCameraConfig Config
        {
            get => config;
            set
            {
                config = value;
                _targetZoom = Mathf.Clamp01(config.defaultZoom);
                _currentZoom = _targetZoom;
                ApplyVerticalFov(force: true);
            }
        }

        public Transform Target
        {
            get => target;
            set => target = value;
        }

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            AdoptSceneTransformIfCustomized();
            _targetZoom = Mathf.Clamp01(config.defaultZoom);
            _currentZoom = _targetZoom;
            ApplyVerticalFov(force: true);
        }

        public bool AdoptSceneTransformIfCustomized()
        {
            if (target == null)
                return false;

            float defZoom = Mathf.Clamp01(config.defaultZoom);
            Vector3 desiredTarget = target.position + Vector3.up * config.targetHeightOffset;
            if (config.clampToBounds)
            {
                desiredTarget.x = Mathf.Clamp(desiredTarget.x, config.boundsMin.x, config.boundsMax.x);
                desiredTarget.z = Mathf.Clamp(desiredTarget.z, config.boundsMin.z, config.boundsMax.z);
            }

            Vector3 expectedOffset = Vector3.Lerp(config.minOffset, config.maxOffset, defZoom);
            float expectedPitch = Mathf.Lerp(config.minPitch, config.maxPitch, defZoom);
            Quaternion expectedRot = Quaternion.Euler(expectedPitch, config.fixedYaw, 0f);

            bool rotChanged = Quaternion.Angle(transform.rotation, expectedRot) > 0.5f;
            bool posChanged = Vector3.Distance(transform.position, desiredTarget + expectedOffset) > 0.25f;
            if (!rotChanged && !posChanged)
                return false;

            Vector3 euler = transform.rotation.eulerAngles;
            float userPitch = euler.x > 180f ? euler.x - 360f : euler.x;
            float pitchDelta = userPitch - expectedPitch;
            config.fixedYaw = euler.y;
            config.minPitch += pitchDelta;
            config.maxPitch += pitchDelta;

            Vector3 userOffset = transform.position - desiredTarget;
            float userDist = userOffset.magnitude;
            if (userDist > 0.5f)
            {
                Vector3 dir = userOffset / userDist;
                float minD = Mathf.Min(config.minOffset.magnitude, userDist * 0.65f);
                float maxD = Mathf.Max(config.maxOffset.magnitude, userDist * 1.45f);
                config.minOffset = dir * minD;
                config.maxOffset = dir * maxD;
                config.defaultZoom = Mathf.Clamp01((userDist - minD) / Mathf.Max(0.01f, maxD - minD));
            }
            return true;
        }

        private void OnEnable()
        {
            if (!EnhancedTouchSupport.enabled)
                EnhancedTouchSupport.Enable();
            SnapToTarget();
        }

        private void LateUpdate()
        {
            ApplyVerticalFov(force: false);
            HandleZoomInput();

            if (target == null)
                return;

            _currentZoom = Mathf.SmoothDamp(_currentZoom, _targetZoom, ref _zoomVelocity, config.zoomSmoothTime);

            Vector3 desiredTarget = target.position + Vector3.up * config.targetHeightOffset;
            if (config.clampToBounds)
            {
                desiredTarget.x = Mathf.Clamp(desiredTarget.x, config.boundsMin.x, config.boundsMax.x);
                desiredTarget.z = Mathf.Clamp(desiredTarget.z, config.boundsMin.z, config.boundsMax.z);
            }

            _smoothedTargetPos = Vector3.SmoothDamp(
                _smoothedTargetPos,
                desiredTarget,
                ref _followVelocity,
                config.followSmoothTime
            );

            ApplyCameraTransform(_smoothedTargetPos, _currentZoom);
        }

        /// <summary>
        /// Immediately snaps the camera to the target using the exact original offset and rotation.
        /// Safe to call both in Edit Mode (Scene Builder) and Runtime.
        /// </summary>
        public void SnapToTarget()
        {
            if (_cam == null)
                _cam = GetComponent<Camera>();

            _targetZoom = Mathf.Clamp01(config.defaultZoom);
            _currentZoom = _targetZoom;
            _followVelocity = Vector3.zero;
            _zoomVelocity = 0f;

            ApplyVerticalFov(force: true);

            if (target == null)
                return;

            Vector3 desiredTarget = target.position + Vector3.up * config.targetHeightOffset;
            if (config.clampToBounds)
            {
                desiredTarget.x = Mathf.Clamp(desiredTarget.x, config.boundsMin.x, config.boundsMax.x);
                desiredTarget.z = Mathf.Clamp(desiredTarget.z, config.boundsMin.z, config.boundsMax.z);
            }

            _smoothedTargetPos = desiredTarget;
            ApplyCameraTransform(_smoothedTargetPos, _currentZoom);
        }

        public void SetZoomNormalized(float zoom) => _targetZoom = Mathf.Clamp01(zoom);

        public void AdjustZoom(float delta) => _targetZoom = Mathf.Clamp01(_targetZoom + delta);

        public void ResetZoom() => _targetZoom = Mathf.Clamp01(config.defaultZoom);

        public float GetCurrentZoom() => _currentZoom;

        public float GetCurrentPitch() => Mathf.Lerp(config.minPitch, config.maxPitch, _currentZoom);

        public Vector3 GetForwardXZ()
        {
            Vector3 fwd = Quaternion.Euler(0f, config.fixedYaw, 0f) * Vector3.forward;
            fwd.y = 0f;
            return fwd.normalized;
        }

        public Vector3 GetRightXZ()
        {
            Vector3 right = Quaternion.Euler(0f, config.fixedYaw, 0f) * Vector3.right;
            right.y = 0f;
            return right.normalized;
        }

        private void ApplyVerticalFov(bool force)
        {
            if (_cam == null)
                _cam = GetComponent<Camera>();
            if (_cam == null)
                return;

            float aspect = _cam.aspect > 0.01f ? _cam.aspect : (16f / 9f);
            if (!force && Mathf.Approximately(aspect, _lastAspect) && Mathf.Approximately(config.horizontalFov, _lastFov))
                return;

            _lastAspect = aspect;
            _lastFov = config.horizontalFov;
            _cam.fieldOfView = Camera.HorizontalToVerticalFieldOfView(config.horizontalFov, aspect);
        }

        private void HandleZoomInput()
        {
            // PC Mouse Scroll Wheel
            if (Mouse.current != null)
            {
                float scrollY = Mouse.current.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) > 0.01f && !IsPointerOverUI())
                {
                    float step = Mathf.Sign(scrollY) * scrollZoomSpeed;
                    // Scroll up zooms IN (toward minOffset = 0), scroll down zooms OUT (toward maxOffset = 1)
                    _targetZoom = Mathf.Clamp01(_targetZoom - step);
                }
            }

            // Android / Touch Two-Finger Pinch
            if (Touch.activeTouches.Count >= 2)
            {
                var t0 = Touch.activeTouches[0];
                var t1 = Touch.activeTouches[1];
                Vector2 prev0 = t0.screenPosition - t0.delta;
                Vector2 prev1 = t1.screenPosition - t1.delta;
                float prevDist = Vector2.Distance(prev0, prev1);
                float curDist = Vector2.Distance(t0.screenPosition, t1.screenPosition);
                float diff = curDist - prevDist;
                if (Mathf.Abs(diff) > 0.5f)
                {
                    // Pinch apart zooms IN (lower zoom), pinch together zooms OUT
                    _targetZoom = Mathf.Clamp01(_targetZoom - diff * pinchZoomSpeed);
                }
            }
        }

        private void ApplyCameraTransform(Vector3 lookPoint, float zoom01)
        {
            Vector3 offset = Vector3.Lerp(config.minOffset, config.maxOffset, zoom01);
            float pitch = Mathf.Lerp(config.minPitch, config.maxPitch, zoom01);
            transform.position = lookPoint + offset;
            transform.rotation = Quaternion.Euler(pitch, config.fixedYaw, 0f);
        }

        private static bool IsPointerOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }
    }
}
