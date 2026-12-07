using UnityEngine;

namespace PokeMaster.UI
{
    /// <summary>
    /// Controls the dedicated 3D Camera inside the Trainer Profile 3D Stage.
    /// Reproduces the exact camera framing, distance, elevation, field of view, and interactive drag-rotation
    /// from the original Pokedaichien game for:
    /// - Mount View (Trainer riding Gogoat HT_ZQ_ZuoQiShanYang)
    /// - Costume View (Standing 3D Character Costume HT_ZJ_* / HT_NPC_*)
    /// - Doll View (3D Pokémon Doll HT_WO_*)
    /// Renders directly into a high-resolution RenderTexture displayed in the Profile UI.
    /// </summary>
    public class Profile3DCameraController : MonoBehaviour
    {
        public enum CameraViewMode
        {
            MountAndTrainer = 0,
            CostumeCharacter = 1,
            PokemonDoll = 2,
            MountShowcase = 3,
        }

        [SerializeField] private Camera stageCamera;
        [SerializeField] private Transform pedestalRoot;
        [SerializeField] private Transform turntableRoot;

        private RenderTexture _renderTexture;
        private CameraViewMode _viewMode = CameraViewMode.MountAndTrainer;
        private Vector3 _targetPosition;
        private Vector3 _targetLookAt;
        private float _targetFov = 32f;
        private float _currentYaw = 28f;

        public RenderTexture StageRenderTexture => _renderTexture;

        private void EnsureRenderTextureMatchesScreen()
        {
            int targetW = Mathf.Clamp(Mathf.Max(Screen.width, 1920), 1920, 3840);
            int targetH = Mathf.Clamp(Mathf.Max(Screen.height, 1080), 1080, 2160);
            if (_renderTexture != null && (_renderTexture.width != targetW || _renderTexture.height != targetH))
            {
                if (stageCamera != null) stageCamera.targetTexture = null;
                _renderTexture.Release();
                Destroy(_renderTexture);
                _renderTexture = null;
            }

            if (_renderTexture == null)
            {
                _renderTexture = new RenderTexture(targetW, targetH, 24, RenderTextureFormat.ARGB32)
                {
                    name = "Profile3DStage_RT",
                    antiAliasing = 4,
                    filterMode = FilterMode.Bilinear,
                    anisoLevel = 4,
                };
                _renderTexture.Create();
                if (stageCamera != null)
                    stageCamera.targetTexture = _renderTexture;
            }
        }

        public void Initialize(Camera cam, Transform pedestal, Transform turntable)
        {
            stageCamera = cam;
            pedestalRoot = pedestal;
            turntableRoot = turntable;

            EnsureRenderTextureMatchesScreen();

            if (stageCamera != null)
            {
                stageCamera.targetTexture = _renderTexture;
                stageCamera.clearFlags = CameraClearFlags.SolidColor;
                stageCamera.backgroundColor = new Color(0.02f, 0.05f, 0.14f, 1f);
                stageCamera.nearClipPlane = 0.2f;
                stageCamera.farClipPlane = 45f;
                stageCamera.allowMSAA = true;
                stageCamera.allowHDR = true;
            }

            SetViewMode(CameraViewMode.MountAndTrainer, true);
        }

        public void SetViewMode(CameraViewMode mode, bool immediate = false)
        {
            _viewMode = mode;
            if (pedestalRoot == null) return;

            Vector3 basePos = pedestalRoot.position;

            switch (mode)
            {
                case CameraViewMode.MountAndTrainer:
                    // Original game camera framing for Trainer riding Gogoat on center pedestal:
                    // Trainer + Gogoat occupy ~52% screen height, centered cleanly with generous headroom below YesBrent
                    _targetFov = 30f;
                    _targetPosition = basePos + new Vector3(-0.06f, 2.05f, -7.80f);
                    _targetLookAt = basePos + new Vector3(-0.06f, 0.95f, 0f);
                    _currentYaw = 35f; // 3/4 right-facing angle matching Image 1
                    break;

                case CameraViewMode.CostumeCharacter:
                    // In Costume view, pedestal is shifted right (X = -0.82) to make room for Left Costume Grid
                    _targetFov = 30f;
                    _targetPosition = basePos + new Vector3(-0.82f, 2.10f, -6.60f);
                    _targetLookAt = basePos + new Vector3(-0.82f, 1.25f, 0f);
                    _currentYaw = 24f;
                    break;

                case CameraViewMode.PokemonDoll:
                    // In Doll view, camera frames the smaller 3D Pokemon Doll on the right-shifted pedestal
                    _targetFov = 29f;
                    _targetPosition = basePos + new Vector3(-0.82f, 1.90f, -5.90f);
                    _targetLookAt = basePos + new Vector3(-0.82f, 1.05f, 0f);
                    _currentYaw = 22f;
                    break;

                case CameraViewMode.MountShowcase:
                    // In Mount Showcase view, pedestal is shifted right (X = -0.82) to make room for Left Mount Grid
                    _targetFov = 31f;
                    _targetPosition = basePos + new Vector3(-0.82f, 2.25f, -7.80f);
                    _targetLookAt = basePos + new Vector3(-0.82f, 1.05f, 0f);
                    _currentYaw = 35f;
                    break;
            }

            if (turntableRoot != null)
                turntableRoot.localRotation = Quaternion.Euler(0f, 180f - _currentYaw, 0f);

            if (immediate && stageCamera != null)
            {
                stageCamera.fieldOfView = _targetFov;
                stageCamera.transform.position = _targetPosition;
                stageCamera.transform.LookAt(_targetLookAt);
            }
        }

        public void RotateTurntable(float deltaDegrees)
        {
            _currentYaw = (_currentYaw + deltaDegrees) % 360f;
            if (turntableRoot != null)
                turntableRoot.localRotation = Quaternion.Euler(0f, 180f - _currentYaw, 0f);
        }

        private void LateUpdate()
        {
            if (stageCamera == null) return;

            EnsureRenderTextureMatchesScreen();
            stageCamera.fieldOfView = Mathf.Lerp(stageCamera.fieldOfView, _targetFov, Time.unscaledDeltaTime * 10f);
            stageCamera.transform.position = Vector3.Lerp(stageCamera.transform.position, _targetPosition, Time.unscaledDeltaTime * 10f);
            Quaternion wantRot = Quaternion.LookRotation(_targetLookAt - stageCamera.transform.position, Vector3.up);
            stageCamera.transform.rotation = Quaternion.Slerp(stageCamera.transform.rotation, wantRot, Time.unscaledDeltaTime * 10f);
        }

        private void OnDestroy()
        {
            if (_renderTexture != null)
            {
                if (stageCamera != null) stageCamera.targetTexture = null;
                _renderTexture.Release();
                Destroy(_renderTexture);
            }
        }
    }
}
