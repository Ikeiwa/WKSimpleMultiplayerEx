global using IDType = ulong;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using HarmonyLib;
using Steamworks;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using WKMPMod.Components;
using WKMPMod.Core;
using WKMPMod.Data;
using WKMPMod.NetWork;
using WKMPMod.RemotePlayers;
using WKMPMod.Util;

namespace WKSimpleMultiplayerEx;

public class ChatBox : MonoBehaviour
{
    private bool _chatVisible;
    private GameObject _chatObj;
    private TMP_InputField _inputField;
    private TextMeshProUGUI _title;
    private ScrollRect _historyScrollRect;
    private TextMeshProUGUI _chatText;
    private GraphicRaycaster _raycaster;
    private Image[] _chatBackgrounds;
    private Mask _chatMask;
    private float _chatTimer;

    private const float minMsgDuration = 2f;
    private const float maxMsgDuration = 10f;
    private const float letterPerSecond = 4f;
    
    private void Start()
    {
        ModLogger.Info("Initializing ChatBox");
        MPPacketRouter.RegisterRoute((PacketType)65, HandleBroadcastMessage);
        
        SceneManager.sceneLoaded += SceneManagerOnSceneLoaded;
    }

    private void SceneManagerOnSceneLoaded(Scene scene, LoadSceneMode loadMode)
    {
        if (!CommandConsole.instance) return;

        BuildChat();
    }

    private void BuildChat()
    {
        if(_chatObj) return;
        _chatVisible = false;
        _chatObj = new GameObject("ChatCanvas");
        
        var chatCanvas = _chatObj.AddComponent<Canvas>();
        chatCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        chatCanvas.sortingOrder = -1;
        
        _chatObj.AddComponent<CanvasScaler>();
        _raycaster = _chatObj.AddComponent<GraphicRaycaster>();
        _raycaster.enabled = false;
        
        var scaler = _chatObj.AddComponent<UI_CanvasScaler>();
        scaler.minResolution = 0;
        scaler.maxResolution = 6000;
        scaler.minScale = 0;
        scaler.maxScale = 4.5f;
        scaler.scaleCurve = AnimationCurve.Linear(0, 0, 1, 1);
        
        var chatCopy = Instantiate(CommandConsole.instance.consoleUI);
        chatCopy.SetActive(true);
        chatCopy.transform.SetParent(_chatObj.transform, true);
        var chatTransform = chatCopy.transform as RectTransform;
        
        chatTransform.anchorMin = Vector2.zero;
        chatTransform.anchorMax = Vector2.zero;
        chatTransform.pivot = Vector2.zero;
        chatTransform.sizeDelta = new Vector2(500f, 300f);
        chatTransform.anchoredPosition = new Vector2(20, 20);
        
        _inputField = chatCopy.GetComponentsInChildren<TMP_InputField>().FirstOrDefault(i => i.transform.parent == chatCopy.transform && i.enabled);
        _inputField.onSubmit.AddListener(InputFieldSubmit);
        
        _historyScrollRect = chatCopy.GetComponentInChildren<ScrollRect>();
        _chatBackgrounds = chatCopy.GetComponentsInChildren<Image>().Where(i => i.enabled && i.GetComponent<Mask>() == null).ToArray();
        _chatMask = _historyScrollRect.viewport.GetComponent<Mask>();
        
        _title = chatCopy.GetComponentsInChildren<TextMeshProUGUI>().FirstOrDefault(t => t.transform.parent == chatCopy.transform);
        if (_title)
            _title.text = "Chat";
        
        _chatText = chatCopy.GetComponentsInChildren<TextMeshProUGUI>().FirstOrDefault(t => t.transform.IsChildOf(_historyScrollRect.transform));
        Destroy(_chatText.gameObject.GetComponent<TMP_InputField>());
        RefreshChatVisual();
    }

    private void LateUpdate()
    {
        if(!_chatObj) return;
        
        if ((Input.GetKeyDown(ModConfig.ChatBoxKey.Value) && !_chatVisible) || (Input.GetKeyDown(KeyCode.Escape) && _chatVisible))
        {
            ToggleChat();
        }
        
        if (_chatVisible && (CommandConsole.IsConsoleVisible() || CL_GameManager.gMan.isPaused))
        {
            _chatVisible = false;
            RefreshChatVisual();
        }

        if (_chatVisible)
            _chatText.alpha = 1;
        else
        {
            _chatTimer -= Time.deltaTime;
            _chatText.alpha = Mathf.Clamp(_chatTimer, 0f, 1f);
        }
    }

