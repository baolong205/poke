using PokeMaster.Data;
using PokeMaster.Player;
using UnityEngine;
using UnityEngine.UI;

namespace PokeMaster.UI
{
    /// <summary>
    /// Displays the player's authentic equipped graphic Title Banner (chenghao_*.png)
    /// and cyan Trainer Name floating directly above the 3D player character in overworld cities,
    /// matching the original Pokedaichien game presentation 1:1.
    /// </summary>
    public class PlayerOverheadTitleUI : MonoBehaviour
    {
        private Canvas _worldCanvas;
        private Transform _canvasTf;
        private Image _titleBannerImage;
        private Text _trainerNameText;
        private bool _initialized;

        public void Initialize(Font uiFont)
        {
            if (_initialized)
            {
                Refresh();
                return;
            }
            _initialized = true;

            if (uiFont == null)
                uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvasGo = new GameObject("PlayerOverheadTitleCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvasTf = canvasGo.transform;
            _canvasTf.localPosition = new Vector3(0f, 2.35f, 0f);
            _canvasTf.localScale = Vector3.one * 0.0085f;

            _worldCanvas = canvasGo.AddComponent<Canvas>();
            _worldCanvas.renderMode = RenderMode.WorldSpace;
            _worldCanvas.sortingOrder = 5;

            var cRt = canvasGo.GetComponent<RectTransform>();
            cRt.sizeDelta = new Vector2(360f, 130f);

            // Authentic graphic Title Banner (chenghao_*.png)
            var bannerGo = new GameObject("TitleBanner", typeof(RectTransform), typeof(Image));
            bannerGo.transform.SetParent(canvasGo.transform, false);
            var bRt = bannerGo.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0.5f, 0.5f);
            bRt.anchorMax = new Vector2(0.5f, 0.5f);
            bRt.pivot = new Vector2(0.5f, 0.5f);
            bRt.anchoredPosition = new Vector2(0f, 24f);
            bRt.sizeDelta = new Vector2(300f, 84f);
            _titleBannerImage = bannerGo.GetComponent<Image>();
            _titleBannerImage.preserveAspect = true;
            _titleBannerImage.raycastTarget = false;

            // Cyan Trainer Name underneath title banner
            var nameGo = new GameObject("TrainerName", typeof(RectTransform), typeof(Text));
            nameGo.transform.SetParent(canvasGo.transform, false);
            var nRt = nameGo.GetComponent<RectTransform>();
            nRt.anchorMin = new Vector2(0.5f, 0.5f);
            nRt.anchorMax = new Vector2(0.5f, 0.5f);
            nRt.pivot = new Vector2(0.5f, 0.5f);
            nRt.anchoredPosition = new Vector2(0f, -30f);
            nRt.sizeDelta = new Vector2(340f, 40f);

            _trainerNameText = nameGo.GetComponent<Text>();
            _trainerNameText.font = uiFont;
            _trainerNameText.fontSize = 26;
            _trainerNameText.fontStyle = FontStyle.Bold;
            _trainerNameText.alignment = TextAnchor.MiddleCenter;
            _trainerNameText.color = new Color(0.28f, 0.96f, 0.92f, 1f);
            _trainerNameText.raycastTarget = false;

            var ol = nameGo.AddComponent<Outline>();
            ol.effectColor = new Color(0f, 0f, 0f, 0.95f);
            ol.effectDistance = new Vector2(1.6f, -1.6f);

            AuthenticGameDataManager.OnPlayerStateChanged += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            AuthenticGameDataManager.OnPlayerStateChanged -= Refresh;
        }

        public void Refresh()
        {
            AuthenticGameDataManager.EnsureInitialized();
            var player = AuthenticGameDataManager.Player;

            if (_trainerNameText != null)
                _trainerNameText.text = string.IsNullOrEmpty(player.trainerName) ? "Trainer" : player.trainerName;

            if (_titleBannerImage != null)
            {
                Sprite titleSp = null;
                var titles = AuthenticGameDataManager.CharacterExtra?.titles;
                if (titles != null && player.equippedTitleId > 0)
                {
                    for (int i = 0; i < titles.Length; i++)
                    {
                        if (titles[i] != null && titles[i].id == player.equippedTitleId)
                        {
                            titleSp = AuthenticGameDataManager.GetSprite(titles[i].bannerKey);
                            break;
                        }
                    }
                }
                if (titleSp == null && titles != null)
                {
                    for (int i = 0; i < titles.Length; i++)
                    {
                        if (titles[i] != null && !string.IsNullOrEmpty(titles[i].bannerKey))
                        {
                            titleSp = AuthenticGameDataManager.GetSprite(titles[i].bannerKey);
                            if (titleSp != null) break;
                        }
                    }
                }

                _titleBannerImage.sprite = titleSp;
                _titleBannerImage.enabled = titleSp != null;
            }
        }

        private void LateUpdate()
        {
            if (_canvasTf == null) return;
            float targetY = PlayerMapController.HasPersistedMount ? 3.15f : 2.35f;
            var lp = _canvasTf.localPosition;
            if (!Mathf.Approximately(lp.y, targetY))
                _canvasTf.localPosition = new Vector3(0f, targetY, 0f);

            var cam = Camera.main;
            if (cam != null)
                _canvasTf.rotation = cam.transform.rotation;
        }
    }
}
