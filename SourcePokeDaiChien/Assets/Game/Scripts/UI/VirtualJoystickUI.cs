using PokeMaster.Player;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PokeMaster.UI
{
    /// <summary>
    /// Mobile/PC touch & mouse virtual joystick feeding normalized Vector2 into PlayerMapController.
    /// </summary>
    public class VirtualJoystickUI : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [SerializeField] private RectTransform background;
        [SerializeField] private RectTransform handle;
        [SerializeField] private float handleRange = 60f;
        [SerializeField] private PlayerMapController playerController;

        private Canvas _rootCanvas;

        public void Configure(RectTransform bg, RectTransform knob, PlayerMapController player)
        {
            background = bg;
            handle = knob;
            playerController = player;
        }

        private void Awake()
        {
            _rootCanvas = GetComponentInParent<Canvas>();
            if (background == null)
                background = transform as RectTransform;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            OnDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (background == null)
                return;

            UnityEngine.Camera uiCam = (_rootCanvas != null && _rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                ? _rootCanvas.worldCamera
                : null;

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(background, eventData.position, uiCam, out Vector2 localPos))
            {
                Vector2 clamped = Vector2.ClampMagnitude(localPos, handleRange);
                if (handle != null)
                    handle.anchoredPosition = clamped;

                Vector2 norm = handleRange > 0.001f ? clamped / handleRange : Vector2.zero;
                if (playerController != null)
                    playerController.SetJoystickInput(norm);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (handle != null)
                handle.anchoredPosition = Vector2.zero;
            if (playerController != null)
                playerController.SetJoystickInput(Vector2.zero);
        }
    }
}
