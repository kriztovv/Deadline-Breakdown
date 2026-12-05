using System.Collections.Generic;
using UnityEngine;

public class NoteSlot : MonoBehaviour
{
    public static NoteSlot Instance { get; private set; }

    private readonly List<GameObject> _stack = new List<GameObject>();
    private readonly Dictionary<GameObject, GameObject> _spawned = new Dictionary<GameObject, GameObject>();
    private GameObject _current;

    [SerializeField] private GameObject defaultNotePrefab;

    private void Awake()
    {
        Instance = this;
        Refresh();
    }

    //Note stack (newest wins)
    public void Push(GameObject prefab)
    {
        _stack.Remove(prefab);
        _stack.Add(prefab);
        Refresh();
    }

    public void Pop(GameObject prefab)
    {
        _stack.Remove(prefab);
        Refresh();
    }

    //Display
    private void Refresh()
    {
        GameObject wanted = defaultNotePrefab;
        if (_stack.Count > 0) wanted = _stack[_stack.Count - 1];

        if (_current != null) _current.SetActive(false);
        _current = null;
        if (wanted == null) return;   //empty prefab = no note

        if (!_spawned.TryGetValue(wanted, out _current) || _current == null)
        {
            _current = Instantiate(wanted, transform);
            _current.transform.localPosition = Vector3.zero;
            _current.transform.localRotation = Quaternion.identity;
            _spawned[wanted] = _current;
        }
        _current.SetActive(true);
    }
}