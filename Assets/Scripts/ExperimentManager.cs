using UnityEngine;
using UnityEngine.XR;
using TMPro;
using System.Collections;
using UnityEngine.UI;
using UnityEngine.Serialization;
using XRInputDevice = UnityEngine.XR.InputDevice;

public class ExperimentManager : MonoBehaviour
{
    public enum UICanvasMode
    {
        WorldFixed,
        FollowVRCamera
    }

    public enum RadialCenterTextMode
    {
        Hidden,
        TimeMmSs,
        PercentRemaining
    }

    [System.Serializable]
    public class AnalogDrivenObjectConfig
    {
        public Transform target;
        [Tooltip("Local X movement per 1 encoder unit.")]
        public float xMovePerAnalogUnit = 0f;
        [Tooltip("Local Y movement per 1 encoder unit.")]
        public float yMovePerAnalogUnit = 0.01f;
        [Tooltip("Local Z movement per 1 encoder unit.")]
        public float zMovePerAnalogUnit = 0f;
        [Tooltip("If true, X movement is inverted for this object.")]
        public bool invertXDirection = false;
        [Tooltip("If true, Y movement is inverted for this object.")]
        public bool invertYDirection = false;
        [Tooltip("If true, Z movement is inverted for this object.")]
        public bool invertZDirection = false;

        [HideInInspector] public Vector3 initialLocalPosition;
        [HideInInspector] public bool initialized;
    }

    [Header("UI References")]
    public GameObject welcomeScreen;
    public GameObject experimentScreen;
    public TextMeshProUGUI timerText;
    [Tooltip("Optional UI Image for a radial timer. Use Image Type=Filled and Fill Method=Radial360.")]
    public Image timerRadialFillImage;
    [Tooltip("If true, radial timer fill follows the exact countdown ratio. If false, it uses staged fill values like the bar.")]
    public bool radialUsesContinuousFill = true;
    [Header("Radial Timer Style")]
    [Tooltip("Auto-create a stylized radial ring when no radial Image is assigned.")]
    public bool autoCreateStyledRadialTimer = true;
    [Tooltip("Color of the static background ring.")]
    public Color radialBackgroundRingColor = new Color(1f, 1f, 1f, 0.35f);
    [Tooltip("Color of the progress arc.")]
    public Color radialProgressRingColor = new Color(1f, 0.52f, 0.05f, 1f);
    [Tooltip("If true, radial ring color follows timer stage colors (green/yellow/red).")]
    public bool radialUseStageColors = false;
    [Tooltip("How to display text inside the radial timer.")]
    public RadialCenterTextMode radialCenterTextMode = RadialCenterTextMode.TimeMmSs;
    [Tooltip("Optional center label for radial timer. If empty, one can be auto-created.")]
    public TextMeshProUGUI timerRadialCenterText;
    [Tooltip("Color of the center timer label.")]
    public Color radialCenterTextColor = new Color(1f, 1f, 1f, 0.96f);
    [Tooltip("Inner radius ratio for generated ring sprite. Higher = thinner ring.")]
    [Range(0.2f, 0.92f)] public float radialRingInnerRatio = 0.7f;
    [Tooltip("Generated ring texture size in pixels.")]
    [Range(64, 1024)] public int radialGeneratedSpriteSize = 256;
    [Tooltip("Auto-created radial size multiplier based on timer text rect.")]
    [Range(0.5f, 4f)] public float radialAutoSizeMultiplier = 1.8f;
    [FormerlySerializedAs("timerBarFill")]
    [Tooltip("3D timer bar object. Its local Y scale and renderer color are updated by timer stages.")]
    public GameObject timerBarObject;
    [Tooltip("Color when timer is high.")]
    public Color timerBarGreen = new Color(0.2f, 0.9f, 0.2f, 1f);
    [Tooltip("Color when timer is around half.")]
    public Color timerBarYellow = new Color(1f, 0.9f, 0.1f, 1f);
    [Tooltip("Color when timer is low.")]
    public Color timerBarRed = new Color(0.95f, 0.2f, 0.2f, 1f);
    [Tooltip("Remaining-time ratio above this threshold uses the GREEN stage.")]
    [Range(0f, 1f)] public float timerBarGreenThreshold = 0.66f;
    [Tooltip("Remaining-time ratio above this threshold (and below green threshold) uses the YELLOW stage.")]
    [Range(0f, 1f)] public float timerBarYellowThreshold = 0.33f;
    [Tooltip("Bar length for GREEN stage.")]
    [Range(0f, 1f)] public float timerBarGreenLength = 1f;
    [Tooltip("Bar length for YELLOW stage.")]
    [Range(0f, 1f)] public float timerBarYellowLength = 0.5f;
    [Tooltip("Bar length for RED stage.")]
    [Range(0f, 1f)] public float timerBarRedLength = 0.2f;
    public TextMeshProUGUI stepText;
    public TextMeshProUGUI totalStepText;
    public TextMeshProUGUI phaseText;
    [Tooltip("Optional explicit canvas reference. If empty, inferred from text/screen references.")]
    public Canvas uiCanvas;
    [Tooltip("Auto-configure UI canvas for XR visibility.")]
    public bool autoFixUICanvasForXR = true;
    [Tooltip("Whether UI should stay in world space or follow the VR camera.")]
    public UICanvasMode uiCanvasMode = UICanvasMode.WorldFixed;
    [Tooltip("UI canvas plane distance when using FollowVRCamera mode.")]
    public float uiCanvasPlaneDistance = 0.5f;
    [Tooltip("When WorldFixed is used, place the UI in front of the HMD once at start.")]
    public bool placeWorldUIInFrontOfCameraOnStart = true;
    [Tooltip("Distance from HMD when placing world-fixed UI at start.")]
    public float worldUIStartDistance = 1.6f;
    [Tooltip("Vertical offset when placing world-fixed UI at start.")]
    public float worldUIStartVerticalOffset = -0.1f;
    [Tooltip("Uniform scale used for world-fixed canvas.")]
    public float worldUICanvasScale = 0.002f;

    [Header("Cylinder References")]
    public GameObject changingCylinder;    // Cylinder that changes scale
    public GameObject disappearingCylinder; // Cylinder that disappears
    public GameObject disappearingObject;  // Additional object that disappears with the cylinder

    [Header("Training Phase")]
    [Tooltip("Enable or disable the training phase. If unchecked, the experiment starts directly.")]
    public bool enableTrainingPhase = true;

    [Header("Trial Settings")]
    public int trialPhases = 2;
    public int trialStepsPerPhase = 10;
    public int trialDisappearAfterStep = 6;

    [Header("Step Timing")]
    public float stepDuration = 3f;

    [Header("Single-Run Step Mode")]
    [Tooltip("Visible steps at experiment start before disappearing cylinder stays hidden.")]
    public int singleRunInitialVisibleSteps = 30;
    [Tooltip("Total experiment steps for overall counter (e.g., 220).")]
    public int singleRunTotalSteps = 220;
    [Tooltip("Steps where disappearing cylinder/object should reappear.")]
    public int[] singleRunReappearanceSteps = new int[] { 51, 71, 90, 110, 130, 150 };
    [Tooltip("How long each scheduled reappearance stays visible (seconds).")]
    public float singleRunReappearanceVisibleSeconds = 5f;

    public enum ExperimentState { Welcome, Trial, ReadyToStartExperiment, Experiment, Finished }
    private ExperimentState currentState = ExperimentState.Welcome;

    private bool isVisiblePhase = true;

    private int currentTrialPhase = 0;
    private int currentStep = 0;
    private int totalStep = 0;  // Running total across all phases
    private float stepTimer = 0f;

    public enum ScaleControlMode { AnalogInput, LatinSquareSequence }

    [Header("Scale Control")]
    [Tooltip("AnalogInput uses EncoderReceiver. LatinSquareSequence uses a counterbalanced randomized sequence.")]
    public ScaleControlMode scaleControlMode = ScaleControlMode.LatinSquareSequence;
    [Tooltip("Latin square row selector (e.g., participant index, 0-based).")]
    public int latinSquareRowIndex = 0;
    [Tooltip("If true, randomize sequence seed each run. If false, use latinSquareSeed.")]
    public bool latinUseRandomSeed = true;
    [Tooltip("Deterministic seed used when latinUseRandomSeed is false.")]
    public int latinSquareSeed = 12345;

