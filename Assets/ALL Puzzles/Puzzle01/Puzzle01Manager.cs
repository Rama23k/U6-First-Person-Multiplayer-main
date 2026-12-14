
using System.Collections;
using Unity.Netcode;
using UnityEngine;
using TMPro;

public class Puzzle01Manager : NetworkBehaviour
{
    public enum SystemType
    {
        Power,
        Cooling,
        System
    }

    // =========================================================
    // CORRECT SEQUENCE
    // =========================================================

    [Header("Correct Sequence")]

    [SerializeField]
    private SystemType[] correctSequence =
    {
        SystemType.Power,
        SystemType.Cooling,
        SystemType.System
    };


    // =========================================================
    // EXIT DOOR
    // =========================================================

    [Header("Exit Door")]

    [SerializeField]
    private DoorMover exitDoor;


    // =========================================================
    // VISUAL FEEDBACK
    // =========================================================

    [Header("Visual Feedback")]

    [SerializeField] private GameObject powerLight;
    [SerializeField] private GameObject coolingLight;
    [SerializeField] private GameObject systemLight;


    // =========================================================
    // ROBOT POD - SINGLE HINGED DOOR
    // =========================================================

    [Header("Robot Pod - Single Door")]

    [SerializeField]
    private Transform podDoor;

    [SerializeField]
    private float podDoorOpenAngle = 100f;

    [SerializeField]
    private float podDoorSpeed = 100f;


    // =========================================================
    // ROBOT ACTIVATION EFFECTS
    // =========================================================

    [Header("Robot Activation Effects")]

    [SerializeField]
    private GameObject[] robotActivationLights;

    [SerializeField]
    private ParticleSystem activationEffect;

    [SerializeField]
    private AudioSource activationAudio;


    // =========================================================
    // CCTV SYSTEM
    // =========================================================

    [Header("CCTV System")]

    [SerializeField]
    private Camera robotCCTVCamera;

    [SerializeField]
    private Renderer cctvScreenRenderer;

    [SerializeField]
    private Material cctvOffMaterial;

    [SerializeField]
    private Material cctvLiveMaterial;

    [SerializeField]
    private TMP_Text cctvStatusText;

    [SerializeField]
    private float connectingDuration = 2f;

    [SerializeField]
    private float establishedDuration = 1.5f;


    // =========================================================
    // ACTIVATION TIMING
    // =========================================================

    [Header("Activation Timing")]

    [SerializeField]
    private float delayBeforePodOpens = 1f;


    // =========================================================
    // NETWORK VARIABLES
    // =========================================================

    private NetworkVariable<int> currentStep =
        new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    private NetworkVariable<bool> puzzleSolved =
        new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

    public bool IsSolved => puzzleSolved.Value;

    public int CurrentStep => currentStep.Value;


    // =========================================================
    // PRIVATE VARIABLES
    // =========================================================

    private Quaternion doorClosedRotation;

    private Quaternion doorOpenRotation;

    private bool activationSequenceStarted;


    // =========================================================
    // AWAKE
    // =========================================================

    private void Awake()
    {
        // Setup pod door

        if (podDoor != null)
        {
            doorClosedRotation = podDoor.localRotation;

            doorOpenRotation =
                doorClosedRotation *
                Quaternion.Euler(
                    0f,
                    podDoorOpenAngle,
                    0f
                );
        }

        // Setup CCTV

        SetupCCTV();
    }


    // =========================================================
    // SETUP CCTV
    // =========================================================

    private void SetupCCTV()
    {
        // Disable camera at the beginning

        if (robotCCTVCamera != null)
            robotCCTVCamera.enabled = false;

        // Black screen

        if (cctvScreenRenderer != null &&
            cctvOffMaterial != null)
        {
            cctvScreenRenderer.material = cctvOffMaterial;
        }

        // Initial text

        if (cctvStatusText != null)
        {
            cctvStatusText.text = "SYSTEM OFF";
            cctvStatusText.color = Color.gray;
        }
    }


    // =========================================================
    // NETWORK SPAWN
    // =========================================================

    public override void OnNetworkSpawn()
    {
        currentStep.OnValueChanged += OnStepChanged;

        puzzleSolved.OnValueChanged += OnPuzzleSolvedChanged;

        UpdateVisuals(currentStep.Value);

        if (puzzleSolved.Value)
        {
            UpdateVisuals(correctSequence.Length);

            StartActivationSequence();

            if (IsServer)
                OpenExitDoor();
        }
    }


    // =========================================================
    // NETWORK DESPAWN
    // =========================================================

    public override void OnNetworkDespawn()
    {
        currentStep.OnValueChanged -= OnStepChanged;

        puzzleSolved.OnValueChanged -= OnPuzzleSolvedChanged;
    }


    // =========================================================
    // BUTTON PRESSED
    // =========================================================

