using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public class ScannerHud : MonoBehaviour
{
    private enum View
    {
        Menu,
        Game,
        Journal,
        Complete
    }

    [SerializeField] private GhostScannerGame game;

    private readonly Color background = new Color(0.015f, 0.025f, 0.045f);
    private readonly Color panel = new Color(0.035f, 0.075f, 0.105f, 0.92f);
    private readonly Color panelLight = new Color(0.07f, 0.13f, 0.17f, 0.94f);
    private readonly Color accent = new Color(0.12f, 0.95f, 0.84f, 1f);
    private readonly Color muted = new Color(0.62f, 0.72f, 0.76f, 1f);

    private Font font;
    private GameObject canvasObject;
    private GameObject inputSystemObject;
    private GameObject menuView;
    private GameObject gameView;
    private GameObject journalView;
    private GameObject completeView;
    private GameObject screenBackdrop;
    private Text signalText;
    private Text scoreText;
    private Text missionText;
    private Text instructionText;
    private Text scanText;
    private ScanHoldInput scanInput;
    private GameObject progressTrack;
    private Button placementButton;
    private Text placementText;
    private Text completeText;
    private Text resetButtonLabel;
    private Text journalSummary;
    private Text[] journalNames;
    private Text[] journalDetails;
    private Text scanProgressText;
    private RectTransform safeAreaRoot;
    private RectTransform menuAreaRoot;
    private Rect shownSafeArea;
    private Vector2Int shownScreenSize;
    private RectTransform signalFill;
    private RectTransform progressFill;
    private readonly List<Image> reticleParts = new List<Image>();
    private View currentView;
    private View journalReturnView;
    private float resetConfirmUntil;
    private int shownSignalPercent = -1;
    private int shownScore = -1;
    private int shownScanPercent = -1;
    private int shownCaptured = -1;
    private GhostScannerGame.GameMode shownMode = GhostScannerGame.GameMode.None;
    private float shownSignalFill = -1f;
    private int shownReticleState = -1;

    private void Awake()
    {
        if (game == null)
        {
            game = FindFirstObjectByType<GhostScannerGame>();
        }

        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        BuildInterface();
        game?.ReturnToMenu();
        Show(View.Menu);
    }

    private void OnDestroy()
    {
        if (Application.isPlaying)
        {
            Destroy(canvasObject);
            Destroy(inputSystemObject);
        }
        else
        {
            DestroyImmediate(canvasObject);
            DestroyImmediate(inputSystemObject);
        }
    }

    private void Update()
    {
        UpdateSafeArea();
        if (game == null)
        {
            return;
        }

        if (currentView == View.Game)
        {
            if (game.State == GhostScannerGame.ScannerState.MissionComplete)
            {
                completeText.text = $"Цели  {game.CapturedThisRun}/{game.HuntTarget}\nЗа охоту  +{game.ScoreThisRun}\nОбщий счёт  {game.Score}";
                Show(View.Complete);
                return;
            }

            UpdateGameHud();
        }
        else if (currentView == View.Journal)
        {
            if (resetConfirmUntil > 0f && Time.unscaledTime > resetConfirmUntil)
            {
                ClearResetConfirmation();
            }
        }
    }

    private void BuildInterface()
    {
        canvasObject = new GameObject("Ghost Scanner Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        EnsureEventSystem();
        gameView = BuildGameHud(canvasObject.transform);
        screenBackdrop = CreatePanel("Menu Backdrop", canvasObject.transform, Vector2.zero, Vector2.one, background);
        menuAreaRoot = CreateContainer("Safe Menu Area", canvasObject.transform).GetComponent<RectTransform>();
        menuView = BuildMenu(menuAreaRoot);
        journalView = BuildJournal(menuAreaRoot);
        completeView = BuildComplete(menuAreaRoot);
        UpdateSafeArea();
    }

    private void UpdateSafeArea()
    {
        Rect area = Screen.safeArea;
        Vector2Int size = new Vector2Int(Screen.width, Screen.height);
        if (size.x <= 0 || size.y <= 0 || area.width <= 0 || area.height <= 0
            || (area == shownSafeArea && size == shownScreenSize))
        {
            return;
        }

        shownSafeArea = area;
        shownScreenSize = size;
        LayoutSafeArea(area, size);
    }

    private void LayoutSafeArea(Rect area, Vector2Int size)
    {
        float width = Mathf.Min(area.width, area.height * 0.72f);
        float left = area.center.x - width * 0.5f;
        Vector2 min = new Vector2(left / size.x, area.yMin / size.y);
        Vector2 max = new Vector2((left + width) / size.x, area.yMax / size.y);
        safeAreaRoot.anchorMin = menuAreaRoot.anchorMin = min;
        safeAreaRoot.anchorMax = menuAreaRoot.anchorMax = max;
    }

    private GameObject BuildMenu(Transform parent)
    {
        GameObject root = CreateContainer("Main Menu", parent);
        CreatePanel("Title Rule", root.transform, new Vector2(0.44f, 0.865f), new Vector2(0.56f, 0.869f), accent);
        CreateText("Title", root.transform, new Vector2(0.06f, 0.68f), new Vector2(0.94f, 0.86f),
            "GHOST\nSCANNER", 82, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
        CreateText("Subtitle", root.transform, new Vector2(0.12f, 0.59f), new Vector2(0.88f, 0.68f),
            "Найди и отсканируй трёх призраков", 29,
            FontStyle.Normal, TextAnchor.MiddleCenter, muted);

        CreateButton("Hunt", root.transform, new Vector2(0.12f, 0.43f), new Vector2(0.88f, 0.52f),
            "НАЧАТЬ ОХОТУ", accent, new Color(0.01f, 0.08f, 0.09f, 1f), StartHunt);
        CreateButton("Training", root.transform, new Vector2(0.12f, 0.32f), new Vector2(0.88f, 0.41f),
            "ТРЕНИРОВКА", panelLight, Color.white, StartTraining);
        CreateButton("Journal", root.transform, new Vector2(0.12f, 0.21f), new Vector2(0.88f, 0.3f),
            "ЖУРНАЛ СУЩНОСТЕЙ", panel, Color.white, OpenJournal);

        string controls = Application.isEditor
            ? "ПКМ · осмотреться     WASD · идти     Пробел · сканировать"
            : "Для игры нужна камера и поддержка AR";
        CreateText("Controls", root.transform, new Vector2(0.08f, 0.06f), new Vector2(0.92f, 0.14f),
            controls, 22, FontStyle.Normal, TextAnchor.MiddleCenter, muted);
        return root;
    }

    private GameObject BuildGameHud(Transform parent)
    {
        GameObject root = CreateContainer("Scanner HUD", parent);
        Image placementArea = root.AddComponent<Image>();
        placementArea.color = Color.clear;
        placementArea.raycastTarget = true;
        root.AddComponent<PlaceGhostInput>().Initialize(game);
        BuildReticle(root.transform);
        RectTransform hudArea = CreateContainer("Safe HUD Area", root.transform).GetComponent<RectTransform>();
        safeAreaRoot = hudArea;
        GameObject top = CreatePanel("Telemetry", hudArea, new Vector2(0.04f, 0.89f), new Vector2(0.96f, 0.98f), panel);
        signalText = CreateText("Signal", top.transform, new Vector2(0.035f, 0.17f), new Vector2(0.365f, 0.9f),
            "Сигнал\n0%", 36, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
        scoreText = CreateText("Score", top.transform, new Vector2(0.38f, 0.17f), new Vector2(0.665f, 0.9f),
            "Очки\n0", 34, FontStyle.Normal, TextAnchor.MiddleCenter, muted);
        missionText = CreateText("Mission", top.transform, new Vector2(0.69f, 0.17f), new Vector2(0.96f, 0.9f),
            "Цели\n0/3", 34, FontStyle.Bold, TextAnchor.MiddleRight, accent);

        GameObject signalTrack = CreatePanel("Signal Track", top.transform, new Vector2(0f, 0f), new Vector2(1f, 0.08f),
            new Color(0.08f, 0.16f, 0.2f, 0.9f));
        Image signalImage = CreatePanel("Signal Fill", signalTrack.transform, Vector2.zero, Vector2.one, accent).GetComponent<Image>();
        signalImage.raycastTarget = false;
        signalFill = signalImage.rectTransform;

        GameObject status = CreatePanel("Scanner Status", hudArea, new Vector2(0.04f, 0.228f), new Vector2(0.96f, 0.35f), panel);
        progressTrack = CreatePanel("Scan Track", status.transform, new Vector2(0.05f, 0.14f), new Vector2(0.81f, 0.22f),
            new Color(0.04f, 0.09f, 0.12f, 0.94f));
        Image progressImage = CreatePanel("Scan Fill", progressTrack.transform, Vector2.zero, Vector2.one, accent).GetComponent<Image>();
        progressImage.raycastTarget = false;
        progressFill = progressImage.rectTransform;

        scanProgressText = CreateText("Scan Percent", status.transform, new Vector2(0.82f, 0.05f), new Vector2(0.95f, 0.31f),
            string.Empty, 27, FontStyle.Bold, TextAnchor.MiddleRight, accent);
        instructionText = CreateText("Instruction", status.transform, new Vector2(0.05f, 0.34f), new Vector2(0.95f, 0.92f),
            string.Empty, 39, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);

        placementButton = CreateButton("Place Ghost", hudArea, new Vector2(0.04f, 0.12f), new Vector2(0.485f, 0.212f),
            "ПОСТАВИТЬ", accent, background, () => game.TryPlaceGhost(allowFreePlacement: true), 38);
        placementText = placementButton.GetComponentInChildren<Text>();
        Button scanButton = CreateButton("Scan", hudArea, new Vector2(0.515f, 0.12f), new Vector2(0.96f, 0.212f),
            "СКАНИРОВАТЬ", accent, background, null, 38);
        scanInput = scanButton.gameObject.AddComponent<ScanHoldInput>();
        scanInput.Initialize(game);
        scanText = scanButton.GetComponentInChildren<Text>();

        CreateButton("Menu", hudArea, new Vector2(0.04f, 0.035f), new Vector2(0.485f, 0.105f),
            "МЕНЮ", panelLight, Color.white, ReturnToMenu, 34);
        CreateButton("Journal", hudArea, new Vector2(0.515f, 0.035f), new Vector2(0.96f, 0.105f),
            "ЖУРНАЛ", panelLight, Color.white, OpenJournal, 34);

        if (Application.isEditor)
        {
            CreateText("Editor Help", hudArea, new Vector2(0.04f, 0.81f), new Vector2(0.96f, 0.88f),
                "ПКМ · осмотреться     WASD · идти     Пробел · сканировать", 20,
                FontStyle.Normal, TextAnchor.MiddleCenter, muted);
        }

        return root;
    }

    private GameObject BuildJournal(Transform parent)
    {
        GameObject root = CreateContainer("Journal View", parent);
        CreateText("Title", root.transform, new Vector2(0.08f, 0.84f), new Vector2(0.92f, 0.94f),
            "ЖУРНАЛ СУЩНОСТЕЙ", 48, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
        journalSummary = CreateText("Discoveries", root.transform, new Vector2(0.1f, 0.77f), new Vector2(0.9f, 0.84f),
            string.Empty, 26, FontStyle.Normal, TextAnchor.MiddleCenter, muted);
        int count = game?.GhostCatalog.Count ?? 0;
        journalNames = new Text[count];
        journalDetails = new Text[count];
        for (int i = 0; i < count; i++)
        {
            float top = 0.74f - i * 0.166f;
            GameObject entry = CreatePanel("Entry", root.transform, new Vector2(0.07f, top - 0.15f), new Vector2(0.93f, top), panel);
            journalNames[i] = CreateText("Name", entry.transform, new Vector2(0.055f, 0.56f), new Vector2(0.945f, 0.94f),
                string.Empty, 32, FontStyle.Bold, TextAnchor.MiddleLeft, accent);
            journalDetails[i] = CreateText("Details", entry.transform, new Vector2(0.055f, 0.10f), new Vector2(0.945f, 0.55f),
                string.Empty, 25, FontStyle.Normal, TextAnchor.MiddleLeft, Color.white);
        }
        CreateButton("Close", root.transform, new Vector2(0.1f, 0.12f), new Vector2(0.9f, 0.2f),
            "НАЗАД", accent, new Color(0.01f, 0.08f, 0.09f, 1f), CloseJournal);
        Button resetButton = CreateButton("Reset", root.transform, new Vector2(0.3f, 0.045f), new Vector2(0.7f, 0.095f),
            "СБРОСИТЬ ПРОГРЕСС", panelLight, muted, ResetProgress, 20);
        resetButtonLabel = resetButton.GetComponentInChildren<Text>();
        return root;
    }

    private GameObject BuildComplete(Transform parent)
    {
        GameObject root = CreateContainer("Mission Complete", parent);
        CreateText("Title", root.transform, new Vector2(0.08f, 0.68f), new Vector2(0.92f, 0.86f),
            "Охота завершена", 62, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
        GameObject summary = CreatePanel("Hunt Results", root.transform, new Vector2(0.12f, 0.48f), new Vector2(0.88f, 0.66f), panel);
        completeText = CreateText("Summary", summary.transform, new Vector2(0.1f, 0.10f), new Vector2(0.9f, 0.9f),
            string.Empty, 32, FontStyle.Normal, TextAnchor.MiddleCenter, Color.white);
        CreateButton("Again", root.transform, new Vector2(0.12f, 0.34f), new Vector2(0.88f, 0.43f),
            "НОВАЯ ОХОТА", accent, new Color(0.01f, 0.08f, 0.09f, 1f), StartHunt);
        CreateButton("Journal", root.transform, new Vector2(0.12f, 0.23f), new Vector2(0.88f, 0.32f),
            "ОТКРЫТЬ ЖУРНАЛ", panel, Color.white, OpenJournal);
        CreateButton("Menu", root.transform, new Vector2(0.12f, 0.12f), new Vector2(0.88f, 0.21f),
            "В ГЛАВНОЕ МЕНЮ", panelLight, Color.white, ReturnToMenu);
        return root;
    }

    private void BuildReticle(Transform parent)
    {
        GameObject reticle = CreateContainer("Reticle", parent);
        RectTransform root = reticle.GetComponent<RectTransform>();
        root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
        root.sizeDelta = new Vector2(126f, 126f);
        root.anchoredPosition = Vector2.zero;

        AddReticlePart(root, new Vector2(-45f, 0f), new Vector2(34f, 4f));
        AddReticlePart(root, new Vector2(45f, 0f), new Vector2(34f, 4f));
        AddReticlePart(root, new Vector2(0f, 45f), new Vector2(4f, 34f));
        AddReticlePart(root, new Vector2(0f, -45f), new Vector2(4f, 34f));
        AddReticlePart(root, Vector2.zero, new Vector2(7f, 7f));
    }

    private void AddReticlePart(RectTransform parent, Vector2 position, Vector2 size)
    {
        Image image = CreatePanel("Reticle Part", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Color.white).GetComponent<Image>();
        image.rectTransform.sizeDelta = size;
        image.rectTransform.anchoredPosition = position;
        image.raycastTarget = false;
        Outline outline = image.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.01f, 0.035f, 0.045f, 0.95f);
        outline.effectDistance = new Vector2(2f, -2f);
        reticleParts.Add(image);
    }

    private void UpdateGameHud()
    {
        int signalPercent = Mathf.RoundToInt(game.SignalStrength * 100f);
        if (signalPercent != shownSignalPercent)
        {
            shownSignalPercent = signalPercent;
            signalText.text = $"Сигнал\n{signalPercent}%";
        }

        int score = game.Score;
        if (score != shownScore)
        {
            shownScore = score;
            scoreText.text = $"Очки\n{shownScore}";
        }

        if (game.Mode != shownMode || game.CapturedThisRun != shownCaptured)
        {
            shownMode = game.Mode;
            shownCaptured = game.CapturedThisRun;
            missionText.text = game.Mode == GhostScannerGame.GameMode.Hunt
                ? $"Цели\n{shownCaptured}/{game.HuntTarget}"
                : $"Сканы\n{shownCaptured}";
        }

        if (Mathf.Abs(game.SignalStrength - shownSignalFill) >= 0.005f)
        {
            shownSignalFill = game.SignalStrength;
            SetFill(signalFill, shownSignalFill);
        }

        int scanPercent = Mathf.RoundToInt(game.ScanProgress * 100f);
        if (scanPercent != shownScanPercent)
        {
            shownScanPercent = scanPercent;
            SetFill(progressFill, scanPercent / 100f);
            scanProgressText.text = $"{scanPercent}%";
        }

        bool reticleActive = game.IsTargetInSight || game.HasPlacementPose;
        int reticleState = reticleActive ? 1 : 0;
        if (reticleState != shownReticleState)
        {
            shownReticleState = reticleState;
            Color targetColor = reticleActive ? accent : Color.white;
            foreach (Image part in reticleParts)
            {
                part.color = targetColor;
            }

            instructionText.color = reticleActive ? accent : Color.white;
        }

        SetTextIfChanged(instructionText, GetInstruction());

        bool canScan = game.HasActiveGhost && game.HasTracking && !game.IsPaused;
        placementButton.interactable = game.CanPlaceGhost;
        scanInput.SetInteractable(canScan);
        progressTrack.SetActive(canScan);
        scanProgressText.gameObject.SetActive(canScan);
        SetTextIfChanged(scanText, game.IsScanning ? "СКАНИРУЕМ…" : "СКАНИРОВАТЬ");
        SetTextIfChanged(placementText, game.CanPlaceGhost && !game.HasPlacementPose ? "ПЕРЕД СОБОЙ" : "ПОСТАВИТЬ");
    }

    private static void SetTextIfChanged(Text label, string value)
    {
        if (label.text != value)
        {
            label.text = value;
        }
    }

    private string GetInstruction()
    {
        if (!game.HasCamera)
        {
            return "Камера не найдена. Вернитесь в меню и перезапустите игру";
        }

        if (!game.HasTracking)
        {
            switch (ARSession.state)
            {
                case ARSessionState.Unsupported:
                    return "На этом устройстве AR недоступна";
                case ARSessionState.NeedsInstall:
                    return "Установи сервисы AR и запусти игру снова";
                case ARSessionState.Installing:
                    return "Устанавливаем сервисы AR…";
                case ARSessionState.SessionInitializing:
                    return TrackingHint();
                default:
                    return "Включаем камеру…";
            }
        }

        switch (game.State)
        {
            case GhostScannerGame.ScannerState.SearchingForSurface:
                return Application.isEditor ? "Ищем призрака…" : game.HasSurfaceOutOfRange
                    ? "Отойди от поверхности или нажми «Перед собой»"
                    : "Наведи на пол или нажми «Перед собой»";
            case GhostScannerGame.ScannerState.ReadyToPlace:
                return "Поверхность найдена. Нажми «Поставить»";
            case GhostScannerGame.ScannerState.Tracking:
                return game.IsTargetInSight ? "Зажми «Сканировать»" : GetDirectionHint();
            case GhostScannerGame.ScannerState.Scanning:
                return "Держи призрака в центре";
            case GhostScannerGame.ScannerState.ScanComplete:
                GhostData ghost = game.LastScannedGhost;
                if (ghost == null)
                {
                    return "Скан готов";
                }

                return game.LastScanWasNew
                    ? $"{ghost.DisplayName} в журнале. +{ghost.ScoreValue}"
                    : $"{ghost.DisplayName} пойман. +{ghost.ScoreValue}";
            default:
                return "Запускаем сканер…";
        }
    }

    private static string TrackingHint()
    {
        switch (ARSession.notTrackingReason)
        {
            case NotTrackingReason.InsufficientLight:
                return "Темно. Попробуй включить свет";
            case NotTrackingReason.ExcessiveMotion:
                return "Двигай телефон медленнее";
            case NotTrackingReason.InsufficientFeatures:
                return "Наведи камеру туда, где видно больше деталей";
            case NotTrackingReason.CameraUnavailable:
                return "Камера недоступна. Проверь разрешение в настройках";
            default:
                return "Медленно поводи телефоном, чтобы камера нашла опору";
        }
    }

    private string GetDirectionHint()
    {
        Vector3 point = game.TargetViewportPoint;
        if (point.z <= 0f)
        {
            return "Призрак позади. Обернись";
        }

        Vector2 offset = new Vector2(point.x - 0.5f, point.y - 0.5f);
        if (Mathf.Abs(offset.x) > Mathf.Abs(offset.y) && Mathf.Abs(offset.x) > 0.08f)
        {
            return offset.x < 0f ? "Поверни влево" : "Поверни вправо";
        }

        if (Mathf.Abs(offset.y) > 0.08f)
        {
            return offset.y < 0f ? "Опусти камеру" : "Подними камеру";
        }

        return game.SignalStrength <= 0.05f
            ? "Подойди ближе к призраку"
            : "Сместись, чтобы точка прицела попала на призрака";
    }

    private void UpdateJournal()
    {
        int found = game.DiscoveredCount;
        journalSummary.text = $"Найдено  {found}/{game.GhostCatalog.Count}     Общий счёт  {game.Score}";
        for (int i = 0; i < journalNames.Length; i++)
        {
            GhostData ghost = game.GhostCatalog[i];
            if (game.IsDiscovered(ghost.Id))
            {
                journalNames[i].text = ghost.DisplayName;
                journalNames[i].color = accent;
                journalDetails[i].text = $"Угроза  {ghost.DangerLevel}/3     За скан  +{ghost.ScoreValue}";
            }
            else
            {
                journalNames[i].text = "Неизвестный призрак";
                journalNames[i].color = muted;
                journalDetails[i].text = "Запись появится после первого скана";
            }
        }
    }

    private void StartHunt()
    {
        game.StartHunt();
        Show(View.Game);
    }

    private void StartTraining()
    {
        game.StartTraining();
        Show(View.Game);
    }

    private void ReturnToMenu()
    {
        game.ReturnToMenu();
        Show(View.Menu);
    }

    private void OpenJournal()
    {
        journalReturnView = currentView;
        if (journalReturnView == View.Game)
        {
            game.SetPaused(true);
        }

        ClearResetConfirmation();
        UpdateJournal();
        Show(View.Journal);
    }

    private void CloseJournal()
    {
        Show(journalReturnView);
        game.SetPaused(false);
        ClearResetConfirmation();
    }

    private void ResetProgress()
    {
        if (resetConfirmUntil <= Time.unscaledTime)
        {
            resetConfirmUntil = Time.unscaledTime + 4f;
            resetButtonLabel.text = "ЕЩЁ РАЗ ДЛЯ СБРОСА";
            return;
        }

        game.ResetProgress();
        UpdateJournal();
        ClearResetConfirmation();
    }

    private void ClearResetConfirmation()
    {
        resetConfirmUntil = 0f;
        resetButtonLabel.text = "СБРОСИТЬ ПРОГРЕСС";
    }

    private void Show(View view)
    {
        currentView = view;
        screenBackdrop.SetActive(view != View.Game);
        menuView.SetActive(view == View.Menu);
        gameView.SetActive(view == View.Game);
        journalView.SetActive(view == View.Journal);
        completeView.SetActive(view == View.Complete);
        if (view == View.Game && game != null)
        {
            UpdateGameHud();
        }
    }

    private static void SetFill(RectTransform fill, float value)
    {
        fill.anchorMax = new Vector2(Mathf.Clamp01(value), 1f);
    }

    private void EnsureEventSystem()
    {
        if (EventSystem.current != null)
        {
            return;
        }

        inputSystemObject = new GameObject("EventSystem", typeof(EventSystem));
        InputSystemUIInputModule module = inputSystemObject.AddComponent<InputSystemUIInputModule>();
        module.AssignDefaultActions();
    }

    private GameObject CreateContainer(string name, Transform parent)
    {
        GameObject result = new GameObject(name, typeof(RectTransform));
        result.transform.SetParent(parent, false);
        RectTransform rect = result.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return result;
    }

    private GameObject CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Color color)
    {
        GameObject result = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        result.transform.SetParent(parent, false);
        RectTransform rect = result.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        Image image = result.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return result;
    }

    private Text CreateText(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, string value,
        int size, FontStyle style, TextAnchor alignment, Color color)
    {
        GameObject result = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        result.transform.SetParent(parent, false);
        RectTransform rect = result.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        Text text = result.GetComponent<Text>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = Mathf.Max(12, size / 2);
        text.resizeTextMaxSize = size;
        text.fontStyle = style;
        text.alignment = alignment;
        text.color = color;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.raycastTarget = false;
        return text;
    }

    private Button CreateButton(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, string label,
        Color color, Color textColor, UnityEngine.Events.UnityAction action, int textSize = 29)
    {
        GameObject result = CreatePanel(name, parent, anchorMin, anchorMax, color);
        Image image = result.GetComponent<Image>();
        image.raycastTarget = true;
        Button button = result.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.88f, 1f, 0.98f, 1f);
        colors.pressedColor = new Color(0.7f, 0.86f, 0.84f, 1f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.69f, 0.74f, 0.77f, 0.96f);
        button.colors = colors;
        if (action != null)
        {
            button.onClick.AddListener(action);
        }
        CreateText("Label", result.transform, new Vector2(0.04f, 0.08f), new Vector2(0.96f, 0.92f),
            label, textSize, FontStyle.Bold, TextAnchor.MiddleCenter, textColor);
        return button;
    }
}