    [Header("Blink Feedback")]
    [Tooltip("Short blink on changing-cylinder scale updates.")]
    public bool blinkOnScaleChange = true;
    [Tooltip("Short blink on timer rollover (3,2,1 -> blink -> 3,2,1).")]
    public bool blinkOnTimerRollover = true;
    [Tooltip("How long each blink stays off.")]
    public float blinkOffDuration = 0.08f;
    [Tooltip("Minimum time between scale blinks to avoid excessive flicker.")]
    public float scaleBlinkCooldown = 0.12f;

    [Header("Audio Feedback")]
    [Tooltip("Play a ping whenever the step advances.")]
    public bool playStepPing = true;
    [Tooltip("Optional AudioSource used to play step ping sounds. If empty, ping clip plays at main camera.")]
    public AudioSource stepPingAudioSource;
    [Tooltip("Optional ping clip. If empty, the AudioSource's assigned clip is used.")]
    public AudioClip stepPingClip;
    [Range(0f, 1f)]
    [Tooltip("Step ping volume.")]
    public float stepPingVolume = 1f;
    [Tooltip("Force step ping playback to 2D so it stays audible in XR regardless of source position.")]
    public bool forceStepPing2D = true;
    [Tooltip("Load step ping clip audio data at startup to avoid first-play dropouts on device builds.")]
    public bool preloadStepPingClip = true;

    [Header("Analog-Driven Objects")]
    [Tooltip("If unchecked, analog-driven objects are not updated by encoder input.")]
    public bool enableAnalogDrivenObjects = true;
    [Tooltip("Assign objects that should move along local Z based on encoder change.")]
    public AnalogDrivenObjectConfig[] analogDrivenObjects = new AnalogDrivenObjectConfig[0];

    [Header("Analog Input Mapping")]
    [Tooltip("Reference to the EncoderReceiver that gets UDP analog values")]
    public EncoderReceiver encoderReceiver;
    [Tooltip("Range added to initial analog value (e.g., 100 means initial to initial+100)")]
    public float analogRange = 140f;
    [Tooltip("Minimum scale value")]
    public float scaleMin = 0.2f;
    [Tooltip("Maximum scale value")]
    public float scaleMax = 0.55f;
    [Tooltip("Initial X/Z scale for the disappearing cylinder at phase start.")]
    public float disappearingStartScale = 0.2f;

    private float initialAnalogValue;  // Captured at experiment start
    private int scaleDebugCounter = 0;  // Counter for debug logging
    private bool analogInitialized = false;  // Flag to track if we have a valid initial value
    private bool analogDrivenObjectsWereEnabled = true;
    private bool latinInitialized = false;
    private int[] latinPermutation = new int[0];
    private float[] latinScaleLevels = new float[0];
    private int latinRow = 0;
    private int latinColumn = 0;
    private System.Random latinRng;
    private Coroutine changingCylinderBlinkRoutine;
    private Coroutine timerTextBlinkRoutine;
    private float lastScaleBlinkTime = -999f;
    private float lastAppliedScale = float.NaN;
    private float disappearingInitialRawValue = 0f;
    private bool disappearingRangeInitialized = false;
    private bool singleRunTimedVisibleActive = false;
    private float singleRunTimedVisibleEndTime = 0f;
    private int singleRunLastTriggeredStep = -1;
    private bool encoderBaselineCaptured = false;
    private bool baselineSyncPending = false;
    private int baselineStartPacketCount = 0;
    private Vector3 timerBarBaseLocalScale = Vector3.one;
    private bool timerBarBaseLocalScaleCaptured = false;
    private Renderer[] timerBarRenderers = new Renderer[0];
    private bool timerBarRenderersCached = false;
    private MaterialPropertyBlock timerBarColorPropertyBlock;
    private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorPropertyId = Shader.PropertyToID("_Color");
    private bool timerBarAxisLockWarningShown = false;
    [SerializeField] private RectTransform timerRadialRoot;
    [SerializeField] private Image timerRadialBackgroundImage;
    private Sprite generatedRadialRingSprite;
    private Texture2D generatedRadialRingTexture;
    private bool radialTimerConfigured = false;
    private AudioSource runtimeStepPingAudioSource;
    private bool stepPingSetupWarningShown = false;
    private bool stepPingClipLoadFailureWarningShown = false;

    // Public getters for data recording
    public ExperimentState CurrentState => currentState;
    public int CurrentTrialPhase => currentTrialPhase;
    public int CurrentStep => currentStep;
    public int TotalStep => totalStep;
    public int TotalExperimentSteps => Mathf.Max(1, singleRunTotalSteps);
    public float StepTimer => stepTimer;
    public float ChangingCylinderScale => changingCylinder != null ? changingCylinder.transform.localScale.x : 0f;
    public float DisappearingCylinderScale => disappearingCylinder != null ? disappearingCylinder.transform.localScale.x : 0f;
    public bool IsVisiblePhase => isVisiblePhase;
    public float InitialAnalogValue => initialAnalogValue;
    public float CurrentAnalogValue => GetCurrentAnalogValue();


    private XRInputDevice leftController;
    private XRInputDevice rightController;

    void Start()
    {
        Debug.Log("ExperimentManager started - press SPACEBAR to begin");
        ConfigureTimerBarObject();
        ConfigureRadialTimerUI();
        ConfigureStepPingAudio();

        if (autoFixUICanvasForXR)
        {
            StartCoroutine(ConfigureUICanvasForXR());
        }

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

        // Capture encoder baseline once per play session.
        QueueEncoderBaselineSyncIfNeeded();
    }

    void ConfigureTimerBarObject()
    {
        CacheTimerBarBaseScaleIfNeeded();
        CacheTimerBarRenderersIfNeeded();
    }

    void CacheTimerBarBaseScaleIfNeeded()
    {
        if (timerBarBaseLocalScaleCaptured) return;
        if (timerBarObject == null) return;

        timerBarBaseLocalScale = timerBarObject.transform.localScale;
        if (Mathf.Approximately(timerBarBaseLocalScale.y, 0f))
        {
            timerBarBaseLocalScale.y = 1f;
        }
        timerBarBaseLocalScaleCaptured = true;
    }

    void CacheTimerBarRenderersIfNeeded()
    {
        if (timerBarRenderersCached) return;
        if (timerBarObject == null) return;

        timerBarRenderers = timerBarObject.GetComponentsInChildren<Renderer>(true);
        timerBarRenderersCached = true;
    }

    void ConfigureRadialTimerUI()
    {
        TryResolveRadialReferences();
        EnsureRadialFillImageAttachedToCanvas();
        TryResolveRadialReferences();

        if (timerRadialFillImage == null && autoCreateStyledRadialTimer)
        {
            CreateAutoRadialTimerUI();
        }

        if (timerRadialFillImage == null)
        {
            radialTimerConfigured = false;
            return;
        }

        RectTransform radialParent = timerRadialRoot != null
            ? timerRadialRoot
            : timerRadialFillImage.rectTransform.parent as RectTransform;

        if (timerRadialBackgroundImage == null && radialParent != null)
        {
            timerRadialBackgroundImage = CreateRadialImageChild("BackgroundRing", radialParent, false);
            CopyRectTransformLayout(timerRadialFillImage.rectTransform, timerRadialBackgroundImage.rectTransform);
            int fillIndex = timerRadialFillImage.transform.GetSiblingIndex();
            timerRadialBackgroundImage.transform.SetSiblingIndex(Mathf.Max(0, fillIndex - 1));
        }

        if (timerRadialCenterText == null && radialParent != null)
        {
            timerRadialCenterText = CreateRadialCenterText(radialParent);
            CopyRectTransformLayout(timerRadialFillImage.rectTransform, timerRadialCenterText.rectTransform);
            timerRadialCenterText.transform.SetAsLastSibling();
        }

        ConfigureRadialImage(timerRadialFillImage, radialProgressRingColor, true);
        if (timerRadialBackgroundImage != null)
        {
            ConfigureRadialImage(timerRadialBackgroundImage, radialBackgroundRingColor, false);
            timerRadialBackgroundImage.fillAmount = 1f;
        }

        if (timerRadialCenterText != null)
        {
            timerRadialCenterText.alignment = TextAlignmentOptions.Center;
            timerRadialCenterText.enableWordWrapping = false;
            timerRadialCenterText.raycastTarget = false;
            timerRadialCenterText.color = radialCenterTextColor;
            if (timerText != null && timerText.font != null)
            {
                timerRadialCenterText.font = timerText.font;
            }
        }

        radialTimerConfigured = true;
    }

