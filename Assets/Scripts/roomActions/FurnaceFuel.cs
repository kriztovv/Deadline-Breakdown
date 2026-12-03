using UnityEngine;

// Put on anything the player can burn in the furnace (the object also needs a Rigidbody and a collider)
public class FurnaceFuel : MonoBehaviour
{
    [SerializeField] private float burnValue = 20f;   // seconds this adds to the furnace's countdown

    private bool _consumed;

    public float BurnValue => burnValue;

    // An object with several colliders can enter the killzone several times, so it only counts once
    public bool TryConsume()
    {
        if (_consumed) return false;
        _consumed = true;
        return true;
    }
}