    [Rpc(SendTo.Server)]
    public void PressSystemRpc(SystemType pressedSystem)
    {
        if (puzzleSolved.Value)
            return;

        int step = currentStep.Value;

        if (step >= correctSequence.Length)
            return;

        SystemType requiredSystem = correctSequence[step];

        Debug.Log(
            "Required: " + requiredSystem +
            " | Pressed: " + pressedSystem
        );


        // CORRECT SYSTEM

        if (pressedSystem == requiredSystem)
        {
            currentStep.Value++;

            Debug.Log(
                "Correct! Progress: " +
                currentStep.Value +
                "/" +
                correctSequence.Length
            );

            if (currentStep.Value >= correctSequence.Length)
            {
                puzzleSolved.Value = true;

                Debug.Log("==============================");
                Debug.Log("PUZZLE 01 SOLVED!");
                Debug.Log("ALL SYSTEMS ONLINE!");
                Debug.Log("==============================");
            }
        }


        // WRONG SYSTEM

        else
        {
            currentStep.Value = 0;

            Debug.Log("WRONG SYSTEM!");

            Debug.Log("PUZZLE 01 RESET!");
        }
    }


    // =========================================================
    // STEP CHANGED
    // =========================================================

    private void OnStepChanged(int oldStep, int newStep)
    {
        UpdateVisuals(newStep);
    }


    // =========================================================
    // UPDATE LIGHTS
    // =========================================================

    private void UpdateVisuals(int step)
    {
        if (powerLight != null)
            powerLight.SetActive(step >= 1);

        if (coolingLight != null)
            coolingLight.SetActive(step >= 2);

        if (systemLight != null)
            systemLight.SetActive(step >= 3);
    }


    // =========================================================
    // PUZZLE SOLVED
    // =========================================================

    private void OnPuzzleSolvedChanged(
        bool oldValue,
        bool newValue)
    {
        if (!newValue)
            return;

        Debug.Log("Puzzle 01 completed!");

        // Start activation sequence on every client

        StartActivationSequence();

        // Open exit door on server

        if (IsServer)
            OpenExitDoor();
    }


    // =========================================================
    // ACTIVATION SEQUENCE
    // =========================================================

    private void StartActivationSequence()
    {
        if (activationSequenceStarted)
            return;

        activationSequenceStarted = true;

        StartCoroutine(ActivationSequence());
    }


    private IEnumerator ActivationSequence()
    {
        Debug.Log("SYSTEM ACTIVATION STARTED!");


        // Turn on activation lights

        if (robotActivationLights != null)
        {
            foreach (GameObject lightObject in robotActivationLights)
            {
                if (lightObject != null)
                    lightObject.SetActive(true);
            }
        }


        // Play activation particle effect

        if (activationEffect != null)
            activationEffect.Play();


        // Play activation sound

        if (activationAudio != null)
            activationAudio.Play();


        // Start CCTV connection

        yield return StartCoroutine(ActivateCCTV());


        // Wait before opening pod

        yield return new WaitForSeconds(
            Mathf.Max(0f, delayBeforePodOpens)
        );


        // Open single pod door

        yield return StartCoroutine(OpenPodDoor());


        Debug.Log("ROBOT POD OPENED!");

        Debug.Log("CCTV IS ACTIVE!");

        Debug.Log("ACTIVATION COMPLETED!");
    }


    // =========================================================
    // ACTIVATE CCTV
    // =========================================================

    private IEnumerator ActivateCCTV()
    {
        Debug.Log("CCTV CONNECTING...");


        // CONNECTING

        if (cctvStatusText != null)
        {
            cctvStatusText.text = "CONNECTING...";

            cctvStatusText.color = Color.yellow;
        }


        yield return new WaitForSeconds(
            Mathf.Max(0f, connectingDuration)
        );


        // CONNECTION ESTABLISHED

        if (cctvStatusText != null)
        {
            cctvStatusText.text = "CONNECTION ESTABLISHED";

            cctvStatusText.color = Color.green;
        }


        Debug.Log("CCTV CONNECTION ESTABLISHED!");


        yield return new WaitForSeconds(
            Mathf.Max(0f, establishedDuration)
        );


        // CHANGE SCREEN TO LIVE CAMERA

        if (cctvScreenRenderer != null &&
            cctvLiveMaterial != null)
        {
            cctvScreenRenderer.material = cctvLiveMaterial;
        }


        // START CAMERA

        if (robotCCTVCamera != null)
        {
            robotCCTVCamera.enabled = true;
        }
        else
        {
            Debug.LogWarning(
                "Puzzle01Manager: CCTV Camera is not assigned!"
            );
        }


        // LIVE STATUS

        if (cctvStatusText != null)
        {
            cctvStatusText.text = "LIVE | CAM 01";

            cctvStatusText.color = Color.green;
        }


        Debug.Log("CCTV LIVE!");
    }


    // =========================================================
    // OPEN SINGLE POD DOOR
    // =========================================================

    private IEnumerator OpenPodDoor()
    {
        if (podDoor == null)
        {
            Debug.LogWarning(
                "Puzzle01Manager: Pod Door is not assigned!"
            );

            yield break;
        }


        float speed = Mathf.Max(0.01f, podDoorSpeed);


        while (Quaternion.Angle(
            podDoor.localRotation,
            doorOpenRotation
        ) > 0.1f)
        {
            podDoor.localRotation = Quaternion.RotateTowards(
                podDoor.localRotation,
                doorOpenRotation,
                speed * Time.deltaTime
            );

            yield return null;
        }


        podDoor.localRotation = doorOpenRotation;
    }


    // =========================================================
    // OPEN EXIT DOOR
    // =========================================================

    private void OpenExitDoor()
    {
        if (!IsServer)
            return;


        if (exitDoor == null)
        {
            Debug.LogWarning(
                "Puzzle01Manager: Exit Door is not assigned!"
            );

            return;
        }


        exitDoor.OpenDoor();
    }
}
