using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public sealed class TacticalButton : MonoBehaviour, IPointerEnterHandler, ISelectHandler,
    IDeselectHandler, IPointerDownHandler, IPointerUpHandler
{
    [SerializeField] private RawImage face, icon;
    [SerializeField] private TMP_Text label;
    [SerializeField] private Texture idle, focused;

    private Button button;
    private bool selected, pressed;
    private float offset;

    private void Awake()
    {
        button = GetComponent<Button>();
        button.onClick.AddListener(GameAudio.Click);
    }

    private void OnEnable()
    {
        selected = EventSystem.current && EventSystem.current.currentSelectedGameObject == gameObject;
        pressed = false;
        offset = 0;
        Paint();
        face.rectTransform.anchoredPosition = Vector2.zero;
        face.rectTransform.localScale = Vector3.one;
    }

    public void OnPointerEnter(PointerEventData data)
    {
        if (button.IsInteractable()) button.Select();
    }

    public void OnSelect(BaseEventData data)
    {
        selected = true;
        Paint();
    }

    public void OnDeselect(BaseEventData data)
    {
        selected = pressed = false;
        Paint();
    }

    public void OnPointerDown(PointerEventData data)
    {
        if (data.button == PointerEventData.InputButton.Left) pressed = true;
    }

    public void OnPointerUp(PointerEventData data) => pressed = false;

    private void Paint()
    {
        face.texture = selected ? focused : idle;
        label.color = icon.color = selected ? new Color32(9, 18, 21, 255) : new Color32(228, 239, 242, 255);
    }

    private void Update()
    {
        // Only animate the artwork so the button's hit area stays fixed while paused.
        float target = selected ? 1f : 0f;
        if (offset != target)
        {
            offset = Mathf.MoveTowards(offset, target, Time.unscaledDeltaTime / .15f);
            face.rectTransform.anchoredPosition = Vector2.right * Mathf.SmoothStep(0, 9, offset);
        }
        float scale = pressed ? .96f : 1f;
        if (face.rectTransform.localScale.x != scale)
            face.rectTransform.localScale = Vector3.one * Mathf.MoveTowards(
                face.rectTransform.localScale.x, scale, Time.unscaledDeltaTime);
    }
}
