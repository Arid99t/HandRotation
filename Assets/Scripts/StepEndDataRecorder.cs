using UnityEngine;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

public class StepEndDataRecorder : MonoBehaviour
{
    [Header("References")]
    public ExperimentManager experimentManager;
    public EncoderReceiver encoderReceiver;

    [Header("Transition Sampling")]
    [Tooltip("Capture one sample whenever a step transitions (after the step timer reaches zero).")]
    public bool captureOnStepTransition = true;
    [Tooltip("Capture one initial sample when entering a recordable state.")]
    public bool captureInitialStepOnStateEntry = false;
    [Tooltip("Keep true to match DataRecorder behavior (no Trial samples).")]
    public bool skipTrialPhase = true;

    [Header("Debug")]
    public bool showDebug = false;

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

    private readonly List<DataEntry> dataEntries = new List<DataEntry>();
    private float experimentStartTime = 0f;
    private bool isRecording = false;
    private int entryIndex = 0;

    private int lastObservedStepKey = int.MinValue;
    private bool hasObservedRecordableStep = false;

    void Start()
    {
        if (experimentManager == null)
        {
            experimentManager = FindAnyObjectByType<ExperimentManager>();
        }

        if (encoderReceiver == null)
        {
            if (experimentManager != null && experimentManager.encoderReceiver != null)
            {
                encoderReceiver = experimentManager.encoderReceiver;
            }
            else
            {
                encoderReceiver = FindAnyObjectByType<EncoderReceiver>();
            }
        }

        if (encoderReceiver == null)
        {
            encoderReceiver = FindEncoderReceiverIncludingInactive();
        }

        if (experimentManager == null)
        {
            Debug.LogError("StepEndDataRecorder: ExperimentManager not found!");
            return;
        }

        if (encoderReceiver == null)
        {
            Debug.LogError("StepEndDataRecorder: EncoderReceiver not found!");
            return;
        }

        experimentStartTime = Time.time;
        isRecording = true;
        Debug.Log("StepEndDataRecorder: Step-end CSV recording started.");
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
        if (!isRecording || experimentManager == null || encoderReceiver == null) return;

        if (!IsStateRecordable(experimentManager.CurrentState))
        {
            hasObservedRecordableStep = false;
            lastObservedStepKey = int.MinValue;
            return;
        }

        int stepKey = BuildStepKey();
        if (!hasObservedRecordableStep)
        {
            hasObservedRecordableStep = true;
            lastObservedStepKey = stepKey;

            if (captureInitialStepOnStateEntry)
            {
                RecordDataPoint();
            }
            return;
        }

        if (!captureOnStepTransition) return;
        if (stepKey == lastObservedStepKey) return;

        if (showDebug)
        {
            Debug.Log("StepEndDataRecorder: Step transition detected (from key " +
                      lastObservedStepKey + " to " + stepKey + ").");
        }

        RecordDataPoint();
        lastObservedStepKey = stepKey;
    }

    bool IsStateRecordable(ExperimentManager.ExperimentState state)
    {
        if (state == ExperimentManager.ExperimentState.Experiment) return true;
        if (!skipTrialPhase && state == ExperimentManager.ExperimentState.Trial) return true;
        return false;
    }

    int BuildStepKey()
    {
        if (experimentManager.CurrentState == ExperimentManager.ExperimentState.Experiment)
        {
            return 1000000 + experimentManager.TotalStep;
        }

        // Trial key includes phase + step so each trial step is sampled only once.
        return (experimentManager.CurrentTrialPhase * 1000) + experimentManager.CurrentStep;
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
            Debug.Log("StepEndDataRecorder: Captured step-end sample at TotalStep " + entry.totalStepNumber +
                      " (StepTimer=" + entry.timer.ToString("F3", CultureInfo.InvariantCulture) + ")");
        }
    }

    void OnApplicationQuit()
    {
        SaveCsvToDesktop();
    }

    void OnDestroy()
    {
        if (dataEntries.Count > 0)
        {
            SaveCsvToDesktop();
        }
    }

    public void ManualSave()
    {
        SaveCsvToDesktop();
        isRecording = true;
        experimentStartTime = Time.time;
        entryIndex = 0;
        lastObservedStepKey = int.MinValue;
        hasObservedRecordableStep = false;
    }

    void SaveCsvToDesktop()
    {
        if (dataEntries.Count == 0)
        {
            Debug.Log("StepEndDataRecorder: No data to save.");
            return;
        }

        isRecording = false;

        string desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        string timestamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
        string fileName = "CylinderExperiment_StepEnd_" + timestamp + ".csv";
        string fullPath = Path.Combine(desktopPath, fileName);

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

        try
        {
            File.WriteAllText(fullPath, csv.ToString());
            Debug.Log("StepEndDataRecorder: CSV saved to " + fullPath + " (" + dataEntries.Count + " entries)");
        }
        catch (Exception e)
        {
            Debug.LogError("StepEndDataRecorder: Failed to save CSV - " + e.Message);
            string fallbackPath = Path.Combine(Application.persistentDataPath, fileName);

            try
            {
                File.WriteAllText(fallbackPath, csv.ToString());
                Debug.Log("StepEndDataRecorder: CSV saved to fallback location: " + fallbackPath);
            }
            catch (Exception e2)
            {
                Debug.LogError("StepEndDataRecorder: Fallback save also failed - " + e2.Message);
            }
        }

        dataEntries.Clear();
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
