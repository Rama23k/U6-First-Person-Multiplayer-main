using System.Collections;
using TMPro;
using UnityEngine;

public class RobotActivationSequence : MonoBehaviour
{
    [Header("Activation Screen")]
    [SerializeField] private CanvasGroup activationCanvasGroup;
    [SerializeField] private TMP_Text statusText;

    [Header("Activation Audio")]
    [SerializeField] private AudioSource bootAudio;

    [Header("Timing")]
    [SerializeField] private float messageDuration = 0.8f;
    [SerializeField] private float finalMessageDuration = 0.7f;
    [SerializeField] private float fadeOutDuration = 1.5f;

    private PlayerMovement playerMovement;
    private PlayerInteraction playerInteraction;

    private bool activationStarted;
    private bool finishRequested;
    private bool interactionWasEnabled;

    private void Awake()
    {
        playerMovement = GetComponent<PlayerMovement>();
        playerInteraction = GetComponent<PlayerInteraction>();

        // Hide the activation screen at the beginning.
        if (activationCanvasGroup != null)
        {
            activationCanvasGroup.alpha = 0f;
            activationCanvasGroup.interactable = false;
            activationCanvasGroup.blocksRaycasts = false;

            activationCanvasGroup.gameObject.SetActive(false);
        }
    }

    // Called when Puzzle 01 is solved.
    public void BeginActivation()
    {
        if (activationStarted)
            return;

        activationStarted = true;

        if (playerMovement == null)
            playerMovement = GetComponent<PlayerMovement>();

        if (playerInteraction == null)
            playerInteraction = GetComponent<PlayerInteraction>();

        // Lock Robot movement and camera.
        if (playerMovement != null)
            playerMovement.SetActivationLocked(true);

        // Temporarily disable interactions.
        if (playerInteraction != null)
        {
            interactionWasEnabled = playerInteraction.enabled;
            playerInteraction.enabled = false;
        }

        // Show black screen.
        if (activationCanvasGroup != null)
        {
            activationCanvasGroup.gameObject.SetActive(true);
            activationCanvasGroup.alpha = 1f;
            activationCanvasGroup.blocksRaycasts = true;
        }
        else
        {
            Debug.LogWarning(
                "RobotActivationSequence: CanvasGroup is not assigned!"
            );
        }

        // Play boot sound.
        if (bootAudio != null)
            bootAudio.Play();

        StartCoroutine(BootSequence());

        Debug.Log("ROBOT BOOT SEQUENCE STARTED!");
    }

    private IEnumerator BootSequence()
    {
        SetStatus("SYSTEM OFFLINE");

        yield return new WaitForSeconds(messageDuration);

        SetStatus("POWER RESTORED");

        yield return new WaitForSeconds(messageDuration);

        SetStatus("BOOTING...");

        yield return new WaitForSeconds(messageDuration);

        SetStatus("CAMERA INITIALIZING...");

        yield return new WaitForSeconds(messageDuration);

        // Wait until the Pod door has finished opening.
        while (!finishRequested)
            yield return null;

        SetStatus("SYSTEM ONLINE");

        yield return new WaitForSeconds(finalMessageDuration);

        yield return StartCoroutine(FadeOutScreen());

        // Restore player control.
        if (playerMovement != null)
            playerMovement.SetActivationLocked(false);

        if (playerInteraction != null && interactionWasEnabled)
            playerInteraction.enabled = true;

        Debug.Log("ROBOT ACTIVATION COMPLETED!");
    }

    public void FinishActivation()
    {
        finishRequested = true;
    }

    private void SetStatus(string message)
    {
        if (statusText != null)
            statusText.text = message;

        Debug.Log("[ROBOT] " + message);
    }

    private IEnumerator FadeOutScreen()
    {
        if (activationCanvasGroup == null)
            yield break;

        float elapsed = 0f;
        float startAlpha = activationCanvasGroup.alpha;

        while (elapsed < fadeOutDuration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(elapsed / fadeOutDuration);

            activationCanvasGroup.alpha =
                Mathf.Lerp(startAlpha, 0f, t);

            yield return null;
        }

        activationCanvasGroup.alpha = 0f;
        activationCanvasGroup.blocksRaycasts = false;

        activationCanvasGroup.gameObject.SetActive(false);
    }
}
