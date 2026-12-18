using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using EmotivUnityPlugin;

public class EmotivMentalCommandListener : MonoBehaviour
{
    public static bool IsFocused {get; private set;}
    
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
    [SerializeField] private float relaxDelay = 1f;
    [SerializeField] bool debugForceFocus;

    private volatile float power;
    private float lastFocusTime = -999f;
    
    [Tooltip("Seconds without any sample from the headset before it counts as disconnected.")]
    [SerializeField] float noDataTimeout = 1f;

    volatile int samples;
    int seenSamples;
    float lastSampleTime = -999f;
    bool hadData;

    EmotivUnityItf itf;
    DataStreamManager dsm;
    volatile bool sessionReady;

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

        waited = 0f;
        while (dsm.GetDetectedHeadsets().Count == 0)
        {
            waited += Time.unscaledDeltaTime;
            if (waited > 30f)
            {
                Debug.LogError("[Emotiv] No headset detected. Is the virtual device powered on AND connected in the Launcher?");
                yield break;
            }
            yield return null;
        }

        itf.CreateSessionWithHeadset(headsetId);
        waited = 0f;
        while (!sessionReady)
        {
            waited += Time.unscaledDeltaTime;
            if (waited > 30f) { Debug.LogError("[Emotiv] Session was not activated."); yield break; }
            yield return null;
        }
        Debug.Log("[Emotiv] Session active.");

        itf.LoadProfile(profileName);
        waited = 0f;
        while (!itf.IsProfileLoaded && waited < 15f)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }
        if (!itf.IsProfileLoaded)
            Debug.LogWarning("[Emotiv] Profile not confirmed as loaded; subscribing anyway.");

        itf.SubscribeData(new List<string> { DataStreamName.MentalCommands });
        Debug.Log("[Emotiv] Subscribed to 'com'. Set a detection in the Launcher's virtual device.");
    }

    void OnSessionActivated(object sender, string activatedHeadsetId) => sessionReady = true;

    void OnMentalCommand(object sender, MentalCommandEventArgs e)
    {
        power = e.Act == actionName ? (float)e.Pow : 0f;
        samples++;
    }

    void Update()
    {
        if (samples != seenSamples)
        {
            seenSamples = samples;
            lastSampleTime = Time.time;
        }

        bool hasData = Time.time - lastSampleTime <= noDataTimeout;
        if (hasData != hadData)
        {
            hadData = hasData;
            if (hasData) Debug.Log("[Emotiv] Receiving data.");
            else Debug.LogWarning("[Emotiv] No data from the headset. Counting as relaxed.");
        }

        bool pushing = hasData && minPower > 0f && power >= minPower;

        if (debugForceFocus || pushing)
        {
            IsFocused = true;
            lastFocusTime = Time.time;
        }
        else if (Time.time - lastFocusTime > relaxDelay)
        {
            IsFocused = false;
        }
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
