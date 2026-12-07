using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using PokeMaster.Data;
using UnityEngine;
using UnityEngine.Networking;

namespace PokeMaster.Network
{
    /// <summary>
    /// Live REST API + WebSocket client connecting Unity Game Client <-> Node.js Express Game Server <-> MongoDB.
    /// Synchronizes player profile/currencies/team, live Events created on Web Admin, Announcements, Server Mails,
    /// Shop Goods, Rankings, and World Chat in real time.
    /// </summary>
    public class GameServerClient : MonoBehaviour
    {
        public static GameServerClient Instance { get; private set; }

        [SerializeField] private string apiBaseUrl = "http://localhost:5000/api";
        [SerializeField] private string wsUrl = "ws://localhost:5000/ws";

        public event Action<string> OnServerToastNotification;

        private ClientWebSocket _ws;
        private CancellationTokenSource _wsCts;
        private readonly ConcurrentQueue<string> _incomingWsMessages = new ConcurrentQueue<string>();
        private bool _syncInProgress;
        private bool _syncQueued;
        private float _nextReconnectTime;

        #region Wire Payloads
#pragma warning disable CS0649

        [Serializable]
        private class AuthRequestDto
        {
            public string accountCode;
            public string trainerName;
            public int level;
            public int vipLevel;
            public int diamonds;
            public int gold;
            public int stamina;
            public int maxStamina;
            public int combatPower;
            public string guildName;
        }

        [Serializable]
        private class PlayerServerDto
        {
            public int exp, expMax, expRevision;
            public string[] expMailReceipts;
            public int[] giftedPetIds;
            public string[] petMailReceipts;
            public string _id;
            public string accountCode;
            public string trainerName;
            public int level;
            public int vipLevel;
            public int diamonds;
            public int gold;
            public int stamina;
            public int maxStamina;
            public int arenaCoins;
            public int guildCoins;
            public int flashCoins;
            public string guildName;
            public string[] claimedKeys;
        }

        [Serializable]
        private class BootstrapResponseDto
        {
            public bool ok;
            public PlayerServerDto player;
            public EventCfgDto[] events;
            public LiveAnnouncementDto[] announcements;
            public MailCfgDto[] mails;
            public ShopGoodDto[] shopGoods;
            public LiveLeaderboardEntryDto[] rankings;
            public LiveChatMessageDto[] chat;
        }

        [Serializable]
        private class EventsListWrapper { public EventCfgDto[] events; }
        [Serializable]
        private class AnnouncementsListWrapper { public LiveAnnouncementDto[] announcements; }
        [Serializable]
        private class MailsListWrapper { public MailCfgDto[] mails; }
        [Serializable]
        private class ShopListWrapper { public ShopGoodDto[] shopGoods; }
        [Serializable]
        private class RankingsListWrapper { public LiveLeaderboardEntryDto[] rankings; }
        [Serializable]
        private class ChatListWrapper { public LiveChatMessageDto[] chat; }

        [Serializable]
        private class SyncPlayerRequestDto
        {
            public int exp, expMax, expRevision;
            public string accountCode;
            public string trainerName;
            public int level;
            public int vipLevel;
            public int diamonds;
            public int gold;
            public int stamina;
            public int maxStamina;
            public int arenaCoins;
            public int guildCoins;
            public int flashCoins;
            public int combatPower;
            public string guildName;
            public string[] claimedKeys;
        }

        [Serializable]
        private class ChatPostDto
        {
            public string accountCode;
            public string channel;
            public string senderName;
            public int senderLevel;
            public int senderVip;
            public string message;
        }

        [Serializable]
        private class WsEnvelopeDto
        {
            public string type;
            public string message;
        }

#pragma warning restore CS0649
        #endregion

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (Instance != null) return;
            var go = new GameObject("PokeMaster_GameServerClient");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GameServerClient>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            AuthenticGameDataManager.EnsureInitialized();
        }

        private void Start()
        {
            string savedAcct = PlayerPrefs.GetString("PM_Server_AccountCode", "");
            if (string.IsNullOrEmpty(savedAcct))
            {
                savedAcct = $"PM#{UnityEngine.Random.Range(10000000, 99999999)}";
                PlayerPrefs.SetString("PM_Server_AccountCode", savedAcct);
                PlayerPrefs.Save();
            }
            AuthenticGameDataManager.Player.accountCode = savedAcct;

            StartCoroutine(BootstrapFromServerCoroutine());
            ConnectWebSocket();
        }

