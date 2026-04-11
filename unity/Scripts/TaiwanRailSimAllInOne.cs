using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public class TaiwanRailSimAllInOne : MonoBehaviour
{
    public enum TrainType { EMU800, PP }
    public enum SignalAspect { Green, Yellow, Red }

    [System.Serializable]
    public class SignalBlock
    {
        public string name;
        public int fromWp;
        public int toWp;
        public SignalAspect aspect = SignalAspect.Green;
        public float greenLimitKmh = 120f;
        public float yellowLimitKmh = 45f;

        public float LimitKmh =>
            aspect == SignalAspect.Red ? 0f :
            aspect == SignalAspect.Yellow ? yellowLimitKmh : greenLimitKmh;
    }

    [System.Serializable]
    public class StationStop
    {
        public string stationName;
        public int waypointIndex;
        public float dwellSeconds = 20f;
        public float triggerWpDiff = 1f;
    }

    [Header("Route")]
    public List<Transform> waypoints = new();
    public float waypointReachDistance = 2f;

    [Header("Train")]
    public TrainType trainType = TrainType.EMU800;
    public float maxSpeedKmh = 120f;
    public float serviceBrakeDecel = 1.0f;
    public float emergencyBrakeDecel = 1.6f;

    [Header("Signal")]
    public List<SignalBlock> signalBlocks = new();

    [Header("ATP/ATS")]
    public bool atpEnabled = true;
    public float atpWarnMarginKmh = 3f;
    public float atpEnforceMarginKmh = 8f;
    public float atpReleaseBelowKmh = 2f;

    [Header("Stations")]
    public List<StationStop> stations = new();
    public bool oneLapOneStop = true;

    [Header("Camera")]
    public Camera thirdPersonCamera;
    public Camera cabCamera;
    public KeyCode cameraToggleKey = KeyCode.C;

    [Header("HUD")]
    public Text speedText;
    public Text limitText;
    public Text modeText;
    public Text signalText;
    public Text atpText;
    public Text stationText;

    private int currentWp;
    private int lastWp = -1;
    private int lap;

    private float speedMps;
    private bool tractionCmd = true;
    private bool serviceBrakeCmd;
    private bool emergencyBrakeCmd;

    private bool stationHolding;
    private float stationHoldRemain;
    private string currentStationName = "-";

    private float signalLimitKmh = 120f;
    private float permittedKmh = 120f;

    private bool atpWarning;
    private bool atpEnforced;

    private readonly HashSet<int> stoppedThisLap = new();

    void Start()
    {
        SetCab(false);
    }

    void Update()
    {
        if (waypoints.Count == 0) return;

        HandleInput();
        HandleLap();

        UpdateSignalLimit();
        UpdateATP();
        UpdateStationLogic();

        permittedKmh = Mathf.Min(maxSpeedKmh, signalLimitKmh);

        if (stationHolding)
        {
            stationHoldRemain -= Time.deltaTime;
            if (stationHoldRemain <= 0f)
            {
                stationHolding = false;
                serviceBrakeCmd = false;
                tractionCmd = true;
                currentStationName = "-";
            }

            UpdateHUD();
            return;
        }

        if (SpeedKmh > permittedKmh + 0.3f) tractionCmd = false;

        float accel = 0f;
        if (tractionCmd && !serviceBrakeCmd && !emergencyBrakeCmd)
            accel = GetTractionAccel(SpeedKmh, trainType);

        float decel = 0f;
        if (serviceBrakeCmd) decel = serviceBrakeDecel;
        if (emergencyBrakeCmd) decel = emergencyBrakeDecel;

        speedMps += (accel - decel) * Time.deltaTime;
        speedMps = Mathf.Clamp(speedMps, 0f, maxSpeedKmh / 3.6f);

        MoveTrain();
        UpdateHUD();
    }

    float SpeedKmh => speedMps * 3.6f;

    void HandleInput()
    {
        if (Input.GetKeyDown(KeyCode.W))
        {
            tractionCmd = true;
            serviceBrakeCmd = false;
        }

        if (Input.GetKeyDown(KeyCode.S))
        {
            serviceBrakeCmd = !serviceBrakeCmd;
            if (serviceBrakeCmd) tractionCmd = false;
        }

        if (Input.GetKeyDown(KeyCode.Space))
        {
            emergencyBrakeCmd = true;
            tractionCmd = false;
        }

        if (Input.GetKeyDown(KeyCode.R))
        {
            emergencyBrakeCmd = false;
        }

        if (Input.GetKeyDown(cameraToggleKey))
        {
            bool nextCab = cabCamera != null && !cabCamera.enabled;
            SetCab(nextCab);
        }
    }

    void HandleLap()
    {
        if (lastWp != -1 && currentWp < lastWp)
        {
            lap++;
            if (oneLapOneStop) stoppedThisLap.Clear();
        }

        lastWp = currentWp;
    }

    void MoveTrain()
    {
        Transform target = waypoints[currentWp];
        Vector3 to = target.position - transform.position;
        to.y = 0f;

        if (to.sqrMagnitude > 0.001f)
        {
            Quaternion look = Quaternion.LookRotation(to.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, Time.deltaTime * 2.5f);
        }

        transform.position += transform.forward * speedMps * Time.deltaTime;

        if (Vector3.Distance(transform.position, target.position) <= waypointReachDistance)
            currentWp = Wrap(currentWp + 1);
    }

    void UpdateSignalLimit()
    {
        SignalBlock b = GetCurrentBlock(currentWp);
        if (b == null)
        {
            signalLimitKmh = maxSpeedKmh;
            return;
        }

        signalLimitKmh = b.LimitKmh;

        if (b.aspect == SignalAspect.Red)
        {
            tractionCmd = false;
            serviceBrakeCmd = true;
            if (SpeedKmh > 20f) emergencyBrakeCmd = true;
        }
    }

    void UpdateATP()
    {
        if (!atpEnabled)
        {
            atpWarning = false;
            atpEnforced = false;
            return;
        }

        float over = SpeedKmh - signalLimitKmh;
        atpWarning = over > atpWarnMarginKmh;

        if (over > atpEnforceMarginKmh)
        {
            atpEnforced = true;
            tractionCmd = false;
            serviceBrakeCmd = true;
        }

        if (atpEnforced && SpeedKmh <= signalLimitKmh - atpReleaseBelowKmh)
            atpEnforced = false;
    }

    void UpdateStationLogic()
    {
        if (stationHolding) return;

        foreach (var s in stations)
        {
            if (oneLapOneStop && stoppedThisLap.Contains(s.waypointIndex)) continue;

            int diff = Mathf.Abs(currentWp - s.waypointIndex);
            if (diff <= s.triggerWpDiff && SpeedKmh < 35f)
            {
                ForceStationStop(s.dwellSeconds, s.stationName);
                stoppedThisLap.Add(s.waypointIndex);
                break;
            }
        }
    }

    void ForceStationStop(float sec, string stationName)
    {
        speedMps = 0f;
        tractionCmd = false;
        serviceBrakeCmd = true;
        stationHolding = true;
        stationHoldRemain = sec;
        currentStationName = stationName;
    }

    float GetTractionAccel(float speedKmh, TrainType t)
    {
        if (t == TrainType.EMU800)
        {
            if (speedKmh < 25f) return 1.10f;
            if (speedKmh < 60f) return 0.80f;
            if (speedKmh < 100f) return 0.45f;
            return 0.20f;
        }

        if (speedKmh < 25f) return 0.70f;
        if (speedKmh < 60f) return 0.55f;
        if (speedKmh < 100f) return 0.30f;
        return 0.12f;
    }

    SignalBlock GetCurrentBlock(int wp)
    {
        for (int i = 0; i < signalBlocks.Count; i++)
        {
            var b = signalBlocks[i];
            int a = Wrap(b.fromWp);
            int z = Wrap(b.toWp);

            if (a <= z)
            {
                if (wp >= a && wp <= z) return b;
            }
            else
            {
                if (wp >= a || wp <= z) return b;
            }
        }

        return null;
    }

    int Wrap(int i)
    {
        if (waypoints.Count == 0) return 0;
        i %= waypoints.Count;
        if (i < 0) i += waypoints.Count;
        return i;
    }

    void SetCab(bool cabOn)
    {
        if (cabCamera != null) cabCamera.enabled = cabOn;
        if (thirdPersonCamera != null) thirdPersonCamera.enabled = !cabOn;
    }

    void UpdateHUD()
    {
        if (speedText != null) speedText.text = $"速度: {SpeedKmh:0} km/h";
        if (limitText != null) limitText.text = $"限速: {permittedKmh:0} km/h";

        if (modeText != null)
        {
            string mode = emergencyBrakeCmd ? "緊急制動" :
                          serviceBrakeCmd ? "常用制動" :
                          tractionCmd ? "牽引" : "惰行";
            modeText.text = $"模式: {mode}";
        }

        if (signalText != null)
        {
            var b = GetCurrentBlock(currentWp);
            string asp = b == null ? "N/A" : b.aspect.ToString();
            signalText.text = $"號誌: {asp}";
        }

        if (atpText != null)
        {
            atpText.text = !atpEnabled ? "ATP: 關閉" :
                           atpEnforced ? "ATP: 強制制動" :
                           atpWarning ? "ATP: 超速警告" : "ATP: 正常";
        }

        if (stationText != null)
        {
            stationText.text = stationHolding
                ? $"停站: {currentStationName} ({stationHoldRemain:0}s)"
                : "停站: -";
        }
    }
}
