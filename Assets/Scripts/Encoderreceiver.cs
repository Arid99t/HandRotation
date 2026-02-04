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
    public float baseScale = 20f;
    public float scaleMultiplier = 1f;
    public float maxScale = 35f;

    [Header("Smoothing")]
    public float smoothSpeed = 1f;  // Higher = faster transition
    public bool useSmoothing = true;

    [Header("Debug")]
    public bool showDebug = true;

    private UdpClient udpClient;
    private Thread receiveThread;
    private volatile bool isRunning = false;
    private int encoderValue = 0;
    private int packetsReceived = 0;

    private float currentScale;
    private float targetScale;

    // Public getters for data recording
    public int EncoderValue => Interlocked.CompareExchange(ref encoderValue, 0, 0);
    public float CurrentScale => currentScale;

    void Start()
    {
        currentScale = baseScale;
        targetScale = baseScale;
        transform.localScale = new Vector3(baseScale, 20f, baseScale);

        StartUDP();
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
                    packetsReceived++;

                    if (packetsReceived <= 5)
                    {
                        UnityEngine.Debug.Log($"EncoderReceiver: Packet {packetsReceived}, raw='{message}', len={message.Length}");
                    }

                    if (float.TryParse(message, System.Globalization.NumberStyles.Any,
                        System.Globalization.CultureInfo.InvariantCulture, out float fValue))
                    {
                        Interlocked.Exchange(ref encoderValue, (int)fValue);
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
        // Calculate target scale from encoder
        int currentEncoderValue = Interlocked.CompareExchange(ref encoderValue, 0, 0);
        targetScale = Mathf.Clamp(baseScale + Mathf.Abs(currentEncoderValue) * scaleMultiplier, baseScale, maxScale);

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

        // Apply scale to X and Z, keep Y at 1
        transform.localScale = new Vector3(currentScale, 20f, currentScale);
    }

    void OnGUI()
    {
        if (showDebug)
        {
            GUI.Label(new Rect(10, 10, 400, 30), $"Encoder: {Interlocked.CompareExchange(ref encoderValue, 0, 0)}");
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