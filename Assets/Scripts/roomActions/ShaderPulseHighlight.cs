using System.Collections.Generic;
using UnityEngine;

public class ShaderPulseHighlight : MonoBehaviour
{
    [SerializeField] private string propertyReference = "_Active";
    [SerializeField] private float fadeSpeed = 4f;
    [SerializeField] private Renderer[] targets;
    [SerializeField] private bool startActive = false;

    private readonly List<Renderer> _pulsing = new List<Renderer>();
    private MaterialPropertyBlock _block;
    private int _propertyId;
    private float _current;
    private float _goal;

    private void Awake()
    {
        _propertyId = Shader.PropertyToID(propertyReference);
        _block = new MaterialPropertyBlock();

        Renderer[] source = targets.Length > 0 ? targets : GetComponentsInChildren<Renderer>(true);

        //Only renderers whose shader has the property
        foreach (Renderer r in source)
        {
            foreach (Material mat in r.sharedMaterials)
            {
                if (mat != null && mat.HasProperty(_propertyId))
                {
                    _pulsing.Add(r);
                    break;
                }
            }
        }

        if (!startActive) Apply(0f);

        enabled = false;
    }

    public void SetActive(bool on)
    {
        _goal = on ? 1f : 0f;
        enabled = true;
    }

    private void Update()
    {
        _current = Mathf.MoveTowards(_current, _goal, fadeSpeed * Time.deltaTime);
        Apply(_current);

        if (Mathf.Approximately(_current, _goal)) enabled = false;
    }

    private void Apply(float value)
    {
        foreach (Renderer r in _pulsing)
        {
            r.GetPropertyBlock(_block);
            _block.SetFloat(_propertyId, value);
            r.SetPropertyBlock(_block);
        }
    }
}