using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class ClassroomInput : MonoBehaviour
{
    public static ClassroomInput Instance { get; private set; }

    private const KeyCode QuitKey = KeyCode.Q;
    private const float MinPlaySeconds = 10f;

    private SubjectCard _hoveredCard;
    private SubjectCard _pressedCard;
    private ClassroomClickable _hoveredButton;
    private ClassroomClickable _pressedButton;

    private SubjectCard _openCard;
    private string _openScene;
    private float _openedAt;
    private bool _playCounted;

    private sceneController _sceneController;
    private SpriteRenderer _cursorRenderer;
    private CursorSkin _cursorSkin;

    [SerializeField] private GameObject classroomRoot;
    [SerializeField] private Camera classroomCamera;
    [SerializeField] private Transform cursorObject;

    public bool MinigameOpen { get; private set; }
    public bool InMinigame => MinigameOpen;
    public string OpenSubject { get; private set; }

    //Setup
    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        _sceneController = FindFirstObjectByType<sceneController>();
        _cursorRenderer = cursorObject.GetComponent<SpriteRenderer>();
        _cursorSkin = cursorObject.GetComponent<CursorSkin>();
    }

    private void OnEnable()
    {
        MonitorInput.OnInteraction += OnInteraction;
        MonitorInput.OnKeyDown += OnKey;
    }

    private void OnDisable()
    {
        MonitorInput.OnInteraction -= OnInteraction;
        MonitorInput.OnKeyDown -= OnKey;
    }

    private void Update()
    {
        if (MinigameOpen)
        {
            //Play count
            if (!_playCounted && Time.unscaledTime - _openedAt >= MinPlaySeconds)
            {
                _playCounted = true;
                GameStats.Instance.AddPlay(OpenSubject);
            }
            return;
        }

        //Cursor position
        _cursorRenderer.enabled = MonitorInput.CursorOnScreen;
        if (MonitorInput.CursorOnScreen)
            cursorObject.position = (Vector2)classroomCamera.ViewportToWorldPoint(MonitorInput.CursorUV);

        //Button hover
        ClassroomClickable button = UnderCursor<ClassroomClickable>();
        if (button != _hoveredButton)
        {
            if (_hoveredButton != null) _hoveredButton.Hovered = false;
            _hoveredButton = button;
        }
        if (_hoveredButton != null) _hoveredButton.Hovered = _hoveredButton.Interactable;

        //Card hover
        SubjectCard card = UnderCursor<SubjectCard>();
        if (card != _hoveredCard)
        {
            if (_hoveredCard != null) _hoveredCard.SetHovered(false);
            _hoveredCard = card;
        }
        if (_hoveredCard != null) _hoveredCard.SetHovered(_hoveredCard.CanOpen);

        //Cursor sprite
        bool overCard = _hoveredCard != null && _hoveredCard.CanOpen;
        bool overButton = _hoveredButton != null && _hoveredButton.Interactable;
        bool pressing = (overCard && _pressedCard == _hoveredCard) || (overButton && _pressedButton == _hoveredButton);

        CursorSkin.Mode mode = CursorSkin.Mode.Default;
        if (overCard || overButton) mode = CursorSkin.Mode.Hand;
        if (pressing) mode = CursorSkin.Mode.HandClick;
        _cursorSkin.Set(mode);
    }

    //Input
    private void OnKey(KeyCode key)
    {
        if (MinigameOpen && key == QuitKey) CloseMinigame(false);
    }

    private void OnInteraction(MonitorInteraction interaction)
    {
        if (MinigameOpen) return;

        if (interaction == MonitorInteraction.PrimaryDown)
        {
            _pressedCard = UnderCursor<SubjectCard>();
            _pressedButton = UnderCursor<ClassroomClickable>();
        }
        else if (interaction == MonitorInteraction.PrimaryUp)
        {
            SubjectCard card = UnderCursor<SubjectCard>();
            if (card != null && card == _pressedCard && card.CanOpen) Open(card);

            ClassroomClickable button = UnderCursor<ClassroomClickable>();
            if (button != null && button == _pressedButton && button.Interactable) button.onClick.Invoke();

            _pressedCard = null;
            _pressedButton = null;
        }
    }

    private T UnderCursor<T>() where T : Component
    {
        if (!MonitorInput.CursorOnScreen) return null;

        Vector2 point = classroomCamera.ViewportToWorldPoint(MonitorInput.CursorUV);
        Collider2D col = classroomRoot.scene.GetPhysicsScene2D().OverlapPoint(point);
        if (col == null) return null;

        return col.GetComponentInParent<T>();
    }

    //Opening minigames
    private void Open(SubjectCard card)
    {
        MinigameOpen = true;
        _openedAt = Time.unscaledTime;
        _playCounted = false;

        OpenSubject = card.SubjectId;
        _openScene = card.SceneName;
        _openCard = card;

        _cursorSkin.Set(CursorSkin.Mode.Default);
        if (_hoveredCard != null) _hoveredCard.SetHovered(false);
        _hoveredCard = null;

        classroomRoot.SetActive(false);
        _sceneController.StartMinigame(_openScene);
        StartCoroutine(ConfigureMinigame());
    }

    //Difficulty
    private IEnumerator ConfigureMinigame()
    {
        Scene scene = SceneManager.GetSceneByName(_openScene);
        yield return new WaitUntil(() => scene.isLoaded);
        yield return null;   //let Awake and OnEnable run

        int completions = GameStats.Instance.Completions(OpenSubject);
        bool firstTime = completions == 0;

        switch (_openScene)
        {
            case "bugfixing":
                bugfix bugs = FindIn<bugfix>(scene);
                if (firstTime) bugs.tutorial = true;
                bugs.spawnInterval = 0.4f - completions * 0.05f;
                bugs.maxBugs = 10 + completions * 2;
                bugs.StartGame();
                break;

            case "pressBombardment":
                pressBombardment press = FindIn<pressBombardment>(scene);
                if (firstTime) press.tutorial = true;
                press.startReadTime = 4f - completions * 0.25f;
                press.startAnswerTime = 6f - completions * 0.25f;
                press.StartGame();
                break;

            case "investit":
                minigameSpawner spawner = FindIn<minigameSpawner>(scene);
                investit invest = FindIn<investit>(scene);
                if (firstTime) invest.tutorial = true;
                spawner.startInterval = 0.4f - completions / 10f;
                invest.requiredMoney = 10 + completions * 2;
                invest.StartGame();
                break;

            case "dashingLad":
                dashingLad lad = FindIn<dashingLad>(scene);
                lad.segmentCount = 15 + completions;
                lad.startSpeed = 10 + completions * 2;
                lad.StartGame();
                break;

            case "colorTheory":
                paintSpawner paint = FindIn<paintSpawner>(scene);
                if (firstTime) paint.tutorial = true;
                paint.startPairs = 2 + completions;
                paint.roundsToWin = 3 + completions;
                paint.StartGame();
                break;

            case "mobliterator":
                mobliterator chemistry = FindIn<mobliterator>(scene);
                if (firstTime) chemistry.tutorial = true;
                chemistry.moleculeCount = 30 + completions * 2;
                chemistry.StartGame();
                break;

            case "geography":
                geography geo = FindIn<geography>(scene);
                if (firstTime) geo.tutorial = true;
                geo.spawnDelay = 1f - completions * 0.05f;
                geo.projectileSpeed = 4f + completions * 0.2f;
                geo.StartGame();
                break;
        }
    }

    private static T FindIn<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T found = root.GetComponentInChildren<T>(true);
            if (found != null) return found;
        }
        return null;
    }

    //Closing minigames
    public void CloseMinigame(bool completed)
    {
        if (!MinigameOpen) return;
        MinigameOpen = false;

        if (completed)
        {
            AssignmentManager.Instance.Complete(OpenSubject);
            if (!_playCounted)
            {
                _playCounted = true;
                GameStats.Instance.AddPlay(OpenSubject);
            }
            GameStats.Instance.AddCompletion(OpenSubject);
        }

        MonitorInput.Clear();
        StartCoroutine(CloseRoutine());
    }

    private IEnumerator CloseRoutine()
    {
        if (SceneManager.GetSceneByName(_openScene).isLoaded)
        {
            _sceneController.StopMinigame();
            yield return new WaitUntil(() => !SceneManager.GetSceneByName(_openScene).isLoaded);
        }
        classroomRoot.SetActive(true);

        //Grade animation
        AssignmentManager manager = AssignmentManager.Instance;
        int oldIndex = manager.GradeIndex(OpenSubject);
        int newIndex = manager.PendingIndex(OpenSubject);
        int improvement = oldIndex - newIndex;

        float wait = 0f;
        if (improvement != 0)
            wait = _openCard.PlayGradeChange(improvement, manager.LetterFor(oldIndex), manager.LetterFor(newIndex));

        manager.ApplyQueued();

        if (wait > 0f) yield return new WaitForSecondsRealtime(wait);
        manager.ResolvePendingFail();
    }
}