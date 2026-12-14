using System.Collections;
using UnityEngine;

public class CompoundDoor : MonoBehaviour
{
    [Header("Door Movement")]
    public Vector3 moveOffset = new Vector3(0f, 3f, 0f);
    public float duration = 1.5f;

    private Vector3 closedPos;
    private float current;
    private Coroutine routine;

    private void Awake()
    {
        closedPos = transform.position;
    }

    public void Open()
    {
        OpenTo(1f);
    }

    public void OpenTo(float fraction)
    {
        fraction = Mathf.Clamp01(fraction);

        if (fraction <= current)
            return;

        if (routine != null)
            StopCoroutine(routine);

        routine = StartCoroutine(Slide(fraction));
    }

    private IEnumerator Slide(float target)
    {
        float start = current;
        float t = 0f;

        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(duration, 0.01f);

            current = Mathf.Lerp(
                start,
                target,
                Mathf.SmoothStep(0f, 1f, t)
            );

            transform.position =
                closedPos + moveOffset * current;

            yield return null;
        }

        current = target;
        transform.position = closedPos + moveOffset * current;

        routine = null;
    }
}