    private void ToggleChat()
    {
        if (!_chatObj) return;
        if(CommandConsole.IsConsoleVisible() && !_chatVisible) return;
        if (CL_GameManager.gMan.isPaused && !_chatVisible) return;
        
        _chatVisible = !_chatVisible;
        RefreshChatVisual();
        
        if (_chatVisible)
        {
            Cursor.lockState = CursorLockMode.None;
            CL_GameManager.showCursor = true;
            CL_GameManager.gMan.canPause = false;
            _inputField.ActivateInputField();
            if (_chatObj.activeInHierarchy)
                StartCoroutine(WaitForScrollToBottom());
        }
        else if (!CL_GameManager.isDead() && !CL_GameManager.gMan.isPaused)
        {
            Cursor.lockState = CursorLockMode.Locked;
            CL_GameManager.showCursor = false;
            CL_GameManager.gMan.canPause = true;
        }
        CL_GameManager.gMan.lockPlayerInput = _chatVisible;
    }

    private void RefreshChatVisual()
    {
        _raycaster.enabled = _chatVisible;
        _inputField.gameObject.SetActive(_chatVisible);
        _title.gameObject.SetActive(_chatVisible);
        foreach (var chatBackground in _chatBackgrounds)
            chatBackground.enabled = _chatVisible;
        _chatMask.showMaskGraphic = _chatVisible;
        
        if(!_chatVisible)
            CL_GameManager.gMan.canPause = true;
    }
    
    private IEnumerator WaitForScrollToBottom()
    {
        yield return null;
        yield return null;
        _historyScrollRect.verticalNormalizedPosition = -1f;
    }
    
    private static readonly Regex _escapeRegex = new Regex("(<.*?>)", RegexOptions.Compiled);

    public static string EscapeText(string str)
    {
        return _escapeRegex.Replace(str, "<noparse>$1</noparse>").Replace("</noparse></noparse>", "</noparse></<b></b>noparse>");
    }

    private static void HandleBroadcastMessage(IDType senderId, DataReader reader) {
        string msg = reader.GetString();

        if (RPManager.Instance.Players.TryGetValue(senderId, out var player))
        {
            var playerMemberData = AccessTools.Field(typeof(RPContainer), "_memberData")?.GetValue(player) as Dictionary<string, string>;

            var chatColor = Color.white;
            if (playerMemberData != null && playerMemberData.TryGetValue(MPKeys.PLAYER_COLOR, out string colorStr) && MPUtil.TryParsePlayerColor(colorStr, out var playerColor))
                chatColor = playerColor;
            
            msg = EscapeText(msg);
            Plugin.ChatBox?.AddMsgToHistory(msg, chatColor);
            
            ModLogger.Info(msg);
        }
    }

    private void InputFieldSubmit(string text)
    {
        if (string.IsNullOrEmpty(_inputField.text)) return;
        
        SendChatMessage(text);
        _inputField.text = string.Empty;
        _inputField.ActivateInputField();
        
        if(ModConfig.CloseChatOnSend.Value && _chatVisible)
            ToggleChat();
    }

    public void SendChatMessage(string msg)
    {
        if (!MPCore.IsReady)
            return;
        
        var name = MPConfig.RemotePlayerName == "" ? SteamClient.Name : MPConfig.RemotePlayerName;
        var writer = MPWriterPool.GetWriter(MPSteamworks.UserSteamId, MPProtocol.BroadcastId, (PacketType)65);
        msg = name + ": " + msg;
        writer.Put(msg);

        var chatColor = MPConfig.RemotePlayerColor;
        AddMsgToHistory(msg, chatColor);

        MPSteamworks.Instance.Broadcast(writer);
        
        writer = MPWriterPool.GetWriter(MPSteamworks.UserSteamId, MPProtocol.BroadcastId, PacketType.BroadcastMessage);
        writer.Put(true);
        writer.Put(msg);
        
        MPSteamworks.Instance.Broadcast(writer);
    }

    private void AddMsgToHistory(string msg, Color color)
    {
        if (!_chatText) return;

        _chatTimer = Mathf.Max(_chatTimer,0) + msg.Length / letterPerSecond + (_chatTimer > 1 ? 0 : minMsgDuration);
        _chatTimer = Mathf.Min(_chatTimer, maxMsgDuration);
        msg = $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{msg}</color>\n";
        
        _chatText.text += msg;
    }
}