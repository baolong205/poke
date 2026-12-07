using PokeMaster.CameraSystem;
using PokeMaster.Map;
using PokeMaster.Player;
using UnityEngine;
using UnityEngine.UI;

namespace PokeMaster.UI
{
    /// <summary>
    /// Runtime Phase 1 HUD showing current map name, player coordinates, exact camera readout,
    /// zoom buttons, and instant switching between ResearchLab and CenterCity.
    /// </summary>
    public class Phase1MapHUD : MonoBehaviour
    {
        [SerializeField] private string mapDisplayName = "Ngoại Vi & Viện Nghiên Cứu";
        [SerializeField] private OriginalGameCamera gameCamera;
        [SerializeField] private PlayerMapController playerController;

        [Header("UI Labels & Buttons")]
        [SerializeField] private Text infoLabel;
        [SerializeField] private Button btnResearchLab;
        [SerializeField] private Button btnCenterCity;
        [SerializeField] private Button btnZoomIn;
        [SerializeField] private Button btnZoomOut;
        [SerializeField] private Button btnZoomReset;

        private float _nextUpdateTime;

        public void Configure(
            string displayName,
            OriginalGameCamera cam,
            PlayerMapController player,
            Text label,
            Button researchBtn,
            Button centerBtn,
            Button zoomInBtn,
            Button zoomOutBtn,
            Button zoomResetBtn)
        {
            mapDisplayName = displayName;
            gameCamera = cam;
            playerController = player;
            infoLabel = label;
            btnResearchLab = researchBtn;
            btnCenterCity = centerBtn;
            btnZoomIn = zoomInBtn;
            btnZoomOut = zoomOutBtn;
            btnZoomReset = zoomResetBtn;
        }

        private void Awake()
        {
            if (btnResearchLab != null)
                btnResearchLab.onClick.AddListener(() => MapSceneLoader.LoadMap("ResearchLab"));
            if (btnCenterCity != null)
                btnCenterCity.onClick.AddListener(() => MapSceneLoader.LoadMap("CenterCity"));
            if (btnZoomIn != null)
                btnZoomIn.onClick.AddListener(() => { if (gameCamera != null) gameCamera.AdjustZoom(-0.15f); });
            if (btnZoomOut != null)
                btnZoomOut.onClick.AddListener(() => { if (gameCamera != null) gameCamera.AdjustZoom(0.15f); });
            if (btnZoomReset != null)
                btnZoomReset.onClick.AddListener(() => { if (gameCamera != null) gameCamera.ResetZoom(); });
        }

        private void Update()
        {
            if (infoLabel == null || Time.unscaledTime < _nextUpdateTime)
                return;
            _nextUpdateTime = Time.unscaledTime + 0.12f;

            Vector3 pPos = playerController != null ? playerController.transform.position : Vector3.zero;
            float zoomPct = gameCamera != null ? gameCamera.GetCurrentZoom() * 100f : 0f;
            float pitch = gameCamera != null ? gameCamera.GetCurrentPitch() : 0f;
            float yaw = gameCamera != null ? gameCamera.Config.fixedYaw : 0f;
            float hFov = gameCamera != null ? gameCamera.Config.horizontalFov : 36f;

            infoLabel.text =
                $"<b>{mapDisplayName}</b>\n" +
                $"Player: ({pPos.x:F1}, {pPos.y:F2}, {pPos.z:F1})\n" +
                $"Camera: Pitch {pitch:F1}° | Yaw {yaw:F0}° | HFOV {hFov:F0}° | Zoom {zoomPct:F0}%\n" +
                $"Controls: WASD / Arrows / Click-Ground / Joystick | Scroll or Pinch to Zoom";
        }
    }
}
