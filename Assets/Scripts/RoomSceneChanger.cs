using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class RoomSceneChanger : MonoBehaviour
{
    public bool running = false;
    public event System.Action<Scene> RoomChanged;

    private float _timer;

    [SerializeField] private string[] roomScenes;
    [SerializeField] private bool autoChange = true;
    [SerializeField] private Vector2 intervalRange = new Vector2(30f, 90f);
    [SerializeField] private bool unscaledTimer = false;

    [SerializeField] private List<AudioClip> music;
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private GameObject transitionObject;

    public bool AllowChanges { get; set; } = true;
    public Scene CurrentRoom { get; private set; }
    public bool IsChanging { get; private set; }

    //Setup
    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private IEnumerator Start()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded || System.Array.IndexOf(roomScenes, scene.name) < 0) continue;

            CurrentRoom = scene;
            break;
        }
        _timer = Random.Range(intervalRange.x, intervalRange.y);

        //Opening transition
        RectTransform canvas = transitionObject.GetComponent<RectTransform>();
        CanvasGroup group = transitionObject.GetComponent<CanvasGroup>();

        yield return new WaitForSeconds(0.5f);
        float angle = Mathf.DeltaAngle(0f, canvas.localEulerAngles.x);

        while (angle < 90f)
        {
            angle = Mathf.MoveTowards(angle, 90f, 120f * Time.deltaTime);
            canvas.localRotation = Quaternion.Euler(angle, 0f, 0f);
            yield return null;
        }

        transitionObject.SetActive(false);
        group.alpha = 0f;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!IsChanging && System.Array.IndexOf(roomScenes, scene.name) >= 0) CurrentRoom = scene;
    }

    //Timer
    private void Update()
    {
        if (!running || !autoChange || !AllowChanges || IsChanging || !CurrentRoom.IsValid() || AssignmentManager.Dead) return;

        float step = Time.deltaTime;
        if (unscaledTimer) step = Time.unscaledDeltaTime;
        _timer -= step;

        if (_timer <= 0f && !ChangeRoom()) _timer = 1f;   //retry shortly
    }

    //Room changing
    public bool ChangeRoom()
    {
        if (IsChanging || roomScenes.Length < 2 || !CurrentRoom.IsValid()) return false;
        if (SceneTransition.Instance != null && SceneTransition.Instance.IsPlaying) return false;

        //Never the same room twice in a row
        var pool = new List<string>();
        foreach (string room in roomScenes)
        {
            if (room != CurrentRoom.name) pool.Add(room);
        }
        if (pool.Count == 0) return false;

        StartCoroutine(ChangeRoutine(pool[Random.Range(0, pool.Count)]));
        return true;
    }

    private IEnumerator ChangeRoutine(string nextName)
    {
        IsChanging = true;

        //Load in the background
        AsyncOperation load = SceneManager.LoadSceneAsync(nextName, LoadSceneMode.Additive);
        load.allowSceneActivation = false;

        //Swap at the peak of the transition
        Coroutine transition = null;
        if (SceneTransition.Instance != null)
            transition = SceneTransition.Instance.Play(() => SwapRooms(load, nextName));

        if (transition != null) yield return transition;
        else yield return SwapRooms(load, nextName);

        IsChanging = false;
        _timer = Random.Range(intervalRange.x, intervalRange.y);
    }

    private IEnumerator SwapRooms(AsyncOperation load, string nextName)
    {
        while (load.progress < 0.9f) yield return null;   //stops at 0.9 until activated

        //Hide the old room
        Scene oldRoom = CurrentRoom;
        if (oldRoom.IsValid() && oldRoom.isLoaded)
        {
            foreach (GameObject root in oldRoom.GetRootGameObjects()) root.SetActive(false);
        }

        //Activate the new room
        load.allowSceneActivation = true;
        while (!load.isDone) yield return null;

        Scene newRoom = SceneManager.GetSceneByName(nextName);
        SceneManager.SetActiveScene(newRoom);
        CurrentRoom = newRoom;

        //Music
        int track = -1;
        switch (newRoom.name)
        {
            case "RoomVisual1":
                track = 0;
                break;

            case "RoomVisual2":
                track = 1;
                break;

            case "RoomVisual3":
                track = 2;
                break;
        }

        if (track >= 0)
        {
            musicSource.clip = music[track];
            musicSource.Play();
        }

        if (oldRoom.IsValid() && oldRoom.isLoaded) yield return SceneManager.UnloadSceneAsync(oldRoom);

        RoomChanged?.Invoke(newRoom);
    }
}