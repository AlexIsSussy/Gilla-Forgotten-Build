using System.Collections.Generic;
using UnityEngine;
using Fusion;
using UnityEngine.XR;

/// <summary>
/// Opt-in, short-burst cache for incoming Photon Voice playback.
/// A player's clips are captured only when that player's replicated consent flag is true.
/// </summary>
public sealed class GillaMimicVoiceCapture : MonoBehaviour
{
    private const float ClipSeconds = 5f;
    private const float MinGapSeconds = 24f;
    private const float MaxGapSeconds = 65f;
    private const int MaxClipsPerPlayer = 8;

    private static readonly Dictionary<int, GillaMimicVoiceCapture> Active = new Dictionary<int, GillaMimicVoiceCapture>();
    private static AudioSource playback;
    private readonly object gate = new object();
    private readonly List<float> samples = new List<float>(48000 * 5);
    private readonly Queue<AudioClip> clips = new Queue<AudioClip>();
    private NetworkApe owner;
    private int playerId;
    private int sampleRate = 48000;
    private int channels = 1;
    private bool recording;
    private float stopAt;
    private float nextStartAt;
    private bool started;
    private GameObject recordingIndicator;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void StartRuntime()
    {
        if (FindObjectOfType<GillaMimicVoiceCaptureManager>() != null) return;
        var host = new GameObject("Gilla_Mimic_Voice_Capture");
        DontDestroyOnLoad(host);
        host.AddComponent<GillaMimicVoiceCaptureManager>();
    }

    public static void PlayForPlayer(int id, Vector3 position)
    {
        if (!Active.TryGetValue(id, out GillaMimicVoiceCapture recorder) || recorder == null) return;
        AudioClip clip = recorder.TakeRandomClip();
        if (clip == null) return;

        if (playback == null)
        {
            var host = new GameObject("Gilla_Mimic_Stolen_Voice");
            DontDestroyOnLoad(host);
            playback = host.AddComponent<AudioSource>();
            playback.spatialBlend = 1f;
            playback.rolloffMode = AudioRolloffMode.Linear;
            playback.minDistance = 1.5f;
            playback.maxDistance = 22f;
        }

        playback.Stop();
        playback.transform.position = position;
        playback.clip = clip;
        playback.Play();
    }

    public void Initialize(NetworkApe player)
    {
        owner = player;
        playerId = player.PlayerId;
        sampleRate = AudioSettings.outputSampleRate;
        AudioSource source = GetComponent<AudioSource>();
        if (source != null && source.clip != null) sampleRate = source.clip.frequency;
        if (owner.head != null)
        {
            recordingIndicator = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            recordingIndicator.name = "MimicVoiceRecordingIndicator";
            recordingIndicator.transform.SetParent(owner.head, false);
            recordingIndicator.transform.localPosition = new Vector3(0f, 0.28f, 0f);
            recordingIndicator.transform.localScale = Vector3.one * 0.045f;
            Collider markerCollider = recordingIndicator.GetComponent<Collider>();
            if (markerCollider != null) Destroy(markerCollider);
            Renderer markerRenderer = recordingIndicator.GetComponent<Renderer>();
            if (markerRenderer != null) markerRenderer.material.color = Color.red;
            recordingIndicator.SetActive(false);
        }
        if (Active.TryGetValue(playerId, out GillaMimicVoiceCapture previous) && previous != this)
            Destroy(previous);
        Active[playerId] = this;
        nextStartAt = Time.time + Random.Range(5f, 18f);
        started = true;
    }

    private void Update()
    {
        if (!started || owner == null || owner.Object == null || !owner.Object.IsValid || !owner.MimicVoiceConsent)
        {
            StopCapture();
            return;
        }

        if (!recording && Time.time >= nextStartAt)
        {
            lock (gate) samples.Clear();
            recording = true;
            if (recordingIndicator != null) recordingIndicator.SetActive(true);
            stopAt = Time.time + ClipSeconds;
            channels = 1;
        }

        if (recording && Time.time >= stopAt)
        {
            recording = false;
            if (recordingIndicator != null) recordingIndicator.SetActive(false);
            SaveClip();
            nextStartAt = Time.time + Random.Range(MinGapSeconds, MaxGapSeconds);
        }
    }

    private void OnAudioFilterRead(float[] data, int channelCount)
    {
        if (!recording || data == null) return;
        lock (gate)
        {
            channels = Mathf.Max(1, channelCount);
            for (int i = 0; i < data.Length; i++) samples.Add(data[i]);
        }
    }

