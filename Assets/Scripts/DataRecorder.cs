using UnityEngine;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

public class DataRecorder : MonoBehaviour
{
    [Header("References")]
    public ExperimentManager experimentManager;
    public EncoderReceiver encoderReceiver;

    [Header("Recording Settings")]
    [Tooltip("Record data every N seconds. Set to 0 for every frame.")]
    public float recordInterval = 0.1f;

    [Header("Debug")]
    public bool showDebug = false;

    private List<DataEntry> dataEntries = new List<DataEntry>();
    private float recordTimer = 0f;
    private float experimentStartTime = 0f;
    private bool isRecording = false;
    private int entryIndex = 0;

    [Serializable]
    public class DataEntry
    {
        public int index;
        public float time;
        public string experimentState;
        public int trialPhase;
        public int stepNumber;
        public int totalStepNumber;
        public float timer;
        public int analogueReading;
        public float analogueCylinderScale;
        public float changingCylinderScale;
        public float disappearingCylinderScale;
    }

    void Start()
    {
        // Auto-find references if not assigned
        if (experimentManager == null)
        {
            experimentManager = FindAnyObjectByType<ExperimentManager>();
        }

        if (encoderReceiver == null)
        {
            // Prefer the same EncoderReceiver used by ExperimentManager.
            if (experimentManager != null && experimentManager.encoderReceiver != null)
            {
                encoderReceiver = experimentManager.encoderReceiver;
            }
            else
            {
                encoderReceiver = FindAnyObjectByType<EncoderReceiver>();
            }
        }

        // If objects are inactive at startup, FindAnyObjectByType may fail.
        if (encoderReceiver == null)
        {
            encoderReceiver = FindEncoderReceiverIncludingInactive();
        }

        if (experimentManager == null)
        {
            Debug.LogError("DataRecorder: ExperimentManager not found!");
        }

        if (encoderReceiver == null)
        {
            Debug.LogError("DataRecorder: EncoderReceiver not found!");
        }

        experimentStartTime = Time.time;
        isRecording = true;
        Debug.Log($"DataRecorder: Recording started, encoderReceiver on '{(encoderReceiver != null ? encoderReceiver.gameObject.name : "NULL")}'");
    }

    EncoderReceiver FindEncoderReceiverIncludingInactive()
    {
#if UNITY_2023_1_OR_NEWER
        EncoderReceiver[] receivers = FindObjectsByType<EncoderReceiver>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
#else
        EncoderReceiver[] receivers = Resources.FindObjectsOfTypeAll<EncoderReceiver>();
#endif
        foreach (EncoderReceiver receiver in receivers)
        {
            if (receiver == null) continue;
            if (!receiver.gameObject.scene.IsValid()) continue;
            return receiver;
        }

        return null;
    }

    void Update()
    {
        if (!isRecording) return;
        if (experimentManager == null || encoderReceiver == null) return;

        // Skip recording during training (Trial) phase
        if (experimentManager.CurrentState == ExperimentManager.ExperimentState.Trial)
            return;

        recordTimer += Time.deltaTime;

        // Record at interval (or every frame if interval is 0)
        if (recordInterval <= 0 || recordTimer >= recordInterval)
        {
            RecordDataPoint();
            recordTimer = 0f;
        }
    }

    void RecordDataPoint()
    {
        DataEntry entry = new DataEntry
        {
            index = entryIndex++,
            time = Time.time - experimentStartTime,
            experimentState = experimentManager.CurrentState.ToString(),
            trialPhase = experimentManager.CurrentTrialPhase,
            stepNumber = experimentManager.CurrentStep,
            totalStepNumber = experimentManager.TotalStep,
            timer = experimentManager.StepTimer,
            analogueReading = encoderReceiver.RawEncoderValue,
            analogueCylinderScale = encoderReceiver.CurrentScale,
            changingCylinderScale = experimentManager.ChangingCylinderScale,
            disappearingCylinderScale = experimentManager.DisappearingCylinderScale
        };

        dataEntries.Add(entry);

        if (showDebug)
        {
            Debug.Log($"DataRecorder: Entry {entry.index} - Step {entry.stepNumber}, Encoder: {entry.analogueReading}");
        }
    }

