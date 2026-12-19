using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using EmotivUnityPlugin;

public class EmotivMentalCommandListener : MonoBehaviour
{
    public static bool IsFocused { get; private set; }

    [Header("Cortex app credentials (never commit the secret)")]
    [SerializeField] string clientId;
    [SerializeField] string clientSecret;
    [SerializeField] string appName = "UnityBCIDemo";

    [Header("Headset / profile")]
    [Tooltip("Leave empty to use the first detected headset (your virtual device).")]
    [SerializeField] string headsetId = "";
    [SerializeField] string profileName = "unity-demo";

    [Header("Focus")]
    [SerializeField] string actionName = "push";
    [SerializeField, Range(0f, 1f)] float minPower = 0.3f;
    [SerializeField] float relaxDelay = 1f;
    [SerializeField] bool debugForceFocus;

    [Tooltip("Seconds without any sample from the headset before it counts as disconnected.")]
    [SerializeField] float noDataTimeout = 1f;
    [Tooltip("Writes the received command and power to the Console once per second, and every focus change.")]
    [SerializeField] bool logSamples = true;

    EmotivUnityItf itf;
    DataStreamManager dsm;
    volatile bool sessionReady;
    volatile float power;
    volatile string lastAct = "";
    volatile int samples;

    int seenSamples;
    float lastSampleTime = -999f;
    float lastFocusTime = -999f;
    float nextSampleLog;
    bool hadData;

    IEnumerator Start()
    {
        itf = EmotivUnityItf.Instance;
        dsm = DataStreamManager.Instance;

        itf.Init(clientId.Trim(), clientSecret.Trim(), appName);
        dsm.SessionActivatedOK += OnSessionActivated;
        dsm.MentalCommandReceived += OnMentalCommand;
        itf.Start();

        float waited = 0f, lastLog = 0f;
        while (!itf.IsAuthorizedOK)
        {
            waited += Time.unscaledDeltaTime;
            if (waited - lastLog >= 5f)
            {
                lastLog = waited;
                Debug.Log("[Emotiv] Waiting for authorization... state: " + dsm.GetConnectToCortexState());
            }
            if (waited > 90f) { Debug.LogError("[Emotiv] Authorization timed out."); yield break; }
            yield return null;
        }
        Debug.Log("[Emotiv] Authorized.");

        dsm.ScanHeadsets();
        yield return Wait(() => dsm.GetDetectedHeadsets().Count > 0, 30f,
            "No headset detected. Is the virtual device powered on AND connected in the Launcher?");
        if (dsm.GetDetectedHeadsets().Count == 0) yield break;

        itf.CreateSessionWithHeadset(headsetId);
        yield return Wait(() => sessionReady, 30f, "Session was not activated.");
        if (!sessionReady) yield break;
        Debug.Log("[Emotiv] Session active.");

        itf.LoadProfile(profileName);
        yield return Wait(() => itf.IsProfileLoaded, 15f, null);
        if (!itf.IsProfileLoaded)
            Debug.LogWarning("[Emotiv] Profile not confirmed as loaded; subscribing anyway.");

        itf.SubscribeData(new List<string> { DataStreamName.MentalCommands });
        Debug.Log("[Emotiv] Subscribed to 'com'. Set a detection in the Launcher's virtual device.");
    }

    static IEnumerator Wait(Func<bool> done, float timeout, string error)
    {
        for (float t = 0f; !done(); t += Time.unscaledDeltaTime)
        {
            if (t > timeout)
            {
                if (error != null) Debug.LogError("[Emotiv] " + error);
                yield break;
            }
            yield return null;
        }
    }

    void OnSessionActivated(object sender, string activatedHeadsetId) => sessionReady = true;

    void OnMentalCommand(object sender, MentalCommandEventArgs e)
    {
        lastAct = e.Act ?? "";
        power = e.Act == actionName ? (float)e.Pow : 0f;
        samples++;
    }

    void Update()
    {
        float now = Time.time;
        if (samples != seenSamples)
        {
            seenSamples = samples;
            lastSampleTime = now;
        }

        bool hasData = now - lastSampleTime <= noDataTimeout;
        if (hasData != hadData)
        {
            hadData = hasData;
            if (hasData) Debug.Log("[Emotiv] Receiving data.");
            else Debug.LogWarning("[Emotiv] No data from the headset. Counting as relaxed.");
        }

        bool pushing = hasData && minPower > 0f && power >= minPower;

        if (logSamples && hasData && now >= nextSampleLog)
        {
            nextSampleLog = now + 1f;
            Debug.Log($"[Emotiv] Sample: '{lastAct}' power {power:0.00} (need '{actionName}' >= {minPower:0.00}) -> {(pushing ? "focused" : "not focused")}");
        }

        bool wasFocused = IsFocused;
        if (debugForceFocus || pushing)
        {
            IsFocused = true;
            lastFocusTime = now;
        }
        else if (now - lastFocusTime > relaxDelay)
        {
            IsFocused = false;
        }

        if (logSamples && IsFocused != wasFocused)
            Debug.Log(IsFocused ? "[BCI] Focused" : "[BCI] Relaxed");
    }

    void OnDestroy()
    {
        if (dsm != null)
        {
            dsm.SessionActivatedOK -= OnSessionActivated;
            dsm.MentalCommandReceived -= OnMentalCommand;
        }
        if (itf != null)
        {
            if (itf.IsProfileLoaded) itf.UnLoadProfile(profileName);
            itf.Stop();
        }
    }
}