    private void SaveClip()
    {
        float[] data;
        lock (gate)
        {
            if (samples.Count < sampleRate / 4) return;
            data = samples.ToArray();
            samples.Clear();
        }

        int frameCount = data.Length / Mathf.Max(1, channels);
        if (frameCount <= 0) return;
        AudioClip clip = AudioClip.Create("MimicVoice_" + playerId, frameCount, channels, sampleRate, false);
        clip.SetData(data, 0);
        clips.Enqueue(clip);
        while (clips.Count > MaxClipsPerPlayer)
        {
            AudioClip old = clips.Dequeue();
            if (old != null) Destroy(old);
        }
        Debug.Log("[Gilla Mimic] Saved an opted-in player's five-second voice sample.");
    }

    private AudioClip TakeRandomClip()
    {
        if (clips.Count == 0) return null;
        AudioClip[] choices = clips.ToArray();
        return choices[Random.Range(0, choices.Length)];
    }

    private void StopCapture()
    {
        recording = false;
        if (recordingIndicator != null) recordingIndicator.SetActive(false);
        lock (gate) samples.Clear();
    }

    private void OnDestroy()
    {
        StopCapture();
        if (recordingIndicator != null) Destroy(recordingIndicator);
        if (Active.TryGetValue(playerId, out GillaMimicVoiceCapture current) && current == this)
            Active.Remove(playerId);
        foreach (AudioClip clip in clips)
            if (clip != null) Destroy(clip);
        clips.Clear();
    }

    public static void SetLocalConsent(bool allow)
    {
        if (NetworkApe.Local == null || NetworkApe.Local.Object == null) return;
        NetworkApe.Local.SetLocalMimicVoiceConsent(allow);
    }
}

public sealed class GillaMimicVoiceCaptureManager : MonoBehaviour
{
    private NetworkApe localPlayer;
    private TextMesh consentLabel;
    private bool consentEnabled;
    private bool lastTogglePressed;

    private void Update()
    {
        UpdateConsentToggle();
        if (NetworkApe.All == null) return;
        for (int i = 0; i < NetworkApe.All.Count; i++)
        {
            NetworkApe player = NetworkApe.All[i];
            if (player == null || player.Object == null || !player.Object.IsValid || !player.MimicVoiceConsent) continue;
            AudioSource voice = player.VoiceOut;
            if (voice == null || voice.GetComponent<GillaMimicVoiceCapture>() != null) continue;
            GillaMimicVoiceCapture capture = voice.gameObject.AddComponent<GillaMimicVoiceCapture>();
            capture.Initialize(player);
        }
    }

    private void UpdateConsentToggle()
    {
        NetworkApe current = NetworkApe.Local;
        if (current != localPlayer)
        {
            localPlayer = current;
            consentEnabled = localPlayer != null && localPlayer.MimicVoiceConsent;
            if (consentLabel != null) Destroy(consentLabel.gameObject);
            consentLabel = null;
            if (localPlayer != null && localPlayer.head != null)
            {
                GameObject label = new GameObject("Mimic Voice Consent Status");
                label.transform.SetParent(localPlayer.head, false);
                label.transform.localPosition = new Vector3(0f, 0.48f, 0f);
                consentLabel = label.AddComponent<TextMesh>();
                consentLabel.anchor = TextAnchor.MiddleCenter;
                consentLabel.alignment = TextAlignment.Center;
                consentLabel.characterSize = 0.012f;
                consentLabel.fontSize = 36;
            }
            RefreshConsentLabel();
        }

        InputDevice leftController = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        bool pressed = false;
        if (leftController.isValid)
            leftController.TryGetFeatureValue(CommonUsages.primary2DAxisClick, out pressed);

        if (pressed && !lastTogglePressed && localPlayer != null)
        {
            consentEnabled = !consentEnabled;
            GillaMimicVoiceCapture.SetLocalConsent(consentEnabled);
            RefreshConsentLabel();
            Debug.Log("[Gilla Mimic] Voice clip consent " + (consentEnabled ? "enabled" : "disabled") +
                ". Press the left thumbstick to change this.");
        }
        lastTogglePressed = pressed;

        if (consentLabel != null && Camera.main != null)
            consentLabel.transform.LookAt(Camera.main.transform);
    }

    private void RefreshConsentLabel()
    {
        if (consentLabel == null) return;
        consentLabel.text = consentEnabled ? "VOICE CLIPS: ON\nLEFT STICK TO TURN OFF" :
            "VOICE CLIPS: OFF\nLEFT STICK TO TURN ON";
        consentLabel.color = consentEnabled ? Color.green : Color.gray;
    }
}