    void TryResolveRadialReferences()
    {
        if (timerRadialFillImage != null && timerRadialRoot == null)
        {
            timerRadialRoot = timerRadialFillImage.rectTransform.parent as RectTransform;
        }

        if (timerRadialRoot != null)
        {
            if (timerRadialFillImage == null)
            {
                timerRadialFillImage = FindChildImageByName(timerRadialRoot, "ProgressRing");
            }

            if (timerRadialBackgroundImage == null)
            {
                timerRadialBackgroundImage = FindChildImageByName(timerRadialRoot, "BackgroundRing");
            }

            if (timerRadialCenterText == null)
            {
                timerRadialCenterText = FindChildTextByName(timerRadialRoot, "CenterText");
            }
        }
    }

    void EnsureRadialFillImageAttachedToCanvas()
    {
        if (timerRadialFillImage == null) return;

        RectTransform fillRect = timerRadialFillImage.rectTransform;
        if (fillRect == null) return;

        Canvas currentCanvas = timerRadialFillImage.GetComponentInParent<Canvas>(true);
        Canvas targetCanvas = ResolveUICanvas();
        bool isUnderTargetCanvas = currentCanvas != null && (targetCanvas == null || currentCanvas == targetCanvas);
        bool hasParent = fillRect.parent != null;
        bool isUnderConfiguredRoot = timerRadialRoot != null && fillRect.parent == timerRadialRoot;
        if ((isUnderTargetCanvas && hasParent) || isUnderConfiguredRoot) return;

        RectTransform targetParent = timerRadialRoot != null
            ? timerRadialRoot
            : (timerText != null
                ? timerText.rectTransform.parent as RectTransform
                : (targetCanvas != null ? targetCanvas.transform as RectTransform : null));

        if (targetParent == null)
        {
            Debug.LogWarning("ExperimentManager: Radial timer Image is not under a Canvas and no fallback parent was found.");
            return;
        }

        fillRect.SetParent(targetParent, false);
        if (timerRadialRoot != null)
        {
            StretchRectToParent(fillRect);
        }
        else if (timerText != null)
        {
            CopyRectTransformLayout(timerText.rectTransform, fillRect);
        }
        else
        {
            fillRect.anchorMin = new Vector2(0.5f, 0.5f);
            fillRect.anchorMax = new Vector2(0.5f, 0.5f);
            fillRect.pivot = new Vector2(0.5f, 0.5f);
            fillRect.anchoredPosition = Vector2.zero;
            fillRect.sizeDelta = new Vector2(180f, 180f);
        }

        if (timerRadialBackgroundImage != null)
        {
            RectTransform bgRect = timerRadialBackgroundImage.rectTransform;
            if (bgRect != null)
            {
                bgRect.SetParent(targetParent, false);
                if (timerRadialRoot != null)
                {
                    StretchRectToParent(bgRect);
                }
                else
                {
                    CopyRectTransformLayout(fillRect, bgRect);
                }
            }
        }

        if (timerRadialCenterText != null)
        {
            RectTransform centerRect = timerRadialCenterText.rectTransform;
            if (centerRect != null)
            {
                centerRect.SetParent(targetParent, false);
                if (timerRadialRoot != null)
                {
                    StretchRectToParent(centerRect);
                }
                else
                {
                    CopyRectTransformLayout(fillRect, centerRect);
                }
            }
        }

        Debug.LogWarning("ExperimentManager: Radial timer Image was not under the active Canvas and has been re-parented automatically.");
    }

    void CopyRectTransformLayout(RectTransform from, RectTransform to)
    {
        if (from == null || to == null) return;

        to.anchorMin = from.anchorMin;
        to.anchorMax = from.anchorMax;
        to.pivot = from.pivot;
        to.anchoredPosition = from.anchoredPosition;
        to.sizeDelta = from.sizeDelta;
        to.localRotation = from.localRotation;
        to.localScale = from.localScale;
    }

    void ApplyRadialRootTemplateLayout(RectTransform templateRect)
    {
        if (timerRadialRoot == null) return;

        if (templateRect != null)
        {
            timerRadialRoot.anchorMin = templateRect.anchorMin;
            timerRadialRoot.anchorMax = templateRect.anchorMax;
            timerRadialRoot.pivot = templateRect.pivot;
            timerRadialRoot.anchoredPosition = templateRect.anchoredPosition;
            timerRadialRoot.localRotation = templateRect.localRotation;
            timerRadialRoot.localScale = templateRect.localScale;

            float templateSize = Mathf.Max(80f, Mathf.Max(templateRect.rect.width, templateRect.rect.height));
            float radialSize = templateSize * Mathf.Max(0.5f, radialAutoSizeMultiplier);
            timerRadialRoot.sizeDelta = new Vector2(radialSize, radialSize);
            return;
        }

        timerRadialRoot.anchorMin = new Vector2(0.5f, 0.5f);
        timerRadialRoot.anchorMax = new Vector2(0.5f, 0.5f);
        timerRadialRoot.pivot = new Vector2(0.5f, 0.5f);
        timerRadialRoot.anchoredPosition = Vector2.zero;
        timerRadialRoot.sizeDelta = new Vector2(180f, 180f);
    }

    Image FindChildImageByName(RectTransform parent, string childName)
    {
        if (parent == null) return null;

        Transform t = parent.Find(childName);
        if (t != null)
        {
            return t.GetComponent<Image>();
        }

        return null;
    }

    TextMeshProUGUI FindChildTextByName(RectTransform parent, string childName)
    {
        if (parent == null) return null;

        Transform t = parent.Find(childName);
        if (t != null)
        {
            return t.GetComponent<TextMeshProUGUI>();
        }

        return null;
    }

    void StretchRectToParent(RectTransform rect)
    {
        if (rect == null) return;

        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.anchoredPosition = Vector2.zero;
        rect.localRotation = Quaternion.identity;
        rect.localScale = Vector3.one;
    }

    void CreateAutoRadialTimerUI()
    {
        if (timerRadialFillImage != null) return;

        RectTransform templateRect = timerText != null ? timerText.rectTransform : null;
        Transform parent = templateRect != null ? templateRect.parent : ResolveUICanvas()?.transform;
        if (timerRadialRoot == null)
        {
            if (parent == null) return;

            GameObject rootObj = new GameObject("StyledRadialTimer", typeof(RectTransform));
            timerRadialRoot = rootObj.GetComponent<RectTransform>();
            timerRadialRoot.SetParent(parent, false);
            ApplyRadialRootTemplateLayout(templateRect);
        }

        if (timerRadialBackgroundImage == null)
        {
            timerRadialBackgroundImage = FindChildImageByName(timerRadialRoot, "BackgroundRing");
        }
        if (timerRadialBackgroundImage == null)
        {
            timerRadialBackgroundImage = CreateRadialImageChild("BackgroundRing", timerRadialRoot, false);
        }

        timerRadialFillImage = FindChildImageByName(timerRadialRoot, "ProgressRing");
        if (timerRadialFillImage == null)
        {
            timerRadialFillImage = CreateRadialImageChild("ProgressRing", timerRadialRoot, true);
        }

        if (timerRadialCenterText == null)
        {
            timerRadialCenterText = FindChildTextByName(timerRadialRoot, "CenterText");
        }
        if (timerRadialCenterText == null)
        {
            timerRadialCenterText = CreateRadialCenterText(timerRadialRoot);
        }

        StretchRectToParent(timerRadialBackgroundImage != null ? timerRadialBackgroundImage.rectTransform : null);
        StretchRectToParent(timerRadialFillImage != null ? timerRadialFillImage.rectTransform : null);
        StretchRectToParent(timerRadialCenterText != null ? timerRadialCenterText.rectTransform : null);

        if (timerRadialBackgroundImage != null)
        {
            timerRadialBackgroundImage.transform.SetSiblingIndex(0);
        }
        if (timerRadialFillImage != null && timerRadialRoot != null)
        {
            timerRadialFillImage.transform.SetSiblingIndex(Mathf.Min(1, Mathf.Max(0, timerRadialRoot.childCount - 1)));
        }
        if (timerRadialCenterText != null)
        {
            timerRadialCenterText.transform.SetAsLastSibling();
        }

        timerRadialRoot.gameObject.SetActive(false);
    }

