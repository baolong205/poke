import re

# 1. Read the generated costumes
with open('Tools/MapExportData/costume_entries_generated.cs', 'r', encoding='utf-8') as f:
    costumes_code = f.read()

# 2. Read TrainerProfileWindow.cs
with open('Assets/Game/Scripts/UI/TrainerProfileWindow.cs', 'r', encoding='utf-8') as f:
    code = f.read()

# 3. Add public string category; to CostumeEntry
pattern_costume_class = r'(\[Serializable\]\s+private class CostumeEntry\s*\{[^}]*public string iconKey;)'
replacement_costume_class = r'\1\n            public string category;'
code, n1 = re.subn(pattern_costume_class, replacement_costume_class, code)
print(f'CostumeEntry class updated: {n1}')

# 4. Replace _costumes array
start_tag = '        private readonly CostumeEntry[] _costumes =\n        {'
end_tag = '        };\n\n        private readonly DollEntry[] _dolls ='

start_idx = code.find(start_tag)
end_idx = code.find(end_tag)

if start_idx >= 0 and end_idx >= 0:
    new_costumes_block = f"        private readonly CostumeEntry[] _costumes =\n        {{\n{costumes_code}\n        }};\n\n        private readonly DollEntry[] _dolls ="
    code = code[:start_idx] + new_costumes_block + code[end_idx + len(end_tag):]
    print('Successfully replaced _costumes array with all 172 entries!')
else:
    print('Failed to locate _costumes block bounds!')

# 5. Replace BuildCostumeOverlay
old_build_start = '        private void BuildCostumeOverlay()'
old_build_end = '        private void RefreshCostumeValues()'

start_overlay_idx = code.find(old_build_start)
end_overlay_idx = code.find(old_build_end)

