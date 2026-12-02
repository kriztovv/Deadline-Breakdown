using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class RoomItemSets : MonoBehaviour
{
    [System.Serializable]
    public class ItemSet
    {
        public string roomSceneName;   // exact scene name, e.g. RoomVisual2
        public GameObject items;       // the group that belongs to that room
    }

    [SerializeField] private List<ItemSet> sets = new List<ItemSet>();
    [SerializeField] private bool destroyOthers = true;      // delete the groups of the rooms you didn't start in
    [SerializeField] private bool onlyOnFirstRoom = true;    // decide once (the starting room) and never again

    private bool _applied;

    private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

    private void Start()
    {
        // in case a room was already loaded before this component started
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (s.isLoaded && HasSet(s.name)) { ActivateFor(s.name); break; }
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive && HasSet(scene.name)) ActivateFor(scene.name);
    }

    // also callable directly, e.g. RoomItemSets.ActivateFor("RoomVisual2")
    public void ActivateFor(string roomSceneName)
    {
        if (onlyOnFirstRoom && _applied) return;
        if (!HasSet(roomSceneName)) return;
        _applied = true;

        for (int i = sets.Count - 1; i >= 0; i--)
        {
            ItemSet set = sets[i];
            if (set.items == null) { sets.RemoveAt(i); continue; }

            if (set.roomSceneName == roomSceneName) set.items.SetActive(true);
            else if (destroyOthers) { Destroy(set.items); sets.RemoveAt(i); }
            else set.items.SetActive(false);
        }
    }

    private bool HasSet(string sceneName)
    {
        foreach (ItemSet s in sets)
            if (s.items != null && s.roomSceneName == sceneName) return true;
        return false;
    }
}