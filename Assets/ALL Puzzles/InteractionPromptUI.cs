using TMPro;
using UnityEngine;

public class InteractionPromptUI : MonoBehaviour
{
    [SerializeField] private TMP_Text _label;
    [SerializeField] private CanvasGroup _group;
    [SerializeField] private float _fadeSpeed = 12f;

    private float _targetAlpha;

    private void Awake()
    {
        if (_group != null) _group.alpha = 0f;
    }

    public void Show(string text)
    {
        _label.text = text;
        _targetAlpha = 1f;
    }

    public void Hide() => _targetAlpha = 0f;

    private void Update()
    {
        if (_group != null)
            _group.alpha = Mathf.MoveTowards(_group.alpha, _targetAlpha, _fadeSpeed * Time.deltaTime);
    }
}