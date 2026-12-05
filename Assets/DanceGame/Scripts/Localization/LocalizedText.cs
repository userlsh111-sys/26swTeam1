using TMPro;
using UnityEngine;

// Put on any TextMeshPro label whose text never changes except by language.
// The text comes from Localization (UIStrings.txt) and refreshes immediately when the
// language changes. Labels written by scripts (scores, dialogue, pose names) do not use this.
[DisallowMultipleComponent]
[RequireComponent(typeof(TMP_Text))]
public class LocalizedText : MonoBehaviour
{
    [SerializeField] private string key;
    [Tooltip("Optional: text added after the translation, e.g. '  >' or '  ▶▶'.")]
    [SerializeField] private string suffix;

    private TMP_Text text;

    public string Key
    {
        get => key;
        set { key = value; Refresh(); }
    }

    private void Awake() { text = GetComponent<TMP_Text>(); }

    private void OnEnable()
    {
        Localization.Changed += Refresh;
        Refresh();
    }

    private void OnDisable() { Localization.Changed -= Refresh; }

    public void Refresh()
    {
        if (text == null) text = GetComponent<TMP_Text>();
        if (text != null && !string.IsNullOrEmpty(key)) text.text = Localization.Get(key, text.text) + suffix;
    }
}
