using System;
using System.Collections.Generic;
using PokeMaster.Data;
using PokeMaster.Network;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PokeMaster.UI
{
    /// <summary>
    /// Authentic Original Game Bottom-Screen NPC Dialogue & Quest Interaction Overlay.
    /// Triggered when clicking any 3D Story NPC in Neo Town (ResearchLab) or Hector City (CenterCity).
    /// Displays authentic NPC portraits, dialogues, and Main/Branch/Loop quests from story_quests_database.json.
    /// </summary>
    public class StoryNpcDialogueUI : MonoBehaviour
    {
        public static StoryNpcDialogueUI Instance { get; private set; }

        private MainGameHUDController _hud;
        private Font _font;
        private GameObject _panelRoot;
        private Image _npcPortraitImg;
        private Text _npcNameText;
        private Text _dialogueBodyText;
        private RectTransform _questButtonsRoot;

        public void Initialize(MainGameHUDController hud, Font font)
        {
            Instance = this;
            _hud = hud;
            _font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildOverlayUI();
            _panelRoot.SetActive(false);
        }

        private void Update()
        {
            if (Camera.main == null) return;

            bool clicked = false;
            Vector2 screenPos = Vector2.zero;

            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                    return;
                clicked = true;
                screenPos = Mouse.current.position.ReadValue();
            }
            else if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
            {
                int tid = Touchscreen.current.primaryTouch.touchId.ReadValue();
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(tid))
                    return;
                clicked = true;
                screenPos = Touchscreen.current.primaryTouch.position.ReadValue();
            }

            if (!clicked) return;

            Ray ray = Camera.main.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out RaycastHit hit, 120f))
            {
                var npcComp = hit.collider.GetComponentInParent<Map.StoryNpcInteractable>();
                if (npcComp != null)
                {
                    npcComp.PlayTalkAnimation();
                    OpenNpcDialogue(npcComp.NpcId, npcComp.MeshName, npcComp.FallbackDisplayName);
                }
            }
        }

        public void OpenNpcDialogue(int npcId, string meshName, string fallbackName = "")
        {
            AuthenticGameDataManager.EnsureInitialized();
            CityNpcDto npc = AuthenticGameDataManager.FindNpcByMeshOrId(npcId, meshName);

            string displayName = npc != null && !string.IsNullOrEmpty(npc.name)
                ? npc.name
                : (!string.IsNullOrEmpty(fallbackName) ? fallbackName : FormatMeshDisplayName(meshName));

            string defaultLine = npc != null && !string.IsNullOrEmpty(npc.defaultDialogue)
                ? npc.defaultDialogue
                : "Welcome, Trainer! Keep training your Pokémon and exploring the Hytac region!";

            Sprite portSp = (npc != null ? AuthenticGameDataManager.GetSprite(npc.iconKey) : null)
                            ?? _hud.GetSprite($"fashion_avatar_{meshName}")
                            ?? _hud.GetSprite("avatar_player_ash");

            _npcPortraitImg.sprite = portSp;
            _npcPortraitImg.enabled = portSp != null;
            _npcNameText.text = displayName;
            _dialogueBodyText.text = defaultLine;

            // Gather authentic quests associated with this NPC
            var matchedQuests = new List<StoryQuestDto>();
            var allQuests = AuthenticGameDataManager.StoryQuests.quests;
            if (allQuests != null)
            {
                int matchId = npc != null ? npc.id : npcId;
                for (int i = 0; i < allQuests.Length && matchedQuests.Count < 4; i++)
                {
                    var q = allQuests[i];
                    if (q == null) continue;
                    if ((matchId > 0 && (q.startNpcId == matchId || q.endNpcId == matchId)) ||
                        (!string.IsNullOrEmpty(displayName) &&
                         (string.Equals(q.startNpcName, displayName, StringComparison.OrdinalIgnoreCase) ||
                          string.Equals(q.endNpcName, displayName, StringComparison.OrdinalIgnoreCase))))
                    {
                        matchedQuests.Add(q);
                    }
                }
            }

            RebuildQuestChoiceButtons(matchedQuests);
            _panelRoot.SetActive(true);
        }

        private void RebuildQuestChoiceButtons(List<StoryQuestDto> quests)
        {
            for (int i = _questButtonsRoot.childCount - 1; i >= 0; i--)
                Destroy(_questButtonsRoot.GetChild(i).gameObject);

            var p = AuthenticGameDataManager.Player;
            float y = 0f;

            for (int i = 0; i < quests.Count; i++)
            {
                var q = quests[i];
                string claimKey = $"Quest_{q.id}";
                bool done = p.claimedKeys.Contains(claimKey);
                string tag = q.questType == "Main" ? "<color=#FFD94D>[Main]</color>" : $"<color=#63E6FF>[{q.questType}]</color>";
                string status = done ? " <color=#7EE787>(Completed)</color>" : "";

                var btnGo = new GameObject($"NpcQuestBtn_{i}");
                btnGo.transform.SetParent(_questButtonsRoot, false);
                var rt = btnGo.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(0f, y);
                rt.sizeDelta = new Vector2(0f, 44f);
                y -= 50f;

                var img = btnGo.AddComponent<Image>();
                img.sprite = _hud.GetSprite(done ? "button_blue01" : "button_blue02");
                img.color = done ? new Color(0.55f, 0.68f, 0.78f, 0.9f) : new Color(0.22f, 0.78f, 0.96f, 0.96f);

                var btn = btnGo.AddComponent<Button>();
                var captured = q;
                btn.onClick.AddListener(() => OnSelectNpcQuest(captured));

                var lbl = CreateText(btnGo.transform, $"{tag} {q.questName}{status}", 16, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
                lbl.rectTransform.anchorMin = Vector2.zero;
                lbl.rectTransform.anchorMax = Vector2.one;
                lbl.rectTransform.offsetMin = new Vector2(14f, 2f);
                lbl.rectTransform.offsetMax = new Vector2(-14f, -2f);
            }

            // Goodbye button
            var closeBtnGo = new GameObject("BtnGoodbye");
            closeBtnGo.transform.SetParent(_questButtonsRoot, false);
            var crt = closeBtnGo.AddComponent<RectTransform>();
            crt.anchorMin = new Vector2(0f, 1f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.anchoredPosition = new Vector2(0f, y);
            crt.sizeDelta = new Vector2(0f, 42f);

            var cimg = closeBtnGo.AddComponent<Image>();
            cimg.sprite = _hud.GetSprite("button_blue01");
            cimg.color = new Color(0.85f, 0.65f, 0.25f, 0.95f);
            closeBtnGo.AddComponent<Button>().onClick.AddListener(() => _panelRoot.SetActive(false));

            var clbl = CreateText(closeBtnGo.transform, "Leave Conversation", 16, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            clbl.rectTransform.anchorMin = Vector2.zero;
            clbl.rectTransform.anchorMax = Vector2.one;
            clbl.rectTransform.offsetMin = Vector2.zero;
            clbl.rectTransform.offsetMax = Vector2.zero;
        }

        private void OnSelectNpcQuest(StoryQuestDto q)
        {
            var p = AuthenticGameDataManager.Player;
            string claimKey = $"Quest_{q.id}";
            bool alreadyDone = p.claimedKeys.Contains(claimKey);

            string line = !string.IsNullOrEmpty(q.npcAcceptLine) ? q.npcAcceptLine
                : (!string.IsNullOrEmpty(q.npcFinishLine) ? q.npcFinishLine
                : (!string.IsNullOrEmpty(q.questDesc) ? q.questDesc : q.goalDesc));

            if (!string.IsNullOrEmpty(q.playerAcceptLine))
                line += $"\n\n<color=#8CE8FF>{p.trainerName}:</color> \"{q.playerAcceptLine}\"";

            if (!string.IsNullOrEmpty(q.goalDesc))
                line += $"\n<color=#FFD94D>Objective:</color> {q.goalDesc}";

            if (!alreadyDone)
            {
                p.claimedKeys.Add(claimKey);
                int gainGold = q.gold > 0 ? q.gold : 5000;
                int gainDia = q.rmb > 0 ? q.rmb : 25;
                int gainExp = q.exp > 0 ? q.exp : 120;
                p.gold += gainGold;
                p.diamonds += gainDia;
                p.exp += gainExp;
                while (p.exp >= p.expMax)
                {
                    p.exp -= p.expMax;
                    p.level++;
                    p.expMax = 200 + p.level * 80;
                }
                line += $"\n<color=#7EE787>Quest Accepted & Rewarded: +{gainGold:N0} Gold, +{gainDia} Diamonds, +{gainExp} EXP{(string.IsNullOrEmpty(q.rewardSummary) ? "" : ", " + q.rewardSummary)}</color>";
                AuthenticGameDataManager.NotifyPlayerStateChanged();
                GameServerClient.Instance?.SyncPlayerToServer();
            }

            _dialogueBodyText.text = line;
        }

        private void BuildOverlayUI()
        {
            _panelRoot = new GameObject("StoryNpcDialogueOverlay");
            _panelRoot.transform.SetParent(transform, false);
            var rootRt = _panelRoot.AddComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            var backdrop = _panelRoot.AddComponent<Image>();
            backdrop.color = new Color(0f, 0f, 0f, 0.38f);
            _panelRoot.AddComponent<Button>().onClick.AddListener(() => _panelRoot.SetActive(false));

            var boxGo = new GameObject("DialogueBox");
            boxGo.transform.SetParent(_panelRoot.transform, false);
            var brt = boxGo.AddComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 0f);
            brt.anchorMax = new Vector2(0.5f, 0f);
            brt.pivot = new Vector2(0.5f, 0f);
            brt.anchoredPosition = new Vector2(0f, 24f);
            brt.sizeDelta = new Vector2(1540f, 310f);

            var boxImg = boxGo.AddComponent<Image>();
            boxImg.sprite = _hud.GetSprite("changtiaodi");
            boxImg.color = new Color(0.06f, 0.12f, 0.22f, 0.96f);
            var boxOut = boxGo.AddComponent<Outline>();
            boxOut.effectColor = new Color(0.28f, 0.82f, 0.98f, 0.9f);
            boxOut.effectDistance = new Vector2(2f, -2f);

            // Portrait Frame
            var portFrameGo = new GameObject("NpcPortraitFrame");
            portFrameGo.transform.SetParent(boxGo.transform, false);
            var pfrt = portFrameGo.AddComponent<RectTransform>();
            pfrt.anchorMin = new Vector2(0f, 0.5f);
            pfrt.anchorMax = new Vector2(0f, 0.5f);
            pfrt.pivot = new Vector2(0f, 0.5f);
            pfrt.anchoredPosition = new Vector2(24f, 0f);
            pfrt.sizeDelta = new Vector2(220f, 220f);
            var pfImg = portFrameGo.AddComponent<Image>();
            pfImg.sprite = AuthenticGameDataManager.GetSprite("daojukuang_5") ?? _hud.GetSprite("kuang_touxiang");

            var portGo = new GameObject("Portrait");
            portGo.transform.SetParent(portFrameGo.transform, false);
            var prt = portGo.AddComponent<RectTransform>();
            prt.anchorMin = Vector2.zero;
            prt.anchorMax = Vector2.one;
            prt.offsetMin = new Vector2(12f, 12f);
            prt.offsetMax = new Vector2(-12f, -12f);
            _npcPortraitImg = portGo.AddComponent<Image>();
            _npcPortraitImg.preserveAspect = true;

            // Name Plate
            var namePlateGo = new GameObject("NamePlate");
            namePlateGo.transform.SetParent(boxGo.transform, false);
            var nprt = namePlateGo.AddComponent<RectTransform>();
            nprt.anchorMin = new Vector2(0f, 1f);
            nprt.anchorMax = new Vector2(0f, 1f);
            nprt.pivot = new Vector2(0f, 1f);
            nprt.anchoredPosition = new Vector2(268f, -18f);
            nprt.sizeDelta = new Vector2(440f, 44f);
            var npImg = namePlateGo.AddComponent<Image>();
            npImg.sprite = _hud.GetSprite("pdx_name_plate") ?? _hud.GetSprite("button_blue02");
            npImg.color = new Color(0.14f, 0.42f, 0.72f, 0.95f);

            _npcNameText = CreateText(namePlateGo.transform, "NPC", 22, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(1f, 0.90f, 0.42f));
            _npcNameText.rectTransform.anchorMin = Vector2.zero;
            _npcNameText.rectTransform.anchorMax = Vector2.one;
            _npcNameText.rectTransform.offsetMin = new Vector2(16f, 2f);
            _npcNameText.rectTransform.offsetMax = new Vector2(-12f, -2f);

            // Dialogue Text
            _dialogueBodyText = CreateText(boxGo.transform, "", 20, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.93f, 0.97f, 1f));
            var drt = _dialogueBodyText.rectTransform;
            drt.anchorMin = new Vector2(0f, 0f);
            drt.anchorMax = new Vector2(1f, 1f);
            drt.offsetMin = new Vector2(272f, 22f);
            drt.offsetMax = new Vector2(-460f, -74f);

            // Right Quest Choices Column
            var qColGo = new GameObject("QuestChoices");
            qColGo.transform.SetParent(boxGo.transform, false);
            _questButtonsRoot = qColGo.AddComponent<RectTransform>();
            _questButtonsRoot.anchorMin = new Vector2(1f, 0f);
            _questButtonsRoot.anchorMax = new Vector2(1f, 1f);
            _questButtonsRoot.pivot = new Vector2(1f, 0.5f);
            _questButtonsRoot.anchoredPosition = new Vector2(-22f, 0f);
            _questButtonsRoot.sizeDelta = new Vector2(415f, -36f);
        }

        private Text CreateText(Transform parent, string content, int size, FontStyle style, TextAnchor align, Color color)
        {
            var go = new GameObject("Txt");
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.text = content;
            t.fontSize = size;
            t.fontStyle = style;
            t.alignment = align;
            t.color = color;
            t.supportRichText = true;
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(1.2f, -1.2f);
            return t;
        }

        private static string FormatMeshDisplayName(string meshName)
        {
            if (string.IsNullOrEmpty(meshName)) return "Town Resident";
            return meshName.Replace("HT_NPC_", "").Replace("HT_ZJ_", "").Replace("_", " ");
        }
    }
}
