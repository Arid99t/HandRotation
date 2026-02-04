using UnityEngine;
using UnityEngine.XR;
using TMPro;
using XRInputDevice = UnityEngine.XR.InputDevice;

public class ExperimentManager : MonoBehaviour
{
    [Header("UI References")]
    public GameObject welcomeScreen;
    public GameObject experimentScreen;
    public TextMeshProUGUI timerText;
    public TextMeshProUGUI stepText;
    public TextMeshProUGUI phaseText;

    [Header("Cylinder References")]
    public GameObject changingCylinder;    // Cylinder that changes scale
    public GameObject disappearingCylinder; // Cylinder that disappears
    public GameObject disappearingObject;  // Additional object that disappears with the cylinder

    [Header("Trial Settings")]
    public int trialPhases = 2;
    public int trialStepsPerPhase = 10;
    public int trialDisappearAfterStep = 6;

    [Header("Experiment Settings")]
    public int experimentSteps = 100;
    public float stepDuration = 2.5f;
    public int experimentDisappearAfterStep = 30;

    public enum ExperimentState { Welcome, Trial, Experiment, Finished }
    private ExperimentState currentState = ExperimentState.Welcome;

    private int currentTrialPhase = 0;
    private int currentStep = 0;
    private float stepTimer = 0f;
    private readonly float[] possibleScales = {
        20f, 21f, 22f, 23f, 24f, 25f, 26f, 27f, 28f, 29f, 
        30f, 31f, 32f, 33f, 34f, 35f };
    private float targetScale;
    [Header("Scale Transition")]
    public float scaleTransitionSpeed = 15f;

    // Public getters for data recording
    public ExperimentState CurrentState => currentState;
    public int CurrentTrialPhase => currentTrialPhase;
    public int CurrentStep => currentStep;
    public float StepTimer => stepTimer;
    public float ChangingCylinderScale => changingCylinder != null ? changingCylinder.transform.localScale.x : 0f;


    private XRInputDevice leftController;
    private XRInputDevice rightController;

    void Start()
    {
        Debug.Log("ExperimentManager started - press SPACEBAR to begin");

        // Initialize UI
        if (welcomeScreen != null) welcomeScreen.SetActive(true);
        if (experimentScreen != null) experimentScreen.SetActive(false);
        if (phaseText != null) phaseText.gameObject.SetActive(false);

        // Hide cylinders initially
        if (changingCylinder != null) changingCylinder.SetActive(false);
        if (disappearingCylinder != null) disappearingCylinder.SetActive(false);
        if (disappearingObject != null) disappearingObject.SetActive(false);

        // Get VR controllers
        TryGetControllers();
    }

    void TryGetControllers()
    {
        var leftHandDevices = new System.Collections.Generic.List<XRInputDevice>();
        var rightHandDevices = new System.Collections.Generic.List<XRInputDevice>();

        InputDevices.GetDevicesAtXRNode(XRNode.LeftHand, leftHandDevices);
        InputDevices.GetDevicesAtXRNode(XRNode.RightHand, rightHandDevices);

        if (leftHandDevices.Count > 0) leftController = leftHandDevices[0];
        if (rightHandDevices.Count > 0) rightController = rightHandDevices[0];
    }

    void Update()
    {
        switch (currentState)
        {
            case ExperimentState.Welcome:
                HandleWelcomeInput();
                break;
            case ExperimentState.Trial:
                RunTrial();
                break;
            case ExperimentState.Experiment:
                RunExperiment();
                break;
            case ExperimentState.Finished:
                // Experiment complete
                break;
        }
    }

    void HandleWelcomeInput()
    {
        bool spacePressed = false;

        // Try new Input System
        try
        {
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
            {
                spacePressed = true;
                Debug.Log("Spacebar pressed (new Input System)");
            }
        }
        catch { }

        // Try legacy Input Manager
        try
        {
            if (Input.GetKeyDown(KeyCode.Space))
            {
                spacePressed = true;
                Debug.Log("Spacebar pressed (legacy Input)");
            }
        }
        catch { }

        if (spacePressed)
        {
            StartTrialPhase();
            return;
        }

        // Check for any VR controller button
        if (IsAnyVRButtonPressed())
        {
            Debug.Log("VR button pressed - starting trial");
            StartTrialPhase();
        }
    }

    bool IsAnyVRButtonPressed()
    {
        // Try to get controllers if not already found
        if (!leftController.isValid && !rightController.isValid)
        {
            TryGetControllers();
        }

        // Check left controller
        if (leftController.isValid)
        {
            if (CheckControllerButtons(leftController)) return true;
        }

        // Check right controller
        if (rightController.isValid)
        {
            if (CheckControllerButtons(rightController)) return true;
        }

        return false;
    }

    bool CheckControllerButtons(XRInputDevice controller)
    {
        bool buttonValue;

        // Check trigger
        if (controller.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton, out buttonValue) && buttonValue)
            return true;

        // Check grip
        if (controller.TryGetFeatureValue(UnityEngine.XR.CommonUsages.gripButton, out buttonValue) && buttonValue)
            return true;

