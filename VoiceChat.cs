using System.Collections.Generic;
using HarmonyLib;
using Steamworks;
using UnityEngine;
using WKMPMod.Components;
using WKMPMod.Data;
using WKMPMod.NetWork;
using WKMPMod.RemotePlayers;

namespace WKSimpleMultiplayerEx;

public class VoiceChat
{
    public static Dictionary<IDType, PlayerVoice> AllVoices { get; } = new();

    public VoiceChat()
    {
        ModLogger.Info("Initializing Voice Chat");
        MPPacketRouter.RegisterRoute((PacketType)66, HandleVoiceData);
    }
    
    private static void HandleVoiceData(IDType senderId, DataReader reader)
    {
        var data = reader.GetBytes();

        if(AllVoices.TryGetValue(senderId, out var voice))
            voice.Receive(data.ToArray());
    }
    
    [HarmonyPatch(typeof(LocalPlayer), nameof(LocalPlayer.Initialize))]
    private static class LocalPlayer_Initialize_Patch
    {
        private static void Postfix(WKMPMod.Components.LocalPlayer __instance)
        {
            ModLogger.Info("Initializing local player voice chat");
            var voice = __instance.gameObject.AddComponent<PlayerVoice>();
            voice.SetOwner(__instance.UserId);
        }
    }
    
    [HarmonyPatch(typeof(RPContainer), nameof(RPContainer.Initialize))]
    private static class RPContainer_Initialize_Patch
    {
        private static void Postfix(RPContainer __instance, ref bool __result)
        {
            if (!__result) return;
        
            ModLogger.Info($"Initializing remote player {__instance.PlayerId} voice chat");
            var voice = __instance.PlayerObject.AddComponent<PlayerVoice>();
            voice.SetOwner(__instance.PlayerId);
        }
    }
}