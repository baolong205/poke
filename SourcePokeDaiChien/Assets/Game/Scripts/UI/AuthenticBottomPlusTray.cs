using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PokeMaster.UI
{
    /// <summary>
    /// 1:1 Authentic Bottom-Right '+' Expandable Menu Tray reconstructed directly from Pokedaichien
    /// (UI_HT_zhujiemian1_android + UI_HT_zhujiemian_android):
    /// Clicking '+' smoothly spins the '+' wheel and slides out the cyan translucent bar (changtiaodi)
    /// revealing all 9 clickable circular icons: Team, Computer, Enhance, Berry, Base, Guild, Friends,
    /// Achievement, Mission (with authentic red '!' badges and SpriteSwap light states).
    /// </summary>
    public class AuthenticBottomPlusTray : MonoBehaviour
    {
        private struct TrayItemDef
        {
            public string id;
            public string spriteKey;
            public string lightKey;
            public string targetFeatureId;
            public bool hasRedDot;
        }

        private static readonly TrayItemDef[] Items =
        {
            new TrayItemDef { id = "Team",        spriteKey = "tray_team",        lightKey = "tray_team_light",        targetFeatureId = "Team",        hasRedDot = true  },
            new TrayItemDef { id = "Computer",    spriteKey = "tray_computer",    lightKey = "tray_computer_light",    targetFeatureId = "Computer",    hasRedDot = false },
            new TrayItemDef { id = "Enhance",     spriteKey = "tray_enhance",     lightKey = "tray_enhance_light",     targetFeatureId = "Enhance",     hasRedDot = false },
            new TrayItemDef { id = "Berry",       spriteKey = "tray_berry",       lightKey = "tray_berry_light",       targetFeatureId = "Berry",       hasRedDot = false },
            new TrayItemDef { id = "Base",        spriteKey = "tray_base",        lightKey = "tray_base_light",        targetFeatureId = "Base",        hasRedDot = false },
            new TrayItemDef { id = "Guild",       spriteKey = "tray_guild",       lightKey = "tray_guild_light",       targetFeatureId = "Guild",       hasRedDot = false },
            new TrayItemDef { id = "Friends",     spriteKey = "tray_friends",     lightKey = "tray_friends_light",     targetFeatureId = "Friends",     hasRedDot = true  },
            new TrayItemDef { id = "Achievement", spriteKey = "tray_achievement", lightKey = "tray_achievement_light", targetFeatureId = "Achievement", hasRedDot = true  },
            new TrayItemDef { id = "Mission",     spriteKey = "tray_mission",     lightKey = "tray_mission_light",     targetFeatureId = "ActiveQuest", hasRedDot = false },
        };

        private MainGameHUDController _hud;
        private Button _plusButton;
        private RectTransform _plusRt;
        private RectTransform _defaultBottomBar;

        private GameObject _maskViewportGo;
        private RectTransform _slidingBarRt;
        private CanvasGroup _barCanvasGroup;
        private readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

        private bool _isOpen;
        private float _progress;
        private const float AnimSpeed = 4.2f;
        private const float BarWidth = 1110f;
        private const float BarHeight = 118f;

        public bool IsOpen => _isOpen;

        public void Initialize(MainGameHUDController hud, Button plusButton, RectTransform defaultBottomBar)
        {
            _hud = hud;
            _plusButton = plusButton;
            _defaultBottomBar = defaultBottomBar;

            LoadSprites();
            SetupPlusButtonAndTray();
        }

        private void LoadSprites()
        {
            string[] keys =
            {
                "tray_bar_bg", "tray_plus", "tray_plus_light", "tray_redpoint",
                "tray_team", "tray_team_light",
                "tray_computer", "tray_computer_light",
                "tray_enhance", "tray_enhance_light",
                "tray_berry", "tray_berry_light",
                "tray_base", "tray_base_light",
                "tray_guild", "tray_guild_light",
                "tray_friends", "tray_friends_light",
                "tray_achievement", "tray_achievement_light",
                "tray_mission", "tray_mission_light"
            };

            foreach (var k in keys)
            {
                var sp = Resources.Load<Sprite>($"GameData/BottomTray/{k}");
                if (sp == null)
                {
                    var tex = Resources.Load<Texture2D>($"GameData/BottomTray/{k}");
                    if (tex != null)
                        sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                }
                if (sp != null)
                    _sprites[k] = sp;
            }
        }

        private Sprite GetTraySprite(string key) => _sprites.TryGetValue(key, out var sp) ? sp : null;

        private void SetupPlusButtonAndTray()
        {
            if (_plusButton == null) return;
            _plusRt = _plusButton.GetComponent<RectTransform>();
            if (_plusRt == null) return;

            // Ensure '+' button pivots around its exact center so it rotates cleanly like the original game!
            _plusRt.anchorMin = new Vector2(1f, 0f);
            _plusRt.anchorMax = new Vector2(1f, 0f);
            _plusRt.pivot = new Vector2(0.5f, 0.5f);
            _plusRt.sizeDelta = new Vector2(122f, 122f);
            _plusRt.anchoredPosition = new Vector2(-73f, 69f);

            // Apply authentic icon_caidan & icon_caidanlight sprites
            var pImg = _plusButton.GetComponent<Image>();
            var plusSp = GetTraySprite("tray_plus");
            var plusLightSp = GetTraySprite("tray_plus_light");
            if (pImg != null && plusSp != null)
            {
                pImg.sprite = plusSp;
                pImg.preserveAspect = true;
            }
            if (plusSp != null && plusLightSp != null)
            {
                _plusButton.transition = Selectable.Transition.SpriteSwap;
                _plusButton.spriteState = new SpriteState
                {
                    highlightedSprite = plusLightSp,
                    pressedSprite = plusLightSp,
                    selectedSprite = plusSp
                };
            }

            // Build clipped viewport directly to the left of '+' center so the cyan bar slides out from under '+'
            Transform parent = _plusRt.parent;
            _maskViewportGo = new GameObject("AuthenticPlusTrayViewport", typeof(RectTransform), typeof(RectMask2D));
            _maskViewportGo.transform.SetParent(parent, false);
            var vpRt = _maskViewportGo.GetComponent<RectTransform>();
            vpRt.anchorMin = new Vector2(1f, 0f);
            vpRt.anchorMax = new Vector2(1f, 0f);
            vpRt.pivot = new Vector2(1f, 0.5f);
            vpRt.anchoredPosition = new Vector2(-73f, 69f);
            vpRt.sizeDelta = new Vector2(BarWidth + 24f, BarHeight + 32f);

            // Keep '+' button rendered on top of the right end of the cyan bar
            _plusRt.SetAsLastSibling();

            // Sliding Cyan Bar (changtiaodi)
            var barGo = new GameObject("CyanTrayBar", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            barGo.transform.SetParent(_maskViewportGo.transform, false);
            _slidingBarRt = barGo.GetComponent<RectTransform>();
            _slidingBarRt.anchorMin = new Vector2(1f, 0.5f);
            _slidingBarRt.anchorMax = new Vector2(1f, 0.5f);
            _slidingBarRt.pivot = new Vector2(1f, 0.5f);
            _slidingBarRt.sizeDelta = new Vector2(BarWidth, BarHeight);
            _slidingBarRt.anchoredPosition = new Vector2(BarWidth, 0f); // Hidden behind '+' initially

            var barImg = barGo.GetComponent<Image>();
            var barBg = GetTraySprite("tray_bar_bg");
            if (barBg != null)
            {
                barImg.sprite = barBg;
                barImg.color = new Color(1f, 1f, 1f, 0.96f);
                barImg.preserveAspect = false;
            }
            else
            {
                barImg.color = new Color(0.08f, 0.56f, 0.78f, 0.88f);
            }

            _barCanvasGroup = barGo.GetComponent<CanvasGroup>();
            _barCanvasGroup.alpha = 0f;
            _barCanvasGroup.interactable = false;
            _barCanvasGroup.blocksRaycasts = false;

            // Populate all 9 authentic circular buttons left-to-right (Team .. Mission) matching Reference 2 spacing 1:1
            // Left margin = 86px, 9 icons (98px, step 104px -> span 930px), right gap to '+' center = 94px (~33px clean cyan gap before '+' rim!)
            const float iconSize = 98f;
            const float step = 104f;
            const float startX = 86f;
            var redDotSp = GetTraySprite("tray_redpoint");

            for (int i = 0; i < Items.Length; i++)
            {
                var item = Items[i];
                var btnGo = new GameObject($"BtnTray_{item.id}", typeof(RectTransform), typeof(Image), typeof(Button));
                btnGo.transform.SetParent(barGo.transform, false);
                var rt = btnGo.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0f, 0.5f);
                rt.anchorMax = new Vector2(0f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(startX + i * step + iconSize * 0.5f, -1f);
                rt.sizeDelta = new Vector2(iconSize, iconSize);

                var img = btnGo.GetComponent<Image>();
                var normSp = GetTraySprite(item.spriteKey);
                var lightSp = GetTraySprite(item.lightKey);
                if (normSp != null)
                    img.sprite = normSp;
                img.preserveAspect = true;

                var btn = btnGo.GetComponent<Button>();
                btn.targetGraphic = img;
                if (normSp != null && lightSp != null)
                {
                    btn.transition = Selectable.Transition.SpriteSwap;
                    btn.spriteState = new SpriteState
                    {
                        highlightedSprite = lightSp,
                        pressedSprite = lightSp,
                        selectedSprite = normSp
                    };
                }

                GameObject redDotGo = null;
                if (item.hasRedDot && redDotSp != null)
                {
                    redDotGo = new GameObject("RedDot", typeof(RectTransform), typeof(Image));
                    redDotGo.transform.SetParent(btnGo.transform, false);
                    var rRt = redDotGo.GetComponent<RectTransform>();
                    rRt.anchorMin = new Vector2(1f, 1f);
                    rRt.anchorMax = new Vector2(1f, 1f);
                    rRt.pivot = new Vector2(0.5f, 0.5f);
                    rRt.anchoredPosition = new Vector2(-14f, -11f);
                    rRt.sizeDelta = new Vector2(30f, 34f);
                    var rImg = redDotGo.GetComponent<Image>();
                    rImg.sprite = redDotSp;
                    rImg.preserveAspect = true;
                    rImg.raycastTarget = false;
                }

                string capturedTarget = item.targetFeatureId;
                GameObject capturedDot = redDotGo;
                btn.onClick.AddListener(() =>
                {
                    if (capturedDot != null)
                        capturedDot.SetActive(false);
                    if (_hud != null)
                        _hud.OpenFeatureWindow(capturedTarget);
                });
            }

            _maskViewportGo.SetActive(false);
        }

        public void Toggle()
        {
            SetOpen(!_isOpen);
        }

        public void SetOpen(bool open)
        {
            _isOpen = open;
            if (_maskViewportGo != null && open)
                _maskViewportGo.SetActive(true);
            if (_barCanvasGroup != null)
            {
                _barCanvasGroup.interactable = open;
                _barCanvasGroup.blocksRaycasts = open;
            }
            if (_defaultBottomBar != null)
                _defaultBottomBar.gameObject.SetActive(!open);
        }

        private void Update()
        {
            float target = _isOpen ? 1f : 0f;
            if (Mathf.Approximately(_progress, target)) return;

            _progress = Mathf.MoveTowards(_progress, target, Time.unscaledDeltaTime * AnimSpeed);
            // Smooth cubic ease-out for crisp mobile-game snap feel
            float eased = 1f - Mathf.Pow(1f - _progress, 3f);

            // 1. Spin '+' button smoothly 180 degrees around its center (lands upright '+' matching reference 1:1!)
            if (_plusRt != null)
                _plusRt.localRotation = Quaternion.Euler(0f, 0f, -180f * eased);

            // 2. Slide cyan bar smoothly out to the left from behind '+'
            if (_slidingBarRt != null)
                _slidingBarRt.anchoredPosition = new Vector2(Mathf.Lerp(BarWidth, 0f, eased), 0f);

            if (_barCanvasGroup != null)
                _barCanvasGroup.alpha = Mathf.Clamp01(_progress * 1.4f);

            if (!_isOpen && _progress <= 0.001f)
            {
                if (_maskViewportGo != null)
                    _maskViewportGo.SetActive(false);
            }
        }
    }
}
