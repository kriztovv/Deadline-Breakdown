using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ActivePillIcons : MonoBehaviour
{
    private const float IconSize = 48f;
    private const float SwayAmount = 6f;
    private const float SwaySpeed = 2f;
    private const float BobAmount = 3f;
    private const float DelayedAlpha = 0.35f;

    private class Entry
    {
        public RectTransform slot;
        public RectTransform icon;
        public Image image;
        public float phase;
    }

    private readonly Dictionary<Doser, Entry> _entries = new Dictionary<Doser, Entry>();
    private readonly List<Doser> _finished = new List<Doser>();

    [SerializeField] private doseController dose;
    [SerializeField] private RectTransform container;

    private void Update()
    {
        //Add new pills
        foreach (Doser doser in dose.activeDosers)
        {
            if (doser != null && !_entries.ContainsKey(doser)) _entries[doser] = Create(doser);
        }

        //Remove finished pills
        _finished.Clear();
        foreach (var pair in _entries)
        {
            if (pair.Key == null || !dose.activeDosers.Contains(pair.Key)) _finished.Add(pair.Key);
        }

        foreach (Doser doser in _finished)
        {
            Destroy(_entries[doser].slot.gameObject);
            _entries.Remove(doser);
        }

        //Sway and fade
        float time = Time.unscaledTime * SwaySpeed;
        foreach (var pair in _entries)
        {
            Entry entry = pair.Value;
            entry.icon.anchoredPosition = new Vector2(
                Mathf.Sin(time + entry.phase) * SwayAmount,
                Mathf.Sin(time * 1.3f + entry.phase) * BobAmount);

            Color color = entry.image.color;
            color.a = pair.Key.delay > 0 ? DelayedAlpha : 1f;
            entry.image.color = color;
        }
    }

    //Icon creation (slot follows the layout, icon moves inside it)
    private Entry Create(Doser doser)
    {
        var slot = new GameObject("PillSlot", typeof(RectTransform)).GetComponent<RectTransform>();
        slot.SetParent(container, false);
        slot.sizeDelta = new Vector2(IconSize, IconSize);

        var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        icon.SetParent(slot, false);
        icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 0.5f);
        icon.sizeDelta = slot.sizeDelta;

        var image = icon.GetComponent<Image>();
        image.sprite = doser.icon;
        image.preserveAspect = true;
        image.raycastTarget = false;

        return new Entry { slot = slot, icon = icon, image = image, phase = Random.value * 6.28f };
    }
}