        private void Update()
        {
            while (_incomingWsMessages.TryDequeue(out string rawMsg))
            {
                HandleWebSocketMessageOnMainThread(rawMsg);
            }

            if ((_ws == null || _ws.State != WebSocketState.Open && _ws.State != WebSocketState.Connecting) &&
                Time.unscaledTime >= _nextReconnectTime)
            {
                _nextReconnectTime = Time.unscaledTime + 8f;
                StartCoroutine(BootstrapFromServerCoroutine());
                ConnectWebSocket();
            }
        }

        private void OnDestroy()
        {
            DisconnectWebSocket();
        }

        public void SyncPlayerToServer()
        {
            if (!isActiveAndEnabled) return;
            if (_syncInProgress) { _syncQueued = true; return; }
            StartCoroutine(SyncPlayerCoroutine());
        }

        public void RefreshAllFromServer()
        {
            if (!gameObject.activeInHierarchy) return;
            StartCoroutine(BootstrapFromServerCoroutine());
        }

        public void SendChatMessage(string channel, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            var p = AuthenticGameDataManager.Player;
            var msgDto = new LiveChatMessageDto
            {
                _id = Guid.NewGuid().ToString("N"),
                channel = string.IsNullOrEmpty(channel) ? "World" : channel,
                senderName = p.trainerName,
                senderLevel = p.level,
                senderVip = p.vipLevel,
                message = text.Trim(),
                createdAt = DateTime.Now.ToString("HH:mm")
            };
            p.liveChatMessages.Insert(0, msgDto);
            AuthenticGameDataManager.NotifyPlayerStateChanged();

            if (gameObject.activeInHierarchy)
                StartCoroutine(PostChatCoroutine(msgDto));
        }

        private IEnumerator BootstrapFromServerCoroutine()
        {
            var p = AuthenticGameDataManager.Player;
            var reqPayload = new AuthRequestDto
            {
                accountCode = p.accountCode,
                trainerName = p.trainerName,
                level = p.level,
                vipLevel = p.vipLevel,
                diamonds = p.diamonds,
                gold = p.gold,
                stamina = p.stamina,
                maxStamina = p.maxStamina,
                combatPower = p.ComputeTotalCombatPower(),
                guildName = p.guildName
            };

            string jsonBody = JsonUtility.ToJson(reqPayload);
            using var req = new UnityWebRequest($"{apiBaseUrl}/client/bootstrap", "POST");
            byte[] raw = Encoding.UTF8.GetBytes(jsonBody);
            req.uploadHandler = new UploadHandlerRaw(raw);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = 5;

            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                p.isServerConnected = false;
                yield break;
            }

