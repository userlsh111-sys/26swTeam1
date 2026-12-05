using UnityEngine;
using UnityEngine.EventSystems;

// Full-screen invisible click target: a click anywhere advances the dialogue.
public class StoryClickArea : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private StoryDirector director;

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && director != null)
            director.RequestAdvance();
    }
}
