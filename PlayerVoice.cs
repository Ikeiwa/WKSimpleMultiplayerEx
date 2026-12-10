using System;
using Steamworks;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Steamworks.Data;
using UnityEngine;
using UnityEngine.Serialization;
using WKMPMod.Components;
using WKMPMod.Core;

namespace WKSimpleMultiplayerEx;

public class PlayerVoice : MonoBehaviour
{
    private const int VoiceChannel = 1;
    private const int MaxUnreliableBytes = 1200;
    private const float MaxVoiceDistance = 50;
 
    public float gain = 4f;

    private bool _isLocal;
    private SteamId _ownerId;

    private readonly MemoryStream _sendStream = new(4096);

    private readonly MemoryStream _decompressStream = new MemoryStream(64 * 1024);
    private readonly Queue<float> _playback = new Queue<float>();
    private int _maxBufferedSamples;
    private int _prebufferSamples;
    private AudioClip _clip;

    private double _step;
    private double _frac = 1.0;
    private float _prev, _next;
    private bool _buffering = true;
    private volatile bool _remoteReady;
 
    public void SetOwner(SteamId id)
    {
        if (_ownerId.Value != 0) Plugin.VoiceChat.AllVoices.Remove(_ownerId.Value);
        _ownerId = id;
        if (id.Value != 0) Plugin.VoiceChat.AllVoices[id.Value] = this;
    }

    private bool IsLocalPlayer()
    {
        if(!LocalPlayer.Instance) return false;
        return LocalPlayer.Instance.UserId == _ownerId.Value;
    }

    private void Start()
    {
        _isLocal = IsLocalPlayer();
 
        if (_isLocal)
        {
            SteamNetworking.OnP2PSessionRequest = id => SteamNetworking.AcceptP2PSessionWithUser(id);
        }
        else
        {
            StartRemote();
        }
    }

    private void OnDestroy()
    {
        if (_ownerId.Value != 0) Plugin.VoiceChat.AllVoices.Remove(_ownerId.Value);
        if (_isLocal) SteamUser.VoiceRecord = false;
        if (_clip != null) Destroy(_clip);
    }

    private void Update()
    {
        if (!_isLocal) return;

        bool record = SteamUser.VoiceRecord;
        if (ModConfig.UsePushToTalk.Value)
            record = Input.GetKey(ModConfig.PushToTalkKey.Value);
        else
            record = true;
 
        if (SteamUser.VoiceRecord != record)
            SteamUser.VoiceRecord = record;
 
        SendVoice();
        ReceivePackets();
    }

    private void SendVoice()
    {
        if (!SteamUser.HasVoiceData) return;
 
        _sendStream.SetLength(0);
        int length = SteamUser.ReadVoiceData(_sendStream);
        if (length <= 0) return;
 
        byte[] data = _sendStream.GetBuffer();
        //var mode = length > MaxUnreliableBytes ? P2PSend.Reliable : P2PSend.UnreliableNoDelay;
        var mode = P2PSend.UnreliableNoDelay;

        var maxDistanceSqrt = MaxVoiceDistance * MaxVoiceDistance;
        foreach (var voice in Plugin.VoiceChat.AllVoices)
        {
            if(voice.Value == this) continue;
            //if((voice.Value.transform.position-transform.position).sqrMagnitude > maxDistanceSqrt) continue;
            
            SteamNetworking.SendP2PPacket(voice.Key, data, length, VoiceChannel, mode);
        }
            
    }

    private void ReceivePackets()
    {
        while (SteamNetworking.IsP2PPacketAvailable(VoiceChannel))
        {
            P2Packet? packet = SteamNetworking.ReadP2PPacket(VoiceChannel);
            if (!packet.HasValue) break;
 
            if (Plugin.VoiceChat.AllVoices.TryGetValue(packet.Value.SteamId.Value, out PlayerVoice remote))
                remote.Receive(packet.Value.Data);
        }
    }

    private void StartRemote()
    {
        AudioSource source = GetComponent<AudioSource>();
        if (source == null) source = gameObject.AddComponent<AudioSource>();
        //source.spatialize = true;
        source.spatialBlend = 1f;
        source.volume = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 0.1f;
        source.maxDistance = MaxVoiceDistance;
        source.reverbZoneMix = 0.5f;
        source.priority = 0;
 
        int rate = (int)SteamUser.SampleRate;
        int outputRate = AudioSettings.outputSampleRate;

        _maxBufferedSamples = rate / 4;
        _prebufferSamples = rate / 10;
        _step = rate / (double)outputRate;

        _clip = AudioClip.Create("SteamVoice", 1024, 1, outputRate, false);
        float[] ones = new float[1024];
        for (int i = 0; i < ones.Length; i++) ones[i] = 1f;
        _clip.SetData(ones, 0);
        source.clip = _clip;
        source.loop = true;
        source.Play();

        _remoteReady = true;
    }

    private void Receive(byte[] compressed)
    {
        _decompressStream.SetLength(0);
        int bytes = SteamUser.DecompressVoice(compressed, _decompressStream);
        if (bytes <= 0) return;
 
        byte[] pcm = _decompressStream.GetBuffer();
 
        lock (_playback)
        {
            float totalGain = gain * ModConfig.VoiceVolume.Value;
            for (int i = 0; i + 1 < bytes; i += 2)
                _playback.Enqueue(Mathf.Clamp(BitConverter.ToInt16(pcm, i) / 32768f * totalGain, -1f, 1f));
 
            while (_playback.Count > _maxBufferedSamples)
                _playback.Dequeue();
        }
    }

    private void OnAudioFilterRead(float[] data, int channels)
    {
        if (!_remoteReady) return;
 
        lock (_playback)
        {
            for (var i = 0; i < data.Length; i += channels)
            {
                var s = 0f;
 
                if (_buffering)
                {
                    if (_playback.Count >= _prebufferSamples) _buffering = false;
                }
                else
                {
                    while (_frac >= 1.0)
                    {
                        if (_playback.Count == 0)
                        {
                            _buffering = true;
                            _prev = _next = 0f;
                            break;
                        }
                        _prev = _next;
                        _next = _playback.Dequeue();
                        _frac -= 1.0;
                    }
 
                    if (!_buffering)
                    {
                        s = _prev + (_next - _prev) * (float)_frac;
                        _frac += _step;
                    }
                }
 
                for (var c = 0; c < channels; c++)
                    data[i + c] *= s;
            }
        }
    }
}