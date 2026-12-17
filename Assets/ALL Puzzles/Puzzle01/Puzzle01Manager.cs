
using System.Collections;
using TMPro;
using Unity.Netcode;
using UnityEngine;

public class Puzzle01Manager : NetworkBehaviour
{
    public enum SystemType
    {
        Power,
        Cooling,
        System
    }

    [Header("Correct Sequence")]
    [SerializeField]
    private SystemType[] correctSequence =
    {
        SystemType.Power,
        SystemType.Cooling,
        SystemType.System
    };

    [Header("Exit Doors")]
    [SerializeField] private DoorMover exitDoor;
    [SerializeField] private DoorMover exitDoorSecond;

    [Header("Visual Feedback")]
    [SerializeField] private GameObject powerLight;
    [SerializeField] private GameObject coolingLight;
    [SerializeField] private GameObject systemLight;

    [Header("Robot Pod - Two Doors")]
    [SerializeField] private Transform podDoorLeft;
    [SerializeField] private Transform podDoorRight;

    [SerializeField] private float podDoorOpenAngle = 100f;
    [SerializeField] private float podDoorSpeed = 100f;

    [Header("Robot Activation Effects")]
    [SerializeField] private GameObject[] robotActivationLights;
    [SerializeField] private ParticleSystem activationEffect;
    [SerializeField] private AudioSource activationAudio;

    [Header("CCTV System")]
    [SerializeField] private Camera robotCCTVCamera;
    [SerializeField] private Renderer cctvScreenRenderer;
    [SerializeField] private Material cctvOffMaterial;
    [SerializeField] private Material cctvLiveMaterial;
    [SerializeField] private TMP_Text cctvStatusText;

    [SerializeField] private float connectingDuration = 2f;
    [SerializeField] private float establishedDuration = 1.5f;

    [Header("Activation Timing")]
    [SerializeField] private float delayBeforePodOpens = 1f;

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

    private Quaternion leftClosedRotation;
    private Quaternion rightClosedRotation;

    private Quaternion leftOpenRotation;
    private Quaternion rightOpenRotation;

    private bool activationSequenceStarted;
    private bool activationFinished;

    private RobotActivationSequence localRobotActivation;

    private void Awake()
    {
        if (podDoorLeft != null)
        {
            leftClosedRotation = podDoorLeft.localRotation;

            leftOpenRotation =
                leftClosedRotation *
                Quaternion.Euler(0f, -podDoorOpenAngle, 0f);
        }

        if (podDoorRight != null)
        {
            rightClosedRotation = podDoorRight.localRotation;

            rightOpenRotation =
                rightClosedRotation *
                Quaternion.Euler(0f, podDoorOpenAngle, 0f);
        }

        SetupCCTV();
    }

    private void SetupCCTV()
    {
        if (robotCCTVCamera != null)
            robotCCTVCamera.enabled = false;

        if (cctvScreenRenderer != null &&
            cctvOffMaterial != null)
        {
            cctvScreenRenderer.material = cctvOffMaterial;
        }

        if (cctvStatusText != null)
        {
            cctvStatusText.text = "SYSTEM OFF";
            cctvStatusText.color = Color.gray;
        }
    }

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

