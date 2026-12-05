using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One location the story can show. Assign `sprite` to replace the placeholder gradient.
[Serializable]
public class StoryBackground
{
    public string id;
    public string displayName;
    [Tooltip("Real artwork. Leave empty to use the placeholder gradient + label.")]
    public Sprite sprite;
    public Color top = Color.black;
    public Color bottom = Color.gray;

    public StoryBackground() { }
    public StoryBackground(string id, string displayName, Color top, Color bottom)
    {
        this.id = id;
        this.displayName = displayName;
        this.top = top;
        this.bottom = bottom;
    }
}

// One full-screen background layer. StoryDirector cross-fades between two of these.
[RequireComponent(typeof(CanvasGroup))]
public class StoryBackgroundView : MonoBehaviour
{
    [SerializeField] private Image image;
    [SerializeField] private UIVerticalGradient gradient;
    [Tooltip("Faint scene name shown only while the placeholder is used.")]
    [SerializeField] private TMP_Text placeholderLabel;

    private CanvasGroup group;

    public CanvasGroup Group
    {
        get { if (group == null) group = GetComponent<CanvasGroup>(); return group; }
    }

    public void Apply(StoryBackground background)
    {
        bool hasArt = background != null && background.sprite != null;
        if (image != null)
        {
            image.sprite = hasArt ? background.sprite : null;
            image.color = Color.white;
            image.preserveAspect = false;
        }
        if (gradient != null)
        {
            gradient.enabled = !hasArt;
            if (background != null) gradient.SetColors(background.top, background.bottom);
        }
        if (placeholderLabel != null)
        {
            placeholderLabel.gameObject.SetActive(!hasArt);
            placeholderLabel.text = "<size=30%>PLACEHOLDER BACKGROUND</size>\n"
                + (background != null ? background.displayName : "MISSING BACKGROUND");
        }
    }
}
