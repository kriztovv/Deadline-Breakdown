using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class RoomItemSets : MonoBehaviour
{
    [System.Serializable]
    public class ItemSet
    {
        public string roomSceneName;
        public GameObject items;
    }

    private bool _applied;

    [SerializeField] private List<ItemSet> sets = new List<ItemSet>();
    [SerializeField] private bool destroyOthers = true;
    [SerializeField] private bool onlyOnFirstRoom = true;

    //Room detection
    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Start()
    {
        //Rooms loaded before this started
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded || !HasSet(scene.name)) continue;

            ActivateFor(scene.name);
            break;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive)
        {
            ActivateFor(scene.name);
        }
    }

    //Item activation
    public void ActivateFor(string roomSceneName)
    {
        if (onlyOnFirstRoom && _applied) return;
        if (!HasSet(roomSceneName)) return;
        _applied = true;

        for (int i = sets.Count - 1; i >= 0; i--)
        {
            ItemSet set = sets[i];
            bool matches = set.roomSceneName == roomSceneName;

            if (matches || !destroyOthers)
            {
                set.items.SetActive(matches);
                continue;
            }

            Destroy(set.items);
            sets.RemoveAt(i);
        }
    }

    private bool HasSet(string roomSceneName)
    {
        foreach (ItemSet set in sets)
        {
            if (set.roomSceneName == roomSceneName)
            {
                return true;
            }
        }
        return false;
    }
}