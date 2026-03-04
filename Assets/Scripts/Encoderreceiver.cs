using UnityEngine;
using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

public class EncoderReceiver : MonoBehaviour
{
    [Header("UDP Settings")]
    public int listenPort = 5005;

    [Header("Scale Settings")]
    public float baseScale = 25f;
    public float maxScale = 35f;
    public float encoderMinThreshold = 10f;   // Encoder value at which scale starts increasing
    public float encoderMaxThreshold = 120f;  // Encoder value at which scale reaches max

    [Header("Smoothing")]
    public float smoothSpeed = 1f;  // Higher = faster transition
    public bool useSmoothing = true;

    [Header("Disappearing Cylinder Mapping")]
    [Tooltip("Used by ExperimentManager for disappearing-cylinder response curve. 1 = linear, >1 more sensitive to small changes, <1 less sensitive.")]
    [Min(0.01f)]
    public float disappearingScaleSensitivity = 1f;
    [Tooltip("Encoder units required to sweep disappearing cylinder from max to min scale. Lower values = more responsive.")]
    [Min(0.01f)]
    public float disappearingScaleRange = 100f;

    [Header("Self-Apply")]
    [Tooltip("If true, this component applies scale and rotation to its own transform. Disable when ExperimentManager controls the target object.")]
    public bool applyScaleAndRotation = true;

    [Header("Debug")]
    public bool showDebug = true;

    private UdpClient udpClient;
    private Thread receiveThread;
    private volatile bool isRunning = false;
    private volatile float encoderValue = 0f;
    private int packetsReceived = 0;
    private float encoderOffset = 0f;  // Offset to subtract from raw encoder value

    private float currentScale;
    private float targetScale;

    // Public getters for data recording
    public float RawEncoderValueFloat => encoderValue;
    public float EncoderValueFloat => RawEncoderValueFloat - encoderOffset;  // Returns value relative to captured offset
    public int RawEncoderValue => Mathf.RoundToInt(RawEncoderValueFloat);
    public int EncoderValue => Mathf.RoundToInt(EncoderValueFloat);
    public float CurrentScale => currentScale;
    public int PacketCount => Interlocked.CompareExchange(ref packetsReceived, 0, 0);

    void Awake()
    {
        InitializeRuntimeState();
    }

    void OnEnable()
    {
        InitializeRuntimeState();
    }

    /// <summary>
    /// Captures the current encoder value as the new zero reference point.
    /// After calling this, EncoderValue will return values relative to this point.
    /// </summary>
    public void CaptureEncoderOffset()
    {
        encoderOffset = RawEncoderValueFloat;
        Debug.Log("EncoderReceiver: Captured offset = " + encoderOffset.ToString("F3") + " (EncoderValue now starts from 0)");
    }

    void Start()
    {
        InitializeRuntimeState();

        if (applyScaleAndRotation)
        {
            transform.localScale = new Vector3(baseScale, 0.2f, baseScale);
        }

        StartUDP();
    }

    void InitializeRuntimeState()
    {
        if (currentScale <= 0f || float.IsNaN(currentScale))
        {
            currentScale = baseScale;
        }

        if (targetScale <= 0f || float.IsNaN(targetScale))
        {
            targetScale = currentScale;
        }

    }

    void StartUDP()
    {
        try
        {
            udpClient = new UdpClient(listenPort);
            udpClient.Client.ReceiveTimeout = 1;
            isRunning = true;

            receiveThread = new Thread(ReceiveData);
            receiveThread.IsBackground = true;
            receiveThread.Priority = System.Threading.ThreadPriority.Highest;
            receiveThread.Start();

            Debug.Log($"UDP Listener started on port {listenPort}");
        }
        catch (Exception e)
        {
            Debug.LogError($"UDP Start Error: {e.Message}");
        }
    }

    void ReceiveData()
    {
        IPEndPoint remoteEP = new IPEndPoint(IPAddress.Any, listenPort);

        while (isRunning)
        {
            try
            {
                byte[] data = udpClient.Receive(ref remoteEP);

                if (data.Length > 0 && data.Length < 16)
                {
                    string message = Encoding.UTF8.GetString(data).Trim();
                    Interlocked.Increment(ref packetsReceived);

                    if (packetsReceived <= 5)
                    {
                        UnityEngine.Debug.Log($"EncoderReceiver: Packet {packetsReceived}, raw='{message}', len={message.Length}");
                    }

                    if (float.TryParse(message, System.Globalization.NumberStyles.Any,
                        System.Globalization.CultureInfo.InvariantCulture, out float fValue))
                    {
                        encoderValue = fValue;
                    }
                    else
                    {
                        UnityEngine.Debug.LogWarning($"EncoderReceiver: Could not parse '{message}'");
                    }
                }
            }
            catch (SocketException)
            {
                // Timeout or closed - continue
            }
            catch (Exception)
            {
                // Ignore errors during receive
            }
        }
    }

    void Update()
    {
        // Use offset-adjusted value so CaptureEncoderOffset() actually resets the working zero.
        float currentEncoderValue = EncoderValueFloat;
        float encoderSpan = Mathf.Max(encoderMaxThreshold - encoderMinThreshold, 0.0001f);
        float normalizedEncoder = Mathf.Clamp01((Mathf.Abs(currentEncoderValue) - encoderMinThreshold) / encoderSpan);
        targetScale = Mathf.Lerp(baseScale, maxScale, normalizedEncoder);

        if (useSmoothing)
        {
            // Smooth interpolation using Lerp
            currentScale = Mathf.Lerp(currentScale, targetScale, Time.deltaTime * smoothSpeed);
        }
        else
        {
            // Instant
            currentScale = targetScale;
        }

        if (applyScaleAndRotation)
        {
            // Apply scale to X and Z, keep Y fixed.
            transform.localScale = new Vector3(currentScale, 0.2f, currentScale);
        }
    }

    void OnGUI()
    {
        if (showDebug)
        {
            GUI.Label(new Rect(10, 10, 400, 30), $"Encoder: {RawEncoderValueFloat:F3}");
            GUI.Label(new Rect(10, 35, 400, 30), $"Scale: {currentScale:F3}");
            GUI.Label(new Rect(10, 60, 400, 30), $"UDP Packets: {packetsReceived}");
        }
    }

    void OnDestroy()
    {
        isRunning = false;
        udpClient?.Close();
    }

    void OnApplicationQuit()
    {
        OnDestroy();
    }
}
