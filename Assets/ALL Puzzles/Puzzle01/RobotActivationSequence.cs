
using System.Collections;
using TMPro;
using Unity.Netcode;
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
    private PlayerRole playerRole;

    private bool activationStarted;
    private bool finishRequested;
    private bool interactionWasEnabled;
    private bool interactionStateSaved;
    private bool isLocalRobot;

    private void Awake()
    {
        playerMovement = GetComponentInParent<PlayerMovement>();
        playerInteraction = GetComponentInParent<PlayerInteraction>();
        playerRole = GetComponentInParent<PlayerRole>();

        if (playerMovement == null)
            playerMovement = GetComponentInChildren<PlayerMovement>(true);

        if (playerInteraction == null)
            playerInteraction = GetComponentInChildren<PlayerInteraction>(true);

        if (playerRole == null)
            playerRole = GetComponentInParent<PlayerRole>();

        if (activationCanvasGroup != null)
        {
            activationCanvasGroup.alpha = 0f;
            activationCanvasGroup.interactable = false;
            activationCanvasGroup.blocksRaycasts = false;
        }
    }

    private IEnumerator Start()
    {
        while (playerRole == null)
            yield return null;

        while (!playerRole.IsSpawned)
            yield return null;

        if (!playerRole.IsOwner)
            yield break;

        while (playerRole.CurrentRole.Value == PlayerRole.Role.None)
            yield return null;

        if (!playerRole.IsRobot)
            yield break;

        isLocalRobot = true;

        LockRobot();

        if (activationCanvasGroup != null)
        {
            activationCanvasGroup.gameObject.SetActive(true);
            activationCanvasGroup.alpha = 1f;
            activationCanvasGroup.interactable = false;
            activationCanvasGroup.blocksRaycasts = true;
        }

        Debug.Log("LOCAL ROBOT LOCKED - BLACK SCREEN!");
    }

    private void LockRobot()
    {
        if (playerMovement != null)
            playerMovement.SetActivationLocked(true);

        if (playerInteraction != null)
        {
            if (!interactionStateSaved)
            {
                interactionWasEnabled = playerInteraction.enabled;
                interactionStateSaved = true;
            }

            playerInteraction.enabled = false;
        }
    }

    public void BeginActivation()
    {
        if (activationStarted || !isLocalRobot)
            return;

        activationStarted = true;
        finishRequested = false;

        LockRobot();

        if (activationCanvasGroup != null)
        {
            activationCanvasGroup.gameObject.SetActive(true);
            activationCanvasGroup.alpha = 1f;
            activationCanvasGroup.blocksRaycasts = true;
        }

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

        while (!finishRequested)
            yield return null;

        SetStatus("SYSTEM ONLINE");
        yield return new WaitForSeconds(finalMessageDuration);

        yield return StartCoroutine(FadeOutScreen());

        if (playerMovement != null)
            playerMovement.SetActivationLocked(false);

        if (playerInteraction != null && interactionStateSaved)
            playerInteraction.enabled = interactionWasEnabled;

        activationStarted = false;

        Debug.Log("ROBOT ACTIVATION COMPLETED!");
    }

    public void FinishActivation()
    {
        if (!activationStarted)
            return;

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