    void OnApplicationQuit()
    {
        SaveCsvToDesktop();
    }

    void OnDestroy()
    {
        // Also save when the object is destroyed (scene change, etc.)
        if (dataEntries.Count > 0)
        {
            SaveCsvToDesktop();
        }
    }

    void SaveCsvToDesktop()
    {
        if (dataEntries.Count == 0)
        {
            Debug.Log("DataRecorder: No data to save");
            return;
        }

        isRecording = false;

        StringBuilder csv = new StringBuilder();
        csv.AppendLine("index,time,experimentState,trialPhase,stepNumber,totalStepNumber,timer,analogueReading,analogueCylinderScale,changingCylinderScale,disappearingCylinderScale");

        for (int i = 0; i < dataEntries.Count; i++)
        {
            DataEntry e = dataEntries[i];
            csv.Append(e.index.ToString(CultureInfo.InvariantCulture)).Append(",");
            csv.Append(e.time.ToString("0.######", CultureInfo.InvariantCulture)).Append(",");
            csv.Append(EscapeCsv(e.experimentState)).Append(",");
            csv.Append(e.trialPhase.ToString(CultureInfo.InvariantCulture)).Append(",");
            csv.Append(e.stepNumber.ToString(CultureInfo.InvariantCulture)).Append(",");
            csv.Append(e.totalStepNumber.ToString(CultureInfo.InvariantCulture)).Append(",");
            csv.Append(e.timer.ToString("0.######", CultureInfo.InvariantCulture)).Append(",");
            csv.Append(e.analogueReading.ToString(CultureInfo.InvariantCulture)).Append(",");
            csv.Append(e.analogueCylinderScale.ToString("0.######", CultureInfo.InvariantCulture)).Append(",");
            csv.Append(e.changingCylinderScale.ToString("0.######", CultureInfo.InvariantCulture)).Append(",");
            csv.Append(e.disappearingCylinderScale.ToString("0.######", CultureInfo.InvariantCulture)).AppendLine();
        }

        // Get desktop path
        string desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        string timestamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
        string fileName = $"CylinderExperiment_{timestamp}.csv";
        string fullPath = Path.Combine(desktopPath, fileName);

        try
        {
            File.WriteAllText(fullPath, csv.ToString());
            Debug.Log("DataRecorder: CSV saved to " + fullPath + " (" + dataEntries.Count + " entries)");
        }
        catch (Exception e)
        {
            Debug.LogError("DataRecorder: Failed to save CSV - " + e.Message);

            // Try saving to persistent data path as fallback
            string fallbackPath = Path.Combine(Application.persistentDataPath, fileName);
            try
            {
                File.WriteAllText(fallbackPath, csv.ToString());
                Debug.Log("DataRecorder: CSV saved to fallback location: " + fallbackPath);
            }
            catch (Exception e2)
            {
                Debug.LogError("DataRecorder: Fallback save also failed - " + e2.Message);
            }
        }

        // Clear entries after saving to prevent double-save
        dataEntries.Clear();
    }

    // Public method to manually trigger save
    public void ManualSave()
    {
        SaveCsvToDesktop();
        // Restart recording after manual save
        isRecording = true;
        experimentStartTime = Time.time;
        entryIndex = 0;
    }

    static string EscapeCsv(string value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;

        bool needsQuotes = value.Contains(",") || value.Contains("\"") || value.Contains("\n") || value.Contains("\r");
        if (value.Contains("\""))
        {
            value = value.Replace("\"", "\"\"");
        }

        return needsQuotes ? "\"" + value + "\"" : value;
    }
}