            try
            {
                var res = JsonUtility.FromJson<BootstrapResponseDto>(req.downloadHandler.text);
                if (res != null && res.ok)
                {
                    p.isServerConnected = true;
                    ApplyPlayerDto(res.player);
                    ApplyEvents(res.events);
                    ApplyAnnouncements(res.announcements);
                    ApplyMails(res.mails);
                    ApplyShop(res.shopGoods);
                    ApplyRankings(res.rankings);
                    ApplyChat(res.chat);
                    StartCoroutine(FetchEndpointCoroutine("activities", ApplyLiveActivitiesJson));
                    StartCoroutine(FetchEndpointCoroutine("seven-day-gift", ApplyLiveSevenDayGiftJson));
                    AuthenticGameDataManager.NotifyServerDataSynced();
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GameServerClient] Bootstrap parse warning: {ex.Message}");
            }
        }

        private int _expRevision;
        [Serializable] private class ExpClaimResult { public bool ok; public int level, exp, expMax, expRevision; }
        public void ClaimTrainerExp(string id, Action<bool> done)
        {
            if (pendingPetMails.Add(id)) StartCoroutine(ClaimTrainerExpCoroutine(id, done)); else done?.Invoke(false);
        }
        private IEnumerator ClaimTrainerExpCoroutine(string id, Action<bool> done)
        {
            var p = AuthenticGameDataManager.Player;
            string account = p.accountCode;
            while (_syncInProgress) yield return null;
            // Flush locally earned quest EXP before applying the server-side reward.
            yield return SyncPlayerCoroutine();
            using var req = new UnityWebRequest($"{apiBaseUrl}/client/exp-mails/{id}/claim", "POST");
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(new AuthRequestDto { accountCode = account })));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json"); req.timeout = 15;
            yield return req.SendWebRequest();
            pendingPetMails.Remove(id);
            var res = req.result == UnityWebRequest.Result.Success ? JsonUtility.FromJson<ExpClaimResult>(req.downloadHandler.text) : null;
            bool ok = res != null && res.ok && res.expMax > 0 && AuthenticGameDataManager.Player.accountCode == account;
            if (ok) {
                p.claimedKeys.Add("SrvMail_" + id);
                if (res.expRevision >= _expRevision) { _expRevision = res.expRevision; p.level = res.level; p.exp = res.exp; p.expMax = res.expMax; }
                AuthenticGameDataManager.NotifyPlayerStateChanged();
            }
            done?.Invoke(ok);
        }

        [Serializable] private class PetClaimResult { public bool ok; public int petId; }
        private readonly HashSet<string> pendingPetMails = new HashSet<string>();
        public void ClaimGiftPet(string mailId, Action<bool> done)
        {
            if (pendingPetMails.Add(mailId)) StartCoroutine(ClaimGiftPetCoroutine(mailId, done)); else done?.Invoke(false);
        }
        private IEnumerator ClaimGiftPetCoroutine(string mailId, Action<bool> done)
        {
            var account = AuthenticGameDataManager.Player.accountCode;
            using var req = new UnityWebRequest($"{apiBaseUrl}/client/pet-mails/{mailId}/claim", "POST");
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(new AuthRequestDto { accountCode = account })));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = 15;
            yield return req.SendWebRequest();
            pendingPetMails.Remove(mailId);
            var result = req.result == UnityWebRequest.Result.Success ? JsonUtility.FromJson<PetClaimResult>(req.downloadHandler.text) : null;
            bool ok = result != null && result.ok && result.petId > 0 && AuthenticGameDataManager.Player.accountCode == account;
            if (ok)
            {
                AuthenticGameDataManager.Player.claimedKeys.Add("SrvMail_" + mailId);
                AuthenticGameDataManager.UnlockOwnedPokemon(result.petId);
            }
            done?.Invoke(ok);
        }

        private IEnumerator SyncPlayerCoroutine()
        {
            _syncInProgress = true;
            var p = AuthenticGameDataManager.Player;
            var claimedArr = new string[p.claimedKeys.Count];
            p.claimedKeys.CopyTo(claimedArr);

            var payload = new SyncPlayerRequestDto
            {
                exp = p.exp, expMax = p.expMax, expRevision = _expRevision,
                accountCode = p.accountCode,
                trainerName = p.trainerName,
                level = p.level,
                vipLevel = p.vipLevel,
                diamonds = p.diamonds,
                gold = p.gold,
                stamina = p.stamina,
                maxStamina = p.maxStamina,
                arenaCoins = p.arenaCoins,
                guildCoins = p.guildCoins,
                flashCoins = p.flashCoins,
                combatPower = p.ComputeTotalCombatPower(),
                guildName = p.guildName,
                claimedKeys = claimedArr
            };

            using var req = new UnityWebRequest($"{apiBaseUrl}/client/sync", "POST");
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(payload)));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = 5;

            yield return req.SendWebRequest();
            _syncInProgress = false;
            if (_syncQueued) { _syncQueued = false; SyncPlayerToServer(); }
        }

        private IEnumerator PostChatCoroutine(LiveChatMessageDto msg)
        {
            var payload = new ChatPostDto
            {
                accountCode = AuthenticGameDataManager.Player.accountCode,
                channel = msg.channel,
                senderName = msg.senderName,
                senderLevel = msg.senderLevel,
                senderVip = msg.senderVip,
                message = msg.message
            };
            using var req = new UnityWebRequest($"{apiBaseUrl}/client/chat", "POST");
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(payload)));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = 5;
            yield return req.SendWebRequest();
        }

        private IEnumerator FetchEndpointCoroutine(string endpoint, Action<string> onJson)
        {
            using var req = UnityWebRequest.Get($"{apiBaseUrl}/{endpoint}");
            req.timeout = 5;
            yield return req.SendWebRequest();
            if (req.result == UnityWebRequest.Result.Success && !string.IsNullOrEmpty(req.downloadHandler.text))
            {
                onJson?.Invoke(req.downloadHandler.text);
            }
        }

        private void ConnectWebSocket()
        {
            DisconnectWebSocket();
            _wsCts = new CancellationTokenSource();
            _ws = new ClientWebSocket();
            _ = RunWebSocketLoopAsync(_ws, _wsCts.Token);
        }

        private void DisconnectWebSocket()
        {
            try
            {
                _wsCts?.Cancel();
                _wsCts?.Dispose();
                _wsCts = null;
                _ws?.Dispose();
                _ws = null;
            }
            catch { }
        }

        private async Task RunWebSocketLoopAsync(ClientWebSocket socket, CancellationToken ct)
        {
            try
            {
                await socket.ConnectAsync(new Uri(wsUrl), ct);
                byte[] buffer = new byte[16384];
                var sb = new StringBuilder();

                while (socket.State == WebSocketState.Open && !ct.IsCancellationRequested)
                {
                    var seg = new ArraySegment<byte>(buffer);
                    WebSocketReceiveResult result = await socket.ReceiveAsync(seg, ct);
                    if (result.MessageType == WebSocketMessageType.Close)
                        break;
                    sb.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                    if (result.EndOfMessage)
                    {
                        _incomingWsMessages.Enqueue(sb.ToString());
                        sb.Clear();
                    }
                }
            }
            catch
            {
                // Server offline or restarting; Update() will retry seamlessly
            }
        }

        private void HandleWebSocketMessageOnMainThread(string rawJson)
        {
            if (string.IsNullOrEmpty(rawJson)) return;
            try
            {
                var env = JsonUtility.FromJson<WsEnvelopeDto>(rawJson);
                if (env == null || string.IsNullOrEmpty(env.type)) return;

                switch (env.type)
                {
                    case "seven_day_gift_updated":
                        StartCoroutine(FetchEndpointCoroutine("seven-day-gift", txt =>
                        {
                            ApplyLiveSevenDayGiftJson(txt);
                            if (!string.IsNullOrEmpty(env.message))
                                OnServerToastNotification?.Invoke(env.message);
                        }));
                        break;

                    case "activities_updated":
                        StartCoroutine(FetchEndpointCoroutine("activities", txt =>
                        {
                            ApplyLiveActivitiesJson(txt);
                            if (!string.IsNullOrEmpty(env.message))
                                OnServerToastNotification?.Invoke(env.message);
                        }));
                        break;

                    case "events_updated":
                        StartCoroutine(FetchEndpointCoroutine("events", txt =>
                        {
                            var w = JsonUtility.FromJson<EventsListWrapper>(txt);
                            ApplyEvents(w?.events);
                            AuthenticGameDataManager.NotifyServerDataSynced();
                            if (!string.IsNullOrEmpty(env.message))
                                OnServerToastNotification?.Invoke(env.message);
                        }));
                        break;

                    case "announcements_updated":
                        StartCoroutine(FetchEndpointCoroutine("announcements", txt =>
                        {
                            var w = JsonUtility.FromJson<AnnouncementsListWrapper>(txt);
                            ApplyAnnouncements(w?.announcements);
                            AuthenticGameDataManager.NotifyServerDataSynced();
                            if (!string.IsNullOrEmpty(env.message))
                                OnServerToastNotification?.Invoke(env.message);
                        }));
                        break;

                    case "mails_updated":
                        StartCoroutine(FetchEndpointCoroutine($"mails?accountCode={UnityWebRequest.EscapeURL(AuthenticGameDataManager.Player.accountCode)}", txt =>
                        {
                            var w = JsonUtility.FromJson<MailsListWrapper>(txt);
                            ApplyMails(w?.mails);
                            AuthenticGameDataManager.NotifyServerDataSynced();
                            if (!string.IsNullOrEmpty(env.message))
                                OnServerToastNotification?.Invoke(env.message);
                        }));
                        break;

                    case "shop_updated":
                        StartCoroutine(FetchEndpointCoroutine("shop", txt =>
                        {
                            var w = JsonUtility.FromJson<ShopListWrapper>(txt);
                            ApplyShop(w?.shopGoods);
                            AuthenticGameDataManager.NotifyServerDataSynced();
                        }));
                        break;

                    case "player_updated":
                    case "rankings_updated":
                        StartCoroutine(BootstrapFromServerCoroutine());
                        if (!string.IsNullOrEmpty(env.message))
                            OnServerToastNotification?.Invoke(env.message);
                        break;

                    case "chat_message":
                        StartCoroutine(FetchEndpointCoroutine("chat", txt =>
                        {
                            var w = JsonUtility.FromJson<ChatListWrapper>(txt);
                            ApplyChat(w?.chat);
                            AuthenticGameDataManager.NotifyServerDataSynced();
                        }));
                        break;
                }
            }
            catch { }
        }

        private static void ApplyLiveSevenDayGiftJson(string rawJson)
        {
            if (string.IsNullOrEmpty(rawJson)) return;
            AuthenticGameDataManager.LiveSevenDayGiftJson = rawJson;
            AuthenticGameDataManager.NotifyServerDataSynced();
        }

        private static void ApplyLiveActivitiesJson(string rawJson)
        {
            if (string.IsNullOrEmpty(rawJson)) return;
            AuthenticGameDataManager.LiveActivitiesJson = rawJson;
            AuthenticGameDataManager.NotifyServerDataSynced();
        }

        private void ApplyPlayerDto(PlayerServerDto dto)
        {
            if (dto == null) return;
            var p = AuthenticGameDataManager.Player;
            p.playerId = dto._id ?? p.playerId;
            if (dto.giftedPetIds != null) foreach (var id in dto.giftedPetIds) if (id > 0) p.ownedPetIds.Add(id);
            if (dto.petMailReceipts != null) foreach (var id in dto.petMailReceipts) p.claimedKeys.Add("SrvMail_" + id);
            if (!string.IsNullOrEmpty(dto.trainerName)) p.trainerName = dto.trainerName;
            if (dto.expMailReceipts != null) foreach (var id in dto.expMailReceipts) p.claimedKeys.Add("SrvMail_" + id);
            if (dto.expRevision >= _expRevision) {
                if (dto.level > 0) p.level = dto.level;
                if (dto.expMax > 0) { p.exp = dto.exp; p.expMax = dto.expMax; }
                _expRevision = dto.expRevision;
            }
            p.vipLevel = Mathf.Max(0, dto.vipLevel);
            p.diamonds = Mathf.Max(0, dto.diamonds);
            p.gold = Mathf.Max(0, dto.gold);
            if (dto.stamina >= 0) p.stamina = dto.stamina;
            if (dto.maxStamina > 0) p.maxStamina = dto.maxStamina;
            if (dto.arenaCoins > 0) p.arenaCoins = dto.arenaCoins;
            if (dto.guildCoins > 0) p.guildCoins = dto.guildCoins;
            if (dto.flashCoins > 0) p.flashCoins = dto.flashCoins;
            if (!string.IsNullOrEmpty(dto.guildName)) p.guildName = dto.guildName;
            if (dto.claimedKeys != null)
            {
                foreach (var k in dto.claimedKeys)
                    if (!string.IsNullOrEmpty(k)) p.claimedKeys.Add(k);
            }
        }

        private static void ApplyEvents(EventCfgDto[] arr)
        {
            var list = AuthenticGameDataManager.Player.liveServerEvents;
            list.Clear();
            if (arr == null) return;
            for (int i = 0; i < arr.Length; i++)
                if (arr[i] != null && arr[i].isActive)
                    list.Add(arr[i]);
        }

        private static void ApplyAnnouncements(LiveAnnouncementDto[] arr)
        {
            var list = AuthenticGameDataManager.Player.liveAnnouncements;
            list.Clear();
            if (arr == null) return;
            for (int i = 0; i < arr.Length; i++)
                if (arr[i] != null && arr[i].active)
                    list.Add(arr[i]);
        }

        private static void ApplyMails(MailCfgDto[] arr)
        {
            var list = AuthenticGameDataManager.Player.liveServerMails;
            list.Clear();
            if (arr == null) return;
            for (int i = 0; i < arr.Length; i++)
                if (arr[i] != null)
                    list.Add(arr[i]);
        }

        private static void ApplyShop(ShopGoodDto[] arr)
        {
            var list = AuthenticGameDataManager.Player.liveServerShopGoods;
            list.Clear();
            if (arr == null) return;
            for (int i = 0; i < arr.Length; i++)
                if (arr[i] != null)
                    list.Add(arr[i]);
        }

        private static void ApplyRankings(LiveLeaderboardEntryDto[] arr)
        {
            var list = AuthenticGameDataManager.Player.liveLeaderboard;
            list.Clear();
            if (arr == null) return;
            for (int i = 0; i < arr.Length; i++)
                if (arr[i] != null)
                    list.Add(arr[i]);
        }

        private static void ApplyChat(LiveChatMessageDto[] arr)
        {
            var list = AuthenticGameDataManager.Player.liveChatMessages;
            list.Clear();
            if (arr == null) return;
            for (int i = 0; i < arr.Length; i++)
                if (arr[i] != null)
                    list.Add(arr[i]);
        }
    }
}
