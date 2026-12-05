using UnityEngine;

public class CursorSkin : MonoBehaviour
{
    public enum Mode { Default, Hand, HandClick }

    private SpriteRenderer _renderer;

    [SerializeField] private Sprite defaultSprite;
    [SerializeField] private Sprite handSprite;
    [SerializeField] private Sprite handClickSprite;

    private void Awake()
    {
        Set(Mode.Default);
    }

    //Sprite swapping
    public void Set(Mode mode)
    {
        if (_renderer == null) _renderer = GetComponent<SpriteRenderer>();   //can be called before Awake

        _renderer.sprite = mode switch
        {
            Mode.Hand => handSprite,
            Mode.HandClick => handClickSprite,
            _ => defaultSprite
        };
    }
}