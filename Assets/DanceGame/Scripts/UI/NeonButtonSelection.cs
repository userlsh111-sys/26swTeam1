using UnityEngine;
using UnityEngine.EventSystems;

// UI-only helper for buttons that use Sprite Swap with Selected = Hover art.
// Keyboard / gamepad navigation keeps its visible highlight, but when the mouse
// leaves a button that was selected by clicking it, the selection is cleared so
// the button returns to its Normal art instead of staying lit.
// Does not touch onClick or navigation settings.
[DisallowMultipleComponent]
public class NeonButtonSelection : MonoBehaviour, IPointerExitHandler
{
    public void OnPointerExit(PointerEventData eventData)
    {
        EventSystem es = EventSystem.current;
        if (es != null && es.currentSelectedGameObject == gameObject && !es.alreadySelecting)
            es.SetSelectedGameObject(null);
    }
}