    public override void OnNetworkDespawn()
    {
        currentStep.OnValueChanged -= OnStepChanged;
        puzzleSolved.OnValueChanged -= OnPuzzleSolvedChanged;
    }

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
        else
        {
            currentStep.Value = 0;

            Debug.Log("WRONG SYSTEM!");
            Debug.Log("PUZZLE 01 RESET!");
        }
    }

    private void OnStepChanged(int oldStep, int newStep)
    {
        UpdateVisuals(newStep);
    }

    private void UpdateVisuals(int step)
    {
        if (powerLight != null)
            powerLight.SetActive(step >= 1);

        if (coolingLight != null)
            coolingLight.SetActive(step >= 2);

        if (systemLight != null)
            systemLight.SetActive(step >= 3);
    }

    private void OnPuzzleSolvedChanged(
        bool oldValue,
        bool newValue)
    {
        if (!newValue)
            return;

        Debug.Log("Puzzle 01 completed!");

        StartActivationSequence();

        if (IsServer)
            OpenExitDoor();
    }

    // ==========================================
    // ACTIVATION SEQUENCE
    // ==========================================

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

        StartCoroutine(FindLocalRobotActivation());

        if (robotActivationLights != null)
        {
            foreach (GameObject lightObject in robotActivationLights)
            {
                if (lightObject != null)
                    lightObject.SetActive(true);
            }
        }

        if (activationEffect != null)
            activationEffect.Play();

        if (activationAudio != null)
            activationAudio.Play();

        yield return StartCoroutine(ActivateCCTV());

        yield return new WaitForSeconds(
            Mathf.Max(0f, delayBeforePodOpens)
        );

        yield return StartCoroutine(OpenPodDoor());

        FinishLocalRobotActivation();

        activationFinished = true;

        Debug.Log("ROBOT POD OPENED!");
        Debug.Log("CCTV IS ACTIVE!");
        Debug.Log("ACTIVATION COMPLETED!");
    }

    // ==========================================
    // FIND LOCAL ROBOT
    // ==========================================

    private IEnumerator FindLocalRobotActivation()
    {
        float searchTimer = 0f;
        float searchDuration = 10f;

        while (searchTimer < searchDuration)
        {
            PlayerRole[] playerRoles =
                FindObjectsByType<PlayerRole>(
                    FindObjectsSortMode.None
                );

            foreach (PlayerRole role in playerRoles)
            {
                if (role == null)
                    continue;

                if (!role.IsOwner || !role.IsRobot)
                    continue;

                localRobotActivation =
                    role.GetComponent<RobotActivationSequence>();

                if (localRobotActivation == null)
                {
                    localRobotActivation =
                        role.GetComponentInChildren<RobotActivationSequence>(true);
                }

                if (localRobotActivation != null)
                {
                    localRobotActivation.BeginActivation();

                    if (activationFinished)
                        localRobotActivation.FinishActivation();

                    Debug.Log("LOCAL ROBOT ACTIVATION STARTED!");

                    yield break;
                }

                Debug.LogWarning(
                    "RobotActivationSequence is missing on the Robot player!"
                );

                yield break;
            }

            searchTimer += Time.deltaTime;
            yield return null;
        }

        Debug.LogWarning(
            "Could not find the local Robot player for activation."
        );
    }

    private void FinishLocalRobotActivation()
    {
        activationFinished = true;

        if (localRobotActivation != null)
        {
            localRobotActivation.FinishActivation();
        }
    }

    // ==========================================
    // ACTIVATE CCTV
    // ==========================================

    private IEnumerator ActivateCCTV()
    {
        Debug.Log("CCTV CONNECTING...");

        if (cctvStatusText != null)
        {
            cctvStatusText.text = "CONNECTING...";
            cctvStatusText.color = Color.yellow;
        }

        yield return new WaitForSeconds(
            Mathf.Max(0f, connectingDuration)
        );

        if (cctvStatusText != null)
        {
            cctvStatusText.text = "CONNECTION ESTABLISHED";
            cctvStatusText.color = Color.green;
        }

        Debug.Log("CCTV CONNECTION ESTABLISHED!");

        yield return new WaitForSeconds(
            Mathf.Max(0f, establishedDuration)
        );

        if (cctvScreenRenderer != null &&
            cctvLiveMaterial != null)
        {
            cctvScreenRenderer.material = cctvLiveMaterial;
        }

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

        if (cctvStatusText != null)
        {
            cctvStatusText.text = "LIVE | CAM 01";
            cctvStatusText.color = Color.green;
        }

        Debug.Log("CCTV LIVE!");
    }

    // ==========================================
    // OPEN BOTH POD DOORS
    // ==========================================

    private IEnumerator OpenPodDoor()
    {
        if (podDoorLeft == null || podDoorRight == null)
        {
            Debug.LogWarning(
                "Puzzle01Manager: One or both Pod doors are not assigned!"
            );

            yield break;
        }

        float speed = Mathf.Max(0.01f, podDoorSpeed);

        while (
            Quaternion.Angle(
                podDoorLeft.localRotation,
                leftOpenRotation
            ) > 0.1f ||
            Quaternion.Angle(
                podDoorRight.localRotation,
                rightOpenRotation
            ) > 0.1f
        )
        {
            podDoorLeft.localRotation =
                Quaternion.RotateTowards(
                    podDoorLeft.localRotation,
                    leftOpenRotation,
                    speed * Time.deltaTime
                );

            podDoorRight.localRotation =
                Quaternion.RotateTowards(
                    podDoorRight.localRotation,
                    rightOpenRotation,
                    speed * Time.deltaTime
                );

            yield return null;
        }

        podDoorLeft.localRotation = leftOpenRotation;
        podDoorRight.localRotation = rightOpenRotation;
    }

    // ==========================================
    // OPEN BOTH EXIT DOORS
    // ==========================================

    private void OpenExitDoor()
    {
        if (!IsServer)
            return;

        if (exitDoor != null)
            exitDoor.OpenDoor();
        else
            Debug.LogWarning("First Exit Door is not assigned!");

        if (exitDoorSecond != null)
            exitDoorSecond.OpenDoor();
        else
            Debug.LogWarning("Second Exit Door is not assigned!");
    }
}