    Image CreateRadialImageChild(string name, RectTransform parent, bool foreground)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image image = go.GetComponent<Image>();
        image.raycastTarget = false;

        if (foreground)
        {
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Radial360;
            image.fillOrigin = (int)Image.Origin360.Top;
            image.fillClockwise = true;
            image.fillAmount = 1f;
        }
        else
        {
            image.type = Image.Type.Simple;
        }

        return image;
    }

    TextMeshProUGUI CreateRadialCenterText(RectTransform parent)
    {
        GameObject go = new GameObject("CenterText", typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        TextMeshProUGUI label = go.AddComponent<TextMeshProUGUI>();
        label.alignment = TextAlignmentOptions.Center;
        label.enableWordWrapping = false;
        label.raycastTarget = false;
        label.fontSize = timerText != null ? timerText.fontSize * 0.95f : 42f;
        label.color = radialCenterTextColor;
        label.fontStyle = FontStyles.Bold;
        return label;
    }

    void ConfigureRadialImage(Image image, Color color, bool isProgress)
    {
        if (image == null) return;

        image.sprite = GetOrCreateRadialRingSprite();
        image.color = color;
        image.raycastTarget = false;

        if (isProgress)
        {
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Radial360;
            image.fillOrigin = (int)Image.Origin360.Top;
            image.fillClockwise = true;
        }
        else
        {
            image.type = Image.Type.Simple;
        }
    }

    Sprite GetOrCreateRadialRingSprite()
    {
        if (generatedRadialRingSprite != null) return generatedRadialRingSprite;

        int size = Mathf.Clamp(radialGeneratedSpriteSize, 64, 1024);
        float innerRatio = Mathf.Clamp(radialRingInnerRatio, 0.2f, 0.92f);
        generatedRadialRingTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        generatedRadialRingTexture.wrapMode = TextureWrapMode.Clamp;
        generatedRadialRingTexture.filterMode = FilterMode.Bilinear;

        Color32[] pixels = new Color32[size * size];
        float center = (size - 1) * 0.5f;
        float outerRadius = center;
        float innerRadius = outerRadius * innerRatio;
        float edgeSmooth = Mathf.Max(1f, size * 0.01f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);

                float outerAlpha = 1f - Mathf.Clamp01((distance - (outerRadius - edgeSmooth)) / (edgeSmooth * 2f));
                float innerAlpha = Mathf.Clamp01((distance - (innerRadius - edgeSmooth)) / (edgeSmooth * 2f));
                float alpha = outerAlpha * innerAlpha;
                byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        }

        generatedRadialRingTexture.SetPixels32(pixels);
        generatedRadialRingTexture.Apply(false, false);

        generatedRadialRingSprite = Sprite.Create(
            generatedRadialRingTexture,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            size,
            0,
            SpriteMeshType.FullRect);

        return generatedRadialRingSprite;
    }

    bool IsRadialTimerVisible()
    {
        if (timerRadialRoot != null)
        {
            return timerRadialRoot.gameObject.activeInHierarchy;
        }

        if (timerRadialFillImage != null && timerRadialFillImage.gameObject.activeInHierarchy && timerRadialFillImage.enabled)
        {
            return true;
        }

        if (timerRadialCenterText != null && timerRadialCenterText.gameObject.activeInHierarchy && timerRadialCenterText.enabled)
        {
            return true;
        }

        if (timerRadialBackgroundImage != null && timerRadialBackgroundImage.gameObject.activeInHierarchy && timerRadialBackgroundImage.enabled)
        {
            return true;
        }

        return false;
    }

    void SetRadialTimerVisible(bool visible)
    {
        if (timerRadialRoot != null)
        {
            timerRadialRoot.gameObject.SetActive(visible);
            return;
        }

        if (timerRadialFillImage != null)
        {
            timerRadialFillImage.gameObject.SetActive(visible);
            timerRadialFillImage.enabled = visible;
        }

        if (timerRadialBackgroundImage != null)
        {
            timerRadialBackgroundImage.gameObject.SetActive(visible);
            timerRadialBackgroundImage.enabled = visible;
        }

        if (timerRadialCenterText != null)
        {
            timerRadialCenterText.gameObject.SetActive(visible);
            timerRadialCenterText.enabled = visible;
        }
    }

    void UpdateRadialCenterLabel(float normalized)
    {
        if (timerRadialCenterText == null) return;

        switch (radialCenterTextMode)
        {
            case RadialCenterTextMode.Hidden:
                timerRadialCenterText.enabled = false;
                break;
            case RadialCenterTextMode.PercentRemaining:
                timerRadialCenterText.enabled = true;
                timerRadialCenterText.text = Mathf.RoundToInt(Mathf.Clamp01(normalized) * 100f) + "%";
                break;
            case RadialCenterTextMode.TimeMmSs:
            default:
                timerRadialCenterText.enabled = true;
                timerRadialCenterText.text = FormatTimerAsMmSs(stepTimer);
                break;
        }
    }

    string FormatTimerAsMmSs(float seconds)
    {
        int totalSeconds = Mathf.Max(0, Mathf.CeilToInt(seconds));
        int mins = totalSeconds / 60;
        int secs = totalSeconds % 60;
        return mins.ToString("00") + ":" + secs.ToString("00");
    }

    IEnumerator ConfigureUICanvasForXR()
    {
        Canvas canvas = ResolveUICanvas();
        if (canvas == null) yield break;

        // XR camera can appear a frame later.
        Camera targetCamera = Camera.main;
        int retries = 30;
        while (targetCamera == null && retries-- > 0)
        {
            yield return null;
            targetCamera = Camera.main;
        }

        if (uiCanvasMode == UICanvasMode.FollowVRCamera && targetCamera != null)
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = targetCamera;
            canvas.planeDistance = Mathf.Max(0.1f, uiCanvasPlaneDistance);
        }
        else
        {
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = null;
        }

        RectTransform canvasRect = canvas.transform as RectTransform;
        if (canvasRect != null)
        {
            if (uiCanvasMode == UICanvasMode.WorldFixed)
            {
                if (placeWorldUIInFrontOfCameraOnStart && targetCamera != null)
                {
                    Vector3 offset = targetCamera.transform.forward * Mathf.Max(0.2f, worldUIStartDistance) +
                                     Vector3.up * worldUIStartVerticalOffset;
                    Vector3 canvasPos = targetCamera.transform.position + offset;
                    canvasRect.position = canvasPos;
                    canvasRect.rotation = Quaternion.LookRotation(targetCamera.transform.position - canvasPos, Vector3.up);
                }

                float safeWorldScale = Mathf.Max(0.0001f, worldUICanvasScale);
                canvasRect.localScale = Vector3.one * safeWorldScale;
                yield break;
            }

            Vector3 s = canvasRect.localScale;
            if (Mathf.Approximately(s.x, 0f) || Mathf.Approximately(s.y, 0f) || Mathf.Approximately(s.z, 0f))
            {
                canvasRect.localScale = Vector3.one;
                Debug.LogWarning("ExperimentManager: UI Canvas scale was zero. Reset to (1,1,1) for visibility.");
            }
        }
    }

    Canvas ResolveUICanvas()
    {
        if (uiCanvas != null) return uiCanvas;

        if (timerText != null)
        {
            Canvas c = timerText.GetComponentInParent<Canvas>(true);
            if (c != null) return c;
        }

        if (welcomeScreen != null)
        {
            Canvas c = welcomeScreen.GetComponentInParent<Canvas>(true);
            if (c != null) return c;
        }

        if (experimentScreen != null)
        {
            Canvas c = experimentScreen.GetComponentInParent<Canvas>(true);
            if (c != null) return c;
        }

        return FindAnyObjectByType<Canvas>();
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
        // Keep trying in all states so baseline can be captured once right after Play.
        TryFinalizeEncoderBaselineSync();

        switch (currentState)
        {
            case ExperimentState.Welcome:
                HandleWelcomeInput();
                break;
            case ExperimentState.Trial:
                RunTrial();
                break;
            case ExperimentState.ReadyToStartExperiment:
                HandleReadyToStartExperimentInput();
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
        bool spacePressed = IsSpacePressedThisFrame();

        if (spacePressed)
        {
            if (enableTrainingPhase)
                StartTrialPhase();
            else
                StartExperimentDirectly();
            return;
        }

        // Check for any VR controller button
        if (IsAnyVRButtonPressed())
        {
            if (enableTrainingPhase)
            {
                Debug.Log("VR button pressed - starting trial");
                StartTrialPhase();
            }
            else
            {
                Debug.Log("VR button pressed - starting experiment (training disabled)");
                StartExperimentDirectly();
            }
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

        InitializeScaleControl("Trial");

        UpdateTrialUI();
    }

    void RunTrial()
    {
        stepTimer -= Time.deltaTime;
        SmoothScaleUpdate();
        UpdateTrialUI();

        if (stepTimer <= 0f)
        {
            TriggerTimerTextBlink();

            // Move to next step
            currentStep++;
            PlayStepPing();

            if (currentStep > trialStepsPerPhase)
            {
                EndTrialPhase();
                return;
            }

            // Reset timer
            stepTimer = stepDuration;

            if (scaleControlMode == ScaleControlMode.LatinSquareSequence)
            {
                ApplyNextLatinSquareScale("Trial");
            }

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
            // All trials complete, wait for participant confirmation
            ShowStartExperimentPrompt();
        }
    }

    void ShowStartExperimentPrompt()
    {
        currentState = ExperimentState.ReadyToStartExperiment;
        stepTimer = stepDuration;

        if (welcomeScreen != null) welcomeScreen.SetActive(false);
        if (experimentScreen != null) experimentScreen.SetActive(true);
        if (phaseText != null) phaseText.gameObject.SetActive(true);

        if (phaseText != null)
        {
            phaseText.text = "Training Complete";
        }

        ShowTimerStatusText("Start Experiment");

        if (stepText != null)
        {
            stepText.text = "Press Spacebar";
        }

        if (totalStepText != null)
        {
            totalStepText.text = "Total Step: 0 / " + TotalExperimentSteps;
        }

        Debug.Log("Training complete. Waiting for Spacebar/VR input to start experiment.");
    }

    void StartExperimentDirectly()
    {
        Debug.Log("Training phase disabled - starting experiment directly");

        // Switch screens
        if (welcomeScreen != null) welcomeScreen.SetActive(false);
        if (experimentScreen != null) experimentScreen.SetActive(true);

        // Show cylinders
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

        StartExperiment();
    }

    void StartExperiment()
    {
        Debug.Log("Starting Main Experiment");

        currentState = ExperimentState.Experiment;
        currentStep = 1;
        totalStep = 1;
        stepTimer = stepDuration;

        int total = Mathf.Max(1, singleRunTotalSteps);
        int initialVisible = Mathf.Clamp(singleRunInitialVisibleSteps, 0, total);
        isVisiblePhase = true;
        currentStep = 1;
        totalStep = 1;
        singleRunTimedVisibleActive = false;
        singleRunTimedVisibleEndTime = 0f;
        singleRunLastTriggeredStep = -1;

        if (initialVisible <= 0)
        {
            if (disappearingCylinder != null) MakeInvisible(disappearingCylinder);
            if (disappearingObject != null) MakeInvisible(disappearingObject);
            isVisiblePhase = false;
        }
        else
        {
            if (disappearingCylinder != null) MakeVisible(disappearingCylinder);
            if (disappearingObject != null) MakeVisible(disappearingObject);
            isVisiblePhase = true;
        }

        // Show phase text during experiment
        if (phaseText != null) phaseText.gameObject.SetActive(true);

        // Make disappearing cylinder visible again for main experiment
        if (disappearingCylinder != null)
        {
            MakeVisible(disappearingCylinder);
        }
        if (disappearingObject != null)
        {
            MakeVisible(disappearingObject);
        }

        InitializeScaleControl("Experiment");

        UpdateExperimentUI();
    }

    void RunExperiment()
    {
        SmoothScaleUpdate();
        UpdateSingleRunVisibilitySchedule();
        stepTimer -= Time.deltaTime;
        UpdateExperimentUI();

        if (stepTimer <= 0f)
        {
            TriggerTimerTextBlink();

            if (totalStep >= TotalExperimentSteps)
            {
                EndExperiment();
                return;
            }

            currentStep++;
            totalStep++;
            PlayStepPing();

            stepTimer = stepDuration;
            UpdateSingleRunVisibilitySchedule();

            if (scaleControlMode == ScaleControlMode.LatinSquareSequence)
            {
                ApplyNextLatinSquareScale("Experiment");
            }
        }
    }

    void HandleReadyToStartExperimentInput()
    {
        if (IsSpacePressedThisFrame())
        {
            Debug.Log("Spacebar pressed - starting main experiment");
            StartExperiment();
            return;
        }

        if (IsAnyVRButtonPressed())
        {
            Debug.Log("VR button pressed - starting main experiment");
            StartExperiment();
        }
    }

    bool IsSpacePressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        // Try new Input System when the package is installed and enabled.
        try
        {
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
            {
                Debug.Log("Spacebar pressed (new Input System)");
                return true;
            }
        }
        catch { }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        // Fall back to the legacy Input Manager for this project configuration.
        try
        {
            if (Input.GetKeyDown(KeyCode.Space))
            {
                Debug.Log("Spacebar pressed (legacy Input)");
                return true;
            }
        }
        catch { }
#endif

        return false;
    }

    void InitializeScaleControl(string contextLabel)
    {
        // Start in a known visual state immediately.
        SetDisappearingCylinderScale(disappearingStartScale);
        InitializeAnalogDrivenObjectsBaseline();

        if (encoderReceiver == null)
        {
            baselineSyncPending = false;
        }
        else if (encoderReceiver.PacketCount <= 0)
        {
            // No packets yet; wait for the first fresh packet to capture baseline.
            analogInitialized = false;
            QueueEncoderBaselineSyncIfNeeded();
        }
        else
        {
            // Re-capture baseline whenever scale control is initialized so response
            // remains sensitive around the participant's current position.
            disappearingInitialRawValue = encoderReceiver.RawEncoderValueFloat;
            baselineSyncPending = false;
            disappearingRangeInitialized = true;
            encoderBaselineCaptured = true;
            analogInitialized = false;
            encoderReceiver.CaptureEncoderOffset();

            Debug.Log(contextLabel + " baseline recaptured at raw=" + disappearingInitialRawValue);
        }

        if (scaleControlMode == ScaleControlMode.AnalogInput)
        {
            if (encoderBaselineCaptured && !analogInitialized)
            {
                CaptureInitialAnalogValue();
            }
            SetChangingCylinderScale(scaleMin);
            Debug.Log(contextLabel + " initial scale set to: " + scaleMin + " (AnalogInput mode)");
            return;
        }

        InitializeLatinSquareSequence();
        ApplyNextLatinSquareScale(contextLabel);
    }

    void UpdateSingleRunVisibilitySchedule()
    {
        int initialVisible = Mathf.Clamp(singleRunInitialVisibleSteps, 0, TotalExperimentSteps);
        float visibleDuration = Mathf.Max(0f, singleRunReappearanceVisibleSeconds);

        if (totalStep <= initialVisible)
        {
            if (disappearingCylinder != null) MakeVisible(disappearingCylinder);
            if (disappearingObject != null) MakeVisible(disappearingObject);
            isVisiblePhase = true;
            return;
        }

        if (singleRunTimedVisibleActive)
        {
            if (Time.time <= singleRunTimedVisibleEndTime)
            {
                if (disappearingCylinder != null) MakeVisible(disappearingCylinder);
                if (disappearingObject != null) MakeVisible(disappearingObject);
                isVisiblePhase = true;
                return;
            }

            singleRunTimedVisibleActive = false;
        }

        if (IsSingleRunReappearanceStep(totalStep) && singleRunLastTriggeredStep != totalStep)
        {
            singleRunLastTriggeredStep = totalStep;
            singleRunTimedVisibleActive = true;
            singleRunTimedVisibleEndTime = Time.time + visibleDuration;

            if (disappearingCylinder != null) MakeVisible(disappearingCylinder);
            if (disappearingObject != null) MakeVisible(disappearingObject);
            isVisiblePhase = true;
            return;
        }

        if (disappearingCylinder != null) MakeInvisible(disappearingCylinder);
        if (disappearingObject != null) MakeInvisible(disappearingObject);
        isVisiblePhase = false;
    }

    bool IsSingleRunReappearanceStep(int step)
    {
        if (singleRunReappearanceSteps == null) return false;

        for (int i = 0; i < singleRunReappearanceSteps.Length; i++)
        {
            if (singleRunReappearanceSteps[i] == step) return true;
        }

        return false;
    }

    float GetCurrentAnalogValue()
    {
        if (encoderReceiver == null) return 0f;
        return encoderReceiver.EncoderValueFloat;
    }

    void CaptureInitialAnalogValue()
    {
        initialAnalogValue = GetCurrentAnalogValue();
        analogInitialized = true;
        latinInitialized = false;
        scaleDebugCounter = 0;  // Reset debug counter
        Debug.Log("=== ANALOG MAPPING INITIALIZED ===");
        Debug.Log("First encoder value received: " + initialAnalogValue);
        Debug.Log("Analog range: " + initialAnalogValue + " to " + (initialAnalogValue + analogRange));
        Debug.Log("Scale range: " + scaleMin + " to " + scaleMax);
        Debug.Log("==================================");
    }

    float MapAnalogToScale()
    {
        float currentAnalog = GetCurrentAnalogValue();
        float safeRange = Mathf.Max(analogRange, 0.0001f);
        float analogDelta = Mathf.Abs(currentAnalog - initialAnalogValue);

        // Normalize based on distance from the captured start value.
        // This supports either rotation direction instead of clamping one side to 0.
        float normalized = Mathf.Clamp01(analogDelta / safeRange);

        // Map to scale range and keep millimeter-ish precision for decimal scales.
        float scale = Mathf.Lerp(scaleMin, scaleMax, normalized);
        float mappedScale = Mathf.Round(scale * 1000f) / 1000f;

        // Debug log for first 10 updates only
        if (scaleDebugCounter < 10)
        {
            Debug.Log("Analog: " + currentAnalog + " | Delta: " + analogDelta + " | Normalized: " + normalized.ToString("F3") + " | Scale: " + mappedScale);
            scaleDebugCounter++;
        }

        return mappedScale;
    }

    void UpdateScaleFromAnalog()
    {
        if (changingCylinder == null || encoderReceiver == null) return;
        if (!analogInitialized) return;

        float newScale = MapAnalogToScale();
        SetChangingCylinderScale(newScale);
    }

    void InitializeLatinSquareSequence()
    {
        // Fixed 10-level set for Latin-square mode: one unique value per 10 steps.
        latinScaleLevels = new float[] { 0.20f, 0.30f, 0.40f, 0.50f, 0.60f };
        int count = latinScaleLevels.Length;
        latinPermutation = new int[count];
        int chosenSeed = latinUseRandomSeed ? System.Environment.TickCount : latinSquareSeed;
        latinRng = new System.Random(chosenSeed);
        ShuffleLatinPermutation();

        latinRow = Mod(latinSquareRowIndex, count);
        latinColumn = 0;
        latinInitialized = true;
        analogInitialized = false;
        Debug.Log("LatinSquareSequence initialized. Seed=" + chosenSeed +
                  ", Levels=" + count + " (custom 10-value set), StartRow=" + latinRow);
    }

    void ApplyNextLatinSquareScale(string contextLabel)
    {
        if (changingCylinder == null) return;
        if (!latinInitialized || latinScaleLevels.Length == 0 || latinPermutation.Length == 0)
        {
            InitializeLatinSquareSequence();
        }

        int count = latinScaleLevels.Length;
        int latinIndex = (latinColumn + latinRow) % count;
        int permutedIndex = latinPermutation[latinIndex];
        float nextScale = latinScaleLevels[permutedIndex];

        SetChangingCylinderScale(nextScale);

        latinColumn++;
        if (latinColumn >= count)
        {
            latinColumn = 0;
            ShuffleLatinPermutation();
        }

        Debug.Log(contextLabel + " scale set (LatinSquareSequence): " + nextScale +
                  " [row=" + latinRow + ", col=" + latinColumn + "]");
    }

    void ShuffleLatinPermutation()
    {
        if (latinPermutation == null || latinPermutation.Length == 0) return;

        for (int i = 0; i < latinPermutation.Length; i++)
        {
            latinPermutation[i] = i;
        }

        if (latinRng == null)
        {
            int fallbackSeed = latinUseRandomSeed ? System.Environment.TickCount : latinSquareSeed;
            latinRng = new System.Random(fallbackSeed);
        }

        for (int i = latinPermutation.Length - 1; i > 0; i--)
        {
            int j = latinRng.Next(0, i + 1);
            int temp = latinPermutation[i];
            latinPermutation[i] = latinPermutation[j];
            latinPermutation[j] = temp;
        }
    }

    void SetChangingCylinderScale(float xzScale)
    {
        if (changingCylinder == null) return;
        Vector3 currentScale = changingCylinder.transform.localScale;
        bool hasPreviousScale = !float.IsNaN(lastAppliedScale);
        bool scaleChanged = !Mathf.Approximately(currentScale.x, xzScale);
        changingCylinder.transform.localScale = new Vector3(xzScale, currentScale.y, xzScale);
        lastAppliedScale = xzScale;

        if (hasPreviousScale && scaleChanged)
        {
            TriggerScaleChangeBlink();
        }
    }

    void SetDisappearingCylinderScale(float xzScale)
    {
        if (disappearingCylinder == null) return;
        disappearingCylinder.transform.localScale = new Vector3(xzScale, 0.2f, xzScale);
    }

    void InitializeAnalogDrivenObjectsBaseline()
    {
        if (analogDrivenObjects == null) return;

        for (int i = 0; i < analogDrivenObjects.Length; i++)
        {
            AnalogDrivenObjectConfig cfg = analogDrivenObjects[i];
            if (cfg == null || cfg.target == null)
            {
                if (cfg != null) cfg.initialized = false;
                continue;
            }

            cfg.initialLocalPosition = cfg.target.localPosition;
            cfg.initialized = true;
        }
    }

    int Mod(int value, int modulo)
    {
        if (modulo <= 0) return 0;
        int result = value % modulo;
        return result < 0 ? result + modulo : result;
    }

    void TriggerScaleChangeBlink()
    {
        if (!blinkOnScaleChange || changingCylinder == null) return;
        if (!changingCylinder.activeInHierarchy) return;
        if (Time.time - lastScaleBlinkTime < Mathf.Max(0f, scaleBlinkCooldown)) return;

        lastScaleBlinkTime = Time.time;

        if (changingCylinderBlinkRoutine != null)
        {
            StopCoroutine(changingCylinderBlinkRoutine);
        }
        changingCylinderBlinkRoutine = StartCoroutine(BlinkChangingCylinderRoutine());
    }

    void TriggerTimerTextBlink()
    {
        if (!blinkOnTimerRollover) return;

        bool canBlinkBar = timerBarObject != null && timerBarObject.activeInHierarchy;
        bool canBlinkRadial = IsRadialTimerVisible();
        bool canBlinkText = timerText != null && timerText.gameObject.activeInHierarchy;
        if (!canBlinkBar && !canBlinkRadial && !canBlinkText) return;

        if (timerTextBlinkRoutine != null)
        {
            StopCoroutine(timerTextBlinkRoutine);
        }
        timerTextBlinkRoutine = StartCoroutine(BlinkTimerTextRoutine());
    }

    void ConfigureStepPingAudio()
    {
        TryLoadStepPingClipAudioData();

        AudioSource source = ResolveStepPingAudioSource();
        if (source == null) return;

        source.playOnAwake = false;
        if (forceStepPing2D)
        {
            source.spatialBlend = 0f;
        }
    }

    AudioSource ResolveStepPingAudioSource()
    {
        if (stepPingAudioSource != null) return stepPingAudioSource;
        if (runtimeStepPingAudioSource != null) return runtimeStepPingAudioSource;

        GameObject runtimeAudio = new GameObject("StepPingAudioRuntime");
        runtimeAudio.transform.SetParent(transform, false);

        runtimeStepPingAudioSource = runtimeAudio.AddComponent<AudioSource>();
        runtimeStepPingAudioSource.playOnAwake = false;
        runtimeStepPingAudioSource.loop = false;
        runtimeStepPingAudioSource.dopplerLevel = 0f;
        runtimeStepPingAudioSource.spatialBlend = 0f;
        return runtimeStepPingAudioSource;
    }

    void TryLoadStepPingClipAudioData()
    {
        if (!preloadStepPingClip || stepPingClip == null) return;

        AudioDataLoadState loadState = stepPingClip.loadState;
        if (loadState == AudioDataLoadState.Loaded || loadState == AudioDataLoadState.Loading) return;

        if (loadState == AudioDataLoadState.Failed)
        {
            if (!stepPingClipLoadFailureWarningShown)
            {
                stepPingClipLoadFailureWarningShown = true;
                Debug.LogWarning("ExperimentManager: Step ping clip failed to load audio data.");
            }
            return;
        }

        stepPingClip.LoadAudioData();
    }

    void PlayStepPing()
    {
        if (!playStepPing) return;

        TryLoadStepPingClipAudioData();

        float safeVolume = Mathf.Clamp01(stepPingVolume);
        AudioSource pingSource = ResolveStepPingAudioSource();
        if (pingSource != null)
        {
            pingSource.playOnAwake = false;
            if (forceStepPing2D)
            {
                pingSource.spatialBlend = 0f;
            }

            if (stepPingClip != null)
            {
                pingSource.PlayOneShot(stepPingClip, safeVolume);
                return;
            }

            if (pingSource.clip != null)
            {
                pingSource.volume = safeVolume;
                pingSource.Play();
                return;
            }
        }

        if (stepPingClip != null && Camera.main != null)
        {
            AudioSource.PlayClipAtPoint(stepPingClip, Camera.main.transform.position, safeVolume);
            return;
        }

        if (!stepPingSetupWarningShown)
        {
            stepPingSetupWarningShown = true;
            Debug.LogWarning("ExperimentManager: Step ping is enabled but no audio clip is assigned.");
        }
    }

    IEnumerator BlinkChangingCylinderRoutine()
    {
        if (changingCylinder == null) yield break;

        Renderer[] renderers = changingCylinder.GetComponentsInChildren<Renderer>(true);
        if (renderers == null || renderers.Length == 0)
        {
            changingCylinderBlinkRoutine = null;
            yield break;
        }

        bool[] previousStates = new bool[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
            {
                previousStates[i] = renderers[i].enabled;
                renderers[i].enabled = false;
            }
        }

        yield return new WaitForSeconds(Mathf.Max(0f, blinkOffDuration));

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
            {
                renderers[i].enabled = previousStates[i];
            }
        }

        changingCylinderBlinkRoutine = null;
    }

    IEnumerator BlinkTimerTextRoutine()
    {
        if (IsRadialTimerVisible())
        {
            bool wasVisible = IsRadialTimerVisible();
            SetRadialTimerVisible(false);

            yield return new WaitForSeconds(Mathf.Max(0f, blinkOffDuration));

            if (wasVisible)
            {
                SetRadialTimerVisible(true);
            }

            timerTextBlinkRoutine = null;
            yield break;
        }

        if (timerBarObject != null && timerBarObject.activeInHierarchy)
        {
            CacheTimerBarRenderersIfNeeded();
            if (timerBarRenderers != null && timerBarRenderers.Length > 0)
            {
                bool[] previousStates = new bool[timerBarRenderers.Length];
                for (int i = 0; i < timerBarRenderers.Length; i++)
                {
                    if (timerBarRenderers[i] == null) continue;
                    previousStates[i] = timerBarRenderers[i].enabled;
                    timerBarRenderers[i].enabled = false;
                }

                yield return new WaitForSeconds(Mathf.Max(0f, blinkOffDuration));

                for (int i = 0; i < timerBarRenderers.Length; i++)
                {
                    if (timerBarRenderers[i] == null) continue;
                    timerBarRenderers[i].enabled = previousStates[i];
                }

                timerTextBlinkRoutine = null;
                yield break;
            }

            // Fallback when no renderer is found on timerBarObject.
            bool previousBarState = timerBarObject.activeSelf;
            timerBarObject.SetActive(false);
            yield return new WaitForSeconds(Mathf.Max(0f, blinkOffDuration));
            if (timerBarObject != null)
            {
                timerBarObject.SetActive(previousBarState);
            }

            timerTextBlinkRoutine = null;
            yield break;
        }

        if (timerText == null)
        {
            timerTextBlinkRoutine = null;
            yield break;
        }

        bool previousState = timerText.enabled;
        timerText.enabled = false;

        yield return new WaitForSeconds(Mathf.Max(0f, blinkOffDuration));

        if (timerText != null)
        {
            timerText.enabled = previousState;
        }

        timerTextBlinkRoutine = null;
    }

    void SmoothScaleUpdate()
    {
        TryFinalizeEncoderBaselineSync();
        UpdateDisappearingCylinderFromEncoder();
        UpdateAnalogDrivenObjectsFromEncoder();

        if (scaleControlMode == ScaleControlMode.AnalogInput)
        {
            UpdateScaleFromAnalog();
        }
    }

    void TryFinalizeEncoderBaselineSync()
    {
        if (!baselineSyncPending || encoderReceiver == null) return;

        bool receivedNewPacket = encoderReceiver.PacketCount > baselineStartPacketCount;
        if (!receivedNewPacket) return;

        disappearingInitialRawValue = encoderReceiver.RawEncoderValueFloat;
        disappearingRangeInitialized = true;
        encoderBaselineCaptured = true;
        encoderReceiver.CaptureEncoderOffset();

        if (scaleControlMode == ScaleControlMode.AnalogInput && !analogInitialized)
        {
            CaptureInitialAnalogValue();
            SetChangingCylinderScale(scaleMin);
        }

        baselineSyncPending = false;
        Debug.Log("Encoder baseline synced at raw=" + disappearingInitialRawValue +
                  " (newPacket=" + receivedNewPacket + ")");
    }

    void QueueEncoderBaselineSyncIfNeeded()
    {
        if (encoderReceiver == null) return;
        if (encoderBaselineCaptured || baselineSyncPending) return;

        disappearingRangeInitialized = false;
        baselineSyncPending = true;
        baselineStartPacketCount = encoderReceiver.PacketCount;
    }

    void UpdateDisappearingCylinderFromEncoder()
    {
        if (disappearingCylinder == null || encoderReceiver == null) return;

        if (disappearingRangeInitialized)
        {
            float configuredRange = encoderReceiver.disappearingScaleRange > 0f
                ? encoderReceiver.disappearingScaleRange
                : analogRange;
            float safeRange = Mathf.Max(configuredRange, 0.0001f);
            // Drive the disappearing cylinder from the actual encoder reading
            // so the response is symmetric around the displayed zero value.
            float currentRawValue = encoderReceiver.RawEncoderValueFloat;
            float sensitivity = Mathf.Max(0.01f, encoderReceiver.disappearingScaleSensitivity);
            float baseNormalized = Mathf.Clamp01(Mathf.Abs(currentRawValue) / safeRange);
            float responseExponent = 1f / sensitivity;
            float normalized = Mathf.Pow(baseNormalized, responseExponent);
            float encoderScale = Mathf.Lerp(scaleMax, scaleMin, normalized);
            SetDisappearingCylinderScale(encoderScale);
        }
    }

    void UpdateAnalogDrivenObjectsFromEncoder()
    {
        if (analogDrivenObjects == null || analogDrivenObjects.Length == 0) return;

        if (!enableAnalogDrivenObjects)
        {
            if (analogDrivenObjectsWereEnabled)
            {
                ResetAnalogDrivenObjectsToBaseline();
            }

            analogDrivenObjectsWereEnabled = false;
            return;
        }

        analogDrivenObjectsWereEnabled = true;

        if (encoderReceiver == null) return;
        if (!disappearingRangeInitialized) return;

        float relativeEncoderValue = encoderReceiver.RawEncoderValueFloat - disappearingInitialRawValue;

        for (int i = 0; i < analogDrivenObjects.Length; i++)
        {
            AnalogDrivenObjectConfig cfg = analogDrivenObjects[i];
            if (cfg == null || cfg.target == null || !cfg.initialized) continue;

            float xDirection = cfg.invertXDirection ? -1f : 1f;
            float yDirection = cfg.invertYDirection ? -1f : 1f;
            float zDirection = cfg.invertZDirection ? -1f : 1f;
            float xOffset = relativeEncoderValue * cfg.xMovePerAnalogUnit * xDirection;
            float yOffset = relativeEncoderValue * cfg.yMovePerAnalogUnit * yDirection;
            float zOffset = relativeEncoderValue * cfg.zMovePerAnalogUnit * zDirection;

            Vector3 p = cfg.initialLocalPosition;
            cfg.target.localPosition = new Vector3(p.x + xOffset, p.y + yOffset, p.z + zOffset);
        }
    }

    void ResetAnalogDrivenObjectsToBaseline()
    {
        if (analogDrivenObjects == null) return;

        for (int i = 0; i < analogDrivenObjects.Length; i++)
        {
            AnalogDrivenObjectConfig cfg = analogDrivenObjects[i];
            if (cfg == null || cfg.target == null || !cfg.initialized) continue;
            cfg.target.localPosition = cfg.initialLocalPosition;
        }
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

    void UpdateTimerCountdownUI()
    {
        float safeDuration = Mathf.Max(0.0001f, stepDuration);
        float normalized = Mathf.Clamp01(stepTimer / safeDuration);
        EvaluateTimerBarStage(normalized, out float stagedFill, out Color stagedColor);

        if (!radialTimerConfigured && (timerRadialFillImage != null || autoCreateStyledRadialTimer))
        {
            ConfigureRadialTimerUI();
        }

        if (timerRadialFillImage != null)
        {
            SetRadialTimerVisible(true);

            float radialFill = radialUsesContinuousFill ? normalized : stagedFill;
            timerRadialFillImage.fillAmount = Mathf.Clamp01(radialFill);
            timerRadialFillImage.color = radialUseStageColors ? stagedColor : radialProgressRingColor;
            if (timerRadialBackgroundImage != null)
            {
                timerRadialBackgroundImage.color = radialBackgroundRingColor;
            }

            UpdateRadialCenterLabel(normalized);

            if (timerBarObject != null && timerBarObject.activeSelf)
            {
                timerBarObject.SetActive(false);
            }

            if (timerText != null)
            {
                timerText.enabled = false;
            }

            return;
        }

        SetRadialTimerVisible(false);

        if (timerBarObject != null)
        {
            if (!timerBarObject.activeSelf)
            {
                timerBarObject.SetActive(true);
            }

            ApplyTimerBarLength(stagedFill);
            SetTimerBarColor(stagedColor);

            if (timerText != null)
            {
                timerText.enabled = false;
            }

            return;
        }

        if (timerText != null)
        {
            timerText.enabled = true;
            int secondsRemaining = Mathf.Max(1, Mathf.CeilToInt(stepTimer));
            timerText.text = "Time: " + secondsRemaining + "s";
        }
    }

    void ApplyTimerBarLength(float length01)
    {
        if (timerBarObject == null) return;

        CacheTimerBarBaseScaleIfNeeded();

        float clampedLength = Mathf.Clamp01(length01);
        Vector3 previousScale = timerBarObject.transform.localScale;
        Vector3 nextScale = previousScale;
        nextScale.y = timerBarBaseLocalScale.y * clampedLength;
        timerBarObject.transform.localScale = nextScale;

        if (!timerBarAxisLockWarningShown)
        {
            Vector3 appliedScale = timerBarObject.transform.localScale;
            bool otherAxisChanged =
                !Mathf.Approximately(appliedScale.x, previousScale.x) ||
                !Mathf.Approximately(appliedScale.z, previousScale.z);

            if (otherAxisChanged)
            {
                timerBarAxisLockWarningShown = true;
                Debug.LogWarning("TimerBarObject scale appears proportion-locked. Disable Transform scale-link on the timer object if X/Z should not change.");
            }
        }
    }

    void SetTimerBarColor(Color color)
    {
        if (timerBarObject == null) return;

        CacheTimerBarRenderersIfNeeded();
        if (timerBarRenderers == null || timerBarRenderers.Length == 0) return;

        if (timerBarColorPropertyBlock == null)
        {
            timerBarColorPropertyBlock = new MaterialPropertyBlock();
        }

        for (int i = 0; i < timerBarRenderers.Length; i++)
        {
            Renderer r = timerBarRenderers[i];
            if (r == null) continue;

            r.GetPropertyBlock(timerBarColorPropertyBlock);
            timerBarColorPropertyBlock.SetColor(BaseColorPropertyId, color);
            timerBarColorPropertyBlock.SetColor(ColorPropertyId, color);
            r.SetPropertyBlock(timerBarColorPropertyBlock);
        }
    }

    void ShowTimerStatusText(string message)
    {
        SetRadialTimerVisible(false);

        if (timerBarObject != null)
        {
            timerBarObject.SetActive(false);
        }

        if (timerText != null)
        {
            timerText.enabled = true;
            timerText.text = message;
        }
    }

    void EvaluateTimerBarStage(float normalized, out float fillAmount, out Color barColor)
    {
        float t = Mathf.Clamp01(normalized);
        float greenThreshold = Mathf.Clamp01(timerBarGreenThreshold);
        float yellowThreshold = Mathf.Clamp01(Mathf.Min(timerBarYellowThreshold, greenThreshold));

        if (t <= 0f)
        {
            fillAmount = 0f;
            barColor = timerBarRed;
            return;
        }

        if (t > greenThreshold)
        {
            fillAmount = Mathf.Clamp01(timerBarGreenLength);
            barColor = timerBarGreen;
            return;
        }

        if (t > yellowThreshold)
        {
            fillAmount = Mathf.Clamp01(timerBarYellowLength);
            barColor = timerBarYellow;
            return;
        }

        fillAmount = Mathf.Clamp01(timerBarRedLength);
        barColor = timerBarRed;
    }

    void UpdateTrialUI()
    {
        if (phaseText != null)
        {
            phaseText.text = "Trial Phase " + currentTrialPhase;
        }

        UpdateTimerCountdownUI();

        if (stepText != null)
        {
            stepText.text = "Step: " + currentStep + " / " + trialStepsPerPhase;
        }

        if (totalStepText != null)
        {
            totalStepText.text = "Total Step: 0 / " + TotalExperimentSteps;
        }
    }

    void UpdateExperimentUI()
    {
        if (phaseText != null)
        {
            int initialVisible = Mathf.Clamp(singleRunInitialVisibleSteps, 0, TotalExperimentSteps);
            if (totalStep <= initialVisible)
            {
                phaseText.text = "Initial Phase (Visible)";
            }
            else
            {
                phaseText.text = isVisiblePhase ? "Reappearance Window (Visible)" : "Disappeared Phase";
            }
        }

        UpdateTimerCountdownUI();

        if (stepText != null)
        {
            stepText.text = "Step: " + currentStep + " / " + TotalExperimentSteps;
        }

        if (totalStepText != null)
        {
            int safeTotal = Mathf.Max(1, TotalExperimentSteps);
            int safeCurrent = Mathf.Clamp(totalStep, 1, safeTotal);
            totalStepText.text = "Total Step: " + safeCurrent + " / " + safeTotal;
        }
    }

    void EndExperiment()
    {
        currentState = ExperimentState.Finished;

        if (phaseText != null)
        {
            phaseText.text = "Finished";
        }

        ShowTimerStatusText("Experiment Complete!");

        if (stepText != null)
        {
            stepText.text = "All steps completed";
        }

        if (totalStepText != null)
        {
            int safeTotal = Mathf.Max(1, TotalExperimentSteps);
            totalStepText.text = "Total Step: " + safeTotal + " / " + safeTotal;
        }
    }
}
