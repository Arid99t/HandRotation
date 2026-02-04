using UnityEngine;
using System;
using System.Collections.Generic;
using System.IO;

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
        public float timer;
        public int analogueReading;
        public float analogueCylinderScale;
        public float changingCylinderScale;
    }

    [Serializable]
    private class DataWrapper
    {
        public string recordingDate;
        public string recordingTime;
        public int totalEntries;
        public List<DataEntry> entries;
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
            encoderReceiver = FindAnyObjectByType<EncoderReceiver>();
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

    void Update()
    {
        if (!isRecording) return;
        if (experimentManager == null || encoderReceiver == null) return;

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
            timer = experimentManager.StepTimer,
            analogueReading = encoderReceiver.EncoderValue,
            analogueCylinderScale = encoderReceiver.CurrentScale,
            changingCylinderScale = experimentManager.ChangingCylinderScale
        };

        dataEntries.Add(entry);

        if (showDebug)
        {
            Debug.Log($"DataRecorder: Entry {entry.index} - Step {entry.stepNumber}, Encoder: {entry.analogueReading}");
        }
    }

    void OnApplicationQuit()
    {
        SaveDataToDesktop();
    }

    void OnDestroy()
    {
        // Also save when the object is destroyed (scene change, etc.)
        if (dataEntries.Count > 0)
        {
            SaveDataToDesktop();
        }
    }

    void SaveDataToDesktop()
    {
        if (dataEntries.Count == 0)
        {
            Debug.Log("DataRecorder: No data to save");
            return;
        }

        isRecording = false;

        // Create wrapper with metadata
        DataWrapper wrapper = new DataWrapper
        {
            recordingDate = DateTime.Now.ToString("yyyy-MM-dd"),
            recordingTime = DateTime.Now.ToString("HH:mm:ss"),
            totalEntries = dataEntries.Count,
            entries = dataEntries
        };

        // Convert to JSON
        string json = JsonUtility.ToJson(wrapper, true);

        // Get desktop path
        string desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        string timestamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
        string fileName = $"CylinderExperiment_{timestamp}.json";
        string fullPath = Path.Combine(desktopPath, fileName);

        try
        {
            File.WriteAllText(fullPath, json);
            Debug.Log($"DataRecorder: Data saved to {fullPath}");
            Debug.Log($"DataRecorder: Total entries recorded: {dataEntries.Count}");
        }
        catch (Exception e)
        {
            Debug.LogError($"DataRecorder: Failed to save data - {e.Message}");

            // Try saving to persistent data path as fallback
            string fallbackPath = Path.Combine(Application.persistentDataPath, fileName);
            try
            {
                File.WriteAllText(fallbackPath, json);
                Debug.Log($"DataRecorder: Data saved to fallback location: {fallbackPath}");
            }
            catch (Exception e2)
            {
                Debug.LogError($"DataRecorder: Fallback save also failed - {e2.Message}");
            }
        }

        // Clear entries after saving to prevent double-save
        dataEntries.Clear();
    }

    // Public method to manually trigger save
    public void ManualSave()
    {
        SaveDataToDesktop();
        // Restart recording after manual save
        isRecording = true;
        experimentStartTime = Time.time;
        entryIndex = 0;
    }
}
