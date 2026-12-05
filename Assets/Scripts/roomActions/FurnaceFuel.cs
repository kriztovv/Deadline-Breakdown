using UnityEngine;

public class FurnaceFuel : MonoBehaviour
{
    [SerializeField] private float burnValue = 20f;

    private bool _consumed;

    public float BurnValue => burnValue;

    public bool TryConsume()
    {
        if (_consumed) return false;
        _consumed = true;
        return true;
    }
}