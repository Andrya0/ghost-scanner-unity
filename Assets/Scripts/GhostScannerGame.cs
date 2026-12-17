using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public class GhostScannerGame : MonoBehaviour
{
    private const float TargetCenterHeight = 0.78f;
    private const float MinPlacementDistance = 0.55f;
    private const float FreePlacementDistance = 2f;
    private const float FreePlacementScale = 0.72f;

    public enum GameMode
    {
        None,
        Hunt,
        Training
    }

    public enum ScannerState
    {
        Idle,
        SearchingForSurface,
        ReadyToPlace,
        Tracking,
        Scanning,
        ScanComplete,
        MissionComplete
    }

    [SerializeField] private GhostEntity ghostPrefab;
    [SerializeField] private GhostJournal journal;
    [SerializeField, Min(0.5f)] private float scanDuration = 3f;
    [SerializeField, Min(2.5f)] private float detectionRadius = 8f;
    [SerializeField, Range(0.01f, 0.1f)] private float aimTolerance = 0.045f;
    [SerializeField, Min(1)] private int huntTarget = 3;

    private readonly List<ARRaycastHit> raycastHits = new List<ARRaycastHit>();
    private readonly GhostData[] ghostTypes =
    {
        new GhostData("whisper", "Шептун", 1, 100),
        new GhostData("flicker", "Мерцатель", 2, 175),
        new GhostData("watcher", "Наблюдатель", 3, 250)
    };
    private readonly int[] huntOrder = { 0, 1, 2 };

    private GhostEntity activeGhost;
    private ARRaycastManager raycastManager;
    private Camera arCamera;
    private Pose placementPose;
    private float scanProgress;
    private float completedMessageTimer;
    private bool scanInputArmed = true;
    private bool scanButtonHeld;
    private AudioSource feedbackAudio;
    private AudioClip scanCompleteClip;

    public GameMode Mode { get; private set; } = GameMode.None;
    public ScannerState State { get; private set; } = ScannerState.Idle;
    public float SignalStrength { get; private set; }
    public float ScanProgress => scanProgress;
    public int Score => journal != null ? journal.TotalScore : 0;
    public int ScoreThisRun { get; private set; }
    public GhostData LastScannedGhost { get; private set; }
    public bool LastScanWasNew { get; private set; }
    public int DiscoveredCount
    {
        get
        {
            int count = 0;
            foreach (GhostData ghost in ghostTypes)
            {
                if (IsDiscovered(ghost.Id))
                {
                    count++;
                }
            }

            return count;
        }
    }
    public IReadOnlyList<GhostData> DiscoveredGhosts => journal != null ? journal.DiscoveredGhosts : Array.Empty<GhostData>();
    public IReadOnlyList<GhostData> GhostCatalog => ghostTypes;
    public int CapturedThisRun { get; private set; }
    public int HuntTarget => Mathf.Clamp(huntTarget, 1, ghostTypes.Length);
    public bool IsScanning { get; private set; }
    public bool HasActiveGhost => activeGhost != null;
    public bool HasPlacementPose { get; private set; }
    public bool HasSurfaceOutOfRange { get; private set; }
    public bool IsTargetInSight { get; private set; }
    public bool IsSessionActive => Mode != GameMode.None;
    public bool IsPaused { get; private set; }
    public bool HasCamera => arCamera != null;
    public bool HasTracking => Application.isEditor || ARSession.state == ARSessionState.SessionTracking;
    public bool CanPlaceGhost => Mode == GameMode.Hunt && !IsPaused && activeGhost == null && HasCamera && HasTracking
        && (State == ScannerState.SearchingForSurface || State == ScannerState.ReadyToPlace);
    public Vector3 TargetViewportPoint { get; private set; }
    public Pose PlacementPose => placementPose;
    public event Action<GhostData, bool> GhostScanned;

    public bool IsDiscovered(string ghostId) => journal != null && journal.IsDiscovered(ghostId);

    private void Awake()
    {
        if (journal == null)
        {
            journal = GetComponent<GhostJournal>();
        }

        if (journal == null)
        {
            journal = gameObject.AddComponent<GhostJournal>();
        }

        feedbackAudio = GetComponent<AudioSource>();
        if (feedbackAudio == null)
        {
            feedbackAudio = gameObject.AddComponent<AudioSource>();
        }

        feedbackAudio.playOnAwake = false;
        feedbackAudio.spatialBlend = 0f;
        feedbackAudio.volume = 0.35f;
        scanCompleteClip = CreateScanCompleteClip();
    }

    private void OnDestroy()
    {
        if (scanCompleteClip != null)
        {
            if (Application.isPlaying)
            {
                Destroy(scanCompleteClip);
            }
            else
            {
                DestroyImmediate(scanCompleteClip);
            }
        }
    }

    private static AudioClip CreateScanCompleteClip()
    {
        const int sampleRate = 22050;
        const float duration = 0.32f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        float phase = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float time = (float)i / sampleRate;
            float frequency = time < 0.14f ? 660f : 880f;
            phase += 2f * Mathf.PI * frequency / sampleRate;
            float envelope = Mathf.Sin(Mathf.PI * time / duration);
            samples[i] = Mathf.Sin(phase) * envelope * 0.28f;
        }

        AudioClip clip = AudioClip.Create("Scan complete", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void Start()
    {
        raycastManager = FindFirstObjectByType<ARRaycastManager>();
        arCamera = Camera.main;
    }

    private void Update()
    {
        if (arCamera == null)
        {
            arCamera = Camera.main;
            return;
        }

        if (State == ScannerState.Idle || State == ScannerState.MissionComplete)
        {
            return;
        }

        if (IsPaused)
        {
            return;
        }

        if (!HasTracking)
        {
            SignalStrength = 0f;
            IsTargetInSight = false;
            IsScanning = false;
            HasPlacementPose = false;
            HasSurfaceOutOfRange = false;
            scanProgress = 0f;
            scanInputArmed = false;
            State = activeGhost == null ? ScannerState.SearchingForSurface : ScannerState.Tracking;
            return;
        }

        if (activeGhost != null)
        {
            UpdateScanner();
            return;
        }

        SignalStrength = 0f;
        IsTargetInSight = false;
        IsScanning = false;
        TargetViewportPoint = Vector3.zero;

        if (completedMessageTimer > 0f)
        {
            completedMessageTimer -= Time.deltaTime;
            State = ScannerState.ScanComplete;
            return;
        }

        if (Mode == GameMode.Training)
        {
            SpawnTrainingGhost();
            return;
        }

        if (Application.isEditor)
        {
            SpawnDesktopHuntGhost();
            return;
        }

        UpdatePlacement();
    }

    public void StartHunt()
    {
        BeginSession(GameMode.Hunt);
    }

    public void StartTraining()
    {
        BeginSession(GameMode.Training);
    }

    public void ReturnToMenu()
    {
        if (activeGhost != null)
        {
            Destroy(activeGhost.gameObject);
        }

        activeGhost = null;
        Mode = GameMode.None;
        State = ScannerState.Idle;
        CapturedThisRun = 0;
        ScoreThisRun = 0;
        LastScannedGhost = null;
        LastScanWasNew = false;
        SignalStrength = 0f;
        scanProgress = 0f;
        completedMessageTimer = 0f;
        IsScanning = false;
        IsTargetInSight = false;
        HasPlacementPose = false;
        HasSurfaceOutOfRange = false;
        TargetViewportPoint = Vector3.zero;
        IsPaused = false;
        scanButtonHeld = false;
        scanInputArmed = false;
    }

    public void ResetProgress()
    {
        journal?.ResetProgress();
    }

    public void SetPaused(bool paused)
    {
        IsPaused = paused && IsSessionActive;
        if (IsPaused)
        {
            IsScanning = false;
            scanButtonHeld = false;
            scanInputArmed = false;
            if (State == ScannerState.Scanning)
            {
                State = ScannerState.Tracking;
            }
        }
    }

    public void SetScanButtonHeld(bool held)
    {
        scanButtonHeld = held && IsSessionActive && !IsPaused;
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
        {
            scanButtonHeld = false;
            scanInputArmed = false;
            IsScanning = false;
        }
    }

    public bool TryPlaceGhost(bool allowFreePlacement = false)
    {
        if (!CanPlaceGhost)
        {
            return false;
        }

        if (!Application.isEditor)
        {
            UpdatePlacement();
        }

        if (HasPlacementPose)
        {
            Vector3 position = placementPose.position;
            float distance = Vector3.Distance(arCamera.transform.position, position);
            SpawnGhostAt(position);
            activeGhost.transform.localScale *= Mathf.Clamp(distance * 0.45f, 0.32f, 1f);
        }
        else if (allowFreePlacement)
        {
            Vector3 center = CenterRay().GetPoint(FreePlacementDistance);
            SpawnGhostAt(center - Vector3.up * (TargetCenterHeight * FreePlacementScale));
            activeGhost.transform.localScale *= FreePlacementScale;
        }
        else
        {
            return false;
        }

        scanInputArmed = false;
        return true;
    }

    private void BeginSession(GameMode mode)
    {
        ReturnToMenu();
        Mode = mode;
        State = ScannerState.SearchingForSurface;
        scanInputArmed = false;
        if (mode == GameMode.Hunt)
        {
            for (int i = huntOrder.Length - 1; i > 0; i--)
            {
                int swap = UnityEngine.Random.Range(0, i + 1);
                (huntOrder[i], huntOrder[swap]) = (huntOrder[swap], huntOrder[i]);
            }
        }
    }

    private void UpdatePlacement()
    {
        HasPlacementPose = false;
        HasSurfaceOutOfRange = false;
        if (raycastManager == null)
        {
            raycastManager = FindFirstObjectByType<ARRaycastManager>();
        }

        if (raycastManager == null)
        {
            State = ScannerState.SearchingForSurface;
            return;
        }

        Vector2 screenCenter = arCamera.ViewportToScreenPoint(new Vector3(0.5f, 0.5f));
        if (raycastManager.Raycast(screenCenter, raycastHits, TrackableType.PlaneWithinPolygon))
        {
            float maxDistance = detectionRadius - 0.5f;
            foreach (ARRaycastHit hit in raycastHits)
            {
                float distance = Vector3.Distance(arCamera.transform.position, hit.pose.position);
                if (distance >= MinPlacementDistance && distance <= maxDistance)
                {
                    placementPose = hit.pose;
                    HasPlacementPose = true;
                    break;
                }
            }

            HasSurfaceOutOfRange = !HasPlacementPose;
        }

        State = HasPlacementPose ? ScannerState.ReadyToPlace : ScannerState.SearchingForSurface;
    }

    private void UpdateScanner()
    {
        Vector3 targetCenter = activeGhost.transform.TransformPoint(Vector3.up * TargetCenterHeight);
        float distance = Vector3.Distance(arCamera.transform.position, targetCenter);
        TargetViewportPoint = arCamera.WorldToViewportPoint(targetCenter);
        IsTargetInSight = IsGhostUnderReticle();
        float distanceStrength = Mathf.InverseLerp(detectionRadius, 2.5f, distance);
        SignalStrength = IsTargetInSight ? 1f : distanceStrength;

        if (!scanInputArmed && !HasAnyPointerInput())
        {
            scanInputArmed = true;
        }

        IsScanning = scanInputArmed && IsScanInputHeld() && IsTargetInSight;
        State = IsScanning ? ScannerState.Scanning : ScannerState.Tracking;

        if (IsScanning)
        {
            int danger = activeGhost.Data.DangerLevel;
            float duration = Mathf.Max(0.5f, scanDuration) * (1f + 0.2f * (danger - 2));
            scanProgress += Time.deltaTime / duration;
            if (scanProgress >= 1f)
            {
                CompleteScan();
            }
        }
        else if (!IsTargetInSight)
        {
            scanProgress = 0f;
        }
        else
        {
            scanProgress = Mathf.Max(0f, scanProgress - Time.deltaTime * 0.3f);
        }
    }

    private bool IsGhostUnderReticle()
    {
        Ray ray = CenterRay();
        if (Physics.Raycast(ray, out RaycastHit hit, detectionRadius, ~0, QueryTriggerInteraction.Collide))
        {
            return hit.transform == activeGhost.transform || hit.transform.IsChildOf(activeGhost.transform);
        }

        Vector3 viewportPoint = arCamera.WorldToViewportPoint(activeGhost.transform.TransformPoint(Vector3.up * TargetCenterHeight));
        Vector2 offset = new Vector2(viewportPoint.x - 0.5f, viewportPoint.y - 0.5f);
        return activeGhost.GetComponentInChildren<Collider>() == null
            && viewportPoint.z > 0f && viewportPoint.z <= detectionRadius && offset.magnitude <= aimTolerance;
    }

    private Ray CenterRay() => arCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

    private bool HasAnyPointerInput()
    {
        return scanButtonHeld
            || (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed)
            || (Mouse.current != null && Mouse.current.leftButton.isPressed)
            || (Keyboard.current != null && Keyboard.current.spaceKey.isPressed);
    }

    private bool IsScanInputHeld()
    {
        if (Application.isEditor)
        {
            return (Keyboard.current != null && Keyboard.current.spaceKey.isPressed)
                || scanButtonHeld;
        }

        return scanButtonHeld;
    }

    private void SpawnTrainingGhost()
    {
        Vector3 position = arCamera.transform.position + arCamera.transform.forward * 3f - Vector3.up * TargetCenterHeight;
        SpawnGhostAt(position);
    }

    private void SpawnDesktopHuntGhost()
    {
        float yaw = CapturedThisRun == 0
            ? UnityEngine.Random.Range(-8f, 8f)
            : UnityEngine.Random.Range(-42f, 42f);
        if (CapturedThisRun > 0 && Mathf.Abs(yaw) < 12f)
        {
            yaw = Mathf.Sign(yaw == 0f ? 1f : yaw) * 12f;
        }

        float pitch = CapturedThisRun == 0
            ? UnityEngine.Random.Range(-4f, 5f)
            : UnityEngine.Random.Range(-9f, 12f);
        Vector3 direction = arCamera.transform.TransformDirection(Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward);
        Vector3 position = arCamera.transform.position + direction * UnityEngine.Random.Range(2.6f, 4.8f)
            - Vector3.up * TargetCenterHeight;
        SpawnGhostAt(position);
    }

    private void SpawnGhostAt(Vector3 spawnPosition)
    {
        int typeIndex = Mode == GameMode.Hunt
            ? huntOrder[CapturedThisRun % huntOrder.Length]
            : UnityEngine.Random.Range(0, ghostTypes.Length);
        GhostData selectedType = ghostTypes[typeIndex];
        if (ghostPrefab != null)
        {
            activeGhost = Instantiate(ghostPrefab, spawnPosition, Quaternion.identity);
            EnsureTargetCollider(activeGhost.gameObject);
            ApplyAppearance(activeGhost, selectedType);
        }
        else
        {
            activeGhost = CreateGhostFromAsset(spawnPosition, selectedType);
        }

        activeGhost.Initialize(selectedType);
        scanProgress = 0f;
        HasPlacementPose = false;
        HasSurfaceOutOfRange = false;
        State = ScannerState.Tracking;
    }

    private static GhostEntity CreateGhostFromAsset(Vector3 spawnPosition, GhostData ghostData)
    {
        GameObject source = Resources.Load<GameObject>("Ghosts/LowPolyGhost");
        GameObject ghostObject = new GameObject(nameof(GhostEntity));
        ghostObject.transform.position = spawnPosition;
        GhostEntity ghost = ghostObject.AddComponent<GhostEntity>();
        if (source != null)
        {
            GameObject visual = Instantiate(source, ghostObject.transform, false);
            NormalizeVisual(visual, ghostObject.transform, 1.55f);
        }
        else
        {
            CreateFallbackGhost(ghostObject.transform);
        }

        EnsureTargetCollider(ghostObject);
        ApplyAppearance(ghost, ghostData);
        return ghost;
    }

    private static void CreateFallbackGhost(Transform root)
    {
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.transform.SetParent(root, false);
        body.transform.localPosition = Vector3.up * 0.75f;
        body.transform.localScale = new Vector3(0.78f, 0.75f, 0.72f);

        AddFacePart(root, new Vector3(-0.15f, 1.06f, 0.34f), new Vector3(0.14f, 0.20f, 0.10f));
        AddFacePart(root, new Vector3(0.15f, 1.06f, 0.34f), new Vector3(0.14f, 0.20f, 0.10f));
        AddFacePart(root, new Vector3(0f, 0.82f, 0.36f), new Vector3(0.11f, 0.12f, 0.055f));
    }

    private static void AddFacePart(Transform root, Vector3 position, Vector3 scale)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        part.name = "ghosteye";
        part.transform.SetParent(root, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        part.GetComponent<Collider>().enabled = false;
    }

    private static void NormalizeVisual(GameObject visual, Transform root, float targetHeight)
    {
        Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            return;
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        if (bounds.size.y > 0.001f)
        {
            visual.transform.localScale *= targetHeight / bounds.size.y;
        }

        bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        Vector3 desiredCenter = root.position + Vector3.up * (targetHeight * 0.5f);
        Vector3 offset = new Vector3(
            desiredCenter.x - bounds.center.x,
            root.position.y - bounds.min.y,
            desiredCenter.z - bounds.center.z);
        visual.transform.position += offset;
    }

    private static void EnsureTargetCollider(GameObject ghostObject)
    {
        if (ghostObject.GetComponentInChildren<Collider>() != null)
        {
            return;
        }

        SphereCollider collider = ghostObject.AddComponent<SphereCollider>();
        collider.center = Vector3.up * TargetCenterHeight;
        collider.radius = 0.82f;
        collider.isTrigger = true;
    }

    private static void ApplyAppearance(GhostEntity ghost, GhostData ghostData)
    {
        Color ghostColor = GetGhostColor(ghostData.DangerLevel);
        Shader spiritShader = LoadSpiritShader();
        foreach (Renderer renderer in ghost.GetComponentsInChildren<Renderer>(true))
        {
            renderer.enabled = true;
            renderer.forceRenderingOff = false;
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                Material original = materials[i];
                if (original == null)
                {
                    continue;
                }

                Material material = new Material(original);
                materials[i] = material;
                ghost.OwnMaterial(material);
                if (spiritShader != null)
                {
                    material.shader = spiritShader;
                    material.renderQueue = -1;
                }

                if (original.name.IndexOf("eye", StringComparison.OrdinalIgnoreCase) >= 0
                    || renderer.name.IndexOf("eye", StringComparison.OrdinalIgnoreCase) >= 0
                    || renderer.name == "ghost_part_1")
                {
                    Color eyeColor = new Color(0.005f, 0.008f, 0.015f, 1f);
                    material.color = eyeColor;
                    if (material.HasProperty("_EmissionColor"))
                    {
                        material.SetColor("_EmissionColor", Color.black);
                    }
                    continue;
                }

                material.color = ghostColor;
                if (material.HasProperty("_EmissionColor"))
                {
                    material.SetColor("_EmissionColor", ghostColor * 0.07f);
                }
            }

            renderer.sharedMaterials = materials;
        }
    }

    private static Shader LoadSpiritShader()
    {
        Shader shader = Resources.Load<Shader>("Shaders/GhostSpirit");
        if (shader == null)
        {
            shader = Shader.Find("Ghost Scanner/Spirit");
        }

        return shader != null && shader.isSupported ? shader : Shader.Find("Unlit/Color");
    }

    private static Color GetGhostColor(int dangerLevel)
    {
        switch (dangerLevel)
        {
            case 2:
                return new Color(0.82f, 0.68f, 1f);
            case 3:
                return new Color(1f, 0.55f, 0.47f);
            default:
                return new Color(0.53f, 0.96f, 1f);
        }
    }

    private void CompleteScan()
    {
        GhostEntity scannedEntity = activeGhost;
        GhostData scannedGhost = scannedEntity.Data.Copy();
        bool firstDiscovery = journal.Register(scannedGhost);
        Destroy(scannedEntity.gameObject);
        activeGhost = null;
        IsScanning = false;
        IsTargetInSight = false;
        TargetViewportPoint = Vector3.zero;
        scanProgress = 0f;
        CapturedThisRun++;
        ScoreThisRun += scannedGhost.ScoreValue;
        LastScannedGhost = scannedGhost;
        LastScanWasNew = firstDiscovery;

        if (Mode == GameMode.Hunt && CapturedThisRun >= HuntTarget)
        {
            State = ScannerState.MissionComplete;
        }
        else
        {
            completedMessageTimer = 1.4f;
            State = ScannerState.ScanComplete;
        }

        if (feedbackAudio != null && scanCompleteClip != null)
        {
            feedbackAudio.PlayOneShot(scanCompleteClip);
        }

        GhostScanned?.Invoke(scannedGhost, firstDiscovery);
    }
}
