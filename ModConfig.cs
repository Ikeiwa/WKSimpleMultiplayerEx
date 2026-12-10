using BepInEx.Configuration;
using UnityEngine;

namespace WKSimpleMultiplayerEx;

public static class ModConfig
{
    private static ConfigFile _config;
    public static ConfigEntry<KeyCode> ChatBoxKey { get; private set; }
    public static ConfigEntry<bool> CloseChatOnSend { get; private set; }
    public static ConfigEntry<float> VoiceVolume { get; private set; }
    public static ConfigEntry<bool> UsePushToTalk { get; private set; }
    public static ConfigEntry<KeyCode> PushToTalkKey { get; private set; }
    
    public static void InitConfig(ConfigFile config)
    {
        _config = config;
        
        ChatBoxKey = _config.Bind("Text Chat", "Open Chat Key", KeyCode.T);
        CloseChatOnSend = _config.Bind("Text Chat", "Close Chat on Send", true);
        
        _config.Bind("Voice Chat", "Recording Device", "Change it in steam voice settings",
            new ConfigDescription(
                "You can change the recording device in steam voice settings and restarting the game, also check your windows default recording device.",
                new AcceptableValueList<string>("Change it in steam voice settings")));
        VoiceVolume = _config.Bind("Voice Chat", "Voice Volume", 1f, new ConfigDescription("Volume of player voices.", new AcceptableValueRange<float>(0f, 1f)));
        UsePushToTalk = _config.Bind("Voice Chat", "Use Push to Talk", false, new ConfigDescription("Enables the use of the push to talk key."));
        PushToTalkKey = _config.Bind("Voice Chat", "Push to Talk Key", KeyCode.V);
    }
}