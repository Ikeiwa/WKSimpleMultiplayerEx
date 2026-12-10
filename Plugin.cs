using System;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using WKMPMod.Core;
using Random = UnityEngine.Random;

namespace WKSimpleMultiplayerEx
{
    [BepInPlugin(PluginInfo.PLUGIN_GUID, PluginInfo.PLUGIN_NAME, PluginInfo.PLUGIN_VERSION)]
    [BepInDependency("shenxl.MultiPlayerMod")]
    public class Plugin : BaseUnityPlugin
    {
        public static ChatBox ChatBox { get; private set; }
        public static VoiceChat VoiceChat { get; private set; }

        private void Awake()
        {
            ModLogger.InitLog(Logger);
            ModConfig.InitConfig(Config);
            ChatBox = new GameObject("ChatBox").AddComponent<ChatBox>();
            DontDestroyOnLoad(ChatBox.gameObject);
            VoiceChat = new VoiceChat();
            new Harmony(PluginInfo.PLUGIN_GUID).PatchAll();
            ModLogger.Info($"Plugin {PluginInfo.PLUGIN_GUID} is loaded!");
        }
    }
}