        // Check primary button (A/X)
        if (controller.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out buttonValue) && buttonValue)
            return true;

        // Check secondary button (B/Y)
        if (controller.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton, out buttonValue) && buttonValue)
            return true;

        // Check menu button
        if (controller.TryGetFeatureValue(UnityEngine.XR.CommonUsages.menuButton, out buttonValue) && buttonValue)
            return true;

        return false;
    }

    void StartTrialPhase()
    {
        currentTrialPhase++;
        Debug.Log("Starting Trial Phase " + currentTrialPhase);

        currentState = ExperimentState.Trial;
        currentStep = 1;
        stepTimer = stepDuration;

        // Switch screens
        if (welcomeScreen != null) welcomeScreen.SetActive(false);
        if (experimentScreen != null) experimentScreen.SetActive(true);
        if (phaseText != null) phaseText.gameObject.SetActive(true);

        // Show cylinders and set initial scale immediately
        if (changingCylinder != null) changingCylinder.SetActive(true);
        if (disappearingCylinder != null)
        {
            disappearingCylinder.SetActive(true);
            MakeVisible(disappearingCylinder);
        }
        if (disappearingObject != null)
        {
            disappearingObject.SetActive(true);
            MakeVisible(disappearingObject);
        }

        // Set initial random scale for changing cylinder (apply instantly)
        SetRandomScale();
        if (changingCylinder != null)
        {
            Vector3 s = changingCylinder.transform.localScale;
            changingCylinder.transform.localScale = new Vector3(targetScale, s.y, targetScale);
        }

        UpdateTrialUI();
    }

    void RunTrial()
    {
        stepTimer -= Time.deltaTime;
        SmoothScaleUpdate();
        UpdateTrialUI();

        if (stepTimer <= 0f)
        {
            // Move to next step
            currentStep++;

            if (currentStep > trialStepsPerPhase)
            {
                EndTrialPhase();
                return;
            }

            // Reset timer
            stepTimer = stepDuration;

            // Change scale of the changing cylinder
            SetRandomScale();

            // Make disappearing cylinder invisible after step 6
            if (currentStep > trialDisappearAfterStep)
            {
                if (disappearingCylinder != null) MakeInvisible(disappearingCylinder);
                if (disappearingObject != null) MakeInvisible(disappearingObject);
            }
        }
    }

    void EndTrialPhase()
    {
        Debug.Log("Trial Phase " + currentTrialPhase + " completed");

        if (currentTrialPhase < trialPhases)
        {
            // Start next trial phase
            StartTrialPhase();
        }
        else
        {
            // All trials complete, start main experiment
            StartExperiment();
        }
    }

    void StartExperiment()
    {
        Debug.Log("Starting Main Experiment");

        currentState = ExperimentState.Experiment;
        currentStep = 1;
        stepTimer = stepDuration;

        // Hide phase text during experiment
        if (phaseText != null) phaseText.gameObject.SetActive(false);

        // Make disappearing cylinder visible again for main experiment
        if (disappearingCylinder != null)
        {
            MakeVisible(disappearingCylinder);
        }
        if (disappearingObject != null)
        {
            MakeVisible(disappearingObject);
        }

        // Set initial random scale for changing cylinder (apply instantly)
        SetRandomScale();
        if (changingCylinder != null)
        {
            Vector3 s = changingCylinder.transform.localScale;
            changingCylinder.transform.localScale = new Vector3(targetScale, s.y, targetScale);
        }

        UpdateExperimentUI();
    }

    void RunExperiment()
    {
        stepTimer -= Time.deltaTime;
        SmoothScaleUpdate();
        UpdateExperimentUI();

        if (stepTimer <= 0f)
        {
            // Move to next step
            currentStep++;

            if (currentStep > experimentSteps)
            {
                EndExperiment();
                return;
            }

            // Reset timer
            stepTimer = stepDuration;

            // Change scale of the changing cylinder
            SetRandomScale();

            // Make disappearing cylinder invisible after step 30
            if (currentStep > experimentDisappearAfterStep)
            {
                if (disappearingCylinder != null) MakeInvisible(disappearingCylinder);
                if (disappearingObject != null) MakeInvisible(disappearingObject);
            }
        }
    }

    void SetRandomScale()
    {
        if (changingCylinder == null) return;

        targetScale = possibleScales[Random.Range(0, possibleScales.Length)];
    }

    void SmoothScaleUpdate()
    {
        if (changingCylinder == null) return;

        Vector3 currentScale = changingCylinder.transform.localScale;
        float newScale = Mathf.Lerp(currentScale.x, targetScale, Time.deltaTime * scaleTransitionSpeed);
        changingCylinder.transform.localScale = new Vector3(newScale, currentScale.y, newScale);
    }

    void MakeInvisible(GameObject obj)
    {
        Renderer renderer = obj.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.enabled = false;
        }

        Renderer[] childRenderers = obj.GetComponentsInChildren<Renderer>();
        foreach (Renderer r in childRenderers)
        {
            r.enabled = false;
        }
    }

    void MakeVisible(GameObject obj)
    {
        Renderer renderer = obj.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.enabled = true;
        }

        Renderer[] childRenderers = obj.GetComponentsInChildren<Renderer>();
        foreach (Renderer r in childRenderers)
        {
            r.enabled = true;
        }
    }

    void UpdateTrialUI()
    {
        if (phaseText != null)
        {
            phaseText.text = "Trial " + currentTrialPhase + " / " + trialPhases;
        }

        if (timerText != null)
        {
            timerText.text = "Time: " + stepTimer.ToString("F1") + "s";
        }

        if (stepText != null)
        {
            stepText.text = "Step: " + currentStep + " / " + trialStepsPerPhase;
        }
    }

    void UpdateExperimentUI()
    {
        if (phaseText != null)
        {
            phaseText.text = "Experiment";
        }

        if (timerText != null)
        {
            timerText.text = "Time: " + stepTimer.ToString("F1") + "s";
        }

        if (stepText != null)
        {
            stepText.text = "Step: " + currentStep + " / " + experimentSteps;
        }
    }

    void EndExperiment()
    {
        currentState = ExperimentState.Finished;

        if (phaseText != null)
        {
            phaseText.text = "Finished";
        }

        if (timerText != null)
        {
            timerText.text = "Experiment Complete!";
        }

        if (stepText != null)
        {
            stepText.text = "All steps completed";
        }
    }
}