new_overlay_code = '''        private void BuildCostumeOverlay()
        {
            _costumeOverlay = CreateRect("CostumeTabOverlay", transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(_costumeOverlay, 0f, 0f, 0f, 0f);

            var leftPanel = CreateSlicedPanel("CostumeLeftPanel", _costumeOverlay, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(76f, -20f), new Vector2(568f, 1036f), _spHexPanelBg, Color.white);
            var lpRt = leftPanel.GetComponent<RectTransform>();
            lpRt.pivot = new Vector2(0f, 1f);

            var lblCostumes = CreateText("LblCostumes", lpRt, "Costumes", 28, FontStyle.Normal, TextAnchor.MiddleLeft, Color.white);
            SetTopLeftAnchored(lblCostumes.rectTransform, 26f, -34f, 180f, 44f);

            // "Obtained" Checkbox
            var chk1 = CreatePanel("ChkObtained", lpRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(208f, -28f), new Vector2(40f, 40f), new Color(0.08f, 0.28f, 0.44f, 1f));
            chk1.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
            var tick1 = CreateText("Tick", chk1.transform, "✔", 24, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.25f, 1f, 0.45f));
            Stretch(tick1.rectTransform, 0f, 0f, 0f, 0f);
            _chkObtainedTick = tick1.gameObject;
            var lblObt = CreateText("LblObt", lpRt, "Obtained", 19, FontStyle.Normal, TextAnchor.MiddleLeft, Color.white);
            SetTopLeftAnchored(lblObt.rectTransform, 256f, -34f, 120f, 36f);
            chk1.AddComponent<Button>().onClick.AddListener(() =>
            {
                _filterObtained = !_filterObtained;
                _chkObtainedTick.SetActive(_filterObtained);
            });

            // "Not Obtained" Checkbox
            var chk2 = CreatePanel("ChkNotObtained", lpRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(488f, -28f), new Vector2(40f, 40f), new Color(0.08f, 0.28f, 0.44f, 1f));
            chk2.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
            var lblNotObt = CreateText("LblNotObt", lpRt, "Not Obtai\\nned", 17, FontStyle.Normal, TextAnchor.MiddleLeft, Color.white);
            SetTopLeftAnchored(lblNotObt.rectTransform, 384f, -32f, 100f, 46f);
            var tick2 = CreateText("Tick", chk2.transform, "✔", 24, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.25f, 1f, 0.45f));
            Stretch(tick2.rectTransform, 0f, 0f, 0f, 0f);
            _chkNotObtainedTick = tick2.gameObject;
            _chkNotObtainedTick.SetActive(false);
            chk2.AddComponent<Button>().onClick.AddListener(() =>
            {
                _filterNotObtained = !_filterNotObtained;
                _chkNotObtainedTick.SetActive(_filterNotObtained);
            });

            // Scrollable Viewport & Container for ALL 172 Costumes divided into 6 Categories
            var scrollGo = new GameObject("CostumeScrollView");
            scrollGo.transform.SetParent(lpRt, false);
            var scrollRt = scrollGo.AddComponent<RectTransform>();
            scrollRt.anchorMin = new Vector2(0f, 0f);
            scrollRt.anchorMax = new Vector2(1f, 1f);
            scrollRt.offsetMin = new Vector2(16f, 80f);
            scrollRt.offsetMax = new Vector2(-16f, -92f);

            var scrollMaskImg = scrollGo.AddComponent<Image>();
            scrollMaskImg.color = Color.white;
            var scrollMask = scrollGo.AddComponent<Mask>();
            scrollMask.showMaskGraphic = false;

            var scrollRect = scrollGo.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Elastic;
            scrollRect.elasticity = 0.1f;
            scrollRect.scrollSensitivity = 35f;
            scrollRect.viewport = scrollRt;

            var contentGo = new GameObject("CostumeContent");
            contentGo.transform.SetParent(scrollGo.transform, false);
            var contentRt = contentGo.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0f, 1f);
            contentRt.anchoredPosition = Vector2.zero;

            // 6 Categories required by user:
            // 1. Event Suits
            // 2. Special Suits
            // 3. Master Suit
            // 4. Gym Leader Suit
            // 5. Ordinary Suit
            // 6. Default Suit
            string[] suitCategories = new string[]
            {
                "Event Suits",
                "Special Suits",
                "Master Suit",
                "Gym Leader Suit",
                "Ordinary Suit",
                "Default Suit"
            };

            _costumeCellOutlines.Clear();
            for (int i = 0; i < _costumes.Length; i++)
                _costumeCellOutlines.Add(null);

            float curY = -6f;

            foreach (var catName in suitCategories)
            {
                var indices = new List<int>();
                for (int i = 0; i < _costumes.Length; i++)
                {
                    if (string.Equals(_costumes[i].category, catName, StringComparison.OrdinalIgnoreCase))
                        indices.Add(i);
                }

                if (indices.Count == 0) continue;

                Color bannerCol;
                Color frameCol;
                switch (catName)
                {
                    case "Event Suits":
                        bannerCol = new Color(0.48f, 0.30f, 0.05f, 0.90f);
                        frameCol = new Color(0.96f, 0.72f, 0.22f, 1f);
                        break;
                    case "Special Suits":
                        bannerCol = new Color(0.38f, 0.12f, 0.52f, 0.90f);
                        frameCol = new Color(0.84f, 0.38f, 0.98f, 1f);
                        break;
                    case "Master Suit":
                        bannerCol = new Color(0.48f, 0.10f, 0.16f, 0.90f);
                        frameCol = new Color(0.98f, 0.28f, 0.40f, 1f);
                        break;
                    case "Gym Leader Suit":
                        bannerCol = new Color(0.06f, 0.30f, 0.48f, 0.90f);
                        frameCol = new Color(0.24f, 0.72f, 0.98f, 1f);
                        break;
                    case "Ordinary Suit":
                        bannerCol = new Color(0.08f, 0.38f, 0.22f, 0.90f);
                        frameCol = new Color(0.32f, 0.88f, 0.48f, 1f);
                        break;
                    default: // "Default Suit"
                        bannerCol = new Color(0.16f, 0.26f, 0.38f, 0.90f);
                        frameCol = new Color(0.55f, 0.82f, 0.98f, 1f);
                        break;
                }

                // Section Banner
                var bannerGo = CreatePanel($"Banner_{catName}", contentRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, curY), new Vector2(-16f, 48f), bannerCol);
                bannerGo.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
                var lbl = CreateText("Lbl", bannerGo.transform, catName, 26, FontStyle.Normal, TextAnchor.MiddleCenter, Color.white);
                Stretch(lbl.rectTransform, 0f, 0f, 0f, 0f);

                curY -= (48f + 14f);

                for (int k = 0; k < indices.Count; k++)
                {
                    int idx = indices[k];
                    int col = k % 4;
                    int row = k / 4;
                    var c = _costumes[idx];

                    Vector2 pos = new Vector2(18f + col * 128f, curY - row * 144f);
                    var cellGo = CreatePanel($"CostumeCell_{idx}", contentRt, new Vector2(0f, 1f), new Vector2(0f, 1f), pos, new Vector2(106f, 118f), frameCol);
                    cellGo.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);

                    var innerGo = CreatePanel("Inner", cellGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.12f, 0.16f, 0.24f, 1f));
                    Stretch(innerGo.GetComponent<RectTransform>(), 4f, 4f, -4f, -4f);

                    var iconGo = new GameObject("Portrait");
                    iconGo.transform.SetParent(innerGo.transform, false);
                    Stretch(iconGo.AddComponent<RectTransform>(), 0f, 0f, 0f, 0f);
                    var iconImg = iconGo.AddComponent<Image>();
                    iconImg.sprite = _getSprite(c.iconKey) ?? _getSprite("avatar_player_ash");
                    iconImg.preserveAspect = false;

                    var selOutline = cellGo.AddComponent<Outline>();
                    selOutline.effectColor = new Color(0.38f, 0.96f, 1f, 1f);
                    selOutline.effectDistance = new Vector2(4f, -4f);
                    selOutline.enabled = (idx == _selectedCostumeIdx);
                    _costumeCellOutlines[idx] = selOutline;

                    cellGo.AddComponent<Button>().onClick.AddListener(() =>
                    {
                        _selectedCostumeIdx = idx;
                        RefreshActivePanels();
                    });
                }

                int totalRows = (indices.Count + 3) / 4;
                curY -= totalRows * 144f + 16f;
            }

            float totalContentH = Mathf.Abs(curY) + 20f;
            contentRt.sizeDelta = new Vector2(0f, totalContentH);
            scrollRect.content = contentRt;

            var footerTxt = CreateText("Footer", lpRt, "Owning Costumes can get Attribute Bonus even when not equipped.", 19, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.82f, 0.94f, 1f));
            SetTopLeftAnchored(footerTxt.rectTransform, 20f, -936f, 528f, 70f);

            // Floating Speech Info Bubble above 3D Costume Character's Head (positioned at Y = -58, height = 248 so it never overlaps the 3D character's head!)
            var speechGo = CreateSlicedPanel("CostumeSpeechBox", _costumeOverlay, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(315f, -58f), new Vector2(356f, 248f), _spHexPanelBg, new Color(1f, 1f, 1f, 0.92f));
            speechGo.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
            _txtCostumeSpeech = CreateText("TxtSpeech", speechGo.transform, "", 19, FontStyle.Normal, TextAnchor.MiddleCenter, Color.white);
            _txtCostumeSpeech.lineSpacing = 1.16f;
            Stretch(_txtCostumeSpeech.rectTransform, 16f, 14f, -16f, -14f);

            // Lock + Name + Shard Cost + Yellow Unlock Button below 3D Pedestal
            _txtCostumeNameLock = CreateText("TxtCostumeNameLock", _costumeOverlay, "🔒 <color=#FFF04D>Cynthia</color>", 26, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            SetBottomCentered(_txtCostumeNameLock.rectTransform, 315f, 232f, 280f, 42f);

            var shardRow = CreateRect("ShardRow", _costumeOverlay, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(315f, 174f), new Vector2(220f, 48f));
            var shardIconGo = new GameObject("ShardIcon");
            shardIconGo.transform.SetParent(shardRow, false);
            var siRt = shardIconGo.AddComponent<RectTransform>();
            siRt.anchorMin = new Vector2(0f, 0.5f);
            siRt.anchorMax = new Vector2(0f, 0.5f);
            siRt.pivot = new Vector2(0f, 0.5f);
            siRt.anchoredPosition = new Vector2(20f, 0f);
            siRt.sizeDelta = new Vector2(44f, 44f);
            shardIconGo.AddComponent<Image>().sprite = _getSprite("icon_TupoKa") ?? _getSprite("icon_suipian");

            _txtCostumeShardCount = CreateText("TxtShardCount", shardRow, "0/200", 24, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(1f, 0.36f, 0.22f));
            Stretch(_txtCostumeShardCount.rectTransform, 74f, 0f, 0f, 0f);

            var unlockBtnGo = CreateSlicedPanel("BtnUnlockCostume", _costumeOverlay, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(315f, 68f), new Vector2(182f, 88f), _spYellowBtn, Color.white);
            unlockBtnGo.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 0f);
            _txtCostumeUnlockBtnLabel = CreateText("Lbl", unlockBtnGo.transform, "Unlock", 23, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.52f, 0.34f, 0.08f));
            Stretch(_txtCostumeUnlockBtnLabel.rectTransform, 6f, 6f, -6f, -6f);
            unlockBtnGo.AddComponent<Button>().onClick.AddListener(() =>
            {
                var c = _costumes[_selectedCostumeIdx];
                if (c.unlocked)
                {
                    ShowProfileToast($"Equipped 3D Costume: {c.name}!");
                    return;
                }
                c.shardsHave = Mathf.Min(c.shardsNeed, c.shardsHave + 50);
                if (c.shardsHave >= c.shardsNeed)
                {
                    c.unlocked = true;
                    ShowProfileToast($"Unlocked 3D Costume: {c.name}!");
                }
                else
                {
                    ShowProfileToast($"Added +50 {c.name} Shards ({c.shardsHave}/{c.shardsNeed})");
                }
                RefreshCostumeValues();
            });
        }\n\n'''

if start_overlay_idx >= 0 and end_overlay_idx >= 0:
    code = code[:start_overlay_idx] + new_overlay_code + code[end_overlay_idx:]
    print('Successfully updated BuildCostumeOverlay!')
else:
    print('Failed to locate BuildCostumeOverlay bounds!')

with open('Assets/Game/Scripts/UI/TrainerProfileWindow.cs', 'w', encoding='utf-8') as f:
    f.write(code)

print('Updated TrainerProfileWindow.cs successfully!')
